using System;

using ZeroPsp.Gu;
using ZeroPsp.Sys.Memory;

namespace ZeroPsp.Core
{
    /// <summary>
    /// Base class for safe PlayStation Portable applications with deterministic resource management and lifecycle hooks.
    /// </summary>
    /// <example>
    /// <code>
    /// [PspEntryPoint]
    /// public sealed class MyApp : PspApp
    /// {
    ///     protected override void OnFrame(PspFrameContext frame)
    ///     {
    ///         if (GamePad.WasPressed(PspCtrlButtons.Start))
    ///         {
    ///             RequestExit();
    ///         }
    ///     }
    /// }
    /// </code>
    /// </example>
    /// <remarks>
    /// Manages arena memory, VRAM double buffering, controller polling, RTC timing, exit callbacks, and <see cref="GuContext"/>/<see cref="DebugScreen"/> initialization without exposing unsafe code.
    /// </remarks>
    public abstract class PspApp : IDisposable
    {
        #region Fields

        private PspArena? _arena;
        private readonly PspAppConfig _config;
        private bool _disposed;
        private bool _exitRequested;
        private GamePad? _gamePad;
        private GuContext? _gu;
        private bool _isRunning;
        private DebugScreen? _screen;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the active user-partition arena allocator for this application run.
        /// </summary>
        public PspArena Arena => _arena ?? throw new InvalidOperationException("Arena is only available while the application is running inside OnLoad, OnFrame, or OnUnload.");

        /// <summary>
        /// Gets the application configuration.
        /// </summary>
        public PspAppConfig Config => _config;

        /// <summary>
        /// Gets the active controller input reader updated automatically prior to each <see cref="OnFrame"/> call.
        /// </summary>
        public GamePad GamePad => _gamePad ?? throw new InvalidOperationException("GamePad is only available while the application is running.");

        /// <summary>
        /// Gets the active PSP Graphics Engine context when <see cref="PspAppConfig.EnableGu"/> is enabled.
        /// </summary>
        public GuContext Gu => _gu ?? throw new InvalidOperationException("Gu is only available while the application is running and EnableGu is true.");

        /// <summary>
        /// Gets a value indicating whether <see cref="RequestExit"/> has been called during the active run.
        /// </summary>
        public bool IsExitRequested => _exitRequested;

        /// <summary>
        /// Gets a value indicating whether <see cref="Run"/> is currently active.
        /// </summary>
        public bool IsRunning => _isRunning;

