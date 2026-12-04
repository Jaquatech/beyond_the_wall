using System;
using System.Collections.Generic;
using Godot;

namespace BeyondTheWall.Core.Input
{
    /// <summary>
    /// Autoload singleton that registers default keyboard/mouse and gamepad bindings in <see cref="InputMap"/>,
    /// detects seamless hot-swapping between input devices, and provides human-readable prompt glyphs.
    /// </summary>
    public partial class InputDeviceManager : Node
    {
        private const float ActionDeadzone = 0.25f;
        private const float JoypadMotionSwitchThreshold = 0.25f;

        private sealed class ActionBindingSpec
        {
            public ActionBindingSpec(
                Func<InputEvent> createKeyboardMouseEvent,
                Func<InputEvent> createGamepadEvent,
                string keyboardMouseGlyph,
                string gamepadGlyph)
            {
                CreateKeyboardMouseEvent = createKeyboardMouseEvent;
                CreateGamepadEvent = createGamepadEvent;
                KeyboardMouseGlyph = keyboardMouseGlyph;
                GamepadGlyph = gamepadGlyph;
            }

            public Func<InputEvent> CreateKeyboardMouseEvent { get; }
            public Func<InputEvent> CreateGamepadEvent { get; }
            public string KeyboardMouseGlyph { get; }
            public string GamepadGlyph { get; }
        }

        private static readonly IReadOnlyDictionary<string, ActionBindingSpec> DefaultBindings =
            new Dictionary<string, ActionBindingSpec>(StringComparer.Ordinal)
            {
                ["move_forward"] = new ActionBindingSpec(
                    () => CreateKeyEvent(Key.W),
                    () => CreateJoyAxisEvent(JoyAxis.LeftY, -1.0f),
                    "[W]",
                    "(LS Up)"),
                ["move_back"] = new ActionBindingSpec(
                    () => CreateKeyEvent(Key.S),
                    () => CreateJoyAxisEvent(JoyAxis.LeftY, 1.0f),
                    "[S]",
                    "(LS Down)"),
                ["move_left"] = new ActionBindingSpec(
                    () => CreateKeyEvent(Key.A),
                    () => CreateJoyAxisEvent(JoyAxis.LeftX, -1.0f),
                    "[A]",
                    "(LS Left)"),
                ["move_right"] = new ActionBindingSpec(
                    () => CreateKeyEvent(Key.D),
                    () => CreateJoyAxisEvent(JoyAxis.LeftX, 1.0f),
                    "[D]",
                    "(LS Right)"),
                ["jump_interact"] = new ActionBindingSpec(
                    () => CreateKeyEvent(Key.Space),
                    () => CreateJoyButtonEvent(JoyButton.A),
                    "[Space]",
                    "(A)"),
                ["dodge"] = new ActionBindingSpec(
                    () => CreateKeyEvent(Key.Shift),
                    () => CreateJoyButtonEvent(JoyButton.B),
                    "[Shift]",
                    "(B)"),
                ["skill_primary"] = new ActionBindingSpec(
                    () => CreateMouseButtonEvent(MouseButton.Left),
                    () => CreateJoyButtonEvent(JoyButton.X),
                    "[LMB]",
                    "(X)"),
                ["skill_core"] = new ActionBindingSpec(
                    () => CreateMouseButtonEvent(MouseButton.Right),
                    () => CreateJoyAxisEvent(JoyAxis.TriggerRight, 1.0f),
                    "[RMB]",
                    "(RT)"),
                ["skill_1"] = new ActionBindingSpec(
                    () => CreateKeyEvent(Key.Key1),
                    () => CreateJoyButtonEvent(JoyButton.LeftShoulder),
                    "[1]",
                    "(LB)"),
                ["skill_2"] = new ActionBindingSpec(
                    () => CreateKeyEvent(Key.Key2),
                    () => CreateJoyButtonEvent(JoyButton.RightShoulder),
                    "[2]",
                    "(RB)"),
                ["skill_3"] = new ActionBindingSpec(
                    () => CreateKeyEvent(Key.Key3),
                    () => CreateJoyAxisEvent(JoyAxis.TriggerLeft, 1.0f),
                    "[3]",
                    "(LT)"),
                ["skill_4"] = new ActionBindingSpec(
                    () => CreateKeyEvent(Key.Key4),
                    () => CreateJoyButtonEvent(JoyButton.Y),
                    "[4]",
                    "(Y)"),
                ["use_potion"] = new ActionBindingSpec(
                    () => CreateKeyEvent(Key.R),
                    () => CreateJoyButtonEvent(JoyButton.DpadUp),
                    "[R]",
                    "(D-Up)"),
                ["toggle_mount"] = new ActionBindingSpec(
                    () => CreateKeyEvent(Key.Z),
                    () => CreateJoyButtonEvent(JoyButton.DpadRight),
                    "[Z]",
                    "(D-Right)"),
                ["toggle_quest_tracker"] = new ActionBindingSpec(
                    () => CreateKeyEvent(Key.Q),
                    () => CreateJoyButtonEvent(JoyButton.DpadLeft),
                    "[Q]",
                    "(D-Left)"),
                ["toggle_character"] = new ActionBindingSpec(
                    () => CreateKeyEvent(Key.C),
                    () => CreateJoyButtonEvent(JoyButton.Back),
                    "[C]",
                    "(View)"),
                ["toggle_skills"] = new ActionBindingSpec(
                    () => CreateKeyEvent(Key.K),
                    () => CreateJoyButtonEvent(JoyButton.DpadDown),
                    "[K]",
                    "(D-Down)"),
                ["toggle_map"] = new ActionBindingSpec(
                    () => CreateKeyEvent(Key.M),
                    () => CreateJoyButtonEvent(JoyButton.Start),
                    "[M]",
                    "(Menu)"),
            };

