using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Core.Save;
using Godot;

namespace BeyondTheWall.Core.Input
{
    /// <summary>
    /// Metadata describing a player-rebindable action shown in Settings and Skill Tree keybinding pickers.
    /// </summary>
    public sealed record RebindableActionInfo(string ActionName, string DefaultDisplayName, string Category);

    /// <summary>
    /// Autoload singleton that registers default keyboard/mouse and gamepad bindings in <see cref="InputMap"/>,
    /// manages customizable conflict-checked keyboard/mouse rebinding and persistence,
    /// detects seamless hot-swapping between input devices, and provides human-readable prompt glyphs.
    /// </summary>
    public partial class InputDeviceManager : Node
    {
        private const float ActionDeadzone = 0.25f;
        private const float JoypadMotionSwitchThreshold = 0.25f;

        private sealed class ActionBindingSpec
        {
            public ActionBindingSpec(
                KeybindingEntry defaultEntry,
                Func<InputEvent> createGamepadEvent,
                string keyboardMouseGlyph,
                string gamepadGlyph,
                string defaultDisplayName)
            {
                DefaultEntry = defaultEntry;
                CreateGamepadEvent = createGamepadEvent;
                KeyboardMouseGlyph = keyboardMouseGlyph;
                GamepadGlyph = gamepadGlyph;
                DefaultDisplayName = defaultDisplayName;
            }

            public KeybindingEntry DefaultEntry { get; }
            public Func<InputEvent> CreateGamepadEvent { get; }
            public string KeyboardMouseGlyph { get; }
            public string GamepadGlyph { get; }
            public string DefaultDisplayName { get; }
        }

        private static readonly IReadOnlyDictionary<string, ActionBindingSpec> DefaultBindings =
            new Dictionary<string, ActionBindingSpec>(StringComparer.Ordinal)
            {
                ["move_forward"] = new ActionBindingSpec(
                    KeyEntry(Key.W),
                    () => CreateJoyAxisEvent(JoyAxis.LeftY, -1.0f),
                    "[W]",
                    "(LS Up)",
                    "Move Forward"),
                ["move_back"] = new ActionBindingSpec(
                    KeyEntry(Key.S),
                    () => CreateJoyAxisEvent(JoyAxis.LeftY, 1.0f),
                    "[S]",
                    "(LS Down)",
                    "Move Back"),
                ["move_left"] = new ActionBindingSpec(
                    KeyEntry(Key.A),
                    () => CreateJoyAxisEvent(JoyAxis.LeftX, -1.0f),
                    "[A]",
                    "(LS Left)",
                    "Move Left"),
                ["move_right"] = new ActionBindingSpec(
                    KeyEntry(Key.D),
                    () => CreateJoyAxisEvent(JoyAxis.LeftX, 1.0f),
                    "[D]",
                    "(LS Right)",
                    "Move Right"),
                ["jump_interact"] = new ActionBindingSpec(
                    KeyEntry(Key.Space),
                    () => CreateJoyButtonEvent(JoyButton.A),
                    "[Space]",
                    "(A)",
                    "Jump / Interact"),
                ["dodge"] = new ActionBindingSpec(
                    KeyEntry(Key.Shift),
                    () => CreateJoyButtonEvent(JoyButton.B),
                    "[Shift]",
                    "(B)",
                    "Dodge / Gallop"),
                ["skill_primary"] = new ActionBindingSpec(
                    MouseEntry(MouseButton.Left),
                    () => CreateJoyButtonEvent(JoyButton.X),
                    "[LMB]",
                    "(X)",
                    "Basic Skill"),
                ["skill_core"] = new ActionBindingSpec(
                    MouseEntry(MouseButton.Right),
                    () => CreateJoyAxisEvent(JoyAxis.TriggerRight, 1.0f),
                    "[RMB]",
                    "(RT)",
                    "Core Skill"),
                ["skill_1"] = new ActionBindingSpec(
                    KeyEntry(Key.Key1),
                    () => CreateJoyButtonEvent(JoyButton.LeftShoulder),
                    "[1]",
                    "(LB)",
                    "Skill Slot 1"),
                ["skill_2"] = new ActionBindingSpec(
                    KeyEntry(Key.Key2),
                    () => CreateJoyButtonEvent(JoyButton.RightShoulder),
                    "[2]",
                    "(RB)",
                    "Skill Slot 2"),
                ["skill_3"] = new ActionBindingSpec(
                    KeyEntry(Key.Key3),
                    () => CreateJoyAxisEvent(JoyAxis.TriggerLeft, 1.0f),
                    "[3]",
                    "(LT)",
                    "Skill Slot 3"),
                ["skill_4"] = new ActionBindingSpec(
                    KeyEntry(Key.Key4),
                    () => CreateJoyButtonEvent(JoyButton.Y),
                    "[4]",
                    "(Y)",
                    "Skill Slot 4"),
                ["use_potion"] = new ActionBindingSpec(
                    KeyEntry(Key.R),
                    () => CreateJoyButtonEvent(JoyButton.DpadUp),
                    "[R]",
                    "(D-Up)",
                    "Health Potion"),
                ["toggle_mount"] = new ActionBindingSpec(
                    KeyEntry(Key.Z),
                    () => CreateJoyButtonEvent(JoyButton.DpadRight),
                    "[Z]",
                    "(D-Right)",
                    "Reindeer Mount"),
                ["toggle_quest_tracker"] = new ActionBindingSpec(
                    KeyEntry(Key.Q),
                    () => CreateJoyButtonEvent(JoyButton.DpadLeft),
                    "[Q]",
                    "(D-Left)",
                    "Quest Tracker"),
                ["toggle_character"] = new ActionBindingSpec(
                    KeyEntry(Key.C),
                    () => CreateJoyButtonEvent(JoyButton.Back),
                    "[C]",
                    "(View)",
                    "Character & Gear"),
                ["toggle_skills"] = new ActionBindingSpec(
                    KeyEntry(Key.K),
                    () => CreateJoyButtonEvent(JoyButton.DpadDown),
                    "[K]",
                    "(D-Down)",
                    "Skill Tree"),
                ["toggle_map"] = new ActionBindingSpec(
                    KeyEntry(Key.M),
                    () => CreateJoyButtonEvent(JoyButton.Start),
                    "[M]",
                    "(Menu)",
                    "World Map"),
            };

