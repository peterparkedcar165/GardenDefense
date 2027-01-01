// actual tutorial copy, grouped by id - one TutorialPage per page, shown and advanced in order by
// TutorialPopupUI. a page with no waitForEventId advances on click like normal; a page with one
// set stays up without consuming clicks until TutorialManager.NotifyEvent fires that id from
// wherever that action actually happens (see TutorialEvents, and the call sites in
// LoadoutSelectionUI). referenced from wherever TutorialManager.TryShow is called (see
// ProceduralLevel.Start for level1's)
public static class TutorialContent
{
    public static readonly TutorialPage[] Level1PlantSelection =
    {
        new TutorialPage("Hi! Nice to meet you, I'm the <b><color=green>Acorn Knight</color></b>. I'm here to help you learn how to play the game!"),
        new TutorialPage("First, let's learn how to select a plant."),
        new TutorialPage("Hover over me in the <b>Available Plants</b> section. You should get a preview of what I'm able to do!\n\nThen, click on me to select me. Once that's done, I'll move up to the <b>Current Loadout</b> section.", TutorialEvents.SelectAcornKnightSlot),
        new TutorialPage("Great! Now that I'm selected, click on the <b>Next</b> button.", TutorialEvents.ClickConfirmButton),
    };

    public static readonly TutorialPage[] Level1FertilizerSelection =
    {
        new TutorialPage("After choosing your team of plants, you get to pick one <b>Fertilizer</b> which grants you a bonus that can change the way a level plays out!"),
        new TutorialPage("Select the <b>Fertilizer</b> you wish to benefit from!", TutorialEvents.SelectFertilizer),
    };

    public static readonly TutorialPage[] Level1StartLevel =
    {
        new TutorialPage("Now that the level has started, you can see the selected plants in the top right corner of the screen."),
        new TutorialPage("Click on me (or Press <b>1</b>) , that'll select me.\n\nThen, place me on any <b><color=#8B4513>Dirt</color></b> tile on the map!", TutorialEvents.PlaceAcornKnightOnDirt), // here, the player is expected to select the acorn knight , and place it on any dirt tile in the map, once that's done, jump to next tutorial text
        new TutorialPage("<b>Hold on, my mistake!</b> You shouldn't place me on a <b><color=#8B4513>Dirt Tile</color></b>!\n\nClick on the <b>Shovel</b> on the right side of the screen, and then select the <b><color=green>Acorn Knight</color></b> you just placed on the <b><color=#8B4513>Dirt Tile</color></b>!", TutorialEvents.UprootAcornKnightFromDirt), // here, the player is expected to select the shovel, and then remove the acorn from the field, once thats done, move to next
        new TutorialPage("When you <b>Shovel</b> a plant, you get a <b>50% refund</b> of all the <b>Sun</b> spent on it. However, since we're still in the <b>Setup Phase</b>, you get <b>100%</b>.\n\nNow select me once again (or Press <b>1</b>), and place me on a <b><color=green>Grass Tile</color></b>!", TutorialEvents.PlaceAcornKnightOnGrass), // player is expected to select the acorn knight again, and then place it on a grass tile
        new TutorialPage("Awesome! So, since I'm a <b><color=green>Grass</color></b> element plant, I can be placed on <b><color=green>Grass Tiles</color></b>.\nOn top of that, we <b><color=green>Grass</color></b> element plants get a bonus point in our <b>Special Tree</b> which increases the effectiveness of what makes us unique!"),
        new TutorialPage("Wonderful, now we're ready to start the level! Click on the <b>START</b> button at the bottom right of your screen (or press <b>Space</b>) to begin!", TutorialEvents.ClickStartLevelButton),
    };

    public static readonly TutorialPage[] Level1PlantInfo =
    {
        new TutorialPage("For more information on what I can do, click on the placed <b><color=green>Acorn Knight</color></b>.", TutorialEvents.ClickPlacedAcornKnight), // the player is expected to click on the acorn knight placed then next tutorial proceeds
        new TutorialPage("You can hover over my portrait to see my <b>General Information</b>", TutorialEvents.HoverPlantInfoIcon), // the player is expected to hover over the acorn knight's icon in the plant info panel then next tutorial proceeds
        new TutorialPage("On the right side of that, you can see my <b>Basic Combat Stats</b> and if you hover over it, you'll be able to see additional details regarding my stats.\nYou could also see active <b>Status Effects</b>! Except, I don't have any right now so you won't see anything. Ha!", TutorialEvents.HoverStatsPanel), // the player is expected to hover over the statspanel then next tutorial proceeds
        new TutorialPage("Below that, you'll see the <b>Attack</b>, <b>Special</b> and <b>Skill</b> paths! Hover over any of them to see that intricacies of what I have to offer!", TutorialEvents.HoverPlantPath), // the player is expected to hover over either the attack, or passive, or skill tree, once at least one is done, proceed tutorial
        new TutorialPage("I notice that you have enough <b>Sun</b> to upgrade something! Let's upgrade the <b>Attack</b> tree by clicking on the <b>upgrade</b> button next to the <b>Attack</b> tree!", TutorialEvents.UpgradeAcornAttackPath), // the player is expected to upgrade the attack path, once done, proceed tutorial, during this time, CANNOT upgrade anything else.
        new TutorialPage("Great! Now that the <b>Attack</b> tree is upgraded, I'm a little bit more powerful!\n\nIf you look below, you'll notice that the <b>Special Tree</b> has an extra level. Remember? It's because you placed me on a <b><color=green>Grass Tile</color></b>!"), // player can click on the panel to close the tutorial.
    };

