namespace BeyondTheWall.Core.Input
{
    /// <summary>
    /// Identifies the player's currently active input device family for seamless prompt and control hot-swapping.
    /// </summary>
    public enum InputDeviceType
    {
        /// <summary>Keyboard and mouse input.</summary>
        KeyboardMouse = 0,

        /// <summary>Gamepad or controller input (XInput, DualSense, etc.).</summary>
        Gamepad = 1,
    }
}
