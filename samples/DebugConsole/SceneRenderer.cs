using System;
using System.Runtime.InteropServices;

using ZeroPsp.Gu;
using ZeroPsp.Gum;

namespace DebugConsole
{
    /// <summary>
    /// 32-bit color and 3D position vertex matching <c>GU_COLOR_8888 | GU_VERTEX_32BITF | GU_TRANSFORM_3D</c>.
    /// </summary>
    /// <remarks>
    /// Allocated safely inside display list memory via <see cref="GuContext.GetMemory{TVertex}(int)"/>.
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
        /// Field order matches PSP GE <c>GU_COLOR_8888</c> followed by <c>GU_VERTEX_32BITF</c>.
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
    /// Renders switchable 3D colored meshes through PSP GE (<see cref="GuContext"/>) using zero per-frame managed allocations.
    /// </summary>
    /// <remarks>
    /// Supports <see cref="SceneShape.Cube"/>, <see cref="SceneShape.Pyramid"/>, <see cref="SceneShape.Diamond"/>, and <see cref="SceneShape.Triangle"/>.
    /// </remarks>
    public sealed class SceneRenderer
    {
        #region Fields

        private const GuVertexFormat VertexFormat = GuVertexFormat.Color8888 | GuVertexFormat.Vertex32BitF | GuVertexFormat.Transform3D;

        private readonly GumMatrixStack _model = new();
        private readonly GumMatrixStack _projection = new();
        private readonly GumMatrixStack _view = new();

        #endregion

        #region Public Methods

        /// <summary>
        /// Configures the perspective projection and identity camera view matrices for the standard 480x272 PSP viewport.
        /// </summary>
        /// <remarks>
        /// Call once during <c>OnLoad</c>.
        /// </remarks>
        public void Initialize()
        {
            _projection.LoadIdentity();
            _projection.Perspective(MathF.PI / 4.0f, 480.0f / 272.0f, 0.5f, 100.0f);
            _view.LoadIdentity();
        }

        /// <summary>
        /// Clears the frame and depth buffers and renders the active 3D mesh from <paramref name="state"/>.
        /// </summary>
        /// <param name="gu">Active <see cref="GuContext"/> with an open display list.</param>
        /// <param name="state">Live scene configuration and rotation angle.</param>
        /// <remarks>
        /// Emits inline vertices into the GE display list so rendering stays 100% safe and allocation-free.
        /// </remarks>
        public void Render(GuContext gu, ConsoleState state)
        {
            ArgumentNullException.ThrowIfNull(gu);
            ArgumentNullException.ThrowIfNull(state);

            gu.ClearColor(state.BackgroundColor);
            gu.Clear(GuClearFlags.ColorBuffer | GuClearFlags.DepthBuffer);

            _projection.UploadTo(gu, GuMatrixMode.Projection);
            _view.UploadTo(gu, GuMatrixMode.View);

            _model.LoadIdentity();
            _model.Translate(0.0f, 0.0f, -3.2f);
            _model.RotateX(state.RotationAngle * 0.55f);
            _model.RotateY(state.RotationAngle);
            _model.RotateZ(state.RotationAngle * 0.35f);
            _model.UploadTo(gu, GuMatrixMode.World);

            switch (state.Shape)
            {
                case SceneShape.Cube:
                    DrawCube(gu);

                    break;

                case SceneShape.Pyramid:
                    DrawPyramid(gu);

                    break;

                case SceneShape.Diamond:
                    DrawDiamond(gu);

                    break;

                case SceneShape.Triangle:
                    DrawTriangle(gu);

                    break;
            }
        }

        #endregion

        #region Private Methods

        private static void AddQuad(
            Span<ColorVertex> v,
            ref int index,
            uint color,
            float x0, float y0, float z0,
            float x1, float y1, float z1,
            float x2, float y2, float z2,
            float x3, float y3, float z3)
        {
            v[index] = new ColorVertex(color, x0, y0, z0);
            v[index + 1] = new ColorVertex(color, x1, y1, z1);
            v[index + 2] = new ColorVertex(color, x2, y2, z2);
            v[index + 3] = new ColorVertex(color, x0, y0, z0);
            v[index + 4] = new ColorVertex(color, x2, y2, z2);
            v[index + 5] = new ColorVertex(color, x3, y3, z3);
            index += 6;
        }

        private static void AddTri(
            Span<ColorVertex> v,
            ref int index,
            uint color,
            float x0, float y0, float z0,
            float x1, float y1, float z1,
            float x2, float y2, float z2)
        {
            v[index] = new ColorVertex(color, x0, y0, z0);
            v[index + 1] = new ColorVertex(color, x1, y1, z1);
            v[index + 2] = new ColorVertex(color, x2, y2, z2);
            index += 3;
        }