    // shown the first time a mulch drops in level 1 (MulchManager.OnDropSpawned), game paused.
    // page 3 waits for the player to take the drop (TutorialEvents.TakeMulch: clicked or dragged
    // into the bag, or dragged onto a plant); a drop can be taken mid hop, so pausing doesn't block it
    public static readonly TutorialPage[] Level1FirstMulch =
    {
        new TutorialPage("Insects sometimes drop <b>Mulches</b> when slain!\n\nThese are little bags with cute glitter around them."),
        new TutorialPage("<b>Mulches</b> are going to be your friends in the garden, they grant a plant various bonuses that could really help them defend your garden!\n\nYou can hover over them to see what kind of bonus they can provide."),
        new TutorialPage("Click on it to add it in your <b>Mulch Inventory</b>, or you could actually drag it on your plant!\n\nYour inventory will serve as storage for mulches you wish to save or to use later in the level.", TutorialEvents.TakeMulch), // here, the player is expected to either click on the mulch to add it to the inventory OR drag it to a plant OR the inventory.
        new TutorialPage("<b>BUT</b>! You should know that the mulches don't carry over from level to level!"),
        new TutorialPage("A plant can hold up to <b>6</b> mulches, and so can you. Two <b>identical</b> mulches of the same rarity will <b>merge</b> into a stronger one.\n\nIf a mulch seems uninteresting, right click on it to sell it! You can only sell mulches that are in <b>your</b> inventory."),
    };

    public static readonly TutorialPage[] Level1SoldierAntAppears = // player is not expected to do anything, but simply read the tutorial and click to proceed, but the game is paused and non-unpausable while this tutorial holds active
    {
        new TutorialPage("So this is a <b>Soldier Ant</b>. It's a tougher variant of an ant that's like suuuuuper duuuuper bulky and takes reduced damage from <color=#A0522D><b>Physical</b></color> AND <b><color=green>Grass</color></b> attacks!\n\nI'm not really the best plant to fight this ant."),
        new TutorialPage("They're also mildly <b><color=#A0522D>aggressive</color></b>, meaning that they walk off the path to attack us!"),
        new TutorialPage("Here's where I shine! So, you know how every plant has a Special?\n\nYeah, well mine allows me to raise my buckler, entering a <color=orange><b>Guard Stance</b></color> whenever I sense that an insect sees me as their target!"),
        new TutorialPage("While I'm holding up my buckler, I have increased <b><color=#00CED1>Armor</color></b>, and my attacks change to a <b>Buckler Bash</b>, which doesn't benefit from my <b><color=green>Attack Damage</color></b>, but rather my <b><color=#00CED1>Armor</color></b>!"),
        new TutorialPage("So, when the <b>Soldier Ant</b> attacks a plant, he hits once, then continues on its way.\nAnother cool thing about my <b>Special</b> is that insects that target me won't leave after hitting me. I'm able to hold their attention while other plants tear them down!"),
    };

    // triggers the moment the player enters level 2's setup phase (the initial pre-level
    // fertilizer selection), same hook point as Level1StartLevel - see FertilizerSelectionUI
    
    public static readonly TutorialPage[] Level2StartLevel =
    {
        new TutorialPage("Hiya! I'm the <b><color=orange>Sunflower</color></b>. I'm happy to meet you!"),
        new TutorialPage("Click on me (or press <b>{slot:Sunflower}</b>), that'll select me.\n\nThen, place me on any <b><color=#8B4513>Dirt Tile</color></b> on the map!", TutorialEvents.PlaceSunflowerOnDirt), // player is expected to select the sunflower and place her on any dirt tile, once done, proceed tutorial
        new TutorialPage("See, unlike the <b><color=green>Acorn Knight</color></b>, I'm a <b><color=orange>Fire</color></b> plant, so I can't be placed on <b><color=green>Grass Tiles</color></b>.\n\nWe <b><color=orange>Fire</color></b> plants do however benefit from a <b><color=orange>Sunny Weather</color></b>. So, we get an extra <b>Special</b> point whenever we're exposed to the <b><color=orange>sun</color></b>!"),
        new TutorialPage("I can help you defend the garden in many ways!\n\nMy fireballs deal <color=orange><b>Fire</b></color> <color=#FFB6C1><b>Magic Damage</b></color>, so I'm really the perfect solution to the tough <b>Soldier Ants</b>!"),
        new TutorialPage("As for my <b>Special</b>, I produce <b><color=orange>Sun</color></b> as time passes, so you'll be able to place and upgrade more plants as long as I'm on the field!\n\nLanding shots with my fireballs also <b>reduces</b> the cooldown on my <b><color=orange>sun</color></b> generation!"),
        new TutorialPage("And finally my <b>Skill</b> allows me to gather fire energy and shoot down a <color=orange><b>Sunray</b></color>, a beam that deals continuous <color=orange><b>Fire</b></color> damage!"), // player can click on the panel to close the tutorial.
    };

    // triggers the moment any plant inflicts an elemental primer on an insect for the first
    // time (see ElementalDebuff.OnApply) - purely informational, no action required
    public static readonly TutorialPage[] Level2Primers =
    {
        new TutorialPage("Notice the elemental icon above that insect? That means it's being <b>primed</b> with an <b>Elemental Debuff</b>!\n\nIf another elemental attack lands on it while primed, it triggers an <b>Elemental Reaction</b>!"),
        new TutorialPage("In our case, whenever <b><color=green>Grass</color></b> comes in contact with <color=orange><b>Fire</b></color>, it starts a <color=orange><b>Burn</b></color> effect on the target, dealing <color=#FFB6C1><b>Magic</b></color> <color=orange><b>Fire</b></color> damage over time!"), // player can click on the panel to close the tutorial.
    };

