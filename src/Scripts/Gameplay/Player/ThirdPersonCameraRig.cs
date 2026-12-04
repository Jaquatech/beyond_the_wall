using System;
using BeyondTheWall.Core.RPG;
using Godot;

namespace BeyondTheWall.Gameplay.Player
{
    /// <summary>
    /// Smooth third-person trailing camera rig (<c>YawPivot -&gt; PitchPivot -&gt; SpringArm3D -&gt; Camera3D</c>)
    /// supporting captured mouse look, gamepad right-stick orbit, scroll-wheel zoom (3.5m–10.5m),
    /// and automatic pause when any UI modal is open.
    /// </summary>
    public partial class ThirdPersonCameraRig : Node3D
    {
        private const float MinDistance = 3.5f;
        private const float MaxDistance = 10.5f;
        private const float DefaultDistance = 6.5f;
        private const float ZoomStep = 0.75f;
        private const float MouseSensitivity = 0.0026f;
        private const float StickLookSpeed = 2.4f;
        private const float StickDeadzone = 0.16f;
        private static readonly float MinPitchRad = Mathf.DegToRad(-65f);
        private static readonly float MaxPitchRad = Mathf.DegToRad(26f);

        private Node3D _yawPivot = null!;
        private Node3D _pitchPivot = null!;
        private SpringArm3D _springArm = null!;
        private Camera3D _camera = null!;
        private readonly Random _shakeRng = new();

        private float _yaw;
        private float _pitch = Mathf.DegToRad(-22f);
        private float _targetDistance = DefaultDistance;
        private float _shakeTimeRemaining;
        private float _shakeDuration = 0.25f;
        private float _shakeIntensity;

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
        public override void _Ready()
        {
            Position = new Vector3(0f, 1.55f, 0f);
            BuildHierarchy();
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

            if (@event is InputEventMouseMotion mouseMotion &&
                Input.MouseMode == Input.MouseModeEnum.Captured)
            {
                _yaw -= mouseMotion.Relative.X * MouseSensitivity;
                _pitch = Mathf.Clamp(_pitch - (mouseMotion.Relative.Y * MouseSensitivity), MinPitchRad, MaxPitchRad);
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
            }

            _springArm.SpringLength = Mathf.Lerp(_springArm.SpringLength, _targetDistance, Mathf.Min(1f, dt * 12f));
            UpdateCameraShake(dt);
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
                CollisionMask = 1u,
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
