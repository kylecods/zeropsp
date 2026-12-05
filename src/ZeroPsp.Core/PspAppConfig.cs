using System;

using ZeroPsp.Sys;

namespace ZeroPsp.Core
{
    /// <summary>
    /// Immutable configuration controlling framebuffer, arena, GU, callback, and controller setup for a <see cref="PspApp"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// PspAppConfig config = new PspAppConfig
    /// {
    ///     ArenaSize = 2u * 1024u * 1024u,
    ///     EnableGu = true,
    ///     EnableDebugScreen = true
    /// };
    /// </code>
    /// </example>
    /// <remarks>
    /// Validated fail-first when <see cref="PspApp.Run"/> begins executing.
    /// </remarks>
    public sealed class PspAppConfig
    {
        #region Fields

        /// <summary>
        /// Standard PSP normalized analog deadzone radius in <c>[0, 1)</c>.
        /// </summary>
        public const float DefaultAnalogDeadzone = 0.15f;

        /// <summary>
        /// Standard 1 MiB user-partition arena backing size.
        /// </summary>
        public const uint DefaultArenaSize = 1024u * 1024u;

        /// <summary>
        /// Default GE display list capacity in 32-bit words (256 KiB).
        /// </summary>
        public const int DefaultDisplayListCapacityWords = 65536;

        /// <summary>
        /// Standard PSP screen height in pixels.
        /// </summary>
        public const int DefaultFramebufferHeight = 272;

        /// <summary>
        /// Standard PSP power-of-two VRAM row stride in pixels.
        /// </summary>
        public const int DefaultFramebufferStride = 512;

        /// <summary>
        /// Standard PSP screen width in pixels.
        /// </summary>
        public const int DefaultFramebufferWidth = 480;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the normalized analog stick deadzone threshold in <c>[0, 1)</c>.
        /// </summary>
        public float AnalogDeadzone { get; init; } = DefaultAnalogDeadzone;

        /// <summary>
        /// Gets the byte capacity of the managed PSP user-partition <c>PspArena</c>.
        /// </summary>
        public uint ArenaSize { get; init; } = DefaultArenaSize;

        /// <summary>
        /// Gets the GE display list capacity in 32-bit words (must be at least 64 and divisible by 4).
        /// </summary>
        public int DisplayListCapacityWords { get; init; } = DefaultDisplayListCapacityWords;

        /// <summary>
        /// Gets a value indicating whether PSP Home-button exit callbacks are registered automatically on startup.
        /// </summary>
        public bool EnableCallbacks { get; init; } = true;

        /// <summary>
        /// Gets a value indicating whether the 8x8 bitmap <see cref="DebugScreen"/> is initialized for this application.
        /// </summary>
        public bool EnableDebugScreen { get; init; } = true;

        /// <summary>
        /// Gets a value indicating whether a 16-bit VRAM depth buffer is allocated when <see cref="EnableGu"/> is enabled.
        /// </summary>
        public bool EnableDepthBuffer { get; init; } = true;

        /// <summary>
        /// Gets a value indicating whether the PSP Graphics Engine (<c>GuContext</c>) and double-buffered VRAM targets are initialized.
        /// </summary>
        public bool EnableGu { get; init; } = true;

        /// <summary>
        /// Gets a value indicating whether <c>sceKernelExitGame</c> is invoked explicitly after hardware resource teardown completes (defaults to <see langword="false"/> so <c>crt0.s</c> terminates the process after <c>PspApp.Dispose</c> runs).
        /// </summary>
        public bool ExitGameOnShutdown { get; init; }

        /// <summary>
        /// Gets the visible framebuffer height in pixels.
        /// </summary>
        public int FramebufferHeight { get; init; } = DefaultFramebufferHeight;

        /// <summary>
        /// Gets the framebuffer row stride in pixels (must be a multiple of 64 and at least <see cref="FramebufferWidth"/>).
        /// </summary>
        public int FramebufferStride { get; init; } = DefaultFramebufferStride;

        /// <summary>
        /// Gets the visible framebuffer width in pixels.
        /// </summary>
        public int FramebufferWidth { get; init; } = DefaultFramebufferWidth;

        /// <summary>
        /// Gets the hardware display and draw pixel format.
        /// </summary>
        public PspDisplayPixelFormat PixelFormat { get; init; } = PspDisplayPixelFormat.Psm8888;

        /// <summary>
        /// Gets a value indicating whether each frame synchronizes to vertical blank via <c>sceDisplayWaitVblankStart</c>.
        /// </summary>
        public bool WaitForVblank { get; init; } = true;

        #endregion

        #region Public Methods

        /// <summary>
        /// Validates all configuration invariants fail-first before allocating native PSP resources.
        /// </summary>
        /// <remarks>
        /// Throws <see cref="ArgumentOutOfRangeException"/> or <see cref="InvalidOperationException"/> when any hardware constraint is violated.
        /// </remarks>
        public void Validate()
        {
            if (float.IsNaN(AnalogDeadzone) || AnalogDeadzone < 0.0f || AnalogDeadzone >= 1.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(AnalogDeadzone), AnalogDeadzone, "AnalogDeadzone must be in [0, 1).");
            }

            if (ArenaSize < 1024u)
            {
                throw new ArgumentOutOfRangeException(nameof(ArenaSize), ArenaSize, "ArenaSize must be at least 1024 bytes.");
            }

            if (DisplayListCapacityWords < 64 || (DisplayListCapacityWords & 3) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(DisplayListCapacityWords), DisplayListCapacityWords, "DisplayListCapacityWords must be at least 64 and divisible by 4.");
            }

            if (FramebufferWidth < 8 || FramebufferWidth > 512)
            {
                throw new ArgumentOutOfRangeException(nameof(FramebufferWidth), FramebufferWidth, "FramebufferWidth must be between 8 and 512 pixels.");
            }

            if (FramebufferHeight < 8 || FramebufferHeight > 512)
            {
                throw new ArgumentOutOfRangeException(nameof(FramebufferHeight), FramebufferHeight, "FramebufferHeight must be between 8 and 512 pixels.");
            }

            if (FramebufferStride < FramebufferWidth || (FramebufferStride & 63) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(FramebufferStride), FramebufferStride, "FramebufferStride must be a multiple of 64 pixels and at least FramebufferWidth.");
            }

            if (PixelFormat is not (PspDisplayPixelFormat.Psm5650 or PspDisplayPixelFormat.Psm5551 or PspDisplayPixelFormat.Psm4444 or PspDisplayPixelFormat.Psm8888))
            {
                throw new ArgumentOutOfRangeException(nameof(PixelFormat), PixelFormat, "Unsupported PSP display pixel format.");
            }

            if (EnableDebugScreen && PixelFormat != PspDisplayPixelFormat.Psm8888)
            {
                throw new InvalidOperationException("DebugScreen requires PspDisplayPixelFormat.Psm8888.");
            }

            if (EnableGu)
            {
                ulong requiredListBytes = (ulong)DisplayListCapacityWords * sizeof(uint);

                if (requiredListBytes > ArenaSize)
                {
                    throw new InvalidOperationException(
                        $"ArenaSize ({ArenaSize} bytes) must be at least {requiredListBytes} bytes to allocate DisplayListCapacityWords ({DisplayListCapacityWords}) when EnableGu is true.");
                }
            }
        }

        #endregion
    }
}