    // triggers the moment the player enters level 3's setup phase (the initial pre-level
    // fertilizer selection), same hook point as Level1StartLevel/Level2StartLevel - see
    // FertilizerSelectionUI
    public static readonly TutorialPage[] Level3StartLevel =
    {
        new TutorialPage("Hi! I'm <b><color=#3399FF>Waterlily</color></b>, soooo nice to meet you!"),
        new TutorialPage("Click on me (or press <b>{slot:Waterlily}</b>), that'll select me.\n\nThen, place me on any <b><color=#4FC3F7>Water</color></b> tile on the map!\n\nYup, I'm an <b><color=#4FC3F7>aquatic</color></b> plant so I can only be placed on <b><color=#4FC3F7>Water</color></b>.", TutorialEvents.PlaceWaterlilyOnWater), // player is expected to select the waterlily and place her on any water tile, once done, proceed tutorial
        new TutorialPage("I shoot slow-moving bubbles that deal <color=#4FC3F7><b>Water</b></color> <b><color=#FFB6C1>Magic Damage</color></b> to insects in an area around the impact!"),
        new TutorialPage("My <b>Special</b> makes it so that my attacks inflict <b><color=#4FC3F7>Soaked</color></b> on insects, which <b><color=#87CEEB>Slows</color></b> them down but also <b>grounds</b> flying insects!"),
        new TutorialPage("My <b>Skill</b> lets me shoot a huge bubble that deals damage and traps insects in place while keeping them airborne!"), // player can click on the panel to close the tutorial.
    };

    // level 1, from 4 seconds into wave 3, once there is an Acorn Knight whose skill is still locked and
    // enough sun to unlock it (see ProceduralLevel.Update), game paused. until then level 1 keeps every
    // skill locked (TutorialManager.Level1SkillLocked). page 1 waits for the unlock, page 2 for the
    // thrown shield to land: the game runs from the throw until it lands (AcornKnight)
    public static readonly TutorialPage[] Level1UseSkillForTheFirstTime =
    {
        new TutorialPage("Things are about to get rough.\n\nAll plants also have a <b>Skill</b>, but they need to be unlocked, so you just gotta click on the vines to unlock my <b>Skill</b>.", TutorialEvents.UnlockAcornSkill), // here, the player is expected to click on the skill unlock vines to unlock the skill. note that before this tutorial, the player should NOT be able to unlock the skill.
        new TutorialPage("You can cast my <b>Skill</b> by clicking on me, then clicking on the <b>Skill Icon</b> or just by <b>Pressing \"Q\"</b> as a shortcut, then you'll have to aim and click with your mouse to cast it!", TutorialEvents.AcornShieldLanded), // here, the player is expected to cast the acorn skill. the game runs from the cast until the shield lands (AcornKnight), then pauses again for page 3
        new TutorialPage("My <b>Skill</b> allows me to throw my buckler in a straight line, dropping on the ground when it reaches the destination or it hits an insect. It deals damage, and <b>stuns</b> for a little bit, but it stays on the ground, blocking the path, so insects have no choice but to munch on my buckler."), // shown once the thrown shield has landed on the ground
        new TutorialPage("I just won't be able to hold a <color=orange><b>Guard Stance</b></color> while my buckler is on the floor, so I will be vulnerable. Just remember that...\n\n\nPlease."),
        new TutorialPage("(placeholder) See the <b>AUTO</b> button next to the <b>Sun</b> count? While it's on, we plants cast our skills by ourselves. You can still cast any skill yourself, anytime!"), // placeholder (2026-12-24, GD - Auto Cast Prompt): points at the Auto Cast button, left of the Sun count. Tommy writes the real line in the Tutorial Popup Editor
    };

    // the first time a Waterlily puts a Water primer on an insect, 1 second after it lands (see
    // ElementalDebuff.OnApply), game paused. click through pages only
    public static readonly TutorialPage[] Level3WaterPrimer =
    {
        new TutorialPage("Just like the other plants, my attacks also apply a <b><color=#4FC3F7>Water</color></b> <b>primer</b> to react with the other elements!"),
        new TutorialPage("Whenever <b><color=#4FC3F7>Water</color></b> reacts with <b><color=green>Grass</color></b>, it <b><color=green>Germinates</color></b> for a few seconds, then blooms, dealing <b><color=green>Grass</color></b> <b><color=#A0522D>Physical Damage</color></b> in an area.\n\nWhenever it reacts with <b><color=orange>Fire</color></b>, it <b><color=#4FC3F7>Steams</color></b>, reducing <b><color=orange>Fire Resistance</color></b>, <b><color=#4FC3F7>Water Resistance</color></b>, and <b><color=#FF6B81>Healing Received</color></b> on the affected insect."),
    };

    // the introduction of every plant unlocked after the Waterlily (Tommy, 2026-12-27: "for every plant that is unlocked, we
    // should make a new tutorial, please make one for each plant that still hasn't gotten one yet"), shown the first time the
    // plant is brought to a level (PlantTutorials), in the order they unlock. page 2 waits for the plant to be placed.
    // {slot} becomes the key that picks the plant, {tile} a tile it can be placed on in this level. the words are Claude's
    // (proposal), written from what each plant does in the code
    public static readonly TutorialPage[] PlantRhodiola =
    {
        new TutorialPage("Oh, hello there, dear! I'm <b><color=green>Rhodiola Rosea</color></b>.\n\nI wander the forest, looking after plants in need."),
        new TutorialPage("Click on me (or press <b>{slot}</b>), then place me on any {tile} on the map!\n\nSomewhere close to the other plants, please, so I can reach them.", TutorialEvents.PlaceThisPlant),
        new TutorialPage("My magic drains the life out of insects, dealing <b><color=green>Grass</color></b> <b><color=#FFB6C1>Magic Damage</color></b> and healing me a little with every hit."),
        new TutorialPage("My <b>Special</b> turns that healing into <b><color=#FFD700>Golden Sap</color></b>, and I save it up for my friends!\n\nWhenever a plant near me gets badly hurt, I stop attacking and spend my <b><color=#FFD700>Golden Sap</color></b> to heal it."),
        new TutorialPage("And if one of us falls... don't worry. My <b>Skill</b> brings a fallen plant back to life right where it stood, with all of its <b>Mulches</b>!\n\nJust look for the sparkles on the ground."),
    };

