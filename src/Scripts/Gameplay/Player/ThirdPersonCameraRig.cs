using System;
using BeyondTheWall.Core.Contracts;
using BeyondTheWall.Core.Input;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Enemies;
using Godot;

namespace BeyondTheWall.Gameplay.Player
{
    /// <summary>
    /// Smooth third-person trailing camera rig (<c>YawPivot -&gt; PitchPivot -&gt; Camera3D</c>)
    /// supporting RMB/MMB drag orbit, arrow-key orbit, gamepad right-stick orbit,
    /// scroll-wheel zoom (4.5m–20m), and terrain ground clearance.
    /// </summary>
    public partial class ThirdPersonCameraRig : Node3D
    {
        private const float MinDistance = 4.5f;
        private const float MaxDistance = 20.0f;
        private const float DefaultDistance = 11.0f;
        private const float ZoomStep = 1.1f;
        private const float MouseSensitivity = 0.0026f;
        private const float StickLookSpeed = 2.4f;
        private const float ArrowLookSpeed = 1.9f;
        private const float StickDeadzone = 0.16f;
        private static readonly float MinPitchRad = Mathf.DegToRad(-75f);
        private static readonly float MaxPitchRad = Mathf.DegToRad(22f);

        private Node3D _yawPivot = null!;
        private Node3D _pitchPivot = null!;
        private Camera3D _camera = null!;
        private readonly Random _shakeRng = new();

        private float _yaw;
        private float _pitch = Mathf.DegToRad(-35f);
        private float _currentDistance = DefaultDistance;
        private float _targetDistance = DefaultDistance;
        private float _shakeTimeRemaining;
        private float _shakeDuration = 0.25f;
        private float _shakeIntensity;
        private bool _cinematicActive;
        private float _cinematicElapsed;
        private float _cinematicDuration;
        private Vector3 _cinematicCamStartPos;
        private Vector3 _cinematicCamEndPos;
        private Vector3 _cinematicLookTarget;
        private const float CinematicBlendIn = 0.45f;
        private const float CinematicBlendOut = 0.50f;
        private bool _rmbDownInWorld;
        private float _rmbDragPixels;
        private bool _pendingQuickRightClick;
        private bool _mmbDownInWorld;
        private float _mmbDragPixels;
        private bool _pendingQuickMiddleClick;

        private Node3D? _lockedTarget;
        private Node3D? _hitFocusTarget;
        private Vector3 _hitFocusFallbackPos;
        private float _hitFocusTimer;
        private Node3D? _softCombatTarget;
        private float _softCombatTimer;
        private Node3D? _cachedAggroThreat;
        private float _aggroScanCooldown;
        private float _manualOrbitCooldown;
        private MeshInstance3D? _lockRingMesh;
        private float _lockRingAnimTime;

        /// <summary>
        /// When enabled, automatically rotates the camera toward attackers who hit the hero
        /// and softly tracks close aggroed enemies during combat.
        /// </summary>
        public bool CombatCameraAssistEnabled { get; set; } = true;

        /// <summary>
        /// Currently locked-on live enemy target, or <see langword="null"/> if none is active.
        /// </summary>
        public Node3D? LockedTarget => IsTargetValidAlive(_lockedTarget) ? _lockedTarget : null;

        /// <summary>
        /// True when a live enemy target is locked onto by the camera.
        /// </summary>
        public bool HasLockedTarget => LockedTarget is not null;

        /// <summary>
        /// Returns true once when the player performs a quick Middle-Click (&lt; 7px drag) in the 3D world
        /// rather than holding Middle-Click to drag/orbit the camera.
        /// </summary>
        public bool ConsumeQuickMiddleClick()
        {
            if (!_pendingQuickMiddleClick)
            {
                return false;
            }

            _pendingQuickMiddleClick = false;
            return true;
        }

        /// <summary>
        /// Returns true once when the player performs a quick Right-Click (&lt; 7px drag) in the 3D world
        /// rather than holding Right-Click to drag/orbit the camera.
        /// </summary>
        public bool ConsumeQuickRightClick()
        {
            if (!_pendingQuickRightClick)
            {
                return false;
            }

            _pendingQuickRightClick = false;
            return true;
        }

        /// <summary>
        /// Gets the active singleton <see cref="ThirdPersonCameraRig"/> instance in the scene tree.
        /// </summary>
        public static ThirdPersonCameraRig? Instance { get; private set; }