        /// <summary>
        /// Gets the active singleton instance of <see cref="InputDeviceManager"/> once entered into the scene tree.
        /// </summary>
        public static InputDeviceManager? Instance { get; private set; }

        /// <summary>
        /// Gets the currently active input device family.
        /// </summary>
        public InputDeviceType CurrentDevice { get; private set; } = InputDeviceType.KeyboardMouse;

        /// <summary>
        /// Raised whenever <see cref="CurrentDevice"/> switches between keyboard/mouse and gamepad.
        /// </summary>
        public event Action<InputDeviceType>? DeviceChanged;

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
            ProcessMode = ProcessModeEnum.Always;
            RegisterDefaultActions();
        }

        /// <inheritdoc />
        public override void _Input(InputEvent @event)
        {
            switch (@event)
            {
                case InputEventKey { Pressed: true }:
                case InputEventMouseButton { Pressed: true }:
                    SwitchDevice(InputDeviceType.KeyboardMouse);
                    break;

                case InputEventJoypadButton { Pressed: true }:
                    SwitchDevice(InputDeviceType.Gamepad);
                    break;

                case InputEventJoypadMotion motion when Mathf.Abs(motion.AxisValue) > JoypadMotionSwitchThreshold:
                    SwitchDevice(InputDeviceType.Gamepad);
                    break;
            }
        }

        /// <summary>
        /// Ensures all core gameplay and UI actions exist in <see cref="InputMap"/> with both keyboard/mouse
        /// and gamepad bindings.
        /// </summary>
        public void RegisterDefaultActions()
        {
            foreach (KeyValuePair<string, ActionBindingSpec> entry in DefaultBindings)
            {
                string actionName = entry.Key;
                ActionBindingSpec spec = entry.Value;

                if (InputMap.HasAction(actionName))
                {
                    continue;
                }

                InputMap.AddAction(actionName, ActionDeadzone);
                InputMap.ActionAddEvent(actionName, spec.CreateKeyboardMouseEvent());
                InputMap.ActionAddEvent(actionName, spec.CreateGamepadEvent());
            }
        }

        /// <summary>
        /// Returns a human-readable prompt glyph for the specified action matching <see cref="CurrentDevice"/>.
        /// </summary>
        /// <param name="actionName">The input action name (for example <c>"skill_core"</c>).</param>
        /// <returns>A formatted prompt glyph such as <c>"[RMB]"</c> or <c>"(RT)"</c>.</returns>
        public string GetPromptGlyph(string actionName)
        {
            return GetPromptGlyph(actionName, CurrentDevice);
        }

        /// <summary>
        /// Returns a human-readable prompt glyph for the specified action and target input device.
        /// </summary>
        /// <param name="actionName">The input action name (for example <c>"skill_core"</c>).</param>
        /// <param name="deviceType">The device family whose glyph should be returned.</param>
        /// <returns>A formatted prompt glyph such as <c>"[RMB]"</c> or <c>"(RT)"</c>.</returns>
        public string GetPromptGlyph(string actionName, InputDeviceType deviceType)
        {
            if (string.IsNullOrWhiteSpace(actionName))
            {
                return "[?]";
            }

            if (!DefaultBindings.TryGetValue(actionName, out ActionBindingSpec? spec))
            {
                return $"[{actionName}]";
            }

            return deviceType == InputDeviceType.Gamepad
                ? spec.GamepadGlyph
                : spec.KeyboardMouseGlyph;
        }

        private void SwitchDevice(InputDeviceType nextDevice)
        {
            if (CurrentDevice == nextDevice)
            {
                return;
            }

            CurrentDevice = nextDevice;
            DeviceChanged?.Invoke(CurrentDevice);
        }

        private static InputEventKey CreateKeyEvent(Key key)
        {
            return new InputEventKey
            {
                Keycode = key,
            };
        }

        private static InputEventMouseButton CreateMouseButtonEvent(MouseButton button)
        {
            return new InputEventMouseButton
            {
                ButtonIndex = button,
            };
        }

        private static InputEventJoypadButton CreateJoyButtonEvent(JoyButton button)
        {
            return new InputEventJoypadButton
            {
                ButtonIndex = button,
            };
        }

        private static InputEventJoypadMotion CreateJoyAxisEvent(JoyAxis axis, float axisValue)
        {
            return new InputEventJoypadMotion
            {
                Axis = axis,
                AxisValue = axisValue,
            };
        }
    }
}
