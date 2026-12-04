using System;
using System.Collections.Generic;
using Godot;

namespace BeyondTheWall.Core.Audio;

/// <summary>
/// Procedural Nordic sound effect cues synthesized natively into cached 16-bit PCM <see cref="AudioStreamWav"/> clips.
/// </summary>
public enum NordicSfxKind
{
    MeleeSwing = 0,
    HeavySlam = 1,
    ArcaneZap = 2,
    FrostWind = 3,
    ForgeAnvilClang = 4,
    ForgeSalvageCrunch = 5,
    ReindeerSleighBells = 6,
    GoldCoinChime = 7,
    LootDropPing = 8,
    PotionGulp = 9,
    LevelUpHorn = 10,
    WaystoneTeleport = 11
}

/// <summary>
/// Zero-dependency procedural audio synthesizer and 8-channel <see cref="AudioStreamPlayer"/> pool
/// providing tactile combat, Blacksmith Forge, Reindeer sleigh-bell, loot, and progression SFX.
/// </summary>
public partial class NordicAudioService : Node
{
    private const int SampleRate = 22050;
    private const int ChannelPoolSize = 8;

    private readonly Dictionary<NordicSfxKind, AudioStreamWav> _clips = new();
    private readonly List<AudioStreamPlayer> _players = new(ChannelPoolSize);
    private int _nextPlayerIdx;
    private bool _audioAvailable;
    private float _masterVolume = 0.72f;

    /// <summary>Active singleton instance attached to the root scene.</summary>
    public static NordicAudioService? Instance { get; private set; }

    /// <summary>
    /// Master sound effects volume (<c>0.0 .. 1.0</c>), adjustable from the <c>[Esc]</c> System Menu.
    /// </summary>
    public float MasterVolume
    {
        get => _masterVolume;
        set => _masterVolume = Mathf.Clamp(value, 0f, 1.0f);
    }

    /// <summary>True when procedural PCM clips were generated (false in headless CLI test runs).</summary>
    public bool IsAudioReady => _audioAvailable && _clips.Count > 0;

