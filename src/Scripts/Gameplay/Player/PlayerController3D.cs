using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using BeyondTheWall.Core.Audio;
using BeyondTheWall.Core.Contracts;
using BeyondTheWall.Core.Input;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Combat;
using BeyondTheWall.Gameplay.Enemies;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.Gameplay.Player
{
    /// <summary>
    /// Root 3D player character controller implementing movement, camera-relative controls,
    /// directional dodge-roll with i-frames, potion usage, respawn at Rovakylä Camp,
    /// <see cref="IDamageable"/> damage handling, and all 12 Warrior/Sorcerer combat abilities.
    /// </summary>
    public partial class PlayerController3D : CharacterBody3D, IDamageable
    {
        private const float Gravity = 24.0f;
        private const float BaseMoveSpeed = 6.6f;
        private const float SprintMultiplier = 1.24f;
        private const float ReindeerMountMultiplier = 1.72f;
        private const float ReindeerGallopMultiplier = 1.28f;
        private const float JumpVelocity = 9.8f;
        private const float MaxStepHeight = 0.72f;
        private const float DodgeDuration = 0.48f;
        private const float DodgeSpeed = 15.5f;
        private const float DodgeCooldown = 1.05f;
        private static readonly Vector3 CampRespawnFallback = new(0f, 3f, 2f);

        private static readonly string[] SkillActions =
        {
            "skill_primary",
            "skill_core",
            "skill_1",
            "skill_2",
            "skill_3",
            "skill_4"
        };

        private readonly Dictionary<string, float> _cooldownRemaining = new(StringComparer.Ordinal);
        private readonly Dictionary<string, float> _cooldownDuration = new(StringComparer.Ordinal);
        private readonly Random _rng = new();

        private PlayerVisualBuilder _visualBuilder = null!;
        private ThirdPersonCameraRig _cameraRig = null!;

        private float _facingYaw;
        private float _invulnerableTimer;
        private float _dodgeTimer;
        private float _dodgePopupCooldown;
        private float _pendingPrimaryAttackTimer;
        private Vector3 _dodgeDirection = Vector3.Forward;
        private float _resourceWarnCooldown;
        private float _lockedSkillWarnCooldown;
        private float _mountLockoutTimer;
        private float _mountLockoutWarnCooldown;
        private Node3D? _lastAttacker;
        private static ImageTexture? _snowCrystalTex;

        // Active buff & sustained skill timers
        private float _warcryBuffTimer;
        private float _graniteSkinTimer;
        private float _wrathOfKalevaTimer;
        private float _permafrostBarrierTimer;
        private float _tempestRemainingTimer;
        private float _tempestTickTimer;
        private bool _isFellLeaping;
        private float _fellLeapAirTime;
        private bool _isRespawning;
        private Vector3 _throneSeatPos;
        private Vector3 _throneStandPos;

        /// <summary>
        /// Gets the active singleton player controller in the scene tree.
        /// </summary>
        public static PlayerController3D? Instance { get; private set; }

        /// <inheritdoc />
        public string DisplayName => GameSession.Instance?.ActiveCharacter?.CharacterName ?? "Wanderer";

        /// <inheritdoc />
        public bool IsEnemy => false;

        /// <inheritdoc />
        public bool IsAlive => (GameSession.Instance?.CurrentHealth ?? 1f) > 0f
            && GameSession.Instance?.IsPlayerDead != true
            && !_isRespawning;

        /// <inheritdoc />
        public Vector3 TargetCenterGlobal => GlobalPosition + new Vector3(0f, 1.05f, 0f);

        /// <summary>
        /// True while the hero is mid-dodge roll or inside dodge invulnerability frames (<c>[Shift]</c>).
        /// </summary>
        public bool IsDodging => _dodgeTimer > 0f || _invulnerableTimer > 0f;

        public const float DismountHitLockoutSeconds = 20.0f;

        /// <summary>
        /// True while the hero is riding Valkko the Lapland Reindeer (<c>[Z]</c>).
        /// </summary>
        public bool IsMounted { get; private set; }

        /// <summary>
        /// True while the hero is seated atop Vorna's Trophy Antler Throne (<c>[E]</c>).
        /// </summary>
        public bool IsSeatedOnThrone { get; private set; }

        /// <summary>
        /// Remaining cooldown in seconds before the hero can remount after being knocked off by a hit.
        /// </summary>
        public float MountLockoutRemainingSeconds => _mountLockoutTimer;

        /// <summary>
        /// Currently active Ancient Sámi Seita Shrine blessing, if any.
        /// </summary>
        public SeitaBlessingKind ActiveShrineBlessing { get; private set; }

        /// <summary>
        /// Remaining duration in seconds for <see cref="ActiveShrineBlessing"/>.
        /// </summary>
        public float ActiveShrineRemainingSeconds { get; private set; }

        /// <summary>
        /// Gets the player's current horizontal forward facing direction in world space.
        /// </summary>
        public Vector3 FacingForwardFlat =>
            new Vector3(-Mathf.Sin(_facingYaw), 0f, -Mathf.Cos(_facingYaw)).Normalized();

        /// <inheritdoc />
        public override void _EnterTree()
        {
            Instance = this;
            if (!IsInGroup("player"))
            {
                AddToGroup("player");
            }
        }

        /// <inheritdoc />
        public override void _ExitTree()
        {
            if (GameSession.Instance != null)
            {
                GameSession.Instance.SessionStarted -= OnSessionStarted;
                GameSession.Instance.PlayerDied -= OnPlayerDied;
                GameSession.Instance.PlayerRespawned -= OnPlayerRespawned;
                GameSession.Instance.InventoryOrEquipmentChanged -= SyncHeroWeaponVisuals;
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <inheritdoc />
        public override void _Ready()
        {
            CollisionLayer = 2u;
            CollisionMask = 1u;
            FloorSnapLength = 0.48f;
            FloorMaxAngle = Mathf.DegToRad(52f);

            EnsureCollisionShape();
            EnsureVisualBuilder();
            EnsureCameraRig();
            EnsureSnowfallWeather();

            if (GameSession.Instance != null)
            {
                GameSession.Instance.SessionStarted += OnSessionStarted;
                GameSession.Instance.PlayerDied += OnPlayerDied;
                GameSession.Instance.PlayerRespawned += OnPlayerRespawned;
                GameSession.Instance.InventoryOrEquipmentChanged += SyncHeroWeaponVisuals;
            }

            CharacterClassType initialClass = GameSession.Instance?.ActiveCharacter?.ClassType
                ?? CharacterClassType.Warrior;
            RebuildClassVisuals(initialClass);
        }

        /// <summary>
        /// Rebuilds the articulated 3D character rig and weapon for the specified class archetype.
        /// </summary>
        public void RebuildClassVisuals(CharacterClassType classType)
        {
            if (IsInstanceValid(_visualBuilder))
            {
                _visualBuilder.Rebuild(classType);
                _visualBuilder.SetMounted(IsMounted);
                SyncHeroWeaponVisuals();
            }
        }

        private void SyncHeroWeaponVisuals()
        {
            if (!IsInstanceValid(_visualBuilder))
            {
                return;
            }

            CharacterSaveData? character = GameSession.Instance?.ActiveCharacter;
            if (character?.EquippedItems != null &&
                character.EquippedItems.TryGetValue(EquipmentSlot.MainHand, out ItemData? mainHand) &&
                mainHand is not null)
            {
                bool hasTemper = mainHand.Affixes.Exists(a => a.IsCrafted);
                _visualBuilder.SyncEquippedWeaponVisuals(mainHand.Rarity, mainHand.UpgradeRank, hasTemper, mainHand.DisplayName);
            }
            else
            {
                _visualBuilder.SyncEquippedWeaponVisuals(ItemRarity.Common, 0, false, null);
            }

            if (character?.EquippedItems != null &&
                character.EquippedItems.TryGetValue(EquipmentSlot.OffHand, out ItemData? offHand) &&
                offHand is not null)
            {
                _visualBuilder.SyncEquippedOffHandVisuals(true, offHand.Rarity, offHand.DisplayName);
            }
            else
            {
                _visualBuilder.SyncEquippedOffHandVisuals(false, ItemRarity.Common, null);
            }

            ItemRarity helmRarity = (character?.EquippedItems != null &&
                character.EquippedItems.TryGetValue(EquipmentSlot.Helm, out ItemData? helmItem) &&
                helmItem is not null)
                ? helmItem.Rarity
                : ItemRarity.Common;
            ItemRarity chestRarity = (character?.EquippedItems != null &&
                character.EquippedItems.TryGetValue(EquipmentSlot.Chest, out ItemData? chestItem) &&
                chestItem is not null)
                ? chestItem.Rarity
                : ItemRarity.Common;
            _visualBuilder.SyncEquippedArmorVisuals(helmRarity, chestRarity);
        }

        /// <summary>
        /// Summons or dismisses Valkko the Lapland Reindeer mount (<c>[Z]</c>) once unlocked via Ukko Joulupukki's quest.
        /// </summary>
        public bool TryToggleMount()
        {
            if (IsMounted)
            {
                DismountImmediate(playVfx: true);
                return true;
            }

            if (!IsAlive || _isFellLeaping || _dodgeTimer > 0f)
            {
                return false;
            }

            CharacterSaveData? character = GameSession.Instance?.ActiveCharacter;
            if (character is null || !character.ReindeerUnlocked)
            {
                GameSession.Instance?.PostNotification(
                    "▶ Mount Locked — Speak to Ukko Joulupukki in Rovakylä Village to earn Valkko the Lapland Reindeer!");
                return false;
            }

            if (_mountLockoutTimer > 0f)
            {
                if (_mountLockoutWarnCooldown <= 0f)
                {
                    _mountLockoutWarnCooldown = 1.2f;
                    int secs = Mathf.CeilToInt(_mountLockoutTimer);
                    GameSession.Instance?.PostNotification(
                        $"⚠ Valkko Spooked! Cannot remount for {secs}s after being knocked off.");
                }
                return false;
            }

            IsMounted = true;
            _visualBuilder.SetMounted(true);
            NordicAudioService.Play(NordicSfxKind.ReindeerSleighBells);
            CombatVfxFactory.SpawnAuraPulse(
                GetVfxParent(),
                this,
                GlobalPosition,
                2.4f,
                new Color(0.85f, 0.94f, 1.0f),
                0.45f,
                1);
            return true;
        }

        /// <summary>
        /// Immediately dismounts the player from the Lapland Reindeer (for example when entering combat or falling).
        /// </summary>
        public void DismountImmediate(bool playVfx = false)
        {
            if (!IsMounted)
            {
                return;
            }

            IsMounted = false;
            if (IsInstanceValid(_visualBuilder))
            {
                _visualBuilder.SetMounted(false);
            }

            if (playVfx && IsInsideTree())
            {
                CombatVfxFactory.SpawnAuraPulse(
                    GetVfxParent(),
                    this,
                    GlobalPosition,
                    1.9f,
                    new Color(0.80f, 0.88f, 0.98f),
                    0.35f,
                    1);
            }
        }

        /// <summary>
        /// Seats or stands the hero upon Vorna's Trophy Antler Throne at the Routamuuri Crucible.
        /// </summary>
        public void ToggleSitOnVornaThrone(Vector3 seatPos, Vector3 standPos)
        {
            if (IsSeatedOnThrone)
            {
                StandUpFromThrone();
                return;
            }

            if (!IsAlive || _isFellLeaping || _dodgeTimer > 0f)
            {
                return;
            }

            DismountImmediate(playVfx: false);
            IsSeatedOnThrone = true;
            _throneSeatPos = seatPos;
            _throneStandPos = standPos;
            GlobalPosition = seatPos;
            Velocity = Vector3.Zero;
            _facingYaw = Mathf.Pi;
            _visualBuilder.SetSeatedOnThrone(true);
            GameSession.Instance?.PostNotification(
                "♛ Seated upon Vorna's Antler Throne — Press [E] or move [WASD] to rise.");
        }

        /// <summary>
        /// Immediately stands the hero back onto the front dais of Vorna's Trophy Antler Throne.
        /// </summary>
        public void StandUpFromThrone()
        {
            if (!IsSeatedOnThrone)
            {
                return;
            }

            IsSeatedOnThrone = false;
            GlobalPosition = _throneStandPos;
            Velocity = Vector3.Zero;
            if (IsInstanceValid(_visualBuilder))
            {
                _visualBuilder.SetSeatedOnThrone(false);
            }
        }

        /// <summary>
        /// Returns the remaining cooldown in seconds for the given skill or dodge action.
        /// </summary>
        public float GetCooldownRemaining(string actionName)
        {
            return _cooldownRemaining.TryGetValue(actionName, out float rem) ? Mathf.Max(0f, rem) : 0f;
        }

        /// <summary>
        /// Returns the total effective cooldown duration in seconds for the given action.
        /// </summary>
        public float GetCooldownDuration(string actionName)
        {
            if (_cooldownDuration.TryGetValue(actionName, out float dur) && dur > 0f)
            {
                return dur;
            }

            CharacterSaveData? character = GameSession.Instance?.ActiveCharacter;
            CharacterClassType classType = character?.ClassType ?? CharacterClassType.Warrior;
            int rank = Math.Max(1, SkillTreeCatalog.GetAllocatedActionSkillRank(character, actionName));
            return ApplyCooldownReduction(GetBaseCooldown(classType, actionName, rank));
        }

        /// <summary>
        /// Clears temporary post-respawn invulnerability during single-frame <c>--self-test</c> combat checks.
        /// </summary>
        public void ClearSpawnInvulnerabilityForTest()
        {
            _invulnerableTimer = 0f;
            _dodgeTimer = 0f;
        }

        /// <summary>
        /// Clears any mount hit-lockout cooldown during <c>--self-test</c> checks.
        /// </summary>
        public void ClearMountLockoutForTest()
        {
            _mountLockoutTimer = 0f;
            _mountLockoutWarnCooldown = 0f;
        }

        /// <summary>
        /// Executes the named skill slot deterministically for automated <c>--self-test</c> verification,
        /// bypassing modal and mouse-capture UI checks.
        /// </summary>
        public bool ExecuteSkillForTest(string actionName)
        {
            return TryExecuteSkill(actionName);
        }

        /// <summary>
        /// Grants a 90-second Kalevala Seita Shrine blessing and restores health/resource on activation.
        /// </summary>
        public void GrantShrineBlessing(SeitaBlessingKind kind, float durationSeconds = 90.0f)
        {
            ActiveShrineBlessing = kind;
            ActiveShrineRemainingSeconds = MathF.Max(1f, durationSeconds);
            if (GameSession.Instance is { } session)
            {
                session.Heal(session.Stats.MaxHealth * 0.50f);
                session.RestoreResource(session.Stats.MaxResource);
            }
        }

        /// <inheritdoc />
        public float ApplyDamage(DamageInfo damage)
        {
            if (!IsAlive)
            {
                return 0f;
            }

            if (ThirdPersonCameraRig.Instance?.IsBossCinematicActive == true)
            {
                return 0f;
            }

            if (_invulnerableTimer > 0f)
            {
                ChallengeDungeonService.RecordDodgeSuccess();
                if (_dodgePopupCooldown <= 0f)
                {
                    _dodgePopupCooldown = 0.36f;
                    BeyondTheWall.Gameplay.Enemies.FloatingText3D.SpawnStatusCallout(
                        GetVfxParent(),
                        TargetCenterGlobal + new Vector3(0f, 0.72f, 0f),
                        "✦ DODGED!",
                        new Color(0.52f, 0.96f, 1.0f));
                }
                return 0f;
            }

            float mitigation = 1.0f;
            if (_graniteSkinTimer > 0f)
            {
                mitigation *= 0.55f;
            }

            if (_permafrostBarrierTimer > 0f)
            {
                mitigation *= 0.65f;
            }

            if (ActiveShrineRemainingSeconds > 0f && ActiveShrineBlessing == SeitaBlessingKind.TapioBearMight)
            {
                mitigation *= 0.75f;
            }

            DamageInfo adjusted = damage with { RawDamage = damage.RawDamage * mitigation };
            float healthLost = GameSession.Instance?.TakePlayerDamage(adjusted) ?? 0f;
            if (healthLost > 0f)
            {
                StandUpFromThrone();
                if (adjusted.Attacker is Node3D atkNode && IsInstanceValid(atkNode))
                {
                    _lastAttacker = atkNode;
                }
                _cameraRig?.NotifyAttackerHit(adjusted.Attacker as Node3D, adjusted.HitOrigin);
                ChallengeDungeonService.RecordPlayerDamageTaken(healthLost, adjusted.Element);
                if (IsMounted)
                {
                    DismountImmediate(playVfx: true);
                    _mountLockoutTimer = DismountHitLockoutSeconds;
                    _mountLockoutWarnCooldown = 1.2f;
                    NordicAudioService.Play(NordicSfxKind.HeavySlam, 0.72f);
                    BeyondTheWall.Gameplay.Enemies.FloatingText3D.SpawnStatusCallout(
                        GetVfxParent(),
                        TargetCenterGlobal + new Vector3(0f, 0.85f, 0f),
                        $"⚠ UNMOUNTED! ({(int)DismountHitLockoutSeconds}s)",
                        new Color(1.0f, 0.62f, 0.24f));
                    GameSession.Instance?.PostNotification(
                        $"⚠ Knocked off Valkko! Cannot remount for {(int)DismountHitLockoutSeconds}s.");
                }
            }

            if (healthLost > 0.5f)
            {
                float maxHp = MathF.Max(1f, GameSession.Instance?.Stats.MaxHealth ?? 100f);
                float hitFraction = Mathf.Clamp(healthLost / maxHp, 0.04f, 0.85f);
                BeyondTheWall.UI.HudOverlay.Instance?.TriggerHitVignette(
                    Mathf.Clamp(0.28f + hitFraction * 1.15f, 0.28f, 0.95f),
                    adjusted.Element == DamageElement.Cold);
                _cameraRig?.TriggerScreenShake(
                    Mathf.Clamp(0.045f + hitFraction * 0.28f, 0.045f, 0.18f),
                    0.16f);
            }

            if (adjusted.KnockbackForce > 0f)
            {
                Vector3 pushDir = GlobalPosition - adjusted.HitOrigin;
                pushDir.Y = 0f;
                if (pushDir.LengthSquared() > 0.001f)
                {
                    Velocity += pushDir.Normalized() * Mathf.Min(9f, adjusted.KnockbackForce);
                }
            }

            if (_permafrostBarrierTimer > 0f && adjusted.Attacker is IDamageable attacker && attacker.IsEnemy && attacker.IsAlive)
            {
                attacker.ApplyDamage(BuildDamageInfo(0.35f, DamageElement.Cold, 0f, 2.0f));
            }

            return healthLost;
        }

        /// <inheritdoc />
        public override void _UnhandledInput(InputEvent @event)
        {
            if (GameSession.Instance?.ActiveCharacter is null ||
                GameSession.Instance.IsUiModalOpen ||
                !IsAlive)
            {
                return;
            }

            bool lockPressed = (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Tab })
                || (@event is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.RightStick });
            if (lockPressed)
            {
                ToggleTargetLock();
                GetViewport()?.SetInputAsHandled();
            }
            else if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } &&
                GetViewport()?.GuiGetHoveredControl() is null &&
                InputDeviceManager.Instance?.IsActionBoundToMouseButton("skill_primary", MouseButton.Left) == true)
            {
                _pendingPrimaryAttackTimer = 0.16f;
            }
        }

        /// <inheritdoc />
        public override void _PhysicsProcess(double delta)
        {
            float dt = Mathf.Min((float)delta, 0.04f);
            if (dt <= 0f)
            {
                return;
            }

            TickTimers(dt);
            if (_dodgePopupCooldown > 0f)
            {
                _dodgePopupCooldown = MathF.Max(0f, _dodgePopupCooldown - dt);
            }
            if (_pendingPrimaryAttackTimer > 0f)
            {
                _pendingPrimaryAttackTimer = MathF.Max(0f, _pendingPrimaryAttackTimer - dt);
            }
            if (ThirdPersonCameraRig.Instance?.IsBossCinematicActive != true)
            {
                UpdateSustainedSkills(dt);
            }
            UpdateAuraVisuals();

            Vector3 velocity = Velocity;
            if (!IsOnFloor())
            {
                velocity.Y -= Gravity * dt;
            }

            bool canControl = GameSession.Instance?.ActiveCharacter != null
                && GameSession.Instance.IsUiModalOpen == false
                && ThirdPersonCameraRig.Instance?.IsBossCinematicActive != true;

            if (canControl && _cameraRig.ConsumeQuickMiddleClick())
            {
                ToggleTargetLock();
            }

            if (!canControl)
            {
                IsPlayerActivelyMoving = false;
                velocity.X = Mathf.MoveToward(velocity.X, 0f, 24f * dt);
                velocity.Z = Mathf.MoveToward(velocity.Z, 0f, 24f * dt);
                Velocity = velocity;
                MoveAndSlide();
                ClampToTerrainFloor();
                _visualBuilder.UpdateAnimation(dt, Vector3.Zero, IsOnFloor(), false);
                return;
            }

            Vector2 moveInput = GetMoveInputVector();
            IsPlayerActivelyMoving = moveInput.LengthSquared() > 0.04f;
            Vector3 desiredMoveDir = ComputeCameraRelativeDirection(moveInput);

            if (IsSeatedOnThrone)
            {
                if (moveInput.LengthSquared() > 0.04f ||
                    IsActionJustPressedSafe("jump_interact") ||
                    IsActionJustPressedSafe("dodge") ||
                    IsActionJustPressedSafe("toggle_mount"))
                {
                    StandUpFromThrone();
                }
                else
                {
                    GlobalPosition = _throneSeatPos;
                    Velocity = Vector3.Zero;
                    _facingYaw = Mathf.Pi;
                    HandleCombatInputs();
                    _visualBuilder.Rotation = new Vector3(0f, _facingYaw, 0f);
                    _visualBuilder.UpdateAnimation(dt, Vector3.Zero, true, false);
                    return;
                }
            }

            if (_dodgeTimer > 0f)
            {
                velocity.X = _dodgeDirection.X * DodgeSpeed;
                velocity.Z = _dodgeDirection.Z * DodgeSpeed;
            }
            else if (_isFellLeaping)
            {
                _fellLeapAirTime += dt;
                if ((IsOnFloor() && _fellLeapAirTime >= 0.18f) || _fellLeapAirTime >= 1.25f)
                {
                    CompleteFellLeapSlam();
                    velocity.X = 0f;
                    velocity.Z = 0f;
                }
            }
            else
            {
                if (IsActionJustPressedSafe("toggle_mount"))
                {
                    TryToggleMount();
                }

                float speedScale = GameSession.Instance?.Stats.MoveSpeedMultiplier ?? 1.0f;
                if (_warcryBuffTimer > 0f)
                {
                    speedScale *= 1.25f;
                }

                if (ActiveShrineRemainingSeconds > 0f && ActiveShrineBlessing == SeitaBlessingKind.UkkoStormHaste)
                {
                    speedScale *= 1.25f;
                }

                if (IsMounted)
                {
                    speedScale *= ReindeerMountMultiplier;
                    if (IsSprinting(moveInput))
                    {
                        speedScale *= ReindeerGallopMultiplier;
                    }
                }
                else if (IsSprinting(moveInput))
                {
                    speedScale *= SprintMultiplier;
                }

                float moveSpeed = BaseMoveSpeed * speedScale;
                if (desiredMoveDir.LengthSquared() > 0.001f)
                {
                    velocity.X = Mathf.MoveToward(velocity.X, desiredMoveDir.X * moveSpeed, 46f * dt);
                    velocity.Z = Mathf.MoveToward(velocity.Z, desiredMoveDir.Z * moveSpeed, 46f * dt);
                    RotateFacingToward(desiredMoveDir, dt * 13f);
                }
                else
                {
                    velocity.X = Mathf.MoveToward(velocity.X, 0f, 38f * dt);
                    velocity.Z = Mathf.MoveToward(velocity.Z, 0f, 38f * dt);
                }

                if (IsOnFloor() && IsActionJustPressedSafe("jump_interact"))
                {
                    velocity.Y = IsMounted ? JumpVelocity * 1.12f : JumpVelocity;
                }

                if (!IsMounted && IsActionJustPressedSafe("dodge") && GetCooldownRemaining("dodge") <= 0f)
                {
                    StartDodge(desiredMoveDir, moveInput);
                    velocity.X = _dodgeDirection.X * DodgeSpeed;
                    velocity.Z = _dodgeDirection.Z * DodgeSpeed;
                }
            }

            Velocity = velocity;
            bool stepWasOnFloor = IsOnFloor();
            Vector3 stepPreMovePos = GlobalPosition;
            MoveAndSlide();
            if (stepWasOnFloor && _dodgeTimer <= 0f && !_isFellLeaping && velocity.Y <= 0.1f && desiredMoveDir.LengthSquared() > 0.001f)
            {
                TryAutoStepUp(stepPreMovePos, velocity, dt);
            }
            ClampToTerrainFloor();
            QuestService.CheckPlayerLocationObjectives(GlobalPosition);
            BeyondTheWall.UI.WorldMapService.RevealAround(GlobalPosition, 58f);

            if (GlobalPosition.Z < -728.5f &&
                GameSession.Instance?.ActiveCharacter is { GateTrialCompleted: true, BeyondTheWallHeraldShown: false } victorHero)
            {
                victorHero.BeyondTheWallHeraldShown = true;
                NordicAudioService.Play(NordicSfxKind.LevelUpHorn);
                GameSession.Instance.SaveActiveCharacter();
                BeyondTheWall.UI.GameUiRoot.Instance?.ShowActOneVictoryHerald();
            }

            if (IsActionJustPressedSafe("use_potion"))
            {
                if (GameSession.Instance?.TryUsePotion() == true)
                {
                    NordicAudioService.Play(NordicSfxKind.PotionGulp);
                    CombatVfxFactory.SpawnAuraPulse(
                        GetVfxParent(),
                        this,
                        GlobalPosition,
                        2.1f,
                        new Color(0.28f, 0.95f, 0.48f),
                        0.55f,
                        1);
                }
            }

            HandleCombatInputs();

            Vector3 horizVel = new(Velocity.X, 0f, Velocity.Z);
            _visualBuilder.Rotation = new Vector3(0f, _facingYaw, 0f);
            _visualBuilder.UpdateAnimation(dt, horizVel, IsOnFloor(), _dodgeTimer > 0f);
        }

        private void OnSessionStarted()
        {
            StandUpFromThrone();
            DismountImmediate(playVfx: false);
            _cooldownRemaining.Clear();
            _cooldownDuration.Clear();
            _warcryBuffTimer = 0f;
            _graniteSkinTimer = 0f;
            _wrathOfKalevaTimer = 0f;
            _permafrostBarrierTimer = 0f;
            _tempestRemainingTimer = 0f;
            ActiveShrineBlessing = SeitaBlessingKind.None;
            ActiveShrineRemainingSeconds = 0f;
            _lockedSkillWarnCooldown = 0f;
            _mountLockoutTimer = 0f;
            _mountLockoutWarnCooldown = 0f;
            _lastAttacker = null;
            _cameraRig?.ClearLockedTarget();
            _visualBuilder.SetFallenPose(false);
            if (GameSession.Instance?.ActiveCharacter is CharacterSaveData character)
            {
                RebuildClassVisuals(character.ClassType);
            }
            if (MathF.Abs(GlobalPosition.X) > 475f ||
                GlobalPosition.Z > 110f ||
                GlobalPosition.Z < -760f ||
                ChallengeDungeonService.IsInsideDungeonBounds(GlobalPosition))
            {
                Velocity = Vector3.Zero;
                GlobalPosition = (LaplandWorldBuilder.Instance?.TownSpawnPoint ?? CampRespawnFallback) + new Vector3(0f, 0.8f, 0f);
            }
        }

        private void OnPlayerDied(PlayerDeathReport report)
        {
            StandUpFromThrone();
            DismountImmediate(playVfx: false);
            _lastAttacker = null;
            _cameraRig?.ClearLockedTarget();
            ActiveShrineBlessing = SeitaBlessingKind.None;
            ActiveShrineRemainingSeconds = 0f;
            _dodgeTimer = 0f;
            _isFellLeaping = false;
            Velocity = Vector3.Zero;
            _visualBuilder.SetFallenPose(true);
            if (GetParent() is Node parentNode)
            {
                PlayerDeathstone3D.SpawnAt(parentNode, GlobalPosition, DisplayName, report.PlayerLevelAtDeath);
            }
        }

        private void OnPlayerRespawned()
        {
            StandUpFromThrone();
            DismountImmediate(playVfx: false);
            _mountLockoutTimer = 0f;
            _mountLockoutWarnCooldown = 0f;
            _lastAttacker = null;
            _cameraRig?.ClearLockedTarget();
            _visualBuilder.SetFallenPose(false);
            RespawnAtCamp();
        }

        private void HandleCombatInputs()
        {
            if (_dodgeTimer > 0f)
            {
                return;
            }

            bool mouseOverUi = GetViewport()?.GuiGetHoveredControl() != null;
            bool quickRmb = _cameraRig.ConsumeQuickRightClick();

            if (IsSkillActionTriggered("skill_primary", allowHold: true, mouseOverUi, quickRmb) ||
                (!mouseOverUi && _pendingPrimaryAttackTimer > 0f))
            {
                if (TryExecuteSkill("skill_primary"))
                {
                    _pendingPrimaryAttackTimer = 0f;
                }
            }

            if (IsSkillActionTriggered("skill_core", allowHold: false, mouseOverUi, quickRmb))
            {
                TryExecuteSkill("skill_core");
            }

            if (IsSkillActionTriggered("skill_1", allowHold: false, mouseOverUi, quickRmb))
            {
                TryExecuteSkill("skill_1");
            }

            if (IsSkillActionTriggered("skill_2", allowHold: false, mouseOverUi, quickRmb))
            {
                TryExecuteSkill("skill_2");
            }

            if (IsSkillActionTriggered("skill_3", allowHold: false, mouseOverUi, quickRmb))
            {
                TryExecuteSkill("skill_3");
            }

            if (IsSkillActionTriggered("skill_4", allowHold: false, mouseOverUi, quickRmb))
            {
                TryExecuteSkill("skill_4");
            }
        }

        private bool IsSkillActionTriggered(string actionName, bool allowHold, bool mouseOverUi, bool quickRmb)
        {
            InputDeviceManager? inputMgr = InputDeviceManager.Instance;
            if (inputMgr?.CurrentDevice == InputDeviceType.Gamepad)
            {
                if (actionName == "skill_core" && Input.GetJoyAxis(0, JoyAxis.TriggerRight) > 0.45f)
                {
                    return true;
                }

                return allowHold
                    ? (IsActionJustPressedSafe(actionName) || IsActionPressedSafe(actionName))
                    : IsActionJustPressedSafe(actionName);
            }

            if (inputMgr?.IsActionBoundToMouseButton(actionName, MouseButton.Right) == true)
            {
                return !mouseOverUi && quickRmb;
            }

            if (inputMgr?.IsActionBoundToAnyMouseButton(actionName) == true)
            {
                if (mouseOverUi)
                {
                    return false;
                }

                if (allowHold &&
                    inputMgr.IsActionBoundToMouseButton(actionName, MouseButton.Left) &&
                    TryReadMacHardwareMouseButton(MouseButton.Left, out bool lmbHeld))
                {
                    return IsActionJustPressedSafe(actionName) || lmbHeld;
                }

                return allowHold
                    ? (IsActionJustPressedSafe(actionName) || IsActionPressedSafe(actionName))
                    : IsActionJustPressedSafe(actionName);
            }

            return allowHold
                ? (IsActionJustPressedSafe(actionName) || IsActionPressedSafe(actionName))
                : IsActionJustPressedSafe(actionName);
        }

        private bool TryExecuteSkill(string actionName)
        {
            CharacterSaveData? character = GameSession.Instance?.ActiveCharacter;
            CharacterClassType classType = character?.ClassType ?? CharacterClassType.Warrior;
            int skillRank = SkillTreeCatalog.GetAllocatedActionSkillRank(character, actionName);

            if (skillRank <= 0)
            {
                if (_lockedSkillWarnCooldown <= 0f)
                {
                    _lockedSkillWarnCooldown = 1.25f;
                    SkillNodeDefinition? lockedNode = SkillTreeCatalog.GetNodeForActionSlot(classType, actionName);
                    string skillTitle = lockedNode?.DisplayName ?? actionName;
                    int reqLvl = lockedNode?.RequiredCharacterLevel ?? 2;
                    GameSession.Instance?.PostNotification(
                        $"[Locked] {skillTitle} is locked — press [K] Skills to unlock (Requires Lv {reqLvl}).");
                }
                return false;
            }

            if (IsMounted)
            {
                DismountImmediate(playVfx: false);
            }

            if (GetCooldownRemaining(actionName) > 0f)
            {
                return false;
            }

            StandUpFromThrone();

            // Face camera/target direction cleanly when casting or swinging.
            Vector3 aimDir = ResolveAimDirection();
            if (aimDir.LengthSquared() > 0.001f)
            {
                _facingYaw = Mathf.Atan2(-aimDir.X, -aimDir.Z);
                _visualBuilder.Rotation = new Vector3(0f, _facingYaw, 0f);
            }

            bool executed = classType == CharacterClassType.Warrior
                ? ExecuteWarriorSkill(actionName, skillRank)
                : ExecuteSorcererSkill(actionName, skillRank);

            if (executed)
            {
                if (classType == CharacterClassType.Warrior)
                {
                    NordicAudioService.Play(actionName is "skill_core" or "skill_3" or "skill_4"
                        ? NordicSfxKind.HeavySlam
                        : actionName == "skill_primary"
                            ? NordicSfxKind.MeleeSwing
                            : NordicSfxKind.FrostWind);
                }
                else
                {
                    NordicAudioService.Play(actionName switch
                    {
                        "skill_core" or "skill_4" => NordicSfxKind.ThunderStrike,
                        "skill_primary" => NordicSfxKind.ArcaneZap,
                        _ => NordicSfxKind.FrostShatter
                    });
                }

                StartCooldown(actionName, GetBaseCooldown(classType, actionName, skillRank));
                if (FindBestAimTarget(18.0f) is Node3D focusedNode)
                {
                    _cameraRig.NotifyCombatFocusTarget(focusedNode);
                }
            }

            return executed;
        }

        private bool ExecuteWarriorSkill(string actionName, int skillRank)
        {
            Node vfxParent = GetVfxParent();
            Vector3 forward = FacingForwardFlat;
            int extra = Math.Max(0, skillRank - 1);

            switch (actionName)
            {
                case "skill_primary":
                {
                    // Iron Bash: melee cleave cone, scales damage (105% + 14%/rank) and Fury (+18 + 3/rank).
                    float dmgMult = 1.05f + (extra * 0.14f);
                    float furyGain = 18f + (extra * 3f);
                    _visualBuilder.PlayAttackSwing();
                    CombatVfxFactory.SpawnMeleeCleaveArc(
                        vfxParent,
                        GlobalPosition,
                        forward,
                        3.4f,
                        Mathf.DegToRad(130f),
                        new Color(0.95f, 0.72f, 0.30f));

                    List<IDamageable> targets = FindEnemiesInCone(GlobalPosition, forward, 3.6f, 75f);
                    foreach (IDamageable enemy in targets)
                    {
                        enemy.ApplyDamage(BuildDamageInfo(dmgMult, DamageElement.Physical, 4.5f, 0f, false, actionName));
                        CombatVfxFactory.SpawnImpactBurst(vfxParent, enemy.TargetCenterGlobal, new Color(1.0f, 0.68f, 0.24f), 7, 0.22f);
                    }

                    GameSession.Instance?.RestoreResource(furyGain);
                    return true;
                }

                case "skill_core":
                {
                    // Hammer of the Ancients: 30 Fury, scales slam damage (155% + 22%/rank) & radius (4.5m + 0.4m/rank).
                    if (!TrySpendResourceOrNotify(30f, "Fury"))
                    {
                        return false;
                    }

                    float slamRadius = 4.5f + (extra * 0.4f);
                    float dmgMult = 1.55f + (extra * 0.22f);

                    _visualBuilder.PlayOverheadSlam();
                    Vector3 slamCenter = GlobalPosition + (forward * 2.1f);
                    CombatVfxFactory.SpawnFireExplosion(
                        vfxParent,
                        slamCenter,
                        slamRadius,
                        0.54f,
                        withRisingPillars: false);
                    NordicAudioService.Play(NordicSfxKind.FireExplosion, 0.72f);
                    _cameraRig.TriggerScreenShake(0.24f, 0.28f);

                    List<IDamageable> targets = FindEnemiesInRadius(slamCenter, slamRadius);
                    foreach (IDamageable enemy in targets)
                    {
                        enemy.ApplyDamage(BuildDamageInfo(dmgMult, DamageElement.Physical, 7.5f, 0f, true, actionName));
                    }

                    if (GameSession.Instance?.Stats.HasUkonVasaraMythic == true)
                    {
                        TriggerUkonVasaraMythicStrike(slamCenter, targets);
                    }

                    return true;
                }

                case "skill_1":
                {
                    // Rallying Warcry: scales Fury (+35 + 7/rank), heal (18% + 4%/rank), and haste duration (5.0s + 0.8s/rank).
                    _visualBuilder.PlaySpellCast();
                    GameSession.Instance?.RestoreResource(35f + (extra * 7f));
                    float maxHp = GameSession.Instance?.Stats.MaxHealth ?? 100f;
                    GameSession.Instance?.Heal(maxHp * (0.18f + (extra * 0.04f)));
                    _warcryBuffTimer = 5.0f + (extra * 0.8f);

                    CombatVfxFactory.SpawnShockwave(
                        vfxParent,
                        GlobalPosition,
                        4.0f,
                        new Color(1.0f, 0.78f, 0.28f),
                        new Color(1.0f, 0.90f, 0.55f),
                        0.42f,
                        10);
                    return true;
                }

                case "skill_2":
                {
                    // Granite Skin: scales heal (30% + 5%/rank) & duration (5.0s + 0.8s/rank), 45% mitigation.
                    _visualBuilder.PlaySpellCast();
                    float maxHp = GameSession.Instance?.Stats.MaxHealth ?? 100f;
                    GameSession.Instance?.Heal(maxHp * (0.30f + (extra * 0.05f)));
                    _graniteSkinTimer = 5.0f + (extra * 0.8f);

                    CombatVfxFactory.SpawnAuraPulse(
                        vfxParent,
                        this,
                        GlobalPosition,
                        2.6f,
                        new Color(0.68f, 0.76f, 0.84f),
                        0.75f,
                        2);
                    return true;
                }

                case "skill_3":
                {
                    // Fell Leap: leaps forward, restores Fury (+15 + 4/rank), & AoE slams on landing.
                    _visualBuilder.PlayOverheadSlam();
                    GameSession.Instance?.RestoreResource(15f + (extra * 4f));
                    _isFellLeaping = true;
                    _fellLeapAirTime = 0f;
                    Velocity = new Vector3(forward.X * 15.5f, 8.6f, forward.Z * 15.5f);

                    CombatVfxFactory.SpawnShockwave(
                        vfxParent,
                        GlobalPosition,
                        2.0f,
                        new Color(0.82f, 0.68f, 0.45f),
                        new Color(0.55f, 0.48f, 0.40f),
                        0.28f,
                        8);
                    return true;
                }

                case "skill_4":
                {
                    // Wrath of Kaleva: Ultimate burst AoE (270% + 65%/rank) + empowering aura (8s + 2s/rank).
                    _visualBuilder.PlayOverheadSlam();
                    GameSession.Instance?.RestoreResource(50f);
                    _wrathOfKalevaTimer = 8.0f + (extra * 2.0f);
                    float ultDmg = 2.70f + (extra * 0.65f);

                    CombatVfxFactory.SpawnFireExplosion(
                        vfxParent,
                        GlobalPosition,
                        6.5f,
                        0.72f,
                        withRisingPillars: true);
                    NordicAudioService.Play(NordicSfxKind.FireExplosion, 0.92f);
                    CombatVfxFactory.SpawnAuraPulse(
                        vfxParent,
                        this,
                        GlobalPosition,
                        3.4f,
                        new Color(1.0f, 0.80f, 0.26f),
                        1.15f,
                        3);
                    _cameraRig.TriggerScreenShake(0.32f, 0.35f);

                    List<IDamageable> targets = FindEnemiesInRadius(GlobalPosition, 6.5f);
                    foreach (IDamageable enemy in targets)
                    {
                        enemy.ApplyDamage(BuildDamageInfo(ultDmg, DamageElement.Fire, 10.0f, 0f, false, actionName));
                    }

                    return true;
                }

                default:
                    return false;
            }
        }

        private bool ExecuteSorcererSkill(string actionName, int skillRank)
        {
            Node vfxParent = GetVfxParent();
            Vector3 castOrigin = _visualBuilder.WeaponTipGlobalPosition;
            Vector3 aimDir = ResolveAimDirection3D(castOrigin);
            int extra = Math.Max(0, skillRank - 1);

            switch (actionName)
            {
                case "skill_primary":
                {
                    // Spark Bolt: scales bolt damage (92% + 14%/rank) and Mana on hit (+10 + 2/rank).
                    float dmgMult = 1.05f + (extra * 0.14f);
                    float manaGain = 10f + (extra * 2f);
                    _visualBuilder.PlayAttackSwing();
                    DamageInfo damage = BuildDamageInfo(dmgMult, DamageElement.Lightning, 1.5f, 0f, false, actionName);
                    CombatVfxFactory.SpawnSparkProjectile(
                        vfxParent,
                        castOrigin,
                        aimDir,
                        28.0f,
                        24.0f,
                        damage,
                        (_, _) => GameSession.Instance?.RestoreResource(manaGain));
                    return true;
                }

                case "skill_core":
                {
                    // Chain Lightning: costs 25 Mana, scales max targets (4..8) and arc damage (155%+22%/rk, 125%+18%/rk).
                    if (!TrySpendResourceOrNotify(25f, "Mana"))
                    {
                        return false;
                    }

                    int maxTargets = 4 + extra;
                    float primaryMult = 1.55f + (extra * 0.22f);
                    float bounceMult = 1.25f + (extra * 0.18f);

                    _visualBuilder.PlaySpellCast();
                    List<IDamageable> chainTargets = CollectChainLightningTargets(16.0f, 10.0f, maxTargets);
                    List<Vector3> chainPoints = new() { castOrigin };

                    for (int i = 0; i < chainTargets.Count; i++)
                    {
                        IDamageable enemy = chainTargets[i];
                        chainPoints.Add(enemy.TargetCenterGlobal);
                        float mult = i == 0 ? primaryMult : bounceMult;
                        enemy.ApplyDamage(BuildDamageInfo(mult, DamageElement.Lightning, 2.0f, 0f, true, actionName));
                    }

                    if (chainPoints.Count == 1)
                    {
                        // Fire a crackling forward arc even if no enemy is in range so feedback feels crisp.
                        chainPoints.Add(castOrigin + (aimDir * 9.0f));
                    }

                    CombatVfxFactory.SpawnLightningChain(vfxParent, chainPoints, new Color(0.30f, 0.94f, 1.0f), 0.28f, 0.34f);
                    return true;
                }

                case "skill_1":
                {
                    // Frost-Mist Teleport: scales blink range (8.0m + 0.8m/rank) & Frost Nova damage (90% + 20%/rank).
                    float novaDmg = 0.90f + (extra * 0.20f);
                    float blinkDist = 8.0f + (extra * 0.8f);
                    _visualBuilder.PlaySpellCast();
                    Vector3 origin = GlobalPosition;

                    CombatVfxFactory.SpawnShockwave(
                        vfxParent,
                        origin,
                        4.0f,
                        new Color(0.55f, 0.92f, 1.0f),
                        new Color(0.80f, 0.96f, 1.0f),
                        0.40f,
                        12);
                    CombatVfxFactory.SpawnFrostShardBurst(vfxParent, origin, 4.0f);

                    List<IDamageable> novaTargets = FindEnemiesInRadius(origin, 4.0f);
                    foreach (IDamageable enemy in novaTargets)
                    {
                        enemy.ApplyDamage(BuildDamageInfo(novaDmg, DamageElement.Cold, 3.0f, 2.5f, false, actionName));
                    }

                    Vector2 moveInput = GetMoveInputVector();
                    Vector3 blinkDir = moveInput.LengthSquared() > 0.04f
                        ? ComputeCameraRelativeDirection(moveInput)
                        : FacingForwardFlat;

                    PerformSafeBlink(blinkDir, blinkDist);
                    _invulnerableTimer = Mathf.Max(_invulnerableTimer, 0.35f);

                    CombatVfxFactory.SpawnAuraPulse(
                        vfxParent,
                        this,
                        GlobalPosition,
                        2.0f,
                        new Color(0.55f, 0.94f, 1.0f),
                        0.45f,
                        1);
                    return true;
                }

                case "skill_2":
                {
                    // Permafrost Barrier: scales heal (28% + 5%/rank), duration (5.0s + 0.6s/rank) & rime pulse (82% + 18%/rank).
                    _visualBuilder.PlaySpellCast();
                    float maxHp = GameSession.Instance?.Stats.MaxHealth ?? 100f;
                    GameSession.Instance?.Heal(maxHp * (0.28f + (extra * 0.05f)));
                    _permafrostBarrierTimer = 5.0f + (extra * 0.6f);
                    float rimeMult = 0.82f + (extra * 0.18f);

                    CombatVfxFactory.SpawnAuraPulse(
                        vfxParent,
                        this,
                        GlobalPosition,
                        4.8f,
                        new Color(0.45f, 0.88f, 1.0f),
                        0.85f,
                        2);
                    CombatVfxFactory.SpawnFrostShardBurst(vfxParent, GlobalPosition, 4.8f);

                    List<IDamageable> nearby = FindEnemiesInRadius(GlobalPosition, 5.0f);
                    foreach (IDamageable enemy in nearby)
                    {
                        enemy.ApplyDamage(BuildDamageInfo(rimeMult, DamageElement.Cold, 4.0f, 3.0f, false, actionName));
                    }

                    return true;
                }

                case "skill_3":
                {
                    // Hallamyrsky / Blizzard: scales pulse damage (64% + 12%/rank), duration (4.0s + 0.5s/rank), & radius (5.2m + 0.4m/rank).
                    float tickMult = 0.64f + (extra * 0.12f);
                    float stormDuration = 4.0f + (extra * 0.5f);
                    float stormRadius = 5.2f + (extra * 0.4f);
                    _visualBuilder.PlaySpellCast();
                    Vector3 blizzardPos = ResolveBlizzardTargetPoint(12.0f);
                    CombatVfxFactory.SpawnBlizzardZone(
                        vfxParent,
                        blizzardPos,
                        stormRadius,
                        stormDuration,
                        0.5f,
                        () => BuildDamageInfo(tickMult, DamageElement.Cold, 0.5f, 2.0f, false, actionName));
                    NordicAudioService.Play(NordicSfxKind.FrostWind, 0.85f);
                    return true;
                }

                case "skill_4":
                {
                    // Tempest of Ukko: Ultimate calling repeated lightning strikes (duration 5.0s + 1.5s/rank).
                    _visualBuilder.PlaySpellCast(isUltimate: true);
                    _tempestRemainingTimer = 4.5f + (extra * 0.90f);
                    _tempestTickTimer = 0f; // First strike triggers immediately.

                    CombatVfxFactory.SpawnAuraPulse(
                        vfxParent,
                        this,
                        GlobalPosition,
                        4.5f,
                        new Color(0.95f, 0.88f, 0.42f),
                        1.1f,
                        2);
                    TriggerTempestStrike();
                    return true;
                }

                default:
                    return false;
            }
        }

        private void CompleteFellLeapSlam()
        {
            _isFellLeaping = false;
            _fellLeapAirTime = 0f;
            int rank = Math.Max(1, SkillTreeCatalog.GetAllocatedActionSkillRank(GameSession.Instance?.ActiveCharacter, "skill_3"));
            float leapDmg = 1.58f + ((rank - 1) * 0.28f);

            CombatVfxFactory.SpawnFireExplosion(
                GetVfxParent(),
                GlobalPosition,
                4.8f,
                0.56f,
                withRisingPillars: false);
            NordicAudioService.Play(NordicSfxKind.FireExplosion, 0.82f);
            _cameraRig.TriggerScreenShake(0.26f, 0.28f);

            List<IDamageable> targets = FindEnemiesInRadius(GlobalPosition, 4.8f);
            foreach (IDamageable enemy in targets)
            {
                enemy.ApplyDamage(BuildDamageInfo(leapDmg, DamageElement.Physical, 8.0f, 0f, false, "skill_3"));
            }
        }

        private void TriggerUkonVasaraMythicStrike(Vector3 slamCenter, List<IDamageable> alreadyHit)
        {
            Node vfxParent = GetVfxParent();
            CombatVfxFactory.SpawnLightningStrike(vfxParent, slamCenter, 14f, new Color(0.42f, 0.96f, 1.0f));
            NordicAudioService.Play(NordicSfxKind.ThunderStrike, 0.92f);

            List<IDamageable> chainPool = alreadyHit.Count > 0
                ? alreadyHit
                : FindEnemiesInRadius(slamCenter, 7.5f);

            List<Vector3> chainPoints = new() { slamCenter + new Vector3(0f, 1.2f, 0f) };
            int count = Mathf.Min(3, chainPool.Count);
            for (int i = 0; i < count; i++)
            {
                IDamageable enemy = chainPool[i];
                if (!enemy.IsAlive)
                {
                    continue;
                }

                chainPoints.Add(enemy.TargetCenterGlobal);
                enemy.ApplyDamage(BuildDamageInfo(1.02f, DamageElement.Lightning, 2.5f, 0f, true, "skill_core"));
            }

            if (chainPoints.Count >= 2)
            {
                CombatVfxFactory.SpawnLightningChain(vfxParent, chainPoints, new Color(0.45f, 0.96f, 1.0f), 0.30f, 0.38f);
            }
        }

        private void TriggerTempestStrike()
        {
            List<IDamageable> nearby = FindEnemiesInRadius(GlobalPosition, 11.5f);
            Vector3 strikeTarget;
            if (nearby.Count > 0)
            {
                IDamageable chosen = nearby[_rng.Next(nearby.Count)];
                strikeTarget = chosen.TargetCenterGlobal;
                strikeTarget.Y = GlobalPosition.Y;
            }
            else
            {
                float angle = (float)(_rng.NextDouble() * Math.PI * 2.0);
                float dist = 2.5f + ((float)_rng.NextDouble() * 5.5f);
                strikeTarget = GlobalPosition + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
            }

            CombatVfxFactory.SpawnLightningStrike(
                GetVfxParent(),
                strikeTarget,
                14.5f,
                new Color(0.45f, 0.95f, 1.0f),
                0.28f);
            NordicAudioService.Play(NordicSfxKind.ThunderStrike, 0.86f);
            _cameraRig.TriggerScreenShake(0.14f, 0.18f);

            int tempestRank = Math.Max(1, SkillTreeCatalog.GetAllocatedActionSkillRank(GameSession.Instance?.ActiveCharacter, "skill_4"));
            float boltMult = 1.08f + ((tempestRank - 1) * 0.24f);

            List<IDamageable> hit = FindEnemiesInRadius(strikeTarget, 3.4f);
            foreach (IDamageable enemy in hit)
            {
                enemy.ApplyDamage(BuildDamageInfo(boltMult, DamageElement.Lightning, 4.0f, 0f, false, "skill_4"));
            }
        }

        private void UpdateSustainedSkills(float dt)
        {
            if (_tempestRemainingTimer <= 0f)
            {
                return;
            }

            _tempestRemainingTimer = Mathf.Max(0f, _tempestRemainingTimer - dt);
            _tempestTickTimer += dt;
            if (_tempestTickTimer >= 0.58f)
            {
                _tempestTickTimer -= 0.58f;
                TriggerTempestStrike();
            }
        }

        private void UpdateAuraVisuals()
        {
            if (_wrathOfKalevaTimer > 0f)
            {
                _visualBuilder.SetAuraActive(true, new Color(1.0f, 0.78f, 0.24f));
            }
            else if (_graniteSkinTimer > 0f)
            {
                _visualBuilder.SetAuraActive(true, new Color(0.70f, 0.78f, 0.86f));
            }
            else if (_permafrostBarrierTimer > 0f)
            {
                _visualBuilder.SetAuraActive(true, new Color(0.42f, 0.88f, 1.0f));
            }
            else
            {
                _visualBuilder.SetAuraActive(false, Colors.White);
            }
        }

        private void TickTimers(float dt)
        {
            _invulnerableTimer = Mathf.Max(0f, _invulnerableTimer - dt);
            _dodgeTimer = Mathf.Max(0f, _dodgeTimer - dt);
            _resourceWarnCooldown = Mathf.Max(0f, _resourceWarnCooldown - dt);
            _lockedSkillWarnCooldown = Mathf.Max(0f, _lockedSkillWarnCooldown - dt);
            _mountLockoutTimer = Mathf.Max(0f, _mountLockoutTimer - dt);
            _mountLockoutWarnCooldown = Mathf.Max(0f, _mountLockoutWarnCooldown - dt);
            _warcryBuffTimer = Mathf.Max(0f, _warcryBuffTimer - dt);
            _graniteSkinTimer = Mathf.Max(0f, _graniteSkinTimer - dt);
            _wrathOfKalevaTimer = Mathf.Max(0f, _wrathOfKalevaTimer - dt);
            _permafrostBarrierTimer = Mathf.Max(0f, _permafrostBarrierTimer - dt);
            if (ActiveShrineRemainingSeconds > 0f)
            {
                ActiveShrineRemainingSeconds = Mathf.Max(0f, ActiveShrineRemainingSeconds - dt);
                if (ActiveShrineRemainingSeconds <= 0f)
                {
                    ActiveShrineBlessing = SeitaBlessingKind.None;
                }
            }

            for (int i = 0; i < SkillActions.Length; i++)
            {
                DecrementCooldown(SkillActions[i], dt);
            }

            DecrementCooldown("dodge", dt);
        }

        private void DecrementCooldown(string actionName, float dt)
        {
            if (_cooldownRemaining.TryGetValue(actionName, out float rem) && rem > 0f)
            {
                _cooldownRemaining[actionName] = Mathf.Max(0f, rem - dt);
            }
        }

        private void StartCooldown(string actionName, float baseDuration)
        {
            float effective = ApplyCooldownReduction(baseDuration);
            _cooldownDuration[actionName] = effective;
            _cooldownRemaining[actionName] = effective;
        }

        private float ApplyCooldownReduction(float baseCooldown)
        {
            float shrineCdr = (ActiveShrineRemainingSeconds > 0f && ActiveShrineBlessing == SeitaBlessingKind.UkkoStormHaste)
                ? 0.25f
                : 0f;
            float cdr = Mathf.Clamp((GameSession.Instance?.Stats.CooldownReduction ?? 0f) + shrineCdr, 0f, 0.65f);
            return Mathf.Max(0.15f, baseCooldown * (1f - cdr));
        }

        private void StartDodge(Vector3 desiredMoveDir, Vector2 moveInput)
        {
            _dodgeDirection = desiredMoveDir.LengthSquared() > 0.001f
                ? desiredMoveDir.Normalized()
                : FacingForwardFlat;

            Vector3 referenceForward = FacingForwardFlat;
            bool hasLockedTarget = _cameraRig?.LockedTarget is Node3D locked && IsInstanceValid(locked);
            if (hasLockedTarget && _cameraRig?.LockedTarget is Node3D lockNode)
            {
                Vector3 toTarget = lockNode.GlobalPosition - GlobalPosition;
                toTarget.Y = 0f;
                if (toTarget.LengthSquared() > 0.001f)
                {
                    referenceForward = toTarget.Normalized();
                }
            }
            else if (_cameraRig != null)
            {
                Vector3 camFwd = _cameraRig.ForwardFlat;
                camFwd.Y = 0f;
                if (camFwd.LengthSquared() > 0.001f)
                {
                    referenceForward = camFwd.Normalized();
                }
            }

            Vector3 referenceRight = new Vector3(-referenceForward.Z, 0f, referenceForward.X).Normalized();
            float lateralDot = _dodgeDirection.Dot(referenceRight);
            bool isSideways = hasLockedTarget
                ? Mathf.Abs(lateralDot) > 0.55f
                : (Mathf.Abs(moveInput.X) > 0.35f && Mathf.Abs(moveInput.Y) < 0.35f);

            DodgeRollDirection rollDir;
            if (isSideways)
            {
                _facingYaw = Mathf.Atan2(-referenceForward.X, -referenceForward.Z);
                rollDir = lateralDot >= 0f ? DodgeRollDirection.Right : DodgeRollDirection.Left;
            }
            else
            {
                _facingYaw = Mathf.Atan2(-_dodgeDirection.X, -_dodgeDirection.Z);
                rollDir = DodgeRollDirection.Forward;
            }

            _dodgeTimer = DodgeDuration;
            _invulnerableTimer = Mathf.Max(_invulnerableTimer, DodgeDuration + 0.06f);
            _cooldownDuration["dodge"] = DodgeCooldown;
            _cooldownRemaining["dodge"] = DodgeCooldown;
            _visualBuilder.PlayDodgeRoll(rollDir);

            if (CombatVfxFactory.HasGpu)
            {
                CombatVfxFactory.SpawnStepPuff(GetVfxParent(), GlobalPosition + new Vector3(0f, 0.08f, 0f), 1.15f);
            }
        }

        private void PerformSafeBlink(Vector3 direction, float maxDistance)
        {
            Vector3 dir = direction.LengthSquared() > 0.001f ? direction.Normalized() : FacingForwardFlat;
            Vector3 start = GlobalPosition + new Vector3(0f, 1.0f, 0f);
            Vector3 target = start + (dir * maxDistance);

            World3D? world = GetWorld3D();
            if (world != null)
            {
                PhysicsRayQueryParameters3D wallRay = PhysicsRayQueryParameters3D.Create(start, target, 1u);
                Godot.Collections.Dictionary wallHit = world.DirectSpaceState.IntersectRay(wallRay);
                if (wallHit.Count > 0 && wallHit.TryGetValue("position", out Variant posVar))
                {
                    target = posVar.AsVector3() - (dir * 0.75f);
                }

                // Snap onto terrain height at destination.
                Vector3 downStart = new(target.X, target.Y + 8.0f, target.Z);
                Vector3 downEnd = new(target.X, target.Y - 12.0f, target.Z);
                PhysicsRayQueryParameters3D floorRay = PhysicsRayQueryParameters3D.Create(downStart, downEnd, 1u);
                Godot.Collections.Dictionary floorHit = world.DirectSpaceState.IntersectRay(floorRay);
                if (floorHit.Count > 0 && floorHit.TryGetValue("position", out Variant floorVar))
                {
                    GlobalPosition = floorVar.AsVector3() + new Vector3(0f, 0.15f, 0f);
                    return;
                }
            }

            GlobalPosition = new Vector3(target.X, GlobalPosition.Y + 0.25f, target.Z);
            ClampToTerrainFloor();
        }

        private void RespawnAtCamp()
        {
            if (_isRespawning)
            {
                return;
            }

            _isRespawning = true;
            _isFellLeaping = false;
            _dodgeTimer = 0f;
            _tempestRemainingTimer = 0f;
            Velocity = Vector3.Zero;
            GlobalPosition = (LaplandWorldBuilder.Instance?.TownSpawnPoint ?? CampRespawnFallback) + new Vector3(0f, 0.8f, 0f);
            _invulnerableTimer = 2.0f;

            if (GameSession.Instance != null)
            {
                GameSession.Instance.Heal(GameSession.Instance.Stats.MaxHealth);
                GameSession.Instance.RestoreResource(GameSession.Instance.Stats.MaxResource * 0.5f);
                GameSession.Instance.PostNotification("Fallen in the frost — revived at Rovakylä Camp.");
            }

            _isRespawning = false;
        }

        private bool TrySpendResourceOrNotify(float amount, string resourceLabel)
        {
            if (GameSession.Instance == null)
            {
                return true;
            }

            if (GameSession.Instance.TrySpendResource(amount))
            {
                return true;
            }

            if (_resourceWarnCooldown <= 0f)
            {
                _resourceWarnCooldown = 1.2f;
                GameSession.Instance.PostNotification($"Not enough {resourceLabel}!");
            }

            return false;
        }

        private DamageInfo BuildDamageInfo(
            float skillMultiplier,
            DamageElement element,
            float knockback = 0f,
            float slowDuration = 0f,
            bool isCoreSkill = false,
            string? actionSlot = null)
        {
            ComputedCharacterStats? stats = GameSession.Instance?.Stats;
            float attackPower = stats?.AttackPower ?? 25f;
            float critChance = stats?.CritChance ?? 0.10f;
            float critDamage = stats?.CritDamageMultiplier ?? 1.50f;
            float coreMultiplier = isCoreSkill ? (stats?.CoreSkillDamageMultiplier ?? 1.0f) : 1.0f;

            if (_wrathOfKalevaTimer > 0f)
            {
                critChance += 0.20f;
            }

            if (ActiveShrineRemainingSeconds > 0f && ActiveShrineBlessing == SeitaBlessingKind.TapioBearMight)
            {
                critChance += 0.15f;
            }

            critChance = Mathf.Clamp(critChance, 0.05f, 0.95f);
            bool isCrit = _rng.NextDouble() < critChance;

            _ = actionSlot;
            float buffMultiplier = 1.0f;
            if (_warcryBuffTimer > 0f)
            {
                buffMultiplier *= 1.20f;
            }

            if (_wrathOfKalevaTimer > 0f)
            {
                buffMultiplier *= 1.35f;
            }

            if (ActiveShrineRemainingSeconds > 0f && ActiveShrineBlessing == SeitaBlessingKind.TapioBearMight)
            {
                buffMultiplier *= 1.28f;
            }

            float rawDamage = attackPower
                * skillMultiplier
                * buffMultiplier
                * coreMultiplier
                * (isCrit ? critDamage : 1.0f);

            return new DamageInfo(
                rawDamage,
                element,
                isCrit,
                GlobalPosition,
                knockback,
                slowDuration,
                this);
        }

        private List<IDamageable> CollectChainLightningTargets(float initialRange, float bounceRange, int maxTargets)
        {
            List<IDamageable> result = new();
            HashSet<IDamageable> visited = new();

            IDamageable? current = FindBestAimTarget(initialRange);
            if (current == null)
            {
                List<IDamageable> nearby = FindEnemiesInRadius(GlobalPosition, initialRange);
                if (nearby.Count > 0)
                {
                    current = nearby[0];
                }
            }

            if (current == null)
            {
                return result;
            }

            result.Add(current);
            visited.Add(current);

            while (result.Count < maxTargets)
            {
                Vector3 anchor = current.TargetCenterGlobal;
                List<IDamageable> candidates = FindEnemiesInRadius(anchor, bounceRange);
                IDamageable? next = null;

                for (int i = 0; i < candidates.Count; i++)
                {
                    if (!visited.Contains(candidates[i]))
                    {
                        next = candidates[i];
                        break;
                    }
                }

                if (next == null)
                {
                    break;
                }

                result.Add(next);
                visited.Add(next);
                current = next;
            }

            return result;
        }

        private void ToggleTargetLock()
        {
            if (_cameraRig is null)
            {
                return;
            }

            if (_cameraRig.HasLockedTarget)
            {
                _cameraRig.ClearLockedTarget();
                return;
            }

            Node3D? target = FindBestLockOnTarget(26.0f);
            if (target is not null)
            {
                _cameraRig.SetLockedTarget(target);
                Vector3 toTarget = target.GlobalPosition - GlobalPosition;
                toTarget.Y = 0f;
                if (toTarget.LengthSquared() > 0.01f)
                {
                    RotateFacingToward(toTarget.Normalized(), 0.45f);
                }
            }
        }

        private Node3D? FindBestLockOnTarget(float maxRange)
        {
            if (_lastAttacker is not null &&
                IsInstanceValid(_lastAttacker) &&
                _lastAttacker is IDamageable lastDmg &&
                lastDmg.IsEnemy &&
                lastDmg.IsAlive)
            {
                Vector3 d = _lastAttacker.GlobalPosition - GlobalPosition;
                d.Y = 0f;
                if (d.LengthSquared() <= 22.0f * 22.0f)
                {
                    return _lastAttacker;
                }
            }

            SceneTree? tree = GetTree();
            if (tree == null)
            {
                return null;
            }

            Vector3 camForward = _cameraRig.ForwardFlat;
            Node3D? best = null;
            float bestScore = float.MaxValue;
            float maxRangeSq = maxRange * maxRange;

            foreach (Node node in tree.GetNodesInGroup("damageable_enemies"))
            {
                if (node is not Node3D node3D || node is not IDamageable enemy || !enemy.IsEnemy || !enemy.IsAlive)
                {
                    continue;
                }

                Vector3 diff = enemy.TargetCenterGlobal - TargetCenterGlobal;
                diff.Y = 0f;
                float distSq = diff.LengthSquared();
                if (distSq > maxRangeSq || distSq < 0.01f)
                {
                    continue;
                }

                float dist = Mathf.Sqrt(distSq);
                float dot = diff.Normalized().Dot(camForward);
                float camWeight = 1.25f - (0.35f * dot);
                float aggroWeight = enemy is EnemyAgent3D agent && agent.IsAggroed ? 0.55f : 1.0f;
                float score = dist * camWeight * aggroWeight;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = node3D;
                }
            }

            return best;
        }

        private IDamageable? FindBestAimTarget(float maxRange)
        {
            if (_cameraRig.LockedTarget is IDamageable locked && locked.IsEnemy && locked.IsAlive)
            {
                Vector3 toLocked = locked.TargetCenterGlobal - TargetCenterGlobal;
                toLocked.Y = 0f;
                if (toLocked.LengthSquared() <= maxRange * maxRange && toLocked.LengthSquared() >= 0.01f)
                {
                    return locked;
                }
            }

            SceneTree? tree = GetTree();
            if (tree == null)
            {
                return null;
            }

            Vector3 camForward = _cameraRig.ForwardFlat;
            IDamageable? best = null;
            float bestScore = float.MaxValue;
            float maxRangeSq = maxRange * maxRange;

            foreach (Node node in tree.GetNodesInGroup("damageable_enemies"))
            {
                if (node is not IDamageable enemy || !enemy.IsEnemy || !enemy.IsAlive)
                {
                    continue;
                }

                Vector3 toEnemy = enemy.TargetCenterGlobal - TargetCenterGlobal;
                float distSq = toEnemy.LengthSquared();
                if (distSq > maxRangeSq || distSq < 0.01f)
                {
                    continue;
                }

                Vector3 flatDir = new Vector3(toEnemy.X, 0f, toEnemy.Z).Normalized();
                float dot = flatDir.Dot(camForward);
                if (dot < 0.25f)
                {
                    continue;
                }

                float score = Mathf.Sqrt(distSq) * (1.35f - dot);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = enemy;
                }
            }

            if (best != null)
            {
                return best;
            }

            // 360-degree close-threat fallback: if an animal/enemy flanks from behind within 7.5m and
            // no enemy is in front of the camera, turn skills/attacks cleanly onto that close attacker.
            float closeCap = Mathf.Min(maxRange, 7.5f);
            float closeCapSq = closeCap * closeCap;
            float bestCloseScore = float.MaxValue;
            IDamageable? bestClose = null;

            foreach (Node node in tree.GetNodesInGroup("damageable_enemies"))
            {
                if (node is not IDamageable enemy || !enemy.IsEnemy || !enemy.IsAlive)
                {
                    continue;
                }

                Vector3 toEnemy = enemy.TargetCenterGlobal - TargetCenterGlobal;
                toEnemy.Y = 0f;
                float distSq = toEnemy.LengthSquared();
                if (distSq > closeCapSq || distSq < 0.01f)
                {
                    continue;
                }

                float dist = Mathf.Sqrt(distSq);
                float priority = (node == _lastAttacker)
                    ? 0.45f
                    : (enemy is EnemyAgent3D agent && agent.IsAggroed ? 0.70f : 1.0f);
                float score = dist * priority;
                if (score < bestCloseScore)
                {
                    bestCloseScore = score;
                    bestClose = enemy;
                }
            }

            return bestClose;
        }

        private List<IDamageable> FindEnemiesInRadius(Vector3 center, float radius)
        {
            List<(IDamageable Enemy, float DistSq)> hits = new();
            SceneTree? tree = GetTree();
            if (tree == null)
            {
                return new List<IDamageable>();
            }

            foreach (Node node in tree.GetNodesInGroup("damageable_enemies"))
            {
                if (node is not IDamageable enemy || !enemy.IsEnemy || !enemy.IsAlive)
                {
                    continue;
                }

                float extraRadius = enemy is EnemyAgent3D agent ? MathF.Max(0f, agent.BodyHitRadius - 0.55f) : 0f;
                float effR = radius + 0.5f + extraRadius;
                Vector3 pos = enemy.TargetCenterGlobal;
                float dx = pos.X - center.X;
                float dz = pos.Z - center.Z;
                float horizSq = (dx * dx) + (dz * dz);
                if (horizSq <= (effR * effR) && Mathf.Abs(pos.Y - center.Y) <= 8.5f)
                {
                    hits.Add((enemy, horizSq));
                }
            }

            hits.Sort((a, b) => a.DistSq.CompareTo(b.DistSq));
            List<IDamageable> sorted = new(hits.Count);
            for (int i = 0; i < hits.Count; i++)
            {
                sorted.Add(hits[i].Enemy);
            }

            return sorted;
        }

        private List<IDamageable> FindEnemiesInCone(Vector3 origin, Vector3 forwardFlat, float range, float halfAngleDegrees)
        {
            List<(IDamageable Enemy, float DistSq)> hits = new();
            SceneTree? tree = GetTree();
            if (tree == null)
            {
                return new List<IDamageable>();
            }

            float minDot = Mathf.Cos(Mathf.DegToRad(halfAngleDegrees));

            foreach (Node node in tree.GetNodesInGroup("damageable_enemies"))
            {
                if (node is not IDamageable enemy || !enemy.IsEnemy || !enemy.IsAlive)
                {
                    continue;
                }

                float extraRadius = enemy is EnemyAgent3D agent ? MathF.Max(0f, agent.BodyHitRadius - 0.55f) : 0f;
                float effRange = range + extraRadius;
                Vector3 diff = enemy.TargetCenterGlobal - origin;
                float horizSq = (diff.X * diff.X) + (diff.Z * diff.Z);
                if (horizSq > (effRange * effRange) || Mathf.Abs(diff.Y) > 7.5f)
                {
                    continue;
                }

                float closeThreshold = 0.9f + extraRadius;
                if (horizSq < (closeThreshold * closeThreshold))
                {
                    hits.Add((enemy, horizSq));
                    continue;
                }

                Vector3 dirFlat = new Vector3(diff.X, 0f, diff.Z).Normalized();
                if (dirFlat.Dot(forwardFlat) >= minDot)
                {
                    hits.Add((enemy, horizSq));
                }
            }

            hits.Sort((a, b) => a.DistSq.CompareTo(b.DistSq));
            List<IDamageable> sorted = new(hits.Count);
            for (int i = 0; i < hits.Count; i++)
            {
                sorted.Add(hits[i].Enemy);
            }

            return sorted;
        }

        private Vector3 ResolveAimDirection()
        {
            if (_cameraRig.LockedTarget is IDamageable locked && locked.IsEnemy && locked.IsAlive)
            {
                Vector3 toLocked = locked.TargetCenterGlobal - TargetCenterGlobal;
                toLocked.Y = 0f;
                if (toLocked.LengthSquared() > 0.01f && toLocked.LengthSquared() <= 24.0f * 24.0f)
                {
                    return toLocked.Normalized();
                }
            }

            if (TryGetCursorGroundDirection(out Vector3 cursorDir))
            {
                return cursorDir;
            }

            IDamageable? aimed = FindBestAimTarget(18.0f);
            if (aimed != null)
            {
                Vector3 toTarget = aimed.TargetCenterGlobal - TargetCenterGlobal;
                toTarget.Y = 0f;
                if (toTarget.LengthSquared() > 0.01f)
                {
                    return toTarget.Normalized();
                }
            }

            return _cameraRig.ForwardFlat;
        }

        private bool TryGetCursorGroundDirection(out Vector3 flatDir)
        {
            flatDir = Vector3.Zero;
            if (BeyondTheWall.Core.Input.InputDeviceManager.Instance?.CurrentDevice == BeyondTheWall.Core.Input.InputDeviceType.Gamepad)
            {
                return false;
            }

            Viewport? vp = GetViewport();
            Camera3D? cam = _cameraRig?.Camera;
            if (vp == null || cam == null || !IsInstanceValid(cam) || string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            Vector2 mousePos = vp.GetMousePosition();
            Vector3 rayOrigin = cam.ProjectRayOrigin(mousePos);
            Vector3 rayDir = cam.ProjectRayNormal(mousePos);
            Plane groundPlane = new(Vector3.Up, GlobalPosition.Y + 0.5f);
            Vector3? hit = groundPlane.IntersectsRay(rayOrigin, rayDir);
            if (hit is not { } worldHit)
            {
                return false;
            }

            Vector3 delta = worldHit - GlobalPosition;
            delta.Y = 0f;
            if (delta.LengthSquared() < 0.05f)
            {
                return false;
            }

            flatDir = delta.Normalized();
            return true;
        }

        private Vector3 ResolveAimDirection3D(Vector3 origin)
        {
            IDamageable? aimed = FindBestAimTarget(22.0f);
            if (aimed != null)
            {
                Vector3 toTarget = aimed.TargetCenterGlobal - origin;
                if (toTarget.LengthSquared() > 0.01f)
                {
                    return toTarget.Normalized();
                }
            }

            Vector3 camDir = _cameraRig.ForwardFlat;
            return new Vector3(camDir.X, -0.04f, camDir.Z).Normalized();
        }

        private Vector3 ResolveBlizzardTargetPoint(float maxRange)
        {
            IDamageable? aimed = FindBestAimTarget(maxRange + 4f);
            if (aimed != null)
            {
                Vector3 enemyPos = aimed.TargetCenterGlobal;
                return new Vector3(enemyPos.X, GlobalPosition.Y, enemyPos.Z);
            }

            Vector3 forwardPoint = GlobalPosition + (_cameraRig.ForwardFlat * 7.5f);
            World3D? world = GetWorld3D();
            if (world != null)
            {
                PhysicsRayQueryParameters3D ray = PhysicsRayQueryParameters3D.Create(
                    forwardPoint + new Vector3(0f, 8.0f, 0f),
                    forwardPoint - new Vector3(0f, 10.0f, 0f),
                    1u);
                Godot.Collections.Dictionary hit = world.DirectSpaceState.IntersectRay(ray);
                if (hit.Count > 0 && hit.TryGetValue("position", out Variant posVar))
                {
                    return posVar.AsVector3();
                }
            }

            return forwardPoint;
        }

        private Vector3 ComputeCameraRelativeDirection(Vector2 inputVec)
        {
            if (inputVec.LengthSquared() <= 0.001f)
            {
                return Vector3.Zero;
            }

            Vector3 dir = (_cameraRig.RightFlat * inputVec.X) + (_cameraRig.ForwardFlat * -inputVec.Y);
            dir.Y = 0f;
            return dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Zero;
        }

        private void RotateFacingToward(Vector3 targetDir, float weight)
        {
            float targetYaw = Mathf.Atan2(-targetDir.X, -targetDir.Z);
            _facingYaw = Mathf.LerpAngle(_facingYaw, targetYaw, Mathf.Min(1f, weight));
        }

        private Node GetVfxParent()
        {
            return GetTree()?.CurrentScene ?? (Node)this;
        }

        private void EnsureCollisionShape()
        {
            foreach (Node child in GetChildren())
            {
                if (child is CollisionShape3D)
                {
                    return;
                }
            }

            CollisionShape3D shape = new()
            {
                Name = "CollisionShape3D",
                Shape = new CapsuleShape3D { Radius = 0.42f, Height = 1.75f },
                Position = new Vector3(0f, 0.88f, 0f)
            };
            AddChild(shape);
        }

        private void EnsureVisualBuilder()
        {
            foreach (Node child in GetChildren())
            {
                if (child is PlayerVisualBuilder existing)
                {
                    _visualBuilder = existing;
                    return;
                }
            }

            _visualBuilder = new PlayerVisualBuilder { Name = "VisualBuilder" };
            AddChild(_visualBuilder);
        }

        private void EnsureCameraRig()
        {
            foreach (Node child in GetChildren())
            {
                if (child is ThirdPersonCameraRig existing)
                {
                    _cameraRig = existing;
                    _cameraRig.AddExcludedRid(GetRid());
                    return;
                }
            }

            _cameraRig = new ThirdPersonCameraRig { Name = "ThirdPersonCameraRig" };
            AddChild(_cameraRig);
            _cameraRig.AddExcludedRid(GetRid());
        }

        private void EnsureSnowfallWeather()
        {
            if (RenderingServer.GetRenderingDevice() == null || HasNode("LaplandSnowfallParticles"))
            {
                return;
            }

            var procMat = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
                EmissionBoxExtents = new Vector3(22f, 9f, 22f),
                Direction = new Vector3(-0.28f, -1.0f, 0.35f),
                Spread = 18f,
                InitialVelocityMin = 1.6f,
                InitialVelocityMax = 3.1f,
                Gravity = new Vector3(-0.35f, -0.85f, 0.45f),
                ScaleMin = 0.65f,
                ScaleMax = 1.45f,
                TurbulenceEnabled = true,
                TurbulenceNoiseStrength = 0.55f,
                TurbulenceNoiseScale = 3.5f
            };

            var flakeMat = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                AlbedoColor = new Color(0.86f, 0.92f, 0.98f, 0.62f),
                AlbedoTexture = GetOrCreateSnowflakeTexture(),
                DistanceFadeMode = BaseMaterial3D.DistanceFadeModeEnum.PixelAlpha,
                DistanceFadeMinDistance = 1.8f,
                DistanceFadeMaxDistance = 4.2f
            };

            var quad = new QuadMesh
            {
                Size = new Vector2(0.048f, 0.048f),
                Material = flakeMat
            };

            var snowParticles = new GpuParticles3D
            {
                Name = "LaplandSnowfallParticles",
                Amount = 900,
                Lifetime = 6.5,
                Preprocess = 3.0,
                VisibilityAabb = new Aabb(new Vector3(-30f, -16f, -30f), new Vector3(60f, 32f, 60f)),
                ProcessMaterial = procMat,
                DrawPass1 = quad,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = new Vector3(0f, 8.5f, 0f)
            };
            AddChild(snowParticles);
        }

        private static ImageTexture GetOrCreateSnowflakeTexture()
        {
            if (_snowCrystalTex is not null)
            {
                return _snowCrystalTex;
            }

            const int size = 64;
            float half = (size - 1) * 0.5f;
            Image img = Image.CreateEmpty(size, size, useMipmaps: false, Image.Format.Rgba8);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = MathF.Sqrt(dx * dx + dy * dy);
                    if (dist >= 1.0f)
                    {
                        img.SetPixel(x, y, new Color(1f, 1f, 1f, 0f));
                        continue;
                    }

                    // Soft circular glow + 6-point hexagonal crystal star rays
                    float radial = MathF.Pow(1.0f - dist, 2.2f);
                    float angle = MathF.Atan2(dy, dx);
                    float hexRays = MathF.Pow(MathF.Max(0f, MathF.Cos(angle * 3.0f) * MathF.Cos(angle * 3.0f)), 4.0f);
                    float rayMask = hexRays * MathF.Max(0f, 1.0f - dist * 1.05f) * 0.55f;
                    float alpha = Mathf.Clamp(radial + rayMask, 0f, 1f);
                    img.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            img.GenerateMipmaps();
            _snowCrystalTex = ImageTexture.CreateFromImage(img);
            return _snowCrystalTex;
        }

        /// <summary>Grants a brief grace invulnerability window (e.g., right after a boss cinematic ends).</summary>
        public void GrantBriefInvulnerability(float seconds)
        {
            _invulnerableTimer = Mathf.Max(_invulnerableTimer, MathF.Max(0f, seconds));
        }

        /// <summary>Safely shoves the hero out to at least <paramref name="minDistance"/> from an origin during boss cinematics.</summary>
        public void ApplySafeCinematicPushback(Vector3 fromOrigin, float minDistance)
        {
            Vector3 away = GlobalPosition - fromOrigin;
            away.Y = 0f;
            float dist = away.Length();
            if (dist >= minDistance)
            {
                return;
            }

            Vector3 dir = dist > 0.05f ? away / dist : Vector3.Back;
            Vector3 target = fromOrigin + (dir * minDistance);
            target.Y = LaplandWorldBuilder.Instance is { } world
                ? world.SampleLaplandHeight(target.X, target.Z) + 0.08f
                : GlobalPosition.Y;
            GlobalPosition = target;
            Velocity = Vector3.Zero;
        }

        private void ClampToTerrainFloor()
        {
            if (LaplandWorldBuilder.Instance is not { } world)
            {
                return;
            }

            float groundY = world.SampleLaplandHeight(GlobalPosition.X, GlobalPosition.Z);
            if (GlobalPosition.Y < groundY)
            {
                GlobalPosition = new Vector3(GlobalPosition.X, groundY, GlobalPosition.Z);
                if (Velocity.Y < 0f)
                {
                    Velocity = new Vector3(Velocity.X, 0f, Velocity.Z);
                }
            }
        }

        private void TryAutoStepUp(Vector3 preMovePos, Vector3 intendedVelocity, float dt)
        {
            Vector3 horizVel = new(intendedVelocity.X, 0f, intendedVelocity.Z);
            float horizSpeed = horizVel.Length();
            if (horizSpeed < 0.4f)
            {
                return;
            }

            bool blockedByWall = false;
            for (int i = 0; i < GetSlideCollisionCount(); i++)
            {
                if (GetSlideCollision(i).GetNormal().Y < 0.48f)
                {
                    blockedByWall = true;
                    break;
                }
            }

            Vector3 travelled = GlobalPosition - preMovePos;
            travelled.Y = 0f;
            if (!blockedByWall && travelled.Length() >= horizSpeed * dt * 0.65f)
            {
                return;
            }

            Vector3 moveDir = horizVel / horizSpeed;
            float stepForwardDist = MathF.Max(0.24f, (horizSpeed * dt) + 0.14f);
            foreach (float liftH in new[] { MaxStepHeight, 0.42f })
            {
                Transform3D startXform = GlobalTransform;
                startXform.Origin = preMovePos;
                if (TestMove(startXform, new Vector3(0f, liftH, 0f)))
                {
                    continue;
                }

                Transform3D liftedXform = startXform;
                liftedXform.Origin += new Vector3(0f, liftH, 0f);
                if (TestMove(liftedXform, moveDir * stepForwardDist))
                {
                    continue;
                }

                Transform3D forwardXform = liftedXform;
                forwardXform.Origin += moveDir * stepForwardDist;
                var downHit = new KinematicCollision3D();
                if (!TestMove(forwardXform, new Vector3(0f, -(liftH + 0.10f), 0f), downHit))
                {
                    continue;
                }

                if (downHit.GetNormal().Y < 0.65f)
                {
                    continue;
                }

                float landedY = forwardXform.Origin.Y + downHit.GetTravel().Y;
                float rise = landedY - preMovePos.Y;
                if (rise <= 0.04f || rise > MaxStepHeight + 0.04f)
                {
                    continue;
                }

                float advance = MathF.Min(stepForwardDist, MathF.Max(0.16f, horizSpeed * dt));
                GlobalPosition = new Vector3(
                    preMovePos.X + (moveDir.X * advance),
                    landedY + 0.015f,
                    preMovePos.Z + (moveDir.Z * advance));
                Velocity = new Vector3(intendedVelocity.X, 0f, intendedVelocity.Z);
                return;
            }
        }

        private bool _metaKeyHeld;
        private bool _macNativeKeyPollFailed;
        private bool _macNativeKeyPollLogged;

        /// <summary>True while the player is actively providing directional movement input.</summary>
        public bool IsPlayerActivelyMoving { get; private set; }

        [DllImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool CGEventSourceKeyState(int stateID, ushort keyCode);

        [DllImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool CGEventSourceButtonState(int stateID, uint button);

        private bool TryReadMacHardwareMouseButton(MouseButton button, out bool pressed)
        {
            if (!OS.HasFeature("macos") || _macNativeKeyPollFailed)
            {
                pressed = false;
                return false;
            }

            uint cgBtn;
            if (button == MouseButton.Left)
            {
                cgBtn = 0u;
            }
            else if (button == MouseButton.Right)
            {
                cgBtn = 1u;
            }
            else if (button == MouseButton.Middle)
            {
                cgBtn = 2u;
            }
            else
            {
                pressed = false;
                return false;
            }

            try
            {
                const int HidSystemState = 1;
                pressed = CGEventSourceButtonState(HidSystemState, cgBtn) && Input.IsMouseButtonPressed(button);
                if (!_macNativeKeyPollLogged)
                {
                    _macNativeKeyPollLogged = true;
                    GD.Print("[MacInput] CoreGraphics HID polling active.");
                }
                return true;
            }
            catch (Exception ex)
            {
                _macNativeKeyPollFailed = true;
                GD.PrintErr($"[MacInput] CoreGraphics HID button poll failed ({ex.GetType().Name}): {ex.Message}");
                pressed = false;
                return false;
            }
        }

        /// <inheritdoc />
        public override void _Input(InputEvent @event)
        {
            if (@event is InputEventKey keyEvent)
            {
                if (keyEvent.Keycode == Key.Meta)
                {
                    _metaKeyHeld = keyEvent.Pressed;
                }
                else if (keyEvent.Pressed && !keyEvent.MetaPressed)
                {
                    _metaKeyHeld = false;
                }
            }
        }

        private bool IsWindowFocusedOrHeadless()
        {
            if (string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return DisplayServer.WindowGetMode() != DisplayServer.WindowMode.Minimized;
        }

        /// <inheritdoc />
        public override void _Notification(int what)
        {
            if (what == NotificationApplicationFocusOut ||
                what == NotificationApplicationFocusIn ||
                what == NotificationWMWindowFocusOut ||
                what == NotificationWMWindowFocusIn)
            {
                _metaKeyHeld = false;
                foreach (string action in new[] { "move_left", "move_right", "move_forward", "move_back", "skill_primary", "skill_core" })
                {
                    if (InputMap.HasAction(action))
                    {
                        Input.ActionRelease(action);
                    }
                }
                Input.FlushBufferedEvents();
            }
        }

        private bool IsOsShortcutModifierHeld()
        {
            return _metaKeyHeld;
        }

        private bool TryReadMacHardwareMoveVector(out Vector2 moveVec)
        {
            if (!OS.HasFeature("macos") || _macNativeKeyPollFailed)
            {
                moveVec = Vector2.Zero;
                return false;
            }

            try
            {
                const int HidSystemState = 1;
                bool w = CGEventSourceKeyState(HidSystemState, 13) && Input.IsPhysicalKeyPressed(Key.W);
                bool s = CGEventSourceKeyState(HidSystemState, 1) && Input.IsPhysicalKeyPressed(Key.S);
                bool a = CGEventSourceKeyState(HidSystemState, 0) && Input.IsPhysicalKeyPressed(Key.A);
                bool d = CGEventSourceKeyState(HidSystemState, 2) && Input.IsPhysicalKeyPressed(Key.D);
                if (!_macNativeKeyPollLogged)
                {
                    _macNativeKeyPollLogged = true;
                    GD.Print("[MacInput] CoreGraphics HID polling active.");
                }

                float x = (d ? 1f : 0f) - (a ? 1f : 0f);
                float y = (s ? 1f : 0f) - (w ? 1f : 0f);

                if (x == 0f && y == 0f && Input.GetConnectedJoypads().Count > 0)
                {
                    float jx = Input.GetJoyAxis(0, JoyAxis.LeftX);
                    float jy = Input.GetJoyAxis(0, JoyAxis.LeftY);
                    if (Mathf.Abs(jx) > 0.25f)
                    {
                        x = jx;
                    }
                    if (Mathf.Abs(jy) > 0.25f)
                    {
                        y = jy;
                    }
                }

                moveVec = new Vector2(x, y);
                if (moveVec.LengthSquared() > 1f)
                {
                    moveVec = moveVec.Normalized();
                }
                return true;
            }
            catch (Exception ex)
            {
                _macNativeKeyPollFailed = true;
                GD.PrintErr($"[MacInput] CoreGraphics HID key poll failed ({ex.GetType().Name}): {ex.Message}");
                moveVec = Vector2.Zero;
                return false;
            }
        }

        private Vector2 GetMoveInputVector()
        {
            if (!IsWindowFocusedOrHeadless() || IsOsShortcutModifierHeld())
            {
                return Vector2.Zero;
            }

            if (TryReadMacHardwareMoveVector(out Vector2 macMove))
            {
                return macMove;
            }

            if (!InputMap.HasAction("move_left") ||
                !InputMap.HasAction("move_right") ||
                !InputMap.HasAction("move_forward") ||
                !InputMap.HasAction("move_back"))
            {
                return Vector2.Zero;
            }

            return Input.GetVector("move_left", "move_right", "move_forward", "move_back");
        }

        private bool IsSprinting(Vector2 moveInput)
        {
            if (!IsWindowFocusedOrHeadless() || IsOsShortcutModifierHeld() || moveInput.LengthSquared() < 0.04f)
            {
                return false;
            }

            if (OS.HasFeature("macos") && !_macNativeKeyPollFailed)
            {
                try
                {
                    const int HidSystemState = 1;
                    bool shiftHeld = (CGEventSourceKeyState(HidSystemState, 56) || CGEventSourceKeyState(HidSystemState, 60)) && Input.IsKeyPressed(Key.Shift);
                    return shiftHeld || Input.IsJoyButtonPressed(0, JoyButton.LeftStick);
                }
                catch (Exception ex)
                {
                    _macNativeKeyPollFailed = true;
                    GD.PrintErr($"[MacInput] CoreGraphics HID shift poll failed ({ex.GetType().Name}): {ex.Message}");
                }
            }

            return Input.IsKeyPressed(Key.Shift) || Input.IsJoyButtonPressed(0, JoyButton.LeftStick);
        }

        private bool IsActionJustPressedSafe(string actionName)
        {
            if (!IsWindowFocusedOrHeadless() || IsOsShortcutModifierHeld())
            {
                return false;
            }

            return InputMap.HasAction(actionName) && Input.IsActionJustPressed(actionName);
        }

        private bool IsActionPressedSafe(string actionName)
        {
            if (!IsWindowFocusedOrHeadless() || IsOsShortcutModifierHeld())
            {
                return false;
            }

            if (actionName == "skill_primary" &&
                InputDeviceManager.Instance?.IsActionBoundToMouseButton(actionName, MouseButton.Left) == true &&
                TryReadMacHardwareMouseButton(MouseButton.Left, out bool lmbDown))
            {
                return lmbDown;
            }

            return InputMap.HasAction(actionName) && Input.IsActionPressed(actionName);
        }

        private static float GetBaseCooldown(CharacterClassType classType, string actionName, int rank = 1)
        {
            if (string.Equals(actionName, "dodge", StringComparison.Ordinal))
            {
                return DodgeCooldown;
            }

            int extra = Math.Max(0, rank - 1);

            if (classType == CharacterClassType.Warrior)
            {
                return actionName switch
                {
                    "skill_primary" => 0.34f,
                    "skill_core" => 0.65f,
                    "skill_1" => Mathf.Max(6.0f, 12.0f - (extra * 0.6f)),
                    "skill_2" => Mathf.Max(7.0f, 14.0f - (extra * 0.6f)),
                    "skill_3" => Mathf.Max(4.0f, 8.0f - (extra * 0.6f)),
                    "skill_4" => Mathf.Max(16.0f, 25.0f - (extra * 2.0f)),
                    _ => 1.0f
                };
            }

            return actionName switch
            {
                "skill_primary" => 0.30f,
                "skill_core" => 0.55f,
                "skill_1" => Mathf.Max(4.0f, 7.0f - (extra * 0.5f)),
                "skill_2" => Mathf.Max(8.0f, 14.0f - (extra * 0.6f)),
                "skill_3" => Mathf.Max(6.0f, 10.0f - (extra * 0.5f)),
                "skill_4" => Mathf.Max(16.0f, 25.0f - (extra * 2.0f)),
                _ => 1.0f
            };
        }
    }
}
