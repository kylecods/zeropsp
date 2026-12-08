using System;

namespace ZeroPsp.Gu
{
    /// <summary>
    /// Display list execution modes accepted by <see cref="GuContext.Start"/>.
    /// </summary>
    /// <remarks>
    /// Matches <c>GU_DIRECT</c>, <c>GU_CALL</c>, and <c>GU_SEND</c>.
    /// </remarks>
    public enum GuContextType : int
    {
        /// <summary>
        /// Execute immediately on finish via <c>sceGeListEnQueue</c>.
        /// </summary>
        Direct = 0,

        /// <summary>
        /// Build a reusable callable sub-list.
        /// </summary>
        Call = 1,

        /// <summary>
        /// Build a standalone list without immediate queue submission.
        /// </summary>
        Send = 2
    }

    /// <summary>
    /// Render pipeline toggles accepted by <see cref="GuContext.Enable"/> and <see cref="GuContext.Disable"/>.
    /// </summary>
    /// <remarks>
    /// Maps cleanly to GE enable/disable opcodes and scissor state tracking.
    /// </remarks>
    public enum GuState : int
    {
        /// <summary>
        /// Alpha comparison test.
        /// </summary>
        AlphaTest = 0,

        /// <summary>
        /// Z-buffer depth test.
        /// </summary>
        DepthTest = 1,

        /// <summary>
        /// Viewport scissor clipping.
        /// </summary>
        ScissorTest = 2,

        /// <summary>
        /// Stencil buffer test.
        /// </summary>
        StencilTest = 3,

        /// <summary>
        /// Framebuffer alpha blending.
        /// </summary>
        Blend = 4,

        /// <summary>
        /// Triangle face culling.
        /// </summary>
        CullFace = 5,

        /// <summary>
        /// 16-bit color dithering.
        /// </summary>
        Dither = 6,

        /// <summary>
        /// Distance fog.
        /// </summary>
        Fog = 7,

        /// <summary>
        /// Guard-band frustum clipping.
        /// </summary>
        ClipPlanes = 8,

        /// <summary>
        /// 2D texture sampling.
        /// </summary>
        Texture2D = 9,

        /// <summary>
        /// Hardware vertex lighting.
        /// </summary>
        Lighting = 10,

        /// <summary>
        /// Hardware anti-aliased lines.
        /// </summary>
        LineSmooth = 11,

        /// <summary>
        /// Curved patch culling.
        /// </summary>
        PatchCull = 12,

        /// <summary>
        /// Color key test.
        /// </summary>
        ColorTest = 13,

        /// <summary>
        /// Logical pixel operation.
        /// </summary>
        ColorLogicOp = 14
    }

    /// <summary>
    /// Buffer clear bitmask accepted by <see cref="GuContext.Clear"/>.
    /// </summary>
    /// <remarks>
    /// Bits correspond to PSP <c>GU_COLOR_BUFFER_BIT</c>, <c>GU_STENCIL_BUFFER_BIT</c>, and <c>GU_DEPTH_BUFFER_BIT</c>.
    /// </remarks>
    [Flags]
    public enum GuClearFlags : uint
    {
        /// <summary>
        /// Clear no buffers.
        /// </summary>
        None = 0u,

        /// <summary>
        /// Clear the active color draw buffer.
        /// </summary>
        ColorBuffer = 1u,

        /// <summary>
        /// Clear the stencil/alpha bits.
        /// </summary>
        StencilBuffer = 2u,

        /// <summary>
        /// Clear the depth buffer.
        /// </summary>
        DepthBuffer = 4u
    }

    /// <summary>
    /// Primitive topologies accepted by <see cref="GuContext.DrawArray"/>.
    /// </summary>
    /// <remarks>
    /// Values match the 3-bit primitive type field in <see cref="GeCommand.Prim"/>.
    /// </remarks>
    public enum GuPrimitive : uint
    {
        /// <summary>
        /// Individual points.
        /// </summary>
        Points = 0u,

        /// <summary>
        /// Disconnected line segments.
        /// </summary>
        Lines = 1u,

        /// <summary>
        /// Connected line strip.
        /// </summary>
        LineStrip = 2u,

        /// <summary>
        /// Disconnected triangles.
        /// </summary>
        Triangles = 3u,

        /// <summary>
        /// Connected triangle strip.
        /// </summary>
        TriangleStrip = 4u,

        /// <summary>
        /// Connected triangle fan.
        /// </summary>
        TriangleFan = 5u,

