using ZeroPsp.Core;
using ZeroPsp.Sys;

[assembly: PspModule("ZeroPspApp", Attributes = 0, Major = 1, Minor = 0)]

namespace ZeroPspApp
{
    /// <summary>
    /// Safe starter PSP application using <see cref="PspApp"/> and <see cref="PspEntryPointAttribute"/>.
    /// </summary>
    /// <remarks>
    /// Exits cleanly when the user presses Start or selects Exit Game from the PSP Home menu.
    /// </remarks>
    [PspEntryPoint]
    public sealed class App : PspApp
    {
        #region Constructors

        /// <summary>
        /// Initializes a new <see cref="App"/> using the text debug screen without GE overhead.
        /// </summary>
        /// <remarks>
        /// Enable <see cref="PspAppConfig.EnableGu"/> to access hardware 3D rendering via <see cref="PspApp.Gu"/>.
        /// </remarks>
        public App()
            : base(new PspAppConfig
            {
                EnableGu = false,
                EnableDebugScreen = true,
                WaitForVblank = true
            })
        {
        }

        #endregion

        #region Protected Methods

        /// <summary>
        /// Polls input once per frame and exits when Start is pressed.
        /// </summary>
        /// <param name="frame">Per-frame timing information.</param>
        /// <remarks>
        /// Runs after hardware controller sampling on every vertical blank iteration.
        /// </remarks>
        protected override void OnFrame(PspFrameContext frame)
        {
            if (GamePad.WasPressed(PspCtrlButtons.Start))
            {
                RequestExit();
            }
        }

        /// <summary>
        /// Displays the welcome message on startup.
        /// </summary>
        /// <remarks>
        /// Called once prior to the first <see cref="OnFrame"/> invocation.
        /// </remarks>
        protected override void OnLoad()
        {
            Screen.Clear();
            Screen.WriteLine("Hello from Zero C# PSP SDK!");
            Screen.WriteLine("Press START to exit.");
        }

        #endregion
    }
}
