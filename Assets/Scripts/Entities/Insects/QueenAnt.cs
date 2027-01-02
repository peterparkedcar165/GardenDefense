using UnityEngine;
using System.Collections;

public class QueenAnt : Ant
{
    [SerializeField] private GameObject[] antPrefabs;
    public float spawnInterval = 12f;
    public int antsPerSpawn = 2;

    private float spawnTimer;
    private bool isSpawning;
    // when the brood she stands still for is all there, by the game's clock
    private float broodDone;
    protected override float OwnStop => isSpawning ? Mathf.Max(0f, broodDone - Time.time) : base.OwnStop;

    // Queen's Aura: same aura shape as Scout Ant's own (3-radius), but regenerates 3% of max
    // health per second and grants flat Armor/Magic Armor instead of Movement Speed - and only
    // to fellow ants (any Ant subclass) other than Queen Ants themselves. scans much faster than
    // Scout Ant's own 0.5s (0.1s) so the buff catches ants passing through the radius quickly.
    // only one instance per target regardless of how many Queen Ants are in range - see
    // QueensAuraEffect's own sourceStackable = false. Mind Controlled she gives it to her new allies: every friendly
    // insect but Queen Ants, and the plants (Tommy, 2026-12-26, Insect.OwnSide)
    [SerializeField] private float auraRadius = 3f;
    [SerializeField] private float auraArmorBonus = 15f;
    private const float AuraHealPercent = 0.03f;
    private float auraScanTimer = 0f;
    private const float AuraScanInterval = 0.1f;
    private const float AuraBuffDuration = 0.5f;

    public override string GetAbilityDescription()
    {
        // the ants it can birth, each in its own name colour (Tommy, 2026-11-25), the last two joined by "and"
        string list = "none configured";
        if (antPrefabs != null && antPrefabs.Length > 0)
        {
            var names = new System.Collections.Generic.List<string>();
            foreach (GameObject prefab in antPrefabs)
            {
                Insect ant = prefab != null ? prefab.GetComponent<Insect>() : null;
                if (ant != null) names.Add(ColoredName(ant));
            }
            list = names.Count > 1
                ? string.Join(", ", names.GetRange(0, names.Count - 1)) + " and " + names[names.Count - 1]
                : string.Join("", names);
        }
        return $"Every <b>{spawnInterval:F0}</b> seconds, gives birth to <b>{antsPerSpawn}</b> ants, randomly chosen between {list}.\n\n" +
               $"Grants <color=#FFD700><b>Queen's Aura</b></color> to {(team == Team.Friendly ? "allied insects and plants" : "other ants")} within a <color=green><b>{auraRadius:F0}</b></color>-radius, " +
               $"regenerating <color=green><b>{AuraHealPercent * 100f:F0}%</b></color> <color=red><b>Max Health</b></color> per second and granting " +
               $"<color=green><b>+{auraArmorBonus:F0}</b></color> <color=#00CED1><b>Armor</b></color> and <color=#FF69B4><b>Magic Armor</b></color>.";
    }

    protected override void Awake()
    {
        base.Awake();
        LoadData();
        // her size is her prefab's root scale (0.6375 since 2027-01-02, Tommy: 25% smaller; 0.85 from 2026-12-03); this used to force it to 1 over the prefab's
    }

    protected override void Update()
    {
        base.Update();
        if (HasEffect<HardCrowdControl>()) return;
        if (!isSpawning)
        {
            spawnTimer += Time.deltaTime;
            if (spawnTimer >= spawnInterval)
            {
                spawnTimer = 0f;
                StartCoroutine(SpawnRoutine());
            }
        }

        auraScanTimer += Time.deltaTime;
        if (auraScanTimer >= AuraScanInterval)
        {
            auraScanTimer = 0f;
            ApplyQueensAura();
        }
    }

