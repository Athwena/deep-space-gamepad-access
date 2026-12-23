using DeepSpaceGamepadAccess.Core;

namespace DeepSpaceGamepadAccess.Input
{
    public interface IGamepadHardwareSource
    {
        bool IsConnected { get; }
        string DeviceName { get; }

        void Poll(out GamepadButton heldButtons, out Vector2D leftStick, out Vector2D rightStick, out float lt, out float rt);
    }
}
