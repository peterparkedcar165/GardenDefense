"""turns the Encyclopedia mockup artifact (its index.html, saved by an Artifact read) into the game's data:
Assets/Resources/Encyclopedia/EncyclopediaData.json, every text as TMP rich text, and
Assets/Resources/Encyclopedia/EncyclopediaArt.asset, the InsectData assets and the sun sprite the screen draws.

the mockup's texts are html with only <span style="color:#hex">, <b> and <br>. its screen runs every
description through three passes before showing it (colorStats, boldWords, keywordTips in its script);
they are done here, the same way, so the game shows the same text:
  stat names outside any coloured text take their stat colour, bold
  Stun words outside bold text go bold
  glossary words inside bold text become <link="kw:word"> links, which show the glossary tooltip
the font has no multiplication sign or minus sign: they become the letter x and a hyphen

the art asset also holds the first level each insect is in (the LevelData assets' waves and elites), Discoveries' First
seen for an insect a save met before it noted the level. after levels change, run it with --art to write only that asset

usage: python -I export_mockup.py <mockup index.html>
       python -I export_mockup.py --art"""
import html as htmllib
import json, os, re, sys, glob

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.normpath(os.path.join(HERE, '..', '..'))
ASSETS = os.path.join(PROJECT, 'Assets')
OUT_DIR = os.path.join(ASSETS, 'Resources', 'Encyclopedia')

# the mockup's stat colours (its STATC), longest names first when matching. Defense and the elements since 2026-12-26,
# as EncyclopediaFill.StatHex has them: the mockup itself still says Armor, Magic Armor and Magic Damage
STATC = {'Attack Damage': '#00FF00', 'Attack Speed': '#00FF00', 'Attack Range': '#00FF00', 'Elemental Affinity': '#00FF00',
         'Grass Damage': '#00FF00', 'Piercing': '#00FF00', 'Movement Speed': '#00FF00',
         'Fire Damage': '#FF8000', 'Heat Resistance': '#FF8000', 'Illumination Range': '#FF8000', 'Ice Damage': '#00FFFF',
         'Cold Resistance': '#00FFFF', 'Water Damage': '#4FC3F7', 'Poison Damage': '#A020F0', 'Wind Damage': '#B2EBF2',
         'Physical Damage': '#FFFFFF', 'Physical Resistance': '#FFFFFF', 'Magic Power': '#FFB6C1',
         'Defense Penetration': '#00CED1', 'Defense Shred': '#00CED1', 'Damage Resistance': '#00CED1',
         'Critical Chance': '#FFD700', 'Critical Damage': '#FFD700', 'Coordinated Damage': '#6495ED', 'Healing Bonus': '#FF6B81',
         'Healing Received': '#FF6B81', 'Max Health': '#FF6B81', 'Health': '#FF0000',
         'Defense': '#00CED1', 'Sun Yield': '#FFD700', 'Grass Resistance': '#00FF00',
         'Fire Resistance': '#FF8000', 'Water Resistance': '#4FC3F7', 'Ice Resistance': '#00FFFF',
         'Wind Resistance': '#B2EBF2', 'Poison Resistance': '#A020F0'}
# the mockup's patterns use javascript's ascii \b and \w
STATRE = re.compile(r'\b(' + '|'.join(re.escape(k) for k in sorted(STATC, key=len, reverse=True)) + r')\b', re.ASCII)
BOLDRE = re.compile(r'\b(Stun|Stuns|Stunned|Stunning)\b', re.ASCII)
CHARS = {'×': 'x', '−': '-', '÷': '/'}
TAG = re.compile(r'(<[^>]+>)')


def read_mockup_data(path):
    page = open(path, encoding='utf-8').read()
    at = page.find('const C=')
    if at < 0:
        sys.exit('no "const C=" in ' + path)
    data, _ = json.JSONDecoder().raw_decode(page[at + len('const C='):])
    return data


