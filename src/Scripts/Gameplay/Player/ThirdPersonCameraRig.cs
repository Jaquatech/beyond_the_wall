using System;
using BeyondTheWall.Core.RPG;
using Godot;

namespace BeyondTheWall.Gameplay.Player
{
    /// <summary>
    /// Smooth third-person trailing camera rig (<c>YawPivot -&gt; PitchPivot -&gt; SpringArm3D -&gt; Camera3D</c>)
    /// supporting captured or dragged mouse look, arrow-key orbit, gamepad right-stick orbit,
    /// scroll-wheel zoom (4.5m–20m), and automatic pause when any UI modal is open.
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
        private SpringArm3D _springArm = null!;
        private Camera3D _camera = null!;
        private readonly Random _shakeRng = new();

        private float _yaw;
        private float _pitch = Mathf.DegToRad(-35f);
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
        }

        /// <summary>
        /// Applies a camera pitch angle (in degrees, clamped strictly above ground) and zoom distance preset.
        /// </summary>
        public void ApplyCameraPreset(float pitchDegrees, float distance)
        {
            _pitch = Mathf.Clamp(Mathf.DegToRad(pitchDegrees), MinPitchRad, MaxPitchRad);
            _targetDistance = Mathf.Clamp(distance, MinDistance, MaxDistance);

            if (IsInstanceValid(_pitchPivot) && IsInstanceValid(_yawPivot))
            {
                ApplyPivotAngles();
            }
        }

        /// <summary>
        /// Excludes a physics body <see cref="Rid"/> (such as the player collider) from camera spring-arm collision.
        /// </summary>
        public void AddExcludedRid(Rid rid)
        {
            if (IsInstanceValid(_springArm))
            {
                _springArm.AddExcludedObject(rid);
            }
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

            _springArm.SpringLength = Mathf.Lerp(_springArm.SpringLength, _targetDistance, Mathf.Min(1f, dt * 12f));
            UpdateCameraShake(dt);

            _camera.Position = Vector3.Zero;
            if (BeyondTheWall.Gameplay.World.LaplandWorldBuilder.Instance is { } world)
            {
                Vector3 camGlobal = _camera.GlobalPosition;
                float minCamY = world.SampleLaplandHeight(camGlobal.X, camGlobal.Z) + 0.85f;
                if (camGlobal.Y < minCamY)
                {
                    _camera.GlobalPosition = new Vector3(camGlobal.X, minCamY, camGlobal.Z);
                }
            }
        }

        private void BuildHierarchy()
        {
            _yawPivot = new Node3D { Name = "YawPivot" };
            AddChild(_yawPivot);

            _pitchPivot = new Node3D { Name = "PitchPivot" };
            _yawPivot.AddChild(_pitchPivot);

            _springArm = new SpringArm3D
            {
                Name = "SpringArm3D",
                CollisionMask = 16u,
                SpringLength = DefaultDistance,
                Margin = 0.25f,
                Shape = new SphereShape3D { Radius = 0.22f }
            };
            _pitchPivot.AddChild(_springArm);

            _camera = new Camera3D
            {
                Name = "PlayerCamera3D",
                Fov = 68f,
                Near = 0.1f,
                Far = 650f,
                Current = true
            };
            _springArm.AddChild(_camera);

            ApplyPivotAngles();
        }

        private void ApplyPivotAngles()
        {
            _yawPivot.Rotation = new Vector3(0f, _yaw, 0f);
            _pitchPivot.Rotation = new Vector3(_pitch, 0f, 0f);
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