    /// <inheritdoc />
    public override void _EnterTree()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        bool headless = string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);
        _audioAvailable = !headless;
        if (!_audioAvailable)
        {
            return;
        }

        for (int i = 0; i < ChannelPoolSize; i++)
        {
            var player = new AudioStreamPlayer
            {
                Name = $"SfxChannel_{i}",
                ProcessMode = ProcessModeEnum.Always
            };
            AddChild(player);
            _players.Add(player);
        }

        SynthesizeAllClips();
    }

    /// <summary>
    /// Plays a synthesized Nordic sound cue with subtle natural pitch variation.
    /// Safe no-op when muted or running in <c>--headless</c> mode.
    /// </summary>
    public static void Play(NordicSfxKind kind, float volumeScale = 1.0f, float pitchJitter = 0.06f)
    {
        NordicAudioService? svc = Instance;
        if (svc is null || !svc._audioAvailable || svc._masterVolume <= 0.01f)
        {
            return;
        }

        if (!svc._clips.TryGetValue(kind, out AudioStreamWav? stream))
        {
            return;
        }

        AudioStreamPlayer channel = svc._players[svc._nextPlayerIdx];
        svc._nextPlayerIdx = (svc._nextPlayerIdx + 1) % svc._players.Count;

        float linear = Mathf.Clamp(svc._masterVolume * volumeScale * 0.65f, 0.001f, 1.0f);
        channel.Stream = stream;
        channel.VolumeDb = Mathf.LinearToDb(linear);
        channel.PitchScale = 1.0f + ((Random.Shared.NextSingle() * 2f - 1f) * pitchJitter);
        channel.Play();
    }

    private void SynthesizeAllClips()
    {
        var rng = new Random(1849);

        // 1. Melee Swing: filtered low-mid air whoosh
        _clips[NordicSfxKind.MeleeSwing] = BuildClip(0.18f, t =>
        {
            float env = MathF.Sin(MathF.Min(1f, t / 0.18f) * MathF.PI);
            float sweep = 180f - (t * 520f);
            float noise = ((float)rng.NextDouble() * 2f - 1f) * 0.45f;
            return (MathF.Sin(t * MathF.Tau * MathF.Max(55f, sweep)) * 0.45f + noise) * env * 0.55f;
        });

        // 2. Heavy Slam (Hammer of the Ancients): sub-bass thud + granite crack
        _clips[NordicSfxKind.HeavySlam] = BuildClip(0.38f, t =>
        {
            float env = MathF.Exp(-t * 9.5f);
            float sub = MathF.Sin(t * MathF.Tau * (95f * MathF.Exp(-t * 4.5f) + 36f));
            float crack = ((float)rng.NextDouble() * 2f - 1f) * MathF.Exp(-t * 22f) * 0.65f;
            return (sub * 0.85f + crack) * env * 0.85f;
        });

        // 3. Arcane Zap (Spark Bolt / Chain Lightning): FM electric snap
        _clips[NordicSfxKind.ArcaneZap] = BuildClip(0.22f, t =>
        {
            float env = MathF.Exp(-t * 13f);
            float mod = MathF.Sin(t * MathF.Tau * 68f) * 420f;
            float carrier = MathF.Sin(t * MathF.Tau * (720f + mod - t * 1400f));
            float spark = ((float)rng.NextDouble() * 2f - 1f) * 0.25f;
            return (carrier * 0.65f + spark) * env * 0.55f;
        });

        // 4. Frost Wind (Teleport / Barrier / Blizzard / Warcry): crystalline shimmer + wind
        _clips[NordicSfxKind.FrostWind] = BuildClip(0.34f, t =>
        {
            float env = MathF.Sin(MathF.Min(1f, t / 0.34f) * MathF.PI) * MathF.Exp(-t * 2.5f);
            float chime = MathF.Sin(t * MathF.Tau * 880f) * 0.25f + MathF.Sin(t * MathF.Tau * 1320f) * 0.18f;
            float wind = ((float)rng.NextDouble() * 2f - 1f) * 0.28f;
            return (chime + wind) * env * 0.58f;
        });

        // 5. Blacksmith Forge Anvil Clang: bright inharmonic steel ring!
        _clips[NordicSfxKind.ForgeAnvilClang] = BuildClip(0.46f, t =>
        {
            float env = MathF.Exp(-t * 7.5f);
            float strike = ((float)rng.NextDouble() * 2f - 1f) * MathF.Exp(-t * 55f) * 0.7f;
            float ring =
                MathF.Sin(t * MathF.Tau * 1046f) * 0.45f +
                MathF.Sin(t * MathF.Tau * 1582f) * 0.32f +
                MathF.Sin(t * MathF.Tau * 2480f) * 0.20f;
            return (strike + ring * env) * 0.72f;
        });

        // 6. Salvage Crunch: double metallic break
        _clips[NordicSfxKind.ForgeSalvageCrunch] = BuildClip(0.28f, t =>
        {
            float env = MathF.Exp(-t * 11f);
            float body = MathF.Sin(t * MathF.Tau * 240f) * 0.4f + ((float)rng.NextDouble() * 2f - 1f) * 0.55f;
            return body * env * 0.62f;
        });

        // 7. Korvatunturi Reindeer Sleigh-Bells: triple bright brass jingle!
        _clips[NordicSfxKind.ReindeerSleighBells] = BuildClip(0.48f, t =>
        {
            float pulse1 = t >= 0f ? MathF.Exp(-t * 14f) : 0f;
            float pulse2 = t >= 0.13f ? MathF.Exp(-(t - 0.13f) * 14f) : 0f;
            float pulse3 = t >= 0.26f ? MathF.Exp(-(t - 0.26f) * 11f) : 0f;
            float env = pulse1 + pulse2 * 0.9f + pulse3 * 1.05f;
            float bell =
                MathF.Sin(t * MathF.Tau * 1760f) * 0.36f +
                MathF.Sin(t * MathF.Tau * 2637f) * 0.28f +
                MathF.Sin(t * MathF.Tau * 3520f) * 0.18f;
            return bell * env * 0.52f;
        });

        // 8. Gold Coin Chime
        _clips[NordicSfxKind.GoldCoinChime] = BuildClip(0.20f, t =>
        {
            float env = MathF.Exp(-t * 16f);
            float f = t < 0.06f ? 1568f : 2093f;
            return MathF.Sin(t * MathF.Tau * f) * env * 0.45f;
        });

        // 9. Equipment Loot Pickup Ping
        _clips[NordicSfxKind.LootDropPing] = BuildClip(0.30f, t =>
        {
            float env = MathF.Exp(-t * 9.5f);
            return (MathF.Sin(t * MathF.Tau * 659.25f) * 0.45f + MathF.Sin(t * MathF.Tau * 987.77f) * 0.38f) * env * 0.55f;
        });

        // 10. Healing Potion Gulp / Vital Surge
        _clips[NordicSfxKind.PotionGulp] = BuildClip(0.26f, t =>
        {
            float env = MathF.Sin(MathF.Min(1f, t / 0.26f) * MathF.PI);
            float rise = 320f + (t * 950f);
            return MathF.Sin(t * MathF.Tau * rise) * env * 0.48f;
        });

        // 11. Level-Up / Quest Complete Nordic Brass Fifth Chord (D4 + A4 + D5)
        _clips[NordicSfxKind.LevelUpHorn] = BuildClip(0.75f, t =>
        {
            float attack = MathF.Min(1f, t / 0.08f);
            float decay = MathF.Exp(-MathF.Max(0f, t - 0.12f) * 3.4f);
            float chord =
                MathF.Sin(t * MathF.Tau * 293.66f) * 0.42f +
                MathF.Sin(t * MathF.Tau * 440.00f) * 0.34f +
                MathF.Sin(t * MathF.Tau * 587.33f) * 0.26f +
                MathF.Sin(t * MathF.Tau * 880.00f) * 0.12f;
            return MathF.Tanh(chord * 1.4f) * attack * decay * 0.68f;
        });

        // 12. Roadside Signpost Waystone Teleport Whoosh
        _clips[NordicSfxKind.WaystoneTeleport] = BuildClip(0.42f, t =>
        {
            float env = MathF.Sin(MathF.Min(1f, t / 0.42f) * MathF.PI);
            float f = 260f + (t * t * 1800f);
            return (MathF.Sin(t * MathF.Tau * f) * 0.5f + MathF.Sin(t * MathF.Tau * f * 1.5f) * 0.3f) * env * 0.52f;
        });
    }

    private static AudioStreamWav BuildClip(float durationSeconds, Func<float, float> sampleFunc)
    {
        int sampleCount = Math.Max(64, (int)(durationSeconds * SampleRate));
        byte[] pcm = new byte[sampleCount * 2];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)SampleRate;
            float s = Mathf.Clamp(sampleFunc(t), -0.98f, 0.98f);
            short val = (short)MathF.Round(s * 32760f);
            pcm[i * 2] = (byte)(val & 0xFF);
            pcm[i * 2 + 1] = (byte)((val >> 8) & 0xFF);
        }

        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = SampleRate,
            Stereo = false,
            Data = pcm
        };
    }
}
