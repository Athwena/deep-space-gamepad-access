using System;
using System.Collections.Generic;
using DeepSpaceGamepadAccess.Core;

namespace DeepSpaceGamepadAccess.Tests
{
    class Program
    {
        static int Main(string[] args)
        {
            Console.WriteLine("=================================================================");
            Console.WriteLine("    深空手柄通 (DeepSpaceGamepadAccess) Phase 1 核心算法单元测试");
            Console.WriteLine("=================================================================\n");

            bool allPassed = true;

            allPassed &= TestCursorPhysicsDeadzoneAndClamping();
            allPassed &= TestCursorPhysicsMagneticAssistance();
            allPassed &= TestDragLatchTapToLatchFlow();
            allPassed &= TestDragLatchSafetyRelease();
            allPassed &= TestGridNavigationConeAndDistance();
            allPassed &= TestControlProfileKeymarkStyles();
            allPassed &= TestDisconnectResetAndEdgeClearing();
            allPassed &= TestHoldToDragSafetyRelease();
            allPassed &= TestFailedGrabRollbackPreventsStuckOrangeState();
            allPassed &= TestPromptContextResolution();
            allPassed &= TestKeybindConflictDetector();
            allPassed &= TestControllerProfileNormalizer();
            allPassed &= TestMultiSlotIsolationAndSelection();

            Console.WriteLine("\n=================================================================");
            if (allPassed)
            {
                Console.WriteLine("✔ 恭喜！全部 Phase 1 核心状态机与算法单元测试 100% 通过！");
                Console.WriteLine("=================================================================");
                return 0;
            }
            else
            {
                Console.WriteLine("❌ 存在失败的单元测试！");
                Console.WriteLine("=================================================================");
                return 1;
            }
        }

        static bool TestCursorPhysicsDeadzoneAndClamping()
        {
            Console.WriteLine("▶ [Test 1] 游标物理引擎：死区滤波与屏幕边界钳制测试");
            var engine = new CursorPhysicsEngine(960f, 540f)
            {
                ScreenWidth = 1920f,
                ScreenHeight = 1080f,
                Deadzone = 0.20f,
                BaseSpeed = 1000f
            };

            // 1. 死区内微小推杆：位置应保持不变
            engine.Update(new Vector2D(0.10f, 0.10f), false, false, 0.016f);
            if (Math.Abs(engine.Position.X - 960f) > 1e-4f || Math.Abs(engine.Position.Y - 540f) > 1e-4f)
            {
                Console.WriteLine($"  [FAILED] 死区内发生漂移: {engine.Position.X}, {engine.Position.Y}");
                return false;
            }

            // 2. 超出死区正常移动
            engine.Update(new Vector2D(1.0f, 0f), false, false, 0.1f);
            if (engine.Position.X <= 960f)
            {
                Console.WriteLine($"  [FAILED] 正常推杆未前进: {engine.Position.X}");
                return false;
            }

            // 3. 极速冲出边界：必须被钳制在 1920x1080 内
            engine.Update(new Vector2D(1.0f, 0f), false, true, 10.0f);
            if (engine.Position.X > 1920f || engine.Position.X < 0f)
            {
                Console.WriteLine($"  [FAILED] 边界钳制失效: X = {engine.Position.X}");
                return false;
            }

            Console.WriteLine("  [OK] 死区滤波与边界钳制测试通过");
            return true;
        }

        static bool TestCursorPhysicsMagneticAssistance()
        {
            Console.WriteLine("▶ [Test 2] 游标物理引擎：智能磁吸与阻尼测试");
            var engine = new CursorPhysicsEngine(100f, 100f)
            {
                BaseSpeed = 500f,
                SnapStrength = 0.8f
            };

            var target = new SnapTarget("btn1", new Vector2D(110f, 100f), radius: 30f);
            var targets = new List<SnapTarget> { target };

            // 光标在目标边缘，向右移动时应被减速并施加向心拉力
            engine.Update(new Vector2D(1.0f, 0f), false, false, 0.05f, targets);

            if (engine.Position.X < 100f)
            {
                Console.WriteLine($"  [FAILED] 磁吸后坐标异常: {engine.Position.X}");
                return false;
            }

            Console.WriteLine("  [OK] 智能磁吸与阻尼测试通过");
            return true;
        }