    public static readonly TutorialPage[] PlantPoisonShroom =
    {
        new TutorialPage("No need to say anything, I already know what you're thinking.\n\nYou're wondering who I am. I'm the <b><color=purple>Poison Shroom</color></b>, and I read minds."),
        new TutorialPage("Click on me (or press <b>{slot}</b>), then place me wherever you like!\n\nI float, so any free tile will do, even <b><color=#4FC3F7>Water</color></b>. Just not the path.", TutorialEvents.PlaceThisPlant),
        new TutorialPage("Oh, and I'm a <b><color=#7FD8BE>Unique</color></b> plant, so there can only be one of me in your garden at a time.\n\nWe <b><color=purple>Poison</color></b> plants also love the <b>moonlight</b>: on a clear night, we get an extra <b>Special</b> point!"),
        new TutorialPage("I attack the mind of one insect at a time, dealing <b><color=purple>Poison</color></b> <b><color=#FFB6C1>Magic Damage</color></b>.\n\nI can feel where they are, so hiding behind obstacles won't save them from me!"),
        new TutorialPage("My <b>Special</b> leaves <b><color=purple>Neurotoxin</color></b> in their heads, which keeps hurting them for a while. The more <b><color=red>Health</color></b> they have left, the more it hurts!\n\nAnd when an insect dies with it, it spreads to the next one nearby."),
        new TutorialPage("And my <b>Skill</b>? I take over an insect's mind, <b>for good</b>! It turns around and fights for us, all the way back to where it came from. Then it's gone."),
    };

    public static readonly TutorialPage[] PlantCalendula =
    {
        new TutorialPage("Oh, hello! I'm <b><color=orange>Calendula</color></b>. I come from a gloomy forest, where my lantern is the only light around."),
        new TutorialPage("Click on me (or press <b>{slot}</b>), then place me on any {tile} on the map!\n\nThe darker the spot, the better. I'll light it right up!", TutorialEvents.PlaceThisPlant),
        new TutorialPage("I blow golden flames at the insects in front of me, dealing <b><color=orange>Fire</color></b> <b><color=#FFB6C1>Magic Damage</color></b> to all of them at once."),
        new TutorialPage("When it gets dark, most plants only notice insects that are close to them, or standing in the light.\n\nThat's where my <b>Special</b> comes in: my lantern lights up everything around me, so the others can see what they're shooting at!"),
        new TutorialPage("One of my <b><color=#FFD700>Golden Wisps</color></b> always watches over me, too. It gives me <b><color=#FF69B4>Magic Armor</color></b>, and if an insect hurts me with <b><color=#FFB6C1>Magic Damage</color></b>, it strikes right back!"),
        new TutorialPage("My <b>Skill</b> sends a <b><color=#FFD700>Golden Wisp</color></b> to a friend! For a while, that plant attacks faster, shines as bright as I do, and its single target attacks deal some extra <b><color=orange>Fire</color></b> damage!"),
    };

    // her kit since 2026-12-30 (GD - Iris Paladin Prompt): the wording is Claude's
    public static readonly TutorialPage[] PlantIris =
    {
        new TutorialPage("Hey there! I'm the <b><color=#4FC3F7>Guardian Iris</color></b>. I'm a paladin, so I stand between my friends and whatever wants to take a bite out of them!"),
        new TutorialPage("Click on me (or press <b>{slot}</b>), then place me on any {tile} on the map!\n\nRight next to some <b><color=#4FC3F7>Water</color></b> would be lovely.", TutorialEvents.PlaceThisPlant),
        new TutorialPage("See, we <b><color=#4FC3F7>Water</color></b> plants get an extra <b>Special</b> point when we're in or right next to <b><color=#4FC3F7>Water</color></b>. A bit of <b>Rain</b> does the trick, too!"),
        new TutorialPage("I don't attack anyone. Click on me, press <b><color=#4FC3F7>Protect</color></b>, and pick a plant close by: I'll walk over and stand right in front of it!\n\nI can't jump, so it has to be on the same ground as I am."),
        new TutorialPage("While I guard a plant, I take part of every hit meant for it. And whoever bites my shield gets hit right back!\n\nIf I get badly hurt, I go home to rest, and then I come back."),
        new TutorialPage("I make <b><color=orange>Sun</color></b> as time passes, too, and every blow I take for a friend makes the next batch come sooner!"),
        new TutorialPage("My <b>Skill</b> puts a <b>Shield</b> on me and on the friend I'm guarding! While it lasts, I heal twice as fast, and <b><color=orange>Fire</color></b> hurts us both less."),
    };