        /// <summary>
        /// Ordered list of player-rebindable actions grouped by UI section.
        /// </summary>
        public static readonly IReadOnlyList<RebindableActionInfo> RebindableActions = new RebindableActionInfo[]
        {
            new("skill_primary", "Basic Skill", "Skills"),
            new("skill_core", "Core Skill", "Skills"),
            new("skill_1", "Skill Slot 1", "Skills"),
            new("skill_2", "Skill Slot 2", "Skills"),
            new("skill_3", "Skill Slot 3", "Skills"),
            new("skill_4", "Skill Slot 4", "Skills"),

            new("dodge", "Dodge / Reindeer Gallop", "Combat"),
            new("use_potion", "Health Potion", "Combat"),
            new("toggle_mount", "Reindeer Mount", "Combat"),
            new("jump_interact", "Jump / Interact", "Combat"),

            new("toggle_character", "Character & Gear", "Panels"),
            new("toggle_skills", "Skill Tree", "Panels"),
            new("toggle_map", "World Map", "Panels"),
            new("toggle_quest_tracker", "Quest Tracker", "Panels"),
        };

        private static readonly HashSet<string> RebindableActionSet = BuildRebindableSet();

        private static readonly Dictionary<Key, string> ReservedKeys = new()
        {
            [Key.Escape] = "System Menu / Cancel",
            [Key.Tab] = "Target Lock-On / Compare",
            [Key.E] = "Interact (NPC / Shrine / Portal / Cache)",
            [Key.F] = "Blacksmith Forge",
            [Key.B] = "Town Strongbox",
            [Key.V] = "Town Portal",
            [Key.J] = "Quest Journal",
            [Key.G] = "FPS Graph",
            [Key.F3] = "FPS Graph",
            [Key.P] = "Pause Game",
            [Key.Up] = "Camera Orbit",
            [Key.Down] = "Camera Orbit",
            [Key.Left] = "Camera Orbit",
            [Key.Right] = "Camera Orbit",
        };