def to_tmp(s):
    """the mockup's html to TMP rich text"""
    if s is None:
        return ''
    if not isinstance(s, str):
        return s
    out = []
    spans = []
    for part in TAG.split(s):
        if not part:
            continue
        if part.startswith('<'):
            low = part.lower()
            m = re.match(r'<span\b[^>]*color:\s*(#[0-9a-fA-F]{3,8}|[a-zA-Z]+)', part)
            if m:
                spans.append(True)
                out.append('<color=' + m.group(1) + '>')
            elif low.startswith('<span'):
                spans.append(False)
            elif low == '</span>':
                if spans and spans.pop():
                    out.append('</color>')
            elif low in ('<b>', '</b>'):
                out.append(low)
            elif re.match(r'<br\s*/?>', low):
                out.append('\n')
            else:
                sys.exit('a tag the exporter does not know: ' + part)
        else:
            text = htmllib.unescape(part)
            for a, b in CHARS.items():
                text = text.replace(a, b)
            out.append(text)
    return ''.join(out)


def tokens(s):
    return [p for p in TAG.split(s) if p]


def walk(s, fn):
    """fn(text, in_colour, in_bold) -> replacement for each text run, with the tags around it tracked"""
    colour = bold = 0
    out = []
    for p in tokens(s):
        if p.startswith('<'):
            if p.startswith('<color'):
                colour += 1
            elif p == '</color>':
                colour = max(0, colour - 1)
            elif p == '<b>':
                bold += 1
            elif p == '</b>':
                bold = max(0, bold - 1)
            out.append(p)
        else:
            out.append(fn(p, colour > 0, bold > 0))
    return ''.join(out)


def color_stats(s):
    return walk(s, lambda t, c, b: t if c else STATRE.sub(lambda m: '<color=' + STATC[m.group(1)] + '><b>' + m.group(1) + '</b></color>', t))


def bold_words(s):
    return walk(s, lambda t, c, b: t if b else BOLDRE.sub(lambda m: '<b>' + m.group(1) + '</b>', t))


def keyword_links(s, kwre):
    return walk(s, lambda t, c, b: kwre.sub(lambda m: '<link="kw:' + m.group(1) + '">' + m.group(1) + '</link>', t) if b else t)


# the two numbers the game reads from its own code (Entity.elementalDebuffDuration, Entity.baseInternalCooldown): the
# mockup's texts carry them typed in, the export leaves a placeholder the screen fills
def numbers_from_code(s):
    if not isinstance(s, str):
        return s
    if 'stay on the target for' in s:
        s = s.replace('<b>6</b>', '<b>{primer}</b>', 1)
    if 'base cooldown of' in s:
        s = s.replace('<b>10</b>', '<b>{icd}</b>', 1)
    return s


