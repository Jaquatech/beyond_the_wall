using System;
using BeyondTheWall.Core.RPG;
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
        private bool _rmbDownInWorld;
        private float _rmbDragPixels;
        private bool _pendingQuickRightClick;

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
            UpdateCameraTransform();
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

            if (@event is InputEventMouseMotion mouseMotion &&
                (Input.IsMouseButtonPressed(MouseButton.Middle)
                    || (_rmbDownInWorld && Input.IsMouseButtonPressed(MouseButton.Right))))
            {
                _rmbDragPixels += mouseMotion.Relative.Length();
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
        }

        /// <inheritdoc />
        public override void _Process(double delta)
        {
            float dt = (float)delta;
            if (dt <= 0f)
            {
                return;
            }

            if (!IsModalOpen())
            {
                float stickX = ApplyDeadzone(Input.GetJoyAxis(0, JoyAxis.RightX));
                float stickY = ApplyDeadzone(Input.GetJoyAxis(0, JoyAxis.RightY));

                if (Mathf.Abs(stickX) > 0f || Mathf.Abs(stickY) > 0f)
                {
                    _yaw -= stickX * StickLookSpeed * dt;
                    _pitch = Mathf.Clamp(_pitch - (stickY * StickLookSpeed * dt), MinPitchRad, MaxPitchRad);
                    ApplyPivotAngles();
                }

                float arrowX = (Input.IsKeyPressed(Key.Right) ? 1f : 0f) - (Input.IsKeyPressed(Key.Left) ? 1f : 0f);
                float arrowY = (Input.IsKeyPressed(Key.Down) ? 1f : 0f) - (Input.IsKeyPressed(Key.Up) ? 1f : 0f);

                if (Mathf.Abs(arrowX) > 0f || Mathf.Abs(arrowY) > 0f)
                {
                    _yaw -= arrowX * ArrowLookSpeed * dt;
                    _pitch = Mathf.Clamp(_pitch - (arrowY * ArrowLookSpeed * dt), MinPitchRad, MaxPitchRad);
                    ApplyPivotAngles();
                }
            }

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
