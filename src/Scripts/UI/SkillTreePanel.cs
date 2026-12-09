using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Input;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Custom canvas control responsible for drawing glowing prerequisite lines and positioning clickable skill nodes.
/// </summary>
internal sealed partial class SkillGraphCanvas : Control
{
    private const float NodeWidth = 148f;
    private const float NodeHeight = 68f;
    private const float PadX = 96f;
    private const float PadY = 58f;

    private readonly Dictionary<string, Button> _nodeButtons = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Vector2> _nodeCenters = new(StringComparer.Ordinal);

    private IReadOnlyList<SkillNodeDefinition> _nodes = Array.Empty<SkillNodeDefinition>();
    private CharacterSaveData? _character;
    private string? _selectedNodeId;

    public event Action<string>? NodeSelected;

    public override void _Ready()
    {
        ClipContents = true;
        Resized += LayoutNodeButtons;
    }

    public void SetData(
        IReadOnlyList<SkillNodeDefinition> nodes,
        CharacterSaveData? character,
        string? selectedNodeId)
    {
        _nodes = nodes;
        _character = character;
        _selectedNodeId = selectedNodeId;
        RebuildNodeButtons();
        LayoutNodeButtons();
        QueueRedraw();
    }

    public override void _Draw()
    {
        Vector2 size = Size;
        if (size.X <= 1f || size.Y <= 1f)
        {
            return;
        }

        // Painted Cosmic-Nordic Constellation & Rune-Wheel Sky Backdrop
        DrawRect(new Rect2(Vector2.Zero, size), new Color(0.03f, 0.045f, 0.075f, 1f), true);
        if (UiThemeHelper.LoadUiArtTexture(UiThemeHelper.SkillConstellationBgPath) is { } skyTex)
        {
            Vector2 ts = skyTex.GetSize();
            if (ts.X > 1f && ts.Y > 1f)
            {
                float scale = MathF.Max(size.X / ts.X, size.Y / ts.Y);
                Vector2 drawSz = ts * scale;
                Vector2 pos = (size - drawSz) * 0.5f;
                DrawTextureRect(skyTex, new Rect2(pos, drawSz), false);
            }
        }

        // Subtle golden star-chart coordinate lines
        var gridColor = new Color(0.55f, 0.68f, 0.85f, 0.07f);
        for (int gx = 1; gx < 8; gx++)
        {
            float x = size.X * (gx / 8f);
            DrawLine(new Vector2(x, 0f), new Vector2(x, size.Y), gridColor, 1f);
        }
        for (int gy = 1; gy < 6; gy++)
        {
            float y = size.Y * (gy / 6f);
            DrawLine(new Vector2(0f, y), new Vector2(size.X, y), gridColor, 1f);
        }

        if (_nodes.Count == 0)
        {
            return;
        }

        var nodeById = new Dictionary<string, SkillNodeDefinition>(StringComparer.Ordinal);
        foreach (SkillNodeDefinition node in _nodes)
        {
            nodeById[node.NodeId] = node;
        }

        foreach (SkillNodeDefinition child in _nodes)
        {
            if (string.IsNullOrWhiteSpace(child.PrerequisiteNodeId))
            {
                continue;
            }

            if (!nodeById.ContainsKey(child.PrerequisiteNodeId))
            {
                continue;
            }

            if (!_nodeCenters.TryGetValue(child.PrerequisiteNodeId, out Vector2 fromPos) ||
                !_nodeCenters.TryGetValue(child.NodeId, out Vector2 toPos))
            {
                continue;
            }

            int parentRank = GetRank(child.PrerequisiteNodeId);
            int childRank = GetRank(child.NodeId);
            bool canAllocate = _character is not null
                && SkillTreeCatalog.CanAllocateNode(_character, child.NodeId, out _);

            Color coreColor;
            Color glowColor;
            float coreWidth;

            if (parentRank > 0 && childRank > 0)
            {
                coreColor = UiThemeHelper.GoldAccent;
                glowColor = new Color(UiThemeHelper.GoldAccent.R, UiThemeHelper.GoldAccent.G, UiThemeHelper.GoldAccent.B, 0.28f);
                coreWidth = 3.0f;
            }
            else if (parentRank > 0 && canAllocate)
            {
                coreColor = UiThemeHelper.CraftedCyan;
                glowColor = new Color(UiThemeHelper.CraftedCyan.R, UiThemeHelper.CraftedCyan.G, UiThemeHelper.CraftedCyan.B, 0.25f);
                coreWidth = 2.6f;
            }
            else if (parentRank > 0)
            {
                coreColor = UiThemeHelper.BronzeBorder;
                glowColor = new Color(UiThemeHelper.BronzeBorder.R, UiThemeHelper.BronzeBorder.G, UiThemeHelper.BronzeBorder.B, 0.16f);
                coreWidth = 2.0f;
            }
            else
            {
                coreColor = new Color(0.28f, 0.27f, 0.25f, 0.72f);
                glowColor = new Color(0.18f, 0.17f, 0.16f, 0.18f);
                coreWidth = 1.8f;
            }

            DrawLine(fromPos, toPos, glowColor, coreWidth + 6.5f, antialiased: true);
            DrawLine(fromPos, toPos, coreColor, coreWidth, antialiased: true);

            Vector2 mid = (fromPos + toPos) * 0.5f;
            DrawCircle(mid, 5.2f, new Color(0.04f, 0.05f, 0.08f, 0.92f));
            DrawCircle(mid, 3.4f, coreColor);
        }

        // Radial star-glow halos behind allocated and unlockable skill nodes
        foreach (SkillNodeDefinition n in _nodes)
        {
            if (!_nodeCenters.TryGetValue(n.NodeId, out Vector2 center))
            {
                continue;
            }

            int r = GetRank(n.NodeId);
            bool canAlloc = _character is not null && SkillTreeCatalog.CanAllocateNode(_character, n.NodeId, out _);
            bool sel = string.Equals(_selectedNodeId, n.NodeId, StringComparison.Ordinal);

            if (r > 0 || canAlloc || sel)
            {
                Color halo = r > 0
                    ? new Color(1.0f, 0.78f, 0.26f, sel ? 0.24f : 0.15f)
                    : canAlloc
                        ? new Color(0.32f, 0.86f, 1.0f, 0.14f)
                        : new Color(0.95f, 0.85f, 0.55f, 0.12f);
                DrawCircle(center, 58f, halo);
                DrawArc(center, 50f, 0f, Mathf.Tau, 28, new Color(halo.R, halo.G, halo.B, halo.A * 1.6f), 1.4f);
            }
        }
    }

