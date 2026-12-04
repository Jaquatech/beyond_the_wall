using System;
using System.Text;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Shared Nordic iron-and-gold color palette, <see cref="StyleBoxFlat"/> builders, and formatting helpers
/// for the Diablo IV / Path of Exile 2 inspired UI of Beyond the Wall.
/// </summary>
public static class UiThemeHelper
{
    // Core dark obsidian & forged slate surfaces
    public static readonly Color ObsidianBg = new(0.055f, 0.059f, 0.075f, 0.95f);
    public static readonly Color PanelDarkBg = new(0.082f, 0.086f, 0.108f, 0.96f);
    public static readonly Color CardBg = new(0.114f, 0.118f, 0.145f, 0.96f);
    public static readonly Color CardHoverBg = new(0.153f, 0.149f, 0.176f, 0.98f);
    public static readonly Color CardPressedBg = new(0.094f, 0.094f, 0.114f, 0.98f);
    public static readonly Color SlotEmptyBg = new(0.043f, 0.047f, 0.063f, 0.94f);
    public static readonly Color DimScrim = new(0.016f, 0.018f, 0.024f, 0.74f);

    // Metallic iron, bronze & gold accents
    public static readonly Color IronBorder = new(0.310f, 0.286f, 0.251f, 0.95f);
    public static readonly Color BronzeBorder = new(0.561f, 0.435f, 0.243f, 0.95f);
    public static readonly Color GoldAccent = new(0.875f, 0.706f, 0.333f, 1.0f);
    public static readonly Color PaleGoldText = new(0.941f, 0.863f, 0.678f, 1.0f);
    public static readonly Color ParchmentText = new(0.886f, 0.867f, 0.824f, 1.0f);
    public static readonly Color MutedText = new(0.588f, 0.580f, 0.549f, 1.0f);

    // Gameplay & status colors
    public static readonly Color CraftedCyan = new(0.380f, 0.859f, 0.961f, 1.0f);
    public static readonly Color CrimsonHealth = new(0.745f, 0.118f, 0.149f, 1.0f);
    public static readonly Color CrimsonHealthBright = new(0.902f, 0.204f, 0.227f, 1.0f);
    public static readonly Color WarriorFuryAmber = new(0.890f, 0.490f, 0.125f, 1.0f);
    public static readonly Color SorcererManaCyan = new(0.180f, 0.588f, 0.925f, 1.0f);
    public static readonly Color XpGold = new(0.784f, 0.620f, 0.235f, 1.0f);
    public static readonly Color SuccessGreen = new(0.353f, 0.784f, 0.455f, 1.0f);
    public static readonly Color DangerRed = new(0.875f, 0.275f, 0.275f, 1.0f);

    // Item rarity colors
    public static readonly Color RarityCommon = new(0.878f, 0.878f, 0.878f, 1.0f);
    public static readonly Color RarityMagic = new(0.369f, 0.643f, 1.0f, 1.0f);
    public static readonly Color RarityLegendary = new(1.0f, 0.549f, 0.145f, 1.0f);
    public static readonly Color RarityUnique = new(0.949f, 0.796f, 0.341f, 1.0f);
    public static readonly Color RarityMythic = new(0.886f, 0.239f, 0.678f, 1.0f);

    /// <summary>
    /// Returns the primary display color associated with an <see cref="ItemRarity"/> tier.
    /// </summary>
    public static Color GetRarityColor(ItemRarity rarity)
    {
        return rarity switch
        {
            ItemRarity.Common => RarityCommon,
            ItemRarity.Magic => RarityMagic,
            ItemRarity.Legendary => RarityLegendary,
            ItemRarity.Unique => RarityUnique,
            ItemRarity.Mythic => RarityMythic,
            _ => RarityCommon
        };
    }

