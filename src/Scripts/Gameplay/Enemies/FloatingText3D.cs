using System;
using BeyondTheWall.Core.Contracts;
using Godot;

namespace BeyondTheWall.Gameplay.Enemies;

/// <summary>
/// Rising, fading billboard 3D combat text popup for damage numbers, critical hits, heals, and XP gains.
/// </summary>
public partial class FloatingText3D : Label3D
{
    private float _elapsed;
    private float _duration = 0.95f;
    private float _riseSpeed = 1.65f;
    private float _baseScale = 1.0f;
    private Color _baseColor = Colors.White;
    private Vector3 _driftVelocity = Vector3.Zero;

    /// <inheritdoc />
    public override void _Ready()
    {
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled;
        NoDepthTest = true;
        FixedSize = false;
        RenderPriority = 12;
        OutlineRenderPriority = 11;
        FontSize = 36;
        OutlineSize = 7;
        PixelSize = 0.0085f;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        OutlineModulate = new Color(0.04f, 0.04f, 0.06f, 0.95f);
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _elapsed += dt;

        if (_elapsed >= _duration)
        {
            QueueFree();
            return;
        }

        float t = Mathf.Clamp(_elapsed / _duration, 0f, 1f);
        float verticalSpeed = _riseSpeed * (1.0f - t * 0.55f);
        Vector3 move = (_driftVelocity * (1.0f - t)) + new Vector3(0f, verticalSpeed, 0f);
        Position += move * dt;

        // Brief punch-in scale curve over the first 15% of lifetime.
        float popFactor = t < 0.15f
            ? Mathf.Lerp(1.32f, 1.0f, t / 0.15f)
            : 1.0f;
        Scale = Vector3.One * (_baseScale * popFactor);

        // Smooth fade out over the final 40% of lifetime.
        float alpha = t < 0.60f
            ? 1.0f
            : Mathf.Clamp(1.0f - ((t - 0.60f) / 0.40f), 0f, 1f);

        Modulate = new Color(_baseColor.R, _baseColor.G, _baseColor.B, alpha);
        OutlineModulate = new Color(0.04f, 0.04f, 0.06f, alpha * 0.95f);
    }

    /// <summary>
    /// Configures the popup text, color, lifetime, rise speed, and scale.
    /// </summary>
    public void Configure(
        string text,
        Color color,
        float duration = 0.95f,
        float riseSpeed = 1.65f,
        float initialScale = 1.0f)
    {
        Text = text;
        _baseColor = color;
        _duration = Mathf.Max(0.25f, duration);
        _riseSpeed = riseSpeed;
        _baseScale = Mathf.Max(0.4f, initialScale);
        Modulate = color;
        Scale = Vector3.One * _baseScale;

        float jitterX = (Random.Shared.NextSingle() - 0.5f) * 0.7f;
        float jitterZ = (Random.Shared.NextSingle() - 0.5f) * 0.7f;
        _driftVelocity = new Vector3(jitterX, 0f, jitterZ);
    }

    /// <summary>
    /// Spawns a generic floating text popup at the requested world position.
    /// </summary>
    public static FloatingText3D Spawn(
        Node parent,
        Vector3 globalPosition,
        string text,
        Color color,
        float initialScale = 1.0f,
        float duration = 0.95f)
    {
        FloatingText3D popup = new FloatingText3D();
        popup.Configure(text, color, duration, 1.65f, initialScale);
        parent.AddChild(popup);

        Vector3 offset = new Vector3(
            (Random.Shared.NextSingle() - 0.5f) * 0.45f,
            0.15f,
            (Random.Shared.NextSingle() - 0.5f) * 0.45f);

        if (parent.IsInsideTree())
        {
            popup.GlobalPosition = globalPosition + offset;
        }
        else
        {
            popup.Position = globalPosition + offset;
        }

        return popup;
    }

    /// <summary>
    /// Spawns a styled combat damage number colored by damage school, critical status, or Skull-level glancing resistance.
    /// </summary>
    public static FloatingText3D SpawnDamage(
        Node parent,
        Vector3 globalPosition,
        float amount,
        DamageElement element,
        bool isCritical,
        int enemyLevelAdvantage = 0)
    {
        int rounded = Mathf.Max(1, Mathf.RoundToInt(amount));
        if (enemyLevelAdvantage >= 5)
        {
            Color resistedGrey = new Color(0.64f, 0.66f, 0.72f);
            return Spawn(parent, globalPosition, $"RESISTED {rounded}", resistedGrey, 0.88f, 0.95f);
        }

        if (enemyLevelAdvantage >= 4)
        {
            Color glancingAmber = new Color(0.80f, 0.74f, 0.66f);
            return Spawn(parent, globalPosition, $"GLANCING {rounded}", glancingAmber, 0.92f, 0.92f);
        }

        if (isCritical)
        {
            Color critGold = new Color(1.0f, 0.84f, 0.16f);
            return Spawn(parent, globalPosition + new Vector3(0f, 0.25f, 0f), $"CRIT! {rounded}", critGold, 1.42f, 1.15f);
        }

        Color color = element switch
        {
            DamageElement.Cold => new Color(0.38f, 0.90f, 1.0f),
            DamageElement.Lightning => new Color(0.42f, 0.76f, 1.0f),
            DamageElement.Fire => new Color(1.0f, 0.50f, 0.18f),
            DamageElement.Shadow => new Color(0.76f, 0.44f, 1.0f),
            _ => new Color(0.97f, 0.97f, 0.99f)
        };

        return Spawn(parent, globalPosition, rounded.ToString(), color, 1.0f, 0.90f);
    }

    /// <summary>
    /// Spawns a green healing popup above an actor.
    /// </summary>
    public static FloatingText3D SpawnHeal(Node parent, Vector3 globalPosition, float amount)
    {
        int rounded = Mathf.Max(1, Mathf.RoundToInt(amount));
        Color healGreen = new Color(0.28f, 0.95f, 0.42f);
        return Spawn(parent, globalPosition, $"+{rounded}", healGreen, 1.05f, 0.95f);
    }

    /// <summary>
    /// Spawns a green experience gain popup.
    /// </summary>
    public static FloatingText3D SpawnXp(Node parent, Vector3 globalPosition, long amount)
    {
        Color xpGreen = new Color(0.45f, 1.0f, 0.56f);
        return Spawn(parent, globalPosition + new Vector3(0f, 0.45f, 0f), $"+{amount} XP", xpGreen, 1.10f, 1.25f);
    }

    /// <summary>
    /// Spawns a tactical status callout (such as <c>❄ CHILLED</c>) above an enemy or hero.
    /// </summary>
    public static FloatingText3D SpawnStatusCallout(Node parent, Vector3 globalPosition, string statusText, Color color)
    {
        return Spawn(parent, globalPosition + new Vector3(0f, 0.52f, 0f), statusText, color, 1.05f, 0.92f);
    }
}