        static bool TestDragLatchTapToLatchFlow()
        {
            Console.WriteLine("▶ [Test 3] 点按抓取状态机：正常抓取、旋转、放置闭环测试");
            var sm = new DragLatchStateMachine { Mode = DragMode.TapToLatch };

            bool started = false, ended = false, rotated = false;
            sm.StartDragAction = () => started = true;
            sm.EndDragAction = () => ended = true;
            sm.RotateCWAction = () => rotated = true;

            // 1. 悬停物品
            sm.SetHoveringItem(true);
            if (sm.CurrentState != DragState.HoveringItem)
            {
                Console.WriteLine($"  [FAILED] 悬停状态转移失败: {sm.CurrentState}");
                return false;
            }

            // 2. 单按 A 键：进入 LatchedDragging 锁存状态
            sm.HandleButtonA_Down();
            sm.HandleButtonA_Up();
            if (sm.CurrentState != DragState.LatchedDragging || !started)
            {
                Console.WriteLine($"  [FAILED] 点按抓取锁存失败: state={sm.CurrentState}, started={started}");
                return false;
            }

            // 3. 拖拽中按 X 旋转
            sm.HandleButtonX_Down();
            if (!rotated)
            {
                Console.WriteLine($"  [FAILED] 拖拽中旋转指令未触发");
                return false;
            }

            // 4. 单按 A 键放下
            sm.HandleButtonA_Down();
            sm.HandleButtonA_Up();
            if (sm.CurrentState != DragState.HoveringItem || !ended)
            {
                Console.WriteLine($"  [FAILED] 点按放置失败: state={sm.CurrentState}, ended={ended}");
                return false;
            }

            Console.WriteLine("  [OK] 点按抓取锁存与放置全流程测试通过");
            return true;
        }

        static bool TestDragLatchSafetyRelease()
        {
            Console.WriteLine("▶ [Test 4] 状态机自愈机制：场景切换/弹窗阻塞防粘连自愈测试");
            var sm = new DragLatchStateMachine { Mode = DragMode.TapToLatch };
            bool cancelled = false;
            sm.CancelDragAction = () => cancelled = true;

            sm.SetHoveringItem(true);
            sm.HandleButtonA_Down(); // 锁存抓取中
            if (sm.CurrentState != DragState.LatchedDragging) return false;

            // 模拟突然打开暂停菜单或切换场景：触发 ForceSafetyRelease
            sm.ForceSafetyRelease();

            if (sm.CurrentState != DragState.Idle || !cancelled)
            {
                Console.WriteLine($"  [FAILED] 自愈释放失败: state={sm.CurrentState}, cancelled={cancelled}");
                return false;
            }

            Console.WriteLine("  [OK] 状态机自愈防粘连测试通过");
            return true;
        }

        static bool TestGridNavigationConeAndDistance()
        {
            Console.WriteLine("▶ [Test 5] 十字键网格求解器：方向锥角与距离加权最近邻测试");
            var currentPos = new Vector2D(100f, 100f);

            var nodes = new List<NavNode>
            {
                new NavNode("right_straight", 150f, 100f), // 正右方，距离 50
                new NavNode("right_diagonal", 130f, 130f), // 右上方 45度，距离 42
                new NavNode("left_node", 50f, 100f),       // 正左方
                new NavNode("down_node", 100f, 50f)        // 正下方
            };

            // 按向右步进：应当优选正右方节点（虽然对角线距离略短，但正向加权更优）
            var nextRight = GridNavigationSolver.FindNext(currentPos, NavigationDirection.Right, nodes, angleWeight: 2.0f);
            if (nextRight == null || nextRight.Value.Id != "right_straight")
            {
                Console.WriteLine($"  [FAILED] 向右步进节点错误: {nextRight?.Id}");
                return false;
            }

            // 按向上步进：右上方 45 度节点应被选中
            var nextUp = GridNavigationSolver.FindNext(currentPos, NavigationDirection.Up, nodes);
            if (nextUp == null || nextUp.Value.Id != "right_diagonal")
            {
                Console.WriteLine($"  [FAILED] 向上步进节点错误: {nextUp?.Id}");
                return false;
            }

            Console.WriteLine("  [OK] 十字键锥角与距离最近邻测试通过");
            return true;
        }