    /// <summary>
    /// Returns the border highlight color associated with an <see cref="ItemRarity"/> tier.
    /// </summary>
    public static Color GetRarityBorderColor(ItemRarity rarity)
    {
        return rarity switch
        {
            ItemRarity.Common => new Color(0.42f, 0.43f, 0.46f, 0.95f),
            ItemRarity.Magic => new Color(0.28f, 0.51f, 0.85f, 0.95f),
            ItemRarity.Legendary => new Color(0.88f, 0.46f, 0.12f, 0.98f),
            ItemRarity.Unique => new Color(0.88f, 0.72f, 0.27f, 0.98f),
            ItemRarity.Mythic => new Color(0.85f, 0.20f, 0.62f, 1.0f),
            _ => IronBorder
        };
    }

    /// <summary>
    /// Returns the BBCode hex string (without leading hash) for an <see cref="ItemRarity"/> tier.
    /// </summary>
    public static string GetRarityHex(ItemRarity rarity)
    {
        return rarity switch
        {
            ItemRarity.Common => "e0e0e0",
            ItemRarity.Magic => "5ea4ff",
            ItemRarity.Legendary => "ff8c25",
            ItemRarity.Unique => "f2cb57",
            ItemRarity.Mythic => "e23dad",
            _ => "e0e0e0"
        };
    }

    /// <summary>
    /// Returns a human-readable label for an <see cref="ItemRarity"/> tier.
    /// </summary>
    public static string GetRarityDisplayName(ItemRarity rarity)
    {
        return rarity switch
        {
            ItemRarity.Common => "Common",
            ItemRarity.Magic => "Magic",
            ItemRarity.Legendary => "Legendary",
            ItemRarity.Unique => "Unique",
            ItemRarity.Mythic => "Mythic",
            _ => "Common"
        };
    }

    /// <summary>
    /// Creates a dark metallic <see cref="StyleBoxFlat"/> panel style with optional border and content margins.
    /// </summary>
    public static StyleBoxFlat CreatePanelStyle(
        Color? bgColor = null,
        Color? borderColor = null,
        int borderWidth = 2,
        int cornerRadius = 4,
        int paddingH = 14,
        int paddingV = 12)
    {
        var style = new StyleBoxFlat
        {
            BgColor = bgColor ?? PanelDarkBg,
            BorderColor = borderColor ?? BronzeBorder
        };
        style.SetBorderWidthAll(borderWidth);
        style.SetCornerRadiusAll(cornerRadius);
        style.SetContentMargin(Side.Left, paddingH);
        style.SetContentMargin(Side.Right, paddingH);
        style.SetContentMargin(Side.Top, paddingV);
        style.SetContentMargin(Side.Bottom, paddingV);
        return style;
    }

    /// <summary>
    /// Creates a flat metallic button <see cref="StyleBoxFlat"/> with uniform borders and inner padding.
    /// </summary>
    public static StyleBoxFlat CreateButtonStyle(
        Color bgColor,
        Color borderColor,
        int borderWidth = 1,
        int cornerRadius = 3,
        int paddingH = 12,
        int paddingV = 8)
    {
        var style = new StyleBoxFlat
        {
            BgColor = bgColor,
            BorderColor = borderColor
        };
        style.SetBorderWidthAll(borderWidth);
        style.SetCornerRadiusAll(cornerRadius);
        style.SetContentMargin(Side.Left, paddingH);
        style.SetContentMargin(Side.Right, paddingH);
        style.SetContentMargin(Side.Top, paddingV);
        style.SetContentMargin(Side.Bottom, paddingV);
        return style;
    }

