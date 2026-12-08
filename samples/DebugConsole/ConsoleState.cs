using System;

namespace DebugConsole
{
    /// <summary>
    /// Identifies the 3D geometry mesh rendered behind the debug overlay and console.
    /// </summary>
    /// <remarks>
    /// Switchable at runtime via the <c>shape</c> debug console command.
    /// </remarks>
    public enum SceneShape
    {
        /// <summary>
        /// Six-faced multi-color 3D cube.
        /// </summary>
        Cube = 0,

        /// <summary>
        /// Four-sided colored pyramid with square base.
        /// </summary>
        Pyramid = 1,

        /// <summary>
        /// Eight-faced octahedron diamond.
        /// </summary>
        Diamond = 2,

        /// <summary>
        /// Single RGB gradient triangle.
        /// </summary>
        Triangle = 3
    }

    /// <summary>
    /// Holds live scene settings, debug overlay state, and frame telemetry controlled by <see cref="DebugConsoleEngine"/>.
    /// </summary>
    /// <remarks>
    /// Pre-allocates no per-frame buffers so state updates execute cleanly under Zero C#'s bump allocator.
    /// </remarks>
    public sealed class ConsoleState
    {
        #region Fields

        /// <summary>
        /// Default opaque amber background clear color (<c>#3A2208</c> in PSP ABGR).
        /// </summary>
        public const uint AmberBackground = 0xFF08223Au;

        /// <summary>
        /// Default opaque black background clear color (<c>#08080C</c> in PSP ABGR).
        /// </summary>
        public const uint BlackBackground = 0xFF0C0808u;

        /// <summary>
        /// Default opaque crimson background clear color (<c>#380C16</c> in PSP ABGR).
        /// </summary>
        public const uint CrimsonBackground = 0xFF160C38u;

        /// <summary>
        /// Default rotation speed in radians per second.
        /// </summary>
        public const float DefaultRotationSpeed = 1.0f;

        /// <summary>
        /// Default opaque forest background clear color (<c>#0A2E1A</c> in PSP ABGR).
        /// </summary>
        public const uint ForestBackground = 0xFF1A2E0Au;

        /// <summary>
        /// Maximum allowed absolute rotation speed in radians per second.
        /// </summary>
        public const float MaxRotationSpeed = 20.0f;

        /// <summary>
        /// Default opaque navy background clear color (<c>#001133</c> in PSP ABGR).
        /// </summary>
        public const uint NavyBackground = 0xFF331100u;

        /// <summary>
        /// Default opaque slate background clear color (<c>#1C2430</c> in PSP ABGR).
        /// </summary>
        public const uint SlateBackground = 0xFF30241Cu;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the total capacity in bytes of the active <c>PspArena</c>.
        /// </summary>
        public nuint ArenaCapacity { get; private set; }

        /// <summary>
        /// Gets the number of bytes currently allocated from the active <c>PspArena</c>.
        /// </summary>
        public nuint ArenaUsed { get; private set; }

        /// <summary>
        /// Gets or sets the GU clear color in PSP <c>0xAABBGGRR</c> format.
        /// </summary>
        public uint BackgroundColor { get; set; } = NavyBackground;

        /// <summary>
        /// Gets or sets the human-readable name for the current background color (or <c>"custom"</c> for hex values).
        /// </summary>
        public string BackgroundName { get; set; } = "navy";

        /// <summary>
        /// Gets or sets a value indicating whether the <c>exit</c> or <c>quit</c> command requested application shutdown.
        /// </summary>
        public bool ExitRequested { get; set; }

        /// <summary>
        /// Gets the smoothed frames-per-second measurement updated each frame.
        /// </summary>
        public float Fps { get; private set; }

        /// <summary>
        /// Gets the latest rendered frame index.
        /// </summary>
        public ulong FrameIndex { get; private set; }

