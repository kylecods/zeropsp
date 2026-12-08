using System;

using ZeroPsp.Core;
using ZeroPsp.Sys;

namespace DebugConsole
{
    /// <summary>
    /// Selects how the user composes and invokes commands while the debug console is open.
    /// </summary>
    /// <remarks>
    /// Switch between modes at runtime by pressing <see cref="PspCtrlButtons.Square"/>.
    /// </remarks>
    public enum ConsoleInputMode
    {
        /// <summary>
        /// Quick-command picker with D-Pad command/argument selection and single-press execution.
        /// </summary>
        Palette = 0,

        /// <summary>
        /// Free-form 5-row on-screen keyboard with command history recall.
        /// </summary>
        Keyboard = 1
    }

    /// <summary>
    /// Interactive Quake-style PSP debug console with text command parsing, command history, quick-command palette, on-screen keyboard, and <see cref="DebugScreen"/> renderer.
    /// </summary>
    /// <remarks>
    /// Decoupled from PSP graphics hardware so every command, input action, and rendered character cell can be verified deterministically on the host as well as on PSP hardware.
    /// </remarks>
    public sealed class DebugConsoleEngine
    {
        #region Fields

        /// <summary>
        /// Number of log lines displayed simultaneously inside the console viewport.
        /// </summary>
        public const int LogViewportRows = 15;

        /// <summary>
        /// Maximum number of characters allowed in the editable command input line.
        /// </summary>
        public const int MaxInputLength = 54;

        private const int ActionClear = 2;
        private const int ActionDelete = 1;
        private const int ActionRowIndex = 4;
        private const int ActionRun = 3;
        private const int ActionSpace = 0;
        private const uint ColorAccentBg = 0xE8583818u;
        private const uint ColorCommandText = 0xFFFFFF40u;
        private const uint ColorConsoleBg = 0xCC1C1410u;
        private const uint ColorErrorText = 0xFF6068FFu;
        private const uint ColorHeaderBg = 0xE83A2618u;
        private const uint ColorHeaderText = 0xFFFFFFFFu;
        private const uint ColorInfoText = 0xFFE6E6E6u;
        private const uint ColorKeySelectedBg = 0xFF28B8F8u;
        private const uint ColorKeySelectedFg = 0xFF101010u;
        private const uint ColorMutedText = 0xFFA8B4C0u;
        private const uint ColorOverlayBg = 0x98000000u;
        private const uint ColorPromptBg = 0xE0261C14u;
        private const uint ColorPromptText = 0xFF70FFFFu;
        private const uint ColorSuccessText = 0xFF68FF88u;
        private const int HistoryCapacity = 16;
        private const int KeyboardRowCount = 5;
        private const int PaletteViewportRows = 7;
        private const int ScreenWidthChars = 60;

        private static readonly string[] KeyboardActionLabels =
        [
            "SPC",
            "DEL",
            "CLR",
            "RUN"
        ];

        private static readonly string[] KeyboardRows =
        [
            "1234567890",
            "qwertyuiop",
            "asdfghjkl-",
            "zxcvbnm.#_"
        ];

        private static readonly PaletteEntry[] PaletteEntries =
        [
            new PaletteEntry("overlay", ["toggle", "off", "on", ""], "Toggle or set debug overlay"),
            new PaletteEntry("pause", ["toggle", "on", "off"], "Pause or resume 3D animation"),
            new PaletteEntry("shape", ["pyramid", "diamond", "triangle", "cube"], "Switch active 3D mesh"),
            new PaletteEntry("speed", ["2.5", "0.5", "-1.5", "0.0", "1.0"], "Set spin speed (rad/s)"),
            new PaletteEntry("bg", ["crimson", "forest", "amber", "slate", "black", "navy"], "Set clear color theme"),
            new PaletteEntry("status", [""], "Print live telemetry"),
            new PaletteEntry("help", ["", "overlay", "bg", "shape", "speed"], "Show available commands"),
            new PaletteEntry("echo", ["hello zero psp", "debug console ready"], "Print text to console"),
            new PaletteEntry("clear", [""], "Clear console output"),
            new PaletteEntry("reset", [""], "Restore default settings"),
            new PaletteEntry("exit", [""], "Exit application cleanly")
        ];

        private readonly char[] _historyChars;
        private int _historyCount;
        private int _historyCursor = -1;
        private readonly int[] _historyLengths;
        private int _historyWriteIndex;
        private readonly char[] _inputBuffer;
        private int _inputLength;
        private ConsoleInputMode _inputMode = ConsoleInputMode.Palette;
        private bool _isOpen;
        private int _keyCol;
        private int _keyRow;
        private readonly ConsoleLog _log;
        private readonly int[] _paletteArgIndices;
        private int _paletteIndex;
        private int _paletteScrollTop;
        private readonly ConsoleState _state;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the number of executed commands stored in the command history buffer.
        /// </summary>
        public int HistoryCount => _historyCount;

        /// <summary>
        /// Gets the active console input mode (<see cref="ConsoleInputMode.Palette"/> or <see cref="ConsoleInputMode.Keyboard"/>).
        /// </summary>
        public ConsoleInputMode InputMode => _inputMode;

        /// <summary>
        /// Gets the current text inside the editable command input line.
        /// </summary>
        public ReadOnlySpan<char> InputText => new ReadOnlySpan<char>(_inputBuffer, 0, _inputLength);

        /// <summary>
        /// Gets or sets a value indicating whether the drop-down debug console is currently visible.
        /// </summary>
        public bool IsOpen
        {
            get => _isOpen;
            set => _isOpen = value;
        }

        /// <summary>
        /// Gets the currently selected column index on the on-screen keyboard.
        /// </summary>
        public int KeyboardColumn => _keyCol;

        /// <summary>
        /// Gets the currently selected row index on the on-screen keyboard.
        /// </summary>
        public int KeyboardRow => _keyRow;

        /// <summary>
        /// Gets the ring buffer containing all logged console output lines.
        /// </summary>
        public ConsoleLog Log => _log;

        /// <summary>
        /// Gets the currently selected entry index in the quick-command palette.
        /// </summary>
        public int PaletteIndex => _paletteIndex;