    /// <summary>
    /// Applies consistent Nordic iron-and-gold styling to a <see cref="Button"/>.
    /// </summary>
    public static void ApplyButtonTheme(
        Button button,
        bool isPrimary = false,
        bool isDanger = false,
        int fontSize = 15)
    {
        Color normalBg = isPrimary
            ? new Color(0.22f, 0.16f, 0.08f, 0.96f)
            : isDanger
                ? new Color(0.22f, 0.08f, 0.09f, 0.95f)
                : CardBg;
        Color hoverBg = isPrimary
            ? new Color(0.31f, 0.22f, 0.10f, 0.98f)
            : isDanger
                ? new Color(0.33f, 0.11f, 0.12f, 0.98f)
                : CardHoverBg;
        Color pressedBg = isPrimary
            ? new Color(0.16f, 0.11f, 0.05f, 0.98f)
            : CardPressedBg;
        Color disabledBg = new(0.07f, 0.07f, 0.085f, 0.78f);

        Color normalBorder = isPrimary
            ? GoldAccent
            : isDanger
                ? DangerRed
                : BronzeBorder;
        Color hoverBorder = isPrimary
            ? PaleGoldText
            : isDanger
                ? new Color(0.95f, 0.42f, 0.42f, 1.0f)
                : GoldAccent;

        int borderWidth = isPrimary ? 2 : 1;

        button.AddThemeStyleboxOverride("normal", CreateButtonStyle(normalBg, normalBorder, borderWidth));
        button.AddThemeStyleboxOverride("hover", CreateButtonStyle(hoverBg, hoverBorder, borderWidth));
        button.AddThemeStyleboxOverride("pressed", CreateButtonStyle(pressedBg, GoldAccent, borderWidth));
        button.AddThemeStyleboxOverride("focus", CreateButtonStyle(hoverBg, GoldAccent, borderWidth));
        button.AddThemeStyleboxOverride("disabled", CreateButtonStyle(disabledBg, IronBorder, 1));

        button.AddThemeColorOverride("font_color", isPrimary ? PaleGoldText : ParchmentText);
        button.AddThemeColorOverride("font_hover_color", PaleGoldText);
        button.AddThemeColorOverride("font_pressed_color", GoldAccent);
        button.AddThemeColorOverride("font_focus_color", PaleGoldText);
        button.AddThemeColorOverride("font_disabled_color", MutedText);
        button.AddThemeFontSizeOverride("font_size", fontSize);
        button.FocusMode = Control.FocusModeEnum.None;
    }

    /// <summary>
    /// Applies dark card styling with a custom border color (such as an item rarity or selection highlight) to a <see cref="Button"/>.
    /// </summary>
    public static void ApplyCardButtonTheme(
        Button button,
        Color borderColor,
        bool isSelected = false,
        int paddingH = 10,
        int paddingV = 8)
    {
        Color bg = isSelected ? new Color(0.165f, 0.153f, 0.141f, 0.98f) : CardBg;
        Color hoverBg = new(0.195f, 0.180f, 0.165f, 0.99f);
        Color effectiveBorder = isSelected ? GoldAccent : borderColor;
        int width = isSelected ? 2 : 1;

        button.AddThemeStyleboxOverride("normal", CreateButtonStyle(bg, effectiveBorder, width, 4, paddingH, paddingV));
        button.AddThemeStyleboxOverride("hover", CreateButtonStyle(hoverBg, GoldAccent, 2, 4, paddingH, paddingV));
        button.AddThemeStyleboxOverride("pressed", CreateButtonStyle(CardPressedBg, GoldAccent, 2, 4, paddingH, paddingV));
        button.AddThemeStyleboxOverride("focus", CreateButtonStyle(hoverBg, GoldAccent, 2, 4, paddingH, paddingV));
        button.AddThemeStyleboxOverride("disabled", CreateButtonStyle(SlotEmptyBg, IronBorder, 1, 4, paddingH, paddingV));
        button.FocusMode = Control.FocusModeEnum.None;
    }

