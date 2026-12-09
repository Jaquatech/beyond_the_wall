using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.Gameplay.Player;

/// <summary>
/// Attack gesture archetypes played through Quaternius Universal Animation Library's real keyframed clips.
/// </summary>
public enum HeroMocapAction
{
    None = 0,
    BasicSwing = 1,
    HeavySlam = 2,
    SpellCast = 3,
    Warcry = 4,
    DodgeRoll = 5,
    DodgeRollSide = 6,
    SitOnThrone = 7
}

/// <summary>
/// Loads Quaternius's CC0 <c>AnimationLibrary_Godot_Standard.gltf</c> (46 native humanoid mocap clips),
/// dresses the Warrior (Soturi) &amp; Sorcerer (Tietäjä) in dark-fantasy Lapland armor/vestments via rigid
/// <see cref="BoneAttachment3D"/> sockets (zero cape/coat polygon tearing), calibrates right-hand weapon
/// gripping on <c>DEF-hand.R</c>, and drives smooth <see cref="AnimationPlayer"/> state crossfades.
/// </summary>
public sealed class QuaterniusHeroAnimator
{
    public const string UalSceneResPath = "res://Assets/Models/QuaterniusHero/AnimationLibrary_Godot_Standard.gltf";
    public const string KnightHelmetResPath = "res://Assets/Models/QuaterniusHero/Helmet2.glb";
    public const string KnightPauldronsResPath = "res://Assets/Models/QuaterniusHero/ShoulderPads.glb";

    public const string WarriorHelmT1ResPath = "res://Assets/Models/QuaterniusHero/Gear/r18_w1_raider_helm_game.glb";
    public const string WarriorHelmT2ResPath = "res://Assets/Models/QuaterniusHero/Gear/r18_w2_ironclad_helm_game.glb";
    public const string WarriorHelmT3ResPath = "res://Assets/Models/QuaterniusHero/Gear/r18_w3_huscarl_helm_game.glb";
    public const string WarriorHelmT4ResPath = "res://Assets/Models/QuaterniusHero/Gear/r18_w4_sampo_jarl_helm_game.glb";

    public const string WarriorChestT1ResPath = "res://Assets/Models/QuaterniusHero/Gear/r18_w1_raider_shoulders_game.glb";
    public const string WarriorChestT2ResPath = "res://Assets/Models/QuaterniusHero/Gear/r18_w2_ironclad_shoulders_game.glb";
    public const string WarriorChestT3ResPath = "res://Assets/Models/QuaterniusHero/Gear/r18_w3_huscarl_shoulders_game.glb";
    public const string WarriorChestT4ResPath = "res://Assets/Models/QuaterniusHero/Gear/r18_w4_sampo_jarl_shoulders_game.glb";

    public static readonly string[] WarriorGearResPaths =
    {
        WarriorHelmT1ResPath,
        WarriorHelmT2ResPath,
        WarriorHelmT3ResPath,
        WarriorHelmT4ResPath,
        WarriorChestT1ResPath,
        WarriorChestT2ResPath,
        WarriorChestT3ResPath,
        WarriorChestT4ResPath
    };

    public const string SorcererHelmT1ResPath = "res://Assets/Models/QuaterniusHero/Gear/r18_s1_apprentice_hood_game.glb";
    public const string SorcererHelmT2ResPath = "res://Assets/Models/QuaterniusHero/Gear/r18_s2_revontulet_hat_game.glb";
    public const string SorcererHelmT3ResPath = "res://Assets/Models/QuaterniusHero/Gear/r18_s3_frostweaver_crown_game.glb";
    public const string SorcererHelmT4ResPath = "res://Assets/Models/QuaterniusHero/Gear/r18_s4_archtietaja_crown_game.glb";

    public const string SorcererChestT1ResPath = "res://Assets/Models/QuaterniusHero/Gear/r18_s1_apprentice_mantle_game.glb";
    public const string SorcererChestT2ResPath = "res://Assets/Models/QuaterniusHero/Gear/r18_s2_revontulet_mantle_game.glb";
    public const string SorcererChestT3ResPath = "res://Assets/Models/QuaterniusHero/Gear/r18_s3_frostweaver_mantle_game.glb";
    public const string SorcererChestT4ResPath = "res://Assets/Models/QuaterniusHero/Gear/r18_s4_archtietaja_mantle_game.glb";

    public static readonly string[] SorcererGearResPaths =
    {
        SorcererHelmT1ResPath,
        SorcererHelmT2ResPath,
        SorcererHelmT3ResPath,
        SorcererHelmT4ResPath,
        SorcererChestT1ResPath,
        SorcererChestT2ResPath,
        SorcererChestT3ResPath,
        SorcererChestT4ResPath
    };

    public const string WarriorBeltResPath = "res://Assets/Models/QuaterniusHero/Gear/r18_c1_warrior_warbelt_game.glb";
    public const string SorcererBeltResPath = "res://Assets/Models/QuaterniusHero/Gear/r18_c2_sorcerer_sash_game.glb";
    public const string SorcererGrimoireResPath = "res://Assets/Models/QuaterniusHero/Gear/r18_c3_seidr_grimoire_focus_game.glb";
    public const string SorcererAuroraOrbResPath = "res://Assets/Models/QuaterniusHero/Gear/r18_c4_aurora_orb_focus_game.glb";

    public static readonly string[] WaveCGearResPaths =
    {
        WarriorBeltResPath,
        SorcererBeltResPath,
        SorcererGrimoireResPath,
        SorcererAuroraOrbResPath
    };

    private static readonly string[] LoopingClipNames =
    {
        "Idle", "Idle_Talking", "Idle_Torch", "Walk", "Walk_Formal",
        "Jog_Fwd", "Sprint", "Jump", "Sitting_Idle", "Sitting_Talking",
        "Driving", "Sword_Idle", "Spell_Simple_Idle", "Crouch_Idle",
        "Crouch_Fwd", "Push", "Swim_Idle", "Swim_Fwd", "Dance"
    };

    private static readonly string[] CoreRequiredClips =
    {
        "Idle", "Sword_Idle", "Walk", "Jog_Fwd", "Sprint",
        "Jump_Start", "Jump", "Jump_Land", "Roll",
        "Sword_Attack", "Spell_Simple_Idle", "Spell_Simple_Shoot",
        "Sitting_Idle", "Death01"
    };

    private readonly Node3D _sceneRoot;
    private readonly Skeleton3D _skeleton;
    private readonly AnimationPlayer _animPlayer;
    private readonly bool _isWarrior;
    private readonly List<StandardMaterial3D> _baseBodyMaterials = new();
    private readonly List<(StandardMaterial3D Mat, bool BaseEmissive, Color BaseEmission, float BaseEnergy)> _gearMaterials = new();

    private BoneAttachment3D? _headAttach;
    private BoneAttachment3D? _chestAttach;
    private BoneAttachment3D? _hipsAttach;
    private BoneAttachment3D? _thighLeftAttach;
    private BoneAttachment3D? _thighRightAttach;
    private BoneAttachment3D? _shinLeftAttach;
    private BoneAttachment3D? _shinRightAttach;
    private BoneAttachment3D? _footLeftAttach;
    private BoneAttachment3D? _footRightAttach;
    private Node3D? _capePivot;
    private float _capeFlutterPhase;
    private float _capePitchCurrent = 0.14f;
    private bool _gpuDecorationsEnabled;
    private int _equippedHelmTier = 1;
    private int _equippedChestTier = 1;
    private string _activeClip = string.Empty;
    private int _lastActionSerial = -1;
    private bool _wasGrounded = true;
    private float _landAnimTimer;

    public QuaterniusHeroAnimator(Node3D sceneRoot, Skeleton3D skeleton, AnimationPlayer animPlayer, bool isWarrior)
    {
        _sceneRoot = sceneRoot;
        _skeleton = skeleton;
        _animPlayer = animPlayer;
        _isWarrior = isWarrior;

        ConfigureLoopModes();
    }

    public Skeleton3D Skeleton => _skeleton;
    public AnimationPlayer AnimPlayer => _animPlayer;
    public List<StandardMaterial3D> HeroMaterials { get; } = new();

