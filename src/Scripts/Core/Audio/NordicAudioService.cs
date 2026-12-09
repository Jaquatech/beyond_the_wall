using System;
using System.Collections.Generic;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Player;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.Core.Audio;

/// <summary>
/// High-definition 44.1 kHz stereo Nordic sound effect cues synthesized into cached 16-bit stereo PCM <see cref="AudioStreamWav"/> clips
/// and routed through a dedicated studio reverb &amp; warmth bus.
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
    WaystoneTeleport = 11,
    WarHornAmbush = 12,
    ThunderStrike = 13,
    FireExplosion = 14,
    FrostShatter = 15,
    FrostCast = 16,
    SpectralWail = 17,
    MeleeHitPunch = 18
}

/// <summary>
/// Contextual music tracks seamlessly crossfaded by region, Challenge Rift, and boss encounters.
/// </summary>
public enum NordicBgmTrack
{
    None = 0,
    Town = 1,
    Wilds = 2,
    FrozenTarn = 3,
    KainuuFells = 4,
    MustanevaMire = 5,
    RoutamuuriTundra = 6,
    ChallengeRift = 7,
    Boss = 8
}

/// <summary>
/// 44.1 kHz stereo physical-modeling audio engine with dedicated Godot <see cref="AudioServer"/> acoustic warmth &amp; reverb bus,
/// providing rich SoundBlaster-era-beating modern foley for combat, Blacksmith Forge, Reindeer sleigh-bells, loot, horns, and ambient soundscapes.
/// </summary>
public partial class NordicAudioService : Node
{
    private const int SampleRate = 44100;
    private const int ChannelPoolSize = 10;
    public const string StudioSfxBusName = "NordicStudioSfx";
    public const string PrologueThemePath = "res://Assets/Audio/Music/music_prologue_theme.mp3";
    public const string TownBgmPath = "res://Assets/Audio/Music/music_rovakyla_town.mp3";
    public const string WildsBgmPath = "res://Assets/Audio/Music/music_lapland_wilds.mp3";
    public const string FrozenTarnBgmPath = "res://Assets/Audio/Music/music_frozen_tarn.mp3";
    public const string KainuuFellsBgmPath = "res://Assets/Audio/Music/music_kainuu_fells.mp3";
    public const string MustanevaMireBgmPath = "res://Assets/Audio/Music/music_mustaneva_mire.mp3";
    public const string RoutamuuriTundraBgmPath = "res://Assets/Audio/Music/music_routamuuri_tundra.mp3";
    public const string ChallengeRiftBgmPath = "res://Assets/Audio/Music/music_challenge_rift.mp3";
    public const string BossBgmPath = "res://Assets/Audio/Music/music_boss_crucible.mp3";

    private static readonly (NordicBgmTrack Track, string NodeName, string ResPath, float MaxGain)[] BgmTrackSpecs =
    {
        (NordicBgmTrack.Town, "BgmTownPlayer", TownBgmPath, 0.26f),
        (NordicBgmTrack.Wilds, "BgmWildsPlayer", WildsBgmPath, 0.26f),
        (NordicBgmTrack.FrozenTarn, "BgmFrozenTarnPlayer", FrozenTarnBgmPath, 0.26f),
        (NordicBgmTrack.KainuuFells, "BgmKainuuFellsPlayer", KainuuFellsBgmPath, 0.27f),
        (NordicBgmTrack.MustanevaMire, "BgmMustanevaMirePlayer", MustanevaMireBgmPath, 0.26f),
        (NordicBgmTrack.RoutamuuriTundra, "BgmRoutamuuriTundraPlayer", RoutamuuriTundraBgmPath, 0.27f),
        (NordicBgmTrack.ChallengeRift, "BgmChallengeRiftPlayer", ChallengeRiftBgmPath, 0.28f),
        (NordicBgmTrack.Boss, "BgmBossPlayer", BossBgmPath, 0.34f)
    };

    private readonly Dictionary<NordicSfxKind, AudioStream> _clips = new();
    private readonly Dictionary<NordicSfxKind, List<AudioStream>> _clipVariations = new();
    private readonly Dictionary<NordicSfxKind, ulong> _lastPlayMsec = new();
    private readonly List<AudioStreamPlayer> _players = new(ChannelPoolSize);
    private readonly Dictionary<NordicBgmTrack, AudioStreamPlayer?> _bgmPlayers = new();
    private readonly Dictionary<NordicBgmTrack, float> _bgmBlends = new();
    private AudioStreamPlayer? _townHearthPlayer;
    private AudioStreamPlayer? _arcticWindPlayer;
    private float _townAmbienceBlend;
    private float _windAmbienceBlend;
    private int _nextPlayerIdx;
    private bool _audioAvailable;
    private float _masterVolume = 0.76f;
    private float _musicVolume = 1.0f;
    private float _sfxVolume = 1.0f;

    /// <summary>True while a fullscreen story/cinematic overlay is playing its own theme score.</summary>
    public bool IsStoryMusicActive { get; set; }

    /// <summary>The background music track currently fading in or active.</summary>
    public NordicBgmTrack ActiveBgmTrack { get; private set; } = NordicBgmTrack.None;

    /// <summary>Active singleton instance attached to the root scene.</summary>
    public static NordicAudioService? Instance { get; private set; }

    /// <summary>
    /// Master sound effects &amp; voice volume (<c>0.0 .. 1.0</c>), adjustable from the <c>[Esc]</c> System Menu.
    /// </summary>
    public float MasterVolume
    {
        get => _masterVolume;
        set => _masterVolume = Mathf.Clamp(value, 0f, 1.0f);
    }

    /// <summary>
    /// Independent background music multiplier (<c>0.0 .. 1.0</c>), adjustable from the Sound settings tab.
    /// </summary>
    public float MusicVolume
    {
        get => _musicVolume;
        set => _musicVolume = Mathf.Clamp(value, 0f, 1.0f);
    }

