using System;
using System.Runtime.InteropServices;

using ZeroPsp.Core;
using ZeroPsp.Gu;
using ZeroPsp.Gum;
using ZeroPsp.Sys;

[assembly: PspModule("HelloPsp", Attributes = 0, Major = 1, Minor = 0)]

namespace HelloPsp
{
    /// <summary>
    /// 32-bit color and 3D position vertex matching <c>GU_COLOR_8888 | GU_VERTEX_32BITF | GU_TRANSFORM_3D</c>.
    /// </summary>
    /// <remarks>
    /// Allocated safely inside display list vertex memory via <c>GuContext.GetMemory</c>.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    public readonly struct ColorVertex
    {
        #region Fields

        /// <summary>
        /// 32-bit vertex color (<c>0xAABBGGRR</c>).
        /// </summary>
        public readonly uint Color;

        /// <summary>
        /// X object-space coordinate.
        /// </summary>
        public readonly float X;

        /// <summary>
        /// Y object-space coordinate.
        /// </summary>
        public readonly float Y;

        /// <summary>
        /// Z object-space coordinate.
        /// </summary>
        public readonly float Z;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a <see cref="ColorVertex"/>.
        /// </summary>
        /// <param name="color">32-bit <c>0xAABBGGRR</c> color.</param>
        /// <param name="x">X coordinate.</param>
        /// <param name="y">Y coordinate.</param>
        /// <param name="z">Z coordinate.</param>
        /// <remarks>
        /// Field layout matches PSP GE <c>GU_COLOR_8888</c> followed by <c>GU_VERTEX_32BITF</c>.
        /// </remarks>
        public ColorVertex(uint color, float x, float y, float z)
        {
            Color = color;
            X = x;
            Y = y;
            Z = z;
        }

        #endregion
    }

    /// <summary>
    /// Zero-allocation 44.1 kHz stereo arpeggio synthesizer feeding <see cref="PspAudioStream"/>.
    /// </summary>
    /// <remarks>
    /// Precomputes a 256-entry sine wavetable at construction time and synthesizes warm harmonic stereo notes using pure integer phase math for sub-millisecond PSP CPU usage.
    /// </remarks>
    public sealed class HelloSynthSource : PspAudioSource
    {
        #region Fields

        private const int SamplesPerNote = 11025;
        private const int TableMask = 255;
        private const int TableSize = 256;