        /// <summary>
        /// Gets the live application and debug overlay state controlled by this console.
        /// </summary>
        public ConsoleState State => _state;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a <see cref="DebugConsoleEngine"/> bound to <paramref name="state"/>.
        /// </summary>
        /// <param name="state">Mutable scene and debug overlay state instance.</param>
        /// <param name="logCapacity">Maximum lines retained in <see cref="Log"/> (default <c>64</c>).</param>
        /// <remarks>
        /// Pre-allocates all input, history, palette, and log buffers upfront so runtime execution performs zero heap allocations.
        /// </remarks>
        public DebugConsoleEngine(ConsoleState state, int logCapacity = 64)
        {
            ArgumentNullException.ThrowIfNull(state);

            _state = state;
            _log = new ConsoleLog(logCapacity);
            _inputBuffer = new char[MaxInputLength];
            _historyChars = new char[HistoryCapacity * MaxInputLength];
            _historyLengths = new int[HistoryCapacity];
            _paletteArgIndices = new int[PaletteEntries.Length];

            _log.AppendLine("ZeroPsp Debug Console ready.", ConsoleLogKind.Success);
            _log.AppendLine("Use X to run a command, SQ for keyboard, or type 'help'.", ConsoleLogKind.Info);
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Parses and executes a single debug console command line against <see cref="State"/> and logs the result.
        /// </summary>
        /// <param name="commandLine">Command line text (for example <c>"overlay off"</c> or <c>"bg crimson"</c>).</param>
        /// <returns>
        /// <see langword="true"/> if the command was recognized and succeeded; otherwise, <see langword="false"/>.
        /// </returns>
        /// <example>
        /// <code>
        /// ConsoleState state = new();
        /// DebugConsoleEngine console = new(state);
        /// console.Execute("overlay off");
        /// console.Execute("speed 2.5");
        /// </code>
        /// </example>
        /// <remarks>
        /// Command matching is ASCII case-insensitive and echoes the executed command into <see cref="Log"/> (except for <c>clear</c>, which clears the log).
        /// </remarks>
        public bool Execute(ReadOnlySpan<char> commandLine)
        {
            ReadOnlySpan<char> trimmed = CommandText.Trim(commandLine);

            if (trimmed.IsEmpty)
            {
                return false;
            }

            RecordHistory(trimmed);

            ReadOnlySpan<char> remaining = trimmed;
            ReadOnlySpan<char> verb = CommandText.ReadNextToken(ref remaining);

            if (CommandText.EqualsIgnoreCase(verb, "clear"))
            {
                if (!remaining.IsEmpty)
                {
                    EchoCommand(trimmed);
                    _log.AppendLine("Usage: clear", ConsoleLogKind.Error);

                    return false;
                }

                _log.Clear();

                return true;
            }

            EchoCommand(trimmed);

            if (CommandText.EqualsIgnoreCase(verb, "help") || CommandText.EqualsIgnoreCase(verb, "?"))
            {
                return ExecuteHelp(remaining);
            }

            if (CommandText.EqualsIgnoreCase(verb, "overlay"))
            {
                return ExecuteOverlay(remaining);
            }

            if (CommandText.EqualsIgnoreCase(verb, "status"))
            {
                return ExecuteStatus(remaining);
            }

            if (CommandText.EqualsIgnoreCase(verb, "pause"))
            {
                return ExecutePause(remaining);
            }

            if (CommandText.EqualsIgnoreCase(verb, "resume"))
            {
                return ExecuteResume(remaining);
            }

            if (CommandText.EqualsIgnoreCase(verb, "speed"))
            {
                return ExecuteSpeed(remaining);
            }

            if (CommandText.EqualsIgnoreCase(verb, "shape"))
            {
                return ExecuteShape(remaining);
            }

            if (CommandText.EqualsIgnoreCase(verb, "bg"))
            {
                return ExecuteBackground(remaining);
            }

            if (CommandText.EqualsIgnoreCase(verb, "echo"))
            {
                return ExecuteEcho(remaining);
            }

            if (CommandText.EqualsIgnoreCase(verb, "reset"))
            {
                return ExecuteReset(remaining);
            }

            if (CommandText.EqualsIgnoreCase(verb, "exit") || CommandText.EqualsIgnoreCase(verb, "quit"))
            {
                return ExecuteExit(remaining);
            }

            Span<char> errorBuf = stackalloc char[ConsoleLog.MaxLineLength];
            int pos = 0;
            CommandText.AppendText(errorBuf, ref pos, "Unknown command '");
            CommandText.AppendText(errorBuf, ref pos, verb);
            CommandText.AppendText(errorBuf, ref pos, "'. Type 'help' for commands.");
            _log.AppendLine(errorBuf.Slice(0, pos), ConsoleLogKind.Error);

            return false;
        }

        /// <summary>
        /// Formats the currently highlighted quick-command palette entry (command and selected argument) into <paramref name="destination"/>.
        /// </summary>
        /// <param name="destination">Destination character buffer.</param>
        /// <returns>
        /// Number of characters written to <paramref name="destination"/>.
        /// </returns>
        /// <remarks>
        /// Omits trailing space when the selected palette entry has an empty argument preset.
        /// </remarks>
        public int FormatActivePaletteCommand(Span<char> destination)
        {
            return FormatPaletteEntry(_paletteIndex, destination);
        }

        /// <summary>
        /// Processes controller button edges for toggling the console, navigating the palette or keyboard, recalling history, and running commands.
        /// </summary>
        /// <param name="gamePad">Active <see cref="GamePad"/> polled for the current frame.</param>
        /// <remarks>
        /// <see cref="PspCtrlButtons.Select"/> opens or closes the console at any time; other buttons are consumed only while <see cref="IsOpen"/> is <see langword="true"/>.
        /// </remarks>
        public void HandleInput(GamePad gamePad)
        {
            ArgumentNullException.ThrowIfNull(gamePad);

            if (gamePad.WasPressed(PspCtrlButtons.Select))
            {
                _isOpen = !_isOpen;

                return;
            }

            if (!_isOpen)
            {
                return;
            }

            if (gamePad.WasPressed(PspCtrlButtons.Square))
            {
                _inputMode = _inputMode == ConsoleInputMode.Palette
                    ? ConsoleInputMode.Keyboard
                    : ConsoleInputMode.Palette;

                return;
            }

            if (_inputMode == ConsoleInputMode.Palette)
            {
                HandlePaletteInput(gamePad);
            }
            else
            {
                HandleKeyboardInput(gamePad);
            }
        }

        /// <summary>
        /// Renders the debug telemetry overlay (when enabled) and the interactive debug console (when open) onto <paramref name="screen"/>.
        /// </summary>
        /// <param name="screen">Target <see cref="DebugScreen"/> instance.</param>
        /// <remarks>
        /// Always clears <paramref name="screen"/> first so disabling the overlay or closing the console leaves no stale cells on the framebuffer.
        /// </remarks>
        public void Render(DebugScreen screen)
        {
            ArgumentNullException.ThrowIfNull(screen);

            screen.SetBackgroundColor(0xFF000000u);
            screen.Clear();

            if (_state.OverlayEnabled)
            {
                RenderOverlayHud(screen);
            }

            if (_isOpen)
            {
                RenderConsolePanel(screen);
            }
        }

        /// <summary>
        /// Sets the active input mode explicitly.
        /// </summary>
        /// <param name="mode">Target input mode.</param>
        /// <remarks>
        /// Useful for programmatic initialization or host-side testing.
        /// </remarks>
        public void SetInputMode(ConsoleInputMode mode)
        {
            _inputMode = mode;
        }

        #endregion

        #region Private Methods

        private void ActivateKeyboardKey()
        {
            if (_keyRow < ActionRowIndex)
            {
                char ch = KeyboardRows[_keyRow][_keyCol];
                AppendInputChar(ch);

                return;
            }

            switch (_keyCol)
            {
                case ActionSpace:
                    AppendInputChar(' ');

                    break;

                case ActionDelete:
                    DeleteLastInputChar();

                    break;

                case ActionClear:
                    _inputLength = 0;
                    _historyCursor = -1;

                    break;

                case ActionRun:
                    SubmitInputBuffer();

                    break;
            }
        }

        private void AppendInputChar(char ch)
        {
            if (_inputLength < MaxInputLength)
            {
                _inputBuffer[_inputLength] = ch;
                _inputLength++;
                _historyCursor = -1;
            }
        }

        private void DeleteLastInputChar()
        {
            if (_inputLength > 0)
            {
                _inputLength--;
                _historyCursor = -1;
            }
        }

        private void EchoCommand(ReadOnlySpan<char> command)
        {
            Span<char> line = stackalloc char[ConsoleLog.MaxLineLength];
            int pos = 0;
            CommandText.AppendText(line, ref pos, "> ");
            CommandText.AppendText(line, ref pos, command);
            _log.AppendLine(line.Slice(0, pos), ConsoleLogKind.Command);
        }

        private bool ExecuteBackground(ReadOnlySpan<char> arguments)
        {
            ReadOnlySpan<char> token = CommandText.ReadNextToken(ref arguments);

            if (token.IsEmpty)
            {
                Span<char> infoBuf = stackalloc char[ConsoleLog.MaxLineLength];
                int infoPos = 0;
                CommandText.AppendText(infoBuf, ref infoPos, "Background: ");
                CommandText.AppendText(infoBuf, ref infoPos, _state.BackgroundName);
                CommandText.AppendText(infoBuf, ref infoPos, " (");
                CommandText.AppendRgbHex(infoBuf, ref infoPos, _state.BackgroundColor);
                CommandText.AppendChar(infoBuf, ref infoPos, ')');
                _log.AppendLine(infoBuf.Slice(0, infoPos), ConsoleLogKind.Info);

                return true;
            }

            if (!arguments.IsEmpty || !ConsoleState.TryResolveBackground(token, out uint abgrColor, out string canonicalName))
            {
                _log.AppendLine("Usage: bg <navy|crimson|forest|amber|slate|black|#RRGGBB>", ConsoleLogKind.Error);

                return false;
            }

            _state.BackgroundColor = abgrColor;
            _state.BackgroundName = canonicalName;

            Span<char> buf = stackalloc char[ConsoleLog.MaxLineLength];
            int pos = 0;
            CommandText.AppendText(buf, ref pos, "Background set to ");
            CommandText.AppendText(buf, ref pos, canonicalName);
            CommandText.AppendText(buf, ref pos, " (");
            CommandText.AppendRgbHex(buf, ref pos, abgrColor);
            CommandText.AppendChar(buf, ref pos, ')');
            _log.AppendLine(buf.Slice(0, pos), ConsoleLogKind.Success);

            return true;
        }

        private bool ExecuteEcho(ReadOnlySpan<char> arguments)
        {
            ReadOnlySpan<char> message = CommandText.Trim(arguments);

            if (message.IsEmpty)
            {
                _log.AppendLine("Usage: echo <message>", ConsoleLogKind.Error);

                return false;
            }

            _log.AppendLine(message, ConsoleLogKind.Info);

            return true;
        }

        private bool ExecuteExit(ReadOnlySpan<char> arguments)
        {
            if (!arguments.IsEmpty)
            {
                _log.AppendLine("Usage: exit", ConsoleLogKind.Error);

                return false;
            }

            _state.ExitRequested = true;
            _log.AppendLine("Exiting application...", ConsoleLogKind.Success);

            return true;
        }

        private bool ExecuteHelp(ReadOnlySpan<char> arguments)
        {
            ReadOnlySpan<char> topic = CommandText.ReadNextToken(ref arguments);

            if (topic.IsEmpty)
            {
                _log.AppendLine("Commands (type 'help <cmd>' for details):", ConsoleLogKind.Info);
                _log.AppendLine("  overlay [on|off|toggle]  Toggle debug overlay HUD", ConsoleLogKind.Info);
                _log.AppendLine("  status                   Show live app telemetry", ConsoleLogKind.Info);
                _log.AppendLine("  pause [on|off|toggle]    Pause or resume animation", ConsoleLogKind.Info);
                _log.AppendLine("  resume                   Resume animation", ConsoleLogKind.Info);
                _log.AppendLine("  speed [rad/s]            Get/set spin speed", ConsoleLogKind.Info);
                _log.AppendLine("  shape [name]             cube|pyramid|diamond|triangle", ConsoleLogKind.Info);
                _log.AppendLine("  bg [theme|#RRGGBB]       Set clear color", ConsoleLogKind.Info);
                _log.AppendLine("  echo <text>              Print text to console", ConsoleLogKind.Info);
                _log.AppendLine("  clear | reset | exit     Clear log, reset, or quit", ConsoleLogKind.Info);

                return true;
            }

            if (!arguments.IsEmpty)
            {
                _log.AppendLine("Usage: help [command]", ConsoleLogKind.Error);

                return false;
            }

            if (CommandText.EqualsIgnoreCase(topic, "overlay"))
            {
                _log.AppendLine("overlay [on|off|toggle] - Show or hide top debug HUD.", ConsoleLogKind.Info);

                return true;
            }

            if (CommandText.EqualsIgnoreCase(topic, "status"))
            {
                _log.AppendLine("status - Print overlay, scene, FPS, and arena metrics.", ConsoleLogKind.Info);

                return true;
            }

            if (CommandText.EqualsIgnoreCase(topic, "pause") || CommandText.EqualsIgnoreCase(topic, "resume"))
            {
                _log.AppendLine("pause [on|off|toggle] | resume - Control 3D rotation.", ConsoleLogKind.Info);

                return true;
            }

            if (CommandText.EqualsIgnoreCase(topic, "speed"))
            {
                _log.AppendLine("speed [value] - Set rotation rad/s (-20.0 to 20.0).", ConsoleLogKind.Info);

                return true;
            }

            if (CommandText.EqualsIgnoreCase(topic, "shape"))
            {
                _log.AppendLine("shape [cube|pyramid|diamond|triangle] - Switch 3D mesh.", ConsoleLogKind.Info);

                return true;
            }

            if (CommandText.EqualsIgnoreCase(topic, "bg"))
            {
                _log.AppendLine("bg [navy|crimson|forest|amber|slate|black|#RRGGBB]", ConsoleLogKind.Info);

                return true;
            }

            if (CommandText.EqualsIgnoreCase(topic, "echo"))
            {
                _log.AppendLine("echo <message> - Write a custom line to the log.", ConsoleLogKind.Info);

                return true;
            }

            if (CommandText.EqualsIgnoreCase(topic, "clear"))
            {
                _log.AppendLine("clear - Erase all output lines from the console log.", ConsoleLogKind.Info);

                return true;
            }

            if (CommandText.EqualsIgnoreCase(topic, "reset"))
            {
                _log.AppendLine("reset - Restore default overlay and scene settings.", ConsoleLogKind.Info);

                return true;
            }

            if (CommandText.EqualsIgnoreCase(topic, "exit") || CommandText.EqualsIgnoreCase(topic, "quit"))
            {
                _log.AppendLine("exit | quit - Request clean PSP application shutdown.", ConsoleLogKind.Info);

                return true;
            }

            Span<char> err = stackalloc char[ConsoleLog.MaxLineLength];
            int pos = 0;
            CommandText.AppendText(err, ref pos, "No help available for '");
            CommandText.AppendText(err, ref pos, topic);
            CommandText.AppendText(err, ref pos, "'.");
            _log.AppendLine(err.Slice(0, pos), ConsoleLogKind.Error);

            return false;
        }

        private bool ExecuteOverlay(ReadOnlySpan<char> arguments)
        {
            ReadOnlySpan<char> arg = CommandText.ReadNextToken(ref arguments);

            if (arg.IsEmpty)
            {
                _log.AppendLine(
                    _state.OverlayEnabled
                        ? "Debug overlay is ON (use: overlay on|off|toggle)"
                        : "Debug overlay is OFF (use: overlay on|off|toggle)",
                    ConsoleLogKind.Info);

                return true;
            }

            if (!arguments.IsEmpty)
            {
                _log.AppendLine("Usage: overlay [on|off|toggle]", ConsoleLogKind.Error);

                return false;
            }

            if (CommandText.EqualsIgnoreCase(arg, "on") || CommandText.EqualsIgnoreCase(arg, "1") || CommandText.EqualsIgnoreCase(arg, "true"))
            {
                _state.OverlayEnabled = true;
            }
            else if (CommandText.EqualsIgnoreCase(arg, "off") || CommandText.EqualsIgnoreCase(arg, "0") || CommandText.EqualsIgnoreCase(arg, "false"))
            {
                _state.OverlayEnabled = false;
            }
            else if (CommandText.EqualsIgnoreCase(arg, "toggle"))
            {
                _state.OverlayEnabled = !_state.OverlayEnabled;
            }
            else
            {
                _log.AppendLine("Usage: overlay [on|off|toggle]", ConsoleLogKind.Error);

                return false;
            }

            _log.AppendLine(_state.OverlayEnabled ? "Debug overlay: ON" : "Debug overlay: OFF", ConsoleLogKind.Success);

            return true;
        }

        private bool ExecutePause(ReadOnlySpan<char> arguments)
        {
            ReadOnlySpan<char> arg = CommandText.ReadNextToken(ref arguments);

            if (!arguments.IsEmpty)
            {
                _log.AppendLine("Usage: pause [on|off|toggle]", ConsoleLogKind.Error);

                return false;
            }

            if (arg.IsEmpty || CommandText.EqualsIgnoreCase(arg, "toggle"))
            {
                _state.Paused = !_state.Paused;
            }
            else if (CommandText.EqualsIgnoreCase(arg, "on") || CommandText.EqualsIgnoreCase(arg, "1") || CommandText.EqualsIgnoreCase(arg, "true"))
            {
                _state.Paused = true;
            }
            else if (CommandText.EqualsIgnoreCase(arg, "off") || CommandText.EqualsIgnoreCase(arg, "0") || CommandText.EqualsIgnoreCase(arg, "false"))
            {
                _state.Paused = false;
            }
            else
            {
                _log.AppendLine("Usage: pause [on|off|toggle]", ConsoleLogKind.Error);

                return false;
            }

            _log.AppendLine(_state.Paused ? "Scene animation: PAUSED" : "Scene animation: RUNNING", ConsoleLogKind.Success);

            return true;
        }

        private bool ExecuteReset(ReadOnlySpan<char> arguments)
        {
            if (!arguments.IsEmpty)
            {
                _log.AppendLine("Usage: reset", ConsoleLogKind.Error);

                return false;
            }

            _state.Reset();
            _log.AppendLine("Scene and overlay settings restored to defaults.", ConsoleLogKind.Success);

            return true;
        }

        private bool ExecuteResume(ReadOnlySpan<char> arguments)
        {
            if (!arguments.IsEmpty)
            {
                _log.AppendLine("Usage: resume", ConsoleLogKind.Error);

                return false;
            }

            _state.Paused = false;
            _log.AppendLine("Scene animation: RUNNING", ConsoleLogKind.Success);

            return true;
        }

        private bool ExecuteShape(ReadOnlySpan<char> arguments)
        {
            ReadOnlySpan<char> token = CommandText.ReadNextToken(ref arguments);

            if (token.IsEmpty)
            {
                Span<char> info = stackalloc char[ConsoleLog.MaxLineLength];
                int infoPos = 0;
                CommandText.AppendText(info, ref infoPos, "Active shape: ");
                CommandText.AppendText(info, ref infoPos, ConsoleState.GetShapeName(_state.Shape));
                CommandText.AppendText(info, ref infoPos, " (cube|pyramid|diamond|triangle)");
                _log.AppendLine(info.Slice(0, infoPos), ConsoleLogKind.Info);

                return true;
            }

            if (!arguments.IsEmpty || !ConsoleState.TryResolveShape(token, out SceneShape shape))
            {
                _log.AppendLine("Usage: shape [cube|pyramid|diamond|triangle]", ConsoleLogKind.Error);

                return false;
            }

            _state.Shape = shape;

            Span<char> buf = stackalloc char[ConsoleLog.MaxLineLength];
            int pos = 0;
            CommandText.AppendText(buf, ref pos, "Active shape: ");
            CommandText.AppendText(buf, ref pos, ConsoleState.GetShapeName(shape));
            _log.AppendLine(buf.Slice(0, pos), ConsoleLogKind.Success);

            return true;
        }

        private bool ExecuteSpeed(ReadOnlySpan<char> arguments)
        {
            ReadOnlySpan<char> token = CommandText.ReadNextToken(ref arguments);

            if (token.IsEmpty)
            {
                Span<char> info = stackalloc char[ConsoleLog.MaxLineLength];
                int infoPos = 0;
                CommandText.AppendText(info, ref infoPos, "Rotation speed: ");
                CommandText.AppendFloatFixed(info, ref infoPos, _state.RotationSpeed, decimals: 2);
                CommandText.AppendText(info, ref infoPos, " rad/s");
                _log.AppendLine(info.Slice(0, infoPos), ConsoleLogKind.Info);

                return true;
            }

            if (!arguments.IsEmpty || !CommandText.TryParseFloat(token, out float speed) || MathF.Abs(speed) > ConsoleState.MaxRotationSpeed)
            {
                _log.AppendLine("Usage: speed [-20.0..20.0]", ConsoleLogKind.Error);

                return false;
            }

            _state.RotationSpeed = speed;

            Span<char> buf = stackalloc char[ConsoleLog.MaxLineLength];
            int pos = 0;
            CommandText.AppendText(buf, ref pos, "Rotation speed set to ");
            CommandText.AppendFloatFixed(buf, ref pos, speed, decimals: 2);
            CommandText.AppendText(buf, ref pos, " rad/s");
            _log.AppendLine(buf.Slice(0, pos), ConsoleLogKind.Success);

            return true;
        }

        private bool ExecuteStatus(ReadOnlySpan<char> arguments)
        {
            if (!arguments.IsEmpty)
            {
                _log.AppendLine("Usage: status", ConsoleLogKind.Error);

                return false;
            }

            Span<char> line = stackalloc char[ConsoleLog.MaxLineLength];

            int pos = 0;
            CommandText.AppendText(line, ref pos, "Overlay: ");
            CommandText.AppendText(line, ref pos, _state.OverlayEnabled ? "ON" : "OFF");
            CommandText.AppendText(line, ref pos, " | Anim: ");
            CommandText.AppendText(line, ref pos, _state.Paused ? "PAUSED" : "RUNNING");
            CommandText.AppendText(line, ref pos, " | Shape: ");
            CommandText.AppendText(line, ref pos, ConsoleState.GetShapeName(_state.Shape));
            _log.AppendLine(line.Slice(0, pos), ConsoleLogKind.Info);

            pos = 0;
            CommandText.AppendText(line, ref pos, "Speed: ");
            CommandText.AppendFloatFixed(line, ref pos, _state.RotationSpeed, decimals: 2);
            CommandText.AppendText(line, ref pos, " rad/s | BG: ");
            CommandText.AppendText(line, ref pos, _state.BackgroundName);
            CommandText.AppendText(line, ref pos, " (");
            CommandText.AppendRgbHex(line, ref pos, _state.BackgroundColor);
            CommandText.AppendChar(line, ref pos, ')');
            _log.AppendLine(line.Slice(0, pos), ConsoleLogKind.Info);

            pos = 0;
            CommandText.AppendText(line, ref pos, "Frame: ");
            CommandText.AppendUInt64(line, ref pos, _state.FrameIndex);
            CommandText.AppendText(line, ref pos, " | FPS: ");
            CommandText.AppendFloatFixed(line, ref pos, _state.Fps, decimals: 1);
            CommandText.AppendText(line, ref pos, " | Arena: ");
            CommandText.AppendUInt64(line, ref pos, (ulong)_state.ArenaUsed);
            CommandText.AppendChar(line, ref pos, '/');
            CommandText.AppendUInt64(line, ref pos, (ulong)_state.ArenaCapacity);
            _log.AppendLine(line.Slice(0, pos), ConsoleLogKind.Info);

            return true;
        }

        private int FormatPaletteEntry(int entryIndex, Span<char> destination)
        {
            PaletteEntry entry = PaletteEntries[entryIndex];
            string arg = entry.Arguments[_paletteArgIndices[entryIndex]];
            int pos = 0;
            CommandText.AppendText(destination, ref pos, entry.Command);

            if (arg.Length > 0)
            {
                CommandText.AppendChar(destination, ref pos, ' ');
                CommandText.AppendText(destination, ref pos, arg);
            }

            return pos;
        }

        private static uint GetLogColor(ConsoleLogKind kind)
        {
            return kind switch
            {
                ConsoleLogKind.Command => ColorCommandText,
                ConsoleLogKind.Success => ColorSuccessText,
                ConsoleLogKind.Error => ColorErrorText,
                _ => ColorInfoText
            };
        }

        private static int GetRowKeyCount(int row)
        {
            return row == ActionRowIndex ? KeyboardActionLabels.Length : KeyboardRows[row].Length;
        }

        private void HandleKeyboardInput(GamePad gamePad)
        {
            if (gamePad.WasPressed(PspCtrlButtons.Up))
            {
                _keyRow = (_keyRow + KeyboardRowCount - 1) % KeyboardRowCount;
                _keyCol = Math.Min(_keyCol, GetRowKeyCount(_keyRow) - 1);
            }
            else if (gamePad.WasPressed(PspCtrlButtons.Down))
            {
                _keyRow = (_keyRow + 1) % KeyboardRowCount;
                _keyCol = Math.Min(_keyCol, GetRowKeyCount(_keyRow) - 1);
            }

            int rowLen = GetRowKeyCount(_keyRow);

            if (gamePad.WasPressed(PspCtrlButtons.Left))
            {
                _keyCol = (_keyCol + rowLen - 1) % rowLen;
            }
            else if (gamePad.WasPressed(PspCtrlButtons.Right))
            {
                _keyCol = (_keyCol + 1) % rowLen;
            }

            if (gamePad.WasPressed(PspCtrlButtons.Cross))
            {
                ActivateKeyboardKey();
            }
            else if (gamePad.WasPressed(PspCtrlButtons.Circle))
            {
                DeleteLastInputChar();
            }
            else if (gamePad.WasPressed(PspCtrlButtons.Triangle))
            {
                SubmitInputBuffer();
            }
            else if (gamePad.WasPressed(PspCtrlButtons.LTrigger))
            {
                NavigateHistory(older: true);
            }
            else if (gamePad.WasPressed(PspCtrlButtons.RTrigger))
            {
                NavigateHistory(older: false);
            }
        }

        private void HandlePaletteInput(GamePad gamePad)
        {
            int entryCount = PaletteEntries.Length;

            if (gamePad.WasPressed(PspCtrlButtons.Up))
            {
                _paletteIndex = (_paletteIndex + entryCount - 1) % entryCount;
                UpdatePaletteScroll();
            }
            else if (gamePad.WasPressed(PspCtrlButtons.Down))
            {
                _paletteIndex = (_paletteIndex + 1) % entryCount;
                UpdatePaletteScroll();
            }

            string[] args = PaletteEntries[_paletteIndex].Arguments;

            if (args.Length > 1)
            {
                if (gamePad.WasPressed(PspCtrlButtons.Left))
                {
                    _paletteArgIndices[_paletteIndex] = (_paletteArgIndices[_paletteIndex] + args.Length - 1) % args.Length;
                }
                else if (gamePad.WasPressed(PspCtrlButtons.Right))
                {
                    _paletteArgIndices[_paletteIndex] = (_paletteArgIndices[_paletteIndex] + 1) % args.Length;
                }
            }

            if (gamePad.WasPressed(PspCtrlButtons.LTrigger))
            {
                _log.Scroll(deltaLines: 4, visibleRows: LogViewportRows);
            }
            else if (gamePad.WasPressed(PspCtrlButtons.RTrigger))
            {
                _log.Scroll(deltaLines: -4, visibleRows: LogViewportRows);
            }

            if (gamePad.WasPressed(PspCtrlButtons.Cross))
            {
                Span<char> cmdBuf = stackalloc char[MaxInputLength];
                int len = FormatActivePaletteCommand(cmdBuf);
                _ = Execute(cmdBuf.Slice(0, len));
            }
            else if (gamePad.WasPressed(PspCtrlButtons.Triangle))
            {
                _inputLength = FormatActivePaletteCommand(_inputBuffer);
                _historyCursor = -1;
                _inputMode = ConsoleInputMode.Keyboard;
            }
        }

        private void LoadHistoryEntry(int indexFromNewest)
        {
            int latestSlot = (_historyWriteIndex + HistoryCapacity - 1) % HistoryCapacity;
            int slot = (latestSlot + HistoryCapacity - indexFromNewest) % HistoryCapacity;
            int len = _historyLengths[slot];
            _historyChars.AsSpan(slot * MaxInputLength, len).CopyTo(_inputBuffer.AsSpan(0, len));
            _inputLength = len;
        }

        private void NavigateHistory(bool older)
        {
            if (_historyCount == 0)
            {
                return;
            }

            if (older)
            {
                int next = _historyCursor + 1;

                if (next < _historyCount)
                {
                    _historyCursor = next;
                    LoadHistoryEntry(_historyCursor);
                }

                return;
            }

            if (_historyCursor > 0)
            {
                _historyCursor--;
                LoadHistoryEntry(_historyCursor);
            }
            else if (_historyCursor == 0)
            {
                _historyCursor = -1;
                _inputLength = 0;
            }
        }

        private void RecordHistory(ReadOnlySpan<char> command)
        {
            int len = Math.Min(command.Length, MaxInputLength);
            int slot = _historyWriteIndex;
            command.Slice(0, len).CopyTo(_historyChars.AsSpan(slot * MaxInputLength, len));
            _historyLengths[slot] = len;
            _historyWriteIndex = (_historyWriteIndex + 1) % HistoryCapacity;

            if (_historyCount < HistoryCapacity)
            {
                _historyCount++;
            }

            _historyCursor = -1;
        }

        private void RenderConsolePanel(DebugScreen screen)
        {
            Span<char> rowBuf = stackalloc char[ScreenWidthChars];

            int pos = 0;
            CommandText.AppendText(
                rowBuf,
                ref pos,
                _inputMode == ConsoleInputMode.Palette
                    ? " DEBUG CONSOLE [PALETTE]   SEL:Close  SQ:Keyboard"
                    : " DEBUG CONSOLE [KEYBOARD]  SEL:Close  SQ:Palette");

            if (_log.ScrollOffset > 0)
            {
                CommandText.AppendText(rowBuf, ref pos, "  +");
                CommandText.AppendInt32(rowBuf, ref pos, _log.ScrollOffset);
            }

            WritePaddedRow(screen, 5, rowBuf.Slice(0, pos), ColorHeaderText, ColorHeaderBg);

            int totalLines = _log.Count;
            int endExclusive = Math.Max(0, totalLines - _log.ScrollOffset);
            int startIndex = Math.Max(0, endExclusive - LogViewportRows);

            for (int rowOffset = 0; rowOffset < LogViewportRows; rowOffset++)
            {
                int lineIndex = startIndex + rowOffset;

                if (lineIndex < endExclusive)
                {
                    ReadOnlySpan<char> text = _log.GetLine(lineIndex, out ConsoleLogKind kind);
                    pos = 0;
                    CommandText.AppendChar(rowBuf, ref pos, ' ');
                    CommandText.AppendText(rowBuf, ref pos, text);
                    WritePaddedRow(screen, 6 + rowOffset, rowBuf.Slice(0, pos), GetLogColor(kind), ColorConsoleBg);
                }
                else
                {
                    WritePaddedRow(screen, 6 + rowOffset, ReadOnlySpan<char>.Empty, ColorInfoText, ColorConsoleBg);
                }
            }

            rowBuf.Fill('-');
            WritePaddedRow(screen, 21, rowBuf, ColorMutedText, ColorConsoleBg);

            pos = 0;
            CommandText.AppendText(rowBuf, ref pos, " > ");

            if (_inputMode == ConsoleInputMode.Palette)
            {
                Span<char> paletteCmd = stackalloc char[MaxInputLength];
                int cmdLen = FormatActivePaletteCommand(paletteCmd);
                CommandText.AppendText(rowBuf, ref pos, paletteCmd.Slice(0, cmdLen));
            }
            else
            {
                CommandText.AppendText(rowBuf, ref pos, InputText);
                CommandText.AppendChar(rowBuf, ref pos, '_');
            }

            WritePaddedRow(screen, 22, rowBuf.Slice(0, pos), ColorPromptText, ColorPromptBg);

            if (_inputMode == ConsoleInputMode.Palette)
            {
                RenderPaletteBody(screen, rowBuf);
            }
            else
            {
                RenderKeyboardBody(screen, rowBuf);
            }

            pos = 0;
            CommandText.AppendText(rowBuf, ref pos, " Overlay:");
            CommandText.AppendText(rowBuf, ref pos, _state.OverlayEnabled ? "ON " : "OFF");
            CommandText.AppendText(rowBuf, ref pos, "  Anim:");
            CommandText.AppendText(rowBuf, ref pos, _state.Paused ? "PAUSED " : "RUNNING");
            CommandText.AppendText(rowBuf, ref pos, "  Shape:");
            CommandText.AppendText(rowBuf, ref pos, ConsoleState.GetShapeName(_state.Shape));
            CommandText.AppendText(rowBuf, ref pos, "  Speed:");
            CommandText.AppendFloatFixed(rowBuf, ref pos, _state.RotationSpeed, decimals: 1);
            WritePaddedRow(screen, 32, rowBuf.Slice(0, pos), ColorMutedText, ColorHeaderBg);
        }

        private void RenderKeyboardBody(DebugScreen screen, Span<char> rowBuf)
        {
            WritePaddedRow(
                screen,
                23,
                " Keyboard (D-Pad:Move  X:Key  O:Del  Tri:Run  L/R:Hist)",
                ColorCommandText,
                ColorConsoleBg);

            for (int r = 0; r < ActionRowIndex; r++)
            {
                int screenRow = 24 + r;
                WritePaddedRow(screen, screenRow, ReadOnlySpan<char>.Empty, ColorInfoText, ColorConsoleBg);
                string keys = KeyboardRows[r];

                for (int c = 0; c < keys.Length; c++)
                {
                    bool selected = _keyRow == r && _keyCol == c;
                    screen.SetCursor(4 + (c * 5), screenRow);
                    screen.SetTextColor(selected ? ColorKeySelectedFg : ColorInfoText);
                    screen.SetBackgroundColor(selected ? ColorKeySelectedBg : ColorConsoleBg);
                    screen.Write(' ');
                    screen.Write(selected ? '[' : ' ');
                    screen.Write(keys[c]);
                    screen.Write(selected ? ']' : ' ');
                    screen.Write(' ');
                }
            }

            int actionScreenRow = 24 + ActionRowIndex;
            WritePaddedRow(screen, actionScreenRow, ReadOnlySpan<char>.Empty, ColorInfoText, ColorConsoleBg);

            for (int c = 0; c < KeyboardActionLabels.Length; c++)
            {
                bool selected = _keyRow == ActionRowIndex && _keyCol == c;
                screen.SetCursor(4 + (c * 13), actionScreenRow);
                screen.SetTextColor(selected ? ColorKeySelectedFg : ColorPromptText);
                screen.SetBackgroundColor(selected ? ColorKeySelectedBg : ColorHeaderBg);
                screen.Write(' ');
                screen.Write(selected ? '[' : ' ');
                screen.Write(KeyboardActionLabels[c]);
                screen.Write(selected ? ']' : ' ');
                screen.Write(' ');
            }

            WritePaddedRow(screen, 29, ReadOnlySpan<char>.Empty, ColorInfoText, ColorConsoleBg);

            int pos = 0;
            CommandText.AppendText(rowBuf, ref pos, " History: ");
            CommandText.AppendInt32(rowBuf, ref pos, _historyCount);
            CommandText.AppendText(rowBuf, ref pos, " saved   Buffer: ");
            CommandText.AppendInt32(rowBuf, ref pos, _inputLength);
            CommandText.AppendChar(rowBuf, ref pos, '/');
            CommandText.AppendInt32(rowBuf, ref pos, MaxInputLength);
            WritePaddedRow(screen, 30, rowBuf.Slice(0, pos), ColorMutedText, ColorConsoleBg);

            WritePaddedRow(
                screen,
                31,
                " Try: overlay off | shape diamond | bg #183048 | help",
                ColorMutedText,
                ColorConsoleBg);
        }

        private void RenderOverlayHud(DebugScreen screen)
        {
            Span<char> rowBuf = stackalloc char[ScreenWidthChars];

            int pos = 0;
            CommandText.AppendText(rowBuf, ref pos, "ZeroPsp Debug Overlay | FPS: ");
            CommandText.AppendFloatFixed(rowBuf, ref pos, _state.Fps, decimals: 1);
            CommandText.AppendText(rowBuf, ref pos, " | Frame: ");
            CommandText.AppendUInt64(rowBuf, ref pos, _state.FrameIndex);
            WritePaddedRow(screen, 0, rowBuf.Slice(0, pos), ColorCommandText, ColorOverlayBg);

            pos = 0;
            CommandText.AppendText(rowBuf, ref pos, "Shape: ");
            CommandText.AppendText(rowBuf, ref pos, ConsoleState.GetShapeName(_state.Shape));
            CommandText.AppendText(rowBuf, ref pos, "  Speed: ");
            CommandText.AppendFloatFixed(rowBuf, ref pos, _state.RotationSpeed, decimals: 2);
            CommandText.AppendText(rowBuf, ref pos, " rad/s  State: ");
            CommandText.AppendText(rowBuf, ref pos, _state.Paused ? "PAUSED" : "RUNNING");
            WritePaddedRow(screen, 1, rowBuf.Slice(0, pos), ColorHeaderText, ColorOverlayBg);

            pos = 0;
            CommandText.AppendText(rowBuf, ref pos, "BG: ");
            CommandText.AppendText(rowBuf, ref pos, _state.BackgroundName);
            CommandText.AppendText(rowBuf, ref pos, " (");
            CommandText.AppendRgbHex(rowBuf, ref pos, _state.BackgroundColor);
            CommandText.AppendText(rowBuf, ref pos, ")  Arena: ");
            CommandText.AppendUInt64(rowBuf, ref pos, (ulong)_state.ArenaUsed);
            CommandText.AppendChar(rowBuf, ref pos, '/');
            CommandText.AppendUInt64(rowBuf, ref pos, (ulong)_state.ArenaCapacity);
            CommandText.AppendText(rowBuf, ref pos, " B");
            WritePaddedRow(screen, 2, rowBuf.Slice(0, pos), ColorInfoText, ColorOverlayBg);

            WritePaddedRow(
                screen,
                3,
                _isOpen
                    ? "Console: OPEN ([SELECT] Close)"
                    : "Press [SELECT] for Debug Console | [START] Exit",
                ColorMutedText,
                ColorOverlayBg);
        }

        private void RenderPaletteBody(DebugScreen screen, Span<char> rowBuf)
        {
            WritePaddedRow(
                screen,
                23,
                " Commands (Up/Dn:Cmd Lt/Rt:Arg X:Run Tri:Edit L/R:Log)",
                ColorCommandText,
                ColorConsoleBg);

            Span<char> cmdBuf = stackalloc char[MaxInputLength];

            for (int i = 0; i < PaletteViewportRows; i++)
            {
                int entryIndex = _paletteScrollTop + i;

                if (entryIndex >= PaletteEntries.Length)
                {
                    WritePaddedRow(screen, 24 + i, ReadOnlySpan<char>.Empty, ColorInfoText, ColorConsoleBg);

                    continue;
                }

                bool selected = entryIndex == _paletteIndex;
                int cmdLen = FormatPaletteEntry(entryIndex, cmdBuf);
                int pos = 0;
                CommandText.AppendText(rowBuf, ref pos, selected ? " > " : "   ");
                CommandText.AppendText(rowBuf, ref pos, cmdBuf.Slice(0, cmdLen));

                while (pos < 27)
                {
                    CommandText.AppendChar(rowBuf, ref pos, ' ');
                }

                CommandText.AppendText(rowBuf, ref pos, PaletteEntries[entryIndex].Description);
                WritePaddedRow(
                    screen,
                    24 + i,
                    rowBuf.Slice(0, pos),
                    selected ? ColorHeaderText : ColorInfoText,
                    selected ? ColorAccentBg : ColorConsoleBg);
            }

            int footerPos = 0;
            CommandText.AppendText(rowBuf, ref footerPos, " Item ");
            CommandText.AppendInt32(rowBuf, ref footerPos, _paletteIndex + 1);
            CommandText.AppendChar(rowBuf, ref footerPos, '/');
            CommandText.AppendInt32(rowBuf, ref footerPos, PaletteEntries.Length);

            string[] activeArgs = PaletteEntries[_paletteIndex].Arguments;

            if (activeArgs.Length > 1)
            {
                CommandText.AppendText(rowBuf, ref footerPos, "   Arg preset ");
                CommandText.AppendInt32(rowBuf, ref footerPos, _paletteArgIndices[_paletteIndex] + 1);
                CommandText.AppendChar(rowBuf, ref footerPos, '/');
                CommandText.AppendInt32(rowBuf, ref footerPos, activeArgs.Length);
                CommandText.AppendText(rowBuf, ref footerPos, " (Left/Right)");
            }

            WritePaddedRow(screen, 31, rowBuf.Slice(0, footerPos), ColorMutedText, ColorConsoleBg);
        }

        private void SubmitInputBuffer()
        {
            if (_inputLength == 0)
            {
                return;
            }

            Span<char> submitted = stackalloc char[MaxInputLength];
            int len = _inputLength;
            _inputBuffer.AsSpan(0, len).CopyTo(submitted);
            _inputLength = 0;
            _historyCursor = -1;

            _ = Execute(submitted.Slice(0, len));
        }

        private void UpdatePaletteScroll()
        {
            if (_paletteIndex < _paletteScrollTop)
            {
                _paletteScrollTop = _paletteIndex;
            }
            else if (_paletteIndex >= _paletteScrollTop + PaletteViewportRows)
            {
                _paletteScrollTop = _paletteIndex - PaletteViewportRows + 1;
            }
        }

        private static void WritePaddedRow(DebugScreen screen, int row, ReadOnlySpan<char> text, uint fgColor, uint bgColor)
        {
            int width = Math.Min(ScreenWidthChars, screen.Columns);
            Span<char> padded = stackalloc char[width];
            padded.Fill(' ');

            int copyLen = Math.Min(width, text.Length);

            if (copyLen > 0)
            {
                text.Slice(0, copyLen).CopyTo(padded.Slice(0, copyLen));
            }

            screen.SetCursor(0, row);
            screen.SetTextColor(fgColor);
            screen.SetBackgroundColor(bgColor);
            screen.Write(padded);
        }

        #endregion

        private readonly struct PaletteEntry
        {
            #region Fields

            public readonly string[] Arguments;
            public readonly string Command;
            public readonly string Description;

            #endregion

            #region Constructors

            public PaletteEntry(string command, string[] arguments, string description)
            {
                Command = command;
                Arguments = arguments;
                Description = description;
            }

            #endregion
        }
    }
}
