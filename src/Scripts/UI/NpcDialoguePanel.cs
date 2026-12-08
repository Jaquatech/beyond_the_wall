using System;
using System.Collections.Generic;
using System.Text;
using BeyondTheWall.Core.Audio;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Interactive NPC Conversation &amp; Quest Offer / Turn-In modal opened via <c>[E]</c> when near a <see cref="BeyondTheWall.Gameplay.World.QuestNpc3D"/>.
/// </summary>
public partial class NpcDialoguePanel : Control
{
    public event Action? CloseRequested;

    private Label _npcHeaderLabel = null!;
    private Label _npcRoleLabel = null!;
    private FramedArtBannerControl _npcSceneBanner = null!;
    private Label _greetingLabel = null!;
    private VBoxContainer _questCardsContainer = null!;
    private string? _activeNpcId;
    private string _lastGambleResultText = string.Empty;
    private Color _lastGambleResultColor = UiThemeHelper.PaleGoldText;

    /// <inheritdoc />
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        BuildLayout();
    }

    public void OpenForNpc(NpcDefinition npc)
    {
        _activeNpcId = npc.NpcId;
        _lastGambleResultText = string.Empty;
        Refresh();
    }

    public void Refresh()
    {
        if (_questCardsContainer is null || string.IsNullOrWhiteSpace(_activeNpcId))
        {
            return;
        }

        NpcDefinition? npc = QuestCatalog.GetNpc(_activeNpcId);
        CharacterSaveData? character = GameSession.Instance?.ActiveCharacter;
        if (npc is null || character is null)
        {
            return;
        }

        _npcHeaderLabel.Text = npc.DisplayName.ToUpperInvariant();
        _npcRoleLabel.Text = npc.RoleTitle;
        _greetingLabel.Text = $"\"{npc.GreetingDialogue}\"";
        if (_npcSceneBanner is not null)
        {
            _npcSceneBanner.ArtResPath = npc.NpcId switch
            {
                "npc_ilmari" or "npc_kemijoki_smith" or "npc_tornio_smith" or "npc_pohjanmaa_smith" => UiThemeHelper.ForgeHearthBannerPath,
                "npc_aino" or "npc_tornio_merchant" => "res://Assets/Storyboards/story_frozen_inarinlampi.jpg",
                "npc_joulupukki" => "res://Assets/Storyboards/story_korvatunturi_trapper.jpg",
                "npc_kauko" or "npc_kemijoki_merchant" => "res://Assets/Storyboards/story_kainuu_watchtower.jpg",
                "npc_vainamo" => "res://Assets/Storyboards/story_seven_seita.jpg",
                "npc_tapio" or "npc_pohjanmaa_merchant" => "res://Assets/Storyboards/story_permafrost_excavation.jpg",
                _ => "res://Assets/Storyboards/story_rovakyla_village.jpg"
            };
            _npcSceneBanner.QueueRedraw();
        }

        foreach (Node child in _questCardsContainer.GetChildren())
        {
            child.QueueFree();
        }

        bool anyShown = false;

        foreach (QuestDefinition quest in QuestCatalog.Quests)
        {
            bool isGiver = quest.GiverNpcId == npc.NpcId;
            bool isTurnIn = quest.TurnInNpcId == npc.NpcId;
            if (!isGiver && !isTurnIn)
            {
                continue;
            }

            bool active = QuestService.IsQuestActive(character, quest.QuestId);
            bool completed = QuestService.IsQuestCompleted(character, quest.QuestId);
            bool available = isGiver && QuestService.IsQuestAvailableToAccept(character, quest);

            if (completed)
            {
                continue;
            }

            if (!active && !available)
            {
                // Show locked preview if prerequisite completed but character level is too low
                if (isGiver &&
                    (string.IsNullOrWhiteSpace(quest.PrerequisiteQuestId) || QuestService.IsQuestCompleted(character, quest.PrerequisiteQuestId)) &&
                    character.Level < quest.MinimumAcceptLevel)
                {
                    anyShown = true;
                    _questCardsContainer.AddChild(BuildLockedQuestCard(quest));
                }
                continue;
            }

            anyShown = true;
            _questCardsContainer.AddChild(BuildQuestInteractionCard(character, quest, active));
        }

        if (!anyShown)
        {
            Label doneLbl = UiThemeHelper.CreateStyledLabel(
                "You have completed all tasks I have for you for now, champion. May Ukko guard your road north.",
                UiThemeHelper.MutedText,
                14,
                wrap: true);
            _questCardsContainer.AddChild(doneLbl);
        }

        // Returned Outpost Blacksmith quick-open Forge button + Town/Outpost Merchant Supplies!
        bool isSmithNpc = npc.NpcId is "npc_ilmari" or "npc_kemijoki_smith" or "npc_tornio_smith" or "npc_pohjanmaa_smith";
        bool isMerchantNpc = npc.NpcId is "npc_aino" or "npc_ilmari" or "npc_joulupukki"
            or "npc_kemijoki_merchant" or "npc_tornio_merchant" or "npc_pohjanmaa_merchant"
            or "npc_kemijoki_smith" or "npc_tornio_smith" or "npc_pohjanmaa_smith";

        if (isSmithNpc)
        {
            var forgeOpenBtn = new Button
            {
                Text = "⚔ Open Blacksmith Forge [F]  (Temper, +20 Upgrade, Dismantle & Diagrams)",
                CustomMinimumSize = new Vector2(0f, 40f),
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            UiThemeHelper.ApplyButtonTheme(forgeOpenBtn, isPrimary: true, fontSize: 14);
            forgeOpenBtn.Pressed += () => GameUiRoot.Instance?.OpenForgeForItem(null);
            _questCardsContainer.AddChild(forgeOpenBtn);
        }

        if (isMerchantNpc)
        {
            _questCardsContainer.AddChild(BuildPotionMerchantCard(character));
            _questCardsContainer.AddChild(BuildCurioGamblerCard(character));
        }
    }

    private Control BuildCurioGamblerCard(CharacterSaveData character)
    {
        long cost = LootGenerator.ComputeCurioGambleCost(character.Level);
        float curW = GameSession.Instance?.GetCurrentBagWeightKg(character) ?? 0f;
        float maxW = GameSession.Instance?.GetMaxCarryWeightKg(character) ?? GameSession.BaseCarryWeightKg;
        bool hasSpace = character.InventoryItems.Count < GameSession.MaxInventoryCapacity && (curW + 5.0f <= maxW + 0.05f);
        bool canAfford = character.Gold >= cost && hasSpace;

        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.BronzeBorder, 1, 5, 16, 12));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);
        panel.AddChild(vbox);

        vbox.AddChild(UiThemeHelper.CreateStyledLabel(
            $"❖ KORVATUNTURI MYSTERY SPOILS  •  Lv {character.Level} Gear  (64% Magic • 30% Legendary • 6% Unique)",
            UiThemeHelper.PaleGoldText,
            13,
            wrap: true));

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        vbox.AddChild(row);

        var wepBtn = new Button
        {
            Text = hasSpace ? $"❖ Gamble Weapon / Relic ({cost:N0}g)" : $"Pack Full ({character.InventoryItems.Count}/{GameSession.MaxInventoryCapacity})",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 36f),
            Disabled = !canAfford
        };
        UiThemeHelper.ApplyButtonTheme(wepBtn, isPrimary: canAfford, fontSize: 13);
        wepBtn.Pressed += () => GambleCurio(weaponsAndRelicsFocus: true);
        row.AddChild(wepBtn);

        var armBtn = new Button
        {
            Text = hasSpace ? $"❖ Gamble Armor / Jewelry ({cost:N0}g)" : $"Pack Full ({character.InventoryItems.Count}/{GameSession.MaxInventoryCapacity})",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 36f),
            Disabled = !canAfford
        };
        UiThemeHelper.ApplyButtonTheme(armBtn, isPrimary: false, fontSize: 13);
        armBtn.Pressed += () => GambleCurio(weaponsAndRelicsFocus: false);
        row.AddChild(armBtn);

        if (!string.IsNullOrWhiteSpace(_lastGambleResultText))
        {
            vbox.AddChild(UiThemeHelper.CreateStyledLabel(_lastGambleResultText, _lastGambleResultColor, 13, wrap: true));
        }

        return panel;
    }

    private void GambleCurio(bool weaponsAndRelicsFocus)
    {
        GameSession? session = GameSession.Instance;
        CharacterSaveData? character = session?.ActiveCharacter;
        if (session is null || character is null)
        {
            return;
        }

        long cost = LootGenerator.ComputeCurioGambleCost(character.Level);
        if (character.Gold < cost || character.InventoryItems.Count >= GameSession.MaxInventoryCapacity)
        {
            return;
        }

        character.Gold -= cost;
        ItemData rolled = LootGenerator.GambleMysteryCurio(character.Level, character.ClassType, weaponsAndRelicsFocus);
        session.DeliverItemToBagOrStash(rolled, out _);

        _lastGambleResultColor = UiThemeHelper.GetRarityColor(rolled.Rarity);
        _lastGambleResultText = $"★ Unpacked [{rolled.Rarity}] {rolled.DisplayName} (IP {rolled.ItemPower}, {rolled.Slot})!";

        NordicAudioService.Play(rolled.Rarity >= ItemRarity.Legendary
            ? NordicSfxKind.LevelUpHorn
            : NordicSfxKind.LootDropPing);
        session.PostNotification($"❖ Mystery Spoils: [{rolled.Rarity}] {rolled.DisplayName}!");
        session.SaveActiveCharacter();
        Refresh();
    }

    private Control BuildPotionMerchantCard(CharacterSaveData character)
    {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.GoldAccent, 1, 5, 16, 12));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);
        panel.AddChild(vbox);

        int room = Math.Max(0, GameSession.MaxHealthPotions - character.PotionCount);
        vbox.AddChild(UiThemeHelper.CreateStyledLabel(
            $"+ ROVAKYLÄ HERBAL PROVISIONS  •  Gold: {character.Gold:N0}  •  Belt Potions: {character.PotionCount}/{GameSession.MaxHealthPotions}",
            UiThemeHelper.GoldAccent,
            14,
            wrap: true));

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        vbox.AddChild(row);

        var buyOneBtn = new Button
        {
            Text = room <= 0 ? $"Belt Full ({GameSession.MaxHealthPotions}/{GameSession.MaxHealthPotions})" : "Buy 1x Healing Potion (35 Gold)",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 36f),
            Disabled = character.Gold < 35 || room <= 0
        };
        UiThemeHelper.ApplyButtonTheme(buyOneBtn, isPrimary: character.Gold >= 35 && room > 0, fontSize: 13);
        buyOneBtn.Pressed += () => BuyPotions(1, 35);
        row.AddChild(buyOneBtn);

        int packQty = Math.Min(5, room);
        long packCost = packQty == 5 ? 160 : packQty * 35;
        string packText = room <= 0
            ? $"Belt Full ({GameSession.MaxHealthPotions}/{GameSession.MaxHealthPotions})"
            : packQty == 5
                ? "Buy 5x Healing Potions (160 Gold)"
                : $"Fill Belt (+{packQty}x for {packCost} Gold)";
        var buyFiveBtn = new Button
        {
            Text = packText,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 36f),
            Disabled = room <= 0 || character.Gold < packCost
        };
        UiThemeHelper.ApplyButtonTheme(buyFiveBtn, isPrimary: false, fontSize: 13);
        buyFiveBtn.Pressed += () => BuyPotions(packQty, packCost);
        row.AddChild(buyFiveBtn);

        return panel;
    }

    private void BuyPotions(int qty, long goldCost)
    {
        GameSession? session = GameSession.Instance;
        CharacterSaveData? character = session?.ActiveCharacter;
        if (session is null || character is null)
        {
            return;
        }

        int room = Math.Max(0, GameSession.MaxHealthPotions - character.PotionCount);
        if (room <= 0)
        {
            session.PostNotification($"Belt full ({GameSession.MaxHealthPotions}/{GameSession.MaxHealthPotions} potions)!");
            return;
        }

        int actualQty = Math.Min(qty, room);
        long actualCost = actualQty == 5 ? goldCost : actualQty * 35;
        if (actualQty <= 0 || character.Gold < actualCost)
        {
            return;
        }

        character.Gold -= actualCost;
        int added = session.AddPotions(actualQty);
        NordicAudioService.Play(NordicSfxKind.GoldCoinChime);
        session.PostNotification($"+ Purchased +{added} Healing Potion(s) for {actualCost} Gold.");
        session.SaveActiveCharacter();
        Refresh();
    }

    private void BuildLayout()
    {
        var scrim = new ColorRect
        {
            Color = UiThemeHelper.DimScrim,
            MouseFilter = MouseFilterEnum.Stop
        };
        scrim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(scrim);

        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var card = new PanelContainer
        {
            CustomMinimumSize = new Vector2(820f, 620f)
        };
        card.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.GoldAccent, 2, 6, 24, 20));
        center.AddChild(card);

        var rootVBox = new VBoxContainer();
        rootVBox.AddThemeConstantOverride("separation", 10);
        card.AddChild(rootVBox);

        var headerRow = new HBoxContainer();
        rootVBox.AddChild(headerRow);

        var titleCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        titleCol.AddThemeConstantOverride("separation", 2);
        headerRow.AddChild(titleCol);

        _npcHeaderLabel = UiThemeHelper.CreateSectionHeader("VILLAGER", 22);
        titleCol.AddChild(_npcHeaderLabel);

        _npcRoleLabel = UiThemeHelper.CreateStyledLabel("Frontier Folk", UiThemeHelper.MutedText, 13);
        titleCol.AddChild(_npcRoleLabel);

        var closeBtn = new Button { Text = "Farewell [Esc]" };
        UiThemeHelper.ApplyButtonTheme(closeBtn, fontSize: 14);
        closeBtn.Pressed += () => CloseRequested?.Invoke();
        headerRow.AddChild(closeBtn);

        rootVBox.AddChild(UiThemeHelper.CreateDivider(UiThemeHelper.GoldAccent, 2f));

        _npcSceneBanner = new FramedArtBannerControl
        {
            ArtResPath = "res://Assets/Storyboards/story_rovakyla_village.jpg",
            FrameColor = UiThemeHelper.BronzeBorder,
            BottomScrimFraction = 0.25f,
            CustomMinimumSize = new Vector2(0f, 108f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        rootVBox.AddChild(_npcSceneBanner);

        var greetingBox = new PanelContainer();
        greetingBox.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.IronBorder, 1, 4, 14, 10));
        rootVBox.AddChild(greetingBox);

        _greetingLabel = UiThemeHelper.CreateStyledLabel("", UiThemeHelper.PaleGoldText, 14, wrap: true);
        greetingBox.AddChild(_greetingLabel);

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        rootVBox.AddChild(scroll);

        _questCardsContainer = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _questCardsContainer.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(_questCardsContainer);
    }

    private Control BuildLockedQuestCard(QuestDefinition quest)
    {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.IronBorder, 1, 4, 14, 12));

        Label lbl = UiThemeHelper.CreateStyledLabel(
            $"[Locked] {quest.Title}  (Unlocks at Level {quest.MinimumAcceptLevel} • Recommended Lv {quest.RecommendedLevel})",
            UiThemeHelper.MutedText,
            14,
            wrap: true);
        panel.AddChild(lbl);
        return panel;
    }

    private Control BuildQuestInteractionCard(CharacterSaveData character, QuestDefinition quest, bool isActive)
    {
        bool readyToTurnIn = isActive && QuestService.AreAllObjectivesComplete(character, quest);
        Color border = readyToTurnIn
            ? new Color(0.45f, 0.94f, 0.54f)
            : quest.IsMainSaga
                ? UiThemeHelper.GoldAccent
                : UiThemeHelper.BronzeBorder;

        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.CardBg, border, 2, 5, 16, 14));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);
        panel.AddChild(vbox);

        string tag = quest.IsMainSaga ? "[MAIN SAGA]" : $"[Lv {quest.RecommendedLevel} QUEST]";
        string stateBadge = readyToTurnIn
            ? "  ★ READY TO CLAIM REWARD!"
            : isActive
                ? "  (In Progress)"
                : "  ! NEW QUEST";

        Label title = UiThemeHelper.CreateStyledLabel(
            $"{tag}  {quest.Title}{stateBadge}",
            readyToTurnIn ? new Color(0.50f, 0.96f, 0.58f) : UiThemeHelper.GoldAccent,
            16,
            wrap: true);
        vbox.AddChild(title);

        string story = readyToTurnIn
            ? quest.TurnInCompletionText
            : isActive
                ? quest.InProgressReminderText
                : quest.OfferStoryText;

        vbox.AddChild(UiThemeHelper.CreateStyledLabel(story, UiThemeHelper.ParchmentText, 13, wrap: true));

        // Objectives + Rewards BBCode
        var rtl = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ScrollActive = false
        };
        rtl.AddThemeFontSizeOverride("normal_font_size", 13);
        rtl.AddThemeFontSizeOverride("bold_font_size", 13);
        rtl.Text = BuildObjectivesAndRewardsBbcode(character, quest, isActive);
        vbox.AddChild(rtl);

        var btnRow = new HBoxContainer();
        btnRow.AddThemeConstantOverride("separation", 10);
        vbox.AddChild(btnRow);

        if (!isActive)
        {
            var acceptBtn = new Button
            {
                Text = "Accept Quest & Pin on Map",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0f, 38f)
            };
            UiThemeHelper.ApplyButtonTheme(acceptBtn, isPrimary: true, fontSize: 15);
            string qid = quest.QuestId;
            acceptBtn.Pressed += () =>
            {
                if (QuestService.AcceptQuest(qid))
                {
                    if (QuestService.GetTrackedQuestGuidanceXZ(character) is { } targetXZ)
                    {
                        WorldMapService.SetCustomWaypoint(targetXZ);
                    }
                    if (NordicStoryCatalog.GetStoryForQuest(qid) is { } sideStory)
                    {
                        GameUiRoot.Instance?.OpenStoryScreen(sideStory.StoryId);
                        return;
                    }
                    Refresh();
                }
            };
            btnRow.AddChild(acceptBtn);
        }
        else if (readyToTurnIn)
        {
            var claimBtn = new Button
            {
                Text = "★ Complete Quest & Claim Rewards!",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0f, 40f)
            };
            UiThemeHelper.ApplyButtonTheme(claimBtn, isPrimary: true, fontSize: 15);
            string qid = quest.QuestId;
            claimBtn.Pressed += () =>
            {
                if (QuestService.TryTurnInQuest(qid, out _))
                {
                    WorldMapService.SetCustomWaypoint(null);
                    Refresh();
                }
            };
            btnRow.AddChild(claimBtn);
        }
        else
        {
            var pinBtn = new Button
            {
                Text = "◆ Track & Pin Objective on Map",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0f, 36f)
            };
            UiThemeHelper.ApplyButtonTheme(pinBtn, fontSize: 14);
            string qid = quest.QuestId;
            pinBtn.Pressed += () =>
            {
                QuestService.SetTrackedQuest(qid);
                if (QuestService.GetTrackedQuestGuidanceXZ(character) is { } targetXZ)
                {
                    WorldMapService.SetCustomWaypoint(targetXZ);
                }
                CloseRequested?.Invoke();
            };
            btnRow.AddChild(pinBtn);
        }

        return panel;
    }

    public static string BuildObjectivesAndRewardsBbcode(CharacterSaveData character, QuestDefinition quest, bool showProgress)
    {
        var sb = new StringBuilder();
        sb.AppendLine("[b][color=#d8b455]Objectives:[/color][/b]");
        for (int i = 0; i < quest.Objectives.Count; i++)
        {
            QuestObjectiveDefinition obj = quest.Objectives[i];
            int cur = showProgress ? QuestService.GetObjectiveProgress(character, quest.QuestId, i) : 0;
            bool done = showProgress && cur >= obj.RequiredCount;
            string hex = done ? "5ee27a" : "c5d4ec";
            string prefix = done ? "✓" : "•";
            string countText = showProgress ? $" ({cur} / {obj.RequiredCount})" : $" (x{obj.RequiredCount})";
            sb.AppendLine($"[color=#{hex}]{prefix} {UiThemeHelper.EscapeBbcode(obj.Description)}{countText}[/color]");
        }

        sb.AppendLine();
        sb.Append("[b][color=#e8b64c]Rewards:[/color][/b]  ");
        var parts = new List<string>();
        if (quest.RewardXp > 0) parts.Add($"[color=#f0dcad]+{quest.RewardXp:N0} XP[/color]");
        if (quest.RewardGold > 0) parts.Add($"[color=#ffd65c]+{quest.RewardGold:N0} Gold[/color]");
        if (quest.RewardSkillPoints > 0) parts.Add($"[color=#5ee27a][b]+{quest.RewardSkillPoints} Skill Point(s)[/b][/color]");
        if (quest.RewardPotions > 0) parts.Add($"[color=#ff7b7b]+{quest.RewardPotions} Potions[/color]");
        foreach (var mat in quest.RewardMaterials)
        {
            parts.Add($"[color=#61dbf5]+{mat.Value}x {UiThemeHelper.EscapeBbcode(CraftingService.GetMaterialDisplayName(mat.Key))}[/color]");
        }
        sb.AppendLine(string.Join("  •  ", parts));

        if (!string.IsNullOrWhiteSpace(quest.RewardItemSummary))
        {
            sb.AppendLine($"[color=#e5c46b]✦ Bonus Gear: [b]{UiThemeHelper.EscapeBbcode(quest.RewardItemSummary)}[/b][/color]");
        }

        return sb.ToString();
    }
}