        private static void DrawCube(GuContext gu)
        {
            Span<ColorVertex> v = gu.GetMemory<ColorVertex>(36);
            int i = 0;

            // Front (+Z) - Coral
            AddQuad(v, ref i, 0xFF5566FFu, -0.65f, -0.65f, 0.65f, 0.65f, -0.65f, 0.65f, 0.65f, 0.65f, 0.65f, -0.65f, 0.65f, 0.65f);
            // Back (-Z) - Cyan
            AddQuad(v, ref i, 0xFFFFD840u, 0.65f, -0.65f, -0.65f, -0.65f, -0.65f, -0.65f, -0.65f, 0.65f, -0.65f, 0.65f, 0.65f, -0.65f);
            // Left (-X) - Mint
            AddQuad(v, ref i, 0xFF70EE60u, -0.65f, -0.65f, -0.65f, -0.65f, -0.65f, 0.65f, -0.65f, 0.65f, 0.65f, -0.65f, 0.65f, -0.65f);
            // Right (+X) - Amber
            AddQuad(v, ref i, 0xFF30B8FFu, 0.65f, -0.65f, 0.65f, 0.65f, -0.65f, -0.65f, 0.65f, 0.65f, -0.65f, 0.65f, 0.65f, 0.65f);
            // Top (+Y) - Lavender
            AddQuad(v, ref i, 0xFFFF78C8u, -0.65f, 0.65f, 0.65f, 0.65f, 0.65f, 0.65f, 0.65f, 0.65f, -0.65f, -0.65f, 0.65f, -0.65f);
            // Bottom (-Y) - Sky
            AddQuad(v, ref i, 0xFFE8A030u, -0.65f, -0.65f, -0.65f, 0.65f, -0.65f, -0.65f, 0.65f, -0.65f, 0.65f, -0.65f, -0.65f, 0.65f);

            gu.DrawArray<ColorVertex>(GuPrimitive.Triangles, VertexFormat, v);
        }

        private static void DrawDiamond(GuContext gu)
        {
            Span<ColorVertex> v = gu.GetMemory<ColorVertex>(24);
            int i = 0;

            const float s = 0.8f;
            const float h = 1.05f;

            // Upper 4 faces
            AddTri(v, ref i, 0xFFFFE040u, 0.0f, h, 0.0f, -s, 0.0f, s, s, 0.0f, s);
            AddTri(v, ref i, 0xFF40D8FFu, 0.0f, h, 0.0f, s, 0.0f, s, s, 0.0f, -s);
            AddTri(v, ref i, 0xFF80FF60u, 0.0f, h, 0.0f, s, 0.0f, -s, -s, 0.0f, -s);
            AddTri(v, ref i, 0xFFFF68B0u, 0.0f, h, 0.0f, -s, 0.0f, -s, -s, 0.0f, s);

            // Lower 4 faces
            AddTri(v, ref i, 0xFFD08020u, 0.0f, -h, 0.0f, s, 0.0f, s, -s, 0.0f, s);
            AddTri(v, ref i, 0xFF2078D0u, 0.0f, -h, 0.0f, s, 0.0f, -s, s, 0.0f, s);
            AddTri(v, ref i, 0xFF40B830u, 0.0f, -h, 0.0f, -s, 0.0f, -s, s, 0.0f, -s);
            AddTri(v, ref i, 0xFFC03880u, 0.0f, -h, 0.0f, -s, 0.0f, s, -s, 0.0f, -s);

            gu.DrawArray<ColorVertex>(GuPrimitive.Triangles, VertexFormat, v);
        }

        private static void DrawPyramid(GuContext gu)
        {
            Span<ColorVertex> v = gu.GetMemory<ColorVertex>(18);
            int i = 0;

            const float s = 0.8f;
            const float topY = 0.85f;
            const float botY = -0.65f;

            AddTri(v, ref i, 0xFF40B8FFu, 0.0f, topY, 0.0f, -s, botY, s, s, botY, s);
            AddTri(v, ref i, 0xFF70EE60u, 0.0f, topY, 0.0f, s, botY, s, s, botY, -s);
            AddTri(v, ref i, 0xFFFFD040u, 0.0f, topY, 0.0f, s, botY, -s, -s, botY, -s);
            AddTri(v, ref i, 0xFF5566FFu, 0.0f, topY, 0.0f, -s, botY, -s, -s, botY, s);
            AddQuad(v, ref i, 0xFFCCCCCCu, -s, botY, -s, s, botY, -s, s, botY, s, -s, botY, s);

            gu.DrawArray<ColorVertex>(GuPrimitive.Triangles, VertexFormat, v);
        }

        private static void DrawTriangle(GuContext gu)
        {
            Span<ColorVertex> v = gu.GetMemory<ColorVertex>(3);
            v[0] = new ColorVertex(0xFF4050FFu, 0.0f, 0.95f, 0.0f);
            v[1] = new ColorVertex(0xFF50FF70u, -0.95f, -0.75f, 0.0f);
            v[2] = new ColorVertex(0xFFFFB030u, 0.95f, -0.75f, 0.0f);

            gu.DrawArray<ColorVertex>(GuPrimitive.Triangles, VertexFormat, v);
        }

        #endregion
    }
}