        static bool TestControlProfileKeymarkStyles()
        {
            Console.WriteLine("▶ [Test 6] 键位映射器：多主机键标与单手/切换式无障碍测试");
            var mapper = new ControlProfileMapper();

            mapper.ActiveKeymarkStyle = KeymarkStyle.Xbox;
            if (mapper.GetButtonPrompt(GamepadButton.A) != "A" ||
                mapper.GetConfirmPrompt() != "A" ||
                mapper.GetCancelPrompt() != "B")
            {
                Console.WriteLine($"  [FAILED] Xbox 键标错误: {mapper.GetButtonPrompt(GamepadButton.A)}");
                return false;
            }

            mapper.ActiveKeymarkStyle = KeymarkStyle.PlayStation;
            if (mapper.GetButtonPrompt(GamepadButton.A) != "X" ||
                mapper.GetButtonPrompt(GamepadButton.B) != "O" ||
                !ControlProfileMapper.IsPlayStationStyle(mapper.ActiveKeymarkStyle) ||
                mapper.GetConfirmPrompt() != "X" ||
                mapper.GetCancelPrompt() != "O")
            {
                Console.WriteLine($"  [FAILED] PS 标准键标错误: confirm={mapper.GetConfirmPrompt()}, cancel={mapper.GetCancelPrompt()}");
                return false;
            }

            mapper.ActiveKeymarkStyle = KeymarkStyle.PlayStationCircleConfirm;
            if (mapper.GetButtonPrompt(GamepadButton.A) != "X" ||
                mapper.GetButtonPrompt(GamepadButton.B) != "O" ||
                !ControlProfileMapper.IsPlayStationStyle(mapper.ActiveKeymarkStyle) ||
                mapper.GetConfirmPrompt() != "O" ||
                mapper.GetCancelPrompt() != "X")
            {
                Console.WriteLine($"  [FAILED] PS 日系(O确认/X取消)键标错误: confirm={mapper.GetConfirmPrompt()}, cancel={mapper.GetCancelPrompt()}");
                return false;
            }

            mapper.ActiveKeymarkStyle = KeymarkStyle.NintendoSwitch;
            if (mapper.GetButtonPrompt(GamepadButton.A) != "B" ||
                mapper.GetConfirmPrompt() != "A" ||
                mapper.GetCancelPrompt() != "B") // Switch 物理下键为 B、右键为 A (确认)
            {
                Console.WriteLine($"  [FAILED] Switch 键标错误: btnA={mapper.GetButtonPrompt(GamepadButton.A)}, confirm={mapper.GetConfirmPrompt()}");
                return false;
            }

            if (Enum.GetValues(typeof(DetectedControllerBrand)).Length < 4)
            {
                Console.WriteLine("  [FAILED] 手柄品牌识别枚举数量异常");
                return false;
            }

            Console.WriteLine("  [OK] 键位映射器与键标风格测试通过");
            return true;
        }