        private static readonly Dictionary<MouseButton, string> ReservedMouseButtons = new()
        {
            [MouseButton.WheelUp] = "Camera Zoom",
            [MouseButton.WheelDown] = "Camera Zoom",
            [MouseButton.WheelLeft] = "Camera Zoom",
            [MouseButton.WheelRight] = "Camera Zoom",
        };

        private readonly Dictionary<string, KeybindingEntry> _activeBindings = new(StringComparer.Ordinal);

        /// <summary>
        /// Returns true if <paramref name="button"/> is currently bound to any rebindable action.
        /// </summary>
        public bool IsMouseButtonBoundToAnyAction(MouseButton button)
        {
            foreach (KeybindingEntry entry in _activeBindings.Values)
            {
                if (string.Equals(entry.Kind, "Mouse", StringComparison.OrdinalIgnoreCase) && entry.Code == (long)button)
                {
                    return true;
                }
            }
            return false;
        }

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

        /// <summary>
        /// Raised whenever a keyboard/mouse keybinding is changed, loaded, or reset.
        /// </summary>
        public event Action? BindingsChanged;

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

                if (!_activeBindings.ContainsKey(actionName))
                {
                    _activeBindings[actionName] = CloneEntry(spec.DefaultEntry);
                }

                if (InputMap.HasAction(actionName))
                {
                    continue;
                }