        /// <summary>
        /// Screen-aligned 2D/3D axis-aligned quads (2 vertices per sprite).
        /// </summary>
        Sprites = 6u
    }

    /// <summary>
    /// Vertex attribute layout bitmask encoded into <see cref="GeCommand.Vtype"/>.
    /// </summary>
    /// <remarks>
    /// Combine texture, color, normal, position, index, and transform flags using bitwise OR.
    /// </remarks>
    [Flags]
    public enum GuVertexFormat : uint
    {
        /// <summary>
        /// No vertex components.
        /// </summary>
        None = 0u,

        /// <summary>
        /// 8-bit unsigned texture coordinates.
        /// </summary>
        Texture8Bit = 1u << 0,

        /// <summary>
        /// 16-bit unsigned texture coordinates.
        /// </summary>
        Texture16Bit = 2u << 0,

        /// <summary>
        /// 32-bit float texture coordinates.
        /// </summary>
        Texture32BitF = 3u << 0,

        /// <summary>
        /// 16-bit RGB 5:6:5 vertex color.
        /// </summary>
        Color5650 = 4u << 2,

        /// <summary>
        /// 16-bit RGBA 5:5:5:1 vertex color.
        /// </summary>
        Color5551 = 5u << 2,

        /// <summary>
        /// 16-bit RGBA 4:4:4:4 vertex color.
        /// </summary>
        Color4444 = 6u << 2,

        /// <summary>
        /// 32-bit RGBA 8:8:8:8 vertex color.
        /// </summary>
        Color8888 = 7u << 2,

        /// <summary>
        /// 8-bit signed normal vector.
        /// </summary>
        Normal8Bit = 1u << 5,

        /// <summary>
        /// 16-bit signed normal vector.
        /// </summary>
        Normal16Bit = 2u << 5,

        /// <summary>
        /// 32-bit float normal vector.
        /// </summary>
        Normal32BitF = 3u << 5,

        /// <summary>
        /// 8-bit signed vertex position.
        /// </summary>
        Vertex8Bit = 1u << 7,

        /// <summary>
        /// 16-bit signed/screen-space vertex position.
        /// </summary>
        Vertex16Bit = 2u << 7,

        /// <summary>
        /// 32-bit float vertex position.
        /// </summary>
        Vertex32BitF = 3u << 7,

        /// <summary>
        /// 8-bit vertex indices.
        /// </summary>
        Index8Bit = 1u << 11,

        /// <summary>
        /// 16-bit vertex indices.
        /// </summary>
        Index16Bit = 2u << 11,

        /// <summary>
        /// Transform vertices through World/View/Projection matrices.
        /// </summary>
        Transform3D = 0u << 23,

        /// <summary>
        /// Bypass matrix transformation (screen-space coordinates).
        /// </summary>
        Transform2D = 1u << 23
    }

    /// <summary>
    /// Alpha blending equations encoded into <see cref="GeCommand.BlendFunc"/>.
    /// </summary>
    /// <remarks>
    /// Matches <c>GU_ADD</c> through <c>GU_ABS</c>.
    /// </remarks>
    public enum GuBlendOp : uint
    {
        /// <summary>
        /// <c>src + dst</c>.
        /// </summary>
        Add = 0u,

        /// <summary>
        /// <c>src - dst</c>.
        /// </summary>
        Subtract = 1u,

        /// <summary>
        /// <c>dst - src</c>.
        /// </summary>
        ReverseSubtract = 2u,

        /// <summary>
        /// <c>min(src, dst)</c>.
        /// </summary>
        Min = 3u,

        /// <summary>
        /// <c>max(src, dst)</c>.
        /// </summary>
        Max = 4u,

        /// <summary>
        /// <c>|src - dst|</c>.
        /// </summary>
        Abs = 5u
    }

    /// <summary>
    /// Source and destination blend factor selectors encoded into <see cref="GeCommand.BlendFunc"/>.
    /// </summary>
    /// <remarks>
    /// Values match the hardware blend factor register encoding.
    /// </remarks>
    public enum GuBlendFactor : uint
    {
        /// <summary>
        /// Source RGB color (or destination RGB when used as source factor).
        /// </summary>
        SrcColor = 0u,

        /// <summary>
        /// <c>1 - color</c>.
        /// </summary>
        OneMinusSrcColor = 1u,

        /// <summary>
        /// Source alpha.
        /// </summary>
        SrcAlpha = 2u,

        /// <summary>
        /// <c>1 - source alpha</c>.
        /// </summary>
        OneMinusSrcAlpha = 3u,

        /// <summary>
        /// Destination alpha.
        /// </summary>
        DstAlpha = 4u,