    /// <summary>
    /// Independent sound effects &amp; ambient foley multiplier (<c>0.0 .. 1.0</c>), adjustable from the Sound settings tab.
    /// </summary>
    public float SfxVolume
    {
        get => _sfxVolume;
        set => _sfxVolume = Mathf.Clamp(value, 0f, 1.0f);
    }

    /// <summary>True when 44.1 kHz stereo PCM clips were generated (false in headless CLI test runs).</summary>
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

        string busName = EnsureStudioBusConfigured();

        for (int i = 0; i < ChannelPoolSize; i++)
        {
            var player = new AudioStreamPlayer
            {
                Name = $"SfxChannel_{i}",
                Bus = busName,
                ProcessMode = ProcessModeEnum.Always
            };
            AddChild(player);
            _players.Add(player);
        }

        SynthesizeAllClips();
        SynthesizeAmbientSoundscapes();
        foreach ((NordicBgmTrack track, string nodeName, string resPath, _) in BgmTrackSpecs)
        {
            _bgmPlayers[track] = CreateLoopingMusicPlayer(nodeName, resPath);
            _bgmBlends[track] = 0f;
        }
    }

    /// <summary>
    /// Verifies that all 9 Nordic music tracks exist under <c>res://Assets/Audio/Music/</c> with valid byte sizes.
    /// </summary>
    public static bool VerifyMusicAssetsPresent(out string diagnosticSummary)
    {
        string[] paths =
        {
            PrologueThemePath,
            TownBgmPath,
            WildsBgmPath,
            FrozenTarnBgmPath,
            KainuuFellsBgmPath,
            MustanevaMireBgmPath,
            RoutamuuriTundraBgmPath,
            ChallengeRiftBgmPath,
            BossBgmPath
        };
        long totalBytes = 0;
        foreach (string path in paths)
        {
            if (FileAccess.FileExists(path))
            {
                byte[] bytes = FileAccess.GetFileAsBytes(path);
                if (bytes.Length <= 100_000)
                {
                    diagnosticSummary = $"Nordic music track '{path}' is unexpectedly small ({bytes.Length} bytes).";
                    return false;
                }

                totalBytes += bytes.Length;
            }
            else if (ResourceLoader.Exists(path))
            {
                // In exported .pck builds raw .mp3s are imported as AudioStreamMP3 (.mp3str).
                if (GD.Load<AudioStream>(path) is null)
                {
                    diagnosticSummary = $"Packed Nordic music track '{path}' failed to load as AudioStream.";
                    return false;
                }

                totalBytes += 1_000_000;
            }
            else
            {
                diagnosticSummary = $"Missing Nordic music track '{path}'.";
                return false;
            }
        }

        diagnosticSummary = $"{paths.Length}/{paths.Length} Nordic MP3 tracks verified ({totalBytes / (1024.0 * 1024.0):F2} MB total)";
        return true;
    }

    private AudioStreamPlayer? CreateLoopingMusicPlayer(string nodeName, string resPath)
    {
        AudioStream? stream = LoadLoopingMp3Stream(resPath);
        if (stream is null)
        {
            return null;
        }

        var player = new AudioStreamPlayer
        {
            Name = nodeName,
            Stream = stream,
            Bus = "Master",
            ProcessMode = ProcessModeEnum.Always
        };
        AddChild(player);
        return player;
    }

    private static AudioStream? LoadLoopingMp3Stream(string resPath)
    {
        if (FileAccess.FileExists(resPath))
        {
            try
            {
                byte[] bytes = FileAccess.GetFileAsBytes(resPath);
                if (bytes.Length > 128)
                {
                    return new AudioStreamMP3 { Data = bytes, Loop = true };
                }
            }
            catch
            {
                // Fall back to ResourceLoader below
            }
        }

        if (ResourceLoader.Exists(resPath))
        {
            AudioStream? loaded = GD.Load<AudioStream>(resPath);
            if (loaded is AudioStreamMP3 mp3)
            {
                mp3.Loop = true;
            }
            return loaded;
        }
        return null;
    }

    private static string EnsureStudioBusConfigured()
    {
        int existing = AudioServer.GetBusIndex(StudioSfxBusName);
        if (existing >= 0)
        {
            return StudioSfxBusName;
        }

        int idx = AudioServer.BusCount;
        AudioServer.AddBus(idx);
        AudioServer.SetBusName(idx, StudioSfxBusName);
        AudioServer.SetBusSend(idx, "Master");

        // 1. Gentle analog low-pass warmth filter removing harsh digital Nyquist fizz
        var warmthFilter = new AudioEffectLowPassFilter
        {
            CutoffHz = 11800f,
            Resonance = 0.42f
        };
        AudioServer.AddBusEffect(idx, warmthFilter);

        // 2. Subtle Nordic timber-hall / open-fell acoustic reverb so SFX never sound dry or 8-bit
        var reverb = new AudioEffectReverb
        {
            RoomSize = 0.28f,
            Damping = 0.66f,
            Spread = 0.82f,
            PredelayMsec = 18f,
            PredelayFeedback = 0.18f,
            Dry = 0.90f,
            Wet = 0.16f
        };
        AudioServer.AddBusEffect(idx, reverb);

        return StudioSfxBusName;
    }

    /// <summary>
    /// Maps player world position, town radius, Challenge Rift state, and active boss encounter to the regional BGM track.
    /// </summary>
    public static NordicBgmTrack ResolveWorldBgmTrack(Vector3 worldPos, bool inTown, bool inBoss, bool inRift, string subZoneName)
    {
        if (inBoss)
        {
            return NordicBgmTrack.Boss;
        }
        if (inRift)
        {
            return NordicBgmTrack.ChallengeRift;
        }
        if (inTown)
        {
            return NordicBgmTrack.Town;
        }
        if (subZoneName.Contains("Routamuuri", StringComparison.OrdinalIgnoreCase)
            || subZoneName.Contains("Northern Snow Tundra", StringComparison.OrdinalIgnoreCase)
            || worldPos.Z <= -545f)
        {
            return NordicBgmTrack.RoutamuuriTundra;
        }
        if (subZoneName.Contains("Mustaneva", StringComparison.OrdinalIgnoreCase)
            || subZoneName.Contains("Seita", StringComparison.OrdinalIgnoreCase)
            || worldPos.Z <= -355f)
        {
            return NordicBgmTrack.MustanevaMire;
        }
        if (subZoneName.Contains("Frozen Tarn", StringComparison.OrdinalIgnoreCase)
            || subZoneName.Contains("Bear Woods", StringComparison.OrdinalIgnoreCase))
        {
            return NordicBgmTrack.FrozenTarn;
        }
        if (subZoneName.Contains("Kainuu", StringComparison.OrdinalIgnoreCase)
            || subZoneName.Contains("Stronghold", StringComparison.OrdinalIgnoreCase)
            || subZoneName.Contains("Camp", StringComparison.OrdinalIgnoreCase)
            || worldPos.Z <= -175f)
        {
            return NordicBgmTrack.KainuuFells;
        }

        return NordicBgmTrack.Wilds;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_audioAvailable || _townHearthPlayer is null || _arcticWindPlayer is null)
        {
            return;
        }

        float dt = Mathf.Min(0.1f, (float)delta);
        bool inActiveWorld = GameSession.Instance?.ActiveCharacter is not null
            && PlayerController3D.Instance is { } player
            && IsInstanceValid(player)
            && _masterVolume > 0.01f;

        LaplandWorldBuilder? world = LaplandWorldBuilder.Instance;
        bool inRift = ChallengeDungeonService.IsPlayerInsideDungeon;
        Vector3 playerPos = inActiveWorld ? PlayerController3D.Instance!.GlobalPosition : Vector3.Zero;
        bool inTown = inActiveWorld
            && !inRift
            && world is not null
            && world.IsPlayerInRovakylaTown(playerPos, 30f);

        float targetTown = (inActiveWorld && inTown) ? 1.0f : 0.0f;
        float targetWind = (inActiveWorld && !inTown) ? 1.0f : 0.0f;

        _townAmbienceBlend = Mathf.MoveToward(_townAmbienceBlend, targetTown, dt * 0.65f);
        _windAmbienceBlend = Mathf.MoveToward(_windAmbienceBlend, targetWind, dt * 0.65f);

        ApplyLoopVolume(_townHearthPlayer, _townAmbienceBlend * _masterVolume * _sfxVolume * 0.17f);
        ApplyLoopVolume(_arcticWindPlayer, _windAmbienceBlend * _masterVolume * _sfxVolume * 0.15f);

        bool inBoss = !IsStoryMusicActive
            && inActiveWorld
            && !string.IsNullOrEmpty(GameSession.Instance?.CurrentBossName);
        string subZone = (inActiveWorld && world is not null) ? world.GetSubZoneLabelAt(playerPos) : string.Empty;
        NordicBgmTrack targetTrack = (!IsStoryMusicActive && inActiveWorld)
            ? ResolveWorldBgmTrack(playerPos, inTown, inBoss, inRift, subZone)
            : NordicBgmTrack.None;
        ActiveBgmTrack = targetTrack;

        foreach ((NordicBgmTrack track, _, _, float maxGain) in BgmTrackSpecs)
        {
            float current = _bgmBlends.GetValueOrDefault(track, 0f);
            float target = track == targetTrack ? 1.0f : 0.0f;
            float next = Mathf.MoveToward(current, target, dt * 0.45f);
            _bgmBlends[track] = next;
            if (_bgmPlayers.TryGetValue(track, out AudioStreamPlayer? trackPlayer))
            {
                ApplyLoopVolume(trackPlayer, next * _masterVolume * _musicVolume * maxGain);
            }
        }
    }

    private static void ApplyLoopVolume(AudioStreamPlayer? loopPlayer, float linearGain)
    {
        if (loopPlayer is null)
        {
            return;
        }
        if (linearGain <= 0.002f)
        {
            if (loopPlayer.Playing)
            {
                loopPlayer.Stop();
            }
            return;
        }

        loopPlayer.VolumeDb = Mathf.LinearToDb(Mathf.Clamp(linearGain, 0.002f, 0.5f));
        if (!loopPlayer.Playing)
        {
            loopPlayer.Play();
        }
    }

    /// <summary>
    /// Plays a 44.1 kHz stereo Nordic sound cue with organic pitch variation.
    /// </summary>
    public static void Play(NordicSfxKind kind, float volumeScale = 1.0f, float pitchJitter = 0.05f)
    {
        NordicAudioService? svc = Instance;
        if (svc is null || !svc._audioAvailable || svc._masterVolume <= 0.01f || svc._sfxVolume <= 0.01f)
        {
            return;
        }

        AudioStream? stream = null;
        if (svc._clipVariations.TryGetValue(kind, out List<AudioStream>? variants) && variants.Count > 0)
        {
            stream = variants[Random.Shared.Next(variants.Count)];
        }
        else if (svc._clips.TryGetValue(kind, out AudioStream? single))
        {
            stream = single;
        }

        if (stream is null)
        {
            return;
        }

        ulong nowMsec = Time.GetTicksMsec();
        ulong minGapMsec = kind is NordicSfxKind.WarHornAmbush
            or NordicSfxKind.LevelUpHorn
            or NordicSfxKind.WaystoneTeleport
            or NordicSfxKind.FrostWind
            ? 260UL
            : kind is NordicSfxKind.SpectralWail ? 220UL
            : kind is NordicSfxKind.MeleeHitPunch ? 135UL
            : kind is NordicSfxKind.MeleeSwing ? 130UL
            : 75UL;
        if (svc._lastPlayMsec.TryGetValue(kind, out ulong lastMsec) && nowMsec >= lastMsec && (nowMsec - lastMsec) < minGapMsec)
        {
            return;
        }
        svc._lastPlayMsec[kind] = nowMsec;

        AudioStreamPlayer channel = svc._players[svc._nextPlayerIdx];
        svc._nextPlayerIdx = (svc._nextPlayerIdx + 1) % svc._players.Count;

        float kindGain = kind switch
        {
            NordicSfxKind.ForgeAnvilClang => 0.30f,
            NordicSfxKind.LevelUpHorn => 0.52f,
            NordicSfxKind.ForgeSalvageCrunch => 0.72f,
            NordicSfxKind.MeleeHitPunch => 0.86f,
            _ => 1.0f
        };
        float linear = Mathf.Clamp(svc._masterVolume * svc._sfxVolume * volumeScale * kindGain * 0.72f, 0.001f, 1.0f);
        channel.Stream = stream;
        channel.VolumeDb = Mathf.LinearToDb(linear);
        channel.PitchScale = 1.0f + ((Random.Shared.NextSingle() * 2f - 1f) * pitchJitter);
        channel.Play();
    }

    private void SynthesizeAllClips()
    {
        var rng = new Random(1849);

        // 1. Melee Swing: Warm resonant leather/steel air-displacement whoosh (swept 2-pole lowpass noise + low chest thump)
        {
            float lp1 = 0f, lp2 = 0f;
            _clips[NordicSfxKind.MeleeSwing] = BuildStereoClip(0.24f, t =>
            {
                float env = MathF.Sin(MathF.Min(1f, t / 0.24f) * MathF.PI);
                env *= env;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                float cutoff = 0.04f + 0.14f * MathF.Sin(MathF.Min(1f, t / 0.20f) * MathF.PI);
                lp1 += cutoff * (raw - lp1);
                lp2 += cutoff * (lp1 - lp2);
                float body = MathF.Sin(t * MathF.Tau * (135f - t * 220f)) * MathF.Exp(-t * 14f) * 0.45f;
                float edge = MathF.Sin(t * MathF.Tau * 640f) * MathF.Exp(-t * 28f) * 0.08f;
                return (lp2 * 1.65f + body + edge) * env * 0.78f;
            }, stereoHaasMs: 4.5f);
        }

        // 1b. Melee Hit Punch fallback: warm lowpass-noise body thump (no metallic partials)
        {
            float thumpLp = 0f;
            _clips[NordicSfxKind.MeleeHitPunch] = BuildStereoClip(0.16f, t =>
            {
                float raw = (float)rng.NextDouble() * 2f - 1f;
                thumpLp += 0.12f * (raw - thumpLp);
                float body = MathF.Sin(t * MathF.Tau * (45f + (50f * MathF.Exp(-t * 40f)))) * MathF.Exp(-t * 26f) * 0.85f;
                float snap = thumpLp * MathF.Exp(-t * 60f) * 1.4f;
                return MathF.Tanh((body + snap) * 1.2f) * 0.78f;
            }, stereoHaasMs: 3.5f);
        }

        // 2. Heavy Slam (Hammer of the Ancients): Deep tectonic sub-impact + boulder crunch + forged-iron resonance
        {
            float rumbleLp = 0f, gritLp = 0f;
            _clips[NordicSfxKind.HeavySlam] = BuildStereoClip(0.52f, t =>
            {
                float raw = (float)rng.NextDouble() * 2f - 1f;
                rumbleLp = rumbleLp * 0.965f + raw * 0.035f;
                gritLp = gritLp * 0.84f + raw * 0.16f;

                float impactPitch = 42f + 78f * MathF.Exp(-t * 18f);
                float sub = MathF.Sin(t * MathF.Tau * impactPitch) * MathF.Exp(-t * 6.8f);
                float punch = MathF.Sin(t * MathF.Tau * (impactPitch * 2.0f)) * MathF.Exp(-t * 15f) * 0.45f;
                float stoneCrack = gritLp * MathF.Exp(-t * 20f) * 0.85f;
                float earthTail = rumbleLp * MathF.Exp(-t * 5.2f) * 1.35f;
                return MathF.Tanh((sub * 0.95f + punch + stoneCrack + earthTail) * 1.35f) * 0.82f;
            }, stereoHaasMs: 7.0f);
        }

        // 3. Lightning Bolt Crack (Spark Bolt): Broadband dielectric whip-snap + stereo plasma crackle + air thump
        {
            float snapLp = 0f, lowLp = 0f;
            _clips[NordicSfxKind.ArcaneZap] = BuildStereoClip(0.36f, t =>
            {
                float raw = (float)rng.NextDouble() * 2f - 1f;
                snapLp = snapLp * 0.70f + raw * 0.30f;
                lowLp = lowLp * 0.96f + raw * 0.04f;
                float crack = (raw - snapLp) * MathF.Exp(-t * 48f) * 1.15f;
                float sputter = (raw - snapLp) * (t > 0.01f && ((int)(t * 140) % 3 == 0) ? 0.55f : 0.14f) * MathF.Exp(-t * 16f);
                float thump = lowLp * (1f - MathF.Exp(-t * 160f)) * MathF.Exp(-t * 9.5f) * 1.95f;
                return MathF.Tanh((crack + sputter + thump) * 1.30f) * 0.72f;
            }, stereoHaasMs: 6.5f);
        }

        // 3b. Heavy Thunder Strike fallback
        {
            float rumbleLp = 0f, crackLp = 0f;
            _clips[NordicSfxKind.ThunderStrike] = BuildStereoClip(0.95f, t =>
            {
                float raw = (float)rng.NextDouble() * 2f - 1f;
                crackLp = crackLp * 0.72f + raw * 0.28f;
                rumbleLp = rumbleLp * 0.972f + raw * 0.028f;
                float whip = (raw - crackLp) * (MathF.Exp(-t * 36f) + (t > 0.04f ? MathF.Exp(-(t - 0.04f) * 28f) * 0.7f : 0f));
                float roll = rumbleLp * (1f - MathF.Exp(-t * 90f)) * MathF.Exp(-t * 3.4f) * 2.4f;
                return MathF.Tanh((whip * 0.9f + roll) * 1.25f) * 0.78f;
            }, stereoHaasMs: 11.0f);
        }

        // 3c. Fire Explosion fallback
        {
            float roarLp = 0f, subLp = 0f;
            _clips[NordicSfxKind.FireExplosion] = BuildStereoClip(0.68f, t =>
            {
                float raw = (float)rng.NextDouble() * 2f - 1f;
                roarLp = roarLp * 0.88f + raw * 0.12f;
                subLp = subLp * 0.975f + raw * 0.025f;
                float blast = subLp * (1f - MathF.Exp(-t * 85f)) * MathF.Exp(-t * 4.5f) * 2.2f;
                float flame = roarLp * (1f - MathF.Exp(-t * 32f)) * MathF.Exp(-t * 3.8f) * 1.1f;
                return MathF.Tanh((blast + flame) * 1.3f) * 0.76f;
            }, stereoHaasMs: 8.5f);
        }

        // 3d. Frost Shatter fallback
        {
            float gustLp = 0f;
            _clips[NordicSfxKind.FrostShatter] = BuildStereoClip(0.48f, t =>
            {
                float raw = (float)rng.NextDouble() * 2f - 1f;
                gustLp = gustLp * 0.84f + raw * 0.16f;
                float crisp = (raw - gustLp) * MathF.Exp(-t * 28f) * 0.95f;
                float shard = (MathF.Sin(t * MathF.Tau * 2460f) * 0.25f + MathF.Sin(t * MathF.Tau * 3680f) * 0.20f) * MathF.Exp(-t * 34f);
                return MathF.Tanh((crisp + shard + gustLp * MathF.Exp(-t * 5.2f) * 0.8f) * 1.2f) * 0.70f;
            }, stereoHaasMs: 7.0f);
        }

        // 4. Frost Wind (Blizzard / Frost Barrier / Story Transition): Soft arctic gust + subtle crystal shimmer
        {
            float w1 = 0f, w2 = 0f;
            _clips[NordicSfxKind.FrostWind] = BuildStereoClip(0.40f, t =>
            {
                float env = MathF.Sin(MathF.Min(1f, t / 0.40f) * MathF.PI);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                w1 += 0.055f * (raw - w1);
                w2 += 0.055f * (w1 - w2);
                float crystal =
                    (MathF.Sin(t * MathF.Tau * 523.25f) * 0.09f +
                     MathF.Sin(t * MathF.Tau * 783.99f) * 0.06f) * MathF.Exp(-t * 6.5f);
                return (w2 * 1.15f * env + crystal) * 0.38f;
            }, stereoHaasMs: 9.0f);
        }

        // 5. Blacksmith Forge Anvil Clang: Real modal forged-iron anvil strike + hammer wood-haft thud + steam hiss
        {
            float hissLp = 0f;
            _clips[NordicSfxKind.ForgeAnvilClang] = BuildStereoClip(0.62f, t =>
            {
                float raw = (float)rng.NextDouble() * 2f - 1f;
                hissLp = hissLp * 0.85f + raw * 0.15f;
                float hammerThud = MathF.Sin(t * MathF.Tau * (165f * MathF.Exp(-t * 18f) + 65f)) * MathF.Exp(-t * 22f) * 0.60f;
                float strikeClick = (raw - hissLp) * MathF.Exp(-t * 85f) * 0.55f;
                // Authentic cast-steel anvil modal overtone ratios (1 : 1.51 : 2.37 : 3.14) with faster high-partial damping
                float modalAnvil =
                    MathF.Sin(t * MathF.Tau * 832f) * MathF.Exp(-t * 5.8f) * 0.42f +
                    MathF.Sin(t * MathF.Tau * 1256f) * MathF.Exp(-t * 7.5f) * 0.30f +
                    MathF.Sin(t * MathF.Tau * 1972f) * MathF.Exp(-t * 10.5f) * 0.18f +
                    MathF.Sin(t * MathF.Tau * 2612f) * MathF.Exp(-t * 15.0f) * 0.10f;
                return MathF.Tanh((hammerThud + strikeClick + modalAnvil) * 1.25f) * 0.76f;
            }, stereoHaasMs: 6.0f);
        }

        // 6. Dismantle / Salvage Crunch: Two-stage leather/timber tear + iron buckle clatter
        {
            float lp = 0f;
            _clips[NordicSfxKind.ForgeSalvageCrunch] = BuildStereoClip(0.38f, t =>
            {
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp = lp * 0.88f + raw * 0.12f;
                float hit1 = MathF.Exp(-t * 18f);
                float hit2 = t >= 0.11f ? MathF.Exp(-(t - 0.11f) * 16f) * 0.85f : 0f;
                float woodSnap = MathF.Sin(t * MathF.Tau * 185f) * hit1 * 0.5f + MathF.Sin(t * MathF.Tau * 142f) * hit2 * 0.48f;
                float metalClink = MathF.Sin(t * MathF.Tau * 1140f) * hit2 * 0.22f;
                return (lp * (hit1 + hit2) * 1.2f + woodSnap + metalClink) * 0.72f;
            }, stereoHaasMs: 5.0f);
        }

        // 7. Korvatunturi Reindeer Sleigh-Bells: Warm cast-bronze harness bells + soft leather strap rustle
        {
            float strapLp = 0f;
            _clips[NordicSfxKind.ReindeerSleighBells] = BuildStereoClip(0.56f, t =>
            {
                float raw = (float)rng.NextDouble() * 2f - 1f;
                strapLp = strapLp * 0.90f + raw * 0.10f;
                float p1 = MathF.Exp(-t * 12f);
                float p2 = t >= 0.12f ? MathF.Exp(-(t - 0.12f) * 12f) * 0.88f : 0f;
                float p3 = t >= 0.24f ? MathF.Exp(-(t - 0.24f) * 9.5f) * 0.96f : 0f;

                // Warm bronze bell partials (root + minor third + fifth + octave)
                float b1 = (MathF.Sin(t * MathF.Tau * 1318.5f) * 0.42f + MathF.Sin(t * MathF.Tau * 1975.5f) * 0.24f + MathF.Sin(t * MathF.Tau * 2637f) * 0.14f) * p1;
                float b2 = (MathF.Sin(t * MathF.Tau * 1480.0f) * 0.40f + MathF.Sin(t * MathF.Tau * 2217.5f) * 0.22f + MathF.Sin(t * MathF.Tau * 2960f) * 0.12f) * p2;
                float b3 = (MathF.Sin(t * MathF.Tau * 1760.0f) * 0.42f + MathF.Sin(t * MathF.Tau * 2637.0f) * 0.24f + MathF.Sin(t * MathF.Tau * 3520f) * 0.12f) * p3;
                float leather = strapLp * (p1 + p2 + p3) * 0.18f;
                return (b1 + b2 + b3 + leather) * 0.62f;
            }, stereoHaasMs: 6.5f);
        }

        // 8. Gold Coin Chime: Real multi-coin pouch clink (3 staggered silver/gold coin modal strikes + soft suede pouch thud)
        {
            float suedeLp = 0f;
            _clips[NordicSfxKind.GoldCoinChime] = BuildStereoClip(0.32f, t =>
            {
                float raw = (float)rng.NextDouble() * 2f - 1f;
                suedeLp = suedeLp * 0.92f + raw * 0.08f;
                float pouch = suedeLp * MathF.Exp(-t * 20f) * 0.55f;

                float c1 = t >= 0.00f ? (MathF.Sin(t * MathF.Tau * 2349f) * 0.34f + MathF.Sin(t * MathF.Tau * 3680f) * 0.18f) * MathF.Exp(-t * 22f) : 0f;
                float c2 = t >= 0.045f ? (MathF.Sin((t - 0.045f) * MathF.Tau * 2793f) * 0.32f + MathF.Sin((t - 0.045f) * MathF.Tau * 4320f) * 0.16f) * MathF.Exp(-(t - 0.045f) * 20f) : 0f;
                float c3 = t >= 0.095f ? (MathF.Sin((t - 0.095f) * MathF.Tau * 3136f) * 0.28f + MathF.Sin((t - 0.095f) * MathF.Tau * 4890f) * 0.14f) * MathF.Exp(-(t - 0.095f) * 18f) : 0f;
                return (pouch + c1 + c2 + c3) * 0.68f;
            }, stereoHaasMs: 4.0f);
        }

        // 9. Equipment Loot Pickup: Pluck of a Finnish Kantele bronze string chord (D4 + A4 + F#5)
        _clips[NordicSfxKind.LootDropPing] = BuildStereoClip(0.44f, t =>
        {
            float n1 = KantelePluck(t, 293.66f, 6.5f) * 0.44f;
            float n2 = t >= 0.03f ? KantelePluck(t - 0.03f, 440.00f, 6.8f) * 0.38f : 0f;
            float n3 = t >= 0.06f ? KantelePluck(t - 0.06f, 587.33f, 7.2f) * 0.30f : 0f;
            return (n1 + n2 + n3) * 0.72f;
        }, stereoHaasMs: 6.5f);

        // 10. Healing Potion Gulp: Cork pop + liquid swallow + warm herbal vital shimmer
        {
            float liqLp = 0f;
            _clips[NordicSfxKind.PotionGulp] = BuildStereoClip(0.36f, t =>
            {
                float raw = (float)rng.NextDouble() * 2f - 1f;
                liqLp = liqLp * 0.90f + raw * 0.10f;
                float cork = MathF.Sin(t * MathF.Tau * (420f + t * 1800f)) * MathF.Exp(-t * 55f) * 0.45f;
                float gulp = t >= 0.06f
                    ? MathF.Sin((t - 0.06f) * MathF.Tau * (210f + MathF.Sin((t - 0.06f) * 34f) * 45f)) * MathF.Exp(-(t - 0.06f) * 10f) * 0.50f
                    : 0f;
                float healChord = t >= 0.10f
                    ? (MathF.Sin(t * MathF.Tau * 523.25f) * 0.24f + MathF.Sin(t * MathF.Tau * 659.25f) * 0.20f) * MathF.Exp(-(t - 0.10f) * 7.5f)
                    : 0f;
                return (cork + gulp + liqLp * MathF.Exp(-t * 14f) * 0.25f + healChord) * 0.72f;
            }, stereoHaasMs: 5.0f);
        }

        // 11. Level-Up / Quest Complete Nordic Lur Brass Horn (Warm gentle brass swell)
        _clips[NordicSfxKind.LevelUpHorn] = BuildStereoClip(0.72f, t =>
        {
            float attack = SmoothRamp(t, 0.12f);
            float decay = MathF.Exp(-MathF.Max(0f, t - 0.18f) * 3.4f);
            float vibrato = 1.0f + 0.0045f * MathF.Sin(t * MathF.Tau * 5.2f) * SmoothRamp(t, 0.25f);
            float d3 = BrassNote(t, 146.83f * vibrato) * 0.42f;
            float a3 = BrassNote(t, 220.00f * vibrato) * 0.34f;
            float d4 = BrassNote(t, 293.66f * vibrato) * 0.30f;
            float f4 = t >= 0.08f ? BrassNote(t - 0.08f, 369.99f * vibrato) * 0.22f : 0f;
            return MathF.Tanh((d3 + a3 + d4 + f4) * 0.90f) * attack * decay * 0.46f;
        }, stereoHaasMs: 10.0f);

        // 12. Waystone Portal / Signpost Travel: Subtle low stone-rune resonance
        {
            float airLp = 0f;
            _clips[NordicSfxKind.WaystoneTeleport] = BuildStereoClip(0.46f, t =>
            {
                float env = MathF.Sin(MathF.Min(1f, t / 0.46f) * MathF.PI);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                airLp = airLp * 0.94f + raw * 0.06f;
                float sweep = 1.0f + t * 0.16f;
                float hum =
                    MathF.Sin(t * MathF.Tau * 110f * sweep) * 0.28f +
                    MathF.Sin(t * MathF.Tau * 220f * sweep) * 0.18f +
                    MathF.Sin(t * MathF.Tau * 329.63f * sweep) * 0.10f;
                return (hum + airLp * 0.45f) * env * 0.34f;
            }, stereoHaasMs: 11.0f);
        }

        // 13. Cursed Cairn / Viking War-Horn Ambush Blast: Warm distant Norse horn cue
        _clips[NordicSfxKind.WarHornAmbush] = BuildStereoClip(0.68f, t =>
        {
            float attack = SmoothRamp(t, 0.14f);
            float decay = MathF.Exp(-MathF.Max(0f, t - 0.24f) * 3.4f);
            float vib = 1.0f + 0.005f * MathF.Sin(t * MathF.Tau * 4.4f);
            float low = BrassNote(t, 55.0f * vib) * 0.44f;
            float fifth = BrassNote(t, 82.41f * vib) * 0.30f;
            float oct = BrassNote(t, 110.0f * vib) * 0.24f;
            return MathF.Tanh((low + fifth + oct) * 0.85f) * attack * decay * 0.38f;
        }, stereoHaasMs: 12.0f);

        // Override core combat, forge & horn cues with studio-rendered 44.1 kHz stereo WAVs when present!
        LoadStudioSfxOverrides();
    }

    private void LoadStudioSfxOverrides()
    {
        (NordicSfxKind kind, string file)[] studioFiles =
        {
            (NordicSfxKind.MeleeSwing, "sfx_melee_swing.wav"),
            (NordicSfxKind.HeavySlam, "sfx_heavy_slam.wav"),
            (NordicSfxKind.ArcaneZap, "sfx_arcane_zap.wav"),
            (NordicSfxKind.ThunderStrike, "sfx_thunder_strike.wav"),
            (NordicSfxKind.FireExplosion, "sfx_fire_explosion.wav"),
            (NordicSfxKind.FrostShatter, "sfx_frost_shatter.wav"),
            (NordicSfxKind.FrostWind, "sfx_frost_wind.wav"),
            (NordicSfxKind.ForgeAnvilClang, "sfx_forge_anvil.wav"),
            (NordicSfxKind.WarHornAmbush, "sfx_war_horn.wav"),
            (NordicSfxKind.LevelUpHorn, "sfx_level_up_horn.wav"),
            (NordicSfxKind.PotionGulp, "sfx_potion_gulp.wav"),
            (NordicSfxKind.FrostCast, "sfx_frost_cast.wav"),
            (NordicSfxKind.SpectralWail, "sfx_spectral_wail.wav"),
            (NordicSfxKind.MeleeHitPunch, "sfx_melee_hit.wav")
        };

        foreach ((NordicSfxKind kind, string file) in studioFiles)
        {
            string resPath = $"res://Assets/Audio/Sfx/{file}";
            if (TryLoadStudioSfxWav(resPath) is { } stream)
            {
                _clips[kind] = stream;
                if (!_clipVariations.TryGetValue(kind, out List<AudioStream>? list))
                {
                    list = new List<AudioStream>();
                    _clipVariations[kind] = list;
                }
                list.Add(stream);
            }
        }

        (NordicSfxKind kind, string file)[] extraVariants =
        {
            (NordicSfxKind.FrostWind, "sfx_frost_wind_2.wav"),
            (NordicSfxKind.HeavySlam, "sfx_heavy_slam_2.wav"),
            (NordicSfxKind.MeleeSwing, "sfx_melee_swing_2.wav"),
            (NordicSfxKind.FrostCast, "sfx_frost_cast_2.wav"),
            (NordicSfxKind.FrostShatter, "sfx_frost_shatter_2.wav"),
            (NordicSfxKind.MeleeHitPunch, "sfx_melee_hit_2.wav")
        };
        foreach ((NordicSfxKind vKind, string vFile) in extraVariants)
        {
            if (TryLoadStudioSfxWav($"res://Assets/Audio/Sfx/{vFile}") is { } variantStream)
            {
                if (!_clipVariations.TryGetValue(vKind, out List<AudioStream>? vList))
                {
                    vList = new List<AudioStream>();
                    _clipVariations[vKind] = vList;
                }
                vList.Add(variantStream);
            }
        }

        string[] extraZapFiles = { "sfx_lightning_crack_2.wav", "sfx_lightning_crack_3.wav" };
        foreach (string extraZap in extraZapFiles)
        {
            if (TryLoadStudioSfxWav($"res://Assets/Audio/Sfx/{extraZap}") is { } zapVariant)
            {
                if (!_clipVariations.TryGetValue(NordicSfxKind.ArcaneZap, out List<AudioStream>? zapList))
                {
                    zapList = new List<AudioStream>();
                    _clipVariations[NordicSfxKind.ArcaneZap] = zapList;
                }
                zapList.Add(zapVariant);
            }
        }
    }

    private static AudioStream? TryLoadStudioSfxWav(string resPath)
    {
        if (FileAccess.FileExists(resPath))
        {
            try
            {
                byte[] bytes = FileAccess.GetFileAsBytes(resPath);
                if (bytes.Length > 44)
                {
                    return AudioStreamWav.LoadFromBuffer(bytes);
                }
            }
            catch
            {
                // Fall back to ResourceLoader below
            }
        }

        return ResourceLoader.Exists(resPath) ? GD.Load<AudioStream>(resPath) : null;
    }

    private static float SmoothRamp(float t, float riseSeconds)
    {
        float x = Mathf.Clamp(t / MathF.Max(0.001f, riseSeconds), 0f, 1f);
        return x * x * (3f - 2f * x);
    }

    private static float BrassNote(float t, float freq)
    {
        // Warm natural brass harmonic series (roll-off 1/n^1.35 so upper harmonics glow without buzzing)
        float w = t * MathF.Tau * freq;
        return MathF.Sin(w) * 0.50f
             + MathF.Sin(w * 2f) * 0.32f
             + MathF.Sin(w * 3f) * 0.21f
             + MathF.Sin(w * 4f) * 0.13f
             + MathF.Sin(w * 5f) * 0.07f;
    }

    private static float KantelePluck(float t, float freq, float decayRate)
    {
        float w = t * MathF.Tau * freq;
        float e1 = MathF.Exp(-t * decayRate);
        float e2 = MathF.Exp(-t * decayRate * 1.7f);
        float e3 = MathF.Exp(-t * decayRate * 2.8f);
        return MathF.Sin(w) * e1 * 0.58f
             + MathF.Sin(w * 2f) * e2 * 0.28f
             + MathF.Sin(w * 3f) * e3 * 0.14f;
    }

    private void SynthesizeAmbientSoundscapes()
    {
        var rng = new Random(9042);

        // Seamless 5.0s 44.1 kHz Stereo Rovakylä Hearth & Forge Warmth loop
        float hearthState = 0f, crackleLp = 0f;
        AudioStreamWav hearthStream = BuildStereoLoopingClip(5.0f, t =>
        {
            float raw = (float)rng.NextDouble() * 2f - 1f;
            hearthState = hearthState * 0.965f + raw * 0.035f;
            crackleLp = crackleLp * 0.78f + raw * 0.22f;
            float swell = 0.76f + 0.24f * MathF.Sin(t * MathF.Tau * 0.4f);
            float pop = raw > 0.993f ? crackleLp * 0.42f : 0f;
            return (hearthState * 0.85f * swell) + pop;
        }, stereoHaasMs: 8.0f);

        // Seamless 5.0s 44.1 kHz Stereo Lapland Arctic Fell-Wind loop
        float windState1 = 0f, windState2 = 0f;
        AudioStreamWav windStream = BuildStereoLoopingClip(5.0f, t =>
        {
            float raw = (float)rng.NextDouble() * 2f - 1f;
            windState1 = windState1 * 0.94f + raw * 0.06f;
            windState2 = windState2 * 0.975f + windState1 * 0.025f;
            float gust = 0.64f + 0.36f * MathF.Sin(t * MathF.Tau * 0.2f);
            return windState2 * 1.15f * gust;
        }, stereoHaasMs: 14.0f);

        _townHearthPlayer = new AudioStreamPlayer
        {
            Name = "TownHearthAmbience",
            Stream = hearthStream,
            Bus = StudioSfxBusName,
            ProcessMode = ProcessModeEnum.Always
        };
        AddChild(_townHearthPlayer);

        _arcticWindPlayer = new AudioStreamPlayer
        {
            Name = "ArcticWindAmbience",
            Stream = windStream,
            Bus = StudioSfxBusName,
            ProcessMode = ProcessModeEnum.Always
        };
        AddChild(_arcticWindPlayer);
    }

    private static AudioStreamWav BuildStereoLoopingClip(float durationSeconds, Func<float, float> sampleFunc, float stereoHaasMs)
    {
        int sampleCount = Math.Max(512, (int)(durationSeconds * SampleRate));
        float[] mono = new float[sampleCount];
        int fadeSamples = Math.Min(sampleCount / 8, (int)(0.18f * SampleRate));

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)SampleRate;
            float env = 1.0f;
            if (i < fadeSamples)
            {
                env = i / (float)fadeSamples;
            }
            else if (i >= sampleCount - fadeSamples)
            {
                env = (sampleCount - 1 - i) / (float)fadeSamples;
            }

            mono[i] = Mathf.Clamp(sampleFunc(t) * env, -0.95f, 0.95f);
        }

        byte[] pcm = EncodeStereoWithHaasAndWarmth(mono, stereoHaasMs, wrapLoop: true);
        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = SampleRate,
            Stereo = true,
            LoopMode = AudioStreamWav.LoopModeEnum.Forward,
            LoopBegin = 0,
            LoopEnd = sampleCount - 1,
            Data = pcm
        };
    }

    private static AudioStreamWav BuildStereoClip(float durationSeconds, Func<float, float> sampleFunc, float stereoHaasMs)
    {
        int sampleCount = Math.Max(128, (int)(durationSeconds * SampleRate));
        float[] mono = new float[sampleCount];
        int tailFade = Math.Min(sampleCount / 6, (int)(0.015f * SampleRate));

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)SampleRate;
            float fade = i >= sampleCount - tailFade ? (sampleCount - 1 - i) / (float)Math.Max(1, tailFade) : 1.0f;
            mono[i] = Mathf.Clamp(sampleFunc(t) * fade, -0.98f, 0.98f);
        }

        byte[] pcm = EncodeStereoWithHaasAndWarmth(mono, stereoHaasMs, wrapLoop: false);
        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = SampleRate,
            Stereo = true,
            Data = pcm
        };
    }

    private static byte[] EncodeStereoWithHaasAndWarmth(float[] mono, float stereoHaasMs, bool wrapLoop)
    {
        int count = mono.Length;
        int haasOffset = Math.Clamp((int)(stereoHaasMs * 0.001f * SampleRate), 1, 1024);
        int tap1 = Math.Clamp((int)(0.023f * SampleRate), 1, count - 1);
        int tap2 = Math.Clamp((int)(0.041f * SampleRate), 1, count - 1);

        byte[] pcm = new byte[count * 4]; // 16-bit Stereo = 4 bytes per frame (L16, R16)
        for (int i = 0; i < count; i++)
        {
            float dry = mono[i];
            float rHaas = ReadDelayed(mono, i - haasOffset, wrapLoop);
            float earlyL = ReadDelayed(mono, i - tap1, wrapLoop) * 0.14f;
            float earlyR = ReadDelayed(mono, i - tap2, wrapLoop) * 0.14f;

            float left = Mathf.Clamp(dry * 0.90f + earlyL, -0.98f, 0.98f);
            float right = Mathf.Clamp((dry * 0.55f + rHaas * 0.35f) + earlyR, -0.98f, 0.98f);

            short sL = (short)MathF.Round(left * 32760f);
            short sR = (short)MathF.Round(right * 32760f);

            int o = i * 4;
            pcm[o] = (byte)(sL & 0xFF);
            pcm[o + 1] = (byte)((sL >> 8) & 0xFF);
            pcm[o + 2] = (byte)(sR & 0xFF);
            pcm[o + 3] = (byte)((sR >> 8) & 0xFF);
        }

        return pcm;
    }

    private static float ReadDelayed(float[] buf, int idx, bool wrap)
    {
        if (idx >= 0 && idx < buf.Length)
        {
            return buf[idx];
        }

        if (wrap && buf.Length > 0)
        {
            int m = ((idx % buf.Length) + buf.Length) % buf.Length;
            return buf[m];
        }

        return 0f;
    }
}
