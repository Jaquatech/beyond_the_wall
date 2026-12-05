using BeyondTheWall.Core.Models;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Custom vector RPG equipment icon widget drawing distinct Nordic gear silhouettes
/// (Helm, Cuirass, Gauntlet, Greaves, Boots, Weapon, Shield, Amulet, Ring, Relic)
/// tinted by item rarity so players recognize item types at a glance without reading text.
/// </summary>
public partial class ItemSlotIconControl : Control
{
    private EquipmentSlot _slot = EquipmentSlot.MainHand;
    private Color _tintColor = UiThemeHelper.MutedText;
    private Color _frameColor = UiThemeHelper.IronBorder;
    private bool _hasItem;

    public ItemSlotIconControl()
    {
        CustomMinimumSize = new Vector2(40f, 40f);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Configure(EquipmentSlot slot, ItemRarity? rarity)
    {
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
            ? new Color(_tintColor.R * 0.16f, _tintColor.G * 0.16f, _tintColor.B * 0.20f, 0.92f)
            : new Color(0.05f, 0.055f, 0.07f, 0.85f);

        DrawRect(rect, bg, filled: true);
        if (_hasItem)
        {
            DrawCircle(rect.Size * 0.5f, Mathf.Min(rect.Size.X, rect.Size.Y) * 0.42f, new Color(_tintColor.R, _tintColor.G, _tintColor.B, 0.16f));
        }
        DrawRect(rect, _frameColor, filled: false, width: _hasItem ? 2.0f : 1.2f);
        DrawRect(rect.Grow(-3f), new Color(_frameColor.R, _frameColor.G, _frameColor.B, 0.32f), filled: false, width: 1.0f);
        // Forged socket corner rivets
        Color studCol = _hasItem ? UiThemeHelper.PaleGoldText : new Color(0.52f, 0.46f, 0.34f, 0.65f);
        DrawCircle(new Vector2(3.5f, 3.5f), 1.4f, studCol);
        DrawCircle(new Vector2(rect.Size.X - 3.5f, 3.5f), 1.4f, studCol);
        DrawCircle(new Vector2(3.5f, rect.Size.Y - 3.5f), 1.4f, studCol);
        DrawCircle(new Vector2(rect.Size.X - 3.5f, rect.Size.Y - 3.5f), 1.4f, studCol);

        Vector2 c = rect.Size * 0.5f;
        float s = Mathf.Min(rect.Size.X, rect.Size.Y) * 0.34f;
        Color col = _tintColor;
        Color accent = _hasItem ? UiThemeHelper.PaleGoldText : col;

        switch (_slot)
        {
            case EquipmentSlot.Helm:
                // Horned Nordic Helmet
                DrawCircle(c + new Vector2(0f, 2f), s * 0.72f, col);
                DrawRect(new Rect2(c.X - s * 0.72f, c.Y + 1f, s * 1.44f, s * 0.62f), col, true);
                DrawLine(c + new Vector2(-s * 0.65f, -s * 0.2f), c + new Vector2(-s * 1.08f, -s * 0.95f), accent, 2.4f);
                DrawLine(c + new Vector2(s * 0.65f, -s * 0.2f), c + new Vector2(s * 1.08f, -s * 0.95f), accent, 2.4f);
                DrawRect(new Rect2(c.X - s * 0.14f, c.Y - s * 0.1f, s * 0.28f, s * 0.75f), bg, true);
                break;

            case EquipmentSlot.Chest:
                // Plated Cuirass / Tunic
                Vector2[] chestPoly =
                {
                    c + new Vector2(-s * 0.95f, -s * 0.75f),
                    c + new Vector2(-s * 0.38f, -s * 0.92f),
                    c + new Vector2(s * 0.38f, -s * 0.92f),
                    c + new Vector2(s * 0.95f, -s * 0.75f),
                    c + new Vector2(s * 0.68f, s * 0.95f),
                    c + new Vector2(-s * 0.68f, s * 0.95f)
                };
                DrawColoredPolygon(chestPoly, col);
                DrawLine(c + new Vector2(0f, -s * 0.75f), c + new Vector2(0f, s * 0.85f), bg, 2.0f);
                break;

            case EquipmentSlot.Gloves:
                // Armored Gauntlet
                DrawRect(new Rect2(c.X - s * 0.58f, c.Y - s * 0.25f, s * 1.16f, s * 1.15f), col, true);
                for (int i = -1; i <= 1; i++)
                {
                    DrawLine(c + new Vector2(i * s * 0.36f, -s * 0.25f), c + new Vector2(i * s * 0.36f, -s * 0.88f), col, 3.0f);
                }
                DrawLine(c + new Vector2(-s * 0.62f, s * 0.35f), c + new Vector2(s * 0.62f, s * 0.35f), accent, 2.0f);
                break;

            case EquipmentSlot.Pants:
                // Leg Greaves
                DrawRect(new Rect2(c.X - s * 0.72f, c.Y - s * 0.92f, s * 1.44f, s * 0.48f), col, true);
                DrawRect(new Rect2(c.X - s * 0.70f, c.Y - s * 0.44f, s * 0.56f, s * 1.38f), col, true);
                DrawRect(new Rect2(c.X + s * 0.14f, c.Y - s * 0.44f, s * 0.56f, s * 1.38f), col, true);
                break;

            case EquipmentSlot.Boots:
                // Sabaton Boot
                DrawRect(new Rect2(c.X - s * 0.55f, c.Y - s * 0.90f, s * 0.72f, s * 1.45f), col, true);
                DrawRect(new Rect2(c.X - s * 0.55f, c.Y + s * 0.28f, s * 1.38f, s * 0.62f), col, true);
                DrawLine(c + new Vector2(-s * 0.55f, -s * 0.35f), c + new Vector2(s * 0.18f, -s * 0.35f), accent, 2.0f);
                break;

            case EquipmentSlot.MainHand:
                // Diagonal Maul / Weapon
                DrawLine(c + new Vector2(-s * 0.85f, s * 0.85f), c + new Vector2(s * 0.65f, -s * 0.65f), accent, 3.0f);
                Vector2 headCenter = c + new Vector2(s * 0.48f, -s * 0.48f);
                Vector2[] maulHead =
                {
                    headCenter + new Vector2(-s * 0.55f, -s * 0.15f),
                    headCenter + new Vector2(-s * 0.15f, -s * 0.55f),
                    headCenter + new Vector2(s * 0.55f, s * 0.15f),
                    headCenter + new Vector2(s * 0.15f, s * 0.55f)
                };
                DrawColoredPolygon(maulHead, col);
                break;

            case EquipmentSlot.OffHand:
                // Nordic Round Buckler Shield
                DrawCircle(c, s * 0.88f, col);
                DrawArc(c, s * 0.88f, 0f, Mathf.Tau, 24, accent, 2.0f);
                DrawCircle(c, s * 0.28f, accent);
                break;

            case EquipmentSlot.Amulet:
                // Necklace Chain + Gem Pendant
                DrawArc(c + new Vector2(0f, -s * 0.30f), s * 0.65f, Mathf.DegToRad(200f), Mathf.DegToRad(340f), 16, accent, 2.0f);
                DrawLine(c + new Vector2(-s * 0.58f, -s * 0.10f), c + new Vector2(0f, s * 0.32f), accent, 1.8f);
                DrawLine(c + new Vector2(s * 0.58f, -s * 0.10f), c + new Vector2(0f, s * 0.32f), accent, 1.8f);
                Vector2[] pendant =
                {
                    c + new Vector2(0f, s * 0.15f),
                    c + new Vector2(s * 0.42f, s * 0.58f),
                    c + new Vector2(0f, s * 1.00f),
                    c + new Vector2(-s * 0.42f, s * 0.58f)
                };
                DrawColoredPolygon(pendant, col);
                break;

            case EquipmentSlot.Ring1:
            case EquipmentSlot.Ring2:
                // Gemmed Finger Ring
                DrawArc(c + new Vector2(0f, s * 0.16f), s * 0.66f, 0f, Mathf.Tau, 24, col, 3.4f);
                Vector2[] gem =
                {
                    c + new Vector2(0f, -s * 0.96f),
                    c + new Vector2(s * 0.36f, -s * 0.54f),
                    c + new Vector2(0f, -s * 0.22f),
                    c + new Vector2(-s * 0.36f, -s * 0.54f)
                };
                DrawColoredPolygon(gem, accent);
                break;

            case EquipmentSlot.Relic:
            default:
                // Carved Sampo Rune Totem
                Vector2[] runeStone =
                {
                    c + new Vector2(0f, -s * 0.98f),
                    c + new Vector2(s * 0.68f, -s * 0.32f),
                    c + new Vector2(s * 0.52f, s * 0.95f),
                    c + new Vector2(-s * 0.52f, s * 0.95f),
                    c + new Vector2(-s * 0.68f, -s * 0.32f)
                };
                DrawColoredPolygon(runeStone, col);
                DrawLine(c + new Vector2(0f, -s * 0.55f), c + new Vector2(0f, s * 0.60f), accent, 2.2f);
                DrawLine(c + new Vector2(-s * 0.32f, -s * 0.12f), c + new Vector2(s * 0.32f, s * 0.22f), accent, 2.0f);
                break;
        }
    }
}
