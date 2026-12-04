using System;
using BeyondTheWall.Core.RPG;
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

    /// <summary>
    /// Active singleton instance of <see cref="GameUiRoot"/>.
    /// </summary>
    public static GameUiRoot? Instance { get; private set; }

    private TitleAndIntroOverlay _titleOverlay = null!;
    private HudOverlay _hudOverlay = null!;
    private CharacterInventoryPanel _characterPanel = null!;
    private SkillTreePanel _skillTreePanel = null!;
    private ForgeCraftingPanel _forgePanel = null!;

    private bool _cursorReleasedByEsc;
    private bool _isHeadless;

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

        bool isSelfTest = HasCommandLineFlag(SelfTestFlag);
        bool hasActiveCharacter = GameSession.Instance?.ActiveCharacter is not null;

        if (isSelfTest)
        {
            _titleOverlay.Visible = false;
            _hudOverlay.Visible = hasActiveCharacter;
        }
        else
        {
            _titleOverlay.Visible = !hasActiveCharacter;
            _hudOverlay.Visible = hasActiveCharacter;
        }

        _characterPanel.Visible = false;
        _skillTreePanel.Visible = false;
        _forgePanel.Visible = false;

        SyncModalAndMouseState();
    }

    /// <inheritdoc />
    public override void _UnhandledInput(InputEvent @event)
    {
        if (_titleOverlay.Visible || GameSession.Instance?.ActiveCharacter is null)
        {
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

        if (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo)
        {
            if (keyEvent.Keycode == Key.F)
            {
                ToggleForgePanel();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (keyEvent.Keycode == Key.Escape)
            {
                if (HasAnyModalPanelOpen())
                {
                    CloseAllModals();
                }
                else
                {
                    _cursorReleasedByEsc = !_cursorReleasedByEsc;
                    SyncModalAndMouseState();
                }

                GetViewport().SetInputAsHandled();
            }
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
    /// Toggles the Rovakylä Blacksmith Forge modal panel.
    /// </summary>
    public void ToggleForgePanel()
    {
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
    /// Opens the Rovakylä Blacksmith Forge panel with the specified item preselected.
    /// </summary>
    public void OpenForgeForItem(Guid? itemId)
    {
        CloseAllModalsInternal();
        _forgePanel.Visible = true;
        _forgePanel.SelectItem(itemId);
        SyncModalAndMouseState();
    }

    /// <summary>
    /// Closes all modal gameplay panels (Character, Skill Tree, and Forge).
    /// </summary>
    public void CloseAllModals()
    {
        CloseAllModalsInternal();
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

        _titleOverlay = new TitleAndIntroOverlay { Name = "TitleAndIntroOverlay" };
        AddChild(_titleOverlay);
    }

    private void WireSignals()
    {
        _hudOverlay.CharacterButtonPressed += ToggleCharacterPanel;
        _hudOverlay.SkillsButtonPressed += ToggleSkillTreePanel;
        _hudOverlay.ForgeButtonPressed += ToggleForgePanel;

        _characterPanel.CloseRequested += CloseAllModals;
        _characterPanel.OpenForgeRequested += OpenForgeForItem;

        _skillTreePanel.CloseRequested += CloseAllModals;

        _forgePanel.CloseRequested += CloseAllModals;
        _forgePanel.GearModified += OnForgeGearModified;

        if (GameSession.Instance is { } session)
        {
            session.SessionStarted += OnSessionStarted;
        }
    }

    private void OnSessionStarted()
    {
        _titleOverlay.Visible = false;
        _hudOverlay.Visible = true;
        CloseAllModalsInternal();
        _cursorReleasedByEsc = false;
        _hudOverlay.RefreshAll();
        SyncModalAndMouseState();
    }

    private void OnForgeGearModified()
    {
        _characterPanel.Refresh();
        _hudOverlay.RefreshAll();
    }

    private void CloseAllModalsInternal()
    {
        _characterPanel.Visible = false;
        _skillTreePanel.Visible = false;
        _forgePanel.Visible = false;
        _cursorReleasedByEsc = false;
    }

    private bool HasAnyModalPanelOpen()
    {
        return _characterPanel.Visible
            || _skillTreePanel.Visible
            || _forgePanel.Visible;
    }

    private void SyncModalAndMouseState()
    {
        bool modalOpen = _titleOverlay.Visible || HasAnyModalPanelOpen();
        if (GameSession.Instance is { } session)
        {
            session.IsUiModalOpen = modalOpen;
        }

        if (_isHeadless)
        {
            return;
        }

        bool showCursor = modalOpen || _cursorReleasedByEsc;
        Godot.Input.MouseMode = showCursor
            ? Godot.Input.MouseModeEnum.Visible
            : Godot.Input.MouseModeEnum.Captured;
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