        /// <summary>
        /// Gets or sets the user-configurable multiplier applied to camera mouse look sensitivity.
        /// </summary>
        public float MouseSensitivityMultiplier { get; set; } = 0.70f;

        /// <summary>
        /// Gets the active <see cref="Camera3D"/> managed by this rig.
        /// </summary>
        public Camera3D Camera => _camera;

        /// <summary>
        /// Gets the current camera yaw angle in radians.
        /// </summary>
        public float YawRadians => _yaw;

        /// <summary>
        /// Sets the camera yaw directly during automated <c>--bench-gpu</c> sweeps.
        /// </summary>
        public void SetYawForBenchmark(float yawRad) => _yaw = yawRad;

        /// <summary>
        /// Gets the camera's horizontal forward direction flattened onto the XZ plane.
        /// </summary>
        public Vector3 ForwardFlat
        {
            get
            {
                Vector3 fwd = -_yawPivot.GlobalTransform.Basis.Z;
                fwd.Y = 0f;
                return fwd.LengthSquared() > 0.0001f ? fwd.Normalized() : Vector3.Forward;
            }
        }

        /// <summary>
        /// Gets the camera's horizontal right direction flattened onto the XZ plane.
        /// </summary>
        public Vector3 RightFlat
        {
            get
            {
                Vector3 right = _yawPivot.GlobalTransform.Basis.X;
                right.Y = 0f;
                return right.LengthSquared() > 0.0001f ? right.Normalized() : Vector3.Right;
            }
        }

        /// <inheritdoc />
        public override void _EnterTree()
        {
            Instance = this;
        }