    private void RebuildNodeButtons()
    {
        foreach (Button btn in _nodeButtons.Values)
        {
            btn.QueueFree();
        }
        _nodeButtons.Clear();

        foreach (SkillNodeDefinition node in _nodes)
        {
            int rank = GetRank(node.NodeId);
            bool canAllocate = _character is not null
                && SkillTreeCatalog.CanAllocateNode(_character, node.NodeId, out _);
            bool isSelected = string.Equals(_selectedNodeId, node.NodeId, StringComparison.Ordinal);

            Color borderColor;
            Color titleColor;
            Color cardBg;
            if (rank >= node.MaxRank)
            {
                borderColor = UiThemeHelper.GoldAccent;
                titleColor = UiThemeHelper.GoldAccent;
                cardBg = new Color(0.17f, 0.135f, 0.065f, 0.98f);
            }
            else if (rank > 0)
            {
                borderColor = UiThemeHelper.GoldAccent;
                titleColor = UiThemeHelper.PaleGoldText;
                cardBg = new Color(0.14f, 0.115f, 0.065f, 0.98f);
            }
            else if (canAllocate)
            {
                borderColor = new Color(0.34f, 0.68f, 0.78f, 0.90f);
                titleColor = new Color(0.76f, 0.82f, 0.86f);
                cardBg = UiThemeHelper.SlotEmptyBg;
            }
            else
            {
                borderColor = UiThemeHelper.IronBorder;
                titleColor = new Color(0.45f, 0.45f, 0.48f);
                cardBg = new Color(0.045f, 0.048f, 0.058f, 0.92f);
            }

            var btn = new Button
            {
                Size = new Vector2(NodeWidth, NodeHeight),
                CustomMinimumSize = new Vector2(NodeWidth, NodeHeight)
            };
            UiThemeHelper.ApplyCardButtonTheme(btn, borderColor, isSelected: isSelected, paddingH: 6, paddingV: 4);
            if (!isSelected)
            {
                btn.AddThemeStyleboxOverride("normal", UiThemeHelper.CreateButtonStyle(cardBg, borderColor, rank > 0 ? 2 : 1, 4, 6, 4));
            }

            string capturedId = node.NodeId;
            btn.Pressed += () => NodeSelected?.Invoke(capturedId);

            var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
            margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            margin.AddThemeConstantOverride("margin_left", 7);
            margin.AddThemeConstantOverride("margin_right", 7);
            margin.AddThemeConstantOverride("margin_top", 5);
            margin.AddThemeConstantOverride("margin_bottom", 5);
            btn.AddChild(margin);

            var vbox = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            vbox.AddThemeConstantOverride("separation", 2);
            margin.AddChild(vbox);

            var topRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            vbox.AddChild(topRow);

            Label tierLbl = UiThemeHelper.CreateStyledLabel(
                GetShortTierLabel(node.Tier),
                GetTierColor(node.Tier),
                10);
            tierLbl.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            tierLbl.MouseFilter = MouseFilterEnum.Ignore;
            topRow.AddChild(tierLbl);

            string rankBadgeText = rank == 0 && _character is not null && _character.Level < node.RequiredCharacterLevel
                ? $"Lv{node.RequiredCharacterLevel} • 0/{node.MaxRank}"
                : $"{rank}/{node.MaxRank}";
            Label rankLbl = UiThemeHelper.CreateStyledLabel(
                rankBadgeText,
                rank > 0 ? UiThemeHelper.GoldAccent : UiThemeHelper.MutedText,
                10);
            rankLbl.MouseFilter = MouseFilterEnum.Ignore;
            topRow.AddChild(rankLbl);

            Label nameLbl = UiThemeHelper.CreateStyledLabel(node.DisplayName, titleColor, 12, wrap: true);
            nameLbl.SizeFlagsVertical = SizeFlags.ExpandFill;
            nameLbl.MouseFilter = MouseFilterEnum.Ignore;
            vbox.AddChild(nameLbl);

            AddChild(btn);
            _nodeButtons[node.NodeId] = btn;
        }
    }

