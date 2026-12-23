using System;
using System.Collections.Generic;

namespace DeepSpaceGamepadAccess.Core
{
    public enum ControlProfile
    {
        Standard,
        LeftHandSingle,
        RightHandSingle
    }

    public enum DetectedControllerBrand
    {
        Unknown = 0,
        Xbox = 1,
        PlayStation = 2,
        NintendoSwitch = 3
    }

    public enum KeymarkStyle
    {
        Xbox = 0,
        PlayStation = 1,              // PlayStation 标准布局 (×确认 / ○取消)
        NintendoSwitch = 2,           // Switch 掌机布局 (A确认 / B取消)
        PlayStationCircleConfirm = 3  // PlayStation 经典日系 (○确认 / ×取消)
    }

    public class ControlProfileMapper
    {
        public static bool IsPlayStationStyle(KeymarkStyle style)
        {
            return style == KeymarkStyle.PlayStation || style == KeymarkStyle.PlayStationCircleConfirm;
        }
        public ControlProfile ActiveProfile { get; set; } = ControlProfile.Standard;
        public KeymarkStyle ActiveKeymarkStyle { get; set; } = KeymarkStyle.Xbox;

        public bool TogglePrecisionMode { get; set; } = false; // If true, LT is a toggle instead of hold
        public bool ToggleBoxSelectMode { get; set; } = false; // If true, RT is a toggle instead of hold

        private bool _precisionToggled = false;
        private bool _boxSelectToggled = false;

        public void ResetToggles()
        {
            _precisionToggled = false;
            _boxSelectToggled = false;
        }

        public bool IsPrecisionActive(GamepadState state)
        {
            if (TogglePrecisionMode)
            {
                if (state.WasPressed(GamepadButton.LT))
                {
                    _precisionToggled = !_precisionToggled;
                }
                return _precisionToggled;
            }
            return state.IsHeld(GamepadButton.LT) || state.LeftTrigger > 0.3f;
        }

        public bool IsBoostActive(GamepadState state)
        {
            if (ToggleBoxSelectMode)
            {
                if (state.WasPressed(GamepadButton.RT))
                {
                    _boxSelectToggled = !_boxSelectToggled;
                }
                return _boxSelectToggled;
            }
            return state.IsHeld(GamepadButton.RT) || state.RightTrigger > 0.3f;
        }

        public string GetButtonPrompt(GamepadButton button)
        {
            if (IsPlayStationStyle(ActiveKeymarkStyle))
            {
                return button switch
                {
                    GamepadButton.A => "X",
                    GamepadButton.B => "O",
                    GamepadButton.X => "Square",
                    GamepadButton.Y => "Triangle",
                    GamepadButton.LB => "L1",
                    GamepadButton.RB => "R1",
                    GamepadButton.LT => "L2",
                    GamepadButton.RT => "R2",
                    GamepadButton.View => "Share",
                    GamepadButton.Menu => "Options",
                    GamepadButton.LS => "L3",
                    GamepadButton.RS => "R3",
                    _ => button.ToString()
                };
            }

            if (ActiveKeymarkStyle == KeymarkStyle.NintendoSwitch)
            {
                return button switch
                {
                    GamepadButton.A => "B", // Nintendo layout physical bottom
                    GamepadButton.B => "A",
                    GamepadButton.X => "Y",
                    GamepadButton.Y => "X",
                    GamepadButton.LB => "L",
                    GamepadButton.RB => "R",
                    GamepadButton.LT => "ZL",
                    GamepadButton.RT => "ZR",
                    GamepadButton.View => "-",
                    GamepadButton.Menu => "+",
                    _ => button.ToString()
                };
            }

            return button.ToString();
        }

        public string GetConfirmPrompt()
        {
            return ActiveKeymarkStyle switch
            {
                KeymarkStyle.PlayStation => "X",
                KeymarkStyle.PlayStationCircleConfirm => "O",
                KeymarkStyle.NintendoSwitch => "A",
                _ => "A"
            };
        }

        public string GetCancelPrompt()
        {
            return ActiveKeymarkStyle switch
            {
                KeymarkStyle.PlayStation => "O",
                KeymarkStyle.PlayStationCircleConfirm => "X",
                KeymarkStyle.NintendoSwitch => "B",
                _ => "B"
            };
        }
    }
}