        static bool TestDisconnectResetAndEdgeClearing()
        {
            Console.WriteLine("▶ [Test 7] 开关式轮盘与断连态：LS 松手保留、其余按键取消及断连清零测试");
            var state = new GamepadState();

            // 1. 按下 LS 边沿
            state.Update(GamepadButton.LS, Vector2D.Zero, Vector2D.Zero, 0f, 0f);
            if (!state.WasPressed(GamepadButton.LS))
            {
                Console.WriteLine("  [FAILED] LS 按下边沿未捕获");
                return false;
            }

            // 2. 立即松开 LS，检查其余按键屏蔽掩码不应触发取消
            state.Update(GamepadButton.None, new Vector2D(0f, 1f), Vector2D.Zero, 0f, 0f);
            if (!state.WasReleased(GamepadButton.LS) || (state.ButtonsPressed & ~GamepadButton.LS) != GamepadButton.None)
            {
                Console.WriteLine("  [FAILED] LS 松手状态异常");
                return false;
            }

            // 3. 按下非左摇杆键（如 B / LB / X），cancelMask 必须非空
            state.Update(GamepadButton.X, Vector2D.Zero, Vector2D.Zero, 0f, 0f);
            if ((state.ButtonsPressed & ~GamepadButton.LS) == GamepadButton.None)
            {
                Console.WriteLine("  [FAILED] 其余按键取消掩码未触发");
                return false;
            }

            // 4. 断连 Reset 后所有状态必须严格归零
            state.Reset();
            if (state.ButtonsHeld != GamepadButton.None || state.ButtonsPressed != GamepadButton.None ||
                state.LeftStick.Magnitude > 1e-5f || state.RightStick.Magnitude > 1e-5f)
            {
                Console.WriteLine("  [FAILED] 断连 Reset 状态未归零");
                return false;
            }

            Console.WriteLine("  [OK] 开关式轮盘与断连清零状态测试通过");
            return true;
        }

        static bool TestHoldToDragSafetyRelease()
        {
            Console.WriteLine("▶ [Test 8] 长按拖拽模式断连自愈释放测试");
            var sm = new DragLatchStateMachine { Mode = DragMode.HoldToDrag };
            bool cancelled = false;
            sm.CancelDragAction = () => cancelled = true;

            sm.SetHoveringItem(true);
            sm.HandleButtonA_Down();
            if (!sm.IsDragging)
            {
                Console.WriteLine("  [FAILED] HoldToDrag 未进入拖拽态");
                return false;
            }

            sm.ForceSafetyRelease();
            if (sm.IsDragging || sm.CurrentState != DragState.Idle || !cancelled)
            {
                Console.WriteLine($"  [FAILED] 断连强制释放异常: state={sm.CurrentState}, cancelled={cancelled}");
                return false;
            }

            Console.WriteLine("  [OK] 长按拖拽断连自愈释放测试通过");
            return true;
        }

        static bool TestFailedGrabRollbackPreventsStuckOrangeState()
        {
            Console.WriteLine("▶ [Test 9] 起抓失败自动回滚：严防假橙色光标锁死状态测试");
            var sm = new DragLatchStateMachine { Mode = DragMode.TapToLatch };
            sm.StartDragAction = () =>
            {
                // 模拟目标物品实际不可抓（例如未购买的展示物品），回滚状态机
                sm.ForceSafetyRelease();
            };

            sm.SetHoveringItem(true);
            sm.HandleButtonA_Down();
            if (sm.IsDragging || sm.CurrentState != DragState.Idle)
            {
                Console.WriteLine($"  [FAILED] 起抓失败未立即回滚至 Idle: state={sm.CurrentState}");
                return false;
            }

            Console.WriteLine("  [OK] 起抓失败回滚防假锁测试通过");
            return true;
        }