    private void ApplyQueensAura()
    {
        bool controlled = team == Team.Friendly;
        foreach (Insect insect in OwnSide)
        {
            if (insect == null || !insect.IsAlive || insect is QueenAnt || !(controlled || insect is Ant)) continue;
            GiveAura(insect);
        }
        if (!controlled) return;
        foreach (Plant plant in Plant.allPlants)
            if (plant != null && plant.IsAlive) GiveAura(plant);
    }

    private void GiveAura(Entity ally)
    {
        if (Vector3.Distance(transform.position, ally.transform.position) > auraRadius) return;

        float healing = ally.maxHealth * AuraHealPercent;
        QueensAuraEffect existing = ally.GetEffect<QueensAuraEffect>();
        if (existing != null)
            existing.Refresh(AuraBuffDuration, healing);
        else
            ally.ApplyEffect(new QueensAuraEffect(ally, AuraBuffDuration, 1, this, healing, auraArmorBonus));
    }

    protected override void Move()
    {
        if (isSpawning) return;
        base.Move();
    }

    private IEnumerator SpawnRoutine()
    {
        isSpawning = true;
        float interval = 1f / antsPerSpawn;
        for (int i = 0; i < antsPerSpawn; i++)
        {
            while (HasEffect<HardCrowdControl>())
                yield return null;
            SpawnRandomAnt();
            broodDone = Time.time + (antsPerSpawn - i) * interval;
            yield return new WaitForSeconds(interval);
        }
        isSpawning = false;
    }

    private void SpawnRandomAnt()
    {
        if (antPrefabs == null || antPrefabs.Length == 0) return;
        GameObject prefab = antPrefabs[Random.Range(0, antPrefabs.Length)];
        // spawn the baby's root where the queen's root is (on the path), not at her visual.
        // when she is knocked up her visual is raised, but the root must stay grounded so the
        // baby pathfinds correctly. LaunchAnt then starts the baby's visual at the queen's visual
        GameObject antGO = Instantiate(prefab, transform.position, Quaternion.identity);
        Insect ant = antGO.GetComponent<Insect>();
        if (ant != null)
        {
            // give the spawned ant the queen's full path (including any lead-in waypoints)
            // so it follows the correct route regardless of which spawn lane the queen came from, back
            // to her spawn point too
            ant.SetPath(waypoints, SpawnPoint);
            ant.currentWaypointIndex = currentWaypointIndex;
            // the queen's wave (health scaling, the wave's guaranteed mulch), even after a later wave was called
            ant.spawnWave = spawnWave;

            // if the queen herself is hypnotized, her children are born with the same hypnosis.
            // pre-set the team so it is born friendly (no kill rewards), then copy the effect
            HypnotizedEffect hypno = GetEffect<HypnotizedEffect>();
            if (hypno != null)
            {
                ant.SetTeam(Team.Friendly);
                ant.movingBackward = true;
                ant.ApplyEffect(hypno.Clone(ant));
            }

            StartCoroutine(LaunchAnt(antGO));
        }
    }

    private IEnumerator LaunchAnt(GameObject antGO)
    {
        yield return null; // wait for ant's Start() to run

        if (antGO == null) yield break;
        Transform antVisual = antGO.transform.Find("Visual");
        if (antVisual == null) yield break;

        Vector3 endLocal = antVisual.localPosition;
        // start the baby's visual at the queen's visual position (raised when she is knocked up),
        // then settle it down to its resting local position. scatter horizontally a little
        Vector3 queenVisualWorld = visual != null ? visual.position : transform.position;
        Vector3 startLocal = queenVisualWorld - antGO.transform.position + new Vector3(Random.Range(-0.5f, 0.5f), 0f, 0f);
        antVisual.localPosition = startLocal;

        float duration = 0.6f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (antGO == null) yield break;
            elapsed += Time.deltaTime;
            antVisual.localPosition = Vector3.Lerp(startLocal, endLocal, elapsed / duration);
            yield return null;
        }

        if (antGO != null)
            antVisual.localPosition = endLocal;
    }

}