        /// <summary>
        /// <c>1 - destination alpha</c>.
        /// </summary>
        OneMinusDstAlpha = 5u,

        /// <summary>
        /// <c>2 * source alpha</c>.
        /// </summary>
        DoubleSrcAlpha = 6u,

        /// <summary>
        /// <c>1 - 2 * source alpha</c>.
        /// </summary>
        OneMinusDoubleSrcAlpha = 7u,

        /// <summary>
        /// <c>2 * destination alpha</c>.
        /// </summary>
        DoubleDstAlpha = 8u,

        /// <summary>
        /// <c>1 - 2 * destination alpha</c>.
        /// </summary>
        OneMinusDoubleDstAlpha = 9u,

        /// <summary>
        /// Fixed color from <c>BlendFixA</c> or <c>BlendFixB</c>.
        /// </summary>
        Fix = 10u
    }

    /// <summary>
    /// Texture pixel storage formats encoded into <see cref="GeCommand.TexPixelFormat"/>.
    /// </summary>
    /// <remarks>
    /// Supports 16-bit, 32-bit, paletted, and DXT compressed formats.
    /// </remarks>
    public enum GuTexturePixelFormat : uint
    {
        /// <summary>
        /// 16-bit RGB 5:6:5.
        /// </summary>
        Psm5650 = 0u,

        /// <summary>
        /// 16-bit RGBA 5:5:5:1.
        /// </summary>
        Psm5551 = 1u,

        /// <summary>
        /// 16-bit RGBA 4:4:4:4.
        /// </summary>
        Psm4444 = 2u,

        /// <summary>
        /// 32-bit RGBA 8:8:8:8.
        /// </summary>
        Psm8888 = 3u,

        /// <summary>
        /// 4-bit indexed palette texture.
        /// </summary>
        PsmT4 = 4u,

        /// <summary>
        /// 8-bit indexed palette texture.
        /// </summary>
        PsmT8 = 5u,

        /// <summary>
        /// 16-bit indexed palette texture.
        /// </summary>
        PsmT16 = 6u,

        /// <summary>
        /// 32-bit indexed palette texture.
        /// </summary>
        PsmT32 = 7u,

        /// <summary>
        /// DXT1 compressed texture.
        /// </summary>
        PsmDxt1 = 8u,

        /// <summary>
        /// DXT3 compressed texture.
        /// </summary>
        PsmDxt3 = 9u,

        /// <summary>
        /// DXT5 compressed texture.
        /// </summary>
        PsmDxt5 = 10u
    }

    /// <summary>
    /// Texture sampling filters encoded into <see cref="GeCommand.TexFilter"/>.
    /// </summary>
    /// <remarks>
    /// Values match hardware minification and magnification filter codes.
    /// </remarks>
    public enum GuTextureFilter : uint
    {
        /// <summary>
        /// Nearest-neighbor point sampling.
        /// </summary>
        Nearest = 0u,

        /// <summary>
        /// Bilinear filtering.
        /// </summary>
        Linear = 1u,

        /// <summary>
        /// Nearest texel from nearest mip level.
        /// </summary>
        NearestMipmapNearest = 4u,

        /// <summary>
        /// Bilinear texel from nearest mip level.
        /// </summary>
        LinearMipmapNearest = 5u,

        /// <summary>
        /// Nearest texel interpolated across mip levels.
        /// </summary>
        NearestMipmapLinear = 6u,

        /// <summary>
        /// Trilinear filtering across mip levels.
        /// </summary>
        LinearMipmapLinear = 7u
    }

    /// <summary>
    /// Texture coordinate wrap behavior encoded into <see cref="GeCommand.TexWrap"/>.
    /// </summary>
    /// <remarks>
    /// Applied independently to U and V axes.
    /// </remarks>
    public enum GuTextureWrap : uint
    {
        /// <summary>
        /// Repeat coordinates modulo texture size.
        /// </summary>
        Repeat = 0u,

        /// <summary>
        /// Clamp coordinates to <c>[0, 1]</c>.
        /// </summary>
        Clamp = 1u
    }

    /// <summary>
    /// Texture environment combine functions encoded into <see cref="GeCommand.TexFunc"/>.
    /// </summary>
    /// <remarks>
    /// Controls how sampled texels combine with interpolated vertex colors.
    /// </remarks>
    public enum GuTextureEffect : uint
    {
        /// <summary>
        /// Multiply texel by vertex color.
        /// </summary>
        Modulate = 0u,