    /// <summary>
    /// Applies dark iron styling to a <see cref="LineEdit"/> input control.
    /// </summary>
    public static void ApplyLineEditTheme(LineEdit edit, int fontSize = 17)
    {
        edit.AddThemeStyleboxOverride("normal", CreateButtonStyle(SlotEmptyBg, BronzeBorder, 1, 3, 12, 8));
        edit.AddThemeStyleboxOverride("focus", CreateButtonStyle(PanelDarkBg, GoldAccent, 2, 3, 12, 8));
        edit.AddThemeStyleboxOverride("read_only", CreateButtonStyle(ObsidianBg, IronBorder, 1, 3, 12, 8));
        edit.AddThemeColorOverride("font_color", PaleGoldText);
        edit.AddThemeColorOverride("font_placeholder_color", MutedText);
        edit.AddThemeColorOverride("caret_color", GoldAccent);
        edit.AddThemeColorOverride("selection_color", new Color(0.45f, 0.34f, 0.15f, 0.65f));
        edit.AddThemeFontSizeOverride("font_size", fontSize);
    }

    /// <summary>
    /// Applies metallic background and colored fill <see cref="StyleBoxFlat"/> overrides to a <see cref="ProgressBar"/>.
    /// </summary>
    public static void ApplyProgressBarTheme(
        ProgressBar bar,
        Color fillColor,
        Color? bgColor = null,
        Color? borderColor = null,
        int cornerRadius = 3)
    {
        var bg = new StyleBoxFlat
        {
            BgColor = bgColor ?? new Color(0.035f, 0.038f, 0.050f, 0.96f),
            BorderColor = borderColor ?? IronBorder
        };
        bg.SetBorderWidthAll(1);
        bg.SetCornerRadiusAll(cornerRadius);

        var fill = new StyleBoxFlat
        {
            BgColor = fillColor,
            BorderColor = new Color(fillColor.R, fillColor.G, fillColor.B, 0.35f)
        };
        fill.SetBorderWidthAll(1);
        fill.SetCornerRadiusAll(cornerRadius);

        bar.AddThemeStyleboxOverride("background", bg);
        bar.AddThemeStyleboxOverride("fill", fill);
    }

    /// <summary>
    /// Creates a styled gold section header <see cref="Label"/>.
    /// </summary>
    public static Label CreateSectionHeader(string text, int fontSize = 18)
    {
        var label = new Label
        {
            Text = text,
            VerticalAlignment = VerticalAlignment.Center
        };
        label.AddThemeColorOverride("font_color", GoldAccent);
        label.AddThemeFontSizeOverride("font_size", fontSize);
        return label;
    }

