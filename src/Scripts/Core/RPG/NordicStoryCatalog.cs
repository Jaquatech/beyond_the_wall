using System.Collections.Generic;

namespace BeyondTheWall.Core.RPG;

/// <summary>
/// Procedural Nordic woodcut/silhouette scene archetype rendered on static story slides.
/// </summary>
public enum StoryIllustrationKind
{
    PermafrostExcavation = 0,
    RoutamuuriWall = 1,
    RovakylaHearth = 2,
    KorvatunturiTrapper = 3,
    FrozenInarinlampi = 4,
    SevenSeitaStones = 5,
    VikingDrakkar = 6,
    RuskaBirchWolves = 7,
    KainuuWatchtower = 8,
    KontioBearWoods = 9,
    KultajokiGoldCamp = 10,
    KultajokiBanditAmbush = 11,
    PillagerStockade = 12,
    PillagerAmbush = 13,
    PillagerCourtyard = 14
}

/// <summary>
/// Single illustrated panel within a <see cref="NordicStoryDefinition"/>.
/// </summary>
public sealed record NordicStorySlide(
    string ChapterCaption,
    string BodyText,
    StoryIllustrationKind Illustration);

/// <summary>
/// Static multi-panel Nordic folklore / dark-humored Lapland story vignette.
/// </summary>
public sealed class NordicStoryDefinition
{
    public required string StoryId { get; init; }
    public required string Title { get; init; }
    public required string Subtitle { get; init; }
    public string? AssociatedQuestId { get; init; }
    public required IReadOnlyList<NordicStorySlide> Slides { get; init; }
}

/// <summary>
/// Catalog of gritty, deadpan-sarcastic Finnish Lapland story vignettes inspired by <em>Kalevala</em> mythos
/// and dark Nordic winter tales (<em>Rare Exports</em>), playable on Character Creation, Quest Acceptance, and in the Journal.
/// </summary>
public static class NordicStoryCatalog
{
    public const string PrologueStoryId = "story_prologue_routamuuri";