        /// <summary>
        /// Blend vertex RGB with texel RGB using texel alpha.
        /// </summary>
        Decal = 1u,

        /// <summary>
        /// Blend vertex color with constant texture env color.
        /// </summary>
        Blend = 2u,

        /// <summary>
        /// Use texel color directly.
        /// </summary>
        Replace = 3u,

        /// <summary>
        /// Add texel color to vertex color.
        /// </summary>
        Add = 4u
    }

    /// <summary>
    /// Texture alpha channel usage encoded into <see cref="GeCommand.TexFunc"/>.
    /// </summary>
    /// <remarks>
    /// Selects whether texture alpha replaces/modulates vertex alpha or ignores texel alpha.
    /// </remarks>
    public enum GuTextureColorComponent : uint
    {
        /// <summary>
        /// Use texture RGB only.
        /// </summary>
        Rgb = 0u,

        /// <summary>
        /// Use both texture RGB and alpha.
        /// </summary>
        Rgba = 1u
    }

    /// <summary>
    /// Matrix stack targets accepted by <see cref="GuContext.SetMatrix"/>.
    /// </summary>
    /// <remarks>
    /// Selects the GE matrix registers for Projection, View, World, or Texture transform.
    /// </remarks>
    public enum GuMatrixMode : int
    {
        /// <summary>
        /// 4x4 projection matrix (<c>0x3E</c>/<c>0x3F</c>).
        /// </summary>
        Projection = 0,

        /// <summary>
        /// 4x3 view matrix (<c>0x3C</c>/<c>0x3D</c>).
        /// </summary>
        View = 1,

        /// <summary>
        /// 4x3 world/model matrix (<c>0x3A</c>/<c>0x3B</c>).
        /// </summary>
        World = 2,

        /// <summary>
        /// 4x3 texture coordinate matrix (<c>0x40</c>/<c>0x41</c>).
        /// </summary>
        Texture = 3
    }

    /// <summary>
    /// Polygon front-face winding conventions accepted by <c>GuContext.FrontFace</c>.
    /// </summary>
    /// <remarks>
    /// Matches <c>GU_CW</c> (<c>0</c>) and <c>GU_CCW</c> (<c>1</c>). These are API values, not the raw <see cref="GeCommand.FrontFace"/> argument, which is inverted (<c>1</c> for clockwise, <c>0</c> for counter-clockwise).
    /// </remarks>
    public enum GuFrontFace : uint
    {
        /// <summary>
        /// Clockwise vertices define the front face.
        /// </summary>
        Clockwise = 0u,

        /// <summary>
        /// Counter-clockwise vertices define the front face.
        /// </summary>
        CounterClockwise = 1u
    }

    /// <summary>
    /// Polygon shading models encoded into <see cref="GeCommand.ShadeModel"/>.
    /// </summary>
    /// <remarks>
    /// Matches <c>GU_FLAT</c> (<c>0</c>) and <c>GU_SMOOTH</c> (<c>1</c>).
    /// </remarks>
    public enum GuShadeModel : uint
    {
        /// <summary>
        /// Flat shading using a single provoking vertex color per primitive.
        /// </summary>
        Flat = 0u,

        /// <summary>
        /// Gouraud smooth shading interpolating vertex colors across primitives.
        /// </summary>
        Smooth = 1u
    }

    /// <summary>
    /// Comparison functions encoded into <see cref="GeCommand.DepthFunc"/>, <see cref="GeCommand.AlphaFunc"/>, and <see cref="GeCommand.StencilFunc"/>.
    /// </summary>
    /// <remarks>
    /// Matches <c>GU_NEVER</c> (<c>0</c>) through <c>GU_GEQUAL</c> (<c>7</c>).
    /// </remarks>
    public enum GuTestFunc : uint
    {
        /// <summary>
        /// Never pass.
        /// </summary>
        Never = 0u,

        /// <summary>
        /// Always pass.
        /// </summary>
        Always = 1u,

        /// <summary>
        /// Pass if equal.
        /// </summary>
        Equal = 2u,

        /// <summary>
        /// Pass if not equal.
        /// </summary>
        NotEqual = 3u,

        /// <summary>
        /// Pass if strictly less.
        /// </summary>
        Less = 4u,

        /// <summary>
        /// Pass if less than or equal.
        /// </summary>
        LessOrEqual = 5u,

        /// <summary>
        /// Pass if strictly greater.
        /// </summary>
        Greater = 6u,

        /// <summary>
        /// Pass if greater than or equal.
        /// </summary>
        GreaterOrEqual = 7u
    }
}