def num(v):
    """a number as the mockup's String(v) writes it"""
    if isinstance(v, bool):
        return 'true' if v else 'false'
    if isinstance(v, float) and v.is_integer():
        return str(int(v))
    return str(v)


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    if sys.argv[1] == '--art':
        write_art()
        return
    C = read_mockup_data(sys.argv[1])
    gloss_keys = sorted(C['gloss'], key=len, reverse=True)
    kwre = re.compile(r'\b(' + '|'.join(re.escape(k) for k in gloss_keys) + r")(?![\w'])", re.ASCII)

    def desc(s):
        return keyword_links(bold_words(color_stats(to_tmp(numbers_from_code(s)))), kwre)

    def plain(s):
        return to_tmp(s)

    out = {}
    out['gloss'] = [{'key': k, 'title': plain(g['t']), 'color': g['c'], 'body': color_stats(to_tmp(numbers_from_code(g['d'])))}
                    for k, g in C['gloss'].items()]
    # the Elements tab's two group pages (Elemental Primers with its Internal Cooldown, Elemental Reactions)
    out['rxInfo'] = desc(C.get('rxInfo'))
    out['primersTxt'] = desc(C.get('primersTxt'))
    out['icdTxt'] = desc(C.get('icdTxt'))
    out['allPairs'] = [{'a': a, 'b': b, 'name': n} for a, b, n in C['allPairs']]

    def ability(a):
        a = a or {}
        return {k: desc(a.get(k)) for k in ('text', 'max', 'detail', 'detailMax', 'brief', 'briefMax')}

    plants = []
    for p in C['plants']:
        e = {'id': p['id'], 'name': plain(p['name']), 'element': p.get('element', ''), 'locked': bool(p.get('locked')),
             'isNew': bool(p.get('isNew')), 'unlock': plain(p.get('unlock'))}
        if not e['locked']:
            e.update({'damage': p.get('damage', ''), 'sun': num(p.get('sun', '')),
                      'skillName': plain(p.get('skillName')), 'desc': desc(p.get('desc')),
                      'stats': [{'icon': ic, 'label': plain(l), 'value': num(v)} for ic, l, v in p.get('stats', [])],
                      'attack': ability(p.get('attack')), 'passive': ability(p.get('passive')), 'skill': ability(p.get('skill'))})
        plants.append(e)
    out['plants'] = plants

    out['insects'] = [{'id': i['id'], 'name': plain(i['name']), 'isNew': bool(i.get('isNew')), 'seen': plain(i['seen']),
                       'flying': bool(i.get('flying')), 'aggro': plain(i['aggro']), 'desc': desc(i.get('desc')),
                       'ability': desc(i.get('ability') or 'None'), 'stats': [num(v) for v in i['stats']],
                       'res': [{'element': k, 'value': float(v), 'text': ('+' if v > 0 else '') + num(v)} for k, v in i['res'].items()]}
                      for i in C['insects']]
    out['elements'] = [{'id': e['id'], 'name': plain(e['name']), 'color': e.get('color', ''), 'isNew': bool(e.get('isNew')),
                        'desc': desc(e['desc']), 'kind': e['kind']} for e in C['elements']]
    out['reactions'] = [{'id': r['id'], 'name': plain(r['name']), 'isNew': bool(r.get('isNew')), 'a': r['a'], 'b': r['b'],
                         'desc': desc(r['desc']), 'brief': desc(r.get('brief')), 'kind': r['kind']} for r in C['reactions']]

    def sources(lst):
        return [{'kind': s['kind'], 'id': s['id'], 'name': plain(s['name']), 'detail': desc(s.get('detail'))} for s in lst]

    out['effects'] = [{'id': e['id'], 'name': plain(e['name']), 'color': e['color'], 'isNew': bool(e.get('isNew')), 'type': e['type'],
                       'tags': [plain(t) for t in e['tags']], 'desc': desc(e['desc']), 'sources': sources(e['sources']),
                       'more': int(e.get('more') or 0)} for e in C['effects']]
    out['tags'] = [{'id': t['id'], 'name': plain(t['name']), 'color': t['color'], 'isNew': bool(t.get('isNew')), 'group': t['group'],
                    'desc': desc(t['desc']), 'sources': sources(t['sources']), 'more': int(t.get('more') or 0)} for t in C['tags']]
    out['mulches'] = [{'id': m['id'], 'name': plain(m['name']), 'color': m['color'], 'isNew': bool(m.get('isNew')),
                       'cat': m.get('cat') or '', 'descs': [desc(d) for d in m['descs']], 'drops': desc(m.get('drops'))}
                      for m in C['mulches']]
    out['fertilizers'] = [{'id': f['id'], 'name': plain(f['name']), 'color': f['color'], 'isNew': bool(f.get('isNew')),
                           'desc': desc(f['desc'])} for f in C['fertilizers']]
    out['weather'] = [{'id': w['id'], 'name': plain(w['name']), 'color': w['color'], 'isNew': bool(w.get('isNew')), 'icon': w['icon'],
                       'desc': desc(w['desc']), 'where': [plain(x) for x in w['where']], 'effect': w.get('effect') or ''}
                      for w in C['weather']]
    # the Stats tab (round 2): every stat with who has it, its short line and its How it works text, and a damage tag's
    # id for the damage bonuses; its groups in order as {name, text} (JsonUtility reads no nested arrays)
    out['stats'] = [{'id': x['id'], 'name': plain(x['name']), 'color': x.get('color') or '', 'group': x.get('group') or '',
                     'who': [plain(w) for w in x.get('who') or []], 'desc': desc(x.get('desc')), 'how': desc(x.get('how')),
                     'tag': x.get('tag') or ''} for x in C.get('stats', [])]
    out['statGroups'] = [{'name': plain(g[0]), 'text': desc(g[1])} for g in C.get('statGroups', [])]

    os.makedirs(OUT_DIR, exist_ok=True)
    path = os.path.join(OUT_DIR, 'EncyclopediaData.json')
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(out, f, ensure_ascii=False, indent=1)
        f.write('\n')
    print('wrote', os.path.relpath(path, PROJECT), sum(len(v) for v in out.values() if isinstance(v, list)), 'entries')
    write_art()