        /// <inheritdoc />
        public override void _ExitTree()
        {
            _lockedTarget = null;
            _hitFocusTarget = null;
            _softCombatTarget = null;
            _cachedAggroThreat = null;

            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <inheritdoc />
        public override void _Ready()
        {
            Instance = this;
            ProcessMode = ProcessModeEnum.Always;
            Position = new Vector3(0f, 1.85f, 0f);
            BuildHierarchy();
            BuildLockRingVisual();
            UpdateCameraTransform();
        }

        /// <summary>
        /// Locks the camera and combat targeting onto the specified live enemy target.
        /// </summary>
        public void SetLockedTarget(Node3D? target)
        {
            _lockedTarget = IsTargetValidAlive(target) ? target : null;
            _manualOrbitCooldown = 0f;
            if (_lockedTarget is not null)
            {
                _softCombatTarget = _lockedTarget;
                _softCombatTimer = 4.5f;
            }
            UpdateLockRingVisual(0f);
        }

        /// <summary>
        /// Clears the active target lock-on and hides the lock reticle ring.
        /// </summary>
        public void ClearLockedTarget()
        {
            _lockedTarget = null;
            if (_lockRingMesh is not null && IsInstanceValid(_lockRingMesh))
            {
                _lockRingMesh.Visible = false;
            }
        }

        /// <summary>
        /// Notifies the camera rig that an attacker hit the hero so auto-assist can swing toward the threat.
        /// </summary>
        public void NotifyAttackerHit(Node3D? attacker, Vector3 hitOrigin)
        {
            // Keep focus steady when multiple mobs hit in rapid succession to avoid camera whiplash.
            if (_hitFocusTimer > 0.75f && IsTargetValidAlive(_hitFocusTarget) && attacker != _hitFocusTarget)
            {
                _hitFocusTimer = MathF.Max(_hitFocusTimer, 1.35f);
                return;
            }

            _hitFocusTarget = IsTargetValidAlive(attacker) ? attacker : null;
            _hitFocusFallbackPos = hitOrigin;
            _hitFocusTimer = 1.45f;
            if (!IsTargetValidAlive(_softCombatTarget) && IsTargetValidAlive(attacker))
            {
                _softCombatTarget = attacker;
                _softCombatTimer = 4.5f;
            }
        }

        /// <summary>
        /// Updates the soft combat focus target when the hero attacks or casts toward an enemy.
        /// </summary>
        public void NotifyCombatFocusTarget(Node3D? target)
        {
            if (IsTargetValidAlive(target))
            {
                _softCombatTarget = target;
                _softCombatTimer = 4.0f;
            }
        }

        /// <summary>
        /// Advances combat camera assist deterministically for <c>--self-test</c> verification.
        /// </summary>
        public void StepCombatAssistForTest(float dt)
        {
            UpdateCombatCameraAssist(dt, isManuallyOrbiting: false);
        }

        /// <summary>
        /// Applies a camera pitch angle (in degrees) and zoom distance preset immediately.
        /// </summary>
        public void ApplyCameraPreset(float pitchDegrees, float distance)
        {
            _pitch = Mathf.Clamp(Mathf.DegToRad(pitchDegrees), MinPitchRad, MaxPitchRad);
            _targetDistance = Mathf.Clamp(distance, MinDistance, MaxDistance);
            _currentDistance = _targetDistance;

            if (IsInstanceValid(_pitchPivot) && IsInstanceValid(_yawPivot))
            {
                ApplyPivotAngles();
                UpdateCameraTransform();
            }
        }

        /// <summary>
        /// Retained for compatibility with player rig setup.
        /// </summary>
        public void AddExcludedRid(Rid rid)
        {
            _ = rid;
        }

        /// <summary>
        /// Triggers a brief decaying camera shake for heavy melee slams and lightning impacts.
        /// </summary>
        public void TriggerScreenShake(float intensity, float duration = 0.25f)
        {
            _shakeIntensity = Mathf.Max(_shakeIntensity, intensity);
            _shakeDuration = Mathf.Max(0.05f, duration);
            _shakeTimeRemaining = _shakeDuration;
        }

        /// <summary>True while a scripted boss cinematic camera sweep is playing.</summary>
        public bool IsBossCinematicActive => _cinematicActive;

        /// <summary>Begins a scripted boss cinematic camera sweep that smoothly blends in and out of the normal rig.</summary>
        public void StartBossCinematic(Vector3 camStartWorldPos, Vector3 camEndWorldPos, Vector3 lookAtWorldPos, float durationSeconds)
        {
            _cinematicActive = true;
            _cinematicElapsed = 0f;
            _cinematicDuration = MathF.Max(0.8f, durationSeconds);
            _cinematicCamStartPos = camStartWorldPos;
            _cinematicCamEndPos = camEndWorldPos;
            _cinematicLookTarget = lookAtWorldPos;
        }

        /// <summary>Ends the boss cinematic camera sweep early.</summary>
        public void StopBossCinematic()
        {
            _cinematicActive = false;
            _cinematicElapsed = 0f;
        }

        /// <inheritdoc />
        public override void _UnhandledInput(InputEvent @event)
        {
            if (IsModalOpen())
            {
                return;
            }

            if (@event is InputEventMouseButton rmbEvent && rmbEvent.ButtonIndex == MouseButton.Right)
            {
                if (rmbEvent.Pressed)
                {
                    _rmbDownInWorld = GetViewport()?.GuiGetHoveredControl() is null;
                    _rmbDragPixels = 0f;
                }
                else
                {
                    if (_rmbDownInWorld && _rmbDragPixels < 7.0f)
                    {
                        _pendingQuickRightClick = true;
                    }
                    _rmbDownInWorld = false;
                }
            }

            bool mmbBoundToSkill = InputDeviceManager.Instance?.IsMouseButtonBoundToAnyAction(MouseButton.Middle) == true;
            if (!mmbBoundToSkill && @event is InputEventMouseButton mmbEvent && mmbEvent.ButtonIndex == MouseButton.Middle)
            {
                if (mmbEvent.Pressed)
                {
                    _mmbDownInWorld = GetViewport()?.GuiGetHoveredControl() is null;
                    _mmbDragPixels = 0f;
                }
                else
                {
                    if (_mmbDownInWorld && _mmbDragPixels < 7.0f)
                    {
                        _pendingQuickMiddleClick = true;
                    }
                    _mmbDownInWorld = false;
                }
            }

            if (@event is InputEventMouseMotion mouseMotion &&
                ((!mmbBoundToSkill && Input.IsMouseButtonPressed(MouseButton.Middle))
                    || (_rmbDownInWorld && Input.IsMouseButtonPressed(MouseButton.Right))))
            {
                float motionLen = mouseMotion.Relative.Length();
                _rmbDragPixels += motionLen;
                if (!mmbBoundToSkill && Input.IsMouseButtonPressed(MouseButton.Middle))
                {
                    _mmbDragPixels += motionLen;
                }
                if (motionLen > 0.5f)
                {
                    _manualOrbitCooldown = 2.4f;
                }
                float sensitivity = MouseSensitivity * Mathf.Clamp(MouseSensitivityMultiplier, 0.2f, 3.0f);
                _yaw -= mouseMotion.Relative.X * sensitivity;
                _pitch = Mathf.Clamp(_pitch - (mouseMotion.Relative.Y * sensitivity), MinPitchRad, MaxPitchRad);
                ApplyPivotAngles();
            }
            else if (@event is InputEventMouseButton { Pressed: true } mouseBtn)
            {
                if (mouseBtn.ButtonIndex == MouseButton.WheelUp)
                {
                    _targetDistance = Mathf.Clamp(_targetDistance - ZoomStep, MinDistance, MaxDistance);
                }
                else if (mouseBtn.ButtonIndex == MouseButton.WheelDown)
                {
                    _targetDistance = Mathf.Clamp(_targetDistance + ZoomStep, MinDistance, MaxDistance);
                }
            }
            else if (@event is InputEventPanGesture pan && Mathf.Abs(pan.Delta.Y) > 0.01f)
            {
                _targetDistance = Mathf.Clamp(_targetDistance + (pan.Delta.Y * ZoomStep * 0.6f), MinDistance, MaxDistance);
            }
        }

        /// <inheritdoc />
        public override void _Process(double delta)
        {
            float dt = (float)delta;
            if (dt <= 0f)
            {
                return;
            }

            bool usedManualOrbitInput = false;
            if (_cinematicActive)
            {
                _cinematicElapsed += dt;
                if (_cinematicElapsed >= _cinematicDuration)
                {
                    _cinematicActive = false;
                }
                else
                {
                    StepYawSmooth(ComputeYawToward(_cinematicLookTarget), dt, 3.5f, 3.2f);
                    _currentDistance = Mathf.Lerp(_currentDistance, _targetDistance, Mathf.Min(1f, dt * 12f));

                    Vector3 normalFocus = _yawPivot.GlobalPosition;
                    Vector3 normalPos = _pitchPivot.ToGlobal(new Vector3(0f, 0f, _currentDistance));
                    if (BeyondTheWall.Gameplay.World.LaplandWorldBuilder.Instance is { } camWorld)
                    {
                        float minNormY = camWorld.SampleLaplandHeight(normalPos.X, normalPos.Z) + 0.95f;
                        if (normalPos.Y < minNormY)
                        {
                            normalPos.Y = minNormY;
                        }
                    }

                    float tNorm = Mathf.Clamp(_cinematicElapsed / MathF.Max(0.1f, _cinematicDuration), 0f, 1f);
                    Vector3 cinePos = _cinematicCamStartPos.Lerp(_cinematicCamEndPos, tNorm);
                    if (BeyondTheWall.Gameplay.World.LaplandWorldBuilder.Instance is { } cineWorld)
                    {
                        float minCineY = cineWorld.SampleLaplandHeight(cinePos.X, cinePos.Z) + 1.15f;
                        if (cinePos.Y < minCineY)
                        {
                            cinePos.Y = minCineY;
                        }
                    }

                    float w;
                    if (_cinematicElapsed < CinematicBlendIn)
                    {
                        float u = _cinematicElapsed / CinematicBlendIn;
                        w = u * u * (3f - (2f * u));
                    }
                    else if (_cinematicElapsed > _cinematicDuration - CinematicBlendOut)
                    {
                        float u = Mathf.Clamp((_cinematicDuration - _cinematicElapsed) / CinematicBlendOut, 0f, 1f);
                        w = u * u * (3f - (2f * u));
                    }
                    else
                    {
                        w = 1f;
                    }

                    Vector3 finalPos = normalPos.Lerp(cinePos, w);
                    Vector3 finalLook = normalFocus.Lerp(_cinematicLookTarget, w);
                    _camera.GlobalPosition = finalPos;
                    if ((finalPos - finalLook).LengthSquared() > 0.01f)
                    {
                        _camera.LookAt(finalLook, Vector3.Up);
                    }
                    UpdateCameraShake(dt);
                    return;
                }
            }
            if (!IsModalOpen())
            {
                float stickX = ApplyDeadzone(Input.GetJoyAxis(0, JoyAxis.RightX));
                float stickY = ApplyDeadzone(Input.GetJoyAxis(0, JoyAxis.RightY));

                if (Mathf.Abs(stickX) > 0f || Mathf.Abs(stickY) > 0f)
                {
                    _yaw -= stickX * StickLookSpeed * dt;
                    _pitch = Mathf.Clamp(_pitch - (stickY * StickLookSpeed * dt), MinPitchRad, MaxPitchRad);
                    _manualOrbitCooldown = 2.4f;
                    usedManualOrbitInput = true;
                    ApplyPivotAngles();
                }

                float arrowX = (Input.IsKeyPressed(Key.Right) ? 1f : 0f) - (Input.IsKeyPressed(Key.Left) ? 1f : 0f);
                float arrowY = (Input.IsKeyPressed(Key.Down) ? 1f : 0f) - (Input.IsKeyPressed(Key.Up) ? 1f : 0f);

                if (Mathf.Abs(arrowX) > 0f || Mathf.Abs(arrowY) > 0f)
                {
                    _yaw -= arrowX * ArrowLookSpeed * dt;
                    _pitch = Mathf.Clamp(_pitch - (arrowY * ArrowLookSpeed * dt), MinPitchRad, MaxPitchRad);
                    _manualOrbitCooldown = 2.4f;
                    usedManualOrbitInput = true;
                    ApplyPivotAngles();
                }
            }

            bool mmbBoundToSkillNow = InputDeviceManager.Instance?.IsMouseButtonBoundToAnyAction(MouseButton.Middle) == true;
            bool isManuallyOrbiting = !IsModalOpen() && (
                usedManualOrbitInput ||
                (!mmbBoundToSkillNow && Input.IsMouseButtonPressed(MouseButton.Middle)) ||
                (_rmbDownInWorld && Input.IsMouseButtonPressed(MouseButton.Right)) ||
                (!mmbBoundToSkillNow && _mmbDownInWorld && Input.IsMouseButtonPressed(MouseButton.Middle)));

            bool isPlayerMoving = !IsModalOpen() && (PlayerController3D.Instance?.IsPlayerActivelyMoving == true);

            UpdateCombatCameraAssist(dt, isManuallyOrbiting || isPlayerMoving);
            UpdateLockRingVisual(dt);

            _currentDistance = Mathf.Lerp(_currentDistance, _targetDistance, Mathf.Min(1f, dt * 12f));
            UpdateCameraTransform();
            UpdateCameraShake(dt);
        }

        private void BuildHierarchy()
        {
            _yawPivot = new Node3D { Name = "YawPivot" };
            AddChild(_yawPivot);

            _pitchPivot = new Node3D { Name = "PitchPivot" };
            _yawPivot.AddChild(_pitchPivot);

            _camera = new Camera3D
            {
                Name = "PlayerCamera3D",
                Position = new Vector3(0f, 0f, DefaultDistance),
                Fov = 66f,
                Near = 0.15f,
                Far = 750f,
                Current = true
            };
            _pitchPivot.AddChild(_camera);

            ApplyPivotAngles();
        }

        private void ApplyPivotAngles()
        {
            _yawPivot.Rotation = new Vector3(0f, _yaw, 0f);
            _pitchPivot.Rotation = new Vector3(_pitch, 0f, 0f);
        }

        private void UpdateCameraTransform()
        {
            if (!IsInsideTree() || !IsInstanceValid(_camera))
            {
                return;
            }

            Vector3 focusPoint = _yawPivot.GlobalPosition;
            Vector3 desiredGlobal = _pitchPivot.ToGlobal(new Vector3(0f, 0f, _currentDistance));

            if (BeyondTheWall.Gameplay.World.LaplandWorldBuilder.Instance is { } world)
            {
                float minCamY = world.SampleLaplandHeight(desiredGlobal.X, desiredGlobal.Z) + 0.95f;
                if (desiredGlobal.Y < minCamY)
                {
                    desiredGlobal.Y = minCamY;
                }
            }

            _camera.GlobalPosition = desiredGlobal;
            if ((desiredGlobal - focusPoint).LengthSquared() > 0.01f)
            {
                _camera.LookAt(focusPoint, Vector3.Up);
            }
        }

        private void UpdateCameraShake(float dt)
        {
            if (_shakeTimeRemaining <= 0f)
            {
                _camera.HOffset = 0f;
                _camera.VOffset = 0f;
                _shakeIntensity = 0f;
                return;
            }

            _shakeTimeRemaining = Mathf.Max(0f, _shakeTimeRemaining - dt);
            float decay = _shakeTimeRemaining / _shakeDuration;
            float mag = _shakeIntensity * decay;
            _camera.HOffset = (((float)_shakeRng.NextDouble() * 2f) - 1f) * mag;
            _camera.VOffset = (((float)_shakeRng.NextDouble() * 2f) - 1f) * mag;
        }

        private void BuildLockRingVisual()
        {
            if (RenderingServer.GetRenderingDevice() is null)
            {
                return;
            }

            _lockRingMesh = new MeshInstance3D
            {
                Name = "TargetLockRingMesh",
                Mesh = new TorusMesh
                {
                    InnerRadius = 0.94f,
                    OuterRadius = 1.00f,
                    Rings = 28,
                    RingSegments = 10
                },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = new Color(1.0f, 0.84f, 0.28f, 0.72f),
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    NoDepthTest = false
                },
                TopLevel = true,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false
            };
            AddChild(_lockRingMesh);
        }