        private uint _bassPhase;
        private uint _leadPhase;
        private int _noteIndex;
        private int _noteSample;
        private readonly short[] _sineTable;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a <see cref="HelloSynthSource"/> and precomputes its 256-entry sine wavetable.
        /// </summary>
        /// <remarks>
        /// Allocates the wavetable once upfront so <see cref="FillSamples"/> performs zero allocations and zero floating-point math.
        /// </remarks>
        public HelloSynthSource()
        {
            _sineTable = new short[TableSize];
            const float step = (MathF.PI * 2.0f) / TableSize;

            for (int i = 0; i < TableSize; i++)
            {
                (float s, _) = MathF.SinCos(i * step);
                _sineTable[i] = (short)(s * 32767.0f);
            }
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Generates 16-bit interleaved stereo PCM audio frames at 44,100 Hz.
        /// </summary>
        /// <param name="pcmBuffer">Target PCM buffer.</param>
        /// <param name="sampleCount">Number of sample frames to generate.</param>
        /// <param name="format">Output audio channel format.</param>
        /// <remarks>
        /// Executes with zero heap allocations and integer-only synthesis on the dedicated PSP audio thread.
        /// </remarks>
        public override void FillSamples(Span<short> pcmBuffer, int sampleCount, PspAudioFormat format)
        {
            bool stereo = format == PspAudioFormat.Stereo;
            short[] table = _sineTable;

            for (int i = 0; i < sampleCount; i++)
            {
                uint leadInc = GetPhaseIncrement(_noteIndex);
                uint bassInc = GetPhaseIncrement(_noteIndex & ~3) >> 1;

                int env;

                if (_noteSample < 441)
                {
                    env = (_noteSample * 256) / 441;
                }
                else
                {
                    int decay = ((_noteSample - 441) * 216) / (SamplesPerNote - 441);
                    env = 256 - decay;
                }

                int leadIdx = (int)(_leadPhase >> 24) & TableMask;
                int harmIdx = (int)(_leadPhase >> 23) & TableMask;
                int bassIdx = (int)(_bassPhase >> 24) & TableMask;

                int leadWave = ((table[leadIdx] * 3) + table[harmIdx]) >> 2;
                int lead = (leadWave * env) >> 10;
                int bass = table[bassIdx] >> 3;

                int left;
                int right;

                if ((_noteIndex & 1) == 0)
                {
                    left = ((lead * 5) >> 2) + bass;
                    right = ((lead * 3) >> 2) + bass;
                }
                else
                {
                    left = ((lead * 3) >> 2) + bass;
                    right = ((lead * 5) >> 2) + bass;
                }

                short clampedL = ClampSample(left);
                short clampedR = ClampSample(right);

                if (stereo)
                {
                    int idx = i * 2;
                    pcmBuffer[idx] = clampedL;
                    pcmBuffer[idx + 1] = clampedR;
                }
                else
                {
                    pcmBuffer[i] = ClampSample((left + right) >> 1);
                }

                _leadPhase += leadInc;
                _bassPhase += bassInc;
                _noteSample++;

                if (_noteSample >= SamplesPerNote)
                {
                    _noteSample = 0;
                    _noteIndex = (_noteIndex + 1) & 15;
                }
            }
        }

        #endregion

        #region Private Methods

        private static short ClampSample(int value)
        {
            if (value > short.MaxValue)
            {
                return short.MaxValue;
            }

            if (value < short.MinValue)
            {
                return short.MinValue;
            }

            return (short)value;
        }

        private static uint GetPhaseIncrement(int index)
        {
            return index switch
            {
                0 => 25479923u,  // C4  261.63 Hz
                1 => 32102482u,  // E4  329.63 Hz
                2 => 38176653u,  // G4  392.00 Hz
                3 => 48099450u,  // B4  493.88 Hz
                4 => 21425992u,  // A3  220.00 Hz
                5 => 25479923u,  // C4  261.63 Hz
                6 => 32102482u,  // E4  329.63 Hz
                7 => 38176653u,  // G4  392.00 Hz
                8 => 17005232u,  // F3  174.61 Hz
                9 => 21425992u,  // A3  220.00 Hz
                10 => 25479923u, // C4  261.63 Hz
                11 => 32102482u, // E4  329.63 Hz
                12 => 19088326u, // G3  196.00 Hz
                13 => 24049725u, // B3  246.94 Hz
                14 => 28599907u, // D4  293.66 Hz
                _ => 38176653u   // G4  392.00 Hz
            };
        }

        #endregion
    }

    /// <summary>
    /// Safe PlayStation Portable sample application demonstrating <see cref="PspApp"/>, <see cref="DebugScreen"/>, <see cref="GamePad"/>, <see cref="GuContext"/>, <see cref="GumMatrixStack"/>, and <see cref="PspAudioStream"/>.
    /// </summary>
    /// <remarks>
    /// Compiled with <c>AllowUnsafeBlocks=false</c>; <c>ZeroPsp.Generators</c> emits the managed and native entry points automatically via <see cref="PspEntryPointAttribute"/>.
    /// </remarks>
    [PspEntryPoint]
    public sealed class HelloApp : PspApp
    {
        #region Fields

        private const int DefaultAudioVolume = 0x5800;

        private bool _audioMuted;
        private PspAudioStream? _audioStream;
        private readonly GumMatrixStack _model = new();
        private readonly GumMatrixStack _projection = new();
        private readonly GumMatrixStack _view = new();

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new <see cref="HelloApp"/> instance with GU and debug text enabled.
        /// </summary>
        /// <remarks>
        /// Uses a 1 MiB user-partition arena and VSync presentation.
        /// </remarks>
        public HelloApp()
            : base(new PspAppConfig
            {
                ArenaSize = 1024u * 1024u,
                EnableDebugScreen = true,
                EnableGu = true,
                WaitForVblank = true
            })
        {
        }

        #endregion

        #region Protected Methods

