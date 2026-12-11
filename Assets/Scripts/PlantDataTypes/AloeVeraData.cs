using UnityEngine;

// the water gun aloe vera (Tommy, 2026-12-11, GD - Aloe Vera Water Gun Prompt): volleys of fast water shots that hurt
// insects or heal plants, puddles where they land, and the Hydrating Tsunami. a shot deals a share of her Attack Damage
// (baseAttackDamage) plus a share of her Max Health, and flies at her Projectile Speed, so buffs to those reach the shots
[CreateAssetMenu(fileName = "AloeVeraData", menuName = "Scriptable Objects/PlantData/AloeVera")]
public class AloeVeraData : PlantData
{
    [Header("Water Gun")]
    [Tooltip("shots in a volley, all at one target")]
    public int shotsPerVolley = 5;
    [Tooltip("seconds between a volley's shots")]
    public float shotInterval = 0.08f;
    [Tooltip("share of her Attack Damage a shot deals (Tommy, 2026-12-11: 20%)")]
    public float shotAttackDamageShare = 0.2f;
    [Tooltip("healing a shot gives a plant or friendly minion")]
    public float baseShotHeal = 5f;
    [Tooltip("share of her Magic Power each shot heals on top")]
    public float shotHealMagicPowerScaling = 0.014f;

    // flat share of her own current Max Health added to each output, on top of its other sources
    [Header("Max Health Scaling")]
    public float shotDamageMaxHealthScaling = 0.02f;
    public float shotHealMaxHealthScaling = 0.012f;
    public float tsunamiDamageMaxHealthScaling = 0.10f;
    public float tsunamiHealMaxHealthScaling = 0.10f;

    [Header("Puddles")]
    [Tooltip("a new puddle's radius in tiles (half of how far across it is)")]
    public float puddleStartRadius = 0.5f;
    [Tooltip("added to its radius by every further hit on the same target")]
    public float puddleGrowthPerHit = 0.2f;
    public float puddleMaxRadius = 1f;
    [Tooltip("seconds a puddle lasts, renewed by every hit that grows it")]
    public float puddleDuration = 4f;
    [Tooltip("her shot puddles at once; a new one dries up the oldest")]
    public int maxPuddles = 4;
    [Tooltip("healing a second her puddles give each plant or friendly minion in one, through Aloe Gellified (Tommy, 2026-12-11: 6, +1 per Passive level, +0.8% of her Max Health, +2% of her Magic Power)")]
    public float basePuddleHealPerSecond = 6f;
    public float puddleHealMaxHealthScaling = 0.008f;
    public float puddleHealMagicPowerScaling = 0.02f;
    [Tooltip("degrees a second a puddle cools the plants in it, down to 10")]
    public float puddleCoolingPerSecond = 1.5f;

    [Header("Hydrating Tsunami")]
    public float tsunamiWidth = 3f;
    public float tsunamiLength = 6f;
    [Tooltip("tiles a second the wave rolls")]
    public float tsunamiSpeed = 6f;
    public float baseTsunamiDamage = 60f;
    public float baseTsunamiHeal = 40f;
    [Tooltip("tiles a walking insect is knocked back")]
    public float tsunamiKnockback = 1.5f;
    [Tooltip("the puddle it leaves under each plant: radius and seconds (these don't count toward maxPuddles)")]
    public float tsunamiPuddleRadius = 1f;
    public float tsunamiPuddleDuration = 4f;
    [Tooltip("max Skill level: overhealing becomes a shield up to this much")]
    public float drizzleBarrierCap = 120f;
    [Tooltip("played as the wave reaches an insect or plant, at most once every 0.1 s a wave (Tommy, 2026-12-11: aloeVeraTsunamiHit, volume 0.3)")]
    public SoundEffect tsunamiHitSound;

    [Header("Plant Growth")]
    [Tooltip("Pressure Nozzle: extra shots a volley")]
    public int pressureNozzleShots = 1;
    [Tooltip("Lingering Puddles: extra seconds and the bigger max radius")]
    public float lingeringPuddlesExtraDuration = 2f;
    public float lingeringPuddlesMaxRadius = 1.5f;
    [Tooltip("Rogue Wave: extra width in tiles and length multiplier")]
    public float rogueWaveExtraWidth = 1f;
    public float rogueWaveLengthMultiplier = 1.5f;
    [Tooltip("Cleansing Tide: how fast debuffs deplete on plants in her puddles (2 is twice as fast)")]
    public float cleansingTideDepletionRate = 2f;

    // the Attack path raises her healing, range and Max Health (Tommy, 2026-12-11)
    [Header("Path 1 Scaling")]
    public float path1ShotHealPerLevel = 1f;
    public float path1AttackRangePerLevel = 0.2f;
    public float path1MaxHealthPerLevel = 20f;
    [Tooltip("max Attack level: shots a volley")]
    public int path1MaxShotsPerVolley = 8;

    [Header("Path 2 Scaling")]
    public float path2PuddleHealPerLevel = 1f;
    public float path2PuddleCoolingPerLevel = 0.3f;
    public float path2PuddleMaxRadiusPerLevel = 0.1f;
    [Tooltip("max Passive level: share of the target's missing health each shot's heal also restores")]
    public float path2MissingHealthHeal = 0.03f;

    [Header("Path 3 Scaling")]
    public float path3TsunamiDamagePerLevel = 20f;
    public float path3TsunamiHealPerLevel = 10f;
    public float path3TsunamiLengthPerLevel = 0.5f;

    [Header("Splash (Tommy, 2026-12-10)")]
    [Tooltip("the droplets' material (Material/AloeSplash); none: no splash")]
    public Material splashMaterial;
    [Tooltip("droplets thrown out, plus this many more for every tile of the burst's radius")]
    public int splashDroplets = 10;
    public int splashDropletsPerRadius = 6;
    [Tooltip("their colours, picked between these two")]
    public Color splashColorA = new Color32(0xB3, 0xEC, 0xFF, 0xF2);
    public Color splashColorB = new Color32(0x4F, 0xC3, 0xF7, 0xF2);
    [Tooltip("seconds a droplet lives")]
    public Vector2 splashLifetime = new Vector2(0.3f, 0.55f);
    [Tooltip("its size in world units (64 px a unit)")]
    public Vector2 splashSize = new Vector2(0.07f, 0.12f);
    [Tooltip("how far out it flies, times the burst's radius, over its life")]
    public Vector2 splashReach = new Vector2(0.45f, 0.9f);
    [Tooltip("how fast it is thrown up before it falls back")]
    public Vector2 splashLift = new Vector2(0.9f, 1.8f);
    [Tooltip("a shot's splash: droplets and the radius it is played at")]
    public int shotSplashDroplets = 4;
    public float shotSplashRadius = 0.35f;
}
