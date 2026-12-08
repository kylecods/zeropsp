using ZeroPsp.Core;
using ZeroPsp.Sys;

[assembly: PspModule("DebugConsole", Attributes = 0, Major = 1, Minor = 0)]

namespace DebugConsole
{
    /// <summary>
    /// Safe PlayStation Portable sample application showcasing an interactive Quake-style debug console controlling a live debug overlay and 3D GE scene.
    /// </summary>
    /// <remarks>
    /// Press <c>SELECT</c> to open or close the debug console, <c>SQUARE</c> to switch between the quick-command palette and on-screen keyboard, and <c>START</c> (when closed) or the <c>exit</c> command to exit cleanly.
    /// </remarks>
    [PspEntryPoint]
    public sealed class DebugConsoleApp : PspApp
    {
        #region Fields

        private readonly DebugConsoleEngine _console;
        private readonly SceneRenderer _renderer;
        private readonly ConsoleState _state;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new <see cref="DebugConsoleApp"/> with GU hardware rendering and <see cref="DebugScreen"/> overlay enabled.
        /// </summary>
        /// <remarks>
        /// Uses a 1 MiB user-partition arena, hardware depth buffer, and VSync frame pacing.
        /// </remarks>
        public DebugConsoleApp()
            : base(new PspAppConfig
            {
                ArenaSize = 1024u * 1024u,
                EnableDebugScreen = true,
                EnableDepthBuffer = true,
                EnableGu = true,
                WaitForVblank = true
            })
        {
            _state = new ConsoleState();
            _console = new DebugConsoleEngine(_state);
            _renderer = new SceneRenderer();
        }

        #endregion

        #region Protected Methods

        /// <summary>
        /// Updates live telemetry, processes debug console input, renders the 3D scene, and draws the optional debug overlay and console UI.
        /// </summary>
        /// <param name="frame">Frame timing snapshot for the active iteration.</param>
        /// <remarks>
        /// Calls <see cref="PspApp.RequestExit"/> when <c>exit</c>/<c>quit</c> is executed or when <c>START</c> is pressed while the console is closed.
        /// </remarks>
        protected override void OnFrame(PspFrameContext frame)
        {
            _state.UpdateTelemetry(frame.FrameIndex, frame.DeltaSeconds, frame.TotalSeconds, Arena.Used, Arena.Capacity);
            _console.HandleInput(GamePad);

            if (_state.ExitRequested || (!_console.IsOpen && GamePad.WasPressed(PspCtrlButtons.Start)))
            {
                RequestExit();

                return;
            }

            _renderer.Render(Gu, _state);
            _ = Gu.Finish(submitToHardware: true);

            if (Config.EnableDebugScreen)
            {
                _console.Render(Screen);
            }
        }

        /// <summary>
        /// Initializes 3D projection and view matrices before the first rendered frame.
        /// </summary>
        /// <remarks>
        /// Runs once after PSP display, controller, GU, and exit-callback setup finishes.
        /// </remarks>
        protected override void OnLoad()
        {
            _renderer.Initialize();
        }

        #endregion
    }
}
