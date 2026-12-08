using System;

using FluentAssertions;

using Xunit;

using ZeroPsp.Core;
using ZeroPsp.Sys;

namespace DebugConsole.Tests
{
    public sealed class DebugConsoleEngineTests
    {
        #region Public Methods

        [Fact]
        public void CommandText_ParsingAndFormatting_HandlesValidAndInvalidInputs()
        {
            CommandText.EqualsIgnoreCase("Overlay", "overlay").Should().BeTrue();
            CommandText.EqualsIgnoreCase("overlay", "overla").Should().BeFalse();
            CommandText.EqualsIgnoreCase("bg", "bp").Should().BeFalse();

            CommandText.Trim("  hello world \t ").ToString().Should().Be("hello world");
            CommandText.Trim("   \t ").IsEmpty.Should().BeTrue();

            ReadOnlySpan<char> remaining = "  speed   -2.50  extra ";
            CommandText.ReadNextToken(ref remaining).ToString().Should().Be("speed");
            CommandText.ReadNextToken(ref remaining).ToString().Should().Be("-2.50");
            CommandText.ReadNextToken(ref remaining).ToString().Should().Be("extra");
            CommandText.ReadNextToken(ref remaining).IsEmpty.Should().BeTrue();

            CommandText.TryParseFloat("1.25", out float f1).Should().BeTrue();
            f1.Should().Be(1.25f);
            CommandText.TryParseFloat("-3.5", out float f2).Should().BeTrue();
            f2.Should().Be(-3.5f);
            CommandText.TryParseFloat("+0.5", out float f3).Should().BeTrue();
            f3.Should().Be(0.5f);
            CommandText.TryParseFloat(".25", out float f4).Should().BeTrue();
            f4.Should().Be(0.25f);
            CommandText.TryParseFloat("1.2.3", out _).Should().BeFalse();
            CommandText.TryParseFloat("abc", out _).Should().BeFalse();
            CommandText.TryParseFloat("-", out _).Should().BeFalse();
            CommandText.TryParseFloat("", out _).Should().BeFalse();

            CommandText.TryParseHexRgb("#123456", out uint c1).Should().BeTrue();
            c1.Should().Be(0xFF563412u);
            CommandText.TryParseHexRgb("0xAbCdEf", out uint c2).Should().BeTrue();
            c2.Should().Be(0xFFEFCDABu);
            CommandText.TryParseHexRgb("#12345", out _).Should().BeFalse();
            CommandText.TryParseHexRgb("#12345G", out _).Should().BeFalse();

            Span<char> buf = stackalloc char[64];
            int pos = 0;
            CommandText.AppendInt32(buf, ref pos, int.MinValue);
            CommandText.AppendChar(buf, ref pos, '|');
            CommandText.AppendFloatFixed(buf, ref pos, -12.346f, decimals: 2);
            CommandText.AppendChar(buf, ref pos, '|');
            CommandText.AppendRgbHex(buf, ref pos, 0xFF563412u);
            buf.Slice(0, pos).ToString().Should().Be("-2147483648|-12.35|#123456");
        }

        [Fact]
        public void ConsoleLog_RingBufferWrappingAndScroll_PreservesNewestLinesAndBounds()
        {
            ConsoleLog log = new(capacity: 3);

            log.AppendLine("first", ConsoleLogKind.Info);
            log.AppendLine("second", ConsoleLogKind.Command);
            log.AppendLine("third", ConsoleLogKind.Success);
            log.AppendLine("fourth", ConsoleLogKind.Error);

            log.Count.Should().Be(3);
            log.GetLine(0, out ConsoleLogKind k0).ToString().Should().Be("second");
            k0.Should().Be(ConsoleLogKind.Command);
            log.GetLine(1, out ConsoleLogKind k1).ToString().Should().Be("third");
            k1.Should().Be(ConsoleLogKind.Success);
            log.GetLine(2, out ConsoleLogKind k2).ToString().Should().Be("fourth");
            k2.Should().Be(ConsoleLogKind.Error);

            log.Scroll(deltaLines: 5, visibleRows: 2);
            log.ScrollOffset.Should().Be(1);
            log.Scroll(deltaLines: -5, visibleRows: 2);
            log.ScrollOffset.Should().Be(0);

            log.Clear();
            log.Count.Should().Be(0);

            Action outOfRange = () => _ = log.GetLine(0, out _);
            ArgumentOutOfRangeException exception = outOfRange.Should().Throw<ArgumentOutOfRangeException>().Which;
            exception.ParamName.Should().Be("indexFromOldest");
            exception.ActualValue.Should().Be(0);
        }