    public static readonly TutorialPage[] PlantDandelion =
    {
        new TutorialPage("Greetings! I'm the <b><color=#B2EBF2>Dandelion</color></b>, master wizard!\n\nWell... wizard's apprentice. But I'm getting really good at it!"),
        new TutorialPage("Click on me (or press <b>{slot}</b>), then place me on any {tile} on the map!\n\nIf it's on <b>high ground</b>, even better.", TutorialEvents.PlaceThisPlant),
        new TutorialPage("We <b><color=#B2EBF2>Wind</color></b> plants love the breeze up there. Standing on <b>high ground</b> gives us an extra <b>Special</b> point!"),
        new TutorialPage("My wand casts a beam that deals <b><color=#B2EBF2>Wind</color></b> <b><color=#FFB6C1>Magic Damage</color></b>, then leaps over to another insect nearby!"),
        new TutorialPage("And here's my favorite trick, my <b>Special</b>: when an insect shoots at a plant near me, I catch the shot in the air and send it right back, even stronger!\n\nI do need a few seconds between catches, though."),
        new TutorialPage("My <b>Skill</b> summons a <b>cyclone</b> that sucks insects in and carries them back the way they came! Bosses are too heavy for that, so it only <b><color=#87CEEB>slows</color></b> them down."),
    };

    // a sinister ice warlock (Tommy, 2026-12-28; he was shy before), and a kid, younger than the acorn knight (Tommy, the same day,
    // "considering he's so small"). the wording is Claude's
    public static readonly TutorialPage[] PlantSnowdrop =
    {
        new TutorialPage("I am <b><color=#00FFFF>Snowdrop</color></b>, warlock of the endless winter!\n\n...Why are you smiling? I'm not cute. I'm terrifying."),
        new TutorialPage("Click on me (or press <b>{slot}</b>), then place me on any {tile} on the map.\n\nThe cold will follow. It does what I say.", TutorialEvents.PlaceThisPlant),
        new TutorialPage("I hurl cursed snowballs at insects, dealing <b><color=#00FFFF>Ice</color></b> <b><color=#FFB6C1>Magic Damage</color></b>.\n\nMy <b>Special</b> also leaves a <b><color=#00FFFF>Snow Mark</color></b> on them. That means they're mine."),
        new TutorialPage("Every warlock needs a pact. Once there's another plant in the garden, click on me, then on the <b>Bond</b> button, and pick the plant that will be my partner.\n\nMy <b>partner</b>. Not my babysitter."),
        new TutorialPage("My partner goes after the marked insect first, and their hit shatters the <b><color=#00FFFF>Snow Mark</color></b> for a lot of extra damage.\n\nIt hits <b><color=#00CED1>Shields</color></b> twice as hard, too. Go on, <b>Snails</b>, hide. I love hide and seek."),
        new TutorialPage("And my <b>Skill</b>? My snowballs become an <b><color=#00FFFF>Ice Beam</color></b> for a while, and it strikes very, very fast.\n\nHeh heh... it's bedtime for them all."),
    };

    public static readonly TutorialPage[] PlantLeafAssassin =
    {
        new TutorialPage("Shh... quiet. They haven't seen me.\n\nI'm the <b><color=green>Leaf Assassin</color></b>. By the time an insect knows I'm here, it's over."),
        new TutorialPage("Click on me (or press <b>{slot}</b>), then place me on any {tile} on the map!\n\nIs another plant standing there already? Even better. I'll hide right beside it.", TutorialEvents.PlaceThisPlant),
        new TutorialPage("I'm a <b><color=#7FD8BE>Unique</color></b> plant, so there can only be one of me in the garden at a time. One is enough."),
        new TutorialPage("When insects on the ground come near my tile, I slip out onto the path and strike them with both blades.\n\nThey don't see me coming, and what doesn't see me takes <b><color=green>more damage</color></b>."),
        new TutorialPage("If a small eye opens over an insect, it has noticed me, and now it stops to fight back.\n\nThat's fine. I'm hard to hit, and nothing goes after me once I'm back on my tile."),
        new TutorialPage("Flying doesn't save them, either. Every few seconds my <b>Special</b> puts me behind the strongest one nearby, and my <b><color=green>Lethal Strike</color></b> drops it to the ground."),
        new TutorialPage("My <b>Skill</b> is <b><color=green>Thousand Cuts</color></b>. I vanish, and cut down one insect after another. Nothing can touch me until I'm done.\n\nAnd if you need me elsewhere, use my Move button. I'll run there."),
    };

    public static readonly TutorialPage[] PlantAloeVera =
    {
        new TutorialPage("Hi, sweetie! I'm <b><color=#4FC3F7>Aloe Vera</color></b>. Burns, bites, bruises... I'll patch you all right up!"),
        new TutorialPage("Click on me (or press <b>{slot}</b>), then place me on any {tile} on the map!\n\nClose to the others, so I can take good care of them.", TutorialEvents.PlaceThisPlant),
        new TutorialPage("<b><color=#E8D9A8>Sand</color></b> suits me just fine, but most plants can't live on it! Out in the desert, they'll need a <b>Flower Pot</b>.\n\nIt's on the right side of the screen (or press <b>F</b>). Place it on the map, then place a plant in it!"),
        new TutorialPage("It also gets really <b>hot</b> out there! Plants that warm up too much get <b><color=orange>Overheated</color></b>, and lose some of their <b><color=red>Max Health</color></b> and <b><color=#00CED1>Armor</color></b>.\n\nDon't you worry about me though, I'm made for this weather."),
        new TutorialPage("I toss droplets that burst where they land. Insects take <b><color=#4FC3F7>Water</color></b> <b><color=#FFB6C1>Magic Damage</color></b>, while plants get healed and cooled down!\n\nIf a plant near me is hurt, I always take care of it first."),
        new TutorialPage("My <b>Special</b> leaves a puddle where my droplets land. Plants standing in it keep healing and cooling down!"),
        new TutorialPage("And my <b>Skill</b> sends a big wave crashing forward! It pushes insects back, and heals every plant it washes over."),
    };

