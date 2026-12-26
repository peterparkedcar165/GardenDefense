"""brings the Plant Growth Nodes page (claude.ai/artifact/QqzxmYQ5ZFk7tXq7YRedN7) in line with the game: its data block
from the skill tree assets, each plant's PlantData and the PlantRegistry, and its pixel portraits from their icon sprites.
python -I Tools/PlantGrowthNodes/refresh.py <the live index.html> <a folder to write to>
writes index.html and icons/<plant>.png there and prints every difference; painted portraits are left as they are, the
page's own words (its date in the foot, each stat's name in STAT) and a node's "note" are by hand"""
import glob, json, os, re, struct, sys, zlib

page, out = sys.argv[1], sys.argv[2]
os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
DATA = 'Assets/ScriptableObjects/PlantData/'
BONUS = ['Auto', 'Attack', 'Passive', 'Skill', 'Hidden']
COLOURS = {'green': '#00FF00', 'red': '#FF0000', 'purple': '#A020F0', 'orange': '#FF8000', 'yellow': '#FFEB04', 'white': '#FFFFFF', 'blue': '#0000FF', 'black': '#000000', 'grey': '#808080', 'gray': '#808080'}

def text(path):
    return open(path, encoding='utf-8-sig', errors='replace').read()

def stat_names():
    s = text('Assets/Scripts/StatType.cs')
    s = re.sub(r'//.*|\[[^\]]*\]', '', s[s.index('{') + 1:s.rindex('}')])
    names, v = {}, -1
    for m in re.finditer(r'(\w+)\s*(?:=\s*(\d+))?\s*(?:,|$)', s):
        v = int(m.group(2)) if m.group(2) else v + 1
        names[v] = m.group(1)
    return names

def field(block, key, default=''):
    m = re.search(r'\n\s+' + key + r': (.*(?:\n          .*)*)', block)
    if not m: return default
    v = re.sub(r'\n\s+', ' ', m.group(1)).strip()
    if len(v) > 1 and v[0] == v[-1] == "'": return v[1:-1].replace("''", "'")
    if len(v) > 1 and v[0] == v[-1] == '"': return json.loads(v)
    return v

def html(s):
    s = re.sub(r'<color=("?)(#?\w+)\1>', lambda m: '<span style="color:%s">' % COLOURS.get(m.group(2), m.group(2)), s.replace('&', '&amp;'))
    return s.replace('</color>', '</span>').replace('\n', '<br>')

def number(s):
    return int(float(s)) if float(s) == int(float(s)) else float(s)

def steps(path):
    raw, stats = text(path), stat_names()
    for step in re.split(r'\n  - ', raw[raw.index('\n  steps:'):])[1:]:
        need = re.search(r'ranksToUnlockNext: (\d+)', step)
        nodes = []
        for node in re.split(r'\n    - id: ', step)[1:]:
            name, rest = node.split('\n', 1)
            rest = '\n' + rest
            nodes.append(dict(id=name.strip(), name=field(rest, 'nodeName') or field(rest, 'displayName'), maxRank=int(field(rest, 'maxRank', '1')),
                cost=int(field(rest, 'costPerRank', '1')),
                effects=[dict(stat=stats[int(a)], perRank=number(b)) for a, b in re.findall(r'- statType: (\d+)\n\s+valuePerRank: ([-\d.eE]+)', rest)],
                unlockId=field(rest, 'unlockId'), modifiesSkill=field(rest, 'modifiesSkill', '0') == '1', bonusIn=BONUS[int(field(rest, 'bonusIn', '0'))],
                html=html(field(rest, 'description')), unlockNext=int(need.group(1)) if need else 1))
        yield nodes

def read_png(path):
    b, at, idat = open(path, 'rb').read(), 8, b''
    while at < len(b):
        n = struct.unpack('>I', b[at:at + 4])[0]
        kind, chunk = b[at + 4:at + 8], b[at + 8:at + 8 + n]
        if kind == b'IHDR':
            w, h, depth, colour = struct.unpack('>IIBB', chunk[:10])
            assert (depth, colour) == (8, 6), path + ' is not an 8 bit rgba png'
        if kind == b'IDAT': idat += chunk
        at += 12 + n
    raw, rows, prev, i = zlib.decompress(idat), [], bytearray(w * 4), 0
    for _ in range(h):
        f, line = raw[i], bytearray(raw[i + 1:i + 1 + w * 4])
        i += 1 + w * 4
        for x in range(w * 4):
            a, b2, c = line[x - 4] if x > 3 else 0, prev[x], prev[x - 4] if x > 3 else 0
            pa, pb, pc = abs(b2 - c), abs(a - c), abs(a + b2 - 2 * c)
            line[x] = (line[x] + [0, a, b2, (a + b2) >> 1, a if pa <= pb and pa <= pc else b2 if pb <= pc else c][f]) & 255
        rows.append(line)
        prev = line
    return rows