        [Fact]
        public void Execute_OverlayCommands_ToggleEnableDisableAndRejectInvalidArguments()
        {
            ConsoleState state = new();
            DebugConsoleEngine console = new(state);

            state.OverlayEnabled.Should().BeTrue();

            console.Execute("overlay").Should().BeTrue();
            GetLastLogLine(console, out ConsoleLogKind infoKind).Should().Be("Debug overlay is ON (use: overlay on|off|toggle)");
            infoKind.Should().Be(ConsoleLogKind.Info);

            console.Execute("OVERLAY OFF").Should().BeTrue();
            state.OverlayEnabled.Should().BeFalse();
            GetLastLogLine(console, out ConsoleLogKind offKind).Should().Be("Debug overlay: OFF");
            offKind.Should().Be(ConsoleLogKind.Success);

            console.Execute("overlay toggle").Should().BeTrue();
            state.OverlayEnabled.Should().BeTrue();
            GetLastLogLine(console, out ConsoleLogKind toggleOnKind).Should().Be("Debug overlay: ON");
            toggleOnKind.Should().Be(ConsoleLogKind.Success);

            console.Execute("overlay 0").Should().BeTrue();
            state.OverlayEnabled.Should().BeFalse();

            console.Execute("overlay on").Should().BeTrue();
            state.OverlayEnabled.Should().BeTrue();

            console.Execute("overlay invalid").Should().BeFalse();
            GetLastLogLine(console, out ConsoleLogKind errKind).Should().Be("Usage: overlay [on|off|toggle]");
            errKind.Should().Be(ConsoleLogKind.Error);
        }

        [Fact]
        public void Execute_SceneAndUtilityCommands_UpdateStateAndReportExactOutput()
        {
            ConsoleState state = new();
            state.UpdateTelemetry(frameIndex: 42uL, deltaSeconds: 1.0f / 60.0f, totalSeconds: 0.7f, arenaUsed: 4096u, arenaCapacity: 1048576u);
            DebugConsoleEngine console = new(state);

            console.Execute("pause on").Should().BeTrue();
            state.Paused.Should().BeTrue();
            GetLastLogLine(console, out _).Should().Be("Scene animation: PAUSED");

            console.Execute("resume").Should().BeTrue();
            state.Paused.Should().BeFalse();
            GetLastLogLine(console, out _).Should().Be("Scene animation: RUNNING");

            console.Execute("speed -2.5").Should().BeTrue();
            state.RotationSpeed.Should().Be(-2.5f);
            GetLastLogLine(console, out _).Should().Be("Rotation speed set to -2.50 rad/s");

            console.Execute("speed 25.0").Should().BeFalse();
            state.RotationSpeed.Should().Be(-2.5f);
            GetLastLogLine(console, out ConsoleLogKind speedErr).Should().Be("Usage: speed [-20.0..20.0]");
            speedErr.Should().Be(ConsoleLogKind.Error);

            console.Execute("shape diamond").Should().BeTrue();
            state.Shape.Should().Be(SceneShape.Diamond);
            GetLastLogLine(console, out _).Should().Be("Active shape: diamond");

            console.Execute("shape torus").Should().BeFalse();
            state.Shape.Should().Be(SceneShape.Diamond);
            GetLastLogLine(console, out _).Should().Be("Usage: shape [cube|pyramid|diamond|triangle]");

            console.Execute("bg crimson").Should().BeTrue();
            state.BackgroundColor.Should().Be(ConsoleState.CrimsonBackground);
            state.BackgroundName.Should().Be("crimson");
            GetLastLogLine(console, out _).Should().Be("Background set to crimson (#380C16)");

            console.Execute("bg #1A2B3C").Should().BeTrue();
            state.BackgroundColor.Should().Be(0xFF3C2B1Au);
            state.BackgroundName.Should().Be("custom");
            GetLastLogLine(console, out _).Should().Be("Background set to custom (#1A2B3C)");

            console.Execute("echo hello zero psp").Should().BeTrue();
            GetLastLogLine(console, out ConsoleLogKind echoKind).Should().Be("hello zero psp");
            echoKind.Should().Be(ConsoleLogKind.Info);

            console.Execute("status").Should().BeTrue();
            console.Log.GetLine(console.Log.Count - 3, out _).ToString().Should().Be("Overlay: ON | Anim: RUNNING | Shape: diamond");
            console.Log.GetLine(console.Log.Count - 2, out _).ToString().Should().Be("Speed: -2.50 rad/s | BG: custom (#1A2B3C)");
            console.Log.GetLine(console.Log.Count - 1, out _).ToString().Should().Be("Frame: 42 | FPS: 60.0 | Arena: 4096/1048576");

            console.Execute("help overlay").Should().BeTrue();
            GetLastLogLine(console, out _).Should().Be("overlay [on|off|toggle] - Show or hide top debug HUD.");

            console.Execute("bogus").Should().BeFalse();
            GetLastLogLine(console, out ConsoleLogKind unknownKind).Should().Be("Unknown command 'bogus'. Type 'help' for commands.");
            unknownKind.Should().Be(ConsoleLogKind.Error);

            console.Execute("reset").Should().BeTrue();
            state.OverlayEnabled.Should().BeTrue();
            state.Paused.Should().BeFalse();
            state.RotationSpeed.Should().Be(ConsoleState.DefaultRotationSpeed);
            state.Shape.Should().Be(SceneShape.Cube);
            state.BackgroundColor.Should().Be(ConsoleState.NavyBackground);
            state.BackgroundName.Should().Be("navy");

            console.Execute("clear").Should().BeTrue();
            console.Log.Count.Should().Be(0);

            console.Execute("exit").Should().BeTrue();
            state.ExitRequested.Should().BeTrue();
            GetLastLogLine(console, out _).Should().Be("Exiting application...");
        }