    public static readonly TutorialPage[] PlantSaguaro =
    {
        new TutorialPage("HOWDY.\n\nName's <b><color=green>Saguaro</color></b>. I'm the big honcho around here."),
        new TutorialPage("Click on me (or press <b>{slot}</b>), then place me on any {tile} on the map!\n\nRight next to the little ones, so I can keep an eye on them.", TutorialEvents.PlaceThisPlant),
        new TutorialPage("Heat? <b><color=#E8D9A8>Sandstorms</color></b>? Doesn't bother me one bit.\n\nThe little ones don't like it, though: a <b><color=#E8D9A8>Sandstorm</color></b> hurts them, and makes them miss now and then."),
        new TutorialPage("I swing my club at every insect in front of me. That's a lot of <b><color=purple>Poison</color></b> <b><color=#A0522D>Physical Damage</color></b>, and it <b><color=#FFD700>stuns</color></b> them for a moment, too."),
        new TutorialPage("My <b>Special</b>? Nobody picks on the little ones. When a plant right next to me takes <b><color=#A0522D>Physical Damage</color></b>, I take it instead, and whoever hits me gets hit right back.\n\nI also <b><color=green>Taunt</color></b> the insects around me, so they come to me first."),
        new TutorialPage("My <b>Skill</b>? I call it the <b>Home Run</b>. I slam the ground to knock insects up, then bat them right out of the park!"),
    };

    public static readonly TutorialPage[] PlantHolly =
    {
        new TutorialPage("Stay close to me and you'll be just fine! I'm <b><color=#00FFFF>Holly</color></b>, and keeping plants safe is what I do best."),
        new TutorialPage("Click on me (or press <b>{slot}</b>), then place me on any {tile} on the map!\n\nThe closer to the others, the better I can protect them.", TutorialEvents.PlaceThisPlant),
        new TutorialPage("A cold wind spins around me all the time, dealing <b><color=#00FFFF>Ice</color></b> <b><color=#FFB6C1>Magic Damage</color></b> to every insect inside of it."),
        new TutorialPage("My <b>Special</b> is called <b><color=#00FFFF>Snow Ward</color></b>. Plants in my wind slowly build up a <b><color=#00CED1>Shield</color></b>, stay cool in the heat, and don't feel a <b><color=#E8D9A8>Sandstorm</color></b> at all!\n\nSo go ahead, place the others close to me."),
        new TutorialPage("My <b>Skill</b> blows a <b>blizzard</b> toward wherever you aim. It hurts insects, and puts an even stronger <b><color=#00FFFF>Snow Ward</color></b> on every plant inside of it!"),
    };

    public static readonly TutorialPage[] PlantZinnia =
    {
        new TutorialPage("WOOO, let's light this place up! I'm <b><color=orange>Zinnia</color></b>, and I bring the heat!"),
        new TutorialPage("Click on me (or press <b>{slot}</b>), then place me on any {tile} on the map!\n\nRight in the middle of everyone, if you can!", TutorialEvents.PlaceThisPlant),
        new TutorialPage("I throw sparks all around me, dealing <b><color=orange>Fire</color></b> <b><color=#FFB6C1>Magic Damage</color></b> to every insect in range.\n\nPlants don't get hurt by them. They get <b><color=orange>Ablaze</color></b> instead!"),
        new TutorialPage("An <b><color=orange>Ablaze</color></b> plant's next attack deals extra <b><color=orange>Fire</color></b> <b><color=#FFB6C1>Magic Damage</color></b>. The more <b><color=red>Max Health</color></b> the insect has, the harder it hits!"),
        new TutorialPage("My <b>Special</b>, <b><color=orange>Zinnia's Warmth</color></b>, gives the plants around me more <b><color=orange>Fire Damage</color></b> and <b><color=#FFB6C1>Magic Power</color></b>, as long as they stay close!"),
        new TutorialPage("And my <b>Skill</b>? My very own <b><color=orange>Artificial Sun</color></b>! <b><color=orange>Fire</color></b> plants in its light get their extra <b>Special</b> point, even at night!\n\nIt's warm, too, so careful on hot days."),
    };

    public static readonly TutorialPage[] PlantBegonia =
    {
        new TutorialPage("So, this is the garden I have heard so much about. How... quaint.\n\nYou may call me <b><color=#4FC3F7>Lady Begonia</color></b>. I was exiled from my homeland. We will not be discussing why."),
        new TutorialPage("Click on me (or press <b>{slot}</b>), then place me on any {tile} on the map!\n\nDo pick a nice one.", TutorialEvents.PlaceThisPlant),
        new TutorialPage("I am a <b><color=#7FD8BE>Unique</color></b> plant, so there is only ever one of me in a garden. Obviously."),
        new TutorialPage("I do not hurt insects myself. My mist keeps putting <b><color=#4FC3F7>Water</color></b> <b>primers</b> on them, and leaves them weaker to <b><color=green>Grass</color></b> attacks.\n\nThe others can do the dirty work."),
        new TutorialPage("My <b>Special</b> shares my power with the plants in my mist: their <b>Elemental Reactions</b> get stronger, they deal more <b><color=green>Grass</color></b> damage, and their <b><color=green>Germinate</color></b> goes off sooner."),
        new TutorialPage("My <b>Skill</b> blesses every plant in my mist. They attack faster, and their <b><color=#4FC3F7>Water</color></b> and <b><color=green>Grass</color></b> hits let the next <b>primer</b> come sooner."),
    };

