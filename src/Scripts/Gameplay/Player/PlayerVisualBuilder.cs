using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.Gameplay.Player
{
    /// <summary>
    /// Direction of the hero's evasive dodge roll animation.
    /// </summary>
    public enum DodgeRollDirection
    {
        Forward = 0,
        Left = 1,
        Right = 2
    }

    /// <summary>
    /// Builds and procedurally animates the articulated 3D character rig for either the
    /// armored <b>Warrior (Soturi)</b> wielding a rune-etched 2H Bog-Iron Maul or the
    /// robed <b>Sorcerer (Tietäjä)</b> wielding a crystal-tipped Runic Staff.
    /// </summary>
    public partial class PlayerVisualBuilder : Node3D
    {
        private enum AnimAction
        {
            None = 0,
            Swing = 1,
            Slam = 2,
            Cast = 3,
            Dodge = 4
        }

        private Node3D? _rigRoot;
        private Node3D? _torsoPivot;
        private Node3D? _headPivot;
        private Node3D? _cloakPivot;
        private Node3D? _leftArmPivot;
        private Node3D? _rightArmPivot;
        private Node3D? _leftLegPivot;
        private Node3D? _rightLegPivot;
        private Node3D? _weaponPivot;
        private Node3D? _offHandPivot;
        private Node3D? _weaponTipMarker;
        private StandardMaterial3D? _weaponRuneMaterial;
        private MeshInstance3D? _weaponEnchantHalo;
        private Node3D? _weaponOrbitPivot;
        private MeshInstance3D? _weaponMotePrimary;
        private MeshInstance3D? _weaponMoteSecondary;
        private OmniLight3D? _weaponGlowLight;
        private ItemRarity _cachedWeaponRarity = ItemRarity.Common;
        private int _cachedWeaponUpgradeRank;
        private bool _cachedWeaponTempered;
        private string? _cachedMainHandName;
        private string _cachedMainHandAssetId = string.Empty;
        private bool _cachedHasOffHand;
        private ItemRarity _cachedOffHandRarity = ItemRarity.Common;
        private string? _cachedOffHandName;
        private string _cachedOffHandAssetId = string.Empty;
        private ItemRarity _cachedHelmRarity = ItemRarity.Common;
        private ItemRarity _cachedChestRarity = ItemRarity.Common;

        private readonly record struct WeaponVisualSpec(
            string AssetId,
            float Scale,
            float PosY,
            Vector3 TipPos,
            float YawDeg = 0f,
            bool FlipUpsideDown = false);

        private readonly record struct OffHandVisualSpec(
            string AssetId,
            float Scale,
            Vector3 LocalPos,
            Vector3 LocalRotDeg);
        private Node3D? _auraShell;
        private ShaderMaterial? _auraDomeShaderMat;
        private ShaderMaterial? _auraShardShaderMat;
        private StandardMaterial3D? _auraFallbackMat;
        private Node3D? _auraOrbitPivot;
        private GpuParticles3D? _auraParticles;
        private ParticleProcessMaterial? _auraParticleProcess;
        private OmniLight3D? _auraLight;

        // Articulated 3D Lapland Reindeer ("Valkko") mount nodes
        private Node3D? _reindeerRoot;
        private Node3D? _reindeerNeckPivot;
        private Node3D? _reindeerFLPivot;
        private Node3D? _reindeerFRPivot;
        private Node3D? _reindeerBLPivot;
        private Node3D? _reindeerBRPivot;
        private bool _isMounted;
        private bool _isFallen;
        private bool _isSeatedOnThrone;
        private bool _isSculptedHero;
        private bool _isSculptedReindeer;
        private QuaterniusHeroAnimator? _heroAnimator;
        private readonly List<MeshInstance3D> _heroAnimMeshes = new();
        private readonly List<MeshInstance3D> _reindeerAnimMeshes = new();
        private int _lastMountStepHalfCycle;
        private int _lastFootstepHalfCycle;
        private float _smoothMoveBlend;

        private CharacterClassType _currentClass = CharacterClassType.Warrior;
        private AnimAction _activeAnim = AnimAction.None;
        private DodgeRollDirection _dodgeRollDir = DodgeRollDirection.Forward;
        private int _animTriggerSerial;
        private float _animElapsed;
        private float _animDuration = 0.35f;
        private float _walkPhase;
        private float _idleBreathPhase;

        /// <summary>
        /// Gets the world-space position of the equipped weapon tip (staff crystal or maul head)
        /// for spawning ranged projectiles and lightning arcs.
        /// </summary>
        public Vector3 WeaponTipGlobalPosition =>
            _weaponTipMarker != null && IsInstanceValid(_weaponTipMarker)
                ? _weaponTipMarker.GlobalPosition
                : GlobalPosition + new Vector3(0f, 1.35f, 0f) - (GlobalTransform.Basis.Z * 0.7f);

        /// <summary>
        /// Rebuilds the entire 3D character rig for the specified class archetype.
        /// </summary>
        public void Rebuild(CharacterClassType classType)
        {
            _currentClass = classType;
            _offHandPivot = null;
            _cachedMainHandAssetId = string.Empty;
            _cachedOffHandAssetId = string.Empty;

            if (_rigRoot != null && IsInstanceValid(_rigRoot))
            {
                RemoveChild(_rigRoot);
                _rigRoot.QueueFree();
            }

            _rigRoot = new Node3D { Name = "CharacterRig", Scale = Vector3.One * 1.20f };
            AddChild(_rigRoot);

            if (!TryBuildSculptedHeroRig(_rigRoot, classType))
            {
                if (classType == CharacterClassType.Warrior)
                {
                    BuildWarriorRig(_rigRoot);
                }
                else
                {
                    BuildSorcererRig(_rigRoot);
                }
            }

            BuildAuraShell(_rigRoot);
            BuildReindeerMount(_rigRoot);
            _activeAnim = AnimAction.None;
            _animElapsed = 0f;
            _isFallen = false;
            _isSeatedOnThrone = false;
            _rigRoot.Position = Vector3.Zero;
            _rigRoot.Rotation = Vector3.Zero;
            ApplyRiderMountOffsets();
            SyncEquippedWeaponVisuals(_cachedWeaponRarity, _cachedWeaponUpgradeRank, _cachedWeaponTempered, _cachedMainHandName);
            SyncEquippedOffHandVisuals(_cachedHasOffHand, _cachedOffHandRarity, _cachedOffHandName);
            SyncEquippedArmorVisuals(_cachedHelmRarity, _cachedChestRarity);
        }

        /// <summary>
        /// Updates the 3D hero's weapon mesh, rune glow, and orbiting sparks based on equipped MainHand item, rarity &amp; Forge upgrade rank.
        /// </summary>
        public void SyncEquippedWeaponVisuals(ItemRarity rarity, int upgradeRank, bool hasTemper, string? mainHandName = null)
        {
            _cachedWeaponRarity = rarity;
            _cachedWeaponUpgradeRank = Math.Clamp(upgradeRank, 0, 20);
            _cachedWeaponTempered = hasTemper;
            _cachedMainHandName = mainHandName;

            if (_isSculptedHero && _weaponPivot != null && IsInstanceValid(_weaponPivot))
            {
                bool isWarrior = _currentClass == CharacterClassType.Warrior;
                WeaponVisualSpec desired = ResolveWeaponVisualSpec(isWarrior, mainHandName, rarity);
                if (!string.Equals(desired.AssetId, _cachedMainHandAssetId, StringComparison.Ordinal))
                {
                    AttachHeroWeaponVisuals(isWarrior, mainHandName, rarity);
                }
            }

            Color glowCol = GetRarityGlowColor(rarity, hasTemper);

            float energy = rarity switch
            {
                ItemRarity.Mythic => 4.4f,
                ItemRarity.Unique => 3.8f,
                ItemRarity.Legendary => 3.3f,
                ItemRarity.Magic => 2.2f,
                _ => hasTemper ? 2.4f : 1.5f
            } + (_cachedWeaponUpgradeRank * 0.11f);

            if (_weaponRuneMaterial != null)
            {
                _weaponRuneMaterial.AlbedoColor = glowCol;
                _weaponRuneMaterial.Emission = glowCol;
                _weaponRuneMaterial.EmissionEnergyMultiplier = energy;
            }

            bool showHalo = rarity >= ItemRarity.Legendary || hasTemper || _cachedWeaponUpgradeRank >= 5;
            if (_weaponEnchantHalo != null)
            {
                _weaponEnchantHalo.Visible = false;
            }

            bool showMote1 = rarity >= ItemRarity.Unique || _cachedWeaponUpgradeRank >= 10;
            bool showMote2 = rarity >= ItemRarity.Mythic || _cachedWeaponUpgradeRank >= 20;
            if (_weaponMotePrimary != null)
            {
                _weaponMotePrimary.Visible = showMote1;
                if (_weaponMotePrimary.MaterialOverride is StandardMaterial3D m1)
                {
                    m1.AlbedoColor = glowCol;
                    m1.Emission = glowCol;
                    m1.EmissionEnergyMultiplier = energy + 0.8f;
                }
            }
            if (_weaponMoteSecondary != null)
            {
                _weaponMoteSecondary.Visible = showMote2;
                if (_weaponMoteSecondary.MaterialOverride is StandardMaterial3D m2)
                {
                    m2.AlbedoColor = new Color(1.0f, 0.94f, 0.68f);
                    m2.Emission = glowCol;
                    m2.EmissionEnergyMultiplier = energy + 1.2f;
                }
            }

            if (_weaponGlowLight != null)
            {
                _weaponGlowLight.Visible = showHalo;
                _weaponGlowLight.LightColor = glowCol;
                _weaponGlowLight.LightEnergy = 0.65f + (_cachedWeaponUpgradeRank * 0.06f) + (rarity >= ItemRarity.Legendary ? 0.55f : 0f);
            }
        }

        /// <summary>
        /// Swaps the hero's left-arm/left-hand 3D shield or arcane focus to match the equipped OffHand item.
        /// </summary>
        public void SyncEquippedOffHandVisuals(bool hasOffHand, ItemRarity rarity, string? offHandName)
        {
            _cachedHasOffHand = hasOffHand;
            _cachedOffHandRarity = rarity;
            _cachedOffHandName = offHandName;

            if (!_isSculptedHero || _offHandPivot == null || !IsInstanceValid(_offHandPivot))
            {
                return;
            }

            if (!hasOffHand)
            {
                ClearPivotChildren(_offHandPivot);
                _cachedOffHandAssetId = string.Empty;
                _offHandPivot.Visible = false;
                return;
            }

            bool isWarrior = _currentClass == CharacterClassType.Warrior;
            OffHandVisualSpec spec = ResolveOffHandVisualSpec(isWarrior, offHandName, rarity);
            _offHandPivot.Visible = true;

            if (!string.Equals(spec.AssetId, _cachedOffHandAssetId, StringComparison.Ordinal))
            {
                ClearPivotChildren(_offHandPivot);
                _cachedOffHandAssetId = spec.AssetId;

                Node3D? offHandGlb = spec.AssetId.StartsWith("res://", StringComparison.Ordinal)
                    ? (ResourceLoader.Exists(spec.AssetId) ? ResourceLoader.Load<PackedScene>(spec.AssetId)?.Instantiate() as Node3D : null)
                    : GeneratedAssetLibrary.InstantiateAsset(spec.AssetId, Vector3.One * spec.Scale, "SculptedHeroOffHandGlb");

                if (offHandGlb != null)
                {
                    offHandGlb.Name = "SculptedHeroOffHandGlb";
                    if (spec.AssetId.StartsWith("res://", StringComparison.Ordinal))
                    {
                        offHandGlb.Scale = Vector3.One * spec.Scale;
                    }
                    offHandGlb.Position = spec.LocalPos;
                    offHandGlb.Rotation = new Vector3(
                        Mathf.DegToRad(spec.LocalRotDeg.X),
                        Mathf.DegToRad(spec.LocalRotDeg.Y),
                        Mathf.DegToRad(spec.LocalRotDeg.Z));
                    _offHandPivot.AddChild(offHandGlb);
                }

                if (RenderingServer.GetRenderingDevice() != null && (!isWarrior || rarity >= ItemRarity.Unique))
                {
                    Color lightCol = !isWarrior && rarity <= ItemRarity.Magic
                        ? new Color(0.38f, 0.88f, 1.0f)
                        : GetRarityGlowColor(rarity, hasTemper: false);
                    _offHandPivot.AddChild(new OmniLight3D
                    {
                        Name = "OffHandGlowLight",
                        Position = Vector3.Zero,
                        LightColor = lightCol,
                        LightEnergy = isWarrior ? 0.55f : 0.85f,
                        OmniRange = 1.4f,
                        OmniAttenuation = 1.6f,
                        ShadowEnabled = false
                    });
                }
            }
        }

        private static Color GetRarityGlowColor(ItemRarity rarity, bool hasTemper) => rarity switch
        {
            ItemRarity.Mythic => new Color(1.0f, 0.28f, 0.34f),
            ItemRarity.Unique => new Color(1.0f, 0.56f, 0.24f),
            ItemRarity.Legendary => new Color(1.0f, 0.78f, 0.22f),
            ItemRarity.Magic => new Color(0.36f, 0.82f, 1.0f),
            _ => hasTemper ? new Color(0.38f, 0.94f, 0.96f) : new Color(0.30f, 0.72f, 0.90f)
        };

        /// <summary>
        /// Swaps the hero's modular 3D Helmet and Chestplate/Pauldron attachments to reflect equipped item rarity tiers.
        /// </summary>
        public void SyncEquippedArmorVisuals(ItemRarity helmRarity, ItemRarity chestRarity)
        {
            _cachedHelmRarity = helmRarity;
            _cachedChestRarity = chestRarity;
            _heroAnimator?.EquipArmorTiers(
                QuaterniusHeroAnimator.RarityToVisualTier(helmRarity),
                QuaterniusHeroAnimator.RarityToVisualTier(chestRarity));
        }

        /// <summary>
        /// Toggles the hero's seated posture when sitting atop Vorna's Trophy Antler Throne.
        /// </summary>
        public void SetSeatedOnThrone(bool seated)
        {
            _isSeatedOnThrone = seated;
            if (seated)
            {
                _activeAnim = AnimAction.None;
                _animElapsed = 0f;
            }
        }

        /// <summary>
        /// Shows or hides the 3D Lapland Reindeer mount and transitions the hero into a seated astride riding posture.
        /// </summary>
        public void SetMounted(bool mounted)
        {
            _isMounted = mounted;
            if (mounted)
            {
                _activeAnim = AnimAction.None;
                _animElapsed = 0f;
            }
            ApplyRiderMountOffsets();
        }

        private void ApplyRiderMountOffsets()
        {
            if (_reindeerRoot != null && IsInstanceValid(_reindeerRoot))
            {
                _reindeerRoot.Visible = _isMounted;
            }

            if (_torsoPivot == null)
            {
                return;
            }

            if (_isSculptedHero)
            {
                if (_isMounted)
                {
                    _torsoPivot.Position = _heroAnimator != null
                        ? new Vector3(0f, 0.65f, -0.14f)
                        : new Vector3(0f, 0.66f, 0.20f);
                    _torsoPivot.Scale = _heroAnimator != null
                        ? Vector3.One
                        : new Vector3(1.0f, 0.88f, 1.04f);
                    _torsoPivot.Rotation = _heroAnimator != null
                        ? Vector3.Zero
                        : new Vector3(-0.14f, 0f, 0f);
                    if (_auraShell != null)
                    {
                        _auraShell.Position = new Vector3(0f, 1.70f, -0.04f);
                    }
                }
                else
                {
                    _torsoPivot.Position = Vector3.Zero;
                    _torsoPivot.Scale = Vector3.One;
                    _torsoPivot.Rotation = Vector3.Zero;
                    if (_auraShell != null)
                    {
                        _auraShell.Position = new Vector3(0f, 1.02f, 0f);
                    }
                }
                return;
            }

            if (_leftLegPivot == null || _rightLegPivot == null)
            {
                return;
            }

            bool isWarrior = _currentClass == CharacterClassType.Warrior;
            if (_isMounted)
            {
                _torsoPivot.Position = new Vector3(0f, 1.44f, 0.08f);
                _leftLegPivot.Position = new Vector3(-0.26f, 1.36f, 0.05f);
                _rightLegPivot.Position = new Vector3(0.26f, 1.36f, 0.05f);
                _leftLegPivot.Rotation = new Vector3(0.58f, 0.18f, -0.26f);
                _rightLegPivot.Rotation = new Vector3(0.58f, -0.18f, 0.26f);
                if (_auraShell != null)
                {
                    _auraShell.Position = new Vector3(0f, 1.60f, 0.06f);
                }
            }
            else
            {
                _torsoPivot.Position = new Vector3(0f, isWarrior ? 0.86f : 0.84f, 0f);
                _leftLegPivot.Position = new Vector3(isWarrior ? -0.17f : -0.14f, isWarrior ? 0.82f : 0.80f, 0f);
                _rightLegPivot.Position = new Vector3(isWarrior ? 0.17f : 0.14f, isWarrior ? 0.82f : 0.80f, 0f);
                _leftLegPivot.Rotation = Vector3.Zero;
                _rightLegPivot.Rotation = Vector3.Zero;
                if (_auraShell != null)
                {
                    _auraShell.Position = new Vector3(0f, 1.02f, 0f);
                }
            }
        }

        /// <summary>
        /// Tilts or restores the character rig when fallen in combat awaiting town respawn.
        /// </summary>
        public void SetFallenPose(bool fallen)
        {
            _isFallen = fallen;
            if (fallen)
            {
                _isSeatedOnThrone = false;
            }
            if (_rigRoot == null)
            {
                return;
            }

            if (_heroAnimator != null)
            {
                if (fallen)
                {
                    _activeAnim = AnimAction.None;
                }
                _rigRoot.Position = Vector3.Zero;
                _rigRoot.Rotation = Vector3.Zero;
                return;
            }

            if (fallen)
            {
                _activeAnim = AnimAction.None;
                _rigRoot.Position = new Vector3(0f, 0.22f, 0f);
                _rigRoot.Rotation = new Vector3(Mathf.DegToRad(78f), 0f, Mathf.DegToRad(14f));
            }
            else
            {
                _rigRoot.Position = Vector3.Zero;
                _rigRoot.Rotation = Vector3.Zero;
            }
        }

        /// <summary>
        /// Triggers a horizontal cleave / cast flick animation.
        /// </summary>
        public void PlayAttackSwing()
        {
            _activeAnim = AnimAction.Swing;
            _animTriggerSerial++;
            _animElapsed = 0f;
            _animDuration = _heroAnimator != null
                ? (_currentClass == CharacterClassType.Warrior ? 0.70f : 0.48f)
                : (_currentClass == CharacterClassType.Warrior ? 0.36f : 0.28f);
        }

        /// <summary>
        /// Triggers a heavy overhead two-handed smash animation.
        /// </summary>
        public void PlayOverheadSlam()
        {
            _activeAnim = AnimAction.Slam;
            _animTriggerSerial++;
            _animElapsed = 0f;
            _animDuration = _heroAnimator != null ? 0.92f : 0.52f;
        }

        /// <summary>
        /// Triggers an arcane spell-channel or warcry gesture.
        /// </summary>
        public void PlaySpellCast(bool isUltimate = false)
        {
            _activeAnim = AnimAction.Cast;
            _animTriggerSerial++;
            _animElapsed = 0f;
            _animDuration = _heroAnimator != null
                ? (isUltimate ? 0.72f : 0.52f)
                : (isUltimate ? 0.65f : 0.42f);
        }

        /// <summary>
        /// Triggers a forward somersault or sideways shoulder/barrel evasive dodge-roll animation.
        /// </summary>
        public void PlayDodgeRoll(DodgeRollDirection direction = DodgeRollDirection.Forward)
        {
            _dodgeRollDir = direction;
            _activeAnim = AnimAction.Dodge;
            _animTriggerSerial++;
            _animElapsed = 0f;
            _animDuration = _heroAnimator != null
                ? (direction == DodgeRollDirection.Forward ? 0.54f : 0.48f)
                : 0.45f;
        }

        /// <summary>
        /// Toggles a glowing defensive/ultimate aura shell around the character torso.
        /// </summary>
        public void SetAuraActive(bool active, Color color)
        {
            if (_auraShell == null)
            {
                return;
            }

            _auraShell.Visible = active;
            if (_auraParticles != null)
            {
                _auraParticles.Emitting = active;
            }

            if (active)
            {
                _auraDomeShaderMat?.SetShaderParameter("u_color", color);
                _auraShardShaderMat?.SetShaderParameter("u_rim_color", color);
                if (_auraFallbackMat != null)
                {
                    _auraFallbackMat.AlbedoColor = new Color(color.R, color.G, color.B, 0.22f);
                    _auraFallbackMat.Emission = color;
                }
                if (_auraLight != null)
                {
                    _auraLight.LightColor = color;
                }
                if (_auraParticleProcess != null)
                {
                    _auraParticleProcess.Color = new Color(color.R, color.G, color.B, 0.55f);
                }
            }
        }

        /// <summary>
        /// Advances procedural locomotion, cloak sway, and combat swing/cast animations each frame.
        /// </summary>
        public void UpdateAnimation(float delta, Vector3 horizontalVelocity, bool isGrounded, bool isDodging)
        {
            if (_rigRoot == null || _torsoPivot == null)
            {
                return;
            }

            _idleBreathPhase += delta * 2.4f;
            if (_auraShell?.Visible == true && _auraOrbitPivot != null)
            {
                _auraOrbitPivot.RotateY(delta * 1.35f);
                _auraOrbitPivot.Position = new Vector3(0f, MathF.Sin(_idleBreathPhase * 1.1f) * 0.06f, 0f);
            }
            if (_weaponOrbitPivot != null && (_weaponMotePrimary?.Visible == true || _weaponMoteSecondary?.Visible == true))
            {
                _weaponOrbitPivot.Rotation = new Vector3(0f, _idleBreathPhase * 1.65f, Mathf.Sin(_idleBreathPhase) * 0.22f);
            }
            float speed = new Vector2(horizontalVelocity.X, horizontalVelocity.Z).Length();
            float moveBlend = Mathf.Clamp(speed / 6.8f, 0f, 1.35f);
            _smoothMoveBlend = Mathf.Lerp(_smoothMoveBlend, moveBlend, Mathf.Min(1f, delta * 9.5f));

            if (isGrounded && speed > 0.25f)
            {
                _walkPhase += delta * (6.2f + (moveBlend * 3.2f));
            }
            else
            {
                _walkPhase = Mathf.Lerp(_walkPhase, 0f, Mathf.Min(1f, delta * 6f));
            }

            float gallopPitch = 0f;
            float gallopRoll = 0f;
            float legSwing = isGrounded ? Mathf.Sin(_walkPhase) * 0.55f * Mathf.Min(1f, moveBlend) : 0.35f;
            if (_isMounted)
            {
                if (_isSculptedReindeer && _reindeerRoot != null)
                {
                    float gallopStride = 0.5f - 0.5f * Mathf.Cos(_walkPhase * 2.0f);
                    float gallopHop = isGrounded ? gallopStride * 0.10f * Mathf.Min(1.25f, _smoothMoveBlend) : 0.04f;
                    gallopPitch = isGrounded ? Mathf.Cos(_walkPhase) * 0.08f * Mathf.Min(1.25f, _smoothMoveBlend) : -0.08f;
                    gallopRoll = isGrounded ? Mathf.Sin(_walkPhase) * 0.03f * Mathf.Min(1.25f, _smoothMoveBlend) : 0f;
                    _reindeerRoot.Position = new Vector3(0f, gallopHop, 0f);
                    _reindeerRoot.Rotation = new Vector3(gallopPitch, 0f, gallopRoll);

                    int halfCycle = (int)MathF.Floor(_walkPhase / MathF.PI);
                    if (halfCycle != _lastMountStepHalfCycle)
                    {
                        _lastMountStepHalfCycle = halfCycle;
                        if (isGrounded && speed > 2.5f && BeyondTheWall.Gameplay.Combat.CombatVfxFactory.HasGpu && GetParent() is Node3D worldOwner)
                        {
                            BeyondTheWall.Gameplay.Combat.CombatVfxFactory.SpawnStepPuff(
                                worldOwner.GetParent() ?? worldOwner,
                                GlobalPosition + new Vector3(0f, 0.06f, 0f),
                                1.15f);
                        }
                    }
                }
                else
                {
                    // Seated astride riding pose + 4-legged Reindeer trot/gallop animation!
                    float rideBounce = isGrounded ? Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.05f * Mathf.Min(1.2f, moveBlend) : 0.03f;
                    if (_leftLegPivot != null)
                    {
                        _leftLegPivot.Rotation = new Vector3(0.58f + rideBounce * 0.4f, 0.18f, -0.26f);
                    }
                    if (_rightLegPivot != null)
                    {
                        _rightLegPivot.Rotation = new Vector3(0.58f + rideBounce * 0.4f, -0.18f, 0.26f);
                    }

                    float strideAmp = isGrounded ? 0.62f * Mathf.Min(1.25f, moveBlend) : 0.38f;
                    float frontLeft = Mathf.Sin(_walkPhase) * strideAmp;
                    float frontRight = Mathf.Sin(_walkPhase + (moveBlend > 1.05f ? 0.55f : Mathf.Pi)) * strideAmp;
                    float backLeft = Mathf.Sin(_walkPhase + Mathf.Pi) * strideAmp;
                    float backRight = Mathf.Sin(_walkPhase + (moveBlend > 1.05f ? Mathf.Pi + 0.55f : 0f)) * strideAmp;

                    if (_reindeerFLPivot != null) _reindeerFLPivot.Rotation = new Vector3(frontLeft, 0f, 0f);
                    if (_reindeerFRPivot != null) _reindeerFRPivot.Rotation = new Vector3(frontRight, 0f, 0f);
                    if (_reindeerBLPivot != null) _reindeerBLPivot.Rotation = new Vector3(backLeft, 0f, 0f);
                    if (_reindeerBRPivot != null) _reindeerBRPivot.Rotation = new Vector3(backRight, 0f, 0f);
                    if (_reindeerNeckPivot != null)
                    {
                        float headBob = Mathf.Sin(_walkPhase * 2f) * 0.08f * Mathf.Min(1.2f, moveBlend) + Mathf.Sin(_idleBreathPhase) * 0.025f;
                        _reindeerNeckPivot.Rotation = new Vector3(-0.36f + headBob, 0f, 0f);
                    }
                }
            }
            else
            {
                float sitLegRot = _isSeatedOnThrone ? 1.35f : legSwing;
                float sitLegRotR = _isSeatedOnThrone ? 1.35f : -legSwing;
                if (_leftLegPivot != null)
                {
                    _leftLegPivot.Rotation = new Vector3(sitLegRot, 0f, 0f);
                }

                if (_rightLegPivot != null)
                {
                    _rightLegPivot.Rotation = new Vector3(sitLegRotR, 0f, 0f);
                }
            }

            if (_cloakPivot != null)
            {
                float cloakLift = -0.14f - (moveBlend * 0.45f) - (Mathf.Sin(_walkPhase * 2f) * 0.06f * moveBlend);
                _cloakPivot.Rotation = new Vector3(cloakLift, 0f, 0f);
            }

            if (isDodging && _activeAnim != AnimAction.Dodge)
            {
                PlayDodgeRoll(_dodgeRollDir);
            }

            if (_heroAnimator != null)
            {
                if (isGrounded && !_isMounted && speed > 2.2f)
                {
                    int footHalfCycle = (int)MathF.Floor(_walkPhase / MathF.PI);
                    if (footHalfCycle != _lastFootstepHalfCycle)
                    {
                        _lastFootstepHalfCycle = footHalfCycle;
                        if (BeyondTheWall.Gameplay.Combat.CombatVfxFactory.HasGpu && GetParent() is Node3D worldOwner)
                        {
                            BeyondTheWall.Gameplay.Combat.CombatVfxFactory.SpawnStepPuff(
                                worldOwner.GetParent() ?? worldOwner,
                                GlobalPosition + new Vector3(0f, 0.05f, 0f),
                                0.55f);
                        }
                    }
                }

                if (_activeAnim != AnimAction.None)
                {
                    _animElapsed += delta;
                    if (_animElapsed >= _animDuration)
                    {
                        _activeAnim = AnimAction.None;
                    }
                }

                if (!_isFallen)
                {
                    if (!_isSeatedOnThrone && _activeAnim == AnimAction.Dodge && _dodgeRollDir != DodgeRollDirection.Forward)
                    {
                        float rollT = Mathf.Clamp(_animElapsed / MathF.Max(0.01f, _animDuration), 0f, 1f);
                        ComputeLateralBarrelRollTransform(rollT, _dodgeRollDir, out Vector3 rollPos, out Vector3 rollRot);
                        _rigRoot.Position = rollPos;
                        _rigRoot.Rotation = rollRot;
                    }
                    else
                    {
                        float rideHop = _isMounted
                            ? (isGrounded ? (0.5f - 0.5f * Mathf.Cos(_walkPhase * 2.0f)) * 0.08f * Mathf.Min(1.25f, _smoothMoveBlend) : 0.03f)
                            : 0f;
                        _rigRoot.Position = new Vector3(0f, rideHop, 0f);
                        _rigRoot.Rotation = Vector3.Zero;
                    }
                }

                HeroMocapAction mocapAction = _isSeatedOnThrone
                    ? HeroMocapAction.SitOnThrone
                    : _activeAnim switch
                    {
                        AnimAction.Dodge => _dodgeRollDir == DodgeRollDirection.Forward
                            ? HeroMocapAction.DodgeRoll
                            : HeroMocapAction.DodgeRollSide,
                        AnimAction.Swing => HeroMocapAction.BasicSwing,
                        AnimAction.Slam => HeroMocapAction.HeavySlam,
                        AnimAction.Cast => _currentClass == CharacterClassType.Warrior
                            ? HeroMocapAction.Warcry
                            : HeroMocapAction.SpellCast,
                        _ => isDodging
                            ? (_dodgeRollDir == DodgeRollDirection.Forward ? HeroMocapAction.DodgeRoll : HeroMocapAction.DodgeRollSide)
                            : HeroMocapAction.None
                    };

                _heroAnimator.UpdateAnimation(
                    delta,
                    speed,
                    isGrounded,
                    _isMounted,
                    _isFallen,
                    mocapAction,
                    _animTriggerSerial);

                UpdateSculptedLimbShaders(_smoothMoveBlend, isGrounded, attackSwing: 0f, castLift: 0f);
                return;
            }

            if (_activeAnim == AnimAction.None)
            {
                if (_isSculptedHero)
                {
                    float breath = Mathf.Sin(_idleBreathPhase) * 0.012f;
                    float m = Mathf.Min(1.1f, _smoothMoveBlend);
                    float stride = 0.5f - 0.5f * Mathf.Cos(_walkPhase * 2.0f);
                    if (_isMounted)
                    {
                        float rideBob = isGrounded ? stride * 0.08f * Mathf.Min(1.25f, m) : 0.03f;
                        _rigRoot.Position = new Vector3(0f, rideBob, 0f);
                        _rigRoot.Rotation = Vector3.Zero;
                        _torsoPivot.Rotation = new Vector3(-0.14f - (0.09f * m) + breath * 0.5f, 0f, Mathf.Sin(_walkPhase) * 0.018f * m);
                        _torsoPivot.Scale = new Vector3(1.0f, 0.88f, 1.04f);
                    }
                    else if (isGrounded && speed > 0.25f)
                    {
                        float bob = stride * 0.038f * m;
                        float pitch = -0.085f * m;
                        float yaw = Mathf.Cos(_walkPhase) * 0.024f * m;
                        float roll = Mathf.Sin(_walkPhase) * 0.012f * m;
                        _rigRoot.Position = new Vector3(0f, bob, 0f);
                        _rigRoot.Rotation = Vector3.Zero;
                        _torsoPivot.Rotation = new Vector3(pitch, yaw, roll);
                        _torsoPivot.Scale = Vector3.One;

                        int footHalfCycle = (int)MathF.Floor(_walkPhase / MathF.PI);
                        if (footHalfCycle != _lastFootstepHalfCycle)
                        {
                            _lastFootstepHalfCycle = footHalfCycle;
                            if (speed > 2.2f && BeyondTheWall.Gameplay.Combat.CombatVfxFactory.HasGpu && GetParent() is Node3D worldOwner)
                            {
                                BeyondTheWall.Gameplay.Combat.CombatVfxFactory.SpawnStepPuff(
                                    worldOwner.GetParent() ?? worldOwner,
                                    GlobalPosition + new Vector3(0f, 0.05f, 0f),
                                    0.55f);
                            }
                        }
                    }
                    else
                    {
                        _rigRoot.Position = new Vector3(0f, isGrounded ? 0f : 0.03f, 0f);
                        _rigRoot.Rotation = Vector3.Zero;
                        _torsoPivot.Rotation = new Vector3(breath * 0.6f, 0f, 0f);
                        _torsoPivot.Scale = Vector3.One;
                    }
                }
                else
                {
                    float bob = isGrounded
                        ? Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.055f * Mathf.Min(1f, moveBlend)
                        : 0.04f;
                    float breath = Mathf.Sin(_idleBreathPhase) * 0.015f;

                    _rigRoot.Position = new Vector3(0f, bob, 0f);
                    _rigRoot.Rotation = Vector3.Zero;
                    _torsoPivot.Rotation = new Vector3(-0.08f * moveBlend + breath, 0f, 0f);
                }

                float armSwing = isGrounded ? Mathf.Sin(_walkPhase) * 0.42f * Mathf.Min(1f, moveBlend) : -0.3f;
                if (_leftArmPivot != null)
                {
                    _leftArmPivot.Rotation = new Vector3(-armSwing, 0f, -0.10f);
                }

                if (_rightArmPivot != null)
                {
                    float readyOffset = _currentClass == CharacterClassType.Warrior ? 0.38f : 0.42f;
                    _rightArmPivot.Rotation = new Vector3(readyOffset + (armSwing * 0.45f), 0f, 0.12f);
                }

                if (_headPivot != null)
                {
                    _headPivot.Rotation = new Vector3(Mathf.Sin(_idleBreathPhase) * 0.012f, 0f, 0f);
                }

                UpdateSculptedLimbShaders(_smoothMoveBlend, isGrounded, attackSwing: 0f, castLift: 0f);
                return;
            }

            _animElapsed += delta;
            float t = Mathf.Clamp(_animElapsed / _animDuration, 0f, 1f);
            ApplyActionPose(t);

            float attackSwing = 0f;
            float castLift = 0f;
            switch (_activeAnim)
            {
                case AnimAction.Swing:
                    attackSwing = t < 0.25f
                        ? Mathf.Lerp(0f, -0.75f, t / 0.25f)
                        : t < 0.85f
                            ? Mathf.Lerp(-0.75f, 1.0f, (t - 0.25f) / 0.60f)
                            : Mathf.Lerp(1.0f, 0f, (t - 0.85f) / 0.15f);
                    castLift = Mathf.Sin(t * Mathf.Pi) * 0.25f;
                    break;
                case AnimAction.Slam:
                    castLift = t < 0.35f ? (t / 0.35f) : MathF.Max(0f, 1f - ((t - 0.35f) / 0.65f));
                    attackSwing = t >= 0.35f
                        ? Mathf.Sin(((t - 0.35f) / 0.65f) * Mathf.Pi)
                        : -0.35f * (t / 0.35f);
                    break;
                case AnimAction.Cast:
                    castLift = Mathf.Sin(t * Mathf.Pi);
                    attackSwing = castLift * 0.45f;
                    break;
                case AnimAction.Dodge:
                    castLift = 0.3f * Mathf.Sin(t * Mathf.Pi);
                    break;
            }
            UpdateSculptedLimbShaders(_smoothMoveBlend, isGrounded, attackSwing, castLift);

            if (t >= 1f)
            {
                _activeAnim = AnimAction.None;
                _rigRoot.Rotation = Vector3.Zero;
                _rigRoot.Position = Vector3.Zero;
            }
        }

        private void ApplyActionPose(float t)
        {
            if (_rigRoot == null || _torsoPivot == null || _rightArmPivot == null || _leftArmPivot == null)
            {
                return;
            }

            switch (_activeAnim)
            {
                case AnimAction.Swing:
                {
                    if (_currentClass == CharacterClassType.Warrior)
                    {
                        // Wide 180-degree sweeping two-handed maul cleave across front (bold anticipation -> violent horizontal-diagonal arc -> recovery).
                        float armPitch, armYaw, armRoll, torsoPitch, torsoYaw;
                        if (t < 0.24f)
                        {
                            float u = t / 0.24f;
                            armPitch = Mathf.Lerp(0.38f, 2.05f, u);
                            armYaw = Mathf.Lerp(0f, -1.25f, u);
                            armRoll = Mathf.Lerp(0.12f, -0.55f, u);
                            torsoPitch = Mathf.Lerp(0f, -0.16f, u);
                            torsoYaw = Mathf.Lerp(0f, 0.48f, u);
                        }
                        else if (t < 0.76f)
                        {
                            float ease = Mathf.Pow((t - 0.24f) / 0.52f, 0.68f);
                            armPitch = Mathf.Lerp(2.05f, -0.12f, ease);
                            armYaw = Mathf.Lerp(-1.25f, 1.45f, ease);
                            armRoll = Mathf.Lerp(-0.55f, 0.85f, ease);
                            torsoPitch = Mathf.Lerp(-0.16f, 0.28f, ease);
                            torsoYaw = Mathf.Lerp(0.48f, -0.56f, ease);
                        }
                        else
                        {
                            float u = (t - 0.76f) / 0.24f;
                            armPitch = Mathf.Lerp(-0.12f, 0.38f, u);
                            armYaw = Mathf.Lerp(1.45f, 0f, u);
                            armRoll = Mathf.Lerp(0.85f, 0.12f, u);
                            torsoPitch = Mathf.Lerp(0.28f, 0f, u);
                            torsoYaw = Mathf.Lerp(-0.56f, 0f, u);
                        }

                        _torsoPivot.Rotation = new Vector3(torsoPitch, torsoYaw, -torsoYaw * 0.18f);
                        _rightArmPivot.Rotation = new Vector3(armPitch, armYaw, armRoll);
                        _leftArmPivot.Rotation = new Vector3(armPitch * 0.78f, armYaw * 0.45f, -0.18f);
                    }
                    else
                    {
                        // Broad sweeping arcane staff arc across front.
                        float sweep = t < 0.25f
                            ? Mathf.Lerp(0f, -0.95f, t / 0.25f)
                            : Mathf.Lerp(-0.95f, 1.35f, (t - 0.25f) / 0.75f);
                        float arch = Mathf.Sin(t * Mathf.Pi);
                        _torsoPivot.Rotation = new Vector3(0.18f * arch, -sweep * 0.45f, 0f);
                        _rightArmPivot.Rotation = new Vector3(0.42f + (0.68f * arch), sweep * 1.05f, -0.62f * arch);
                        _leftArmPivot.Rotation = new Vector3(0.45f * arch, sweep * 0.35f, -0.18f);
                    }
                    break;
                }

                case AnimAction.Slam:
                {
                    // Dramatic overhead maul lift with hop (0..0.34) -> violent earth-shattering smash + lunge (0.34..0.76) -> recovery (0.76..1.0).
                    float raise, lean;
                    if (t < 0.34f)
                    {
                        float u = t / 0.34f;
                        raise = Mathf.Lerp(0.38f, 2.65f, u);
                        lean = Mathf.Lerp(0f, -0.26f, u);
                        _rigRoot.Position = new Vector3(0f, u * 0.16f, 0f);
                    }
                    else if (t < 0.76f)
                    {
                        float fast = Mathf.Pow((t - 0.34f) / 0.42f, 0.56f);
                        raise = Mathf.Lerp(2.65f, -0.58f, fast);
                        lean = Mathf.Lerp(-0.26f, 0.44f, fast);
                        _rigRoot.Position = new Vector3(0f, (1f - fast) * 0.16f, -fast * 0.16f);
                    }
                    else
                    {
                        float u = (t - 0.76f) / 0.24f;
                        raise = Mathf.Lerp(-0.58f, 0.38f, u);
                        lean = Mathf.Lerp(0.44f, 0f, u);
                        _rigRoot.Position = new Vector3(0f, 0f, -0.16f * (1f - u));
                    }

                    _torsoPivot.Rotation = new Vector3(lean, 0f, 0f);
                    _rightArmPivot.Rotation = new Vector3(raise, -0.18f, 0.14f);
                    _leftArmPivot.Rotation = new Vector3(raise * 0.92f, 0.20f, -0.14f);
                    break;
                }

                case AnimAction.Cast:
                {
                    float surge = Mathf.Sin(t * Mathf.Pi);
                    _torsoPivot.Rotation = new Vector3(-0.18f * surge, 0f, 0f);
                    _rightArmPivot.Rotation = new Vector3(2.10f * surge + 0.35f, 0f, 0.26f * surge);
                    _leftArmPivot.Rotation = new Vector3(1.55f * surge, 0f, -0.40f * surge);
                    break;
                }

                case AnimAction.Dodge:
                {
                    float tuck = Mathf.Sin(t * Mathf.Pi);
                    if (_dodgeRollDir != DodgeRollDirection.Forward)
                    {
                        ComputeLateralBarrelRollTransform(t, _dodgeRollDir, out Vector3 rollPos, out Vector3 rollRot);
                        _rigRoot.Position = rollPos;
                        _rigRoot.Rotation = rollRot;
                    }
                    else
                    {
                        // Orbit 360 degrees forward (-Z) around waist center-of-mass (pivotY = 0.90m) so the hero never clips underground.
                        const float pivotY = 0.90f;
                        float rollAngle = -t * Mathf.Tau;
                        float hop = tuck * 0.14f;

                        _rigRoot.Position = new Vector3(
                            0f,
                            (pivotY + hop) - (pivotY * Mathf.Cos(rollAngle)),
                            -pivotY * Mathf.Sin(rollAngle));
                        _rigRoot.Rotation = new Vector3(rollAngle, 0f, 0f);
                    }

                    // Tuck torso, head, arms, and knees into a tight combat somersault or barrel roll.
                    _torsoPivot.Rotation = new Vector3(-0.45f * tuck, 0f, 0f);
                    if (_headPivot != null)
                    {
                        _headPivot.Rotation = new Vector3(-0.50f * tuck, 0f, 0f);
                    }
                    _rightArmPivot.Rotation = new Vector3(1.25f * tuck + 0.25f, 0f, 0.22f);
                    _leftArmPivot.Rotation = new Vector3(1.25f * tuck + 0.25f, 0f, -0.22f);
                    if (_leftLegPivot != null)
                    {
                        _leftLegPivot.Rotation = new Vector3(1.10f * tuck, 0f, 0f);
                    }
                    if (_rightLegPivot != null)
                    {
                        _rightLegPivot.Rotation = new Vector3(1.10f * tuck, 0f, 0f);
                    }
                    break;
                }
            }
        }

        private static void ComputeLateralBarrelRollTransform(
            float t,
            DodgeRollDirection dir,
            out Vector3 rigPos,
            out Vector3 rigRot)
        {
            float clamped = Mathf.Clamp(t, 0f, 1f);
            float smooth = clamped < 0.5f
                ? 2f * clamped * clamped
                : 1f - MathF.Pow(-2f * clamped + 2f, 2f) * 0.5f;
            float progress = Mathf.Lerp(clamped, smooth, 0.45f);
            float dirSign = dir == DodgeRollDirection.Right ? -1f : 1f;
            float rollZ = dirSign * progress * Mathf.Tau;
            const float pivotY = 0.88f;
            float hop = Mathf.Sin(clamped * Mathf.Pi) * 0.16f;

            rigPos = new Vector3(
                pivotY * Mathf.Sin(rollZ),
                (pivotY + hop) - (pivotY * Mathf.Cos(rollZ)),
                0f);
            rigRot = new Vector3(0f, 0f, rollZ);
        }

        private void UpdateSculptedLimbShaders(float moveBlend, bool isGrounded, float attackSwing, float castLift)
        {
            if (_isSculptedHero && _heroAnimMeshes.Count > 0)
            {
                float heroMove = isGrounded ? MathF.Min(1.25f, moveBlend) : 0.30f;
                CharacterLimbAnimShader.UpdateMeshes(
                    _heroAnimMeshes,
                    _walkPhase,
                    heroMove,
                    _idleBreathPhase,
                    hitFlash: 0f,
                    attackSwing: attackSwing,
                    castLift: castLift,
                    isMounted: _isMounted);
            }

            if (_isMounted && _isSculptedReindeer && _reindeerAnimMeshes.Count > 0)
            {
                float mountMove = isGrounded ? MathF.Min(1.28f, moveBlend) : 0.35f;
                CharacterLimbAnimShader.UpdateMeshes(
                    _reindeerAnimMeshes,
                    _walkPhase,
                    mountMove,
                    _idleBreathPhase);
            }
        }

        private bool TryBuildSculptedHeroRig(Node3D root, CharacterClassType classType)
        {
            _heroAnimMeshes.Clear();
            _heroAnimator = null;
            _leftLegPivot = null;
            _rightLegPivot = null;
            _headPivot = null;
            _cloakPivot = null;
            _isSculptedHero = false;

            if (RenderingServer.GetRenderingDevice() == null)
            {
                return false;
            }

            bool isWarrior = classType == CharacterClassType.Warrior;

            // Phase B: CC0 Quaternius Universal Animation Library (46 real keyframed animations) + Nordic BoneAttachment dressing.
            if (ResourceLoader.Exists(QuaterniusHeroAnimator.UalSceneResPath) &&
                ResourceLoader.Load<PackedScene>(QuaterniusHeroAnimator.UalSceneResPath)?.Instantiate() is Node3D ualScene &&
                QuaterniusHeroAnimator.FindFirstNodeOfType<Skeleton3D>(ualScene) is { } skeleton &&
                QuaterniusHeroAnimator.FindFirstNodeOfType<AnimationPlayer>(ualScene) is { } animPlayer)
            {
                _isSculptedHero = true;
                _torsoPivot = new Node3D { Name = "TorsoPivot", Position = Vector3.Zero };
                root.AddChild(_torsoPivot);

                // UAL Mannequin faces +Z; wrap in a 180° Y pivot so hero faces -Z away from camera.
                var facingPivot = new Node3D
                {
                    Name = "QuaterniusHeroFacingPivot",
                    Rotation = new Vector3(0f, Mathf.Pi, 0f)
                };
                _torsoPivot.AddChild(facingPivot);
                facingPivot.AddChild(ualScene);

                var animator = new QuaterniusHeroAnimator(ualScene, skeleton, animPlayer, isWarrior);
                animator.DressForClass(enableGpuDecorations: true);
                _heroAnimator = animator;

                _torsoPivot.AddChild(new OmniLight3D
                {
                    Name = "HeroReadabilityFillLight",
                    Position = new Vector3(0.35f, 2.05f, 1.35f),
                    LightColor = new Color(0.88f, 0.91f, 0.98f),
                    LightEnergy = 0.58f,
                    OmniRange = 4.2f,
                    OmniAttenuation = 1.6f,
                    ShadowEnabled = false
                });

                Node3D? handMount = animator.CreateRightHandWeaponMount(isWarrior);
                _weaponPivot = new Node3D { Name = "WeaponPivot" };
                if (handMount != null)
                {
                    handMount.AddChild(_weaponPivot);
                }
                else
                {
                    _rightArmPivot = new Node3D { Name = "RightArmPivot", Position = new Vector3(0.46f, 1.28f, -0.06f) };
                    _torsoPivot.AddChild(_rightArmPivot);
                    _weaponPivot.Position = new Vector3(0.06f, -0.34f, -0.18f);
                    _rightArmPivot.AddChild(_weaponPivot);
                }

                _offHandPivot = new Node3D { Name = "OffHandPivot" };
                Node3D? offHandMount = animator.CreateLeftHandOffHandMount(isWarrior);
                if (offHandMount != null)
                {
                    offHandMount.AddChild(_offHandPivot);
                }
                else
                {
                    _offHandPivot.Position = new Vector3(-0.42f, 1.05f, -0.06f);
                    _torsoPivot.AddChild(_offHandPivot);
                }

                AttachHeroWeaponVisuals(isWarrior, _cachedMainHandName, _cachedWeaponRarity);
                return true;
            }
            string heroAssetId = isWarrior
                ? GeneratedAssetLibrary.SoturiWarriorApose
                : GeneratedAssetLibrary.TietajaSorcererHero;

            if (GeneratedAssetLibrary.InstantiateAsset(heroAssetId, Vector3.One, "SculptedHeroGlb") is not { } heroGlb)
            {
                return false;
            }

            _isSculptedHero = true;
            _torsoPivot = new Node3D { Name = "TorsoPivot", Position = Vector3.Zero };
            root.AddChild(_torsoPivot);

            // Hero GLB faces +Z in local space; rotate 180° around Y so it faces -Z forward away from camera.
            heroGlb.Rotation = new Vector3(0f, Mathf.Pi, 0f);
            _torsoPivot.AddChild(heroGlb);
            _heroAnimMeshes.AddRange(CharacterLimbAnimShader.ApplyToCharacterNode(
                heroGlb,
                CharacterLimbAnimMode.Biped,
                parentForward: Vector3.Forward,
                parentRight: Vector3.Right,
                legAmp: isWarrior ? 1.05f : 0.72f,
                armAmp: 1.0f));

            _torsoPivot.AddChild(new OmniLight3D
            {
                Name = "HeroReadabilityFillLight",
                Position = new Vector3(0.35f, 2.05f, 1.35f),
                LightColor = new Color(0.88f, 0.91f, 0.98f),
                LightEnergy = 0.58f,
                OmniRange = 4.2f,
                OmniAttenuation = 1.6f,
                ShadowEnabled = false
            });

            _leftArmPivot = new Node3D { Name = "LeftArmPivot", Position = new Vector3(-0.36f, 1.30f, -0.05f) };
            _torsoPivot.AddChild(_leftArmPivot);

            _offHandPivot = new Node3D
            {
                Name = "OffHandPivot",
                Position = new Vector3(-0.08f, -0.34f, -0.06f)
            };
            _leftArmPivot.AddChild(_offHandPivot);

            _rightArmPivot = new Node3D
            {
                Name = "RightArmPivot",
                Position = new Vector3(isWarrior ? 0.48f : 0.44f, isWarrior ? 1.30f : 1.28f, isWarrior ? -0.06f : -0.08f)
            };
            _torsoPivot.AddChild(_rightArmPivot);

            _weaponPivot = new Node3D
            {
                Name = "WeaponPivot",
                Position = new Vector3(0.06f, -0.34f, -0.18f),
                Rotation = new Vector3(isWarrior ? -0.55f : -0.26f, isWarrior ? 0.18f : 0f, isWarrior ? -0.16f : 0f)
            };
            _rightArmPivot.AddChild(_weaponPivot);

            AttachHeroWeaponVisuals(isWarrior, _cachedMainHandName, _cachedWeaponRarity);
            return true;
        }

        private static void ClearPivotChildren(Node3D pivot)
        {
            foreach (Node child in pivot.GetChildren())
            {
                pivot.RemoveChild(child);
                child.QueueFree();
            }
        }

        private static WeaponVisualSpec ResolveWeaponVisualSpec(bool isWarrior, string? itemName, ItemRarity rarity)
        {
            string lower = (itemName ?? string.Empty).ToLowerInvariant();
            if (isWarrior)
            {
                if (lower.Contains("cleaver") || lower.Contains("jotunn"))
                {
                    return new WeaponVisualSpec(GeneratedAssetLibrary.JotunnFrostCleaver, 0.72f, -0.36f, new Vector3(0f, 1.12f, 0f), YawDeg: 90f);
                }

                if (lower.Contains("axe") || lower.Contains("broadaxe") || lower.Contains("dane"))
                {
                    return new WeaponVisualSpec(GeneratedAssetLibrary.DaneGreataxe, 0.90f, -0.36f, new Vector3(0f, 1.06f, 0f), YawDeg: 90f);
                }

                if (lower.Contains("spear") || lower.Contains("gungnir") || lower.Contains("halberd"))
                {
                    return new WeaponVisualSpec(GeneratedAssetLibrary.IronWingedSpear, 0.84f, -0.62f, new Vector3(0f, 1.08f, 0f));
                }

                if (lower.Contains("dáinsleif") || lower.Contains("dainsleif") || lower.Contains("greatsword") ||
                    (lower.Contains("runeblade") && rarity >= ItemRarity.Unique))
                {
                    return new WeaponVisualSpec(GeneratedAssetLibrary.FrostRuneGreatsword, 0.88f, 1.30f, new Vector3(0f, 1.24f, 0f), YawDeg: 90f, FlipUpsideDown: true);
                }

                if (lower.Contains("runeblade") || lower.Contains("sword") || lower.Contains("blade") || lower.Contains("ulfberht"))
                {
                    return new WeaponVisualSpec(GeneratedAssetLibrary.UlfberhtLongsword, 1.08f, 1.08f, new Vector3(0f, 1.06f, 0f), YawDeg: 90f, FlipUpsideDown: true);
                }

                if (lower.Contains("morningstar") || lower.Contains("mace") || lower.Contains("flail"))
                {
                    return new WeaponVisualSpec(GeneratedAssetLibrary.SpikedMorningstar, 0.92f, -0.26f, new Vector3(0f, 0.95f, 0f));
                }

                if (lower.Contains("sampo") || lower.Contains("ukon") || lower.Contains("vasara") ||
                    (lower.Contains("maul") && rarity >= ItemRarity.Legendary))
                {
                    return new WeaponVisualSpec(GeneratedAssetLibrary.SampoForgedMaul, 0.86f, -0.34f, new Vector3(0f, 1.06f, 0f), YawDeg: 90f);
                }

                return new WeaponVisualSpec(GeneratedAssetLibrary.BogIronWarhammer, 0.86f, -0.34f, new Vector3(0f, 1.03f, 0f), YawDeg: 90f);
            }

            if (lower.Contains("wand"))
            {
                return new WeaponVisualSpec(GeneratedAssetLibrary.RuneEtchedWand, 1.18f, -0.12f, new Vector3(0f, 0.52f, 0f));
            }

            if (lower.Contains("thunder") || lower.Contains("storm") || lower.Contains("amber") ||
                lower.Contains("lævateinn") || lower.Contains("laevateinn") || lower.Contains("ukko"))
            {
                return new WeaponVisualSpec(GeneratedAssetLibrary.ThunderAmberStaff, 0.92f, -0.58f, new Vector3(0f, 1.15f, 0f));
            }

            if (lower.Contains("birch") || lower.Contains("ash") || lower.Contains("shaman") || lower.Contains("runestaff"))
            {
                return new WeaponVisualSpec(GeneratedAssetLibrary.BirchShamanStaff, 0.92f, -0.56f, new Vector3(0f, 1.12f, 0f));
            }

            return new WeaponVisualSpec(GeneratedAssetLibrary.FrostCrystalScepter, 0.92f, -0.58f, new Vector3(0f, 1.15f, 0f));
        }

        private static OffHandVisualSpec ResolveOffHandVisualSpec(bool isWarrior, string? itemName, ItemRarity rarity)
        {
            string lower = (itemName ?? string.Empty).ToLowerInvariant();
            if (isWarrior)
            {
                if (lower.Contains("kite") || lower.Contains("tower") || lower.Contains("war-shield") ||
                    lower.Contains("sampo") || lower.Contains("aegis") || lower.Contains("bulwark"))
                {
                    return new OffHandVisualSpec(GeneratedAssetLibrary.FrostKiteTowerShield, 0.72f, new Vector3(0f, -0.45f, 0.045f), Vector3.Zero);
                }

                return new OffHandVisualSpec(GeneratedAssetLibrary.IronRimmedRoundShield, 0.78f, new Vector3(0f, -0.35f, 0.045f), Vector3.Zero);
            }

            if (lower.Contains("orb") || lower.Contains("sampo") || lower.Contains("eye") ||
                lower.Contains("astrolabe") || lower.Contains("sphere") || lower.Contains("star"))
            {
                return new OffHandVisualSpec(QuaterniusHeroAnimator.SorcererAuroraOrbResPath, 0.96f, new Vector3(0f, -0.05f, 0f), Vector3.Zero);
            }

            if (lower.Contains("antler") || lower.Contains("totem") || lower.Contains("skull"))
            {
                return new OffHandVisualSpec(GeneratedAssetLibrary.AntlerTotemFocus, 0.46f, new Vector3(0f, -0.10f, 0f), Vector3.Zero);
            }

            return new OffHandVisualSpec(QuaterniusHeroAnimator.SorcererGrimoireResPath, 0.88f, new Vector3(0f, -0.09f, 0.03f), new Vector3(0f, 22f, 0f));
        }

        private void AttachHeroWeaponVisuals(bool isWarrior, string? mainHandName = null, ItemRarity rarity = ItemRarity.Common)
        {
            if (_weaponPivot == null)
            {
                return;
            }

            ClearPivotChildren(_weaponPivot);
            _weaponRuneMaterial = null;
            _weaponTipMarker = null;
            _weaponEnchantHalo = null;
            _weaponOrbitPivot = null;
            _weaponMotePrimary = null;
            _weaponMoteSecondary = null;
            _weaponGlowLight = null;

            WeaponVisualSpec spec = ResolveWeaponVisualSpec(isWarrior, mainHandName, rarity);
            _cachedMainHandAssetId = spec.AssetId;

            if (GeneratedAssetLibrary.InstantiateAsset(spec.AssetId, Vector3.One * spec.Scale, "SculptedHeroWeaponGlb") is { } weaponGlb)
            {
                weaponGlb.Position = new Vector3(0f, spec.PosY, 0f);
                weaponGlb.Rotation = new Vector3(0f, Mathf.DegToRad(spec.YawDeg), spec.FlipUpsideDown ? Mathf.Pi : 0f);
                _weaponPivot.AddChild(weaponGlb);
            }
            else
            {
                StandardMaterial3D woodMat = CreatePbrMaterial(new Color(0.32f, 0.22f, 0.14f), 0.04f, 0.82f);
                AddCylinder(_weaponPivot, "FallbackWeaponShaft", new Vector3(0f, 0.45f, 0f), 0.032f, 1.35f, woodMat);
            }

            _weaponRuneMaterial = CreateEmissiveMaterial(
                isWarrior ? new Color(0.95f, 0.65f, 0.22f) : new Color(0.34f, 0.92f, 1.0f),
                2.2f);
            if (!isWarrior)
            {
                _weaponPivot.AddChild(new MeshInstance3D
                {
                    Name = "WeaponRuneGlow",
                    Mesh = new SphereMesh { Radius = 0.028f, Height = 0.056f, RadialSegments = 10, Rings = 6 },
                    Position = spec.TipPos,
                    MaterialOverride = _weaponRuneMaterial,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                });
            }

            _weaponTipMarker = new Node3D { Name = "WeaponTipMarker", Position = spec.TipPos };
            _weaponPivot.AddChild(_weaponTipMarker);

            BuildWeaponEnchantmentNodes(_weaponPivot, spec.TipPos);
        }

        private void BuildWarriorRig(Node3D root)
        {
            NordicPbrLibrary.EnsureInitialized();
            StandardMaterial3D ironMat = WithHeroRim(NordicPbrLibrary.ForgedIronArmor, 0.34f, 0.42f);
            StandardMaterial3D darkSteelMat = WithHeroRim(NordicPbrLibrary.DarkSteelPlate, 0.32f, 0.40f);
            StandardMaterial3D leatherMat = WithHeroRim(NordicPbrLibrary.WeatheredLeather, 0.22f, 0.32f);
            StandardMaterial3D furCloakMat = WithHeroRim(NordicPbrLibrary.NordicWolfPelt, 0.28f, 0.38f);
            StandardMaterial3D brassMat = CreatePbrMaterial(new Color(0.82f, 0.64f, 0.26f), 0.84f, 0.28f, 0.24f);
            StandardMaterial3D beardMat = CreatePbrMaterial(new Color(0.46f, 0.36f, 0.28f), 0.02f, 0.86f, 0.20f);
            StandardMaterial3D skinMat = CreatePbrMaterial(new Color(0.76f, 0.61f, 0.52f), 0.02f, 0.70f, 0.18f);
            StandardMaterial3D runeGlowMat = CreateEmissiveMaterial(new Color(0.98f, 0.68f, 0.24f), 2.8f);

            // Articulated Capsule Legs + Fur-Cuffed Steel Greaves & Heavy Boots
            _leftLegPivot = CreateCapsuleLimb(root, "LeftLeg", new Vector3(-0.17f, 0.82f, 0f), 0.105f, 0.78f, darkSteelMat);
            AddCylinder(_leftLegPivot, "LeftBootCuff", new Vector3(0f, -0.34f, 0f), 0.125f, 0.12f, furCloakMat);
            AddBox(_leftLegPivot, "LeftBootSole", new Vector3(0f, -0.76f, -0.045f), new Vector3(0.18f, 0.12f, 0.28f), leatherMat);
            _rightLegPivot = CreateCapsuleLimb(root, "RightLeg", new Vector3(0.17f, 0.82f, 0f), 0.105f, 0.78f, darkSteelMat);
            AddCylinder(_rightLegPivot, "RightBootCuff", new Vector3(0f, -0.34f, 0f), 0.125f, 0.12f, furCloakMat);
            AddBox(_rightLegPivot, "RightBootSole", new Vector3(0f, -0.76f, -0.045f), new Vector3(0.18f, 0.12f, 0.28f), leatherMat);

            // Armored Nordic Torso + Leather Belt & Steel Tassets
            _torsoPivot = new Node3D { Name = "TorsoPivot", Position = new Vector3(0f, 0.86f, 0f) };
            root.AddChild(_torsoPivot);

            AddCapsule(_torsoPivot, "ChestArmor", new Vector3(0f, 0.34f, 0f), 0.27f, 0.68f, new Vector3(1.18f, 1.0f, 0.82f), ironMat);
            AddCylinder(_torsoPivot, "Belt", new Vector3(0f, 0.05f, 0f), 0.275f, 0.14f, leatherMat);
            AddBox(_torsoPivot, "BeltBuckle", new Vector3(0f, 0.05f, -0.275f), new Vector3(0.12f, 0.11f, 0.04f), brassMat);
            AddBox(_torsoPivot, "TassetLeft", new Vector3(-0.20f, -0.10f, -0.16f), new Vector3(0.16f, 0.22f, 0.06f), darkSteelMat);
            AddBox(_torsoPivot, "TassetRight", new Vector3(0.20f, -0.10f, -0.16f), new Vector3(0.16f, 0.22f, 0.06f), darkSteelMat);
            AddBox(_torsoPivot, "ChestRune", new Vector3(0f, 0.38f, -0.22f), new Vector3(0.13f, 0.18f, 0.03f), runeGlowMat);

            // Thick Wolf-pelt Shoulder Mantle & Broad Cloak with Hem Trim
            AddCapsule(_torsoPivot, "FurCollar", new Vector3(0f, 0.61f, 0.03f), 0.17f, 0.72f, new Vector3(1.04f, 0.76f, 0.96f), furCloakMat, new Vector3(0f, 0f, Mathf.Pi * 0.5f));
            _cloakPivot = new Node3D { Name = "CloakPivot", Position = new Vector3(0f, 0.58f, 0.20f) };
            _torsoPivot.AddChild(_cloakPivot);
            AddBox(_cloakPivot, "CloakDrape", new Vector3(0f, -0.50f, 0.04f), new Vector3(0.64f, 1.02f, 0.06f), furCloakMat);
            AddBox(_cloakPivot, "CloakHemTrim", new Vector3(0f, -0.99f, 0.045f), new Vector3(0.66f, 0.08f, 0.07f), leatherMat);

            // Rounded Head + Braided Nordic Beard + Horned Bog-Iron Viking Helm
            _headPivot = new Node3D { Name = "HeadPivot", Position = new Vector3(0f, 0.68f, 0f) };
            _torsoPivot.AddChild(_headPivot);

            AddSphere(_headPivot, "Face", new Vector3(0f, 0.17f, 0f), 0.145f, new Vector3(0.95f, 1.08f, 0.98f), skinMat);
            AddCapsule(_headPivot, "WarriorBeard", new Vector3(0f, 0.07f, -0.10f), 0.082f, 0.22f, Vector3.One, beardMat);
            AddSphere(_headPivot, "HelmDome", new Vector3(0f, 0.23f, 0.01f), 0.168f, new Vector3(1.02f, 0.92f, 1.04f), ironMat);
            AddCylinder(_headPivot, "HelmBrowRim", new Vector3(0f, 0.19f, 0.01f), 0.172f, 0.045f, darkSteelMat);
            AddBox(_headPivot, "HelmNasal", new Vector3(0f, 0.16f, -0.155f), new Vector3(0.05f, 0.15f, 0.04f), darkSteelMat);
            AddHorn(_headPivot, new Vector3(-0.17f, 0.27f, 0f), 0.52f, darkSteelMat);
            AddHorn(_headPivot, new Vector3(0.17f, 0.27f, 0f), -0.52f, darkSteelMat);

            // Rounded Layered Pauldrons + Iron Gauntlet Bracers + Capsule Arms
            _leftArmPivot = CreateCapsuleLimb(_torsoPivot, "LeftArm", new Vector3(-0.38f, 0.56f, 0f), 0.088f, 0.64f, leatherMat);
            AddSphere(_leftArmPivot, "LeftPauldron", new Vector3(-0.03f, 0.03f, 0f), 0.155f, new Vector3(1.12f, 0.85f, 1.08f), ironMat);
            AddCylinder(_leftArmPivot, "LeftBracer", new Vector3(0f, -0.42f, 0f), 0.098f, 0.22f, darkSteelMat);

            _rightArmPivot = CreateCapsuleLimb(_torsoPivot, "RightArm", new Vector3(0.38f, 0.56f, 0f), 0.088f, 0.64f, leatherMat);
            AddSphere(_rightArmPivot, "RightPauldron", new Vector3(0.03f, 0.03f, 0f), 0.155f, new Vector3(1.12f, 0.85f, 1.08f), ironMat);
            AddCylinder(_rightArmPivot, "RightBracer", new Vector3(0f, -0.42f, 0f), 0.098f, 0.22f, darkSteelMat);

            // 2H Normal-Mapped Bog-Iron Maul in Right Hand (matching title key art!)
            _weaponPivot = new Node3D
            {
                Name = "MaulPivot",
                Position = new Vector3(0f, -0.58f, -0.06f),
                Rotation = new Vector3(-Mathf.DegToRad(75f), 0f, 0f)
            };
            _rightArmPivot.AddChild(_weaponPivot);

            StandardMaterial3D woodMat = WithHeroRim(NordicPbrLibrary.TimberPlanks, 0.20f, 0.30f);
            _weaponRuneMaterial = CreateEmissiveMaterial(new Color(0.32f, 0.86f, 1.0f), 2.2f);
            AddCylinder(_weaponPivot, "MaulShaft", new Vector3(0f, 0.45f, 0f), 0.042f, 1.72f, woodMat);
            AddSphere(_weaponPivot, "MaulPommel", new Vector3(0f, -0.42f, 0f), 0.068f, Vector3.One, brassMat);
            AddCylinder(_weaponPivot, "MaulCollar", new Vector3(0f, 0.98f, 0f), 0.065f, 0.12f, brassMat);
            AddBox(_weaponPivot, "MaulHead", new Vector3(0f, 1.18f, 0f), new Vector3(0.32f, 0.28f, 0.56f), darkSteelMat);
            AddBox(_weaponPivot, "MaulStrikeFaceFront", new Vector3(0f, 1.18f, -0.29f), new Vector3(0.28f, 0.24f, 0.06f), ironMat);
            AddBox(_weaponPivot, "MaulStrikeFaceBack", new Vector3(0f, 1.18f, 0.29f), new Vector3(0.28f, 0.24f, 0.06f), ironMat);
            AddBox(_weaponPivot, "MaulRuneBand", new Vector3(0f, 1.18f, 0f), new Vector3(0.34f, 0.08f, 0.42f), _weaponRuneMaterial);
            BuildWeaponEnchantmentNodes(_weaponPivot, new Vector3(0f, 1.18f, 0f));

            _weaponTipMarker = new Node3D { Name = "WeaponTip", Position = new Vector3(0f, 1.25f, -0.32f) };
            _weaponPivot.AddChild(_weaponTipMarker);
        }

        private void BuildSorcererRig(Node3D root)
        {
            NordicPbrLibrary.EnsureInitialized();
            StandardMaterial3D robeMat = WithHeroRim(NordicPbrLibrary.TietajaRunicCloth, 0.30f, 0.40f);
            StandardMaterial3D trimMat = WithHeroRim(NordicPbrLibrary.ForgedIronArmor, 0.32f, 0.42f);
            StandardMaterial3D furMantleMat = WithHeroRim(NordicPbrLibrary.NordicWolfPelt, 0.30f, 0.40f);
            StandardMaterial3D leatherMat = WithHeroRim(NordicPbrLibrary.WeatheredLeather, 0.20f, 0.30f);
            StandardMaterial3D brassMat = CreatePbrMaterial(new Color(0.84f, 0.68f, 0.28f), 0.84f, 0.28f, 0.22f);
            StandardMaterial3D frostBeardMat = CreatePbrMaterial(new Color(0.76f, 0.80f, 0.86f), 0.02f, 0.86f, 0.22f);
            StandardMaterial3D skinMat = CreatePbrMaterial(new Color(0.80f, 0.69f, 0.62f), 0.02f, 0.70f, 0.18f);
            StandardMaterial3D crystalMat = CreateEmissiveMaterial(new Color(0.32f, 0.92f, 1.0f), 3.4f);

            // Capsule Legs under layered wool coat + Fur-Cuffed Winter Boots
            _leftLegPivot = CreateCapsuleLimb(root, "LeftLeg", new Vector3(-0.14f, 0.80f, 0f), 0.088f, 0.76f, robeMat);
            AddCylinder(_leftLegPivot, "LeftBootCuff", new Vector3(0f, -0.34f, 0f), 0.105f, 0.11f, furMantleMat);
            AddBox(_leftLegPivot, "LeftBootSole", new Vector3(0f, -0.74f, -0.04f), new Vector3(0.15f, 0.10f, 0.25f), leatherMat);
            _rightLegPivot = CreateCapsuleLimb(root, "RightLeg", new Vector3(0.14f, 0.80f, 0f), 0.088f, 0.76f, robeMat);
            AddCylinder(_rightLegPivot, "RightBootCuff", new Vector3(0f, -0.34f, 0f), 0.105f, 0.11f, furMantleMat);
            AddBox(_rightLegPivot, "RightBootSole", new Vector3(0f, -0.74f, -0.04f), new Vector3(0.15f, 0.10f, 0.25f), leatherMat);

            // Robed Tietäjä Torso + Runic Coat Skirt + Sash
            _torsoPivot = new Node3D { Name = "TorsoPivot", Position = new Vector3(0f, 0.84f, 0f) };
            root.AddChild(_torsoPivot);

            AddCapsule(_torsoPivot, "RobeChest", new Vector3(0f, 0.33f, 0f), 0.23f, 0.66f, new Vector3(1.12f, 1.0f, 0.82f), robeMat);
            AddCylinder(_torsoPivot, "RobeSkirt", new Vector3(0f, -0.14f, 0f), 0.26f, 0.36f, robeMat);
            AddCylinder(_torsoPivot, "RunicSash", new Vector3(0f, 0.06f, 0f), 0.245f, 0.12f, trimMat);
            AddBox(_torsoPivot, "SashBuckle", new Vector3(0f, 0.06f, -0.245f), new Vector3(0.10f, 0.10f, 0.03f), brassMat);
            AddBox(_torsoPivot, "ArcaneSigil", new Vector3(0f, 0.38f, -0.19f), new Vector3(0.11f, 0.16f, 0.02f), crystalMat);

            // White-Frost Wolf-Pelt Collar + Flowing Sorcerer Cloak with Silver-Runic Hem
            AddCapsule(_torsoPivot, "FurCollar", new Vector3(0f, 0.59f, 0.03f), 0.155f, 0.64f, new Vector3(1.04f, 0.74f, 0.94f), furMantleMat, new Vector3(0f, 0f, Mathf.Pi * 0.5f));
            _cloakPivot = new Node3D { Name = "CloakPivot", Position = new Vector3(0f, 0.58f, 0.18f) };
            _torsoPivot.AddChild(_cloakPivot);
            AddBox(_cloakPivot, "RobeCloak", new Vector3(0f, -0.52f, 0.04f), new Vector3(0.58f, 1.06f, 0.05f), robeMat);
            AddBox(_cloakPivot, "RobeHemTrim", new Vector3(0f, -1.03f, 0.045f), new Vector3(0.60f, 0.08f, 0.06f), furMantleMat);

            // Rounded Head + Elder Runic Beard + Fur-Lined Hood + Runic Circlet
            _headPivot = new Node3D { Name = "HeadPivot", Position = new Vector3(0f, 0.66f, 0f) };
            _torsoPivot.AddChild(_headPivot);

            AddSphere(_headPivot, "Face", new Vector3(0f, 0.16f, -0.02f), 0.135f, new Vector3(0.95f, 1.06f, 0.96f), skinMat);
            AddCapsule(_headPivot, "SeerBeard", new Vector3(0f, 0.04f, -0.11f), 0.078f, 0.28f, Vector3.One, frostBeardMat);
            AddSphere(_headPivot, "Hood", new Vector3(0f, 0.20f, 0.03f), 0.175f, new Vector3(1.02f, 1.06f, 1.10f), robeMat);
            AddBox(_headPivot, "CircletGem", new Vector3(0f, 0.27f, -0.145f), new Vector3(0.07f, 0.06f, 0.03f), crystalMat);

            // Fur Mantles + Cuffed Runic Arms
            _leftArmPivot = CreateCapsuleLimb(_torsoPivot, "LeftArm", new Vector3(-0.32f, 0.54f, 0f), 0.076f, 0.60f, robeMat);
            AddSphere(_leftArmPivot, "LeftMantle", new Vector3(-0.02f, 0.03f, 0f), 0.135f, new Vector3(1.08f, 0.78f, 1.04f), furMantleMat);
            AddCylinder(_leftArmPivot, "LeftCuff", new Vector3(0f, -0.44f, 0f), 0.090f, 0.12f, furMantleMat);

            _rightArmPivot = CreateCapsuleLimb(_torsoPivot, "RightArm", new Vector3(0.32f, 0.54f, 0f), 0.076f, 0.60f, robeMat);
            AddSphere(_rightArmPivot, "RightMantle", new Vector3(0.02f, 0.03f, 0f), 0.135f, new Vector3(1.08f, 0.78f, 1.04f), furMantleMat);
            AddCylinder(_rightArmPivot, "RightCuff", new Vector3(0f, -0.44f, 0f), 0.090f, 0.12f, furMantleMat);

            // Crystal-Tipped Gnarled Birch Staff in Right Hand (with twin iron cradle prongs!)
            _weaponPivot = new Node3D
            {
                Name = "StaffPivot",
                Position = new Vector3(0f, -0.54f, -0.06f),
                Rotation = new Vector3(-Mathf.DegToRad(58f), 0f, 0f)
            };
            _rightArmPivot.AddChild(_weaponPivot);

            StandardMaterial3D birchStaffMat = WithHeroRim(NordicPbrLibrary.BirchWhiteBark, 0.22f, 0.34f);
            AddCylinder(_weaponPivot, "StaffShaft", new Vector3(0f, 0.52f, 0f), 0.034f, 1.88f, birchStaffMat);
            AddCylinder(_weaponPivot, "StaffFerrule", new Vector3(0f, 1.38f, 0f), 0.058f, 0.16f, brassMat);
            AddBox(_weaponPivot, "StaffProngL", new Vector3(-0.09f, 1.56f, 0f), new Vector3(0.028f, 0.26f, 0.032f), trimMat);
            AddBox(_weaponPivot, "StaffProngR", new Vector3(0.09f, 1.56f, 0f), new Vector3(0.028f, 0.26f, 0.032f), trimMat);

            _weaponRuneMaterial = CreateEmissiveMaterial(new Color(0.32f, 0.92f, 1.0f), 3.4f);
            MeshInstance3D crystal = new()
            {
                Name = "StaffCrystal",
                Mesh = new PrismMesh { Size = new Vector3(0.20f, 0.36f, 0.20f) },
                Position = new Vector3(0f, 1.64f, 0f),
                MaterialOverride = _weaponRuneMaterial
            };
            _weaponPivot.AddChild(crystal);
            BuildWeaponEnchantmentNodes(_weaponPivot, new Vector3(0f, 1.64f, 0f));

            _weaponTipMarker = new Node3D { Name = "WeaponTip", Position = new Vector3(0f, 1.68f, 0f) };
            _weaponPivot.AddChild(_weaponTipMarker);
        }

        private void BuildWeaponEnchantmentNodes(Node3D weaponPivot, Vector3 headLocalPos)
        {
            var haloMat = new StandardMaterial3D
            {
                AlbedoColor = new Color(1.0f, 0.78f, 0.25f, 0.32f),
                EmissionEnabled = true,
                Emission = new Color(1.0f, 0.78f, 0.25f),
                EmissionEnergyMultiplier = 2.6f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            };

            _weaponEnchantHalo = new MeshInstance3D
            {
                Name = "WeaponEnchantHalo",
                Mesh = new TorusMesh { InnerRadius = 0.22f, OuterRadius = 0.27f, Rings = 16, RingSegments = 12 },
                Position = headLocalPos,
                MaterialOverride = haloMat,
                Visible = false
            };
            weaponPivot.AddChild(_weaponEnchantHalo);

            _weaponOrbitPivot = new Node3D
            {
                Name = "WeaponOrbitPivot",
                Position = headLocalPos
            };
            weaponPivot.AddChild(_weaponOrbitPivot);

            _weaponMotePrimary = new MeshInstance3D
            {
                Name = "WeaponMotePrimary",
                Mesh = new SphereMesh { Radius = 0.016f, Height = 0.032f, RadialSegments = 8, Rings = 4 },
                Position = new Vector3(0.24f, 0.03f, 0f),
                MaterialOverride = CreateEmissiveMaterial(new Color(1.0f, 0.80f, 0.28f), 3.6f),
                Visible = false
            };
            _weaponOrbitPivot.AddChild(_weaponMotePrimary);

            _weaponMoteSecondary = new MeshInstance3D
            {
                Name = "WeaponMoteSecondary",
                Mesh = new SphereMesh { Radius = 0.014f, Height = 0.028f, RadialSegments = 8, Rings = 4 },
                Position = new Vector3(-0.24f, -0.03f, 0f),
                MaterialOverride = CreateEmissiveMaterial(new Color(1.0f, 0.92f, 0.65f), 4.0f),
                Visible = false
            };
            _weaponOrbitPivot.AddChild(_weaponMoteSecondary);

            if (RenderingServer.GetRenderingDevice() != null)
            {
                _weaponGlowLight = new OmniLight3D
                {
                    Name = "WeaponGlowLight",
                    Position = headLocalPos,
                    OmniRange = 3.2f,
                    LightEnergy = 1.1f,
                    Visible = false
                };
                weaponPivot.AddChild(_weaponGlowLight);
            }
            else
            {
                _weaponGlowLight = null;
            }
        }

        private void BuildAuraShell(Node3D root)
        {
            Color defaultColor = new(0.42f, 0.88f, 1.0f);
            _auraShell = new Node3D
            {
                Name = "BuffAuraShell",
                Position = new Vector3(0f, 1.02f, 0f),
                Visible = false
            };

            _auraDomeShaderMat = BeyondTheWall.Gameplay.Combat.ElementalVfxShaders.CreateRunicBarrierMaterial(defaultColor, 2.4f);
            Material domeMat;
            if (_auraDomeShaderMat != null)
            {
                domeMat = _auraDomeShaderMat;
                _auraFallbackMat = null;
            }
            else
            {
                _auraFallbackMat = new StandardMaterial3D
                {
                    AlbedoColor = new Color(defaultColor.R, defaultColor.G, defaultColor.B, 0.18f),
                    EmissionEnabled = true,
                    Emission = defaultColor,
                    EmissionEnergyMultiplier = 1.8f,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled
                };
                domeMat = _auraFallbackMat;
            }

            var domeMesh = new MeshInstance3D
            {
                Name = "RunicWardDome",
                Mesh = new SphereMesh { Radius = 0.92f, Height = 2.08f, RadialSegments = 32, Rings = 20 },
                MaterialOverride = domeMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _auraShell.AddChild(domeMesh);

            _auraOrbitPivot = new Node3D { Name = "OrbitingWardShards" };
            _auraShardShaderMat = BeyondTheWall.Gameplay.Combat.ElementalVfxShaders.CreateCrystallineFrostMaterial(defaultColor, 3.2f);
            Material shardMat = (Material?)_auraShardShaderMat ?? domeMat;
            var shardMeshRes = new PrismMesh { Size = new Vector3(0.11f, 0.34f, 0.07f) };
            for (int i = 0; i < 6; i++)
            {
                float angle = i * (Mathf.Tau / 6f);
                float radius = (i % 2 == 0) ? 0.90f : 0.98f;
                float yOff = (i % 3) switch { 0 => -0.22f, 1 => 0.12f, _ => 0.42f };
                var shard = new MeshInstance3D
                {
                    Name = $"WardShard_{i}",
                    Mesh = shardMeshRes,
                    MaterialOverride = shardMat,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    Position = new Vector3(MathF.Cos(angle) * radius, yOff, MathF.Sin(angle) * radius),
                    Rotation = new Vector3(Mathf.DegToRad(20f), -angle + Mathf.Pi * 0.5f, Mathf.DegToRad((i % 2 == 0) ? 14f : -14f))
                };
                _auraOrbitPivot.AddChild(shard);
            }
            _auraShell.AddChild(_auraOrbitPivot);

            _auraParticleProcess = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring,
                EmissionRingRadius = 0.85f,
                EmissionRingInnerRadius = 0.68f,
                EmissionRingHeight = 1.15f,
                EmissionRingAxis = Vector3.Up,
                Direction = Vector3.Up,
                Spread = 18f,
                InitialVelocityMin = 0.15f,
                InitialVelocityMax = 0.45f,
                Gravity = new Vector3(0f, 0.55f, 0f),
                ScaleMin = 0.55f,
                ScaleMax = 1.15f,
                Color = new Color(defaultColor.R, defaultColor.G, defaultColor.B, 0.55f),
                ColorRamp = BeyondTheWall.Gameplay.Combat.ElementalVfxShaders.FrostMistRamp,
                ScaleCurve = BeyondTheWall.Gameplay.Combat.ElementalVfxShaders.BurstShrinkCurve
            };
            _auraParticles = new GpuParticles3D
            {
                Name = "WardMistParticles",
                Amount = 22,
                Lifetime = 1.15f,
                Emitting = false,
                LocalCoords = true,
                ProcessMaterial = _auraParticleProcess,
                DrawPass1 = new QuadMesh
                {
                    Size = new Vector2(0.24f, 0.24f),
                    Material = BeyondTheWall.Gameplay.Combat.ElementalVfxShaders.CreateAdditiveSpriteMaterial(
                        BeyondTheWall.Gameplay.Combat.ElementalVfxShaders.SoftGlowTex)
                },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _auraShell.AddChild(_auraParticles);

            _auraLight = new OmniLight3D
            {
                Name = "WardAuraLight",
                LightColor = defaultColor,
                LightEnergy = 1.4f,
                OmniRange = 3.4f,
                ShadowEnabled = false,
                Position = new Vector3(0f, 0.1f, 0f)
            };
            _auraShell.AddChild(_auraLight);

            root.AddChild(_auraShell);
        }

        private void BuildReindeerMount(Node3D root)
        {
            _reindeerAnimMeshes.Clear();
            _isSculptedReindeer = false;
            _reindeerNeckPivot = null;
            _reindeerFLPivot = null;
            _reindeerFRPivot = null;
            _reindeerBLPivot = null;
            _reindeerBRPivot = null;

            _reindeerRoot = new Node3D
            {
                Name = "ValkkoReindeerMount",
                Visible = _isMounted
            };
            root.AddChild(_reindeerRoot);

            if (RenderingServer.GetRenderingDevice() != null &&
                GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.ValkkoReindeerMount, new Vector3(1.42f, 1.24f, 1.18f), "SculptedValkkoMountGlb") is { } valkkoGlb)
            {
                _isSculptedReindeer = true;
                // Valkko GLB faces -X in model space; -90 deg Y aims antlers toward -Z forward.
                valkkoGlb.Rotation = new Vector3(0f, -Mathf.Pi * 0.5f, 0f);
                _reindeerRoot.AddChild(valkkoGlb);
                _reindeerAnimMeshes.AddRange(CharacterLimbAnimShader.ApplyToCharacterNode(
                    valkkoGlb,
                    CharacterLimbAnimMode.Quadruped,
                    parentForward: Vector3.Forward,
                    parentRight: Vector3.Right,
                    legAmp: 1.12f,
                    armAmp: 1.0f));
                return;
            }

            StandardMaterial3D winterCoatMat = CreatePbrMaterial(new Color(0.91f, 0.90f, 0.87f), 0.02f, 0.82f);
            StandardMaterial3D chestRuffMat = CreatePbrMaterial(new Color(0.97f, 0.97f, 0.96f), 0.01f, 0.86f);
            StandardMaterial3D darkMuzzleMat = CreatePbrMaterial(new Color(0.24f, 0.21f, 0.20f), 0.04f, 0.68f);
            StandardMaterial3D hoofMat = CreatePbrMaterial(new Color(0.16f, 0.14f, 0.13f), 0.10f, 0.58f);
            StandardMaterial3D antlerMat = CreatePbrMaterial(new Color(0.85f, 0.79f, 0.67f), 0.05f, 0.66f);
            StandardMaterial3D saddleRedMat = CreatePbrMaterial(new Color(0.68f, 0.14f, 0.15f), 0.06f, 0.58f);
            StandardMaterial3D brassBellMat = CreateEmissiveMaterial(new Color(0.98f, 0.80f, 0.25f), 1.6f);

            // Reindeer barrel torso oriented along -Z (forward) -> +Z (hindquarters)
            AddCapsule(_reindeerRoot, "ReindeerBody", new Vector3(0f, 0.92f, 0.02f), 0.29f, 1.32f,
                new Vector3(0.96f, 1.02f, 1.0f), winterCoatMat, new Vector3(Mathf.Pi * 0.5f, 0f, 0f));
            // Thick white winter chest mane & fluffy tail
            AddSphere(_reindeerRoot, "ChestMane", new Vector3(0f, 0.88f, -0.50f), 0.25f, new Vector3(0.92f, 1.12f, 0.95f), chestRuffMat);
            AddSphere(_reindeerRoot, "SnowTail", new Vector3(0f, 1.04f, 0.68f), 0.11f, new Vector3(0.85f, 1.15f, 1.15f), chestRuffMat);

            // Crimson Korvatunturi Leather Saddle & Brass Trim
            AddBox(_reindeerRoot, "SaddleBlanket", new Vector3(0f, 1.16f, 0.05f), new Vector3(0.56f, 0.12f, 0.62f), saddleRedMat);
            AddBox(_reindeerRoot, "SaddleCantle", new Vector3(0f, 1.25f, 0.30f), new Vector3(0.42f, 0.14f, 0.10f), saddleRedMat);

            // Articulated Neck, Head, Brass Collar-Bell & Branching Lapland Antlers (facing -Z)
            _reindeerNeckPivot = new Node3D
            {
                Name = "ReindeerNeckPivot",
                Position = new Vector3(0f, 1.06f, -0.48f),
                Rotation = new Vector3(-0.36f, 0f, 0f)
            };
            _reindeerRoot.AddChild(_reindeerNeckPivot);

            AddCapsule(_reindeerNeckPivot, "Neck", new Vector3(0f, 0.24f, -0.06f), 0.145f, 0.56f, Vector3.One, winterCoatMat);
            AddBox(_reindeerNeckPivot, "CollarStrap", new Vector3(0f, 0.15f, -0.04f), new Vector3(0.31f, 0.07f, 0.31f), saddleRedMat);
            AddSphere(_reindeerNeckPivot, "CollarBell", new Vector3(0f, 0.08f, -0.20f), 0.065f, Vector3.One, brassBellMat);

            Node3D headNode = new() { Name = "ReindeerHead", Position = new Vector3(0f, 0.48f, -0.14f), Rotation = new Vector3(0.36f, 0f, 0f) };
            _reindeerNeckPivot.AddChild(headNode);

            AddCapsule(headNode, "Skull", new Vector3(0f, 0.04f, -0.10f), 0.125f, 0.44f, new Vector3(0.92f, 0.92f, 1.0f),
                winterCoatMat, new Vector3(Mathf.Pi * 0.5f, 0f, 0f));
            AddSphere(headNode, "Muzzle", new Vector3(0f, 0.02f, -0.30f), 0.078f, new Vector3(0.90f, 0.85f, 1.10f), darkMuzzleMat);
            AddSphere(headNode, "LeftEye", new Vector3(-0.105f, 0.08f, -0.12f), 0.026f, Vector3.One, hoofMat);
            AddSphere(headNode, "RightEye", new Vector3(0.105f, 0.08f, -0.12f), 0.026f, Vector3.One, hoofMat);
            AddBox(headNode, "LeftEar", new Vector3(-0.15f, 0.13f, 0.02f), new Vector3(0.12f, 0.05f, 0.06f), winterCoatMat);
            AddBox(headNode, "RightEar", new Vector3(0.15f, 0.13f, 0.02f), new Vector3(0.12f, 0.05f, 0.06f), winterCoatMat);

            // Sweeping Pale Lapland Antler Crown (main beams + brow & upper tines)
            BuildReindeerAntler(headNode, sideSign: -1f, antlerMat);
            BuildReindeerAntler(headNode, sideSign: 1f, antlerMat);

            // 4 Articulated Reindeer Legs + Dark Cloven Hooves
            _reindeerFLPivot = CreateReindeerLeg(_reindeerRoot, "FrontLeftLeg", new Vector3(-0.18f, 0.78f, -0.42f), winterCoatMat, hoofMat);
            _reindeerFRPivot = CreateReindeerLeg(_reindeerRoot, "FrontRightLeg", new Vector3(0.18f, 0.78f, -0.42f), winterCoatMat, hoofMat);
            _reindeerBLPivot = CreateReindeerLeg(_reindeerRoot, "BackLeftLeg", new Vector3(-0.19f, 0.78f, 0.44f), winterCoatMat, hoofMat);
            _reindeerBRPivot = CreateReindeerLeg(_reindeerRoot, "BackRightLeg", new Vector3(0.19f, 0.78f, 0.44f), winterCoatMat, hoofMat);
        }

        private static void BuildReindeerAntler(Node parent, float sideSign, StandardMaterial3D antlerMat)
        {
            Node3D root = new()
            {
                Position = new Vector3(sideSign * 0.08f, 0.15f, -0.02f),
                Rotation = new Vector3(-0.34f, 0f, -sideSign * 0.42f)
            };
            parent.AddChild(root);

            AddCylinder(root, "MainBeam", new Vector3(0f, 0.28f, 0f), 0.022f, 0.56f, antlerMat);
            MeshInstance3D browTine = new()
            {
                Mesh = new CylinderMesh { TopRadius = 0.010f, BottomRadius = 0.018f, Height = 0.26f, RadialSegments = 8 },
                Position = new Vector3(0f, 0.16f, -0.10f),
                Rotation = new Vector3(0.85f, 0f, 0f),
                MaterialOverride = antlerMat
            };
            root.AddChild(browTine);

            MeshInstance3D crownTine1 = new()
            {
                Mesh = new CylinderMesh { TopRadius = 0.010f, BottomRadius = 0.018f, Height = 0.28f, RadialSegments = 8 },
                Position = new Vector3(sideSign * 0.06f, 0.46f, -0.06f),
                Rotation = new Vector3(0.48f, 0f, -sideSign * 0.35f),
                MaterialOverride = antlerMat
            };
            root.AddChild(crownTine1);

            MeshInstance3D crownTine2 = new()
            {
                Mesh = new CylinderMesh { TopRadius = 0.009f, BottomRadius = 0.016f, Height = 0.24f, RadialSegments = 8 },
                Position = new Vector3(-sideSign * 0.04f, 0.52f, 0.06f),
                Rotation = new Vector3(-0.38f, 0f, sideSign * 0.28f),
                MaterialOverride = antlerMat
            };
            root.AddChild(crownTine2);
        }

        private static Node3D CreateReindeerLeg(Node parent, string name, Vector3 pivotPos, StandardMaterial3D coatMat, StandardMaterial3D hoofMat)
        {
            Node3D pivot = new() { Name = name, Position = pivotPos };
            parent.AddChild(pivot);
            AddCapsule(pivot, name + "Limb", new Vector3(0f, -0.36f, 0f), 0.062f, 0.72f, Vector3.One, coatMat);
            AddBox(pivot, name + "Hoof", new Vector3(0f, -0.73f, -0.02f), new Vector3(0.11f, 0.09f, 0.14f), hoofMat);
            return pivot;
        }

        private static Node3D CreateCapsuleLimb(Node parent, string name, Vector3 pivotPos, float radius, float height, StandardMaterial3D mat)
        {
            Node3D pivot = new() { Name = name, Position = pivotPos };
            parent.AddChild(pivot);
            MeshInstance3D mesh = new()
            {
                Name = name + "Mesh",
                Mesh = new CapsuleMesh { Radius = radius, Height = height, RadialSegments = 12, Rings = 4 },
                Position = new Vector3(0f, -height * 0.45f, 0f),
                MaterialOverride = mat
            };
            pivot.AddChild(mesh);
            return pivot;
        }

        private static void AddCapsule(
            Node parent,
            string name,
            Vector3 pos,
            float radius,
            float height,
            Vector3 scale,
            StandardMaterial3D mat,
            Vector3? rotEuler = null)
        {
            MeshInstance3D mesh = new()
            {
                Name = name,
                Mesh = new CapsuleMesh { Radius = radius, Height = height, RadialSegments = 14, Rings = 4 },
                Position = pos,
                Scale = scale,
                Rotation = rotEuler ?? Vector3.Zero,
                MaterialOverride = mat
            };
            parent.AddChild(mesh);
        }

        private static void AddSphere(Node parent, string name, Vector3 pos, float radius, Vector3 scale, StandardMaterial3D mat)
        {
            MeshInstance3D mesh = new()
            {
                Name = name,
                Mesh = new SphereMesh { Radius = radius, Height = radius * 2f, RadialSegments = 14, Rings = 8 },
                Position = pos,
                Scale = scale,
                MaterialOverride = mat
            };
            parent.AddChild(mesh);
        }

        private static void AddBox(Node parent, string name, Vector3 pos, Vector3 size, StandardMaterial3D mat)
        {
            MeshInstance3D mesh = new()
            {
                Name = name,
                Mesh = new BoxMesh { Size = size },
                Position = pos,
                MaterialOverride = mat
            };
            parent.AddChild(mesh);
        }

        private static void AddCylinder(Node parent, string name, Vector3 pos, float radius, float height, StandardMaterial3D mat)
        {
            MeshInstance3D mesh = new()
            {
                Name = name,
                Mesh = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = height, RadialSegments = 10 },
                Position = pos,
                MaterialOverride = mat
            };
            parent.AddChild(mesh);
        }

        private static void AddHorn(Node parent, Vector3 pos, float tiltZ, StandardMaterial3D mat)
        {
            MeshInstance3D horn = new()
            {
                Mesh = new CylinderMesh { TopRadius = 0.01f, BottomRadius = 0.045f, Height = 0.24f, RadialSegments = 8 },
                Position = pos,
                Rotation = new Vector3(0.2f, 0f, tiltZ),
                MaterialOverride = mat
            };
            parent.AddChild(horn);
        }

        private static StandardMaterial3D WithHeroRim(StandardMaterial3D source, float rim = 0.28f, float rimTint = 0.36f)
        {
            StandardMaterial3D mat = source.Duplicate() as StandardMaterial3D ?? source;
            mat.RimEnabled = true;
            mat.Rim = rim;
            mat.RimTint = rimTint;
            return mat;
        }

        private static StandardMaterial3D CreatePbrMaterial(Color albedo, float metallic, float roughness, float rim = 0.22f)
        {
            return new StandardMaterial3D
            {
                AlbedoColor = albedo,
                Metallic = metallic,
                Roughness = roughness,
                RimEnabled = true,
                Rim = rim,
                RimTint = 0.32f
            };
        }

        private static StandardMaterial3D CreateEmissiveMaterial(Color color, float energy)
        {
            return new StandardMaterial3D
            {
                AlbedoColor = color,
                EmissionEnabled = true,
                Emission = color,
                EmissionEnergyMultiplier = energy,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            };
        }
    }
}