                InputMap.AddAction(actionName, ActionDeadzone);
                InputMap.ActionAddEvent(actionName, CreateInputEvent(spec.DefaultEntry));
                InputMap.ActionAddEvent(actionName, spec.CreateGamepadEvent());
            }
        }

        /// <summary>
        /// Loads custom keybindings from disk via <see cref="SaveManager"/> and applies all valid non-conflicting bindings.
        /// </summary>
        public void LoadSavedBindings(SaveManager? saveManagerOverride = null)
        {
            RegisterDefaultActions();
            ResetAllBindingsToDefaults(persist: false, notify: false);

            SaveManager? saver = saveManagerOverride ?? SaveManager.Instance;
            if (saver is null)
            {
                BindingsChanged?.Invoke();
                return;
            }

            KeybindingConfig config = saver.LoadKeybindings();
            foreach (KeyValuePair<string, KeybindingEntry> kv in config.Bindings)
            {
                if (!RebindableActionSet.Contains(kv.Key) || kv.Value is null)
                {
                    continue;
                }

                TryRebindAction(kv.Key, kv.Value, out _, persist: false, notify: false);
            }

            BindingsChanged?.Invoke();
        }

        /// <summary>
        /// Persists all rebindable custom bindings via <see cref="SaveManager"/>.
        /// </summary>
        public void SaveCurrentBindings(SaveManager? saveManagerOverride = null)
        {
            SaveManager? saver = saveManagerOverride ?? SaveManager.Instance;
            if (saver is null)
            {
                return;
            }

            var config = new KeybindingConfig();
            foreach (RebindableActionInfo info in RebindableActions)
            {
                if (_activeBindings.TryGetValue(info.ActionName, out KeybindingEntry? entry))
                {
                    config.Bindings[info.ActionName] = CloneEntry(entry);
                }
            }

            saver.SaveKeybindings(config);
        }

        /// <summary>
        /// Restores every action back to its default keyboard/mouse binding.
        /// </summary>
        public void ResetAllBindingsToDefaults(bool persist = true)
        {
            ResetAllBindingsToDefaults(persist, notify: true);
        }

        private void ResetAllBindingsToDefaults(bool persist, bool notify)
        {
            RegisterDefaultActions();

            foreach (KeyValuePair<string, ActionBindingSpec> kv in DefaultBindings)
            {
                KeybindingEntry def = CloneEntry(kv.Value.DefaultEntry);
                _activeBindings[kv.Key] = def;
                ApplyKeyboardMouseEventToInputMap(kv.Key, def);
            }

            if (persist)
            {
                SaveCurrentBindings();
            }

            if (notify)
            {
                BindingsChanged?.Invoke();
            }
        }

        /// <summary>
        /// Attempts to assign <paramref name="newEvent"/> (keyboard key or mouse button) to <paramref name="actionName"/>,
        /// rejecting reserved inputs or keys already assigned to another action with a descriptive error message.
        /// </summary>
        public bool TryRebindAction(string actionName, InputEvent newEvent, out string errorMessage, bool persist = true)
        {
            if (!TryExtractBindableEntry(newEvent, out KeybindingEntry? entry, out string? rejectReason) || entry is null)
            {
                errorMessage = rejectReason ?? "Unsupported key or mouse button.";
                return false;
            }

            return TryRebindAction(actionName, entry, out errorMessage, persist, notify: true);
        }

        /// <summary>
        /// Attempts to assign a serialized <see cref="KeybindingEntry"/> to <paramref name="actionName"/>,
        /// enforcing all reserved-key and duplicate-binding conflict rules.
        /// </summary>
        public bool TryRebindAction(
            string actionName,
            KeybindingEntry entry,
            out string errorMessage,
            bool persist = true)
        {
            return TryRebindAction(actionName, entry, out errorMessage, persist, notify: true);
        }

        private bool TryRebindAction(
            string actionName,
            KeybindingEntry entry,
            out string errorMessage,
            bool persist,
            bool notify)
        {
            RegisterDefaultActions();

            if (!RebindableActionSet.Contains(actionName))
            {
                errorMessage = $"Action '{actionName}' cannot be rebound.";
                return false;
            }

            if (!IsValidBindableEntry(entry, out string? rejectReason))
            {
                errorMessage = rejectReason ?? "Unsupported key or mouse button.";
                return false;
            }

            string glyph = FormatEntryGlyph(entry);

            if (IsReservedInput(entry, out string? reservedBy))
            {
                errorMessage = $"Key {glyph} is reserved for {reservedBy}!";
                return false;
            }

            foreach (KeyValuePair<string, KeybindingEntry> kv in _activeBindings)
            {
                if (string.Equals(kv.Key, actionName, StringComparison.Ordinal))
                {
                    if (EntriesEqual(kv.Value, entry))
                    {
                        errorMessage = string.Empty;
                        return true;
                    }
                    continue;
                }

                if (EntriesEqual(kv.Value, entry))
                {
                    string ownerName = GetActionDisplayName(kv.Key);
                    errorMessage = $"{glyph} is already in use by {ownerName}!";
                    return false;
                }
            }

            KeybindingEntry normalized = CloneEntry(entry);
            _activeBindings[actionName] = normalized;
            ApplyKeyboardMouseEventToInputMap(actionName, normalized);

            if (persist)
            {
                SaveCurrentBindings();
            }

            if (notify)
            {
                BindingsChanged?.Invoke();
            }

            errorMessage = string.Empty;
            return true;
        }

        /// <summary>
        /// Returns true if <paramref name="actionName"/>'s keyboard/mouse binding is the specified mouse button.
        /// </summary>
        public bool IsActionBoundToMouseButton(string actionName, MouseButton button)
        {
            return _activeBindings.TryGetValue(actionName, out KeybindingEntry? entry)
                && string.Equals(entry.Kind, "Mouse", StringComparison.Ordinal)
                && entry.Code == (long)button;
        }

        /// <summary>
        /// Returns true if <paramref name="actionName"/> is currently bound to any mouse button.
        /// </summary>
        public bool IsActionBoundToAnyMouseButton(string actionName)
        {
            return _activeBindings.TryGetValue(actionName, out KeybindingEntry? entry)
                && string.Equals(entry.Kind, "Mouse", StringComparison.Ordinal);
        }

        /// <summary>
        /// Returns a player-facing display name for an action (using the active hero's class skill name for skill slots).
        /// </summary>
        public string GetActionDisplayName(string actionName)
        {
            if (GameSession.Instance?.ActiveCharacter is { } ch)
            {
                IReadOnlyList<SkillNodeDefinition> classNodes = SkillTreeCatalog.GetNodesForClass(ch.ClassType);
                foreach (SkillNodeDefinition node in classNodes)
                {
                    if (string.Equals(node.ActionSlotBinding, actionName, StringComparison.Ordinal))
                    {
                        string slotPrefix = actionName switch
                        {
                            "skill_primary" => "Basic",
                            "skill_core" => "Core",
                            "skill_1" => "Slot 1",
                            "skill_2" => "Slot 2",
                            "skill_3" => "Slot 3",
                            "skill_4" => "Slot 4",
                            _ => "Skill"
                        };
                        return $"{node.DisplayName} ({slotPrefix})";
                    }
                }
            }

            if (DefaultBindings.TryGetValue(actionName, out ActionBindingSpec? spec))
            {
                return spec.DefaultDisplayName;
            }

            return actionName;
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

            if (deviceType == InputDeviceType.KeyboardMouse &&
                _activeBindings.TryGetValue(actionName, out KeybindingEntry? activeEntry))
            {
                return FormatEntryGlyph(activeEntry);
            }

            if (!DefaultBindings.TryGetValue(actionName, out ActionBindingSpec? spec))
            {
                return $"[{actionName}]";
            }

            return deviceType == InputDeviceType.Gamepad
                ? spec.GamepadGlyph
                : spec.KeyboardMouseGlyph;
        }

        /// <summary>
        /// Extracts a <see cref="KeybindingEntry"/> from a raw pressed keyboard or mouse event.
        /// </summary>
        public static bool TryExtractBindableEntry(
            InputEvent @event,
            out KeybindingEntry? entry,
            out string? rejectReason)
        {
            switch (@event)
            {
                case InputEventKey keyEv:
                {
                    Key code = keyEv.Keycode != Key.None ? keyEv.Keycode : keyEv.PhysicalKeycode;
                    var candidate = new KeybindingEntry { Kind = "Key", Code = (long)code };
                    if (!IsValidBindableEntry(candidate, out rejectReason))
                    {
                        entry = null;
                        return false;
                    }

                    entry = candidate;
                    return true;
                }
                case InputEventMouseButton mbEv:
                {
                    var candidate = new KeybindingEntry { Kind = "Mouse", Code = (long)mbEv.ButtonIndex };
                    if (!IsValidBindableEntry(candidate, out rejectReason))
                    {
                        entry = null;
                        return false;
                    }

                    entry = candidate;
                    return true;
                }
                default:
                    entry = null;
                    rejectReason = "Please press a keyboard key or mouse button.";
                    return false;
            }
        }

        /// <summary>
        /// Formats a <see cref="KeybindingEntry"/> as a concise UI glyph such as <c>"[Q]"</c>, <c>"[LMB]"</c>, or <c>"[Shift]"</c>.
        /// </summary>
        public static string FormatEntryGlyph(KeybindingEntry entry)
        {
            if (string.Equals(entry.Kind, "Mouse", StringComparison.OrdinalIgnoreCase))
            {
                MouseButton mb = (MouseButton)entry.Code;
                return mb switch
                {
                    MouseButton.Left => "[LMB]",
                    MouseButton.Right => "[RMB]",
                    MouseButton.Middle => "[MMB]",
                    MouseButton.Xbutton1 => "[MB4]",
                    MouseButton.Xbutton2 => "[MB5]",
                    MouseButton.WheelUp => "[Wheel Up]",
                    MouseButton.WheelDown => "[Wheel Down]",
                    MouseButton.WheelLeft => "[Wheel Left]",
                    MouseButton.WheelRight => "[Wheel Right]",
                    _ => $"[Mouse {(long)mb}]"
                };
            }

            Key key = (Key)entry.Code;
            return key switch
            {
                Key.Key0 => "[0]",
                Key.Key1 => "[1]",
                Key.Key2 => "[2]",
                Key.Key3 => "[3]",
                Key.Key4 => "[4]",
                Key.Key5 => "[5]",
                Key.Key6 => "[6]",
                Key.Key7 => "[7]",
                Key.Key8 => "[8]",
                Key.Key9 => "[9]",
                Key.Shift => "[Shift]",
                Key.Ctrl => "[Ctrl]",
                Key.Alt => "[Alt]",
                Key.Space => "[Space]",
                Key.Backspace => "[Bksp]",
                Key.Enter or Key.KpEnter => "[Enter]",
                Key.Capslock => "[Caps]",
                Key.Quoteleft => "[`]",
                Key.Minus => "[-]",
                Key.Equal => "[=]",
                Key.Bracketleft => "[[]",
                Key.Bracketright => "[]]",
                Key.Backslash => "[\\]",
                Key.Semicolon => "[;]",
                Key.Apostrophe => "[']",
                Key.Comma => "[,]",
                Key.Period => "[.]",
                Key.Slash => "[/]",
                >= Key.Kp0 and <= Key.Kp9 => $"[Num{(long)key - (long)Key.Kp0}]",
                _ => FormatFallbackKeyName(key)
            };
        }

        private static string FormatFallbackKeyName(Key key)
        {
            string raw = OS.GetKeycodeString(key);
            return string.IsNullOrWhiteSpace(raw) ? $"[Key {(long)key}]" : $"[{raw}]";
        }

        private static bool IsValidBindableEntry(KeybindingEntry entry, out string? rejectReason)
        {
            if (string.Equals(entry.Kind, "Mouse", StringComparison.OrdinalIgnoreCase))
            {
                MouseButton mb = (MouseButton)entry.Code;
                if (mb == MouseButton.None)
                {
                    rejectReason = "Unsupported mouse input.";
                    return false;
                }

                rejectReason = null;
                return true;
            }

            if (string.Equals(entry.Kind, "Key", StringComparison.OrdinalIgnoreCase))
            {
                Key key = (Key)entry.Code;
                if (key is Key.None or Key.Unknown or Key.Meta or Key.Capslock or Key.Numlock or Key.Scrolllock or Key.Print or Key.Pause or Key.Menu)
                {
                    rejectReason = $"Key [{key}] cannot be bound.";
                    return false;
                }

                rejectReason = null;
                return true;
            }

            rejectReason = "Unsupported keybinding type.";
            return false;
        }

        private static bool IsReservedInput(KeybindingEntry entry, out string? reservedOwner)
        {
            if (string.Equals(entry.Kind, "Mouse", StringComparison.OrdinalIgnoreCase))
            {
                MouseButton mb = (MouseButton)entry.Code;
                return ReservedMouseButtons.TryGetValue(mb, out reservedOwner);
            }

            Key key = (Key)entry.Code;
            return ReservedKeys.TryGetValue(key, out reservedOwner);
        }

        private static void ApplyKeyboardMouseEventToInputMap(string actionName, KeybindingEntry entry)
        {
            if (!InputMap.HasAction(actionName))
            {
                return;
            }

            Godot.Collections.Array<InputEvent> existing = InputMap.ActionGetEvents(actionName);
            foreach (InputEvent ev in existing)
            {
                if (ev is InputEventKey or InputEventMouseButton)
                {
                    InputMap.ActionEraseEvent(actionName, ev);
                }
            }

            InputMap.ActionAddEvent(actionName, CreateInputEvent(entry));
        }

        private static HashSet<string> BuildRebindableSet()
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (RebindableActionInfo info in RebindableActions)
            {
                set.Add(info.ActionName);
            }
            return set;
        }

        private static KeybindingEntry KeyEntry(Key key) => new() { Kind = "Key", Code = (long)key };
        private static KeybindingEntry MouseEntry(MouseButton button) => new() { Kind = "Mouse", Code = (long)button };

        private static KeybindingEntry CloneEntry(KeybindingEntry src) => new()
        {
            Kind = string.Equals(src.Kind, "Mouse", StringComparison.OrdinalIgnoreCase) ? "Mouse" : "Key",
            Code = src.Code
        };

        private static bool EntriesEqual(KeybindingEntry a, KeybindingEntry b)
        {
            return string.Equals(a.Kind, b.Kind, StringComparison.OrdinalIgnoreCase) && a.Code == b.Code;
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

        private static InputEvent CreateInputEvent(KeybindingEntry entry)
        {
            return string.Equals(entry.Kind, "Mouse", StringComparison.OrdinalIgnoreCase)
                ? CreateMouseButtonEvent((MouseButton)entry.Code)
                : CreateKeyEvent((Key)entry.Code);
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
