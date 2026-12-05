using System;

namespace ZeroPsp.Core
{
    /// <summary>
    /// Per-frame timing snapshot passed to <see cref="PspApp.OnFrame"/>.
    /// </summary>
    /// <remarks>
    /// Computed monotonically from the PSP real-time clock (<c>sceRtcGetCurrentTick</c>).
    /// </remarks>
    public readonly struct PspFrameContext
    {
        #region Fields

        private readonly float _deltaSeconds;
        private readonly ulong _frameIndex;
        private readonly float _totalSeconds;

        #endregion

        #region Properties

        /// <summary>
        /// Gets elapsed seconds since the previous frame began.
        /// </summary>
        public float DeltaSeconds => _deltaSeconds;

        /// <summary>
        /// Gets the 0-based monotonically increasing frame index.
        /// </summary>
        public ulong FrameIndex => _frameIndex;

        /// <summary>
        /// Gets total elapsed seconds since the application main loop started.
        /// </summary>
        public float TotalSeconds => _totalSeconds;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a <see cref="PspFrameContext"/> instance.
        /// </summary>
        /// <param name="frameIndex">0-based frame sequence index.</param>
        /// <param name="deltaSeconds">Elapsed seconds since the previous frame (must be finite and non-negative).</param>
        /// <param name="totalSeconds">Total elapsed seconds since loop start (must be finite and non-negative).</param>
        /// <remarks>
        /// Validates timing inputs fail-first so negative or NaN values are rejected immediately.
        /// </remarks>
        public PspFrameContext(ulong frameIndex, float deltaSeconds, float totalSeconds)
        {
            if (!float.IsFinite(deltaSeconds) || deltaSeconds < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaSeconds), deltaSeconds, "DeltaSeconds must be finite and non-negative.");
            }

            if (!float.IsFinite(totalSeconds) || totalSeconds < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(totalSeconds), totalSeconds, "TotalSeconds must be finite and non-negative.");
            }

            _frameIndex = frameIndex;
            _deltaSeconds = deltaSeconds;
            _totalSeconds = totalSeconds;
        }

        #endregion
    }
}
