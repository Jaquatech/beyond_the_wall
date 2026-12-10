using System;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Player;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Root <see cref="CanvasLayer"/> coordinating all five game UI overlays and panels,
/// managing modal hotkeys (<c>[C]</c>, <c>[K]</c>, <c>[F]</c>, <c>[Esc]</c>),
/// <see cref="GameSession.IsUiModalOpen"/>, and <see cref="Godot.Input.MouseMode"/> switching.
/// </summary>
public partial class GameUiRoot : CanvasLayer
{
    private const string SelfTestFlag = "--self-test";
    private const string SmokeGpuFlag = "--smoke-gpu";
    private const string BenchGpuFlag = "--bench-gpu";

    /// <summary>
    /// Active singleton instance of <see cref="GameUiRoot"/>.
    /// </summary>
    public static GameUiRoot? Instance { get; private set; }

    private TitleAndIntroOverlay _titleOverlay = null!;
    private HudOverlay _hudOverlay = null!;
    private CharacterInventoryPanel _characterPanel = null!;
    private SkillTreePanel _skillTreePanel = null!;
    private ForgeCraftingPanel _forgePanel = null!;
    private TownStashPanel _townStashPanel = null!;
    private WorldMapPanel _worldMapPanel = null!;
    private QuestJournalPanel _questJournalPanel = null!;
    private NpcDialoguePanel _npcDialoguePanel = null!;
    private ElderDungeonPanel _elderDungeonPanel = null!;
    private SystemPausePanel _systemPausePanel = null!;
    private LootFilterPanel _lootFilterPanel = null!;
    private StoryScreenOverlay _storyOverlay = null!;
    private ActOneVictoryOverlay _victoryOverlay = null!;
    private DeathRecapOverlay _deathRecapOverlay = null!;
    private BootSplashController _bootSplash = null!;

    private bool _isHeadless;
    private bool _isSelfTest;
    private bool _isSmokeGpu;
    private bool _titleHiddenForStory;
    private bool _manualPauseActive;
    private bool _focusLostPaused;

    /// <summary>
    /// Gets whether the game world is currently paused by a modal panel, manual <c>[P]</c> pause,
    /// or OS window focus loss.
    /// </summary>
    public bool IsWorldPaused => GetTree().Paused;

    /// <inheritdoc />
    public override void _EnterTree()
    {
        if (Instance is not null && Instance != this)
        {
            GD.PushWarning("[GameUiRoot] Duplicate GameUiRoot instance detected; keeping existing Instance.");
            return;
        }

        Instance = this;
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (GameSession.Instance is { } session)
        {
            session.SessionStarted -= OnSessionStarted;
            session.PlayerDied -= OnPlayerDied;
            session.PlayerRespawned -= OnPlayerRespawned;
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        Layer = 10;
        ProcessMode = ProcessModeEnum.Always;
        _isHeadless = string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);

        BuildOverlays();
        WireSignals();

        _isSelfTest = HasCommandLineFlag(SelfTestFlag);
        _isSmokeGpu = HasCommandLineFlag(SmokeGpuFlag) || HasCommandLineFlag(BenchGpuFlag);
        bool hasActiveCharacter = GameSession.Instance?.ActiveCharacter is not null;

        if (_isSelfTest)
        {
            _titleOverlay.Visible = false;
            _hudOverlay.Visible = hasActiveCharacter;
        }
        else
        {
            _titleOverlay.Visible = !hasActiveCharacter;
            _hudOverlay.Visible = hasActiveCharacter;
            if (!_isSmokeGpu && !_isHeadless && !hasActiveCharacter)
            {
                _bootSplash.StartIntro();
            }
        }

        _characterPanel.Visible = false;
        _skillTreePanel.Visible = false;
        _forgePanel.Visible = false;
        _townStashPanel.Visible = false;
        _worldMapPanel.Visible = false;
        _questJournalPanel.Visible = false;
        _npcDialoguePanel.Visible = false;
        _elderDungeonPanel.Visible = false;
        _systemPausePanel.Visible = false;
        _lootFilterPanel.Visible = false;
        _storyOverlay.Visible = false;
        _victoryOverlay.Visible = false;
        _deathRecapOverlay.Visible = false;

        SyncModalAndMouseState();
    }