        /// <summary>
        /// Renders a rotating triangle through PSP GE and, when the debug screen is enabled, overlays frame and audio telemetry on it.
        /// </summary>
        /// <param name="frame">Frame timing snapshot for the active iteration.</param>
        /// <remarks>
        /// Press Cross to toggle audio mute; press Start to exit cleanly.
        /// </remarks>
        protected override void OnFrame(PspFrameContext frame)
        {
            if (GamePad.WasPressed(PspCtrlButtons.Start))
            {
                RequestExit();

                return;
            }

            if (GamePad.WasPressed(PspCtrlButtons.Cross) && _audioStream is not null)
            {
                _audioMuted = !_audioMuted;
                int volume = _audioMuted ? 0 : DefaultAudioVolume;
                _audioStream.SetVolume(volume, volume);
            }

            Gu.ClearColor(0xFF331100u);
            Gu.Clear(GuClearFlags.ColorBuffer | GuClearFlags.DepthBuffer);

            _projection.UploadTo(Gu, GuMatrixMode.Projection);
            _view.UploadTo(Gu, GuMatrixMode.View);

            _model.LoadIdentity();
            _model.Translate(0.0f, 0.0f, -2.5f);
            _model.RotateZ(frame.TotalSeconds);
            _model.UploadTo(Gu, GuMatrixMode.World);

            Span<ColorVertex> vertices = Gu.GetMemory<ColorVertex>(3);
            vertices[0] = new ColorVertex(0xFF0000FFu, 0.0f, 0.7f, 0.0f);
            vertices[1] = new ColorVertex(0xFF00FF00u, -0.7f, -0.6f, 0.0f);
            vertices[2] = new ColorVertex(0xFFFF0000u, 0.7f, -0.6f, 0.0f);

            Gu.DrawArray<ColorVertex>(
                GuPrimitive.Triangles,
                GuVertexFormat.Color8888 | GuVertexFormat.Vertex32BitF | GuVertexFormat.Transform3D,
                vertices);

            _ = Gu.Finish(submitToHardware: true);

            DrawTelemetry(frame);
        }

        /// <summary>
        /// Configures projection and camera matrices, debug overlay styling, and background stereo synthesizer playback.
        /// </summary>
        /// <remarks>
        /// Runs after PSP display, controller, GU, and callback initialization completes.
        /// </remarks>
        protected override void OnLoad()
        {
            _projection.LoadIdentity();
            _projection.Perspective(MathF.PI / 4.0f, 480.0f / 272.0f, 0.5f, 100.0f);
            _view.LoadIdentity();

            if (Config.EnableDebugScreen)
            {
                Screen.SetBackgroundColor(0x90000000u);
                Screen.SetTextColor(0xFFFFFFFFu);
            }

            HelloSynthSource synth = new();
            _audioStream = new PspAudioStream(synth, sampleCount: 512, format: PspAudioFormat.Stereo);
            _audioStream.SetVolume(DefaultAudioVolume, DefaultAudioVolume);
            _audioStream.Start();
        }

        /// <summary>
        /// Stops the background audio stream and releases the reserved PSP hardware audio channel.
        /// </summary>
        /// <remarks>
        /// Runs deterministically before arena and GU teardown.
        /// </remarks>
        protected override void OnUnload()
        {
            _audioStream?.Dispose();
            _audioStream = null;
        }

        #endregion

        #region Private Methods

        private void DrawTelemetry(PspFrameContext frame)
        {
            // Screen throws when PspAppConfig.EnableDebugScreen is false, so the overlay is skipped in that configuration.
            if (!Config.EnableDebugScreen)
            {
                return;
            }

            Screen.SetCursor(0, 0);
            Screen.WriteLine("HelloPsp - Zero C# PSP SDK (100% Safe C#)");
            Screen.WriteLine($"Frame: {frame.FrameIndex}  Time: {frame.TotalSeconds:F2}s");
            Screen.WriteLine(_audioMuted ? "Audio: Muted (Press X to unmute)      " : "Audio: 44.1kHz Stereo Synth (X: mute) ");
            Screen.WriteLine("Press START to exit.");
        }

        #endregion
    }
}