        static bool TestPromptContextResolution()
        {
            Console.WriteLine("▶ [Test 10] 全场景情景解析器优先级与防误触边界测试");

            // 1. 系统选项优先级高于店面与抓取
            var optCtx = PromptContextResolver.Resolve(new PromptContextSnapshot
            {
                IsInGameWindow = true,
                IsOptionsOpen = true,
                DragState = DragState.HoveringItem
            });
            if (optCtx != PromptContext.OptionsMenu)
            {
                Console.WriteLine($"  [FAILED] 选项开启时期望 OptionsMenu, 实际={optCtx}");
                return false;
            }

            // 2. 确认窗或 ESC 菜单打开时，必须盖过背景议价平板
            var confirmOverTablet = PromptContextResolver.Resolve(new PromptContextSnapshot
            {
                IsInGameWindow = true,
                IsNegotiationTabletOpen = true,
                IsPriorityConfirmOrEscapeOpen = true
            });
            if (confirmOverTablet != PromptContext.MenuOrModal)
            {
                Console.WriteLine($"  [FAILED] 确认弹窗盖过平板失败, 实际={confirmOverTablet}");
                return false;
            }

            // 3. 正在手持拖拽物体时应显示拖拽按键引导（高于背景平板）
            var dragOverTablet = PromptContextResolver.Resolve(new PromptContextSnapshot
            {
                IsInGameWindow = true,
                IsNegotiationTabletOpen = true,
                DragState = DragState.LatchedDragging
            });
            if (dragOverTablet != PromptContext.SingleDragging)
            {
                Console.WriteLine($"  [FAILED] 拖拽物品优先级应高于平板, 实际={dragOverTablet}");
                return false;
            }

            // 4. 放大镜、议价平板、对话选项、框选就绪、店内空闲各自独立映射
            if (PromptContextResolver.Resolve(new PromptContextSnapshot { IsInGameWindow = true, IsMagnifyingMode = true }) != PromptContext.MagnifierMode ||
                PromptContextResolver.Resolve(new PromptContextSnapshot { IsInGameWindow = true, IsNegotiationTabletOpen = true }) != PromptContext.NegotiationTablet ||
                PromptContextResolver.Resolve(new PromptContextSnapshot { IsInGameWindow = true, IsDialogueChoice = true }) != PromptContext.DialogueChoice ||
                PromptContextResolver.Resolve(new PromptContextSnapshot { IsInGameWindow = true, BatchSelectCount = 3 }) != PromptContext.BoxSelectionReady ||
                PromptContextResolver.Resolve(new PromptContextSnapshot { IsInGameWindow = true }) != PromptContext.ShopFloor)
            {
                Console.WriteLine("  [FAILED] 场景细分解析结果不符预期");
                return false;
            }

            Console.WriteLine("  [OK] 全场景情景解析器优先级与映射测试通过");
            return true;
        }

        static bool TestKeybindConflictDetector()
        {
            Console.WriteLine("▶ [Test 11] 改键同场景冲突检测与游标速度平滑测试");

            // 1. 同一场景内绑定碰撞应准确报出
            var entries = new List<KeybindEntry>
            {
                new KeybindEntry("ActionGrabPlace", "抓取", "Grab", 330, KeybindScope.Global),
                new KeybindEntry("ActionFlip", "翻转", "Flip", 330, KeybindScope.ShopFloor),
                new KeybindEntry("ActionRadialWheel", "轮盘", "Wheel", 338, KeybindScope.ShopFloor),
                new KeybindEntry("ActionTogglePromptBar", "显隐", "ToggleBar", 336, KeybindScope.Global)
            };
            var conflicts = KeybindConflictDetector.Detect(entries);
            if (conflicts.Count != 1 || conflicts[0].SharedKeyCodeInt != 330)
            {
                Console.WriteLine($"  [FAILED] 冲突数量或键值异常: count={conflicts.Count}");
                return false;
            }

            // 2. LS(338) 与 View(336) 默认隔离，且不同独占子情景按键不误报
            var disjoint = new List<KeybindEntry>
            {
                new KeybindEntry("ActionRadialWheel", "轮盘", "Wheel", 338, KeybindScope.ShopFloor),
                new KeybindEntry("ActionTogglePromptBar", "显隐", "ToggleBar", 336, KeybindScope.Global),
                new KeybindEntry("DragOnly", "拖拽", "Drag", 339, KeybindScope.ItemDragging),
                new KeybindEntry("ShopOnly", "店铺", "Shop", 339, KeybindScope.ShopFloor)
            };
            var noConflict = KeybindConflictDetector.Detect(disjoint);
            if (noConflict.Count != 0)
            {
                Console.WriteLine($"  [FAILED] 不应冲突的组合误报冲突: count={noConflict.Count}");
                return false;
            }

            // 3. 指数速度平滑：从静止推杆后平滑收敛，松手后在死区内迅速平稳减速归零
            var smoothEngine = new CursorPhysicsEngine(500f, 500f) { VelocitySmoothing = 28f, BaseSpeed = 800f, Deadzone = 0.16f };
            smoothEngine.Update(new Vector2D(0.5f, 0f), false, false, 0.016f);
            float step1 = smoothEngine.Delta.X;
            smoothEngine.Update(new Vector2D(0.5f, 0f), false, false, 0.016f);
            float step2 = smoothEngine.Delta.X;
            if (step2 <= step1 || step1 <= 0f)
            {
                Console.WriteLine($"  [FAILED] 速度平滑收敛递增异常: step1={step1}, step2={step2}");
                return false;
            }

            Console.WriteLine("  [OK] 改键冲突检测与游标速度平滑测试通过");
            return true;
        }

