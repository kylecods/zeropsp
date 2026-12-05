using System;

using ZeroPsp.Sys;

namespace ZeroPsp.Core
{
    /// <summary>
    /// Stateful PSP controller wrapper providing typed button edge detection and deadzone-normalized analog stick axes.
    /// </summary>
    /// <remarks>
    /// Call <see cref="Poll"/> on PSP hardware or <see cref="Update"/> with <see cref="SceCtrlData"/> samples in host tests.
    /// </remarks>
    public sealed class GamePad
    {
        #region Fields

        private float _analogX;
        private float _analogY;
        private PspCtrlButtons _currentButtons;
        private readonly float _deadzone;
        private PspCtrlButtons _previousButtons;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the deadzone-normalized horizontal analog axis in <c>[-1, 1]</c> (<c>-1</c> left, <c>+1</c> right).
        /// </summary>
        public float AnalogX => _analogX;

        /// <summary>
        /// Gets the deadzone-normalized vertical analog axis in <c>[-1, 1]</c> (<c>-1</c> up, <c>+1</c> down).
        /// </summary>
        public float AnalogY => _analogY;

        /// <summary>
        /// Gets the button bitmask sampled in the latest update.
        /// </summary>
        public PspCtrlButtons CurrentButtons => _currentButtons;

        /// <summary>
        /// Gets the configured normalized analog deadzone threshold in <c>[0, 1)</c>.
        /// </summary>
        public float Deadzone => _deadzone;

        /// <summary>
        /// Gets the button bitmask sampled in the previous update.
        /// </summary>
        public PspCtrlButtons PreviousButtons => _previousButtons;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new <see cref="GamePad"/> tracker with the specified analog deadzone.
        /// </summary>
        /// <param name="deadzone">Normalized deadzone radius in <c>[0, 1)</c> (default <c>0.15</c>).</param>
        /// <remarks>
        /// Throws <see cref="ArgumentOutOfRangeException"/> if <paramref name="deadzone"/> is outside <c>[0, 1)</c>.
        /// </remarks>
        public GamePad(float deadzone = 0.15f)
        {
            if (float.IsNaN(deadzone) || deadzone < 0.0f || deadzone >= 1.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deadzone), deadzone, "Analog deadzone must be in [0, 1).");
            }

            _deadzone = deadzone;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Configures <c>sceCtrl</c> for analog sampling at VSync intervals.
        /// </summary>
        /// <remarks>
        /// Calls <see cref="SceCtrl.sceCtrlSetSamplingCycle"/> and <see cref="SceCtrl.sceCtrlSetSamplingMode"/>.
        /// </remarks>
        public static void InitializeHardware()
        {
            _ = SceCtrl.sceCtrlSetSamplingCycle(0);
            _ = SceCtrl.sceCtrlSetSamplingMode((int)PspCtrlMode.Analog);
        }

        /// <summary>
        /// Returns whether all buttons in <paramref name="buttons"/> are currently held down.
        /// </summary>
        /// <param name="buttons">Button flag or combination to check.</param>
        /// <returns>
        /// <see langword="true"/> if held down in the current frame; otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// Evaluates bitwise mask equality against <see cref="CurrentButtons"/>.
        /// </remarks>
        public bool IsDown(PspCtrlButtons buttons)
        {
            return buttons != PspCtrlButtons.None && (_currentButtons & buttons) == buttons;
        }

        /// <summary>
        /// Polls controller hardware via <c>sceCtrlReadBufferPositive</c> and updates button and analog states.
        /// </summary>
        /// <returns>
        /// The raw <see cref="SceCtrlData"/> sample read from hardware.
        /// </returns>
        /// <remarks>
        /// Blocks until the next controller sampling update.
        /// </remarks>
        public SceCtrlData Poll()
        {
            SceCtrlData sample = default;

            unsafe
            {
                _ = SceCtrl.sceCtrlReadBufferPositive(&sample, 1);
            }

            Update(sample);

            return sample;
        }

        /// <summary>
        /// Updates button edge history and normalized analog axes from a sampled <see cref="SceCtrlData"/>.
        /// </summary>
        /// <param name="sample">Raw controller sample.</param>
        /// <remarks>
        /// Rescales each axis outside <see cref="Deadzone"/> linearly onto <c>[-1, 1]</c>.
        /// </remarks>
        public void Update(SceCtrlData sample)
        {
            _previousButtons = _currentButtons;
            _currentButtons = sample.Buttons;
            _analogX = NormalizeAxis(sample.Lx, _deadzone);
            _analogY = NormalizeAxis(sample.Ly, _deadzone);
        }

        /// <summary>
        /// Returns whether <paramref name="buttons"/> transitioned from up to down on the latest update.
        /// </summary>
        /// <param name="buttons">Button flag or combination to check.</param>
        /// <returns>
        /// <see langword="true"/> on the rising edge; otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// Compares <see cref="CurrentButtons"/> against <see cref="PreviousButtons"/>.
        /// </remarks>
        public bool WasPressed(PspCtrlButtons buttons)
        {
            return buttons != PspCtrlButtons.None &&
                (_currentButtons & buttons) == buttons &&
                (_previousButtons & buttons) != buttons;
        }

        /// <summary>
        /// Returns whether <paramref name="buttons"/> transitioned from down to up on the latest update.
        /// </summary>
        /// <param name="buttons">Button flag or combination to check.</param>
        /// <returns>
        /// <see langword="true"/> on the falling edge; otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// Compares <see cref="PreviousButtons"/> against <see cref="CurrentButtons"/>.
        /// </remarks>
        public bool WasReleased(PspCtrlButtons buttons)
        {
            return buttons != PspCtrlButtons.None &&
                (_previousButtons & buttons) == buttons &&
                (_currentButtons & buttons) != buttons;
        }

        #endregion

        #region Private Methods

        private static float NormalizeAxis(byte rawAxis, float deadzone)
        {
            float normalized = Math.Clamp((rawAxis - 128.0f) / 127.0f, -1.0f, 1.0f);
            float magnitude = MathF.Abs(normalized);

            if (magnitude <= deadzone)
            {
                return 0.0f;
            }

            float rescaled = (magnitude - deadzone) / (1.0f - deadzone);

            return normalized < 0.0f ? -rescaled : rescaled;
        }

        #endregion
    }
}
