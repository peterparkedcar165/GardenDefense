using UnityEngine;
using System.Collections.Generic;

// loot mulches for the level: the player's inventory, equipping onto plants, merging, selling, and
// the drops themselves. session only, reset at every level start (ProceduralLevel.Start).
//
// drops: every enemy insect that dies rolls baseDropChance plus the Mulch Drop Rate of every plant
// that took part in the kill (added, Tommy 2026-11-21: 2% base and +1% make 3%; every participant's
// since 2026-11-29, the killer and the plants that hit it or assisted, the ones that share its exp);
// after pityKills kills in a row without one, the next kill always drops (bad luck protection). on
// top of that, every wave except the last guarantees one mulch where its last insect died or leaked
// (its own roll, so a lucky last kill drops two). a drop's rarity uses the participants' Rare Item
// Drop Rate added up, a plain percent that multiplies the Rare and Epic weights (25 = x1.25)
public class MulchManager : MonoBehaviour
{
    public static MulchManager instance;

    // the inventory or an equip changed: the inventory bar and the plant slots redraw
    public static event System.Action OnChanged;

    public MulchRegistry Registry { get; private set; }

    private MulchItem[] inventory = new MulchItem[8];
    private int killsSinceDrop;

    // the guaranteed end of wave drop. every enemy insect is counted under the wave it spawned in;
    // once that wave's spawning is over and its count is back to 0, its last insect was the last one
    private readonly Dictionary<int, int> aliveByWave = new Dictionary<int, int>();
    private readonly HashSet<int> spawningDone = new HashSet<int>();
    private readonly HashSet<int> guaranteedHandled = new HashSet<int>();
    private readonly Dictionary<int, (Vector3 position, DropCredit credit, bool leaked)> lastExit =
        new Dictionary<int, (Vector3, DropCredit, bool)>();

    // the plants that took part in a kill and the drop rates they bring, added up: each plant once, only rates
    // above 0 count (Tommy, 2026-11-29). null for an insect nobody killed (a leak)
    public class DropCredit
    {
        public readonly List<Plant> plants = new List<Plant>();
        public float mulchDropRate, rareItemDropRate;

        public void Add(Plant plant)
        {
            if (plant == null || plants.Contains(plant)) return;
            plants.Add(plant);
            mulchDropRate += Mathf.Max(0f, plant.mulchDropRate);
            rareItemDropRate += Mathf.Max(0f, plant.rareItemDropRate);
        }
    }

    // the insect's participants: its attackers and assisters (Insect.attackerSet, the plants its exp goes to) and
    // the killer, in case its hit wasn't registered
    public static DropCredit CreditFor(Insect insect, Plant killer)
    {
        var credit = new DropCredit();
        if (insect != null)
            foreach (Plant plant in insect.attackerSet) credit.Add(plant);
        credit.Add(killer);
        return credit;
    }

    public IReadOnlyList<MulchItem> Inventory => inventory;
    public int InventorySize => inventory.Length;
    public int PlantSlots => Registry != null ? Mathf.Max(1, Registry.plantSlots) : 6;

    // a ground drop's clock: real time, frozen while the game is paused, never sped up. a step is at most 0.1 s, as the
    // clouds' is, so a long frame (the first one after the game stood still with no focus, or a hitch) takes no drop's
    // time away
    public static float DropDeltaTime => Time.timeScale > 0f ? Mathf.Min(Time.unscaledDeltaTime, 0.1f) : 0f;