    private void LayoutNodeButtons()
    {
        _nodeCenters.Clear();
        Vector2 canvasSize = Size;
        if (canvasSize.X <= 10f || canvasSize.Y <= 10f || _nodes.Count == 0)
        {
            return;
        }

        float minX = 0f;
        float maxX = 800f;
        float minY = 0f;
        float maxY = 500f;

        foreach (SkillNodeDefinition node in _nodes)
        {
            minX = MathF.Min(minX, node.GraphPosition.X);
            maxX = MathF.Max(maxX, node.GraphPosition.X);
            minY = MathF.Min(minY, node.GraphPosition.Y);
            maxY = MathF.Max(maxY, node.GraphPosition.Y);
        }

        float spanX = MathF.Max(1f, maxX - minX);
        float spanY = MathF.Max(1f, maxY - minY);
        float usableW = MathF.Max(100f, canvasSize.X - (PadX * 2f));
        float usableH = MathF.Max(100f, canvasSize.Y - (PadY * 2f));

        foreach (SkillNodeDefinition node in _nodes)
        {
            float nx = (node.GraphPosition.X - minX) / spanX;
            float ny = (node.GraphPosition.Y - minY) / spanY;
            Vector2 center = new(PadX + (nx * usableW), PadY + (ny * usableH));
            _nodeCenters[node.NodeId] = center;

            if (_nodeButtons.TryGetValue(node.NodeId, out Button? btn))
            {
                btn.Position = center - (new Vector2(NodeWidth, NodeHeight) * 0.5f);
            }
        }

        QueueRedraw();
    }

    private int GetRank(string nodeId)
    {
        if (_character is null)
        {
            return 0;
        }

        return _character.AllocatedSkillNodes.TryGetValue(nodeId, out int rank) ? rank : 0;
    }

    private static string GetShortTierLabel(SkillClusterTier tier)
    {
        return tier switch
        {
            SkillClusterTier.Basic => "BASIC",
            SkillClusterTier.Core => "CORE",
            SkillClusterTier.Defensive => "DEFENSE",
            SkillClusterTier.Mastery => "MASTERY",
            SkillClusterTier.Ultimate => "ULTIMATE",
            SkillClusterTier.Passive => "PASSIVE",
            _ => tier.ToString().ToUpperInvariant()
        };
    }

