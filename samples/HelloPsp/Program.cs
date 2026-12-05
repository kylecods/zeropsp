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
    /// Safe PlayStation Portable sample application demonstrating <see cref="PspApp"/>, <see cref="DebugScreen"/>, <see cref="GamePad"/>, <see cref="GuContext"/>, and <see cref="GumMatrixStack"/>.
    /// </summary>
    /// <remarks>
    /// Compiled with <c>AllowUnsafeBlocks=false</c>; <c>ZeroPsp.Generators</c> emits the managed and native entry points automatically via <see cref="PspEntryPointAttribute"/>.
    /// </remarks>
    [PspEntryPoint]
    public sealed class HelloApp : PspApp
    {
        #region Fields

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
        /// Renders a rotating triangle through PSP GE and overlays frame telemetry on the debug screen.
        /// </summary>
        /// <param name="frame">Frame timing snapshot for the active iteration.</param>
        /// <remarks>
        /// Exits cleanly when the user presses Start.
        /// </remarks>
        protected override void OnFrame(PspFrameContext frame)
        {
            if (GamePad.WasPressed(PspCtrlButtons.Start))
            {
                RequestExit();

                return;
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

            Screen.SetCursor(0, 0);
            Screen.WriteLine("HelloPsp - Zero C# PSP SDK (100% Safe C#)");
            Screen.WriteLine($"Frame: {frame.FrameIndex}  Time: {frame.TotalSeconds:F2}s");
            Screen.WriteLine("Press START to exit.");
        }

        /// <summary>
        /// Configures projection and camera matrices once before the render loop starts.
        /// </summary>
        /// <remarks>
        /// Runs after PSP display, controller, GU, and callback initialization completes.
        /// </remarks>
        protected override void OnLoad()
        {
            _projection.LoadIdentity();
            _projection.Perspective(MathF.PI / 4.0f, 480.0f / 272.0f, 0.5f, 100.0f);

            _view.LoadIdentity();
        }

        #endregion
    }
}