    public static readonly TutorialPage[] PlantBirdOfParadise =
    {
        new TutorialPage("Yes, I'm a plant. No, I don't lay eggs. Please stop asking.\n\nI'm the <b><color=#FF8C00>Bird of Paradise</color></b>, pleased to meet you!"),
        new TutorialPage("Click on me (or press <b>{slot}</b>), then place me on any {tile} on the map!\n\nClose to the path, please. I fight with my talons!", TutorialEvents.PlaceThisPlant),
        new TutorialPage("I'm a <b><color=#7FD8BE>Unique</color></b> plant, so there can only be one of me in your garden at a time.\n\nAnd like every <b><color=#B2EBF2>Wind</color></b> plant, I get an extra <b>Special</b> point on <b>high ground</b>!"),
        new TutorialPage("I slash at one insect at a time, dealing <b><color=#B2EBF2>Wind</color></b> <b><color=#A0522D>Physical Damage</color></b>.\n\nEvery hit builds up my <b><color=#B2EBF2>Talon Focus</color></b>, which makes me attack faster and faster!"),
        new TutorialPage("With my <b>Special</b>, <b><color=#B2EBF2>Talon Focus</color></b> makes every hit hurt more, too.\n\nIt fades when I run out of insects to hit, so keep them coming!"),
        new TutorialPage("My <b>Skill</b> is called <b><color=#B2EBF2>Three Talon Strike</color></b>. For a while, I attack even faster, and every slash also hits two more insects nearby!"),
    };

    public static readonly TutorialPage[] PlantGlowshroom =
    {
        new TutorialPage("Hi hi! I'm the <b><color=green>Glowshroom</color></b>! I come from the deepest, darkest caves. Good thing I glow!"),
        new TutorialPage("Click on me (or press <b>{slot}</b>), then place me on any {tile} on the map!\n\nDon't worry, you won't lose me in the dark!", TutorialEvents.PlaceThisPlant),
        new TutorialPage("Caves are so dark that you can't even see the insects outside of the light!\n\nThat's why I light up everything around me, so everyone knows where to shoot."),
        new TutorialPage("I shoot fungal bolts that deal <b><color=green>Grass</color></b> <b><color=#FFB6C1>Magic Damage</color></b>, and splash onto the insects around the one I hit!"),
        new TutorialPage("My <b>Special</b> makes every insect I hurt glow for a while, so it can't hide in the dark.\n\nAnd whenever a glowing insect dies, we get a bit of <b><color=orange>Sun</color></b>!"),
        new TutorialPage("My <b>Skill</b> is one big flash! I light up a lot more of the garden for a while, and insects caught in it get <b><color=#DDDDDD>Blinded</color></b>, so their attacks miss!"),
    };

    public static readonly TutorialPage[] PlantOleander =
    {
        new TutorialPage("Careful, don't touch! I'm <b><color=purple>Oleander</color></b>. My petals are pretty, but very, very toxic."),
        new TutorialPage("Click on me (or press <b>{slot}</b>), then place me on any {tile} on the map!\n\nClose to the others, so I can look after them. Just don't let them touch me.", TutorialEvents.PlaceThisPlant),
        new TutorialPage("I throw toxic petals that deal <b><color=purple>Poison</color></b> <b><color=#A0522D>Physical Damage</color></b>, then bounce over to another insect!"),
        new TutorialPage("My <b>Special</b>, <b><color=#2ECC71>Oleandic Ward</color></b>, looks after the plants around me. It removes a <b>debuff</b>, keeps it from coming back for a while, and heals them a little!"),
        new TutorialPage("My <b>Skill</b> plants an <b><color=purple>Oleander Sprout</color></b>. My petals can bounce off of it for free, and insects near it get weaker to <b><color=purple>Poison</color></b>!"),
    };

    public static readonly TutorialPage[] PlantStargazer =
    {
        new TutorialPage("Can you see the stars from here? No? Aww...\n\nOh well! I'm the <b><color=orange>Stargazer</color></b>, nice to meet you!"),
        new TutorialPage("Click on me (or press <b>{slot}</b>), then place me on any {tile} on the map!\n\nClose to the path, please. My flames don't reach very far.", TutorialEvents.PlaceThisPlant),
        new TutorialPage("I spray fire in front of me, dealing <b><color=orange>Fire</color></b> <b><color=#FFB6C1>Magic Damage</color></b> to every insect caught in it!"),
        new TutorialPage("My <b>Special</b> makes insects <b><color=#FF6B1A>Flammable</color></b>, so a <b><color=orange>Burn</color></b> hurts them more and more. And when I'm the one who starts the <b><color=orange>Burn</color></b>, it lasts longer, too!"),
        new TutorialPage("My <b>Skill</b> sends a <b><color=#FF6B1A>Fire Wave</color></b> sweeping across the <b>whole map</b>! It sets insects on fire, and hits the ones that are already <b><color=orange>burning</color></b> twice as hard!"),
    };

    public static readonly TutorialPage[] PlantCarrot =
    {
        new TutorialPage("Come closer, young one. My eyes aren't what they used to be... and no, eating carrots does not help.\n\nI'm the <b><color=#ED9121>Carrot</color></b>, a very old friend of the earth."),
        new TutorialPage("Click on me (or press <b>{slot}</b>), then place me on any {tile} on the map!\n\nThese old roots can handle almost any ground.", TutorialEvents.PlaceThisPlant),
        new TutorialPage("I'm a <b><color=#7FD8BE>Unique</color></b> plant, so there can only be one of me in your garden at a time. One old root is plenty."),
        new TutorialPage("I make the earth burst open under my target, dealing <b><color=green>Grass</color></b> <b><color=#A0522D>Physical Damage</color></b> to it and the insects around it.\n\nObstacles can't stop me, the earth goes right under them."),
        new TutorialPage("My <b>Special</b> is a <b><color=#B87333>Soil Bond</color></b>. Click on me, then on the <b>Bond</b> button, and pick a plant that shoots!\n\nI can attack whatever it can reach, and its hits let me attack sooner. In return, it gets a bit of my range."),
        new TutorialPage("My <b>Skill</b> sends a line of carrots bursting out of the ground, knocking insects out of the way!"),
    };

