using System;
using System.Runtime.InteropServices;

using FluentAssertions;

using Xunit;

using ZeroPsp.Sys;
using ZeroPsp.Sys.Memory;

namespace ZeroPsp.Core.Tests
{
    public sealed class GamePadAndFileTests
    {
        #region Public Methods

        [Fact]
        public void GamePad_InvalidDeadzone_ThrowsExactArgumentOutOfRangeException()
        {
            Action negative = static () => _ = new GamePad(-0.1f);
            negative.Should().Throw<ArgumentOutOfRangeException>()
                .WithMessage($"Analog deadzone must be in [0, 1). (Parameter 'deadzone'){Environment.NewLine}Actual value was -0.1.");

            Action one = static () => _ = new GamePad(1.0f);
            one.Should().Throw<ArgumentOutOfRangeException>()
                .WithMessage($"Analog deadzone must be in [0, 1). (Parameter 'deadzone'){Environment.NewLine}Actual value was 1.");
        }

        [Fact]
        public void GamePad_Update_DetectsHeldPressedReleasedAndNormalizesAnalog()
        {
            GamePad pad = new(deadzone: 0.2f);

            SceCtrlData frame1 = new()
            {
                Buttons = PspCtrlButtons.Cross | PspCtrlButtons.Up,
                Lx = 128,
                Ly = 140
            };
            pad.Update(frame1);

            pad.IsDown(PspCtrlButtons.Cross).Should().BeTrue();
            pad.WasPressed(PspCtrlButtons.Cross).Should().BeTrue();
            pad.WasReleased(PspCtrlButtons.Cross).Should().BeFalse();
            pad.AnalogX.Should().Be(0.0f);
            pad.AnalogY.Should().Be(0.0f);

            SceCtrlData frame2 = new()
            {
                Buttons = PspCtrlButtons.Cross | PspCtrlButtons.Circle,
                Lx = 255,
                Ly = 0
            };
            pad.Update(frame2);

            pad.IsDown(PspCtrlButtons.Cross).Should().BeTrue();
            pad.WasPressed(PspCtrlButtons.Cross).Should().BeFalse();
            pad.WasPressed(PspCtrlButtons.Circle).Should().BeTrue();
            pad.WasReleased(PspCtrlButtons.Up).Should().BeTrue();
            pad.AnalogX.Should().Be(1.0f);
            pad.AnalogY.Should().Be(-1.0f);
        }

        [Fact]
        public void PspCallbacks_RequestExit_ClearsIsRunningFlag()
        {
            PspCallbacks.IsRunning.Should().BeTrue();
            PspCallbacks.RequestExit();
            PspCallbacks.IsRunning.Should().BeFalse();
        }

        [Fact]
        public unsafe void PspFile_InvalidArguments_ThrowExactExceptions()
        {
            byte* buffer = (byte*)NativeMemory.AlignedAlloc(64, 16);

            try
            {
                using PspArena arena = new(buffer, 64);

                Action readNullPath = () => _ = PspFile.ReadAllBytes("   ", arena);
                readNullPath.Should().Throw<ArgumentException>()
                    .WithMessage("The value cannot be an empty string or composed entirely of whitespace. (Parameter 'path')");

                PspArena nullArena = null!;
                Action readNullArena = () => _ = PspFile.ReadAllBytes("ms0:/test.bin", nullArena);
                readNullArena.Should().Throw<ArgumentNullException>()
                    .WithMessage("Value cannot be null. (Parameter 'arena')");

                Action writeEmbeddedNull = static () => PspFile.WriteAllBytes("ms0:/bad\0path", [1, 2]);
                writeEmbeddedNull.Should().Throw<ArgumentException>()
                    .WithMessage("PSP file path cannot contain embedded null characters. (Parameter 'path')");

                string overlongPath = "ms0:/" + new string('a', 260);
                Action writeOverlong = () => PspFile.WriteAllBytes(overlongPath, [1, 2]);
                writeOverlong.Should().Throw<ArgumentException>()
                    .WithMessage("File path UTF-8 byte length (265) exceeds maximum supported 255 bytes. (Parameter 'path')");
            }
            finally
            {
                NativeMemory.AlignedFree(buffer);
            }
        }

        #endregion
    }
}