        static bool TestControllerProfileNormalizer()
        {
            Console.WriteLine("▶ [Test 12] 多品牌手柄识别、DirectInput 位序规范化与轴静息校准测试");

            // 1. 硬件名称与 Steam Input 类型识别
            if (ControllerProfileNormalizer.ClassifyBrandFromName("Wireless Controller") != DetectedControllerBrand.PlayStation ||
                ControllerProfileNormalizer.ClassifyBrandFromName("DualSense Wireless Controller") != DetectedControllerBrand.PlayStation ||
                ControllerProfileNormalizer.ClassifyBrandFromName("Nintendo Switch Pro Controller") != DetectedControllerBrand.NintendoSwitch ||
                ControllerProfileNormalizer.ClassifyBrandFromName("Controller (Xbox One For Windows)") != DetectedControllerBrand.Xbox ||
                ControllerProfileNormalizer.ClassifyBrandFromSteamInputType(13) != DetectedControllerBrand.PlayStation ||
                ControllerProfileNormalizer.ClassifyBrandFromSteamInputType(10) != DetectedControllerBrand.NintendoSwitch ||
                ControllerProfileNormalizer.ClassifyBrandFromSteamInputType(14) != DetectedControllerBrand.Xbox)
            {
                Console.WriteLine("  [FAILED] 品牌识别结果异常");
                return false;
            }

            // 2. Steam 虚拟 Xbox 手柄严禁被误判为 Sony/Switch DirectInput 双重映射
            if (ControllerProfileNormalizer.ResolveRawLayout("Controller (Xbox 360 For Windows)") != RawDirectInputLayout.StandardXbox ||
                ControllerProfileNormalizer.ResolveRawLayout("Wireless Controller") != RawDirectInputLayout.SonyDirectInput ||
                ControllerProfileNormalizer.ResolveRawLayout("Pro Controller") != RawDirectInputLayout.NintendoDirectInput)
            {
                Console.WriteLine("  [FAILED] DirectInput 布局解析异常");
                return false;
            }

            // 3. Sony DirectInput 按键位序标准化 (Bit1=×->A, Bit2=○->B, Bit0=□->X, Bit13=触控板->View, Bit6/7=L2/R2)
            uint sonyMask = (1u << 1) | (1u << 13) | (1u << 7);
            ControllerProfileNormalizer.MapRawJoystickButtons(RawDirectInputLayout.SonyDirectInput, sonyMask, out var sBtns, out bool sLt, out bool sRt);
            if ((sBtns & GamepadButton.A) == 0 || (sBtns & GamepadButton.View) == 0 || (sBtns & GamepadButton.RT) == 0 || sLt || !sRt)
            {
                Console.WriteLine($"  [FAILED] Sony 按键重映射错误: btns={sBtns}, sLt={sLt}, sRt={sRt}");
                return false;
            }

            // 4. Nintendo Switch DirectInput 映射 (Bit4=L, Bit6=ZL->LT, Bit8=- ->View, Bit9=+ ->Menu)
            uint nsMask = (1u << 1) | (1u << 6) | (1u << 9);
            ControllerProfileNormalizer.MapRawJoystickButtons(RawDirectInputLayout.NintendoDirectInput, nsMask, out var nBtns, out bool nLt, out bool nRt);
            if ((nBtns & GamepadButton.B) == 0 || (nBtns & GamepadButton.LT) == 0 || (nBtns & GamepadButton.Menu) == 0 || !nLt || nRt)
            {
                Console.WriteLine($"  [FAILED] Switch 按键映射错误: btns={nBtns}, nLt={nLt}, nRt={nRt}");
                return false;
            }

            // 5. AxisBaselineGuard: 静息卡在 -1.0 的轴在归中前必须持续屏蔽
            var guard = new AxisBaselineGuard();
            if (Math.Abs(guard.Filter(-1.0f)) > 1e-4f || Math.Abs(guard.Filter(-0.85f)) > 1e-4f)
            {
                Console.WriteLine("  [FAILED] 轴静息偏置未被屏蔽");
                return false;
            }
            if (Math.Abs(guard.Filter(0.05f) - 0.05f) > 1e-4f || Math.Abs(guard.Filter(-0.90f) - (-0.90f)) > 1e-4f)
            {
                Console.WriteLine("  [FAILED] 轴归中解锁后未正常输出");
                return false;
            }

            Console.WriteLine("  [OK] 多品牌手柄识别、DirectInput 位序规范化与轴静息校准测试通过");
            return true;
        }

