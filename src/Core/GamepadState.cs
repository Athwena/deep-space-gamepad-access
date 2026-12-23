using System;
using System.Collections.Generic;

namespace DeepSpaceGamepadAccess.Core
{
    [Flags]
    public enum GamepadButton
    {
        None = 0,
        A = 1 << 0,
        B = 1 << 1,
        X = 1 << 2,
        Y = 1 << 3,
        LB = 1 << 4,
        RB = 1 << 5,
        LT = 1 << 6,
        RT = 1 << 7,
        LS = 1 << 8,     // Left stick click (L3)
        RS = 1 << 9,     // Right stick click (R3)
        View = 1 << 10,  // Select / Back
        Menu = 1 << 11,  // Start
        DPadUp = 1 << 12,
        DPadDown = 1 << 13,
        DPadLeft = 1 << 14,
        DPadRight = 1 << 15
    }

    public struct Vector2D
    {
        public float X;
        public float Y;

        public Vector2D(float x, float y)
        {
            X = x;
            Y = y;
        }

        public static Vector2D Zero => new Vector2D(0f, 0f);

        public float SqrMagnitude => X * X + Y * Y;
        public float Magnitude => (float)Math.Sqrt(X * X + Y * Y);

        public Vector2D Normalized
        {
            get
            {
                float mag = Magnitude;
                if (mag > 1e-5f) return new Vector2D(X / mag, Y / mag);
                return Zero;
            }
        }

        public static Vector2D operator +(Vector2D a, Vector2D b) => new Vector2D(a.X + b.X, a.Y + b.Y);
        public static Vector2D operator -(Vector2D a, Vector2D b) => new Vector2D(a.X - b.X, a.Y - b.Y);
        public static Vector2D operator *(Vector2D a, float d) => new Vector2D(a.X * d, a.Y * d);
        public static Vector2D operator /(Vector2D a, float d) => new Vector2D(a.X / d, a.Y / d);

        public static float Distance(Vector2D a, Vector2D b) => (a - b).Magnitude;
        public static float Dot(Vector2D a, Vector2D b) => a.X * b.X + a.Y * b.Y;
    }

    public class GamepadState
    {
        public Vector2D LeftStick { get; set; }
        public Vector2D RightStick { get; set; }
        public float LeftTrigger { get; set; }
        public float RightTrigger { get; set; }

        public GamepadButton ButtonsHeld { get; set; }
        public GamepadButton ButtonsPressed { get; set; }
        public GamepadButton ButtonsReleased { get; set; }

        public bool IsHeld(GamepadButton button) => (ButtonsHeld & button) != 0;
        public bool WasPressed(GamepadButton button) => (ButtonsPressed & button) != 0;
        public bool WasReleased(GamepadButton button) => (ButtonsReleased & button) != 0;

        public void Update(GamepadButton currentHeld, Vector2D leftStick, Vector2D rightStick, float lt, float rt)
        {
            ButtonsPressed = currentHeld & ~ButtonsHeld;
            ButtonsReleased = ButtonsHeld & ~currentHeld;
            ButtonsHeld = currentHeld;

            LeftStick = leftStick;
            RightStick = rightStick;
            LeftTrigger = lt;
            RightTrigger = rt;
        }

        public void Reset()
        {
            LeftStick = Vector2D.Zero;
            RightStick = Vector2D.Zero;
            LeftTrigger = 0f;
            RightTrigger = 0f;
            ButtonsHeld = GamepadButton.None;
            ButtonsPressed = GamepadButton.None;
            ButtonsReleased = GamepadButton.None;
        }
    }
}