    private static Color GetTierColor(SkillClusterTier tier)
    {
        return tier switch
        {
            SkillClusterTier.Basic => UiThemeHelper.ParchmentText,
            SkillClusterTier.Core => UiThemeHelper.GoldAccent,
            SkillClusterTier.Defensive => UiThemeHelper.CraftedCyan,
            SkillClusterTier.Mastery => UiThemeHelper.RarityMagic,
            SkillClusterTier.Ultimate => UiThemeHelper.RarityLegendary,
            SkillClusterTier.Passive => UiThemeHelper.PaleGoldText,
            _ => UiThemeHelper.MutedText
        };
    }
}

/// <summary>
/// Interactive Path of Exile 2 / Diablo IV hybrid skill cluster graph toggled via
/// <c>toggle_skills</c> (<c>[K]</c>), drawing glowing prerequisite links in <see cref="Control._Draw"/>.
/// </summary>
public partial class SkillTreePanel : Control
{

    /// <summary>
    /// Raised when the player clicks the Close button on the Skill Tree panel.
    /// </summary>
    public event Action? CloseRequested;

    private Label _classTitleLabel = null!;
    private Label _unspentPointsLabel = null!;
    private SkillGraphCanvas _canvas = null!;
    private FramedArtBannerControl _inspectorPortrait = null!;

    private Label _nodeNameLabel = null!;
    private Label _nodeMetaLabel = null!;
    private RichTextLabel _nodeDescText = null!;
    private HBoxContainer _rebindRow = null!;
    private Button _rebindButton = null!;
    private Label _rebindStatusLabel = null!;
    private Label _allocationStatusLabel = null!;
    private Button _allocateButton = null!;

    private string? _selectedNodeId;
    private string? _capturingActionName;
    private ulong _captureStartFrame;

    /// <summary>
    /// True while the Skill Tree Node Inspector is waiting for a key or mouse button to rebind a skill.
    /// </summary>
    public bool IsCapturingKeybind => !string.IsNullOrWhiteSpace(_capturingActionName);