    public static IReadOnlyList<NordicStoryDefinition> Stories { get; } = new List<NordicStoryDefinition>
    {
        new()
        {
            StoryId = PrologueStoryId,
            Title = "THE ROUTAMUURI — A PRACTICAL LOCAL HISTORY",
            Subtitle = "Prologue  •  Why Nobody Goes North After First Frost",
            AssociatedQuestId = "q_trial_of_routamuuri",
            Slides = new List<NordicStorySlide>
            {
                new(
                    "I. THE DAY WINTER BROKE",
                    "Long ago, a handful of overconfident smiths and wizards in Pohjola forged the Sampo—a miraculous mill that ground out free flour, salt, and gold on demand.\n\nNaturally, everybody immediately tried to steal it, hit each other with oars, and dropped it onto a Lapland fell. Where its cursed shards punched into the permafrost, death forgot how to do its job.",
                    StoryIllustrationKind.PermafrostExcavation),
                new(
                    "II. THINGS UNDER THE SAWDUST",
                    "Up north, drowned raiders climbed back out of frozen bogs with black frostbite and worse dispositions. Ancient bull-stags grew antlers of bog-iron. Things our grandfathers buried under six meters of packed ice and spruce-sawdust started scratching from the underside.\n\nAny reasonable people would have packed a sled and moved to Spain.",
                    StoryIllustrationKind.SevenSeitaStones),
                new(
                    "III. FORTY METERS OF STUBBORNNESS",
                    "Instead, our ancestors hauled forty meters of black granite, meteor-iron, and blood-etched runes across the throat of Lapland, named it the Routamuuri, and built a village right next door so they could complain about the northern draft.\n\nOne iron law binds the Gate: no weakling steps north. Anyone clumsy enough to die Beyond the Wall gets up and marches right back at us.",
                    StoryIllustrationKind.RoutamuuriWall),
                new(
                    "IV. WELCOME TO ROVAKYLÄ",
                    "Which brings us to you. Rovakylä has twelve stubborn residents, one overworked forge, lukewarm pot-coffee, and timber wolves chewing on the fenceposts.\n\nEarn your keep, temper some honest bog-iron, and prove you can put down Vorna—the Iron-Antlered Warden—before Commander Tapio unbolts the front door to hell.",
                    StoryIllustrationKind.RovakylaHearth)
            }
        },
        new()
        {
            StoryId = "story_ruska_wolves",
            Title = "FANGS IN THE RUSKA BIRCH",
            Subtitle = "Frontier Side Tale  •  Why Reindeer Fences Are Three Meters High",
            AssociatedQuestId = "q_wolves_of_ruska",
            Slides = new List<NordicStorySlide>
            {
                new(
                    "I. AUTUMN LEAVES AND BAD APPETITES",
                    "In polite southern forests, wolves eat field-mice and keep to themselves. East of Rovakylä, the frost-starved packs in the Ruska birch grove chew through iron padlocks just for the exercise.\n\nLast night they climbed Seppä Ilmari's stockade, ignored the dried mutton, and tried to drag off his spare anvil.",
                    StoryIllustrationKind.RuskaBirchWolves),
                new(
                    "II. HONEST BOG-IRON WORK",
                    "Ilmari doesn't have time to chase rabid fur through the boulders while keeping twelve villagers armed. Follow the eastern footpath, count their teeth the hard way, and he'll temper you a proper frontier weapon on the house.",
                    StoryIllustrationKind.RovakylaHearth)
            }
        },
        new()
        {
            StoryId = "story_korvatunturi_pukki",
            Title = "RARE EXPORTS OF KORVATUNTURI",
            Subtitle = "Frontier Side Tale  •  Ukko Joulupukki & The Iron Cages",
            AssociatedQuestId = "q_joulupukki_reindeer",
            Slides = new List<NordicStorySlide>
            {
                new(
                    "I. NOT THE MAN FROM THE POSTCARDS",
                    "Southerners seem to think 'Joulupukki' is a harmless fat uncle who climbs down chimneys with peppermint sticks. Up here, if something comes down your chimney in December, you grab a felling axe and kick the stove shut.\n\nIn the old tongue, Pukki meant the Horned Goat of the Fells—twelve feet of ribs, frost-matted fur, and bad intentions.",
                    StoryIllustrationKind.PermafrostExcavation),
                new(
                    "II. THE FELL-TRAPPER'S BARGAIN",
                    "Old Ukko Joulupukki wears a red coat mostly so the blood doesn't show when he's baiting iron pit-traps on Korvatunturi ridge. Last night, wolves and half-frozen highwaymen wrecked his spare trap-sleigh and made off with his brass warning-bells.\n\nFetch those bells before the things in the upper snowdrifts notice the quiet, and he'll give you Valkko—a white bull-reindeer mean enough to trample a wolf flat.",
                    StoryIllustrationKind.KorvatunturiTrapper)
            }
        },
        new()
        {
            StoryId = "story_inarinlampi_frost",
            Title = "BLACK ICE ON INARINLAMPI",
            Subtitle = "Frontier Side Tale  •  Frozen Pike & Worse Neighbors",
            AssociatedQuestId = "q_frozen_tarn",
            Slides = new List<NordicStorySlide>
            {
                new(
                    "I. OVERNIGHT PERMAFROST",
                    "Kalastaja Aino swears Inarinlampi didn't freeze from the top down like a normal Christian lake. It froze from the mud up in forty heartbeats—locking forty-pound pike mid-bite with their teeth still around her best hemp nets.",
                    StoryIllustrationKind.FrozenInarinlampi),
                new(
                    "II. SQUATTERS AT THE CABIN",
                    "To make a bad Tuesday worse, army deserters moved into her lakeside cabin, burned her drying-racks for firewood, and didn't even wipe the slush off their boots.\n\nEvict them politely with steel or lightning. Keep whatever falls out of their pockets.",
                    StoryIllustrationKind.RovakylaHearth)
            }
        },
        new()
        {
            StoryId = "story_viking_drakkar",
            Title = "TAX COLLECTORS FROM THE FJORDS",
            Subtitle = "Frontier Side Tale  •  Jarl Hrafn's Icebound Longship",
            AssociatedQuestId = "q_viking_drakkar",
            Slides = new List<NordicStorySlide>
            {
                new(
                    "I. BAD NAVIGATION, WORSE MANNERS",
                    "Every October some ambitious cousins from the western fjords row up the Tornio river in a dragon-prowed longship to 'collect winter tribute,' forget how fast Lapland water freezes, and get forty feet of oak hull cemented into Inarinlampi.\n\nInstead of walking home embarrassed, Jarl Hrafn's raiders decided they now own the shoreline and Kalastaja Aino's smoked whitefish.",
                    StoryIllustrationKind.VikingDrakkar),
                new(
                    "II. NO REFUNDS ON LONGSHIPS",
                    "To make matters livelier, their biggest berserkers drank cursed mire-water and turned into frost-bitten Draugr who don't even notice a minus-thirty headwind.\n\nMarch out to their frozen Drakkar on the western ice-bank, explain Rovakylä's local tax policy with steel or lightning, and pry open their sea-chest.",
                    StoryIllustrationKind.FrozenInarinlampi)
            }
        },
        new()
        {
            StoryId = "story_kainuu_bandits",
            Title = "DESERTERS ON WATCHTOWER HILL",
            Subtitle = "Frontier Side Tale  •  Ilmari's Stolen Bog-Iron Sleds",
            AssociatedQuestId = "q_bandit_iron",
            Slides = new List<NordicStorySlide>
            {
                new(
                    "I. RETIRED WITHOUT PERMISSION",
                    "Half the garrison sent north from Oulu took one look at the forty-meter Routamuuri, decided eternal glory sounded chilly, and deserted into the eastern fells with their crossbows and soup-kettles.\n\nNow they squat in the ruined Kainuu Watchtower charging 'road maintenance tolls' to anyone hauling ore.",
                    StoryIllustrationKind.KainuuWatchtower),
                new(
                    "II. REPOSSESSION IN PERSON",
                    "Stealing turnips is one thing; stealing bog-iron meant for Commander Tapio's gate-bolts gets everyone north of Rovaniemi eaten.\n\nClimb Watchtower Hill, repossess Ilmari's crates, and let him rivet that reclaimed steel straight onto your ribs.",
                    StoryIllustrationKind.RovakylaHearth)
            }
        },
        new()
        {
            StoryId = "story_kontio_woods",
            Title = "OTAVA'S MADDENED KINGS",
            Subtitle = "Frontier Side Tale  •  Old Kauko & The Star-Born Bears",
            AssociatedQuestId = "q_kontio_wrath",
            Slides = new List<NordicStorySlide>
            {
                new(
                    "I. NEVER SPEAK HIS TRUE NAME",
                    "Old hunters in Lapland never say the word 'bear' out loud, in case the forest hears and takes it as an invitation to dinner. They call him Kontio, Mesikämmen—cousin of the seven stars of Otava.\n\nNormally he sleeps from October to April and minds his own caves.",
                    StoryIllustrationKind.KontioBearWoods),
                new(
                    "II. BLUE ROT IN THE SPRUCE",
                    "This winter, glowing frost-spores drifting down from Mustaneva got into the western dens and woke four thousand-pound bulls in a blind blood-fever.\n\nVeteran Kauko asks a clean warrior's mercy—put the maddened kings to rest before they reach Rovakylä's porches.",
                    StoryIllustrationKind.KontioBearWoods)
            }
        },
        new()
        {
            StoryId = "story_sleeping_fells",
            Title = "DO NOT POKE THE SLEEPING FELL",
            Subtitle = "Frontier Side Tale  •  The Seven Seita & What Lies Beneath",
            AssociatedQuestId = "q_whispering_seita",
            Slides = new List<NordicStorySlide>
            {
                new(
                    "I. SEVEN STONES FOR A GOOD REASON",
                    "Whenever you find seven carved granite monoliths hammered into a desolate Lapland bog, common sense says: do not dig between them. Our great-grandmothers didn't haul ten-ton stones across a mosquito swamp for decoration.",
                    StoryIllustrationKind.SevenSeitaStones),
                new(
                    "II. LOUHI'S NIGHT-SHIFT",
                    "Naturally, Louhi's frost-bitten zealots brought picks, torches, and a Rime-Sworn General to chisel off the binding-runes holding the Routamuuri's foundation locks.\n\nBlind Väinämö says if the seventh stone cracks, Rovakylä will be ankle-deep in undead grandfathers by supper.",
                    StoryIllustrationKind.RoutamuuriWall)
            }
        },
        new()
        {
            StoryId = "story_kultajoki_gold",
            Title = "FOOL'S GOLD & HONEST BANDITS",
            Subtitle = "Frontier Side Tale  •  Prospecting Along the Kultajoki",
            AssociatedQuestId = "q_kultajoki_gold_rush",
            Slides = new List<NordicStorySlide>
            {
                new(
                    "I. GOLD-FEVER IN MINUS TWENTY",
                    "Every summer, optimistic prospectors wade into the Kultajoki river convinced they will retire rich by October.\n\nMostly they pull out wet gravel, four brass fillings' worth of gold dust, and frostbite in both thumbs before first snow.",
                    StoryIllustrationKind.KultajokiGoldCamp),
                new(
                    "II. UNINVITED BUSINESS PARTNERS",
                    "This week Kultakaivaja Heikki actually struck a thick quartz-gold vein north of the eastern timber bridge—bad luck for him.\n\nHalf a dozen claim-jumping bandits followed the smoke, kicked over his wheelbarrows, and declared themselves new owners.",
                    StoryIllustrationKind.KultajokiBanditAmbush),
                new(
                    "III. SLUICE-BOX ARBITRATION",
                    "Heikki cares less about coined gold than the crates of silver ore, bog-iron, amber, and frost-quartz stacked by his tent.\n\nCross the eastern Kultajoki Bridge, evict Esko's claim-jumpers, and every crate of raw smithing mineral in the camp is yours.",
                    StoryIllustrationKind.KultajokiGoldCamp)
            }
        },
        new()
        {
            StoryId = "story_pillager_camps",
            Title = "PILLAGERS ON BOTH FLANKS",
            Subtitle = "Frontier Side Tale  •  Länsikallio & Itäkorpi Bandit Camps",
            AssociatedQuestId = "q_pillagers_both_flanks",
            Slides = new List<NordicStorySlide>
            {
                new(
                    "I. SMOKE ON THE SOUTHERN TRAILS",
                    "While Rovakylä watches the Routamuuri in the north, opportunist pillagers have hammered together timber stockades on both southern flanks.\n\nWatchfire smoke now rises over the pine ridges on either side of the village before first frost.",
                    StoryIllustrationKind.PillagerStockade),
                new(
                    "II. OUTLAWS ON BOTH FLANKS",
                    "Kettu-Kalle's cutthroats hold Länsikallio to the southwest, and Rauta-Reijo's raiders lurk in Itäkorpi to the southeast.\n\nThey ambush supply sleds along the snowy trails and haul stolen bog-iron back behind spiked palisades.",
                    StoryIllustrationKind.PillagerAmbush),
                new(
                    "III. WIZARDS INSIDE THE GATE",
                    "Their frost-cultist wizards refuse to leave the inner courtyards—you will have to storm past the timber gates to break them.\n\nClear both stockades to reopen the southern woods, reclaim their forges, and unlock two new Waystone portals.",
                    StoryIllustrationKind.PillagerCourtyard)
            }
        }
    };

    public static NordicStoryDefinition? GetStory(string storyId)
    {
        foreach (NordicStoryDefinition s in Stories)
        {
            if (s.StoryId == storyId)
            {
                return s;
            }
        }
        return null;
    }

    public static NordicStoryDefinition? GetStoryForQuest(string questId)
    {
        foreach (NordicStoryDefinition s in Stories)
        {
            if (s.AssociatedQuestId == questId)
            {
                return s;
            }
        }
        return null;
    }
}