        private void UpdateCombatCameraAssist(float dt, bool isManuallyOrbiting)
        {
            if (_manualOrbitCooldown > 0f)
            {
                _manualOrbitCooldown = MathF.Max(0f, _manualOrbitCooldown - dt);
            }
            if (_hitFocusTimer > 0f)
            {
                _hitFocusTimer = MathF.Max(0f, _hitFocusTimer - dt);
            }
            if (_softCombatTimer > 0f)
            {
                _softCombatTimer = MathF.Max(0f, _softCombatTimer - dt);
            }
            if (_aggroScanCooldown > 0f)
            {
                _aggroScanCooldown = MathF.Max(0f, _aggroScanCooldown - dt);
            }

            // Keep locked target fresh or auto-cycle to nearby aggroed threat on death/out-of-range.
            if (_lockedTarget is not null && (!IsTargetValidAlive(_lockedTarget) || HorizontalDistSq(_lockedTarget.GlobalPosition) > 34f * 34f))
            {
                _lockedTarget = FindNearestAggroedEnemy(22f);
            }

            if (IsModalOpen() || isManuallyOrbiting || !IsInstanceValid(_yawPivot))
            {
                return;
            }

            // Priority 1: Active target lock-on
            if (LockedTarget is { } locked && _manualOrbitCooldown <= 0.35f)
            {
                StepYawSmooth(ComputeYawToward(locked.GlobalPosition), dt, gain: 4.0f, maxRadPerSec: 3.4f);
                return;
            }

            if (!CombatCameraAssistEnabled || _manualOrbitCooldown > 0f)
            {
                return;
            }

            // Priority 2a: Recently hit by an attacker (gently turns toward off-axis attackers)
            if (_hitFocusTimer > 0f)
            {
                Vector3 targetPos = IsTargetValidAlive(_hitFocusTarget) ? _hitFocusTarget!.GlobalPosition : _hitFocusFallbackPos;
                if (HorizontalDistSq(targetPos) > 0.35f * 0.35f)
                {
                    float targetYaw = ComputeYawToward(targetPos);
                    float angleDiff = Mathf.Abs(Mathf.AngleDifference(_yaw, targetYaw));
                    if (angleDiff > Mathf.DegToRad(38f))
                    {
                        StepYawSmooth(targetYaw, dt, gain: 1.9f, maxRadPerSec: 1.55f);
                    }
                    return;
                }
            }

            // Priority 2b: Soft combat follow on close active threat (throttled group scan)
            Node3D? threat = null;
            if (IsTargetValidAlive(_softCombatTarget) && HorizontalDistSq(_softCombatTarget!.GlobalPosition) <= 16f * 16f)
            {
                threat = _softCombatTarget;
            }
            else if (GameSession.Instance?.ActiveCharacter is not null)
            {
                if (_aggroScanCooldown <= 0f)
                {
                    _aggroScanCooldown = 0.25f;
                    _cachedAggroThreat = FindNearestAggroedEnemy(14f);
                }
                if (IsTargetValidAlive(_cachedAggroThreat) && HorizontalDistSq(_cachedAggroThreat!.GlobalPosition) <= 14f * 14f)
                {
                    threat = _cachedAggroThreat;
                }
                else
                {
                    _cachedAggroThreat = null;
                }
            }
            if (threat is not null && HorizontalDistSq(threat.GlobalPosition) > 0.35f * 0.35f)
            {
                float targetYaw = ComputeYawToward(threat.GlobalPosition);
                float angleDiff = Mathf.Abs(Mathf.AngleDifference(_yaw, targetYaw));
                if (angleDiff > Mathf.DegToRad(42f))
                {
                    StepYawSmooth(targetYaw, dt, gain: 1.15f, maxRadPerSec: 0.85f);
                }
            }
        }