    /// <inheritdoc />
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        BuildLayout();
        SubscribeEvents();
        Refresh();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        UnsubscribeEvents();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!Visible || !IsCapturingKeybind)
        {
            return;
        }

        if (Engine.GetProcessFrames() == _captureStartFrame)
        {
            return;
        }

        if (@event is InputEventKey keyEv)
        {
            if (!keyEv.Pressed || keyEv.Echo)
            {
                return;
            }

            if (keyEv.Keycode == Key.Escape)
            {
                _capturingActionName = null;
                ShowRebindStatus("Key assignment cancelled.", UiThemeHelper.MutedText);
                Refresh();
                GetViewport().SetInputAsHandled();
                return;
            }

            HandleCapturedBindingEvent(keyEv);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is InputEventMouseButton mbEv && mbEv.Pressed)
        {
            HandleCapturedBindingEvent(mbEv);
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>
    /// Cancels any active keybinding capture prompt in the Node Inspector.
    /// </summary>
    public void CancelKeybindCapture()
    {
        if (!IsCapturingKeybind)
        {
            return;
        }

        _capturingActionName = null;
        if (_rebindStatusLabel is not null)
        {
            _rebindStatusLabel.Visible = false;
        }
        Refresh();
    }

    /// <summary>
    /// Refreshes the skill tree graph, node states, unspent point counter, and node inspector.
    /// </summary>
    public void Refresh()
    {
        if (_canvas is null || !Visible)
        {
            return;
        }

        CharacterSaveData? character = GameSession.Instance?.ActiveCharacter;
        if (character is null)
        {
            _classTitleLabel.Text = "SKILL TREE";
            _unspentPointsLabel.Text = "0 Skill Points";
            _canvas.SetData(Array.Empty<SkillNodeDefinition>(), null, null);
            _nodeNameLabel.Text = "No Hero Active";
            _nodeMetaLabel.Text = string.Empty;
            _nodeDescText.Text = string.Empty;
            _allocationStatusLabel.Text = string.Empty;
            _allocateButton.Disabled = true;
            return;
        }

        _classTitleLabel.Text = $"SKILL TREE  —  {UiThemeHelper.FormatClassName(character.ClassType)}";
        if (_inspectorPortrait is not null)
        {
            bool isWarrior = character.ClassType == CharacterClassType.Warrior;
            _inspectorPortrait.ArtResPath = isWarrior ? UiThemeHelper.WarriorPortraitPath : UiThemeHelper.SorcererPortraitPath;
            _inspectorPortrait.FrameColor = isWarrior ? UiThemeHelper.WarriorFuryAmber : UiThemeHelper.SorcererManaCyan;
            _inspectorPortrait.QueueRedraw();
        }
        _unspentPointsLabel.Text = character.UnspentSkillPoints == 1
            ? "1 Unspent Skill Point"
            : $"{character.UnspentSkillPoints} Unspent Skill Points";
        _unspentPointsLabel.AddThemeColorOverride(
            "font_color",
            character.UnspentSkillPoints > 0 ? UiThemeHelper.GoldAccent : UiThemeHelper.MutedText);

        IReadOnlyList<SkillNodeDefinition> nodes = SkillTreeCatalog.GetNodesForClass(character.ClassType);
        SkillNodeDefinition? selected = ResolveSelectedNode(nodes);
        _selectedNodeId = selected?.NodeId;

        _canvas.SetData(nodes, character, _selectedNodeId);
        RefreshInspector(character, selected);
    }

    private void BuildLayout()
    {
        var scrim = new ColorRect
        {
            Color = new Color(0.03f, 0.035f, 0.045f, 0.92f),
            MouseFilter = MouseFilterEnum.Stop
        };
        scrim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(scrim);

        var outerMargin = new MarginContainer();
        outerMargin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        outerMargin.AddThemeConstantOverride("margin_left", 96);
        outerMargin.AddThemeConstantOverride("margin_right", 96);
        outerMargin.AddThemeConstantOverride("margin_top", 56);
        outerMargin.AddThemeConstantOverride("margin_bottom", 56);
        AddChild(outerMargin);

        var masterPanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        masterPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.BronzeBorder, 2, 6, 20, 18));
        outerMargin.AddChild(masterPanel);

        var rootVBox = new VBoxContainer();
        rootVBox.AddThemeConstantOverride("separation", 12);
        masterPanel.AddChild(rootVBox);

        // Header
        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 14);
        rootVBox.AddChild(headerRow);

        _classTitleLabel = UiThemeHelper.CreateSectionHeader("SKILL TREE", 22);
        _classTitleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(_classTitleLabel);

        _unspentPointsLabel = UiThemeHelper.CreateStyledLabel("0 Unspent Skill Points", UiThemeHelper.GoldAccent, 18);
        headerRow.AddChild(_unspentPointsLabel);

        var closeBtn = new Button { Text = "Close [K / Esc]" };
        UiThemeHelper.ApplyButtonTheme(closeBtn, fontSize: 14);
        closeBtn.Pressed += () => CloseRequested?.Invoke();
        headerRow.AddChild(closeBtn);

        rootVBox.AddChild(UiThemeHelper.CreateDivider(UiThemeHelper.GoldAccent, 2f));

        // Body split: Graph Canvas | Side Inspector
        var bodyRow = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        bodyRow.AddThemeConstantOverride("separation", 18);
        rootVBox.AddChild(bodyRow);

        var canvasFrame = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.65f
        };
        canvasFrame.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.SlotEmptyBg, UiThemeHelper.IronBorder, 1, 4, 8, 8));
        bodyRow.AddChild(canvasFrame);

        _canvas = new SkillGraphCanvas
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        _canvas.NodeSelected += OnNodeSelected;
        canvasFrame.AddChild(_canvas);

        // Inspector panel
        var inspectorPanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.72f
        };
        inspectorPanel.AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.PanelDarkBg, UiThemeHelper.BronzeBorder, 1, 4, 16, 16));
        bodyRow.AddChild(inspectorPanel);

        var inspVBox = new VBoxContainer();
        inspVBox.AddThemeConstantOverride("separation", 10);
        inspectorPanel.AddChild(inspVBox);

        inspVBox.AddChild(UiThemeHelper.CreateSectionHeader("NODE INSPECTOR", 16));
        _inspectorPortrait = new FramedArtBannerControl
        {
            ArtResPath = UiThemeHelper.WarriorPortraitPath,
            FrameColor = UiThemeHelper.GoldAccent,
            BottomScrimFraction = 0.25f,
            CustomMinimumSize = new Vector2(0f, 96f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        inspVBox.AddChild(_inspectorPortrait);
        inspVBox.AddChild(UiThemeHelper.CreateDivider());

        _nodeNameLabel = UiThemeHelper.CreateStyledLabel("Select a Skill Node", UiThemeHelper.PaleGoldText, 20, wrap: true);
        inspVBox.AddChild(_nodeNameLabel);

        _nodeMetaLabel = UiThemeHelper.CreateStyledLabel("", UiThemeHelper.GoldAccent, 13, wrap: true);
        inspVBox.AddChild(_nodeMetaLabel);

        inspVBox.AddChild(UiThemeHelper.CreateDivider());

        var descScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        inspVBox.AddChild(descScroll);

        _nodeDescText = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ScrollActive = false
        };
        _nodeDescText.AddThemeFontSizeOverride("normal_font_size", 15);
        descScroll.AddChild(_nodeDescText);

        _rebindRow = new HBoxContainer();
        _rebindRow.AddThemeConstantOverride("separation", 8);
        inspVBox.AddChild(_rebindRow);

        Label rebindLabel = UiThemeHelper.CreateStyledLabel("Keybinding:", UiThemeHelper.PaleGoldText, 13);
        rebindLabel.VerticalAlignment = VerticalAlignment.Center;
        _rebindRow.AddChild(rebindLabel);

        _rebindButton = new Button
        {
            Text = "[?]",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 34f)
        };
        UiThemeHelper.ApplyButtonTheme(_rebindButton, fontSize: 13);
        _rebindButton.Pressed += OnRebindButtonPressed;
        _rebindRow.AddChild(_rebindButton);

        _rebindStatusLabel = UiThemeHelper.CreateStyledLabel(string.Empty, UiThemeHelper.DangerRed, 12, wrap: true);
        _rebindStatusLabel.Visible = false;
        inspVBox.AddChild(_rebindStatusLabel);

        _allocationStatusLabel = UiThemeHelper.CreateStyledLabel("", UiThemeHelper.MutedText, 13, wrap: true);
        inspVBox.AddChild(_allocationStatusLabel);

        _allocateButton = new Button
        {
            Text = "Allocate Skill Point",
            CustomMinimumSize = new Vector2(0f, 46f),
            Disabled = true
        };
        UiThemeHelper.ApplyButtonTheme(_allocateButton, isPrimary: true, fontSize: 16);
        _allocateButton.Pressed += OnAllocatePressed;
        inspVBox.AddChild(_allocateButton);
    }

    private SkillNodeDefinition? ResolveSelectedNode(IReadOnlyList<SkillNodeDefinition> nodes)
    {
        if (nodes.Count == 0)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(_selectedNodeId))
        {
            foreach (SkillNodeDefinition node in nodes)
            {
                if (string.Equals(node.NodeId, _selectedNodeId, StringComparison.Ordinal))
                {
                    return node;
                }
            }
        }

        return nodes[0];
    }

    private void RefreshInspector(CharacterSaveData character, SkillNodeDefinition? node)
    {
        if (node is null)
        {
            _nodeNameLabel.Text = "No Skill Nodes Available";
            _nodeMetaLabel.Text = string.Empty;
            _nodeDescText.Text = string.Empty;
            _allocationStatusLabel.Text = string.Empty;
            _allocateButton.Disabled = true;
            _rebindRow.Visible = false;
            _rebindStatusLabel.Visible = false;
            return;
        }

        if (!string.IsNullOrWhiteSpace(node.ActionSlotBinding))
        {
            _rebindRow.Visible = true;
            bool isCapturingThis = string.Equals(_capturingActionName, node.ActionSlotBinding, StringComparison.Ordinal);
            if (isCapturingThis)
            {
                _rebindButton.Text = "Press Key / Mouse... ([Esc] Cancel)";
                UiThemeHelper.ApplyButtonTheme(_rebindButton, isPrimary: true, fontSize: 12);
            }
            else
            {
                string currentGlyph = InputDeviceManager.Instance?.GetPromptGlyph(node.ActionSlotBinding, InputDeviceType.KeyboardMouse)
                    ?? node.ActionSlotBinding;
                _rebindButton.Text = $"{currentGlyph}  •  Assign Keybinding";
                UiThemeHelper.ApplyButtonTheme(_rebindButton, isPrimary: false, fontSize: 13);
            }
        }
        else
        {
            _rebindRow.Visible = false;
            _rebindStatusLabel.Visible = false;
        }

        int currentRank = character.AllocatedSkillNodes.TryGetValue(node.NodeId, out int rank) ? rank : 0;
        _nodeNameLabel.Text = node.DisplayName;

        string bindingInfo = string.IsNullOrWhiteSpace(node.ActionSlotBinding)
            ? "Passive Node"
            : $"Active Slot: {InputDeviceManager.Instance?.GetPromptGlyph(node.ActionSlotBinding) ?? node.ActionSlotBinding}";
        _nodeMetaLabel.Text =
            $"{node.Tier} Cluster  •  Rank {currentRank} / {node.MaxRank}\n" +
            $"Required Level {node.RequiredCharacterLevel}  •  {bindingInfo}";

        string prereqLine = "None (Starter Basic Skill)";
        if (!string.IsNullOrWhiteSpace(node.PrerequisiteNodeId))
        {
            SkillNodeDefinition? prereq = SkillTreeCatalog.GetNode(node.PrerequisiteNodeId);
            prereqLine = prereq is not null ? prereq.DisplayName : node.PrerequisiteNodeId;
        }

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"[color=#e2ddd2]{UiThemeHelper.EscapeBbcode(node.Description)}[/color]");
        sb.AppendLine($"[color=#96948c]Prerequisite:[/color] [color=#f0dcad]{UiThemeHelper.EscapeBbcode(prereqLine)}[/color]");
        sb.AppendLine();

        if (currentRank <= 0)
        {
            sb.AppendLine($"[b][color=#ff8585]CURRENT STATUS: LOCKED (Rank 0 / {node.MaxRank})[/color][/b]");
            if (!string.IsNullOrWhiteSpace(node.ActionSlotBinding))
            {
                string slotGlyph = InputDeviceManager.Instance?.GetPromptGlyph(node.ActionSlotBinding) ?? node.ActionSlotBinding;
                sb.AppendLine($"[color=#96948c]Unlocking this node activates {UiThemeHelper.EscapeBbcode(slotGlyph)} on your action bar.[/color]");
            }
            sb.AppendLine();

            sb.AppendLine("[b][color=#5ee27a]RANK 1 — UNLOCK PREVIEW:[/color][/b]");
            foreach (string line in SkillTreeCatalog.GetRankEffectBulletLines(node.NodeId, 1))
            {
                sb.AppendLine($"[color=#c2f7cf]• {UiThemeHelper.EscapeBbcode(line)}[/color]");
            }
        }
        else
        {
            sb.AppendLine($"[b][color=#f0dcad]CURRENT RANK ({currentRank} / {node.MaxRank}):[/color][/b]");
            foreach (string line in SkillTreeCatalog.GetRankEffectBulletLines(node.NodeId, currentRank))
            {
                sb.AppendLine($"[color=#e8dfc8]• {UiThemeHelper.EscapeBbcode(line)}[/color]");
            }
            sb.AppendLine();

            if (currentRank < node.MaxRank)
            {
                sb.AppendLine($"[b][color=#5ee27a]NEXT LEVEL (RANK {currentRank + 1}) BRINGS:[/color][/b]");
                foreach (string nextLine in SkillTreeCatalog.GetRankEffectBulletLines(node.NodeId, currentRank + 1))
                {
                    sb.AppendLine($"[color=#9ef5b4]▲ {UiThemeHelper.EscapeBbcode(nextLine)}[/color]");
                }
            }
            else
            {
                sb.AppendLine("[b][color=#d8b455]★ MAXIMUM RANK REACHED[/color][/b]");
            }
        }

        _nodeDescText.Text = sb.ToString();

        bool canAllocate = SkillTreeCatalog.CanAllocateNode(character, node.NodeId, out string reason);
        _allocateButton.Disabled = !canAllocate;
        _allocateButton.Text = currentRank <= 0
            ? "Unlock Skill (Rank 1)"
            : currentRank < node.MaxRank
                ? $"Upgrade to Rank {currentRank + 1}"
                : "Maximum Rank Reached";

        if (canAllocate)
        {
            _allocationStatusLabel.Text = "Ready to allocate (1 Skill Point).";
            _allocationStatusLabel.AddThemeColorOverride("font_color", UiThemeHelper.SuccessGreen);
        }
        else
        {
            _allocationStatusLabel.Text = string.IsNullOrWhiteSpace(reason) ? "Cannot allocate." : reason;
            _allocationStatusLabel.AddThemeColorOverride(
                "font_color",
                currentRank >= node.MaxRank ? UiThemeHelper.GoldAccent : UiThemeHelper.DangerRed);
        }
    }

    private void OnNodeSelected(string nodeId)
    {
        _selectedNodeId = nodeId;
        _capturingActionName = null;
        if (_rebindStatusLabel is not null)
        {
            _rebindStatusLabel.Visible = false;
        }
        Refresh();
    }

    private void OnRebindButtonPressed()
    {
        CharacterSaveData? character = GameSession.Instance?.ActiveCharacter;
        if (character is null)
        {
            return;
        }

        IReadOnlyList<SkillNodeDefinition> nodes = SkillTreeCatalog.GetNodesForClass(character.ClassType);
        SkillNodeDefinition? selected = ResolveSelectedNode(nodes);
        if (selected is null || string.IsNullOrWhiteSpace(selected.ActionSlotBinding))
        {
            return;
        }

        _capturingActionName = selected.ActionSlotBinding;
        _captureStartFrame = Engine.GetProcessFrames();
        ShowRebindStatus(
            $"Press any key or mouse button for {selected.DisplayName}... ([Esc] to cancel)",
            UiThemeHelper.GoldAccent);
        Refresh();
    }

    private void HandleCapturedBindingEvent(InputEvent captured)
    {
        if (string.IsNullOrWhiteSpace(_capturingActionName))
        {
            return;
        }

        string targetAction = _capturingActionName;
        _capturingActionName = null;

        InputDeviceManager? inputMgr = InputDeviceManager.Instance;
        if (inputMgr is null)
        {
            ShowRebindStatus("Input manager unavailable.", UiThemeHelper.DangerRed);
            Refresh();
            return;
        }

        if (inputMgr.TryRebindAction(targetAction, captured, out string errorMsg))
        {
            string glyph = inputMgr.GetPromptGlyph(targetAction, InputDeviceType.KeyboardMouse);
            ShowRebindStatus($"✓ Assigned {glyph} successfully.", UiThemeHelper.SuccessGreen);
        }
        else
        {
            ShowRebindStatus($"⚠ {errorMsg}", UiThemeHelper.DangerRed);
        }

        Refresh();
    }

    private void ShowRebindStatus(string message, Color color)
    {
        if (_rebindStatusLabel is null)
        {
            return;
        }

        _rebindStatusLabel.Text = message;
        _rebindStatusLabel.AddThemeColorOverride("font_color", color);
        _rebindStatusLabel.Visible = !string.IsNullOrWhiteSpace(message);
    }

    private void OnAllocatePressed()
    {
        if (string.IsNullOrWhiteSpace(_selectedNodeId) || GameSession.Instance is null)
        {
            return;
        }

        if (GameSession.Instance.TryAllocateSkillNode(_selectedNodeId))
        {
            Refresh();
        }
    }

    private void SubscribeEvents()
    {
        if (GameSession.Instance is { } session)
        {
            session.SessionStarted += Refresh;
            session.SkillTreeChanged += Refresh;
            session.StatsOrVitalsChanged += Refresh;
        }

        if (InputDeviceManager.Instance is { } input)
        {
            input.DeviceChanged += OnDeviceChanged;
            input.BindingsChanged += Refresh;
        }
    }

    private void UnsubscribeEvents()
    {
        if (GameSession.Instance is { } session)
        {
            session.SessionStarted -= Refresh;
            session.SkillTreeChanged -= Refresh;
            session.StatsOrVitalsChanged -= Refresh;
        }

        if (InputDeviceManager.Instance is { } input)
        {
            input.DeviceChanged -= OnDeviceChanged;
            input.BindingsChanged -= Refresh;
        }
    }

    private void OnDeviceChanged(InputDeviceType _)
    {
        Refresh();
    }
}