    /// <summary>
    /// Locates the first node of type <typeparamref name="T"/> anywhere under <paramref name="root"/>.
    /// </summary>
    public static T? FindFirstNodeOfType<T>(Node root) where T : class
    {
        if (root is T match)
        {
            return match;
        }

        foreach (Node child in root.GetChildren())
        {
            if (FindFirstNodeOfType<T>(child) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>
    /// Verifies that all essential Quaternius mocap clips are present on the imported <see cref="AnimationPlayer"/>.
    /// </summary>
    public bool HasCoreAnimations(out string missingList)
    {
        var missing = new List<string>();
        foreach (string clip in CoreRequiredClips)
        {
            if (!_animPlayer.HasAnimation(clip))
            {
                missing.Add(clip);
            }
        }

        missingList = string.Join(", ", missing);
        return missing.Count == 0;
    }

    /// <summary>
    /// Maps item rarity tiers onto visual gear sets (1: Common, 2: Magic, 3: Legendary, 4: Unique/Mythic).
    /// </summary>
    public static int RarityToVisualTier(ItemRarity rarity) => rarity switch
    {
        ItemRarity.Mythic or ItemRarity.Unique => 4,
        ItemRarity.Legendary => 3,
        ItemRarity.Magic => 2,
        _ => 1
    };

    /// <summary>
    /// Applies Nordic dark-fantasy Warrior or Sorcerer armor materials, helmet/hood, and torso armor
    /// attachments via <see cref="BoneAttachment3D"/>.
    /// </summary>
    public void DressForClass(bool enableGpuDecorations)
    {
        // Scale heroes to commanding adult-man stature (~2.2m tall, matching Seppa Ilmari's broad presence).
        _sceneRoot.Scale = _isWarrior
            ? new Vector3(1.32f, 1.20f, 1.28f)
            : new Vector3(1.20f, 1.18f, 1.18f);
        _sceneRoot.Position = Vector3.Zero;
        _gpuDecorationsEnabled = enableGpuDecorations;

        ApplyMannequinClassPalette();

        if (!enableGpuDecorations)
        {
            return;
        }

        EnsureArmorSockets();
        EquipArmorTiers(_equippedHelmTier, _equippedChestTier);
    }

    /// <summary>
    /// Swaps the equipped helmet and chestplate/pauldron attachments to match the given progression tiers (1..4).
    /// </summary>
    public void EquipArmorTiers(int helmTier, int chestTier)
    {
        _equippedHelmTier = Math.Clamp(helmTier, 1, 4);
        _equippedChestTier = Math.Clamp(chestTier, 1, 4);

        if (!_gpuDecorationsEnabled)
        {
            return;
        }

        EnsureArmorSockets();
        ClearSocketChildren(_headAttach);
        ClearSocketChildren(_chestAttach);
        ClearSocketChildren(_hipsAttach);
        ClearSocketChildren(_thighLeftAttach);
        ClearSocketChildren(_thighRightAttach);
        ClearSocketChildren(_shinLeftAttach);
        ClearSocketChildren(_shinRightAttach);
        ClearSocketChildren(_footLeftAttach);
        ClearSocketChildren(_footRightAttach);
        _capePivot = null;
        _gearMaterials.Clear();
        HeroMaterials.Clear();
        HeroMaterials.AddRange(_baseBodyMaterials);

        AttachHeadGear(_equippedHelmTier);
        AttachTorsoArmorAndMantle(_equippedChestTier);
        AttachWaistBelt(_equippedChestTier);
        AttachPantsAndBoots(_equippedChestTier);
    }

    /// <summary>
    /// Creates a <see cref="BoneAttachment3D"/> pinned to <c>DEF-hand.R</c> with a mathematically calibrated
    /// weapon grip transform so <c>+Y</c> weapon shafts extend forward &amp; upward out of the closed fist.
    /// </summary>
    public Node3D? CreateRightHandWeaponMount(bool isWarrior)
    {
        int handIdx = _skeleton.FindBone("DEF-hand.R");
        if (handIdx < 0)
        {
            return null;
        }

        var attach = new BoneAttachment3D
        {
            Name = "RightHandBoneAttachment",
            BoneName = "DEF-hand.R",
            UseExternalSkeleton = false
        };
        _skeleton.AddChild(attach);

        // In DEF-hand.R rest coordinates during Idle, hand.Y points down-and-forward and hand.Z points forward-and-up.
        // Rotating +142 deg (Sorcerer) maps weapon +Y ~99% vertically upright; +122 deg (Warrior) holds the warhammer
        // cleanly upright-and-forward at battle ready and swings smoothly during Sword_Attack.
        var weaponSocket = new Node3D
        {
            Name = "RiggedWeaponSocket",
            Position = isWarrior ? new Vector3(-0.005f, 0.058f, 0.014f) : new Vector3(0.022f, 0.058f, 0.052f),
            Rotation = isWarrior
                ? new Vector3(Mathf.DegToRad(122f), 0f, Mathf.DegToRad(-10f))
                : new Vector3(Mathf.DegToRad(126f), 0f, Mathf.DegToRad(-10f)),
            Scale = Vector3.One * (isWarrior ? 0.82f : 0.86f)
        };
        attach.AddChild(weaponSocket);
        return weaponSocket;
    }

    /// <summary>
    /// Creates a <see cref="BoneAttachment3D"/> pinned to <c>DEF-forearm.L</c> (Warrior shield strap)
    /// or <c>DEF-hand.L</c> (Sorcerer arcane focus grip) for dynamic left-hand gear visuals.
    /// </summary>
    public Node3D? CreateLeftHandOffHandMount(bool isWarrior)
    {
        string boneName = isWarrior ? "DEF-forearm.L" : "DEF-hand.L";
        int boneIdx = _skeleton.FindBone(boneName);
        if (boneIdx < 0)
        {
            return null;
        }

        var attach = new BoneAttachment3D
        {
            Name = isWarrior ? "LeftForearmBoneAttachment" : "LeftHandBoneAttachment",
            BoneName = boneName,
            UseExternalSkeleton = false
        };
        _skeleton.AddChild(attach);

        var offHandSocket = isWarrior
            ? new Node3D
            {
                Name = "RiggedOffHandSocket",
                Position = new Vector3(-0.128f, 0.20f, 0.018f),
                Rotation = new Vector3(0f, Mathf.DegToRad(-78f), Mathf.DegToRad(180f)),
                Scale = Vector3.One * 0.80f
            }
            : new Node3D
            {
                Name = "RiggedOffHandSocket",
                Position = new Vector3(0.0f, 0.052f, 0.014f),
                Rotation = new Vector3(Mathf.DegToRad(148f), 0f, Mathf.DegToRad(12f)),
                Scale = Vector3.One * 0.86f
            };
        attach.AddChild(offHandSocket);
        return offHandSocket;
    }

    /// <summary>
    /// Pulses hit-flash red/white emissive feedback on the hero's armor/robe materials.
    /// </summary>
    public void SetHitFlash(bool active)
    {
        foreach (StandardMaterial3D mat in _baseBodyMaterials)
        {
            mat.EmissionEnabled = active;
            if (active)
            {
                mat.Emission = new Color(1.0f, 0.35f, 0.25f);
                mat.EmissionEnergyMultiplier = 1.5f;
            }
        }

        foreach (var entry in _gearMaterials)
        {
            if (active)
            {
                entry.Mat.EmissionEnabled = true;
                entry.Mat.Emission = new Color(1.0f, 0.35f, 0.25f);
                entry.Mat.EmissionEnergyMultiplier = 1.5f;
            }
            else
            {
                entry.Mat.EmissionEnabled = entry.BaseEmissive;
                entry.Mat.Emission = entry.BaseEmission;
                entry.Mat.EmissionEnergyMultiplier = entry.BaseEnergy;
            }
        }
    }

    /// <summary>
    /// Transitions smoothly between Quaternius real-mocap clips matching locomotion, mount riding,
    /// dodge roll, jumping, attacks, and fallen death states.
    /// </summary>
    public void UpdateAnimation(
        float dt,
        float horizontalSpeed,
        bool isGrounded,
        bool isMounted,
        bool isFallen,
        HeroMocapAction action,
        int actionSerial = 0)
    {
        if (isGrounded && !_wasGrounded && !isMounted && !isFallen && horizontalSpeed < 2.8f)
        {
            _landAnimTimer = 0.22f;
        }
        _wasGrounded = isGrounded;

        if (_landAnimTimer > 0f)
        {
            _landAnimTimer = MathF.Max(0f, _landAnimTimer - dt);
        }

        UpdateCapeBillow(dt, horizontalSpeed, isGrounded, isMounted, isFallen, action);

        if (isFallen)
        {
            PlayClip("Death01", blendSeconds: 0.14f, speedScale: 1.15f);
            return;
        }

        if (action == HeroMocapAction.SitOnThrone)
        {
            PlayClip("Sitting_Idle", blendSeconds: 0.20f, speedScale: 0.90f);
            return;
        }

        bool restartAction = action != HeroMocapAction.None && actionSerial != _lastActionSerial;
        if (restartAction)
        {
            _lastActionSerial = actionSerial;
        }

        if (action == HeroMocapAction.DodgeRoll)
        {
            PlayClip("Roll", blendSeconds: 0.05f, speedScale: 2.55f, forceRestart: restartAction);
            return;
        }

        if (action == HeroMocapAction.DodgeRollSide)
        {
            PlayClip("Crouch_Idle", blendSeconds: 0.05f, speedScale: 1.0f, forceRestart: false);
            return;
        }

        if (action == HeroMocapAction.BasicSwing)
        {
            if (_isWarrior)
            {
                string slashClip = _animPlayer.HasAnimation("Warrior_Standing_Slash") ? "Warrior_Standing_Slash" : "Sword_Attack";
                PlayClip(slashClip, blendSeconds: 0.08f, speedScale: 2.05f, forceRestart: restartAction);
            }
            else
            {
                PlayClip("Spell_Simple_Shoot", blendSeconds: 0.08f, speedScale: 1.10f, forceRestart: restartAction);
            }
            return;
        }

        if (action == HeroMocapAction.HeavySlam)
        {
            string cleaveClip = _isWarrior && _animPlayer.HasAnimation("Warrior_Heavy_Cleave") ? "Warrior_Heavy_Cleave" : "Sword_Attack";
            PlayClip(cleaveClip, blendSeconds: 0.08f, speedScale: 1.65f, forceRestart: restartAction);
            return;
        }

        if (action == HeroMocapAction.SpellCast)
        {
            PlayClip("Spell_Simple_Shoot", blendSeconds: 0.08f, speedScale: 1.10f, forceRestart: restartAction);
            return;
        }

        if (action == HeroMocapAction.Warcry)
        {
            PlayClip("Punch_Cross", blendSeconds: 0.08f, speedScale: 1.65f, forceRestart: restartAction);
            return;
        }

        if (isMounted)
        {
            PlayClip("Driving", blendSeconds: 0.18f, speedScale: 0.85f);
            return;
        }

        if (!isGrounded)
        {
            PlayClip("Jump", blendSeconds: 0.12f, speedScale: 1.0f);
            return;
        }

        if (_landAnimTimer > 0f && horizontalSpeed < 2.2f)
        {
            PlayClip("Jump_Land", blendSeconds: 0.07f, speedScale: 1.50f);
            return;
        }

        if (horizontalSpeed >= 7.6f)
        {
            PlayClip("Sprint", blendSeconds: 0.12f, speedScale: 1.18f);
        }
        else if (horizontalSpeed >= 3.4f)
        {
            PlayClip("Jog_Fwd", blendSeconds: 0.14f, speedScale: Mathf.Clamp(horizontalSpeed / 5.2f, 0.90f, 1.35f));
        }
        else if (horizontalSpeed >= 0.35f)
        {
            PlayClip("Walk", blendSeconds: 0.14f, speedScale: Mathf.Clamp(horizontalSpeed / 2.6f, 0.90f, 1.35f));
        }
        else
        {
            PlayClip("Idle", blendSeconds: 0.18f, speedScale: 1.0f);
        }
    }

    private void PlayClip(string clipName, float blendSeconds, float speedScale, bool forceRestart = false)
    {
        if (!_animPlayer.HasAnimation(clipName))
        {
            if (_animPlayer.HasAnimation("Idle"))
            {
                clipName = "Idle";
            }
            else
            {
                return;
            }
        }

        bool isLooping = Array.IndexOf(LoopingClipNames, clipName) >= 0;
        if (string.Equals(_activeClip, clipName, StringComparison.Ordinal))
        {
            _animPlayer.SpeedScale = speedScale;
            if (forceRestart)
            {
                _animPlayer.Stop(true);
                _animPlayer.Play(clipName, blendSeconds, 1.0f);
            }
            else if (isLooping && !_animPlayer.IsPlaying())
            {
                _animPlayer.Play(clipName, blendSeconds, 1.0f);
            }
            return;
        }

        _activeClip = clipName;
        _animPlayer.SpeedScale = speedScale;
        _animPlayer.Play(clipName, blendSeconds, 1.0f);
    }

    private void ConfigureLoopModes()
    {
        foreach (string clipName in LoopingClipNames)
        {
            if (_animPlayer.HasAnimation(clipName) && _animPlayer.GetAnimation(clipName) is { } anim)
            {
                anim.LoopMode = Animation.LoopModeEnum.Linear;
            }
        }

        foreach (string oneshot in new[] { "Sword_Attack", "Sword_Attack_RM", "Spell_Simple_Shoot", "Roll", "Roll_RM", "Jump_Start", "Jump_Land", "Death01", "Punch_Cross", "Interact" })
        {
            if (_animPlayer.HasAnimation(oneshot) && _animPlayer.GetAnimation(oneshot) is { } anim)
            {
                anim.LoopMode = Animation.LoopModeEnum.None;
            }
        }

        if (_isWarrior)
        {
            BuildStandingWarriorAttackClips();
        }
    }

    /// <summary>
    /// Synthesizes upright Warrior sword attacks: keeps Sword_Attack's right-arm sweep but blends the legs, hips,
    /// spine and shield arm toward Punch_Cross so the hero strikes forward instead of kneeling to the ground.
    /// </summary>
    private void BuildStandingWarriorAttackClips()
    {
        AnimationLibrary? lib = null;
        foreach (StringName libName in _animPlayer.GetAnimationLibraryList())
        {
            AnimationLibrary? candidate = _animPlayer.GetAnimationLibrary(libName);
            if (candidate is not null && candidate.HasAnimation("Sword_Attack") && candidate.HasAnimation("Punch_Cross"))
            {
                lib = candidate;
                break;
            }
        }

        if (lib is null)
        {
            return;
        }

        Animation? sword = lib.GetAnimation("Sword_Attack");
        Animation? punch = lib.GetAnimation("Punch_Cross");
        if (sword is null || punch is null)
        {
            return;
        }

        if (!lib.HasAnimation("Warrior_Standing_Slash"))
        {
            lib.AddAnimation("Warrior_Standing_Slash", BuildBlendedWarriorClip(sword, punch, 1.0f, 0.78f, 1.0f));
        }

        if (!lib.HasAnimation("Warrior_Heavy_Cleave"))
        {
            lib.AddAnimation("Warrior_Heavy_Cleave", BuildBlendedWarriorClip(sword, punch, 0.65f, 0.58f, 0.85f));
        }
    }

    private static Animation BuildBlendedWarriorClip(Animation sword, Animation punch, float lowerBlend, float spineBlend, float leftArmBlend)
    {
        var clone = (Animation)sword.Duplicate();
        clone.LoopMode = Animation.LoopModeEnum.None;

        var punchIndex = new Dictionary<(string Path, Animation.TrackType Type), int>();
        for (int i = 0; i < punch.GetTrackCount(); i++)
        {
            punchIndex[(punch.TrackGetPath(i).ToString(), punch.TrackGetType(i))] = i;
        }

        string[] lowerBones = { "DEF-hips", "DEF-thigh.L", "DEF-shin.L", "DEF-foot.L", "DEF-toe.L", "DEF-thigh.R", "DEF-shin.R", "DEF-foot.R", "DEF-toe.R" };
        string[] spineBones = { "DEF-spine", "DEF-spine.001", "DEF-spine.002", "DEF-spine.003" };
        string[] leftArmBones = { "DEF-shoulder.L", "DEF-upper_arm.L", "DEF-forearm.L", "DEF-hand.L" };

        double swordLen = Math.Max(0.01, sword.Length);
        for (int t = 0; t < clone.GetTrackCount(); t++)
        {
            Animation.TrackType type = clone.TrackGetType(t);
            if (type != Animation.TrackType.Position3D && type != Animation.TrackType.Rotation3D)
            {
                continue;
            }

            string path = clone.TrackGetPath(t).ToString();
            int colon = path.LastIndexOf(':');
            string bone = colon >= 0 ? path.Substring(colon + 1) : path;

            float weight = 0f;
            if (Array.IndexOf(lowerBones, bone) >= 0)
            {
                weight = lowerBlend;
            }
            else if (Array.IndexOf(spineBones, bone) >= 0)
            {
                weight = spineBlend;
            }
            else if (Array.IndexOf(leftArmBones, bone) >= 0)
            {
                weight = leftArmBlend;
            }

            if (weight <= 0f || !punchIndex.TryGetValue((path, type), out int punchIdx))
            {
                continue;
            }

            int keyCount = clone.TrackGetKeyCount(t);
            for (int k = 0; k < keyCount; k++)
            {
                double kt = clone.TrackGetKeyTime(t, k);
                double punchT = (kt / swordLen) * punch.Length;
                if (type == Animation.TrackType.Position3D)
                {
                    Vector3 swPos = clone.PositionTrackInterpolate(t, kt);
                    Vector3 pcPos = punch.PositionTrackInterpolate(punchIdx, punchT);
                    clone.TrackSetKeyValue(t, k, swPos.Lerp(pcPos, weight));
                }
                else
                {
                    Quaternion swRot = clone.RotationTrackInterpolate(t, kt).Normalized();
                    Quaternion pcRot = punch.RotationTrackInterpolate(punchIdx, punchT).Normalized();
                    clone.TrackSetKeyValue(t, k, swRot.Slerp(pcRot, weight).Normalized());
                }
            }
        }

        return clone;
    }

    private void ApplyMannequinClassPalette()
    {
        MeshInstance3D? meshNode = FindFirstNodeOfType<MeshInstance3D>(_sceneRoot);
        if (meshNode?.Mesh is null)
        {
            return;
        }

        meshNode.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
        NordicPbrLibrary.EnsureInitialized();

        // Textured Nordic boiled-leather / wool under-trousers & padded under-sleeves so legs/arms match sculpted PBR gear.
        StandardMaterial3D primaryMat;
        if (_isWarrior && NordicPbrLibrary.WeatheredLeather.Duplicate() is StandardMaterial3D warLeather)
        {
            warLeather.AlbedoColor = new Color(0.18f, 0.15f, 0.13f);
            warLeather.Roughness = 0.80f;
            warLeather.Metallic = 0.08f;
            warLeather.RimEnabled = true;
            warLeather.Rim = 0.22f;
            warLeather.RimTint = 0.32f;
            primaryMat = warLeather;
        }
        else if (!_isWarrior)
        {
            primaryMat = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.11f, 0.15f, 0.24f),
                Roughness = 0.84f,
                Metallic = 0.04f,
                RimEnabled = true,
                Rim = 0.24f,
                RimTint = 0.38f
            };
        }
        else
        {
            primaryMat = _isWarrior
                ? new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.24f, 0.21f, 0.19f),
                    Metallic = 0.14f,
                    Roughness = 0.76f,
                    RimEnabled = true,
                    Rim = 0.24f
                }
                : new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.18f, 0.28f, 0.50f),
                    Metallic = 0.10f,
                    Roughness = 0.76f,
                    RimEnabled = true,
                    Rim = 0.30f,
                    RimTint = 0.46f
                };
        }

        StandardMaterial3D trimMat = _isWarrior
            ? new StandardMaterial3D
            {
                AlbedoColor = new Color(0.16f, 0.13f, 0.11f),
                Metallic = 0.32f,
                Roughness = 0.58f,
                RimEnabled = true,
                Rim = 0.22f,
                RimTint = 0.30f
            }
            : new StandardMaterial3D
            {
                AlbedoColor = new Color(0.11f, 0.16f, 0.28f),
                Metallic = 0.08f,
                Roughness = 0.80f,
                RimEnabled = true,
                Rim = 0.24f,
                RimTint = 0.38f
            };

        _baseBodyMaterials.Clear();
        _baseBodyMaterials.Add(primaryMat);
        _baseBodyMaterials.Add(trimMat);
        HeroMaterials.Clear();
        HeroMaterials.AddRange(_baseBodyMaterials);

        int surfs = meshNode.Mesh.GetSurfaceCount();
        for (int s = 0; s < surfs; s++)
        {
            meshNode.SetSurfaceOverrideMaterial(s, s == 0 ? primaryMat : trimMat);
        }
    }

    private void EnsureArmorSockets()
    {
        if ((_headAttach == null || !GodotObject.IsInstanceValid(_headAttach)) && _skeleton.FindBone("DEF-head") >= 0)
        {
            _headAttach = new BoneAttachment3D
            {
                Name = "HeadGearAttachment",
                BoneName = "DEF-head",
                UseExternalSkeleton = false
            };
            _skeleton.AddChild(_headAttach);
        }

        if ((_chestAttach == null || !GodotObject.IsInstanceValid(_chestAttach)) && _skeleton.FindBone("DEF-spine.002") >= 0)
        {
            _chestAttach = new BoneAttachment3D
            {
                Name = "TorsoArmorAttachment",
                BoneName = "DEF-spine.002",
                UseExternalSkeleton = false
            };
            _skeleton.AddChild(_chestAttach);
        }

        if ((_hipsAttach == null || !GodotObject.IsInstanceValid(_hipsAttach)) && _skeleton.FindBone("DEF-hips") >= 0)
        {
            _hipsAttach = new BoneAttachment3D
            {
                Name = "WaistBeltAttachment",
                BoneName = "DEF-hips",
                UseExternalSkeleton = false
            };
            _skeleton.AddChild(_hipsAttach);
        }

        EnsureLimbSocket(ref _thighLeftAttach, "DEF-thigh.L", "ThighLeftGearAttachment");
        EnsureLimbSocket(ref _thighRightAttach, "DEF-thigh.R", "ThighRightGearAttachment");
        EnsureLimbSocket(ref _shinLeftAttach, "DEF-shin.L", "ShinLeftGearAttachment");
        EnsureLimbSocket(ref _shinRightAttach, "DEF-shin.R", "ShinRightGearAttachment");
        EnsureLimbSocket(ref _footLeftAttach, "DEF-foot.L", "FootLeftGearAttachment");
        EnsureLimbSocket(ref _footRightAttach, "DEF-foot.R", "FootRightGearAttachment");
    }

    private void EnsureLimbSocket(ref BoneAttachment3D? socket, string boneName, string nodeName)
    {
        if ((socket != null && GodotObject.IsInstanceValid(socket)) || _skeleton.FindBone(boneName) < 0)
        {
            return;
        }

        socket = new BoneAttachment3D
        {
            Name = nodeName,
            BoneName = boneName,
            UseExternalSkeleton = false
        };
        _skeleton.AddChild(socket);
    }

    private static void ClearSocketChildren(BoneAttachment3D? socket)
    {
        if (socket == null || !GodotObject.IsInstanceValid(socket))
        {
            return;
        }

        foreach (Node child in socket.GetChildren())
        {
            socket.RemoveChild(child);
            child.QueueFree();
        }
    }

    private void AttachHeadGear(int tier)
    {
        if (_headAttach == null || !GodotObject.IsInstanceValid(_headAttach))
        {
            return;
        }

        AttachHeroFace(_headAttach);

        if (_isWarrior)
        {
            string resPath = tier switch
            {
                4 => WarriorHelmT4ResPath,
                3 => WarriorHelmT3ResPath,
                2 => WarriorHelmT2ResPath,
                _ => WarriorHelmT1ResPath
            };
            if (ResourceLoader.Exists(resPath) &&
                ResourceLoader.Load<PackedScene>(resPath)?.Instantiate() is Node3D pbrHelm)
            {
                pbrHelm.Name = $"WarriorHelmTier{tier}";
                (Vector3 scale, Vector3 pos) = tier switch
                {
                    4 => (Vector3.One * 1.24f, new Vector3(0f, -0.080f, 0.016f)),
                    3 => (Vector3.One * 1.28f, new Vector3(0f, -0.040f, 0.016f)),
                    2 => (Vector3.One * 1.22f, new Vector3(0f, -0.085f, 0.014f)),
                    _ => (Vector3.One * 1.18f, new Vector3(0f, -0.055f, 0.014f))
                };
                pbrHelm.Scale = scale;
                pbrHelm.Position = pos;
                PreparePbrGearMaterials(pbrHelm);
                _headAttach.AddChild(pbrHelm);
                return;
            }

            if (ResourceLoader.Exists(KnightHelmetResPath) &&
                ResourceLoader.Load<PackedScene>(KnightHelmetResPath)?.Instantiate() is Node3D helmScene)
            {
                helmScene.Name = "NordicKnightHelmet";
                helmScene.Scale = new Vector3(0.145f, 0.140f, 0.145f);
                helmScene.Position = new Vector3(0f, 0.115f, 0.008f);

                var forgedSteel = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.36f, 0.39f, 0.44f),
                    Metallic = 0.78f,
                    Roughness = 0.34f,
                    RimEnabled = true,
                    Rim = 0.28f
                };
                OverrideAllMaterials(helmScene, forgedSteel);
                RegisterGearMaterial(forgedSteel);
                _headAttach.AddChild(helmScene);
            }

            // Twin Nordic stag horns mounted smoothly to fallback helmet sides.
            var hornMat = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.68f, 0.62f, 0.50f),
                Metallic = 0.08f,
                Roughness = 0.65f
            };
            foreach (float side in new[] { -1f, 1f })
            {
                _headAttach.AddChild(new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = 0.006f, BottomRadius = 0.020f, Height = 0.15f, RadialSegments = 8 },
                    MaterialOverride = hornMat,
                    Position = new Vector3(side * 0.095f, 0.185f, 0.0f),
                    Rotation = new Vector3(0.24f, 0f, -side * 0.56f)
                });
            }
        }
        else
        {
            string resPath = tier switch
            {
                4 => SorcererHelmT4ResPath,
                3 => SorcererHelmT3ResPath,
                2 => SorcererHelmT2ResPath,
                _ => SorcererHelmT1ResPath
            };
            if (ResourceLoader.Exists(resPath) &&
                ResourceLoader.Load<PackedScene>(resPath)?.Instantiate() is Node3D pbrHead)
            {
                pbrHead.Name = $"SorcererHeadTier{tier}";
                (Vector3 scale, Vector3 pos, Vector3 rotDeg) = tier switch
                {
                    4 => (Vector3.One * 1.15f, new Vector3(0f, -0.080f, 0.008f), Vector3.Zero),
                    3 => (new Vector3(0.86f, 0.90f, 0.88f), new Vector3(0f, 0.072f, -0.088f), new Vector3(58f, 0f, 0f)),
                    2 => (Vector3.One * 1.05f, new Vector3(0f, 0.125f, -0.010f), Vector3.Zero),
                    _ => (new Vector3(1.18f, 1.12f, 1.24f), new Vector3(0f, -0.170f, 0.004f), Vector3.Zero)
                };
                pbrHead.Scale = scale;
                pbrHead.Position = pos;
                pbrHead.Rotation = new Vector3(
                    Mathf.DegToRad(rotDeg.X),
                    Mathf.DegToRad(rotDeg.Y),
                    Mathf.DegToRad(rotDeg.Z));
                PreparePbrGearMaterials(pbrHead);
                _headAttach.AddChild(pbrHead);
                return;
            }

            var goldTrimMat = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.84f, 0.66f, 0.24f),
                Metallic = 0.82f,
                Roughness = 0.30f
            };
            var browCrystalMat = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.32f, 0.90f, 1.0f),
                EmissionEnabled = true,
                Emission = new Color(0.32f, 0.90f, 1.0f),
                EmissionEnergyMultiplier = 2.0f,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            };

            _headAttach.AddChild(new MeshInstance3D
            {
                Name = "SorcererBrowBand",
                Mesh = new TorusMesh { InnerRadius = 0.092f, OuterRadius = 0.106f, Rings = 18, RingSegments = 6 },
                MaterialOverride = goldTrimMat,
                Position = new Vector3(0f, 0.155f, 0.006f),
                Scale = new Vector3(0.95f, 0.45f, 1.02f)
            });
            _headAttach.AddChild(new MeshInstance3D
            {
                Name = "SorcererBrowCrystal",
                Mesh = new SphereMesh { Radius = 0.022f, Height = 0.044f, RadialSegments = 10, Rings = 6 },
                MaterialOverride = browCrystalMat,
                Position = new Vector3(0f, 0.158f, 0.102f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
        }
    }

    private void AttachTorsoArmorAndMantle(int tier)
    {
        if (_chestAttach == null || !GodotObject.IsInstanceValid(_chestAttach))
        {
            return;
        }

        if (_isWarrior)
        {
            string resPath = tier switch
            {
                4 => WarriorChestT4ResPath,
                3 => WarriorChestT3ResPath,
                2 => WarriorChestT2ResPath,
                _ => WarriorChestT1ResPath
            };
            if (ResourceLoader.Exists(resPath) &&
                ResourceLoader.Load<PackedScene>(resPath)?.Instantiate() is Node3D pbrChest)
            {
                pbrChest.Name = $"WarriorChestTier{tier}";
                (Vector3 scale, Vector3 pos) = tier switch
                {
                    4 => (new Vector3(2.06f, 1.54f, 2.14f), new Vector3(0f, -0.252f, -0.008f)),
                    3 => (new Vector3(2.02f, 1.60f, 2.10f), new Vector3(0f, -0.258f, -0.008f)),
                    2 => (new Vector3(2.22f, 1.62f, 2.48f), new Vector3(0f, -0.278f, -0.008f)),
                    _ => (new Vector3(1.94f, 1.62f, 2.08f), new Vector3(0f, -0.248f, -0.008f))
                };
                pbrChest.Scale = scale;
                pbrChest.Position = pos;
                PreparePbrGearMaterials(pbrChest);
                _chestAttach.AddChild(pbrChest);
                AttachFlowingCape(tier);
                return;
            }

            if (ResourceLoader.Exists(KnightPauldronsResPath) &&
                ResourceLoader.Load<PackedScene>(KnightPauldronsResPath)?.Instantiate() is Node3D padsScene)
            {
                padsScene.Name = "NordicShoulderPauldrons";
                padsScene.Scale = Vector3.One * 0.255f;
                padsScene.Position = new Vector3(0f, 0.256f, -0.01f);

                var darkSteel = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.32f, 0.35f, 0.40f),
                    Metallic = 0.76f,
                    Roughness = 0.36f,
                    RimEnabled = true,
                    Rim = 0.28f
                };
                OverrideAllMaterials(padsScene, darkSteel);
                RegisterGearMaterial(darkSteel);
                _chestAttach.AddChild(padsScene);
            }
        }
        else
        {
            string resPath = tier switch
            {
                4 => SorcererChestT4ResPath,
                3 => SorcererChestT3ResPath,
                2 => SorcererChestT2ResPath,
                _ => SorcererChestT1ResPath
            };
            if (ResourceLoader.Exists(resPath) &&
                ResourceLoader.Load<PackedScene>(resPath)?.Instantiate() is Node3D pbrMantle)
            {
                pbrMantle.Name = $"SorcererMantleTier{tier}";
                (Vector3 scale, Vector3 pos) = tier switch
                {
                    4 => (new Vector3(2.06f, 1.54f, 2.12f), new Vector3(0f, -0.188f, 0.010f)),
                    3 => (new Vector3(2.30f, 1.62f, 2.30f), new Vector3(0f, -0.176f, 0.008f)),
                    2 => (new Vector3(2.16f, 1.62f, 2.28f), new Vector3(0f, -0.216f, 0.016f)),
                    _ => (new Vector3(2.12f, 1.60f, 2.38f), new Vector3(0f, -0.210f, 0.012f))
                };
                pbrMantle.Scale = scale;
                pbrMantle.Position = pos;
                PreparePbrGearMaterials(pbrMantle);
                _chestAttach.AddChild(pbrMantle);
                AttachFlowingCape(tier);
                return;
            }

            if (ResourceLoader.Exists(KnightPauldronsResPath) &&
                ResourceLoader.Load<PackedScene>(KnightPauldronsResPath)?.Instantiate() is Node3D mantleScene)
            {
                mantleScene.Name = "SeidrShoulderMantle";
                mantleScene.Scale = Vector3.One * 0.22f;
                mantleScene.Position = new Vector3(0f, 0.246f, -0.01f);

                var indigoMantleMat = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.14f, 0.22f, 0.42f),
                    Metallic = 0.22f,
                    Roughness = 0.62f,
                    RimEnabled = true,
                    Rim = 0.28f
                };
                OverrideAllMaterials(mantleScene, indigoMantleMat);
                RegisterGearMaterial(indigoMantleMat);
                _chestAttach.AddChild(mantleScene);
            }

            var runeMat = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.32f, 0.90f, 1.0f),
                EmissionEnabled = true,
                Emission = new Color(0.32f, 0.90f, 1.0f),
                EmissionEnergyMultiplier = 2.1f,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            };
            _chestAttach.AddChild(new MeshInstance3D
            {
                Name = "SeidrChestTalisman",
                Mesh = new SphereMesh { Radius = 0.036f, Height = 0.075f, RadialSegments = 10, Rings = 6 },
                MaterialOverride = runeMat,
                Position = new Vector3(0f, 0.181f, 0.145f),
                Scale = new Vector3(1.1f, 1.25f, 0.45f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
            AttachFlowingCape(tier);
        }
    }

    private void AttachWaistBelt(int chestTier)
    {
        if (_hipsAttach == null || !GodotObject.IsInstanceValid(_hipsAttach))
        {
            return;
        }

        string resPath = _isWarrior ? WarriorBeltResPath : SorcererBeltResPath;
        if (!ResourceLoader.Exists(resPath) ||
            ResourceLoader.Load<PackedScene>(resPath)?.Instantiate() is not Node3D pbrBelt)
        {
            return;
        }

        if (_isWarrior)
        {
            pbrBelt.Rotation = new Vector3(Mathf.DegToRad(-6f), 0f, 0f);
            pbrBelt.Name = "WarriorWarbelt";
            pbrBelt.Scale = new Vector3(1.56f, 1.50f, 1.72f);
            pbrBelt.Position = chestTier == 3
                ? new Vector3(0f, -0.125f, 0.062f)
                : new Vector3(0f, -0.105f, 0.056f);
        }
        else
        {
            pbrBelt.Rotation = new Vector3(Mathf.DegToRad(-8f), 0f, 0f);
            pbrBelt.Name = "SorcererShamanSash";
            pbrBelt.Scale = new Vector3(2.15f, 1.85f, 2.08f);
            pbrBelt.Position = new Vector3(0f, -0.065f, 0.056f);
        }

        PreparePbrGearMaterials(pbrBelt);
        _hipsAttach.AddChild(pbrBelt);
    }

    private StandardMaterial3D MakeLimbMat(Color albedo, float roughness, float metallic, float rim = 0.20f)
    {
        var mat = new StandardMaterial3D
        {
            AlbedoColor = albedo,
            Roughness = roughness,
            Metallic = metallic,
            RimEnabled = true,
            Rim = rim,
            RimTint = 0.35f
        };
        RegisterGearMaterial(mat);
        return mat;
    }

    private static void AddLimbMesh(Node parent, string name, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, Vector3? rot = null)
    {
        parent.AddChild(new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            MaterialOverride = mat,
            Position = pos,
            Scale = scale,
            Rotation = rot ?? Vector3.Zero
        });
    }

    /// <summary>
    /// Dresses hips, thighs, shins and feet with tailored trousers and knee-high fur-cuffed boots.
    /// Thigh/shin bones point local +Y world-DOWN with local -Z facing forward; foot gear uses a child
    /// node rotated -120.7 deg about X so +Y is world-up and +Z points toward the toe.
    /// </summary>
    private void AttachPantsAndBoots(int tier)
    {
        if (_hipsAttach == null || !GodotObject.IsInstanceValid(_hipsAttach))
        {
            return;
        }

        Color pantsColor = _isWarrior
            ? (tier >= 4 ? new Color(0.15f, 0.19f, 0.20f) : new Color(0.19f, 0.15f, 0.12f))
            : tier switch
            {
                4 => new Color(0.11f, 0.16f, 0.34f),
                3 => new Color(0.14f, 0.22f, 0.36f),
                2 => new Color(0.12f, 0.15f, 0.24f),
                _ => new Color(0.13f, 0.22f, 0.21f)
            };
        Color trimColor = _isWarrior
            ? new Color(0.42f, 0.32f, 0.20f)
            : (tier == 3 ? new Color(0.78f, 0.86f, 0.94f) : new Color(0.74f, 0.58f, 0.24f));
        Color furColor = _isWarrior
            ? new Color(0.32f, 0.29f, 0.26f)
            : (tier == 3 ? new Color(0.80f, 0.86f, 0.92f) : new Color(0.38f, 0.42f, 0.48f));
        Color metalColor = _isWarrior
            ? new Color(0.34f, 0.36f, 0.40f)
            : (tier == 3 ? new Color(0.62f, 0.78f, 0.90f) : tier == 4 ? new Color(0.80f, 0.62f, 0.26f) : new Color(0.60f, 0.52f, 0.34f));

        StandardMaterial3D pantsMat = MakeLimbMat(pantsColor, 0.86f, 0.03f);
        StandardMaterial3D trimMat = MakeLimbMat(trimColor, _isWarrior ? 0.70f : 0.55f, _isWarrior ? 0.30f : 0.45f);
        StandardMaterial3D bootMat = MakeLimbMat(_isWarrior ? new Color(0.15f, 0.11f, 0.08f) : new Color(0.12f, 0.11f, 0.14f), 0.62f, 0.08f);
        StandardMaterial3D furMat = MakeLimbMat(furColor, 0.94f, 0.0f, 0.26f);
        StandardMaterial3D soleMat = MakeLimbMat(new Color(0.07f, 0.06f, 0.06f), 0.88f, 0.02f, 0.10f);
        StandardMaterial3D metalMat = MakeLimbMat(metalColor, 0.34f, 0.78f, 0.24f);

        // Pelvis breeches wrap tucked under the belt.
        AddLimbMesh(
            _hipsAttach,
            "BreechesPelvis",
            new SphereMesh { Radius = 0.145f, Height = 0.24f, RadialSegments = 16, Rings = 8 },
            pantsMat,
            new Vector3(0f, -0.042f, 0.052f),
            new Vector3(1.20f, 0.88f, 0.90f),
            new Vector3(Mathf.DegToRad(-10f), 0f, 0f));

        foreach (bool isLeft in new[] { true, false })
        {
            BoneAttachment3D? thigh = isLeft ? _thighLeftAttach : _thighRightAttach;
            BoneAttachment3D? shin = isLeft ? _shinLeftAttach : _shinRightAttach;
            BoneAttachment3D? foot = isLeft ? _footLeftAttach : _footRightAttach;
            float side = isLeft ? 1f : -1f;

            if (thigh != null && GodotObject.IsInstanceValid(thigh))
            {
                // Local +Y is world-down: Top = knee end, Bottom = hip end.
                AddLimbMesh(
                    thigh,
                    "TrouserThigh",
                    new CylinderMesh { TopRadius = 0.070f, BottomRadius = 0.095f, Height = 0.425f, RadialSegments = 14 },
                    pantsMat,
                    new Vector3(side * 0.004f, 0.198f, 0f),
                    new Vector3(1.04f, 1.0f, 1.16f));
                AddLimbMesh(
                    thigh,
                    "TrouserThighBand",
                    new CylinderMesh { TopRadius = 0.084f, BottomRadius = 0.088f, Height = 0.026f, RadialSegments = 14 },
                    _isWarrior ? bootMat : trimMat,
                    new Vector3(side * 0.004f, 0.165f, 0f),
                    new Vector3(1.06f, 1.0f, 1.18f));
                if (_isWarrior)
                {
                    AddLimbMesh(
                        thigh,
                        "WarriorKneeCop",
                        new SphereMesh { Radius = 0.056f, Height = 0.112f, RadialSegments = 12, Rings = 6 },
                        metalMat,
                        new Vector3(0f, 0.390f, -0.058f),
                        new Vector3(1.05f, 1.12f, 0.55f));
                }
            }

            if (shin != null && GodotObject.IsInstanceValid(shin))
            {
                AddLimbMesh(
                    shin,
                    "KneeJointBridge",
                    new SphereMesh { Radius = 0.072f, Height = 0.144f, RadialSegments = 12, Rings = 6 },
                    pantsMat,
                    new Vector3(0f, 0.008f, 0.004f),
                    new Vector3(1.02f, 0.96f, 1.14f));
                AddLimbMesh(
                    shin,
                    "CalfTrouser",
                    new CylinderMesh { TopRadius = 0.068f, BottomRadius = 0.070f, Height = 0.11f, RadialSegments = 14 },
                    pantsMat,
                    new Vector3(0f, 0.065f, 0.006f),
                    new Vector3(1.02f, 1.0f, 1.12f));
                AddLimbMesh(
                    shin,
                    "BootFurCuff",
                    new CylinderMesh { TopRadius = 0.078f, BottomRadius = 0.084f, Height = 0.082f, RadialSegments = 14 },
                    furMat,
                    new Vector3(0f, 0.138f, 0.008f),
                    new Vector3(1.04f, 1.0f, 1.16f));
                AddLimbMesh(
                    shin,
                    "BootShaft",
                    new CylinderMesh { TopRadius = 0.063f, BottomRadius = 0.075f, Height = 0.275f, RadialSegments = 14 },
                    bootMat,
                    new Vector3(0f, 0.302f, 0.010f),
                    new Vector3(1.04f, 1.0f, 1.16f));
                foreach (float strapY in new[] { 0.235f, 0.345f })
                {
                    AddLimbMesh(
                        shin,
                        "BootStrap",
                        new CylinderMesh { TopRadius = 0.070f, BottomRadius = 0.071f, Height = 0.016f, RadialSegments = 14 },
                        trimMat,
                        new Vector3(0f, strapY, 0.010f),
                        new Vector3(1.06f, 1.0f, 1.18f));
                    AddLimbMesh(
                        shin,
                        "BootBuckle",
                        new BoxMesh { Size = new Vector3(0.016f, 0.026f, 0.032f) },
                        metalMat,
                        new Vector3(side * 0.078f, strapY, 0.010f),
                        Vector3.One);
                }

                if (_isWarrior)
                {
                    AddLimbMesh(
                        shin,
                        "WarriorShinGreave",
                        new BoxMesh { Size = new Vector3(0.082f, 0.22f, 0.026f) },
                        metalMat,
                        new Vector3(0f, 0.285f, -0.066f),
                        Vector3.One);
                }
            }

            if (foot != null && GodotObject.IsInstanceValid(foot))
            {
                var aligned = new Node3D
                {
                    Name = "BootFootAligned",
                    Rotation = new Vector3(Mathf.DegToRad(-120.7f), 0f, 0f)
                };
                foot.AddChild(aligned);
                float xOff = side * 0.008f;

                AddLimbMesh(
                    aligned,
                    "BootHeelCounter",
                    new SphereMesh { Radius = 0.066f, Height = 0.132f, RadialSegments = 12, Rings = 6 },
                    bootMat,
                    new Vector3(xOff, -0.036f, -0.004f),
                    new Vector3(1.06f, 1.02f, 1.24f));
                AddLimbMesh(
                    aligned,
                    "BootVamp",
                    new CapsuleMesh { Radius = 0.062f, Height = 0.265f, RadialSegments = 12, Rings = 6 },
                    bootMat,
                    new Vector3(xOff, -0.056f, 0.098f),
                    new Vector3(1.08f, 1.0f, 0.80f),
                    new Vector3(Mathf.Pi * 0.5f, 0f, 0f));
                AddLimbMesh(
                    aligned,
                    "BootToeCap",
                    new SphereMesh { Radius = 0.064f, Height = 0.090f, RadialSegments = 12, Rings = 6 },
                    _isWarrior ? metalMat : bootMat,
                    new Vector3(xOff, -0.064f, 0.205f),
                    new Vector3(1.04f, 0.88f, 0.96f));
                AddLimbMesh(
                    aligned,
                    "BootInstepStrap",
                    new BoxMesh { Size = new Vector3(0.120f, 0.012f, 0.020f) },
                    trimMat,
                    new Vector3(xOff, -0.012f, 0.072f),
                    Vector3.One);
                AddLimbMesh(
                    aligned,
                    "BootInstepClasp",
                    new BoxMesh { Size = new Vector3(0.020f, 0.014f, 0.026f) },
                    metalMat,
                    new Vector3(xOff + side * 0.050f, -0.008f, 0.072f),
                    Vector3.One);
                AddLimbMesh(
                    aligned,
                    "BootSole",
                    new BoxMesh { Size = new Vector3(0.132f, 0.024f, 0.312f) },
                    soleMat,
                    new Vector3(xOff, -0.091f, 0.090f),
                    Vector3.One);
                AddLimbMesh(
                    aligned,
                    "BootHeel",
                    new BoxMesh { Size = new Vector3(0.126f, 0.030f, 0.096f) },
                    soleMat,
                    new Vector3(xOff, -0.088f, -0.020f),
                    Vector3.One);
            }
        }
    }

    private void UpdateCapeBillow(
        float dt,
        float horizontalSpeed,
        bool isGrounded,
        bool isMounted,
        bool isFallen,
        HeroMocapAction action)
    {
        if (_capePivot == null || !GodotObject.IsInstanceValid(_capePivot))
        {
            return;
        }

        _capeFlutterPhase += dt * (isMounted ? 6.8f : (horizontalSpeed > 0.5f ? 5.2f : 2.1f));
        float targetPitch = isFallen
            ? 0.05f
            : action == HeroMocapAction.SitOnThrone
                ? 0.06f
                : isMounted
                    ? 0.44f + Mathf.Clamp(horizontalSpeed / 14f, 0f, 0.34f)
                    : !isGrounded
                        ? 0.48f
                        : horizontalSpeed > 0.35f
                            ? 0.14f + Mathf.Clamp(horizontalSpeed / 8.5f, 0f, 0.38f)
                            : 0.12f;

        float flutter = Mathf.Sin(_capeFlutterPhase) * (isMounted || horizontalSpeed > 2.5f ? 0.055f : 0.018f);
        _capePitchCurrent = Mathf.Lerp(_capePitchCurrent, targetPitch, Mathf.Min(1f, dt * 8.5f));
        _capePivot.Rotation = new Vector3(_capePitchCurrent + flutter, 0f, Mathf.Cos(_capeFlutterPhase * 0.7f) * 0.025f);
    }

    private void AttachFlowingCape(int tier)
    {
        if (_chestAttach == null || !GodotObject.IsInstanceValid(_chestAttach))
        {
            return;
        }

        NordicPbrLibrary.EnsureInitialized();
        _capePivot = new Node3D
        {
            Name = "HeroFlowingCapePivot",
            Position = _isWarrior ? new Vector3(0f, 0.215f, -0.246f) : new Vector3(0f, 0.205f, -0.246f),
            Rotation = new Vector3(_capePitchCurrent, 0f, 0f)
        };
        _chestAttach.AddChild(_capePivot);

        float length = _isWarrior ? 0.90f : 1.06f;
        float topWidth = _isWarrior ? 0.44f : 0.34f;
        float bottomWidth = _isWarrior ? 0.72f : 0.80f;

        Color capeColor = _isWarrior
            ? tier switch
            {
                4 => new Color(0.14f, 0.26f, 0.28f),
                3 => new Color(0.34f, 0.18f, 0.10f),
                2 => new Color(0.16f, 0.17f, 0.20f),
                _ => new Color(0.20f, 0.18f, 0.16f)
            }
            : tier switch
            {
                4 => new Color(0.10f, 0.18f, 0.38f),
                3 => new Color(0.20f, 0.34f, 0.52f),
                2 => new Color(0.10f, 0.14f, 0.25f),
                _ => new Color(0.11f, 0.26f, 0.25f)
            };

        var capeMat = new StandardMaterial3D
        {
            AlbedoColor = capeColor,
            Metallic = 0.04f,
            Roughness = 0.86f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            RimEnabled = true,
            Rim = 0.28f,
            RimTint = 0.38f
        };
        RegisterGearMaterial(capeMat);

        _capePivot.AddChild(new MeshInstance3D
        {
            Name = "HeroFlowingCapeMesh",
            Mesh = BuildFlowingCapeMesh(length, topWidth, bottomWidth, rows: 10, vStart: 0f, vEnd: 1f, zOffset: 0f),
            MaterialOverride = capeMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On
        });

        Color hemColor = _isWarrior
            ? (tier >= 4 ? new Color(0.76f, 0.60f, 0.26f) : new Color(0.28f, 0.22f, 0.17f))
            : (tier == 3 ? new Color(0.84f, 0.90f, 0.96f) : new Color(0.74f, 0.58f, 0.24f));
        var hemMat = new StandardMaterial3D
        {
            AlbedoColor = hemColor,
            Metallic = tier is 2 or 4 ? 0.55f : 0.08f,
            Roughness = tier is 2 or 4 ? 0.42f : 0.78f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            RimEnabled = true,
            Rim = 0.24f
        };
        RegisterGearMaterial(hemMat);

        _capePivot.AddChild(new MeshInstance3D
        {
            Name = "HeroFlowingCapeHem",
            Mesh = BuildFlowingCapeMesh(length, topWidth, bottomWidth, rows: 2, vStart: 0.93f, vEnd: 1.0f, zOffset: -0.004f),
            MaterialOverride = hemMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
    }

    private static ArrayMesh BuildFlowingCapeMesh(
        float length,
        float topWidth,
        float bottomWidth,
        int rows,
        float vStart,
        float vEnd,
        float zOffset)
    {
        const int cols = 8;
        var vertices = new Vector3[rows + 1, cols + 1];
        var uvs = new Vector2[rows + 1, cols + 1];

        for (int r = 0; r <= rows; r++)
        {
            float v = Mathf.Lerp(vStart, vEnd, r / (float)rows);
            for (int c = 0; c <= cols; c++)
            {
                float u = c / (float)cols;
                float signed = (u - 0.5f) * 2f;
                float x = signed * Mathf.Lerp(topWidth * 0.5f, bottomWidth * 0.5f, MathF.Pow(v, 0.85f));
                float y = -v * length;
                float archBack = -0.025f * (1f - signed * signed);
                float slopeBack = -0.10f * MathF.Pow(v, 1.35f);
                float pleat = MathF.Cos(signed * MathF.PI * 2.5f) * 0.022f * v;
                vertices[r, c] = new Vector3(x, y, archBack + slopeBack + pleat + zOffset);
                uvs[r, c] = new Vector2(u * 1.5f, v * 2.2f);
            }
        }

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                st.SetUV(uvs[r, c]);
                st.AddVertex(vertices[r, c]);
                st.SetUV(uvs[r + 1, c]);
                st.AddVertex(vertices[r + 1, c]);
                st.SetUV(uvs[r, c + 1]);
                st.AddVertex(vertices[r, c + 1]);

                st.SetUV(uvs[r, c + 1]);
                st.AddVertex(vertices[r, c + 1]);
                st.SetUV(uvs[r + 1, c]);
                st.AddVertex(vertices[r + 1, c]);
                st.SetUV(uvs[r + 1, c + 1]);
                st.AddVertex(vertices[r + 1, c + 1]);
            }
        }

        st.GenerateNormals();
        return st.Commit();
    }

    private void AttachHeroFace(BoneAttachment3D headAttach)
    {
        var skinMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.74f, 0.57f, 0.46f),
            Metallic = 0.02f,
            Roughness = 0.72f,
            RimEnabled = true,
            Rim = 0.18f
        };
        var beardMat = new StandardMaterial3D
        {
            AlbedoColor = _isWarrior ? new Color(0.24f, 0.16f, 0.11f) : new Color(0.36f, 0.39f, 0.45f),
            Metallic = 0.02f,
            Roughness = 0.88f,
            RimEnabled = true,
            Rim = 0.15f
        };
        var eyeMat = new StandardMaterial3D
        {
            AlbedoColor = _isWarrior ? new Color(0.74f, 0.86f, 0.96f) : new Color(0.42f, 0.92f, 1.0f),
            EmissionEnabled = true,
            Emission = _isWarrior ? new Color(0.35f, 0.52f, 0.68f) : new Color(0.32f, 0.88f, 1.0f),
            EmissionEnergyMultiplier = _isWarrior ? 0.65f : 1.45f
        };

        RegisterGearMaterial(skinMat);
        RegisterGearMaterial(beardMat);

        if (!_isWarrior)
        {
            var hairMat = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.18f, 0.20f, 0.25f),
                Metallic = 0.02f,
                Roughness = 0.88f,
                RimEnabled = true,
                Rim = 0.14f
            };
            RegisterGearMaterial(hairMat);
            headAttach.AddChild(new MeshInstance3D
            {
                Name = "HeroHairCrown",
                Mesh = new SphereMesh { Radius = 0.106f, Height = 0.205f, RadialSegments = 14, Rings = 8 },
                MaterialOverride = hairMat,
                Position = new Vector3(0f, 0.145f, -0.008f),
                Scale = new Vector3(0.98f, 0.94f, 1.04f)
            });
            headAttach.AddChild(new MeshInstance3D
            {
                Name = "HeroHairBack",
                Mesh = new CapsuleMesh { Radius = 0.056f, Height = 0.155f, RadialSegments = 10, Rings = 4 },
                MaterialOverride = hairMat,
                Position = new Vector3(0f, 0.092f, -0.036f),
                Rotation = new Vector3(-0.12f, 0f, 0f)
            });
        }

        headAttach.AddChild(new MeshInstance3D
        {
            Name = "HeroFaceOval",
            Mesh = new SphereMesh { Radius = 0.095f, Height = 0.198f, RadialSegments = 14, Rings = 8 },
            MaterialOverride = skinMat,
            Position = new Vector3(0f, 0.118f, 0.024f),
            Scale = new Vector3(0.94f, 1.04f, 0.96f)
        });
        headAttach.AddChild(new MeshInstance3D
        {
            Name = "HeroNoseBridge",
            Mesh = new BoxMesh { Size = new Vector3(0.020f, 0.042f, 0.032f) },
            MaterialOverride = skinMat,
            Position = new Vector3(0f, 0.118f, 0.112f),
            Rotation = new Vector3(-0.18f, 0f, 0f)
        });
        headAttach.AddChild(new MeshInstance3D
        {
            Name = "HeroBrowRidge",
            Mesh = new BoxMesh { Size = new Vector3(0.082f, 0.011f, 0.018f) },
            MaterialOverride = beardMat,
            Position = new Vector3(0f, 0.144f, 0.104f)
        });
        foreach (float side in new[] { -1f, 1f })
        {
            headAttach.AddChild(new MeshInstance3D
            {
                Name = side < 0f ? "HeroEyeLeft" : "HeroEyeRight",
                Mesh = new SphereMesh { Radius = 0.009f, Height = 0.018f, RadialSegments = 8, Rings = 4 },
                MaterialOverride = eyeMat,
                Position = new Vector3(side * 0.030f, 0.132f, 0.110f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
            headAttach.AddChild(new MeshInstance3D
            {
                Name = side < 0f ? "HeroBeardJawLeft" : "HeroBeardJawRight",
                Mesh = new CapsuleMesh { Radius = 0.018f, Height = 0.070f, RadialSegments = 8, Rings = 4 },
                MaterialOverride = beardMat,
                Position = new Vector3(side * 0.044f, 0.072f, 0.068f),
                Rotation = new Vector3(0.14f, 0f, -side * 0.24f)
            });
        }
        headAttach.AddChild(new MeshInstance3D
        {
            Name = "HeroBeardCenter",
            Mesh = new CapsuleMesh { Radius = 0.036f, Height = 0.112f, RadialSegments = 10, Rings = 4 },
            MaterialOverride = beardMat,
            Position = new Vector3(0f, 0.046f, 0.084f),
            Rotation = new Vector3(0.16f, 0f, 0f)
        });
        headAttach.AddChild(new MeshInstance3D
        {
            Name = "HeroMustache",
            Mesh = new CapsuleMesh { Radius = 0.011f, Height = 0.068f, RadialSegments = 8, Rings = 4 },
            MaterialOverride = beardMat,
            Position = new Vector3(0f, 0.090f, 0.110f),
            Rotation = new Vector3(0f, 0f, Mathf.Pi * 0.5f)
        });
    }

    private void RegisterGearMaterial(StandardMaterial3D mat)
    {
        _gearMaterials.Add((mat, mat.EmissionEnabled, mat.Emission, mat.EmissionEnergyMultiplier));
        HeroMaterials.Add(mat);
    }

    private void PreparePbrGearMaterials(Node root)
    {
        if (root is MeshInstance3D mi && mi.Mesh is not null)
        {
            mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
            for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
            {
                Material? src = mi.GetSurfaceOverrideMaterial(s) ?? mi.Mesh.SurfaceGetMaterial(s);
                if (src?.Duplicate() is StandardMaterial3D pbrMat)
                {
                    pbrMat.RimEnabled = true;
                    pbrMat.Rim = 0.22f;
                    pbrMat.RimTint = 0.35f;
                    mi.SetSurfaceOverrideMaterial(s, pbrMat);
                    RegisterGearMaterial(pbrMat);
                }
            }
        }

        foreach (Node child in root.GetChildren())
        {
            PreparePbrGearMaterials(child);
        }
    }

    private static void OverrideAllMaterials(Node root, Material mat)
    {
        if (root is MeshInstance3D mi && mi.Mesh is not null)
        {
            for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
            {
                mi.SetSurfaceOverrideMaterial(s, mat);
            }
        }

        foreach (Node child in root.GetChildren())
        {
            OverrideAllMaterials(child, mat);
        }
    }
}