    /// <inheritdoc />
    public override void _Notification(int what)
    {
        if (_titleOverlay is null || !IsInsideTree() || _isSelfTest || _isHeadless)
        {
            return;
        }

        if (what == NotificationApplicationFocusOut || what == NotificationWMWindowFocusOut)
        {
            _focusLostPaused = true;
            SyncModalAndMouseState();
        }
        else if (what == NotificationApplicationFocusIn || what == NotificationWMWindowFocusIn)
        {
            _focusLostPaused = false;
            SyncModalAndMouseState();
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (_focusLostPaused &&
            (@event is InputEventKey { Pressed: true } || @event is InputEventMouseButton { Pressed: true }))
        {
            _focusLostPaused = false;
            SyncModalAndMouseState();
        }
    }

    /// <inheritdoc />
    public override void _UnhandledInput(InputEvent @event)
    {
        if (_bootSplash.Visible || _titleOverlay.Visible || _deathRecapOverlay.Visible || GameSession.Instance?.ActiveCharacter is null)
        {
            return;
        }

        if (_systemPausePanel.IsCapturingKeybind || _skillTreePanel.IsCapturingKeybind)
        {
            return;
        }

        if (@event.IsActionPressed("toggle_quest_tracker") && !HasAnyModalPanelOpen())
        {
            _hudOverlay.ToggleQuestTrackerVisibility();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event.IsActionPressed("toggle_character"))
        {
            ToggleCharacterPanel();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event.IsActionPressed("toggle_skills"))
        {
            ToggleSkillTreePanel();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event.IsActionPressed("toggle_map"))
        {
            ToggleWorldMapPanel();
            GetViewport().SetInputAsHandled();
            return;
        }

        bool isEscOrStart = (@event is InputEventKey escKey && escKey.Pressed && !escKey.Echo && escKey.Keycode == Key.Escape)
            || (@event is InputEventJoypadButton joyBtn && joyBtn.Pressed && joyBtn.ButtonIndex == JoyButton.Start);

        if (isEscOrStart)
        {
            if (_storyOverlay.Visible)
            {
                _storyOverlay.StopNarrationAndClose();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (_lootFilterPanel.Visible)
            {
                ReturnFromLootFilterToSettings();
            }
            else if (_characterPanel.Visible || _skillTreePanel.Visible || _forgePanel.Visible || _townStashPanel.Visible || _worldMapPanel.Visible || _questJournalPanel.Visible || _npcDialoguePanel.Visible || _elderDungeonPanel.Visible || _victoryOverlay.Visible)
            {
                CloseAllModals();
            }
            else
            {
                ToggleSystemMenu();
            }

            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo)
        {
            if (keyEvent.Keycode == Key.G || keyEvent.Keycode == Key.F3)
            {
                _hudOverlay.ToggleFpsDisplay();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (keyEvent.Keycode == Key.L && GameSession.Instance?.IsUiModalOpen != true)
            {
                _hudOverlay.ToggleLootFilter();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (keyEvent.Keycode == Key.F)
            {
                ToggleForgePanel();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (keyEvent.Keycode == Key.B)
            {
                ToggleTownStashPanel();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (keyEvent.Keycode == Key.V)
            {
                ToggleTownPortalPanel();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (keyEvent.Keycode == Key.J)
            {
                ToggleQuestJournalPanel();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (keyEvent.Keycode == Key.E && !HasAnyModalPanelOpen())
            {
                if (PlayerController3D.Instance is { } player && LaplandWorldBuilder.Instance is { } world)
                {
                    if (world.IsPlayerNearTownStash(player.GlobalPosition))
                    {
                        ToggleTownStashPanel();
                        GetViewport().SetInputAsHandled();
                        return;
                    }

                    if (world.IsPlayerNearHealingWell(player.GlobalPosition))
                    {
                        if (GameSession.Instance is { } wellSession)
                        {
                            int added = wellSession.AddPotions(GameSession.MaxHealthPotions);
                            wellSession.Heal(wellSession.Stats.MaxHealth);
                            wellSession.RestoreResource(wellSession.Stats.MaxResource);
                            BeyondTheWall.Core.Audio.NordicAudioService.Play(BeyondTheWall.Core.Audio.NordicSfxKind.PotionGulp);
                            BeyondTheWall.Gameplay.Combat.CombatVfxFactory.SpawnAuraPulse(
                                player.GetParent() ?? player,
                                player,
                                player.GlobalPosition,
                                2.3f,
                                new Color(0.28f, 0.96f, 0.68f),
                                0.55f,
                                1);
                            wellSession.PostNotification(added > 0
                                ? $"✦ Rovakylä Healing Well — Refilled +{added} Potion(s) (10/10) & restored full Life!"
                                : "✦ Rovakylä Healing Well — Life & Resource fully restored (Belt 10/10).");
                        }
                        GetViewport().SetInputAsHandled();
                        return;
                    }

                    if (world.IsPlayerNearVictoryExitPortal(player.GlobalPosition))
                    {
                        TryReturnFromChallengeDungeon();
                        GetViewport().SetInputAsHandled();
                        return;
                    }

                    if (world.FindNearestNpc(player.GlobalPosition) is { } nearbyNpc)
                    {
                        OpenNpcDialogue(nearbyNpc.Definition);
                        GetViewport().SetInputAsHandled();
                        return;
                    }

                    if (world.IsPlayerNearElderPortal(player.GlobalPosition))
                    {
                        OpenElderDungeonPanel();
                        GetViewport().SetInputAsHandled();
                        return;
                    }

                    if (world.IsPlayerNearForge(player.GlobalPosition))
                    {
                        ToggleForgePanel();
                        GetViewport().SetInputAsHandled();
                        return;
                    }

                    if (world.FindContainingOccupiedStronghold(player.GlobalPosition) is { } occupiedCamp &&
                        (player.GlobalPosition.DistanceTo(occupiedCamp.StashWorldPosition) <= 5.0f ||
                         player.GlobalPosition.DistanceTo(occupiedCamp.ForgeWorldPosition) <= 5.0f))
                    {
                        GameSession.Instance?.PostNotification(
                            $"⚔ {occupiedCamp.DisplayTitle} is still occupied! Defeat all {occupiedCamp.AliveTotalEnemyCount} raiders & {occupiedCamp.BossTitle} to unlock the Blacksmith & Personal Strongbox!");
                        GetViewport().SetInputAsHandled();
                        return;
                    }

                    if (world.IsPlayerNearTownPortal(player.GlobalPosition))
                    {
                        ToggleTownPortalPanel();
                        GetViewport().SetInputAsHandled();
                        return;
                    }

                    if (world.FindNearestClosedCache(player.GlobalPosition) is { } runicCache)
                    {
                        runicCache.TryOpen();
                        GetViewport().SetInputAsHandled();
                        return;
                    }

                    if (world.FindNearestReadyShrine(player.GlobalPosition) is { } seitaShrine)
                    {
                        seitaShrine.TryInvoke(player);
                        GetViewport().SetInputAsHandled();
                        return;
                    }

                    if (world.FindNearestReadyCairn(player.GlobalPosition) is { } cursedCairn)
                    {
                        cursedCairn.TryTriggerAmbush(player);
                        GetViewport().SetInputAsHandled();
                        return;
                    }

                    if (world.FindNearestTeleportSignpost(player.GlobalPosition) is { } signpost)
                    {
                        OpenWaystonePortalMap(signpost);
                        GetViewport().SetInputAsHandled();
                        return;
                    }

                    if (player.IsSeatedOnThrone || world.IsPlayerNearVornaThrone(player.GlobalPosition))
                    {
                        player.ToggleSitOnVornaThrone(world.VornaThroneSeatWorldPosition, world.VornaThroneStandWorldPosition);
                        GetViewport().SetInputAsHandled();
                        return;
                    }
                }
            }
        }

        if (@event is InputEventKey pauseKey &&
            pauseKey.Pressed &&
            !pauseKey.Echo &&
            pauseKey.Keycode == Key.P &&
            !pauseKey.CtrlPressed &&
            !pauseKey.AltPressed &&
            !pauseKey.MetaPressed &&
            !HasAnyModalPanelOpen())
        {
            ToggleManualPause();
            GetViewport().SetInputAsHandled();
            return;
        }
    }

    /// <summary>
    /// Toggles the Character &amp; Inventory modal panel.
    /// </summary>
    public void ToggleCharacterPanel()
    {
        bool nextState = !_characterPanel.Visible;
        CloseAllModalsInternal();
        _characterPanel.Visible = nextState;
        if (nextState)
        {
            _characterPanel.Refresh();
        }
        SyncModalAndMouseState();
    }

    /// <summary>
    /// Toggles the Skill Tree modal panel.
    /// </summary>
    public void ToggleSkillTreePanel()
    {
        bool nextState = !_skillTreePanel.Visible;
        CloseAllModalsInternal();
        _skillTreePanel.Visible = nextState;
        if (nextState)
        {
            _skillTreePanel.Refresh();
        }
        SyncModalAndMouseState();
    }

    /// <summary>
    /// Returns true when the active hero is currently standing inside Rovakylä Village
    /// OR inside any <b>Liberated Outpost Camp</b> where a Blacksmith Forge &amp; Personal Strongbox are unlocked.
    /// </summary>
    public static bool IsPlayerInTownForForge()
    {
        if (ChallengeDungeonService.IsPlayerInsideDungeon)
        {
            return false;
        }

        if (PlayerController3D.Instance is not { } player || LaplandWorldBuilder.Instance is not { } world)
        {
            return true;
        }

        return world.IsPlayerInSafeSettlement(player.GlobalPosition);
    }

    /// <summary>
    /// Returns true when the active hero can open the Class-Shared Storage Strongbox
    /// (in Rovakylä Village, any Liberated Outpost Camp, or beside a defeated Challenge Rift Boss Strongbox).
    /// </summary>
    public static bool IsPlayerAbleToUseStash()
    {
        if (ChallengeDungeonService.IsPlayerInsideDungeon)
        {
            return ChallengeDungeonService.IsVictoryReturnReady;
        }

        return IsPlayerInTownForForge();
    }

    /// <summary>
    /// Toggles the Blacksmith Forge modal panel (available in Rovakylä Village or any Liberated Outpost Camp).
    /// </summary>
    public void ToggleForgePanel()
    {
        if (!_forgePanel.Visible && !IsPlayerInTownForForge())
        {
            if (PlayerController3D.Instance is { } p &&
                LaplandWorldBuilder.Instance?.FindContainingOccupiedStronghold(p.GlobalPosition) is { } occ)
            {
                GameSession.Instance?.PostNotification(
                    $"⚔ Clear {occ.DisplayTitle} ({occ.AliveTotalEnemyCount} enemies left) & slay {occ.BossTitle} to unlock this Outpost Blacksmith Forge!");
            }
            else
            {
                GameSession.Instance?.PostNotification(
                    "★ Blacksmith Forge is only available in Rovakylä Village or a Liberated Outpost Camp!");
            }
            return;
        }

        bool nextState = !_forgePanel.Visible;
        CloseAllModalsInternal();
        _forgePanel.Visible = nextState;
        if (nextState)
        {
            _forgePanel.Refresh();
        }
        SyncModalAndMouseState();
    }

    /// <summary>
    /// Toggles the full-screen Lapland World Map modal panel (<c>[M]</c>).
    /// </summary>
    public void ToggleWorldMapPanel()
    {
        bool nextState = !_worldMapPanel.Visible;
        CloseAllModalsInternal();
        _worldMapPanel.Visible = nextState;
        if (nextState)
        {
            _worldMapPanel.OpenStandardMap();
        }
        SyncModalAndMouseState();
    }

    /// <summary>
    /// Toggles the Quest Journal panel (<c>[J]</c>).
    /// </summary>
    public void ToggleQuestJournalPanel()
    {
        bool nextState = !_questJournalPanel.Visible;
        CloseAllModalsInternal();
        _questJournalPanel.Visible = nextState;
        if (nextState)
        {
            _questJournalPanel.Refresh();
        }
        SyncModalAndMouseState();
    }

    /// <summary>
    /// Opens the NPC Dialogue &amp; Quest Turn-In panel for <paramref name="npc"/>.
    /// </summary>
    public void OpenNpcDialogue(NpcDefinition npc)
    {
        if (string.Equals(npc.NpcId, "npc_elder_otso", StringComparison.Ordinal))
        {
            OpenElderDungeonPanel();
            return;
        }

        CloseAllModalsInternal();
        _npcDialoguePanel.OpenForNpc(npc);
        _npcDialoguePanel.Visible = true;
        SyncModalAndMouseState();
    }

    /// <summary>
    /// Opens Town Elder Otso's D&amp;D Challenge Rift Portal Generator &amp; Run Stats Chronicle overlay.
    /// </summary>
    public void OpenElderDungeonPanel()
    {
        CloseAllModalsInternal();
        _elderDungeonPanel.OpenAndRefresh();
        _elderDungeonPanel.Visible = true;
        SyncModalAndMouseState();
    }

    private void TryReturnFromChallengeDungeon()
    {
        ChallengeDungeonService.ReturnPlayerToTownAfterVictory();
    }

    /// <summary>
    /// Opens the Rovakylä Blacksmith Forge panel with the specified item preselected (town only).
    /// </summary>
    public void OpenForgeForItem(Guid? itemId)
    {
        if (!IsPlayerInTownForForge())
        {
            GameSession.Instance?.PostNotification(
                "★ Return to Seppä Ilmari's Forge in Rovakylä Village to salvage or temper items!");
            return;
        }

        CloseAllModalsInternal();
        _forgePanel.Visible = true;
        _forgePanel.SelectItem(itemId);
        SyncModalAndMouseState();
    }

    /// <summary>
    /// Toggles the Class-Shared Storage Strongbox (<c>[B]</c>, available in Rovakylä Village,
    /// any Liberated Outpost Camp, or beside the Victory Strongbox in a cleared Challenge Rift).
    /// </summary>
    public void ToggleTownStashPanel()
    {
        if (!_townStashPanel.Visible && !IsPlayerAbleToUseStash())
        {
            if (ChallengeDungeonService.IsPlayerInsideDungeon)
            {
                GameSession.Instance?.PostNotification(
                    "⚔ Slay the Rift Overlord first to summon your Personal Storage Strongbox!");
            }
            else if (PlayerController3D.Instance is { } p &&
                LaplandWorldBuilder.Instance?.FindContainingOccupiedStronghold(p.GlobalPosition) is { } occ)
            {
                GameSession.Instance?.PostNotification(
                    $"⚔ Clear {occ.DisplayTitle} ({occ.AliveTotalEnemyCount} enemies left) & slay {occ.BossTitle} to unlock your Personal Class Strongbox here!");
            }
            else
            {
                GameSession.Instance?.PostNotification(
                    "❖ Your Class Storage Strongbox is available in Rovakylä Village or any Liberated Outpost Camp!");
            }
            return;
        }

        bool nextState = !_townStashPanel.Visible;
        CloseAllModalsInternal();
        _townStashPanel.Visible = nextState;
        if (nextState)
        {
            _townStashPanel.Refresh();
        }
        SyncModalAndMouseState();
    }

    /// <summary>
    /// Opens the Rovakylä Town Storage Strongbox with a backpack item preselected for storage (town only).
    /// </summary>
    public void OpenTownStashForItem(Guid? itemId)
    {
        if (!IsPlayerAbleToUseStash())
        {
            GameSession.Instance?.PostNotification(
                ChallengeDungeonService.IsPlayerInsideDungeon
                    ? "⚔ Slay the Rift Overlord first to summon your Personal Storage Strongbox!"
                    : "❖ Return to Rovakylä Village to store items in your Class Strongbox!");
            return;
        }

        CloseAllModalsInternal();
        _townStashPanel.Visible = true;
        _townStashPanel.PreselectBagItem(itemId);
        SyncModalAndMouseState();
    }

    /// <summary>
    /// Opens or toggles the interactive World Map in Waystone Portal Travel Mode (<c>[V]</c> in town,
    /// <c>[E]</c> at Rovakylä's Portal Arch, or <c>[E]</c> at any Frontier Roadside Signpost).
    /// </summary>
    public void ToggleTownPortalPanel()
    {
        if (_worldMapPanel.Visible)
        {
            CloseAllModals();
            return;
        }

        if (ChallengeDungeonService.IsPlayerInsideDungeon)
        {
            GameSession.Instance?.PostNotification(
                "❖ Waystone Portals are sealed inside an Elder Challenge Rift! Defeat the Yellow Boss to open the Golden Return Portal.");
            return;
        }

        LaplandWorldBuilder.RoadsideSignpostInfo? nearSign = null;
        if (PlayerController3D.Instance is { } player && LaplandWorldBuilder.Instance is { } world)
        {
            nearSign = world.FindNearestTeleportSignpost(player.GlobalPosition, 6.0f);
        }

        if (!IsPlayerInTownForForge() && nearSign is null)
        {
            GameSession.Instance?.PostNotification(
                "❖ Stand in Rovakylä Village [V] or beside any Frontier Road Sign [E] to step through a Waystone Portal!");
            return;
        }

        OpenWaystonePortalMap(nearSign);
    }

    /// <summary>
    /// Opens the interactive World Map focused on Waystone Portal &amp; Roadside Signpost travel.
    /// </summary>
    public void OpenWaystonePortalMap(LaplandWorldBuilder.RoadsideSignpostInfo? fromSignpost = null)
    {
        if (ChallengeDungeonService.IsPlayerInsideDungeon)
        {
            GameSession.Instance?.PostNotification(
                "❖ Waystone Portals are sealed inside an Elder Challenge Rift! Defeat the Yellow Boss to open the Golden Return Portal.");
            return;
        }

        CloseAllModalsInternal();
        _worldMapPanel.Visible = true;
        _worldMapPanel.OpenForWaystonePortal(fromSignpost);
        SyncModalAndMouseState();
    }

    /// <summary>
    /// Toggles the Escape System / Pause / Exit menu modal panel.
    /// </summary>
    public void ToggleSystemMenu()
    {
        bool nextState = !_systemPausePanel.Visible;
        CloseAllModalsInternal();
        _systemPausePanel.Visible = nextState;
        if (nextState)
        {
            _systemPausePanel.ResetToMainTab();
            _systemPausePanel.Refresh();
        }
        SyncModalAndMouseState();
        if (!nextState)
        {
            FocusGameWindow();
        }
    }

    private void OpenLootFilterPanel()
    {
        CloseAllModalsInternal();
        _lootFilterPanel.Refresh();
        _lootFilterPanel.Visible = true;
        SyncModalAndMouseState();
    }

    private void ReturnFromLootFilterToSettings()
    {
        _lootFilterPanel.Visible = false;
        _systemPausePanel.Refresh();
        _systemPausePanel.Visible = true;
        SyncModalAndMouseState();
    }

    /// <summary>
    /// Toggles manual world pause (<c>[P]</c>) during active gameplay.
    /// </summary>
    public void ToggleManualPause()
    {
        if (_titleOverlay.Visible || _deathRecapOverlay.Visible || GameSession.Instance?.ActiveCharacter is null)
        {
            return;
        }

        _manualPauseActive = !_manualPauseActive;
        SyncModalAndMouseState();
        if (!_manualPauseActive && !HasAnyModalPanelOpen() && !_focusLostPaused)
        {
            FocusGameWindow();
        }
    }

    /// <summary>
    /// Closes all modal gameplay panels (Character, Skill Tree, Forge, and System Menu)
    /// and clears any active manual pause.
    /// </summary>
    public void CloseAllModals()
    {
        _manualPauseActive = false;
        CloseAllModalsInternal();
        SyncModalAndMouseState();
        GetViewport()?.GuiReleaseFocus();
        if (!_titleOverlay.Visible && !_focusLostPaused)
        {
            FocusGameWindow();
        }
    }

    /// <summary>
    /// Opens an illustrated static Nordic Storyboard tale by ID (safe no-op in <c>--self-test</c> / headless).
    /// </summary>
    public void OpenStoryScreen(string storyId)
    {
        if (_isSelfTest || _isHeadless)
        {
            return;
        }

        NordicStoryDefinition? story = NordicStoryCatalog.GetStory(storyId);
        if (story is null)
        {
            return;
        }

        if (!_titleOverlay.Visible)
        {
            CloseAllModalsInternal();
        }
        else
        {
            // Launched from the Title / Champions screen: hide the menu while the prologue plays, restore it on close.
            _titleHiddenForStory = true;
            _titleOverlay.Visible = false;
        }

        _storyOverlay.OpenStory(story);
        _storyOverlay.Visible = true;
        MoveChild(_storyOverlay, GetChildCount() - 1); // Always draw the story above every other overlay
        SyncModalAndMouseState();
    }

    /// <summary>
    /// Opens the celebratory Act I Completion Herald card when crossing Beyond the Wall.
    /// </summary>
    public void ShowActOneVictoryHerald()
    {
        if (GameSession.Instance?.ActiveCharacter is not { } hero)
        {
            return;
        }

        CloseAllModalsInternal();
        _victoryOverlay.RefreshForHero(hero);
        _victoryOverlay.Visible = true;
        SyncModalAndMouseState();
    }

    private void BuildOverlays()
    {
        _hudOverlay = new HudOverlay { Name = "HudOverlay" };
        AddChild(_hudOverlay);

        _characterPanel = new CharacterInventoryPanel { Name = "CharacterInventoryPanel" };
        AddChild(_characterPanel);

        _skillTreePanel = new SkillTreePanel { Name = "SkillTreePanel" };
        AddChild(_skillTreePanel);

        _forgePanel = new ForgeCraftingPanel { Name = "ForgeCraftingPanel" };
        AddChild(_forgePanel);

        _townStashPanel = new TownStashPanel { Name = "TownStashPanel" };
        AddChild(_townStashPanel);

        _worldMapPanel = new WorldMapPanel { Name = "WorldMapPanel" };
        AddChild(_worldMapPanel);

        _questJournalPanel = new QuestJournalPanel { Name = "QuestJournalPanel" };
        AddChild(_questJournalPanel);

        _npcDialoguePanel = new NpcDialoguePanel { Name = "NpcDialoguePanel" };
        AddChild(_npcDialoguePanel);

        _elderDungeonPanel = new ElderDungeonPanel { Name = "ElderDungeonPanel" };
        AddChild(_elderDungeonPanel);

        _systemPausePanel = new SystemPausePanel { Name = "SystemPausePanel" };
        AddChild(_systemPausePanel);

        _lootFilterPanel = new LootFilterPanel { Name = "LootFilterPanel" };
        AddChild(_lootFilterPanel);

        _victoryOverlay = new ActOneVictoryOverlay { Name = "ActOneVictoryOverlay" };
        AddChild(_victoryOverlay);

        _storyOverlay = new StoryScreenOverlay { Name = "StoryScreenOverlay" };
        AddChild(_storyOverlay);

        _deathRecapOverlay = new DeathRecapOverlay { Name = "DeathRecapOverlay" };
        AddChild(_deathRecapOverlay);

        _titleOverlay = new TitleAndIntroOverlay { Name = "TitleAndIntroOverlay" };
        AddChild(_titleOverlay);

        _bootSplash = new BootSplashController { Name = "BootSplashOverlay" };
        AddChild(_bootSplash);
    }

    private void WireSignals()
    {
        _bootSplash.Finished += SyncModalAndMouseState;
        _hudOverlay.SkillsButtonPressed += ToggleSkillTreePanel;
        _hudOverlay.ForgeButtonPressed += ToggleForgePanel;
        _hudOverlay.StashButtonPressed += ToggleTownStashPanel;
        _hudOverlay.PortalButtonPressed += ToggleTownPortalPanel;
        _hudOverlay.SignpostInteractPressed += OpenWaystonePortalMap;
        _hudOverlay.MapButtonPressed += ToggleWorldMapPanel;
        _hudOverlay.QuestsButtonPressed += ToggleQuestJournalPanel;
        _hudOverlay.NpcInteractPressed += OpenNpcDialogue;
        _hudOverlay.ElderPortalInteractPressed += OpenElderDungeonPanel;
        _hudOverlay.VictoryExitInteractPressed += TryReturnFromChallengeDungeon;

        _characterPanel.CloseRequested += CloseAllModals;
        _characterPanel.OpenForgeRequested += OpenForgeForItem;
        _characterPanel.OpenStashRequested += OpenTownStashForItem;

        _skillTreePanel.CloseRequested += CloseAllModals;

        _forgePanel.CloseRequested += CloseAllModals;
        _forgePanel.GearModified += OnForgeGearModified;

        _townStashPanel.CloseRequested += CloseAllModals;

        _worldMapPanel.CloseRequested += CloseAllModals;
        _questJournalPanel.CloseRequested += CloseAllModals;
        _npcDialoguePanel.CloseRequested += CloseAllModals;
        _elderDungeonPanel.CloseRequested += CloseAllModals;
        _victoryOverlay.ContinueAdventureRequested += CloseAllModals;
        _storyOverlay.Closed += () =>
        {
            _storyOverlay.Visible = false;
            if (_titleHiddenForStory)
            {
                _titleHiddenForStory = false;
                _titleOverlay.Visible = true;
            }
            SyncModalAndMouseState();
            if (!_titleOverlay.Visible && !_focusLostPaused)
            {
                FocusGameWindow();
            }
        };

        _systemPausePanel.ResumeRequested += CloseAllModals;
        _systemPausePanel.ReturnToCharacterSelectRequested += OnReturnToCharacterSelect;
        _systemPausePanel.OpenCharacterRequested += ToggleCharacterPanel;
        _systemPausePanel.OpenSkillsRequested += ToggleSkillTreePanel;
        _systemPausePanel.OpenForgeRequested += ToggleForgePanel;
        _systemPausePanel.OpenQuestsRequested += ToggleQuestJournalPanel;
        _systemPausePanel.OpenMapRequested += ToggleWorldMapPanel;
        _systemPausePanel.OpenLootFilterRequested += OpenLootFilterPanel;
        _lootFilterPanel.BackRequested += ReturnFromLootFilterToSettings;

        _deathRecapOverlay.RespawnInTownRequested += () => GameSession.Instance?.RespawnPlayerInTown();
        _deathRecapOverlay.ReturnToTitleRequested += OnReturnToCharacterSelect;

        if (GameSession.Instance is { } session)
        {
            session.SessionStarted += OnSessionStarted;
            session.PlayerDied += OnPlayerDied;
            session.PlayerRespawned += OnPlayerRespawned;
        }
    }

    private void OnSessionStarted()
    {
        _manualPauseActive = false;
        _titleHiddenForStory = false;
        _titleOverlay.Visible = false;
        _deathRecapOverlay.Visible = false;
        _hudOverlay.Visible = true;
        CloseAllModalsInternal();
        _hudOverlay.RefreshAll();
        SyncModalAndMouseState();
        FocusGameWindow();
    }

    private void OnReturnToCharacterSelect()
    {
        if (BeyondTheWall.Gameplay.World.ChallengeDungeonService.IsPlayerInsideDungeon)
        {
            BeyondTheWall.Gameplay.World.ChallengeDungeonService.AbandonRiftAndReturnToTown(out _);
        }
        GameSession.Instance?.SaveActiveCharacter();
        _manualPauseActive = false;
        CloseAllModalsInternal();
        _deathRecapOverlay.Visible = false;
        _hudOverlay.Visible = false;
        _titleOverlay.Visible = true;
        _titleOverlay.OpenHeroHallDirectly();
        SyncModalAndMouseState();
    }

    private void OnPlayerDied(PlayerDeathReport report)
    {
        _manualPauseActive = false;
        CloseAllModalsInternal();
        _deathRecapOverlay.ShowReport(report);
        _deathRecapOverlay.Visible = true;
        SyncModalAndMouseState();
    }

    private void OnPlayerRespawned()
    {
        _deathRecapOverlay.Visible = false;
        SyncModalAndMouseState();
        FocusGameWindow();
    }

    private void OnForgeGearModified()
    {
        _characterPanel.Refresh();
        _hudOverlay.RefreshAll();
    }

    private void CloseAllModalsInternal()
    {
        _systemPausePanel.CancelKeybindCapture();
        _skillTreePanel.CancelKeybindCapture();
        _characterPanel.Visible = false;
        _skillTreePanel.Visible = false;
        _forgePanel.Visible = false;
        _townStashPanel.Visible = false;
        _worldMapPanel.Visible = false;
        _questJournalPanel.Visible = false;
        _npcDialoguePanel.Visible = false;
        _elderDungeonPanel.Visible = false;
        _systemPausePanel.Visible = false;
        _lootFilterPanel.Visible = false;
        _storyOverlay.Visible = false;
        _victoryOverlay.Visible = false;
        _deathRecapOverlay.Visible = false;
    }

    private bool HasAnyModalPanelOpen()
    {
        return _characterPanel.Visible
            || _skillTreePanel.Visible
            || _forgePanel.Visible
            || _townStashPanel.Visible
            || _worldMapPanel.Visible
            || _questJournalPanel.Visible
            || _npcDialoguePanel.Visible
            || _elderDungeonPanel.Visible
            || _systemPausePanel.Visible
            || _lootFilterPanel.Visible
            || _storyOverlay.Visible
            || _victoryOverlay.Visible;
    }

    private void SyncModalAndMouseState()
    {
        bool hasSession = GameSession.Instance?.ActiveCharacter is not null;
        bool deathOpen = _deathRecapOverlay.Visible;
        bool modalOpen = _bootSplash.Visible || _titleOverlay.Visible || deathOpen || HasAnyModalPanelOpen();
        bool shouldPauseWorld = !_isSelfTest
            && !_bootSplash.Visible
            && !_titleOverlay.Visible
            && !deathOpen
            && hasSession
            && (HasAnyModalPanelOpen() || _manualPauseActive || _focusLostPaused);

        if (!_isSelfTest && GetTree() is { } tree)
        {
            tree.Paused = shouldPauseWorld;
        }

        if (GameSession.Instance is { } session)
        {
            session.IsUiModalOpen = modalOpen || _manualPauseActive || _focusLostPaused;
        }

        if (_isHeadless)
        {
            return;
        }

        // Always keep the OS cursor Visible (free to move in/out of the window and click HUD buttons).
        Godot.Input.MouseMode = Godot.Input.MouseModeEnum.Visible;
    }

    private void FocusGameWindow()
    {
        if (_isHeadless || _isSelfTest)
        {
            return;
        }

        GetViewport()?.GuiReleaseFocus();
        if (!OS.HasFeature("macos"))
        {
            DisplayServer.WindowMoveToForeground();
            GetWindow()?.GrabFocus();
        }
    }

    private static bool HasCommandLineFlag(string flag)
    {
        return ContainsFlag(OS.GetCmdlineArgs(), flag)
            || ContainsFlag(OS.GetCmdlineUserArgs(), flag);
    }

    private static bool ContainsFlag(string[] args, string flag)
    {
        foreach (string arg in args)
        {
            if (string.Equals(arg, flag, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
