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
    VikingDrakkar = 6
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