    public static readonly TutorialPage[] PlantGloriosa =
    {
        new TutorialPage("Brrr! Somebody looks cold... Come here, I'll warm you right up! I'm <b><color=orange>Gloriosa</color></b>."),
        new TutorialPage("Click on me (or press <b>{slot}</b>), then place me on any {tile} on the map!\n\nClose to the others, so everyone stays warm.", TutorialEvents.PlaceThisPlant),
        new TutorialPage("In the snow, plants that get too cold get <b><color=#00FFFF>Frostbitten</color></b>: they attack slower, and keep losing <b><color=red>Health</color></b>!\n\nThat's why I keep my embers burning."),
        new TutorialPage("My embers deal <b><color=orange>Fire</color></b> <b><color=#FFB6C1>Magic Damage</color></b> to insects. But with my <b>Special</b>, they heal plants and warm them up instead!\n\nIf a plant near me is hurt, I always take care of it first."),
        new TutorialPage("My <b>Skill</b> sends out two <b><color=orange>Cinderwisps</color></b> to look for hurt plants! They heal them, warm them up, and make their <b><color=orange>Fire Damage</color></b> stronger for a while."),
    };

    public static readonly TutorialPage[] PlantHellebore =
    {
        new TutorialPage("See these thorns? They're for anyone who messes with my friends.\n\nI'm <b><color=#9B30D0>Hellebore</color></b>. You and I are going to get along just fine."),
        new TutorialPage("Click on me (or press <b>{slot}</b>), then place me on any {tile} on the map!\n\nNext to the plants you want me to protect.", TutorialEvents.PlaceThisPlant),
        new TutorialPage("I shoot thorns that deal <b><color=purple>Poison</color></b> <b><color=#FFB6C1>Magic Damage</color></b>.\n\nWith my <b>Special</b>, every hit I land makes my <b>Skill</b> ready sooner!"),
        new TutorialPage("My <b>Special</b> also gives me extra <b><color=#00CED1>Armor</color></b>, and I share some of it with the plants around me."),
        new TutorialPage("My <b>Skill</b> puts a <b><color=#9B30D0>Thorned Guard</color></b> on any plant in the garden. While that <b><color=#00CED1>Shield</color></b> holds, whoever attacks the plant gets hurt, and their <b>debuffs</b> bounce right back at them!"),
    };

    public static readonly TutorialPage[] PlantAnemone =
    {
        new TutorialPage("Whoosh! Did you feel that? That was me!\n\nI'm <b><color=#D0E8FF>Anemone</color></b>, and the wind does whatever I tell it to."),
        new TutorialPage("Click on me (or press <b>{slot}</b>), then place me on any {tile} on the map!\n\nIf it's on <b>high ground</b>, even better!", TutorialEvents.PlaceThisPlant),
        new TutorialPage("I throw three balls of wind at a time, each dealing <b><color=#B2EBF2>Wind</color></b> <b><color=#FFB6C1>Magic Damage</color></b>!"),
        new TutorialPage("My <b>Special</b> wears insects down with <b><color=#E0E0E0>Wind Erosion</color></b>. The more I hit them, the less <b><color=#00CED1>Armor</color></b> and <b><color=#FF69B4>Magic Armor</color></b> they have left!"),
        new TutorialPage("My <b>Skill</b> opens a <b>vortex</b> that drags insects to its center, and keeps hurting them the whole time!"),
    };

    public static readonly TutorialPage[] PlantKelp =
    {
        new TutorialPage("Blub blub! Hi, I'm <b><color=#2E8B57>Kelp</color></b>! I grew up at the bottom of the sea."),
        new TutorialPage("Click on me (or press <b>{slot}</b>), then place me on any {tile} on the map!\n\nClose to the path, so my fronds can reach.", TutorialEvents.PlaceThisPlant),
        new TutorialPage("I whip insects with my fronds, dealing <b><color=#B2EBF2>Wind</color></b> <b><color=#A0522D>Physical Damage</color></b>!"),
        new TutorialPage("Underwater, plants slowly run out of <b><color=#4FC3F7>Oxygen</color></b>, and get hurt once it's all gone!\n\nWith my <b>Special</b>, every hit I land gives <b><color=#4FC3F7>Oxygen</color></b> to the plants around me. The more I give, the more <b><color=orange>Sun</color></b> we get, too!"),
        new TutorialPage("My <b>Skill</b> blows a big bubble. Every plant it touches gets an <b><color=#4FC3F7>Air Bubble</color></b>, so it won't run out of <b><color=#4FC3F7>Oxygen</color></b> for a while!"),
    };

    // shown in place of page 2 of a plant's introduction when this level has no tile for the plant, so it needs a Flower Pot:
    // most plants in the desert (PlantTutorials). here {tile} is the ground this level does have
    public static readonly TutorialPage[] PlantNeedsPot =
    {
        new TutorialPage("I can't be placed on a {tile}, so I'll need a <b>Flower Pot</b>!\n\nClick on it on the right side of the screen (or press <b>F</b>), and place it on the map. Then click on me (or press <b>{slot}</b>), and place me in it!", TutorialEvents.PlaceThisPlant),
    };
}
// need tutorial for when soldier ant appears
// fertilizer
// skill

// level 2, sunflower
// weather
// fire element
// magic damage
// sun producing
// elemental primers, elemental reactions

// level 3, waterlily
// water bonus on water tiles
// wither
// germinate