        private void StepYawSmooth(float targetYaw, float dt, float gain, float maxRadPerSec)
        {
            float diff = Mathf.AngleDifference(_yaw, targetYaw);
            float angularVel = Mathf.Clamp(diff * gain, -maxRadPerSec, maxRadPerSec);
            float maxStep = Mathf.Abs(diff);
            float step = Mathf.Clamp(angularVel * dt, -maxStep, maxStep);
            _yaw += step;
            ApplyPivotAngles();
        }

        private void UpdateLockRingVisual(float dt)
        {
            if (_lockRingMesh is null || !IsInstanceValid(_lockRingMesh))
            {
                return;
            }

            if (LockedTarget is not { } target)
            {
                _lockRingMesh.Visible = false;
                return;
            }

            _lockRingAnimTime += dt;
            float ringRadiusScale = target is EnemyAgent3D agent
                ? Mathf.Clamp(agent.BodyHitRadius * 1.15f, 0.9f, 3.2f)
                : 1.0f;
            float pulse = 1.0f + (0.06f * MathF.Sin(_lockRingAnimTime * 6.0f));
            float floorY = BeyondTheWall.Gameplay.World.LaplandWorldBuilder.Instance is { } world
                ? MathF.Max(target.GlobalPosition.Y, world.SampleLaplandHeight(target.GlobalPosition.X, target.GlobalPosition.Z))
                : target.GlobalPosition.Y;

            _lockRingMesh.Visible = true;
            _lockRingMesh.GlobalPosition = new Vector3(target.GlobalPosition.X, floorY + 0.08f, target.GlobalPosition.Z);
            _lockRingMesh.Scale = new Vector3(ringRadiusScale * pulse, 0.06f, ringRadiusScale * pulse);
            _lockRingMesh.Rotation = new Vector3(0f, _lockRingAnimTime * 1.4f, 0f);
        }