def write_png(path, rows):
    chunk = lambda t, d: struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d) & 0xffffffff)
    open(path, 'wb').write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', len(rows[0]) // 4, len(rows), 8, 6, 0, 0, 0))
        + chunk(b'IDAT', zlib.compress(b''.join(b'\0' + bytes(r) for r in rows), 9)) + chunk(b'IEND', b''))

def portrait(sprite, picture, to):
    """the icon sprite cut out of its picture, trimmed to what is drawn. None for a painted one (not 64 px to a tile)"""
    meta = text(picture + '.meta')
    if not re.search(r'spritePixelsToUnits: 64\n', meta): return None
    rows = read_png(picture)
    for s in re.split(r'\n    - serializedVersion: 2\n      name: ', meta)[1:]:
        if re.search(r'internalID: %s\n' % re.escape(sprite), s):
            x, y, w, h = [int(float(v)) for v in re.search(r'x: (\S+)\n\s+y: (\S+)\n\s+width: (\S+)\n\s+height: (\S+)', s).groups()]
            rows = [r[x * 4:(x + w) * 4] for r in rows[len(rows) - y - h:len(rows) - y]]
    ys = [y for y, r in enumerate(rows) if any(r[3::4])]
    xs = [x for x in range(len(rows[0]) // 4) if any(rows[y][x * 4 + 3] for y in ys)]
    rows = [r[xs[0] * 4:(xs[-1] + 1) * 4] for r in rows[ys[0]:ys[-1] + 1]]
    write_png(to, rows)
    return dict(w=len(rows[0]) // 4, h=len(rows), pixel=True)

guids = lambda pattern: {re.search(r'guid: (\w+)', text(f)[:200]).group(1): f[:-5].replace('\\', '/') for f in glob.glob(pattern, recursive=True)}
trees, pictures = guids(DATA + '**/*SkillTree.asset.meta'), guids('Assets/**/*.png.meta')
plants = {}
for guid, path in guids(DATA + '**/*.asset.meta').items():
    a = text(path)
    tree = re.search(r'\n  skillTree: \{fileID: \d+, guid: (\w+)', a)
    if tree and tree.group(1) in trees: plants[field(a, 'plantName')] = (guid, a, trees[tree.group(1)])
order = re.findall(r'\n  - \{fileID: \d+(?:, guid: (\w+))?[^}]*\}', text('Assets/Resources/PlantRegistry.asset'))

src = open(page, encoding='utf-8', newline='').read()
block = re.search(r'(<script type="application/json" id="data">)(.*?)(</script>)', src, re.S)
data = json.loads(block.group(2))
os.makedirs(out + '/icons', exist_ok=True)

def put(where, d, key, value):
    if d.get(key) == value: return
    print('%s %s\n   - %s\n   + %s' % (where, key, json.dumps(d.get(key), ensure_ascii=False), json.dumps(value, ensure_ascii=False)))
    d[key] = value

for p in data:
    names = (p['name'], p['name'].replace(' ', ''))
    guid, a, tree = next(v for k, v in plants.items() if k in names or field(v[1], 'displayName') in names)
    put(p['name'], p, 'name', field(a, 'displayName') or field(a, 'plantName'))
    put(p['name'], p, 'sun', int(field(a, 'sunCost')))
    put(p['name'], p, 'unlock', order.index(guid) if guid in order else 999)
    sprite, picture = re.search(r'\n  icon: \{fileID: (-?\d+), guid: (\w+)', a).groups()
    cut = portrait(sprite, pictures[picture], '%s/icons/%s.png' % (out, p['key']))
    for k, v in (cut or {}).items(): put(p['name'] + ' portrait', p['icon'], k, v)
    game = list(steps(tree))
    assert [len(s) for s in game] == [len(s) for s in p['steps']], p['name'] + ': its steps changed shape, place them by hand'
    for ours, theirs in zip(p['steps'], game):
        for a_node, b_node in zip(ours, theirs):
            for k, v in b_node.items(): put('%s %s' % (p['name'], a_node['pos']), a_node, k, v)
data.sort(key=lambda p: p['unlock'])
body = json.dumps(data, ensure_ascii=False, separators=(',', ':')).replace('<', '\\u003c')
open(out + '/index.html', 'w', encoding='utf-8', newline='').write(src[:block.start(2)] + body + src[block.end(2):])
named = set(re.findall(r'(\w+):\[', re.search(r'const STAT = \{(.*?)\n\};', src, re.S).group(1)))
for stat in sorted({e['stat'] for p in data for s in p['steps'] for n in s for e in n['effects']} - named):
    print('NO NAME for', stat, 'in the page\'s STAT table, it would show as its code name: add it by hand')
print('written', len(data), 'plants, portraits', sorted(os.listdir(out + '/icons')))
