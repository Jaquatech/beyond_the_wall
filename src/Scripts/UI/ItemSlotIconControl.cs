using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Models;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Resolves and caches painted dark-Nordic &amp; Norse mythology square item illustrations (<c>res://Assets/Items/*.jpg</c>)
/// from an item's template, display name, and equipment slot so weapons (hammers, spears, runeblades, dane-axes, staves),
/// shields, focuses, rings, amulets, relics, and armor each display authentic artwork.
/// </summary>
public static class ItemVisualCatalog
{
    public const string WeaponMjolnirPath = "res://Assets/Items/item_weapon_mjolnir.jpg";
    public const string WeaponGungnirPath = "res://Assets/Items/item_weapon_gungnir.jpg";
    public const string WeaponRunebladePath = "res://Assets/Items/item_weapon_runeblade.jpg";
    public const string WeaponDaneAxePath = "res://Assets/Items/item_weapon_daneaxe.jpg";
    public const string WeaponSeidrStaffPath = "res://Assets/Items/item_weapon_seidr_staff.jpg";

    public const string RingVegvisirPath = "res://Assets/Items/item_ring_vegvisir.jpg";
    public const string AmuletJormungandrPath = "res://Assets/Items/item_amulet_jormungandr.jpg";
    public const string RelicGjallarhornPath = "res://Assets/Items/item_relic_gjallarhorn.jpg";
    public const string RelicSkidbladnirPath = "res://Assets/Items/item_relic_skidbladnir.jpg";
    public const string OffhandShieldPath = "res://Assets/Items/item_offhand_shield.jpg";
    public const string OffhandMimirFocusPath = "res://Assets/Items/item_offhand_mimir_focus.jpg";

    public const string ArmorHelmPath = "res://Assets/Items/item_armor_helm.jpg";
    public const string ArmorChestPath = "res://Assets/Items/item_armor_chest.jpg";
    public const string ArmorGlovesPath = "res://Assets/Items/item_armor_gloves.jpg";
    public const string ArmorPantsPath = "res://Assets/Items/item_armor_pants.jpg";
    public const string ArmorBootsPath = "res://Assets/Items/item_armor_boots.jpg";

    private static readonly Dictionary<string, Texture2D?> TextureCache = new(StringComparer.Ordinal);

    public static Texture2D? GetTexture(string resPath)
    {
        if (string.IsNullOrWhiteSpace(resPath) || RenderingServer.GetRenderingDevice() is null)
        {
            return null;
        }

        if (TextureCache.TryGetValue(resPath, out Texture2D? cached))
        {
            return cached;
        }

        Texture2D? loaded = null;
        if (ResourceLoader.Exists(resPath))
        {
            loaded = GD.Load<Texture2D>(resPath);
        }

        if (loaded is null)
        {
            string globalPath = ProjectSettings.GlobalizePath(resPath);
            if (System.IO.File.Exists(globalPath))
            {
                Image img = new();
                if (img.Load(globalPath) == Error.Ok)
                {
                    loaded = ImageTexture.CreateFromImage(img);
                }
            }
        }

        TextureCache[resPath] = loaded;
        return loaded;
    }

    public static void ResolveArtwork(ItemData? item, EquipmentSlot fallbackSlot, out string resPath, out string archetypeLabel)
    {
        EquipmentSlot slot = item?.Slot ?? fallbackSlot;
        string name = item?.DisplayName ?? string.Empty;
        string tpl = item?.TemplateId ?? string.Empty;

        switch (slot)
        {
            case EquipmentSlot.MainHand:
                if (ContainsAny(name, tpl, "staff", "stave", "wand", "yggdrasil", "laevateinn", "lævateinn", "seidr", "seiðr", "tietäjä", "arch-stave"))
                {
                    resPath = WeaponSeidrStaffPath;
                    archetypeLabel = "NORSE SEIDR STAFF";
                }
                else if (ContainsAny(name, tpl, "spear", "gungnir", "pike", "javelin", "lance"))
                {
                    resPath = WeaponGungnirPath;
                    archetypeLabel = "GUNGNIR RUNE-SPEAR";
                }
                else if (ContainsAny(name, tpl, "axe", "dane", "cleaver", "hatchet"))
                {
                    resPath = WeaponDaneAxePath;
                    archetypeLabel = "BEARDED DANE-AXE";
                }
                else if (ContainsAny(name, tpl, "sword", "blade", "miekka", "gram", "tyrfing", "skofnung", "dainsleif", "dáinsleif", "freyr", "volsung", "völsung"))
                {
                    resPath = WeaponRunebladePath;
                    archetypeLabel = "NORSE RUNEBLADE";
                }
                else
                {
                    resPath = WeaponMjolnirPath;
                    archetypeLabel = "MJÖLNIR WARHAMMER";
                }
                return;

            case EquipmentSlot.OffHand:
                if (ContainsAny(name, tpl, "focus", "orb", "phial", "eye", "mimir", "mímir", "kantele", "lantern", "tome"))
                {
                    resPath = OffhandMimirFocusPath;
                    archetypeLabel = "MÍMIR RUNE FOCUS";
                }
                else
                {
                    resPath = OffhandShieldPath;
                    archetypeLabel = "VIKING ROUND SHIELD";
                }
                return;

            case EquipmentSlot.Helm:
                resPath = ArmorHelmPath;
                archetypeLabel = ContainsAny(name, tpl, "circlet", "crown", "kruunu", "antler")
                    ? "RUNIC CROWN & HELM"
                    : "GJERMUNDBU WAR-HELM";
                return;

            case EquipmentSlot.Chest:
                resPath = ArmorChestPath;
                archetypeLabel = ContainsAny(name, tpl, "robe", "vestment", "mantle")
                    ? "RUNE-WOVEN VESTMENTS"
                    : "WOLF-PELT HAUBERK";
                return;

            case EquipmentSlot.Gloves:
                resPath = ArmorGlovesPath;
                archetypeLabel = "FENRIR WAR-GAUNTLETS";
                return;

            case EquipmentSlot.Pants:
                resPath = ArmorPantsPath;
                archetypeLabel = "RIME-FORGED GREAVES";
                return;

            case EquipmentSlot.Boots:
                resPath = ArmorBootsPath;
                archetypeLabel = "SNOW-STRIDER BOOTS";
                return;

            case EquipmentSlot.Amulet:
                resPath = AmuletJormungandrPath;
                archetypeLabel = "JÖRMUNGANDR AMULET";
                return;

            case EquipmentSlot.Ring1:
            case EquipmentSlot.Ring2:
                resPath = RingVegvisirPath;
                archetypeLabel = ContainsAny(name, tpl, "draupnir", "gold")
                    ? "DRAUPNIR RUNE RING"
                    : "VEGVÍSIR SIGNET";
                return;

            case EquipmentSlot.Relic:
            default:
                if (ContainsAny(name, tpl, "ship", "skidbladnir", "skíðblaðnir", "drakkar", "talisman", "sulka", "feather"))
                {
                    resPath = RelicSkidbladnirPath;
                    archetypeLabel = "SKÍÐBLAÐNIR RELIC";
                }
                else
                {
                    resPath = RelicGjallarhornPath;
                    archetypeLabel = "GJALLARHORN RELIC";
                }
                return;
        }
    }

    private static bool ContainsAny(string a, string b, params string[] needles)
    {
        foreach (string n in needles)
        {
            if (a.Contains(n, StringComparison.OrdinalIgnoreCase) ||
                b.Contains(n, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }
}

/// <summary>
/// Equipment slot &amp; bag thumbnail icon widget rendering painted dark-Nordic item illustrations
/// (with crisp vector slot silhouettes for empty paperdoll sockets or headless test runs).
/// </summary>
public partial class ItemSlotIconControl : Control
{
    private EquipmentSlot _slot = EquipmentSlot.MainHand;
    private ItemData? _item;
    private Color _tintColor = UiThemeHelper.MutedText;
    private Color _frameColor = UiThemeHelper.IronBorder;
    private bool _hasItem;

    public ItemSlotIconControl()
    {
        CustomMinimumSize = new Vector2(44f, 44f);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Configure(ItemData? item, EquipmentSlot fallbackSlot)
    {
        _item = item;
        if (item is not null)
        {
            Configure(item.Slot, item.Rarity);
            _item = item;
        }
        else
        {
            Configure(fallbackSlot, null);
        }
    }

    public void Configure(EquipmentSlot slot, ItemRarity? rarity)
    {
        _item = null;
        _slot = slot;
        _hasItem = rarity.HasValue;
        if (rarity.HasValue)
        {
            _tintColor = UiThemeHelper.GetRarityColor(rarity.Value);
            _frameColor = UiThemeHelper.GetRarityBorderColor(rarity.Value);
        }
        else
        {
            _tintColor = new Color(0.45f, 0.46f, 0.50f, 0.65f);
            _frameColor = UiThemeHelper.IronBorder;
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        Rect2 rect = new(Vector2.Zero, Size);
        Color bg = _hasItem
            ? new Color(0.04f, 0.045f, 0.06f, 0.96f)
            : new Color(0.05f, 0.055f, 0.07f, 0.85f);

        DrawRect(rect, bg, filled: true);

        // Render high-detail painted Norse item illustration whenever an item is present!
        if (_hasItem)
        {
            ItemVisualCatalog.ResolveArtwork(_item, _slot, out string artPath, out _);
            if (ItemVisualCatalog.GetTexture(artPath) is { } tex)
            {
                DrawTextureRect(tex, rect, tile: false);

                // Clean subtle 1px rarity hairline without bulky inner double box or corner rivets
                DrawRect(rect, new Color(_frameColor.R, _frameColor.G, _frameColor.B, 0.72f), filled: false, width: 1.2f);
                return;
            }

            DrawCircle(rect.Size * 0.5f, Mathf.Min(rect.Size.X, rect.Size.Y) * 0.42f, new Color(_tintColor.R, _tintColor.G, _tintColor.B, 0.16f));
        }

        DrawRect(rect, _frameColor, filled: false, width: _hasItem ? 2.0f : 1.2f);
        DrawRect(rect.Grow(-3f), new Color(_frameColor.R, _frameColor.G, _frameColor.B, 0.32f), filled: false, width: 1.0f);
        DrawCornerRivets(rect, _hasItem ? UiThemeHelper.PaleGoldText : new Color(0.52f, 0.46f, 0.34f, 0.65f));

        Vector2 c = rect.Size * 0.5f;
        float s = Mathf.Min(rect.Size.X, rect.Size.Y) * 0.34f;
        DrawVectorFallbackGlyph(this, _slot, c, s, _tintColor, _hasItem ? UiThemeHelper.PaleGoldText : _tintColor, bg);
    }

    private void DrawCornerRivets(Rect2 rect, Color studCol)
    {
        DrawCircle(new Vector2(3.5f, 3.5f), 1.4f, studCol);
        DrawCircle(new Vector2(rect.Size.X - 3.5f, 3.5f), 1.4f, studCol);
        DrawCircle(new Vector2(3.5f, rect.Size.Y - 3.5f), 1.4f, studCol);
        DrawCircle(new Vector2(rect.Size.X - 3.5f, rect.Size.Y - 3.5f), 1.4f, studCol);
    }

    internal static void DrawVectorFallbackGlyph(
        Control canvas,
        EquipmentSlot slot,
        Vector2 c,
        float s,
        Color col,
        Color accent,
        Color bg)
    {
        switch (slot)
        {
            case EquipmentSlot.Helm:
                canvas.DrawCircle(c + new Vector2(0f, 2f), s * 0.72f, col);
                canvas.DrawRect(new Rect2(c.X - s * 0.72f, c.Y + 1f, s * 1.44f, s * 0.62f), col, true);
                canvas.DrawLine(c + new Vector2(-s * 0.65f, -s * 0.2f), c + new Vector2(-s * 1.08f, -s * 0.95f), accent, 2.4f);
                canvas.DrawLine(c + new Vector2(s * 0.65f, -s * 0.2f), c + new Vector2(s * 1.08f, -s * 0.95f), accent, 2.4f);
                canvas.DrawRect(new Rect2(c.X - s * 0.14f, c.Y - s * 0.1f, s * 0.28f, s * 0.75f), bg, true);
                break;

            case EquipmentSlot.Chest:
                Vector2[] chestPoly =
                {
                    c + new Vector2(-s * 0.95f, -s * 0.75f),
                    c + new Vector2(-s * 0.38f, -s * 0.92f),
                    c + new Vector2(s * 0.38f, -s * 0.92f),
                    c + new Vector2(s * 0.95f, -s * 0.75f),
                    c + new Vector2(s * 0.68f, s * 0.95f),
                    c + new Vector2(-s * 0.68f, s * 0.95f)
                };
                canvas.DrawColoredPolygon(chestPoly, col);
                canvas.DrawLine(c + new Vector2(0f, -s * 0.75f), c + new Vector2(0f, s * 0.85f), bg, 2.0f);
                break;

            case EquipmentSlot.Gloves:
                canvas.DrawRect(new Rect2(c.X - s * 0.58f, c.Y - s * 0.25f, s * 1.16f, s * 1.15f), col, true);
                for (int i = -1; i <= 1; i++)
                {
                    canvas.DrawLine(c + new Vector2(i * s * 0.36f, -s * 0.25f), c + new Vector2(i * s * 0.36f, -s * 0.88f), col, 3.0f);
                }
                canvas.DrawLine(c + new Vector2(-s * 0.62f, s * 0.35f), c + new Vector2(s * 0.62f, s * 0.35f), accent, 2.0f);
                break;

            case EquipmentSlot.Pants:
                canvas.DrawRect(new Rect2(c.X - s * 0.72f, c.Y - s * 0.92f, s * 1.44f, s * 0.48f), col, true);
                canvas.DrawRect(new Rect2(c.X - s * 0.70f, c.Y - s * 0.44f, s * 0.56f, s * 1.38f), col, true);
                canvas.DrawRect(new Rect2(c.X + s * 0.14f, c.Y - s * 0.44f, s * 0.56f, s * 1.38f), col, true);
                break;

            case EquipmentSlot.Boots:
                canvas.DrawRect(new Rect2(c.X - s * 0.55f, c.Y - s * 0.90f, s * 0.72f, s * 1.45f), col, true);
                canvas.DrawRect(new Rect2(c.X - s * 0.55f, c.Y + s * 0.28f, s * 1.38f, s * 0.62f), col, true);
                canvas.DrawLine(c + new Vector2(-s * 0.55f, -s * 0.35f), c + new Vector2(s * 0.18f, -s * 0.35f), accent, 2.0f);
                break;

            case EquipmentSlot.MainHand:
                canvas.DrawLine(c + new Vector2(-s * 0.85f, s * 0.85f), c + new Vector2(s * 0.65f, -s * 0.65f), accent, 3.0f);
                Vector2 headCenter = c + new Vector2(s * 0.48f, -s * 0.48f);
                Vector2[] maulHead =
                {
                    headCenter + new Vector2(-s * 0.55f, -s * 0.15f),
                    headCenter + new Vector2(-s * 0.15f, -s * 0.55f),
                    headCenter + new Vector2(s * 0.55f, s * 0.15f),
                    headCenter + new Vector2(s * 0.15f, s * 0.55f)
                };
                canvas.DrawColoredPolygon(maulHead, col);
                break;

            case EquipmentSlot.OffHand:
                canvas.DrawCircle(c, s * 0.88f, col);
                canvas.DrawArc(c, s * 0.88f, 0f, Mathf.Tau, 24, accent, 2.0f);
                canvas.DrawCircle(c, s * 0.28f, accent);
                break;

            case EquipmentSlot.Amulet:
                canvas.DrawArc(c + new Vector2(0f, -s * 0.30f), s * 0.65f, Mathf.DegToRad(200f), Mathf.DegToRad(340f), 16, accent, 2.0f);
                canvas.DrawLine(c + new Vector2(-s * 0.58f, -s * 0.10f), c + new Vector2(0f, s * 0.32f), accent, 1.8f);
                canvas.DrawLine(c + new Vector2(s * 0.58f, -s * 0.10f), c + new Vector2(0f, s * 0.32f), accent, 1.8f);
                Vector2[] pendant =
                {
                    c + new Vector2(0f, s * 0.15f),
                    c + new Vector2(s * 0.42f, s * 0.58f),
                    c + new Vector2(0f, s * 1.00f),
                    c + new Vector2(-s * 0.42f, s * 0.58f)
                };
                canvas.DrawColoredPolygon(pendant, col);
                break;

            case EquipmentSlot.Ring1:
            case EquipmentSlot.Ring2:
                canvas.DrawArc(c + new Vector2(0f, s * 0.16f), s * 0.66f, 0f, Mathf.Tau, 24, col, 3.4f);
                Vector2[] gem =
                {
                    c + new Vector2(0f, -s * 0.96f),
                    c + new Vector2(s * 0.36f, -s * 0.54f),
                    c + new Vector2(0f, -s * 0.22f),
                    c + new Vector2(-s * 0.36f, -s * 0.54f)
                };
                canvas.DrawColoredPolygon(gem, accent);
                break;

            case EquipmentSlot.Relic:
            default:
                Vector2[] runeStone =
                {
                    c + new Vector2(0f, -s * 0.98f),
                    c + new Vector2(s * 0.68f, -s * 0.32f),
                    c + new Vector2(s * 0.52f, s * 0.95f),
                    c + new Vector2(-s * 0.52f, s * 0.95f),
                    c + new Vector2(-s * 0.68f, -s * 0.32f)
                };
                canvas.DrawColoredPolygon(runeStone, col);
                canvas.DrawLine(c + new Vector2(0f, -s * 0.55f), c + new Vector2(0f, s * 0.60f), accent, 2.2f);
                canvas.DrawLine(c + new Vector2(-s * 0.32f, -s * 0.12f), c + new Vector2(s * 0.32f, s * 0.22f), accent, 2.0f);
                break;
        }
    }
}

/// <summary>
/// Large illuminated Nordic item showcase frame (<c>116×116</c> up to <c>184×184</c>) displayed directly beside
/// item stats &amp; lore text in the Character Sheet, Town Strongbox, and Blacksmith Forge so players can clearly admire
/// the full Norse / Lapland artwork of their selected weapon, armor, ring, amulet, or relic.
/// </summary>
public partial class ItemArtworkShowcaseControl : Control
{
    private ItemData? _item;
    private EquipmentSlot _fallbackSlot = EquipmentSlot.MainHand;
    private bool _showArchetypeCaption;
    private bool _frameless = true;

    public ItemArtworkShowcaseControl()
    {
        CustomMinimumSize = new Vector2(172f, 152f);
        SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public bool ShowArchetypeCaption
    {
        get => _showArchetypeCaption;
        set
        {
            _showArchetypeCaption = value;
            QueueRedraw();
        }
    }

    public bool Frameless
    {
        get => _frameless;
        set
        {
            _frameless = value;
            QueueRedraw();
        }
    }

    public void SetItem(ItemData? item, EquipmentSlot fallbackSlot = EquipmentSlot.MainHand)
    {
        _item = item;
        _fallbackSlot = fallbackSlot;
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (_frameless)
        {
            DrawFrameless();
            return;
        }

        float side = MathF.Min(Size.X, Size.Y);
        if (side < 16f)
        {
            return;
        }

        Rect2 rect = new((Size.X - side) * 0.5f, (Size.Y - side) * 0.5f, side, side);

        Color bg = new(0.035f, 0.04f, 0.055f, 0.98f);
        DrawRect(rect, bg, filled: true);

        if (_item is null)
        {
            DrawRect(rect, UiThemeHelper.IronBorder, filled: false, width: 1.6f);
            Vector2 c = rect.Position + rect.Size * 0.5f;
            float s = side * 0.26f;
            ItemSlotIconControl.DrawVectorFallbackGlyph(
                this,
                _fallbackSlot,
                c,
                s,
                new Color(0.38f, 0.40f, 0.45f, 0.55f),
                new Color(0.48f, 0.45f, 0.38f, 0.55f),
                bg);
            return;
        }

        Color rarityCol = UiThemeHelper.GetRarityColor(_item.Rarity);
        Color borderCol = UiThemeHelper.GetRarityBorderColor(_item.Rarity);
        ItemVisualCatalog.ResolveArtwork(_item, _item.Slot, out string resPath, out string archetypeLabel);

        Rect2 artRect = rect.Grow(-4f);
        if (ItemVisualCatalog.GetTexture(resPath) is { } tex)
        {
            DrawTextureRect(tex, artRect, tile: false);
        }
        else
        {
            Vector2 c = rect.Position + rect.Size * 0.5f;
            DrawCircle(c, side * 0.38f, new Color(rarityCol.R, rarityCol.G, rarityCol.B, 0.18f));
            ItemSlotIconControl.DrawVectorFallbackGlyph(this, _item.Slot, c, side * 0.30f, rarityCol, UiThemeHelper.PaleGoldText, bg);
        }

        Font? font = ThemeDB.FallbackFont;
        if (_showArchetypeCaption && font is not null && rect.Size.Y >= 96f)
        {
            Rect2 captionScrim = new(rect.Position.X + 4f, rect.End.Y - 26f, rect.Size.X - 8f, 22f);
            DrawRect(captionScrim, new Color(0.02f, 0.025f, 0.038f, 0.86f), filled: true);
            DrawLine(
                new Vector2(rect.Position.X + 6f, captionScrim.Position.Y),
                new Vector2(rect.End.X - 6f, captionScrim.Position.Y),
                new Color(borderCol.R, borderCol.G, borderCol.B, 0.55f),
                1.0f);

            int fs = rect.Size.X >= 150f ? 10 : 9;
            DrawString(
                font,
                new Vector2(rect.Position.X + 6f, rect.End.Y - 10f),
                archetypeLabel,
                HorizontalAlignment.Center,
                rect.Size.X - 12f,
                fs,
                UiThemeHelper.PaleGoldText);
        }

        // Top-right Upgrade Rank / Temper badge when forged
        if (font is not null && (_item.UpgradeRank > 0 || _item.IsTempered) && rect.Size.X >= 92f)
        {
            string badge = _item.UpgradeRank > 0
                ? (_item.IsTempered ? $"+{_item.UpgradeRank} ★" : $"+{_item.UpgradeRank}")
                : "★ TEMPERED";
            Vector2 ts = font.GetStringSize(badge, HorizontalAlignment.Left, -1f, 11);
            Rect2 pill = new(rect.End.X - ts.X - 14f, rect.Position.Y + 6f, ts.X + 8f, 18f);
            DrawRect(pill, new Color(0.03f, 0.04f, 0.06f, 0.90f), filled: true);
            DrawRect(pill, UiThemeHelper.GoldAccent, filled: false, width: 1.0f);
            DrawString(font, new Vector2(pill.Position.X + 4f, pill.Position.Y + 13f), badge, HorizontalAlignment.Left, -1f, 11, UiThemeHelper.GoldAccent);
        }

        // Double Rarity Frame + Forged Nordic Corner Studs
        DrawRect(rect.Grow(-4f), new Color(rarityCol.R, rarityCol.G, rarityCol.B, 0.45f), filled: false, width: 1.2f);
        DrawRect(rect, borderCol, filled: false, width: 2.4f);

        float r = 2.2f;
        DrawCircle(new Vector2(rect.Position.X + 5.5f, rect.Position.Y + 5.5f), r, UiThemeHelper.PaleGoldText);
        DrawCircle(new Vector2(rect.End.X - 5.5f, rect.Position.Y + 5.5f), r, UiThemeHelper.PaleGoldText);
        DrawCircle(new Vector2(rect.Position.X + 5.5f, rect.End.Y - 5.5f), r, UiThemeHelper.PaleGoldText);
        DrawCircle(new Vector2(rect.End.X - 5.5f, rect.End.Y - 5.5f), r, UiThemeHelper.PaleGoldText);
    }

    private void DrawFrameless()
    {
        if (Size.X < 16f || Size.Y < 16f)
        {
            return;
        }

        Rect2 fullRect = new(Vector2.Zero, Size);
        Color bg = new(0.035f, 0.04f, 0.055f, 0.72f);

        if (_item is null)
        {
            Vector2 c = Size * 0.5f;
            float s = MathF.Min(Size.X, Size.Y) * 0.28f;
            ItemSlotIconControl.DrawVectorFallbackGlyph(
                this,
                _fallbackSlot,
                c,
                s,
                new Color(0.38f, 0.40f, 0.45f, 0.55f),
                new Color(0.48f, 0.45f, 0.38f, 0.55f),
                bg);
            return;
        }

        Color rarityCol = UiThemeHelper.GetRarityColor(_item.Rarity);
        ItemVisualCatalog.ResolveArtwork(_item, _item.Slot, out string resPath, out _);

        if (ItemVisualCatalog.GetTexture(resPath) is { } tex)
        {
            Vector2 texSize = tex.GetSize();
            float coverScale = MathF.Max(Size.X / MathF.Max(1f, texSize.X), Size.Y / MathF.Max(1f, texSize.Y));
            float srcW = Size.X / coverScale;
            float srcH = Size.Y / coverScale;
            Rect2 srcRect = new((texSize.X - srcW) * 0.5f, (texSize.Y - srcH) * 0.5f, srcW, srcH);
            DrawTextureRectRegion(tex, fullRect, srcRect);
        }
        else
        {
            float side = MathF.Min(Size.X, Size.Y);
            Vector2 c = Size * 0.5f;
            DrawCircle(c, side * 0.38f, new Color(rarityCol.R, rarityCol.G, rarityCol.B, 0.18f));
            ItemSlotIconControl.DrawVectorFallbackGlyph(this, _item.Slot, c, side * 0.30f, rarityCol, UiThemeHelper.PaleGoldText, bg);
        }

        // Subtle right-edge gradient scrim so artwork blends naturally into adjacent item stat text
        DrawRect(new Rect2(Size.X - 4f, 0f, 4f, Size.Y), new Color(0.04f, 0.045f, 0.06f, 0.55f), filled: true);

        // Clean top-right Upgrade Rank / Temper badge when forged
        Font? font = ThemeDB.FallbackFont;
        if (font is not null && (_item.UpgradeRank > 0 || _item.IsTempered) && Size.X >= 92f)
        {
            string badge = _item.UpgradeRank > 0
                ? (_item.IsTempered ? $"+{_item.UpgradeRank} ★" : $"+{_item.UpgradeRank}")
                : "★ TEMPERED";
            Vector2 ts = font.GetStringSize(badge, HorizontalAlignment.Left, -1f, 11);
            Rect2 pill = new(Size.X - ts.X - 14f, 6f, ts.X + 8f, 18f);
            DrawRect(pill, new Color(0.03f, 0.04f, 0.06f, 0.90f), filled: true);
            DrawRect(pill, UiThemeHelper.GoldAccent, filled: false, width: 1.0f);
            DrawString(font, new Vector2(pill.Position.X + 4f, pill.Position.Y + 13f), badge, HorizontalAlignment.Left, -1f, 11, UiThemeHelper.GoldAccent);
        }
    }
}