        private float ComputeYawToward(Vector3 worldTargetPos)
        {
            Vector3 diff = worldTargetPos - GlobalPosition;
            diff.Y = 0f;
            return diff.LengthSquared() > 0.0001f ? Mathf.Atan2(-diff.X, -diff.Z) : _yaw;
        }

        private float HorizontalDistSq(Vector3 worldPos)
        {
            float dx = worldPos.X - GlobalPosition.X;
            float dz = worldPos.Z - GlobalPosition.Z;
            return (dx * dx) + (dz * dz);
        }

        private Node3D? FindNearestAggroedEnemy(float maxRange)
        {
            SceneTree? tree = GetTree();
            if (tree is null)
            {
                return null;
            }

            Node3D? best = null;
            float bestDistSq = maxRange * maxRange;
            foreach (Node node in tree.GetNodesInGroup("damageable_enemies"))
            {
                if (node is not EnemyAgent3D agent || !agent.IsAlive || !agent.IsAggroed)
                {
                    continue;
                }

                float dSq = HorizontalDistSq(agent.GlobalPosition);
                if (dSq <= bestDistSq)
                {
                    bestDistSq = dSq;
                    best = agent;
                }
            }
            return best;
        }

        private static bool IsTargetValidAlive(Node3D? node)
        {
            return node is not null &&
                IsInstanceValid(node) &&
                node is IDamageable dmg &&
                dmg.IsEnemy &&
                dmg.IsAlive;
        }

        private static bool IsModalOpen()
        {
            return GameSession.Instance?.IsUiModalOpen == true;
        }

        private static float ApplyDeadzone(float value)
        {
            float abs = Mathf.Abs(value);
            if (abs <= StickDeadzone)
            {
                return 0f;
            }

            return Mathf.Sign(value) * ((abs - StickDeadzone) / (1f - StickDeadzone));
        }
    }
}