        [Fact]
        public void HandleInput_KeyboardMode_TypesEditsRecallsHistoryAndExecutes()
        {
            ConsoleState state = new();
            DebugConsoleEngine console = new(state);
            GamePad pad = new();

            PressAndRelease(pad, console, PspCtrlButtons.Select);
            console.IsOpen.Should().BeTrue();
            PressAndRelease(pad, console, PspCtrlButtons.Square);
            console.InputMode.Should().Be(ConsoleInputMode.Keyboard);

            // Seed history with an executed command, then type "bg" via OSK: row 3 col 4 = 'b', row 2 col 4 = 'g'.
            console.Execute("overlay off").Should().BeTrue();

            PressAndRelease(pad, console, PspCtrlButtons.Down);
            PressAndRelease(pad, console, PspCtrlButtons.Down);
            PressAndRelease(pad, console, PspCtrlButtons.Down);
            PressAndRelease(pad, console, PspCtrlButtons.Right);
            PressAndRelease(pad, console, PspCtrlButtons.Right);
            PressAndRelease(pad, console, PspCtrlButtons.Right);
            PressAndRelease(pad, console, PspCtrlButtons.Right);
            PressAndRelease(pad, console, PspCtrlButtons.Cross);
            console.InputText.ToString().Should().Be("b");

            PressAndRelease(pad, console, PspCtrlButtons.Up);
            PressAndRelease(pad, console, PspCtrlButtons.Cross);
            console.InputText.ToString().Should().Be("bg");

            // Add an extra character and remove it with Circle backspace.
            PressAndRelease(pad, console, PspCtrlButtons.Cross);
            console.InputText.ToString().Should().Be("bgg");
            PressAndRelease(pad, console, PspCtrlButtons.Circle);
            console.InputText.ToString().Should().Be("bg");

            // Submit via Triangle shortcut.
            PressAndRelease(pad, console, PspCtrlButtons.Triangle);
            console.InputText.IsEmpty.Should().BeTrue();
            GetLastLogLine(console, out _).Should().Be("Background: navy (#001133)");

            // Recall previous commands from history via LTrigger / RTrigger.
            PressAndRelease(pad, console, PspCtrlButtons.LTrigger);
            console.InputText.ToString().Should().Be("bg");
            PressAndRelease(pad, console, PspCtrlButtons.LTrigger);
            console.InputText.ToString().Should().Be("overlay off");
            PressAndRelease(pad, console, PspCtrlButtons.RTrigger);
            console.InputText.ToString().Should().Be("bg");
            PressAndRelease(pad, console, PspCtrlButtons.RTrigger);
            console.InputText.IsEmpty.Should().BeTrue();
        }