        /// <summary>
        /// Gets the active 8x8 bitmap debug text screen when <see cref="PspAppConfig.EnableDebugScreen"/> is enabled.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The application is not running, or <see cref="PspAppConfig.EnableDebugScreen"/> is <see langword="false"/>.
        /// </exception>
        /// <example>
        /// <code>
        /// if (Config.EnableDebugScreen)
        /// {
        ///     Screen.WriteLine("Hello");
        /// }
        /// </code>
        /// </example>
        /// <remarks>
        /// Code that can run with the debug screen disabled must check <see cref="PspAppConfig.EnableDebugScreen"/> through
        /// <see cref="Config"/> before using this property. On the PSP an unhandled exception terminates the application
        /// immediately and is reported only on stderr (the PPSSPP log or PSPLink).
        /// </remarks>
        public DebugScreen Screen => _screen ?? throw new InvalidOperationException("Screen is only available while the application is running and EnableDebugScreen is true.");

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a <see cref="PspApp"/> with optional hardware and memory configuration.
        /// </summary>
        /// <param name="config">Configuration instance, or <see langword="null"/> to use defaults.</param>
        /// <remarks>
        /// Configuration invariants are checked fail-first when <see cref="Run"/> starts.
        /// </remarks>
        protected PspApp(PspAppConfig? config = null)
        {
            _config = config ?? new PspAppConfig();
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Releases application-owned resources and prevents redundant cleanup.
        /// </summary>
        /// <remarks>
        /// Safe to call multiple times; also invoked automatically by generated entry points via <see langword="using"/>.
        /// </remarks>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Requests termination of the main loop after the current <see cref="OnFrame"/> finishes.
        /// </summary>
        /// <remarks>
        /// Triggers deterministic <see cref="OnUnload"/> execution and native resource teardown.
        /// </remarks>
        public void RequestExit()
        {
            _exitRequested = true;
        }

        /// <summary>
        /// Initializes PSP subsystems, runs the frame loop until exit, and tears down all owned resources.
        /// </summary>
        /// <remarks>
        /// Guarantees <see cref="OnUnload"/> and resource cleanup execute even when <see cref="OnFrame"/> throws.
        /// </remarks>
        public void Run()
        {
            HardwarePspAppBackend backend = new HardwarePspAppBackend();
            Run(backend);
        }

        #endregion

        #region Protected Methods

        /// <summary>
        /// Optional override invoked by <see cref="Dispose()"/> for derived classes owning disposable resources.
        /// </summary>
        /// <param name="disposing"><see langword="true"/> when invoked deterministically via <see cref="Dispose()"/>.</param>
        /// <remarks>
        /// Subclasses should normally release PSP resources in <see cref="OnUnload"/>.
        /// </remarks>
        protected virtual void Dispose(bool disposing)
        {
        }

        /// <summary>
        /// Invoked once per frame after controller polling and display list setup.
        /// </summary>
        /// <param name="frame">Frame index and elapsed timing derived from the PSP RTC clock.</param>
        /// <remarks>
        /// Call <see cref="RequestExit"/> to terminate the loop cleanly.
        /// </remarks>
        protected abstract void OnFrame(PspFrameContext frame);

        /// <summary>
        /// Optional hook invoked once after subsystems are initialized and before the first <see cref="OnFrame"/> call.
        /// </summary>
        /// <remarks>
        /// Ideal for loading files into <see cref="Arena"/> via <c>PspFile.ReadAllBytes</c>, configuring transform stacks, and printing initial text to <see cref="Screen"/>.
        /// </remarks>
        protected virtual void OnLoad()
        {
        }

        /// <summary>
        /// Optional hook invoked once after the main loop exits (including on exceptions) and before resources are disposed.
        /// </summary>
        /// <remarks>
        /// Still has valid access to <see cref="Arena"/>, <see cref="Screen"/>, <see cref="Gu"/>, and <see cref="GamePad"/>.
        /// </remarks>
        protected virtual void OnUnload()
        {
        }

        #endregion

        #region Internal Methods

        internal void Run(PspAppBackend backend)
        {
            ArgumentNullException.ThrowIfNull(backend);
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (_isRunning)
            {
                throw new InvalidOperationException("PspApp.Run() cannot be re-entered while the application is already running.");
            }

            _config.Validate();

            _exitRequested = false;
            _isRunning = true;

            bool unloadEligible = false;
            bool faulted = false;

            try
            {
                _arena = backend.CreateArena(_config);
                _gamePad = new GamePad(_config.AnalogDeadzone);
                backend.Initialize(_config, _arena, out _screen, out _gu);
                backend.Setup(_config);

                unloadEligible = true;
                OnLoad();

                ulong tickResolution = backend.GetTickResolution();

                if (tickResolution == 0uL)
                {
                    tickResolution = 1_000_000uL;
                }

                ulong startTicks = backend.GetCurrentTicks();
                ulong previousTicks = startTicks;
                ulong frameIndex = 0uL;

                while (!_exitRequested && backend.ShouldContinue(_config))
                {
                    ulong nowTicks = backend.GetCurrentTicks();
                    ulong deltaTicks = nowTicks >= previousTicks ? nowTicks - previousTicks : 0uL;
                    ulong totalTicks = nowTicks >= startTicks ? nowTicks - startTicks : 0uL;
                    previousTicks = nowTicks;

                    float deltaSeconds = (float)((double)deltaTicks / tickResolution);
                    float totalSeconds = (float)((double)totalTicks / tickResolution);

                    backend.PollController(_gamePad);
                    backend.BeginFrame(_config, _gu, _screen);

                    PspFrameContext frame = new PspFrameContext(frameIndex, deltaSeconds, totalSeconds);
                    OnFrame(frame);

                    backend.EndFrame(_config, _gu, _screen);
                    frameIndex++;
                }
            }
            catch
            {
                faulted = true;

                throw;
            }
            finally
            {
                try
                {
                    if (unloadEligible)
                    {
                        try
                        {
                            OnUnload();
                        }
                        catch
                        {
                            if (!faulted)
                            {
                                faulted = true;

                                throw;
                            }
                        }
                    }
                }
                finally
                {
                    TearDown(backend, !faulted);
                }
            }
        }

        #endregion

        #region Private Methods

        private void TearDown(PspAppBackend backend, bool cleanExit)
        {
            try
            {
                try
                {
                    _gu?.Dispose();
                }
                finally
                {
                    _arena?.Dispose();
                }
            }
            finally
            {
                _gu = null;
                _screen = null;
                _gamePad = null;
                _arena = null;
                _isRunning = false;

                backend.Shutdown(_config, cleanExit);
            }
        }

        #endregion
    }
}