        /// <summary>
        /// Gets or sets a value indicating whether the top-left debug telemetry overlay HUD is rendered.
        /// </summary>
        public bool OverlayEnabled { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether 3D scene rotation is paused.
        /// </summary>
        public bool Paused { get; set; }

        /// <summary>
        /// Gets or sets the accumulated 3D scene rotation angle in radians.
        /// </summary>
        public float RotationAngle { get; set; }

        /// <summary>
        /// Gets or sets the 3D scene rotation speed in radians per second.
        /// </summary>
        public float RotationSpeed { get; set; } = DefaultRotationSpeed;

        /// <summary>
        /// Gets or sets the active 3D geometry mesh rendered by the scene.
        /// </summary>
        public SceneShape Shape { get; set; } = SceneShape.Cube;

        /// <summary>
        /// Gets the total elapsed application time in seconds.
        /// </summary>
        public float TotalSeconds { get; private set; }

        #endregion

        #region Public Methods

        /// <summary>
        /// Returns the lowercase display name for a <see cref="SceneShape"/> value.
        /// </summary>
        /// <param name="shape">Shape enumeration value.</param>
        /// <returns>
        /// Lowercase name suitable for console output and command matching.
        /// </returns>
        /// <remarks>
        /// Avoids <see cref="Enum.ToString()"/> reflection metadata unavailable in Zero C# mode.
        /// </remarks>
        public static string GetShapeName(SceneShape shape)
        {
            return shape switch
            {
                SceneShape.Cube => "cube",
                SceneShape.Pyramid => "pyramid",
                SceneShape.Diamond => "diamond",
                SceneShape.Triangle => "triangle",
                _ => "cube"
            };
        }

        /// <summary>
        /// Restores overlay, pause, rotation speed, shape, and background settings to their startup defaults.
        /// </summary>
        /// <remarks>
        /// Preserves live frame counters and does not alter <see cref="ExitRequested"/>.
        /// </remarks>
        public void Reset()
        {
            OverlayEnabled = true;
            Paused = false;
            RotationSpeed = DefaultRotationSpeed;
            Shape = SceneShape.Cube;
            BackgroundColor = NavyBackground;
            BackgroundName = "navy";
        }

        /// <summary>
        /// Attempts to resolve a named theme or <c>#RRGGBB</c> hexadecimal token to a PSP background color.
        /// </summary>
        /// <param name="token">Color name or hex string.</param>
        /// <param name="abgrColor">Receives the resolved PSP <c>0xAABBGGRR</c> color.</param>
        /// <param name="canonicalName">Receives the canonical theme name or <c>"custom"</c>.</param>
        /// <returns>
        /// <see langword="true"/> if <paramref name="token"/> was recognized; otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// Supports <c>navy</c>, <c>crimson</c>, <c>forest</c>, <c>amber</c>, <c>slate</c>, <c>black</c>, and 6-digit RGB hex codes.
        /// </remarks>
        public static bool TryResolveBackground(ReadOnlySpan<char> token, out uint abgrColor, out string canonicalName)
        {
            if (CommandText.EqualsIgnoreCase(token, "navy"))
            {
                abgrColor = NavyBackground;
                canonicalName = "navy";

                return true;
            }

            if (CommandText.EqualsIgnoreCase(token, "crimson"))
            {
                abgrColor = CrimsonBackground;
                canonicalName = "crimson";

                return true;
            }

            if (CommandText.EqualsIgnoreCase(token, "forest"))
            {
                abgrColor = ForestBackground;
                canonicalName = "forest";

                return true;
            }

            if (CommandText.EqualsIgnoreCase(token, "amber"))
            {
                abgrColor = AmberBackground;
                canonicalName = "amber";

                return true;
            }

            if (CommandText.EqualsIgnoreCase(token, "slate"))
            {
                abgrColor = SlateBackground;
                canonicalName = "slate";

                return true;
            }

            if (CommandText.EqualsIgnoreCase(token, "black"))
            {
                abgrColor = BlackBackground;
                canonicalName = "black";

                return true;
            }

            if (CommandText.TryParseHexRgb(token, out abgrColor))
            {
                canonicalName = "custom";

                return true;
            }

            abgrColor = 0u;
            canonicalName = string.Empty;

            return false;
        }

        /// <summary>
        /// Attempts to resolve a shape name token into a <see cref="SceneShape"/> value.
        /// </summary>
        /// <param name="token">Shape name token.</param>
        /// <param name="shape">Receives the resolved shape on success.</param>
        /// <returns>
        /// <see langword="true"/> if <paramref name="token"/> matches a supported mesh; otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// Matching is ASCII case-insensitive.
        /// </remarks>
        public static bool TryResolveShape(ReadOnlySpan<char> token, out SceneShape shape)
        {
            if (CommandText.EqualsIgnoreCase(token, "cube"))
            {
                shape = SceneShape.Cube;

                return true;
            }

            if (CommandText.EqualsIgnoreCase(token, "pyramid"))
            {
                shape = SceneShape.Pyramid;

                return true;
            }

            if (CommandText.EqualsIgnoreCase(token, "diamond"))
            {
                shape = SceneShape.Diamond;

                return true;
            }

            if (CommandText.EqualsIgnoreCase(token, "triangle"))
            {
                shape = SceneShape.Triangle;

                return true;
            }

            shape = SceneShape.Cube;

            return false;
        }

        /// <summary>
        /// Updates per-frame timing, smoothed FPS, animation rotation, and arena memory statistics.
        /// </summary>
        /// <param name="frameIndex">Zero-based frame counter.</param>
        /// <param name="deltaSeconds">Elapsed time since the previous frame in seconds.</param>
        /// <param name="totalSeconds">Total elapsed time since application startup in seconds.</param>
        /// <param name="arenaUsed">Used bytes in the application arena.</param>
        /// <param name="arenaCapacity">Total capacity in bytes of the application arena.</param>
        /// <remarks>
        /// Applies exponential smoothing to <see cref="Fps"/> so HUD readings stay legible at 60 Hz.
        /// </remarks>
        public void UpdateTelemetry(ulong frameIndex, float deltaSeconds, float totalSeconds, nuint arenaUsed, nuint arenaCapacity)
        {
            FrameIndex = frameIndex;
            TotalSeconds = totalSeconds;
            ArenaUsed = arenaUsed;
            ArenaCapacity = arenaCapacity;

            if (deltaSeconds > 0.0001f)
            {
                float instantFps = 1.0f / deltaSeconds;
                Fps = Fps <= 0.0f ? instantFps : (Fps * 0.9f) + (instantFps * 0.1f);
            }

            if (!Paused)
            {
                RotationAngle += deltaSeconds * RotationSpeed;
            }
        }

        #endregion
    }
}