    /// <summary>
    /// Creates a styled <see cref="Label"/> with optional color, font size, and word-wrapping.
    /// </summary>
    public static Label CreateStyledLabel(
        string text,
        Color? color = null,
        int fontSize = 14,
        bool wrap = false)
    {
        var label = new Label
        {
            Text = text,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (wrap)
        {
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }
        label.AddThemeColorOverride("font_color", color ?? ParchmentText);
        label.AddThemeFontSizeOverride("font_size", fontSize);
        return label;
    }

    /// <summary>
    /// Creates a thin horizontal bronze divider line.
    /// </summary>
    public static ColorRect CreateDivider(Color? color = null, float height = 1.0f)
    {
        return new ColorRect
        {
            Color = color ?? new Color(BronzeBorder.R, BronzeBorder.G, BronzeBorder.B, 0.55f),
            CustomMinimumSize = new Vector2(0f, height),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
    }

    /// <summary>
    /// Formats an <see cref="EquipmentSlot"/> value into a clean UI display name.
    /// </summary>
    public static string FormatSlotName(EquipmentSlot slot)
    {
        return slot switch
        {
            EquipmentSlot.Helm => "Helm",
            EquipmentSlot.Chest => "Chest",
            EquipmentSlot.Gloves => "Gloves",
            EquipmentSlot.Pants => "Pants",
            EquipmentSlot.Boots => "Boots",
            EquipmentSlot.Amulet => "Amulet",
            EquipmentSlot.Ring1 => "Ring 1",
            EquipmentSlot.Ring2 => "Ring 2",
            EquipmentSlot.MainHand => "Main Hand",
            EquipmentSlot.OffHand => "Off-Hand",
            EquipmentSlot.Relic => "Relic",
            _ => slot.ToString()
        };
    }

    /// <summary>
    /// Formats a <see cref="CharacterClassType"/> into its English and mythic Finnish title.
    /// </summary>
    public static string FormatClassName(CharacterClassType classType)
    {
        return classType switch
        {
            CharacterClassType.Warrior => "Warrior (Soturi)",
            CharacterClassType.Sorcerer => "Sorcerer (Tietäjä)",
            _ => classType.ToString()
        };
    }

    /// <summary>
    /// Formats an item's general category type (treating both Ring1 and Ring2 items simply as "Ring" when in a bag).
    /// </summary>
    public static string FormatItemSlotCategory(EquipmentSlot slot, bool isEquippedSlotLabel = false)
    {
        if (!isEquippedSlotLabel && slot is EquipmentSlot.Ring1 or EquipmentSlot.Ring2)
        {
            return "Ring";
        }

        return FormatSlotName(slot);
    }

    /// <summary>
    /// Builds rich BBCode text describing an <see cref="ItemData"/> instance for tooltips and inspection cards,
    /// highlighting <see cref="ItemData.UpgradeRank"/> (<c>+1%..+20%</c> all stats), <see cref="ItemAffix.IsCrafted"/> tempered status,
    /// and displaying Mythic/Unique lore flavor text.
    /// </summary>
    public static string BuildItemRichBbcode(ItemData item, int playerLevel, bool isEquipped, ItemData? compareAgainst = null)
    {
        var sb = new StringBuilder();
        string rarityHex = GetRarityHex(item.Rarity);
        string statusTag = isEquipped ? "[color=#f0dcad][lb]EQUIPPED[rb][/color]" : "[color=#96948c][lb]IN BAG[rb][/color]";
        string slotLabel = FormatItemSlotCategory(item.Slot, isEquippedSlotLabel: isEquipped);
        string upgradeTitleSuffix = item.UpgradeRank > 0
            ? $"  [color=#5ee27a][lb]+{item.UpgradeRank} / 20 • +{item.UpgradeRank}% Stats[rb][/color]"
            : "";

        ItemAffix? temperedAffix = item.GetTemperedAffix();
        string temperHeaderBadge = temperedAffix is not null
            ? "  [color=#61dbf5][b][lb]⚒ TEMPERED 1/1[rb][/b][/color]"
            : "  [color=#848a94][lb]Untempered 0/1[rb][/color]";

        sb.AppendLine($"[font_size=19][b][color=#{rarityHex}]{EscapeBbcode(item.DisplayName)}[/color][/b][/font_size]{upgradeTitleSuffix}");
        sb.AppendLine($"[color=#{rarityHex}]{GetRarityDisplayName(item.Rarity)} {slotLabel}[/color]  {statusTag}{temperHeaderBadge}");

        int effectiveItemPower = item.ItemPower + (item.UpgradeRank * 2);
        int compareItemPower = compareAgainst is not null ? compareAgainst.ItemPower + (compareAgainst.UpgradeRank * 2) : 0;

        string deltaPwrTag = "";
        if (!isEquipped && compareAgainst is not null)
        {
            int pwrDiff = effectiveItemPower - compareItemPower;
            deltaPwrTag = pwrDiff > 0
                ? $"  [color=#5ee27a][b](▲ +{pwrDiff} iPwr)[/b][/color]"
                : pwrDiff < 0
                    ? $"  [color=#ff6464](▼ {pwrDiff} iPwr)[/color]"
                    : "  [color=#96948c](= Same iPwr)[/color]";
        }
        else if (!isEquipped && compareAgainst is null)
        {
            deltaPwrTag = $"  [color=#5ee27a][b](▲ +{effectiveItemPower} iPwr — Empty Slot!)[/b][/color]";
        }

        string levelColor = playerLevel >= item.RequiredLevel ? "e2ddd2" : "df4646";
        sb.AppendLine($"[color=#d8b455]Item Power {effectiveItemPower}[/color]{deltaPwrTag}   |   [color=#{levelColor}]Req Lv {item.RequiredLevel}[/color]");
        sb.AppendLine();

        float effBase = item.EffectiveBaseStatValue;
        string baseStatLabel = item.Slot switch
        {
            EquipmentSlot.MainHand => $"+{effBase:0.#} Weapon Attack Power",
            EquipmentSlot.Ring1 or EquipmentSlot.Ring2 or EquipmentSlot.Amulet =>
                $"+{effBase:0.#}% Elemental Resist (Cold & Lightning)",
            EquipmentSlot.Relic =>
                $"+{effBase:0.#} Maximum Life & +{MathF.Max(1f, effBase * 0.25f):0.#} Attack Power",
            _ => $"+{effBase:0.#} Base Armor"
        };

        string suffixUnit = item.Slot is EquipmentSlot.Ring1 or EquipmentSlot.Ring2 or EquipmentSlot.Amulet ? "%" : "";
        string baseDeltaTag = "";
        if (!isEquipped && compareAgainst is not null)
        {
            float baseDiff = effBase - compareAgainst.EffectiveBaseStatValue;
            if (MathF.Abs(baseDiff) >= 0.1f)
            {
                baseDeltaTag = baseDiff > 0f
                    ? $" [color=#5ee27a](+{baseDiff:0.#}{suffixUnit})[/color]"
                    : $" [color=#ff6464]({baseDiff:0.#}{suffixUnit})[/color]";
            }
        }
        sb.AppendLine($"[b][color=#f0dcad]{baseStatLabel}[/color][/b]{baseDeltaTag}");

        bool hasNaturalAffixes = false;
        if (item.Affixes is { Count: > 0 })
        {
            foreach (ItemAffix affix in item.Affixes)
            {
                if (affix.IsCrafted)
                {
                    continue;
                }

                if (!hasNaturalAffixes)
                {
                    sb.AppendLine();
                    hasNaturalAffixes = true;
                }

                float effVal = item.GetEffectiveAffixValue(affix);
                string formatted = EscapeBbcode(LootGenerator.FormatStatLabel(affix.StatId, effVal));
                sb.AppendLine($"[color=#c5d4ec]• {formatted} [color=#848a94][lb]T{affix.Tier}[rb][/color][/color]");
            }
        }

        if (!hasNaturalAffixes)
        {
            sb.AppendLine();
            sb.AppendLine("[color=#8b8981]No natural rolled affixes.[/color]");
        }

        // Prominently display Tempered Mod (1/1) right below natural affixes so it is ALWAYS visible!
        if (temperedAffix is not null)
        {
            float effTemperVal = item.GetEffectiveAffixValue(temperedAffix);
            string formattedTemper = EscapeBbcode(LootGenerator.FormatStatLabel(temperedAffix.StatId, effTemperVal));
            sb.AppendLine($"[color=#61dbf5][b]⚒ Tempered: {formattedTemper}[/b] [lb]Tier {temperedAffix.Tier} • 1/1[rb][/color]");
        }

        if (!string.IsNullOrWhiteSpace(item.MythicLoreText))
        {
            sb.AppendLine();
            string loreHex = item.Rarity == ItemRarity.Mythic ? "e28ad0" : "e5c46b";
            sb.AppendLine($"[i][color=#{loreHex}]\"{EscapeBbcode(item.MythicLoreText)}\"[/color][/i]");
        }

        return sb.ToString();
    }

    /// <summary>
    /// Escapes square brackets in dynamic text before embedding into Godot BBCode strings.
    /// </summary>
    public static string EscapeBbcode(string text)
    {
        return text
            .Replace("[", "\u0001")
            .Replace("]", "[rb]")
            .Replace("\u0001", "[lb]");
    }
}