    void Awake()
    {
        if (instance != null) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);
        Registry = Resources.Load<MulchRegistry>("MulchRegistry");
        if (Registry == null)
            Debug.LogError("MulchManager: MulchRegistry not found at Resources/MulchRegistry.asset");
        inventory = new MulchItem[Registry != null ? Mathf.Max(1, Registry.inventorySize) : 6];
    }

    // called once per level start (ProceduralLevel.Start): the inventory empties every level
    public void ResetForLevel()
    {
        inventory = new MulchItem[Registry != null ? Mathf.Max(1, Registry.inventorySize) : 6];
        killsSinceDrop = 0;
        aliveByWave.Clear();
        spawningDone.Clear();
        guaranteedHandled.Clear();
        lastExit.Clear();
        MulchDrop.ClearAll();
        DroughtMulchEffect.ResetClock();
        MulchInventoryUI.Ensure();
        RaiseChanged();
    }

    public static void RaiseChanged() => OnChanged?.Invoke();

    // every plant's drought timer runs here (DroughtMulchEffect)
    void Update() => DroughtMulchEffect.TickClock(Time.deltaTime);

    // ── inventory ───────────────────────────────────────────────────────────


    public bool AddToInventory(MulchItem item) => AddToInventorySlot(item) >= 0;

    // the first empty slot it went into, -1 when the inventory is full
    public int AddToInventorySlot(MulchItem item)
    {
        if (item == null) return -1;
        for (int i = 0; i < inventory.Length; i++)
        {
            if (inventory[i] != null) continue;
            inventory[i] = item;
            // Discoveries: a mulch is found the first time one is got (Tommy, 2026-11-30)
            EncyclopediaFinds.Mulch(item.data);
            RaiseChanged();
            return i;
        }
        return -1;
    }

    public MulchItem GetSlot(int slot) => slot >= 0 && slot < inventory.Length ? inventory[slot] : null;

    // dragging one inventory slot onto another: merges two identical copies into the next rarity,
    // otherwise moves into an empty slot or swaps the two
    public void MoveOrMerge(int from, int to)
    {
        if (from == to || GetSlot(from) == null || to < 0 || to >= inventory.Length) return;
        MulchItem moving = inventory[from];
        MulchItem target = inventory[to];
        if (target != null && moving.CanMergeWith(target))
        {
            inventory[to] = moving.Merged(target);
            inventory[from] = null;
            AnnounceMerge(inventory[to], null);
        }
        else
        {
            inventory[to] = moving;
            inventory[from] = target;
        }
        RaiseChanged();
    }

    // a ground drop dragged onto a bag mulch it merges with: the two become the next rarity in that
    // slot, so it works with a full bag too (Tommy, 2026-11-22). clicking a drop never merges
    public bool MergeIntoSlot(MulchItem item, int slot)
    {
        MulchItem target = GetSlot(slot);
        if (item == null || target == null || !item.CanMergeWith(target)) return false;
        inventory[slot] = item.Merged(target);
        AnnounceMerge(inventory[slot], null);
        TutorialManager.instance?.NotifyEvent(TutorialEvents.CollectMulch);
        TutorialManager.instance?.NotifyEvent(TutorialEvents.TakeMulch);
        RaiseChanged();
        return true;
    }

    // whether dropping this mulch on the plant would merge it with a copy the plant has (Equip's
    // merge), for the highlight on those plants while a bag mulch or a ground drop is hovered or dragged
    public static bool MergesOnto(MulchItem item, Plant plant)
    {
        if (item == null || item.data == null || plant == null || !plant.IsAlive) return false;
        if (CappedAtOneEpic(item.data) && HasEpicOf(plant, item.data)) return false;
        foreach (MulchEffect owned in plant.mulches)
            if (owned != null && item.CanMergeWith(owned.Item)) return true;
        return false;
    }

    public int SellPrice(MulchItem item) =>
        item == null || Registry == null ? 0 : Registry.sellPrice.GetInt(item.rarity);

    // a ground drop's Sell popup (right click on it): pays its sell price; the drop removes itself
    public int SellGroundItem(MulchItem item)
    {
        int price = SellPrice(item);
        if (price > 0) GameManager.instance?.AddSun(price);
        return price;
    }

    // the Sell popup a right click opens on a bag mulch (MulchSellPopup)
    public void Sell(int slot)
    {
        MulchItem item = GetSlot(slot);
        if (item == null) return;
        inventory[slot] = null;
        int price = SellPrice(item);
        if (price > 0) GameManager.instance?.AddSun(price);
        RaiseChanged();
    }

    // ── equipping ───────────────────────────────────────────────────────────

    public enum EquipResult { Equipped, Merged, SlotsFull, AtEpic, Invalid }

    // a plant holds at most one Epic of any one mulch (Tommy, 2026-11-21). merging up to the Epic is
    // fine, and once the plant has it, every other copy of that mulch on it is sold for its sell price
    // (a Rare and a Common, then another Rare: the Rares become the Epic and the Common is sold). that
    // is the only way a mulch on a plant is ever sold. a plant that already has the Epic takes no
    // more copies. Wild Mulch is exempt (every copy rolls its own stats)
    public static bool CappedAtOneEpic(MulchData data) => data != null && !(data is WildMulchData);

    public static bool HasEpicOf(Plant plant, MulchData data)
    {
        if (plant == null) return false;
        foreach (MulchEffect effect in plant.mulches)
            if (effect != null && effect.Data == data && effect.Rarity == MulchTier.Epic) return true;
        return false;
    }

    // sells every copy of this mulch on the plant except keep (null sells them all): each stops, leaves
    // its slot and pays its sell price, shown over the plant
    private void SellCopiesOn(Plant plant, MulchData data, MulchEffect keep)
    {
        for (int i = plant.mulches.Count - 1; i >= 0; i--)
        {
            MulchEffect other = plant.mulches[i];
            if (other == null || other == keep || other.Data != data) continue;
            other.Deactivate();
            plant.mulches.RemoveAt(i);
            int price = SellPrice(other.Item);
            if (price > 0) GameManager.instance?.AddSun(price);
            StatusIndicator.Spawn(plant.transform.position + new Vector3(0.4f, 0.35f, 0f),
                $"{other.Item.rarity} sold +{price} Sun", new Color(1f, 0.85f, 0.25f));
        }
    }

    // the label a refused equip pops over the plant
    public static void ShowRefusal(EquipResult result, Plant plant)
    {
        if (plant == null) return;
        string text = result == EquipResult.SlotsFull ? "Mulch slots full" : result == EquipResult.AtEpic ? "One Epic max" : null;
        if (text != null) StatusIndicator.Spawn(plant.transform.position + new Vector3(0.4f, 0f, 0f), text, new Color(1f, 0.45f, 0.4f));
    }

    // dragging an inventory slot onto a plant (on the map or onto its slots in the plant row)
    public EquipResult EquipFromSlot(int slot, Plant plant)
    {
        MulchItem item = GetSlot(slot);
        EquipResult result = Equip(item, plant);
        if (result == EquipResult.Equipped || result == EquipResult.Merged)
        {
            inventory[slot] = null;
            RaiseChanged();
        }
        else
        {
            ShowRefusal(result, plant);
        }
        return result;
    }

    // what giving the plant this mulch would do, without doing it: Equip asks it first, and the info panel's slots show a
    // refusal while the mulch is only hovered (Tommy, 2026-12-30)
    public EquipResult Check(MulchItem item, Plant plant)
    {
        if (item == null || item.data == null || plant == null || !plant.IsAlive) return EquipResult.Invalid;
        bool capped = CappedAtOneEpic(item.data);
        if (capped && HasEpicOf(plant, item.data)) return EquipResult.AtEpic;
        if (MergesOnto(item, plant)) return EquipResult.Merged;
        if (plant.mulches.Count < PlantSlots) return EquipResult.Equipped;
        // an Epic copy replaces the plant's lower copies of it, which frees their slots
        if (capped && item.rarity == MulchTier.Epic)
            foreach (MulchEffect owned in plant.mulches)
                if (owned != null && owned.Data == item.data) return EquipResult.Equipped;
        return EquipResult.SlotsFull;
    }

    // a plant that already has this mulch at this rarity merges it into the next rarity in place
    // (and on, MergeOnPlant); anything else takes a free slot. equipped mulches can't be taken off
    // again: once a merge or a new copy gives the plant the Epic, its other copies of that mulch are
    // sold (SellCopiesOn), the only way a mulch on a plant is sold
    public EquipResult Equip(MulchItem item, Plant plant)
    {
        EquipResult check = Check(item, plant);
        if (check != EquipResult.Equipped && check != EquipResult.Merged) return check;
        bool capped = CappedAtOneEpic(item.data);

        foreach (MulchEffect owned in plant.mulches)
        {
            if (owned == null || !item.CanMergeWith(owned.Item)) continue;
            owned.Upgrade(owned.Item.Merged(item));
            MergeOnPlant(owned, plant);
            if (capped && owned.Rarity == MulchTier.Epic) SellCopiesOn(plant, item.data, owned);
            AnnounceMerge(owned.Item, plant);
            TutorialManager.instance?.NotifyEvent(TutorialEvents.TakeMulch);
            RaiseChanged();
            return EquipResult.Merged;
        }

        // an Epic copy replaces the plant's lower copies of it (sold), which also frees their slots
        bool replaces = capped && item.rarity == MulchTier.Epic;
        bool hasLower = false;
        if (replaces)
            foreach (MulchEffect owned in plant.mulches)
                if (owned != null && owned.Data == item.data) { hasLower = true; break; }

        MulchEffect effect = item.data.CreateEffect(item);
        if (effect == null) return EquipResult.Invalid;
        if (hasLower) SellCopiesOn(plant, item.data, null);
        effect.AttachTo(plant);
        plant.mulches.Add(effect);
        effect.Activate();
        StatusIndicator.Spawn(plant.transform.position + new Vector3(0.4f, 0f, 0f), "Mulch!", MulchTierColors.Get(item.rarity));
        TutorialManager.instance?.NotifyEvent(TutorialEvents.EquipMulch);
        TutorialManager.instance?.NotifyEvent(TutorialEvents.TakeMulch);
        RaiseChanged();
        return EquipResult.Equipped;
    }

    // a merge can leave the plant with another identical copy at the new rarity (a Common merging
    // into a Rare next to the Rare it already had): that one merges in too, and so on (Tommy,
    // 2026-11-21). the merged effect keeps running, the other one stops and leaves its slot
    private static void MergeOnPlant(MulchEffect merged, Plant plant)
    {
        bool again = true;
        while (again)
        {
            again = false;
            foreach (MulchEffect other in plant.mulches)
            {
                if (other == null || other == merged || !merged.Item.CanMergeWith(other.Item)) continue;
                other.Deactivate();
                plant.mulches.Remove(other);
                merged.Upgrade(merged.Item.Merged(other.Item));
                again = true;
                break;
            }
        }
    }

    private static void AnnounceMerge(MulchItem merged, Plant plant)
    {
        Vector3 at = plant != null ? plant.transform.position + new Vector3(0.4f, 0f, 0f) : Vector3.zero;
        if (plant != null) StatusIndicator.Spawn(at, $"{merged.rarity}!", MulchTierColors.Get(merged.rarity));
        if (GameManager.instance != null && GameManager.instance.plantSelect != null)
            GameManager.instance.PlaySound(GameManager.instance.plantSelect);
    }

    // the plant died: its mulches stop and go into its dead record. a revive by Rhodiola's skill
    // brings them back (RestoreMulches); any other revive leaves them lost
    public void OnPlantDied(Plant plant, DeadPlantRecord record)
    {
        if (plant == null) return;
        foreach (MulchEffect effect in plant.mulches)
            effect?.Deactivate();
        if (record != null) record.mulches = new List<MulchEffect>(plant.mulches);
        plant.mulches.Clear();
        RaiseChanged();
    }

    // the plant left the field any other way (uprooted, or the level unloading): its mulches stop
    // for good
    public static void OnPlantRemoved(Plant plant)
    {
        if (plant == null || plant.mulches.Count == 0) return;
        foreach (MulchEffect effect in plant.mulches)
            effect?.Deactivate();
        plant.mulches.Clear();
        RaiseChanged();
    }

    // a Rhodiola skill revive: the same effects carry on on the new body, with whatever
    // they had counted so far
    public static void RestoreMulches(DeadPlantRecord record, Plant revived)
    {
        if (record == null || record.mulches == null || revived == null) return;
        foreach (MulchEffect effect in record.mulches)
        {
            if (effect == null) continue;
            effect.AttachTo(revived);
            revived.mulches.Add(effect);
            effect.Activate();
        }
        record.mulches = null;
        RaiseChanged();
    }

    // ── hooks ───────────────────────────────────────────────────────────────

    public void NotifyWaveStarted(int wave)
    {
        foreach (MulchEffect effect in AllEquipped())
            effect.OnWaveStarted(wave);
    }

    public void NotifyWaveEnded(int wave)
    {
        foreach (MulchEffect effect in AllEquipped())
            effect.OnWaveEnded(wave);
    }

    // called by Plant.GenerateSun with the sun actually banked
    public static void NotifySunGenerated(Plant plant, int amount, bool fromKill)
    {
        if (plant == null || plant.mulches.Count == 0) return;
        // a snapshot in the same order, since an effect can change what's equipped. pooled, not a
        // new list per sun (alchemy pays sun on dot ticks); a sun event inside an effect's hook
        // (solar flare setting off alchemy) gets a list of its own
        List<MulchEffect> effects = UnityEngine.Pool.ListPool<MulchEffect>.Get();
        effects.AddRange(plant.mulches);
        try
        {
            for (int i = 0; i < effects.Count; i++)
                effects[i]?.OnSunGenerated(amount, fromKill);
        }
        finally
        {
            UnityEngine.Pool.ListPool<MulchEffect>.Release(effects);
        }
    }

    // a copy, since an effect reacting to a hook can change what's equipped
    private static List<MulchEffect> AllEquipped()
    {
        List<MulchEffect> result = new List<MulchEffect>();
        foreach (Plant plant in Plant.allPlants)
            if (plant != null && plant.IsAlive)
                foreach (MulchEffect effect in plant.mulches)
                    if (effect != null) result.Add(effect);
        return result;
    }

    // per plant values the rest of the game reads, so it never has to know about mulches
    public static float SlowBonusFrom(Entity source)
    {
        if (source is not Plant plant) return 0f;
        // every slow it makes stronger, counted for hinder's tooltip
        if (plant.mulchSlowBonus > 0f)
            foreach (MulchEffect effect in plant.mulches)
                if (effect is SlowBonusMulchEffect hinder) hinder.CountSlow();
        return plant.mulchSlowBonus;
    }
    // reaction adept: a primer this plant lands starts the insect's element cooldown that share of it shorter, its copies' shares
    // added up (Tommy, 2026-12-27: "it seems that this interferes with the internal cooldown reduction mulch, can we change that
    // to make it % instead?": it took seconds off, which left nothing of the Poison Shroom's 4 second one)
    public static float PrimerCooldown(float cooldown, Entity source)
    {
        if (source is not Plant plant) return cooldown;
        float reduced = cooldown * (1f - Mathf.Clamp01(plant.mulchPrimerCooldownReduction));
        // the seconds it cut, shared between its reaction adept copies for their tooltips
        float cut = cooldown - reduced;
        if (cut > 0f && plant.mulchPrimerCooldownReduction > 0f)
            foreach (MulchEffect effect in plant.mulches)
                if (effect is PrimerCooldownMulchEffect adept)
                    adept.CountPrimer(cut * adept.Applied / plant.mulchPrimerCooldownReduction);
        return reduced;
    }
    // inflammable: how much faster the Burns this plant causes tick (0.5 = 50%), read as each Burn lands
    public static float BurnTickSpeedFrom(Entity source)
    {
        float bonus = 0f;
        if (source is Plant plant && plant != null)
            foreach (MulchEffect effect in plant.mulches)
                if (effect is InflammableMulchEffect inflammable) bonus += inflammable.TickSpeed;
        return bonus;
    }

    // inflammable: the part of a Burn tick its faster ticks added, shared between its copies for their tooltips
    public static void NotifyFasterBurn(Entity source, float extraDamage)
    {
        if (extraDamage <= 0f || !(source is Plant plant) || plant == null) return;
        float total = BurnTickSpeedFrom(plant);
        if (total <= 0f) return;
        foreach (MulchEffect effect in plant.mulches)
            if (effect is InflammableMulchEffect inflammable) inflammable.CountExtra(extraDamage * inflammable.TickSpeed / total);
    }

    // plague bearer: the copy on a living plant that spreads its Poisoned, the highest rarity one when
    // it has several (proposal), null for none
    public static PlagueBearerMulchEffect PlagueBearerOf(Entity source)
    {
        if (!(source is Plant plant) || plant == null || !plant.IsAlive) return null;
        PlagueBearerMulchEffect best = null;
        foreach (MulchEffect effect in plant.mulches)
            if (effect is PlagueBearerMulchEffect plague && (best == null || plague.Rarity > best.Rarity)) best = plague;
        return best;
    }

    // botanical alchemy (Tommy, 2026-11-23): one event of an elemental reaction pays the plant that
    // applied it, at most BotanicalAlchemyMulchData.MaxEventsPerReaction times per reaction on one
    // insect, counted on the reaction's own effect (StatusEffect.alchemyPayouts, back to 0 when the
    // reaction is refreshed). payer is the plant the code credits as the reaction's source
    public static void ReactionEvent(StatusEffect reaction, Entity payer, Vector3 at)
    {
        if (reaction == null) return;
        PayReaction(payer, at, ref reaction.alchemyPayouts);
    }

    // the same for a burst with no effect of its own to count on (Germinate's bloom, Windshear's
    // blast): count is that burst's own. true when it paid. the count goes up before any Sun is made,
    // and the Sun itself is queued: making Sun can hit insects again (Solar Flare), and a hit can pay
    // again (Brittle, Fracture), so paying straight away would nest call inside call until the stack
    // ran out. queued payouts are made one after another instead (FlushAlchemySun)
    public static bool PayReaction(Entity payer, Vector3 at, ref int count)
    {
        if (count >= BotanicalAlchemyMulchData.MaxEventsPerReaction) return false;
        if (!(payer is Plant plant) || plant == null || !plant.IsAlive) return false;
        int sun = 0;
        foreach (MulchEffect effect in plant.mulches)
            if (effect is BotanicalAlchemyMulchEffect alchemy) sun += alchemy.SunPerEvent;
        if (sun <= 0) return false;
        count++;
        alchemySunQueue.Add((plant, sun, at));
        if (!alchemyPaying) FlushAlchemySun();
        return true;
    }

    private static readonly List<(Plant plant, int sun, Vector3 at)> alchemySunQueue = new List<(Plant, int, Vector3)>();
    private static bool alchemyPaying;

    private static void FlushAlchemySun()
    {
        alchemyPaying = true;
        try
        {
            // payouts queued while this runs are added to the end and made in the same loop
            for (int i = 0; i < alchemySunQueue.Count; i++)
            {
                (Plant plant, int sun, Vector3 at) = alchemySunQueue[i];
                if (plant == null || !plant.IsAlive) continue;
                int made = plant.GenerateSun(sun, at);
                foreach (MulchEffect effect in plant.mulches)
                    if (effect is BotanicalAlchemyMulchEffect alchemy) alchemy.CountEvent((float)made * alchemy.SunPerEvent / sun);
            }
        }
        finally
        {
            alchemySunQueue.Clear();
            alchemyPaying = false;
        }
    }

    // rejuvenator: regeneration a plant receives heals it this much
    public static float RegenerationReceivedFactor(Entity target) =>
        target is Plant plant ? Mathf.Max(0f, 1f + plant.mulchRegenerationBonus) : 1f;

    // wisdom leaf: the extra share of exp a plant type earns this level, every wisdom leaf on a
    // living plant of that type added together (read at level end, Plant.CommitPendingExpToSave)
    public static float WisdomBonusFor(string plantName)
    {
        float total = 0f;
        foreach (Plant plant in Plant.allPlants)
        {
            if (plant == null || !plant.IsAlive || plant.data == null || plant.data.plantName != plantName) continue;
            foreach (MulchEffect effect in plant.mulches)
                if (effect is WisdomLeafMulchEffect wisdom) total += wisdom.Bonus;
        }
        return total;
    }

    // ── drops ───────────────────────────────────────────────────────────────

    // Rare Item Drop Rate to the bonus it gives on the Rare and Epic weights: a plain percent, 25 is +25%
    public static float DropRateBonus(float percent) => percent > 0f ? percent / 100f : 0f;

    // a kill's drop chance: the base plus the participants' Mulch Drop Rate, in percentage points
    public float KillDropChance(DropCredit credit) =>
        Registry == null ? 0f : Mathf.Clamp01(Registry.baseDropChance + (credit != null ? credit.mulchDropRate / 100f : 0f));

    // every enemy insect counts under the wave it spawned in (SpawnManager.Spawn the moment it's made,
    // otherwise Insect.Start: companions and a queen's babies)
    public void RegisterInsect(Insect insect)
    {
        if (insect == null || insect.team == Team.Friendly || insect.mulchCounted) return;
        int wave = insect.Wave;
        insect.mulchWave = wave;
        insect.mulchCounted = true;
        aliveByWave[wave] = (aliveByWave.TryGetValue(wave, out int n) ? n : 0) + 1;
    }

    // an enemy insect died (Insect.Kill, or turned by hypnosis): its own drop roll, then the wave count
    public void NotifyInsectDied(Insect insect, Entity source)
    {
        if (insect == null || !insect.mulchCounted) return;
        DropCredit credit = CreditFor(insect, source as Plant);
        RollKillDrop(insect, credit);
        InsectGone(insect, credit, false, true);
    }

    // an enemy insect reached the end of the path. it never rolls a drop of its own, but if it was
    // its wave's last insect the guaranteed mulch pops out of it and hops back onto the map
    public void NotifyInsectLeaked(Insect insect)
    {
        if (insect == null || !insect.mulchCounted) return;
        InsectGone(insect, null, true, true);
    }

    // an insect destroyed without dying or leaking: it just stops counting. never spawns anything,
    // since this can run while a scene is unloading
    public void NotifyInsectDestroyed(Insect insect)
    {
        if (insect == null || !insect.mulchCounted) return;
        InsectGone(insect, null, false, false);
    }

    private void InsectGone(Insect insect, DropCredit credit, bool leaked, bool mayDrop)
    {
        insect.mulchCounted = false;
        int wave = insect.mulchWave;
        aliveByWave[wave] = Mathf.Max(0, (aliveByWave.TryGetValue(wave, out int n) ? n : 0) - 1);
        lastExit[wave] = (insect.transform.position, credit, leaked);
        if (mayDrop) TryGuaranteedDrop(wave);
    }

    // ProceduralLevel, right after a wave's spawning finishes. the last wave never guarantees one
    public void NotifyWaveSpawningDone(int wave, bool lastWave)
    {
        spawningDone.Add(wave);
        if (lastWave) { guaranteedHandled.Add(wave); return; }
        TryGuaranteedDrop(wave);
    }

    private void TryGuaranteedDrop(int wave)
    {
        if (!spawningDone.Contains(wave) || guaranteedHandled.Contains(wave)) return;
        if (aliveByWave.TryGetValue(wave, out int alive) && alive > 0) return;
        if (!lastExit.TryGetValue(wave, out var exit)) return;
        guaranteedHandled.Add(wave);

        MulchItem item = RollItem(exit.credit, false);
        if (item != null) MulchDrop.Spawn(item, exit.position, exit.leaked);
        NotifyKillDrop(exit.credit, item, false);

        // clean garden: every Nth wave also drops an Epic mulch, on top of the usual one (Tommy,
        // 2026-11-22; it used to make the usual one Epic instead)
        int epicEvery = FertilizerManager.EpicMulchEveryWaves;
        if (epicEvery > 0 && wave > 0 && wave % epicEvery == 0)
        {
            MulchItem epic = RollItem(exit.credit, true);
            if (epic != null) MulchDrop.Spawn(epic, exit.position, exit.leaked);
        }
    }

    private void RollKillDrop(Insect insect, DropCredit credit)
    {
        if (Registry == null) return;
        killsSinceDrop++;
        float chance = KillDropChance(credit);
        bool pity = Registry.pityKills > 0 && killsSinceDrop >= Registry.pityKills;
        if (!pity && Random.value >= chance) return;
        killsSinceDrop = 0;
        MulchItem item = RollItem(credit, false);
        if (item != null) MulchDrop.Spawn(item, insect.transform.position, false);
        NotifyKillDrop(credit, item, !pity);
    }

    // four-leaf clover and scavenger count the drops their plant's kills and assists bring
    private static void NotifyKillDrop(DropCredit credit, MulchItem item, bool fromChance)
    {
        if (credit == null || item == null) return;
        foreach (Plant plant in credit.plants)
        {
            if (plant == null || plant.mulches.Count == 0) continue;
            foreach (MulchEffect effect in new List<MulchEffect>(plant.mulches))
                effect?.OnKillDrop(item, fromChance);
        }
    }

    // which mulch and at what rarity. only mulches the loadout can use (MulchData.CanDropFor:
    // their condition, like hinder needing a plant that slows). credit: the kill's participants, null for none
    public MulchItem RollItem(DropCredit credit, bool forceEpic)
    {
        if (Registry == null || Registry.mulches == null) return null;

        MulchTier rarity = MulchTier.Epic;
        if (!forceEpic)
        {
            float rareBoost = 1f + DropRateBonus(credit != null ? credit.rareItemDropRate : 0f);
            float common = Mathf.Max(0f, Registry.rarityWeights.common);
            float rare = Mathf.Max(0f, Registry.rarityWeights.rare) * rareBoost;
            float epic = Mathf.Max(0f, Registry.rarityWeights.epic) * rareBoost;
            float roll = Random.Range(0f, common + rare + epic);
            rarity = roll < common ? MulchTier.Common : roll < common + rare ? MulchTier.Rare : MulchTier.Epic;
        }

        int wavesLeft = WavesLeft();
        List<PlantData> loadout = FertilizerManager.GetCurrentLoadout();
        List<MulchData> pool = new List<MulchData>();
        float total = 0f;
        foreach (MulchData data in Registry.mulches)
        {
            if (data == null || !data.CanDropFor(wavesLeft, loadout)) continue;
            pool.Add(data);
            total += Mathf.Max(0f, data.dropWeight);
        }
        if (total <= 0f) return null;

        float pick = Random.Range(0f, total);
        MulchData chosen = null;
        foreach (MulchData data in pool)
        {
            chosen = data;
            pick -= Mathf.Max(0f, data.dropWeight);
            if (pick <= 0f) break;
        }
        return chosen != null ? new MulchItem(chosen, rarity) : null;
    }

    public static int WavesLeft()
    {
        LevelConfig config = ProceduralLevel.CurrentConfig;
        int wave = GameManager.instance != null ? GameManager.instance.currentWave : 0;
        return config != null ? config.maxWaves - wave : int.MaxValue;
    }

    // clicking a ground drop: the slot it goes into (it's there at once, the bar just shows it once
    // the drop has flown in), or -1 (and the drop stays) when the inventory is full
    public int TryCollect(MulchItem item)
    {
        int slot = AddToInventorySlot(item);
        if (slot >= 0)
        {
            TutorialManager.instance?.NotifyEvent(TutorialEvents.CollectMulch);
            TutorialManager.instance?.NotifyEvent(TutorialEvents.TakeMulch);
        }
        return slot;
    }

    // the first time a drop appears in level 1, the mulch tutorial explains picking it up, equipping
    // and selling, with the game paused like the other level 1 tutorials (the drop's own clock is
    // frozen meanwhile)
    public static void OnDropSpawned()
    {
        if (ProceduralLevel.CurrentConfig == null || ProceduralLevel.CurrentConfig.levelNumber != 1) return;
        if (TutorialManager.instance != null && GameManager.instance != null
            && TutorialManager.instance.TryShow(TutorialIds.Level1FirstMulch, TutorialContent.Level1FirstMulch,
                TutorialSpeaker.AcornKnight, () => GameManager.instance.SetPause(false)))
            GameManager.instance.SetPause(true);
    }

    // ── dev menu ────────────────────────────────────────────────────────────

    public bool DebugGive(MulchData data, MulchTier rarity)
    {
        if (data == null) return false;
        MulchItem item = new MulchItem(data, rarity);
        if (AddToInventory(item)) return true;
        Vector3 at = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
        at.z = 0f;
        MulchDrop.Spawn(item, at, false);
        return false;
    }
}