        [Fact]
        public void HandleInput_PaletteMode_CyclesPresetsExecutesAndTransfersToKeyboard()
        {
            ConsoleState state = new();
            DebugConsoleEngine console = new(state);
            GamePad pad = new();

            PressAndRelease(pad, console, PspCtrlButtons.Select);
            console.IsOpen.Should().BeTrue();
            console.InputMode.Should().Be(ConsoleInputMode.Palette);

            // Default palette item is "overlay toggle".
            PressAndRelease(pad, console, PspCtrlButtons.Cross);
            state.OverlayEnabled.Should().BeFalse();

            // Cycle right to "off", right again to "on", then execute.
            PressAndRelease(pad, console, PspCtrlButtons.Right);
            PressAndRelease(pad, console, PspCtrlButtons.Right);
            PressAndRelease(pad, console, PspCtrlButtons.Cross);
            state.OverlayEnabled.Should().BeTrue();

            // Move down to "pause" and run "pause toggle".
            PressAndRelease(pad, console, PspCtrlButtons.Down);
            PressAndRelease(pad, console, PspCtrlButtons.Cross);
            state.Paused.Should().BeTrue();

            // Press Triangle to edit "pause toggle" in Keyboard mode.
            PressAndRelease(pad, console, PspCtrlButtons.Triangle);
            console.InputMode.Should().Be(ConsoleInputMode.Keyboard);
            console.InputText.ToString().Should().Be("pause toggle");

            // Select closes the console.
            PressAndRelease(pad, console, PspCtrlButtons.Select);
            console.IsOpen.Should().BeFalse();
        }

        [Fact]
        public void Render_OverlayAndConsoleVisibility_DrawsAndClearsExactRegions()
        {
            const uint clearedColor = 0xFF000000u;
            const uint overlayBgColor = 0x98000000u;
            const uint headerBgColor = 0xE83A2618u;

            uint[] framebuffer = new uint[512 * 272];
            DebugScreen screen = new(framebuffer);
            ConsoleState state = new();
            DebugConsoleEngine console = new(state);

            // Overlay enabled, console closed: top rows draw text over overlay bg, console area stays cleared.
            console.Render(screen);
            HasAnyPixelNotEqualTo(framebuffer, clearedColor, textRow: 0).Should().BeTrue();
            HasAnyPixelNotEqualTo(framebuffer, overlayBgColor, textRow: 0).Should().BeTrue();
            HasAnyPixelNotEqualTo(framebuffer, clearedColor, textRow: 5).Should().BeFalse();

            // Disabling overlay while console is closed leaves zero overlay pixels.
            console.Execute("overlay off").Should().BeTrue();
            console.Render(screen);
            HasAnyPixelNotEqualTo(framebuffer, clearedColor, textRow: 0).Should().BeFalse();
            HasAnyPixelNotEqualTo(framebuffer, clearedColor, textRow: 5).Should().BeFalse();

            // Opening console with overlay off renders console panel (row 5+) while keeping top overlay hidden.
            console.IsOpen = true;
            console.Render(screen);
            HasAnyPixelNotEqualTo(framebuffer, clearedColor, textRow: 0).Should().BeFalse();
            HasAnyPixelNotEqualTo(framebuffer, clearedColor, textRow: 5).Should().BeTrue();
            HasAnyPixelNotEqualTo(framebuffer, headerBgColor, textRow: 5).Should().BeTrue();

            // Re-enabling overlay while console is open renders both top HUD and console panel.
            console.Execute("overlay on").Should().BeTrue();
            console.Render(screen);
            HasAnyPixelNotEqualTo(framebuffer, clearedColor, textRow: 0).Should().BeTrue();
            HasAnyPixelNotEqualTo(framebuffer, overlayBgColor, textRow: 0).Should().BeTrue();
            HasAnyPixelNotEqualTo(framebuffer, headerBgColor, textRow: 5).Should().BeTrue();
        }

        #endregion

        #region Private Methods

        private static string GetLastLogLine(DebugConsoleEngine console, out ConsoleLogKind kind)
        {
            return console.Log.GetLine(console.Log.Count - 1, out kind).ToString();
        }

        private static bool HasAnyPixelNotEqualTo(uint[] framebuffer, uint expectedColor, int textRow)
        {
            int yStart = textRow * 8;
            int yEnd = yStart + 8;

            for (int y = yStart; y < yEnd; y++)
            {
                int rowOffset = y * 512;

                for (int x = 0; x < 480; x++)
                {
                    if (framebuffer[rowOffset + x] != expectedColor)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static void PressAndRelease(GamePad pad, DebugConsoleEngine console, PspCtrlButtons button)
        {
            pad.Update(new SceCtrlData { Buttons = button, Lx = 128, Ly = 128 });
            console.HandleInput(pad);
            pad.Update(new SceCtrlData { Buttons = PspCtrlButtons.None, Lx = 128, Ly = 128 });
            console.HandleInput(pad);
        }

        #endregion
    }
}