        static bool TestMultiSlotIsolationAndSelection()
        {
            Console.WriteLine("▶ [Test 13] 多槽位手柄隔离：空槽/虚拟外设跳过与活跃槽位独立解码测试");

            // 1. 0 号槽为空，1 号槽为 PS Wireless Controller：必须跳过 0 号空槽选中 1 号槽
            string?[] psInSlot1 = new[] { "", "Wireless Controller" };
            int s1 = ControllerProfileNormalizer.SelectPreferredJoystickSlot(psInSlot1, -1, -1);
            if (s1 != 1 || ControllerProfileNormalizer.ResolveRawLayout(psInSlot1[s1]) != RawDirectInputLayout.SonyDirectInput)
            {
                Console.WriteLine($"  [FAILED] 空槽后 PS 槽位选择错误: s1={s1}");
                return false;
            }

            // 2. 0 号槽为非手柄虚拟 HID ("vJoy Device")，1 号槽为 Xbox 360 手柄：必须优先选中 1 号已知手柄槽
            string?[] vjoyPlusXbox = new[] { "vJoy Device", "Controller (XBOX 360 For Windows)" };
            int s2 = ControllerProfileNormalizer.SelectPreferredJoystickSlot(vjoyPlusXbox, 0, -1);
            if (s2 != 1 || !ControllerProfileNormalizer.IsLikelyGamepadName("8BitDo Ultimate Wireless") || ControllerProfileNormalizer.IsLikelyGamepadName("vJoy Device"))
            {
                Console.WriteLine($"  [FAILED] 已知手柄槽位优先级错误: s2={s2}");
                return false;
            }

            // 3. 0 号 Xbox + 1 号 DualSense 共存时，哪支产生 activeInputSlot 就立即切换到哪支且各自按对应 Layout 解码
            string?[] coexist = new[] { "Controller (Xbox One For Windows)", "DualSense Wireless Controller" };
            int activePs = ControllerProfileNormalizer.SelectPreferredJoystickSlot(coexist, 0, 1);
            if (activePs != 1 || ControllerProfileNormalizer.ResolveRawLayout(coexist[activePs]) != RawDirectInputLayout.SonyDirectInput)
            {
                Console.WriteLine($"  [FAILED] 双手柄活跃抢占异常: activePs={activePs}");
                return false;
            }

            Console.WriteLine("  [OK] 多槽位手柄隔离与活跃槽位独立解码测试通过");
            return true;
        }
    }
}