def guid_of(path):
    m = re.search(r'guid: (\w+)', open(path + '.meta', encoding='utf-8').read())
    return m.group(1)


def first_levels():
    """the lowest levelNumber whose waves or elites hold each InsectData, by the asset's guid"""
    first = {}
    for path in glob.glob(os.path.join(ASSETS, 'ScriptableObjects', 'LevelData', '*.asset')):
        text = open(path, encoding='utf-8').read()
        number = re.search(r'^  levelNumber: (\d+)', text, re.M)
        if not number:
            continue
        level = int(number.group(1))
        for guid in set(re.findall(r'(?:insectData|- data): \{fileID: 11400000, guid: (\w+)', text)):
            first[guid] = min(first.get(guid, level), level)
    return first


def write_art():
    """the asset that hands the screen the InsectData assets (they are outside Resources) and the sun sprite"""
    script = guid_of(os.path.join(ASSETS, 'Scripts', 'Encyclopedia', 'EncyclopediaArt.cs'))
    insects = sorted(glob.glob(os.path.join(ASSETS, 'ScriptableObjects', 'InsectData', '*.asset')))
    sun = guid_of(os.path.join(ASSETS, 'Sprites', 'UI', 'sun.png'))
    lines = ['%YAML 1.1', '%TAG !u! tag:unity3d.com,2011:', '--- !u!114 &11400000', 'MonoBehaviour:',
             '  m_ObjectHideFlags: 0', '  m_CorrespondingSourceObject: {fileID: 0}', '  m_PrefabInstance: {fileID: 0}',
             '  m_PrefabAsset: {fileID: 0}', '  m_GameObject: {fileID: 0}', '  m_Enabled: 1', '  m_EditorHideFlags: 0',
             '  m_Script: {fileID: 11500000, guid: ' + script + ', type: 3}', '  m_Name: EncyclopediaArt',
             '  m_EditorClassIdentifier: Assembly-CSharp::EncyclopediaArt', '  insects:']
    first = first_levels()
    for p in insects:
        lines.append('  - {fileID: 11400000, guid: ' + guid_of(p) + ', type: 2}')
    lines.append('  firstLevels: ' + (''.join('%08x' % int.from_bytes(first.get(guid_of(p), 0).to_bytes(4, 'little'), 'big')
                                              for p in insects) if insects else '[]'))
    lines.append('  sun: {fileID: 21300000, guid: ' + sun + ', type: 3}')
    path = os.path.join(OUT_DIR, 'EncyclopediaArt.asset')
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        f.write('\n'.join(lines) + '\n')
    if not os.path.exists(path + '.meta'):
        import uuid
        with open(path + '.meta', 'w', encoding='utf-8', newline='\n') as f:
            f.write('fileFormatVersion: 2\nguid: ' + uuid.uuid4().hex + '\nNativeFormatImporter:\n  externalObjects: {}\n'
                    '  mainObjectFileID: 11400000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
    print('wrote', os.path.relpath(path, PROJECT), len(insects), 'insects')


if __name__ == '__main__':
    main()
