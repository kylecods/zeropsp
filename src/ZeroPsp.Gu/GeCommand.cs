namespace ZeroPsp.Gu
{
    /// <summary>
    /// 8-bit PlayStation Portable Graphics Engine (GE) command opcodes encoded in the upper byte of each 32-bit display list packet.
    /// </summary>
    /// <remarks>
    /// Opcodes follow the hardware GE command register map (<c>0x00</c>–<c>0xFF</c>).
    /// </remarks>
    public enum GeCommand : byte
    {
        /// <summary>
        /// No operation (<c>0x00</c>).
        /// </summary>
        Nop = 0x00,

        /// <summary>
        /// Vertex data base offset (<c>0x01</c>).
        /// </summary>
        Vaddr = 0x01,

        /// <summary>
        /// Index data base offset (<c>0x02</c>).
        /// </summary>
        Iaddr = 0x02,

        /// <summary>
        /// Draw primitive kick (<c>0x04</c>).
        /// </summary>
        Prim = 0x04,

        /// <summary>
        /// Bezier surface kick (<c>0x05</c>).
        /// </summary>
        Bezier = 0x05,

        /// <summary>
        /// Spline surface kick (<c>0x06</c>).
        /// </summary>
        Spline = 0x06,

        /// <summary>
        /// Bounding box test (<c>0x07</c>).
        /// </summary>
        BBox = 0x07,

        /// <summary>
        /// Unconditional display list jump (<c>0x08</c>).
        /// </summary>
        Jump = 0x08,

        /// <summary>
        /// Conditional bounding-box jump (<c>0x09</c>).
        /// </summary>
        BJump = 0x09,

        /// <summary>
        /// Display list subroutine call (<c>0x0A</c>).
        /// </summary>
        Call = 0x0A,

        /// <summary>
        /// Display list subroutine return (<c>0x0B</c>).
        /// </summary>
        Ret = 0x0B,

        /// <summary>
        /// Terminate display list execution (<c>0x0C</c>).
        /// </summary>
        End = 0x0C,

        /// <summary>
        /// Raise GE signal interrupt (<c>0x0E</c>).
        /// </summary>
        Signal = 0x0E,

        /// <summary>
        /// Raise GE finish interrupt (<c>0x0F</c>).
        /// </summary>
        Finish = 0x0F,

        /// <summary>
        /// Upper 8 bits (bits 24–31 shifted right 8) for subsequent address registers (<c>0x10</c>).
        /// </summary>
        Base = 0x10,

        /// <summary>
        /// Vertex format and transform mode (<c>0x12</c>).
        /// </summary>
        Vtype = 0x12,

        /// <summary>
        /// Relative offset address base (<c>0x13</c>).
        /// </summary>
        OffsetAddr = 0x13,

        /// <summary>
        /// Set address origin to current PC (<c>0x14</c>).
        /// </summary>
        OriginAddr = 0x14,

        /// <summary>
        /// Drawing region top-left (<c>0x15</c>).
        /// </summary>
        Region1 = 0x15,

        /// <summary>
        /// Drawing region bottom-right (<c>0x16</c>).
        /// </summary>
        Region2 = 0x16,

        /// <summary>
        /// Lighting enable (<c>0x17</c>).
        /// </summary>
        LightEnable = 0x17,

        /// <summary>
        /// Hardware light 0 enable (<c>0x18</c>).
        /// </summary>
        Light0Enable = 0x18,

        /// <summary>
        /// Hardware light 1 enable (<c>0x19</c>).
        /// </summary>
        Light1Enable = 0x19,

        /// <summary>
        /// Hardware light 2 enable (<c>0x1A</c>).
        /// </summary>
        Light2Enable = 0x1A,

        /// <summary>
        /// Hardware light 3 enable (<c>0x1B</c>).
        /// </summary>
        Light3Enable = 0x1B,

        /// <summary>
        /// Depth clipping enable (<c>0x1C</c>).
        /// </summary>
        ClipEnable = 0x1C,

        /// <summary>
        /// Backface culling enable (<c>0x1D</c>).
        /// </summary>
        CullFaceEnable = 0x1D,

        /// <summary>
        /// 2D texture mapping enable (<c>0x1E</c>).
        /// </summary>
        Texture2DEnable = 0x1E,

        /// <summary>
        /// Fog enable (<c>0x1F</c>).
        /// </summary>
        FogEnable = 0x1F,

        /// <summary>
        /// Color dithering enable (<c>0x20</c>).
        /// </summary>
        DitherEnable = 0x20,

        /// <summary>
        /// Alpha blending enable (<c>0x21</c>).
        /// </summary>
        AlphaBlendEnable = 0x21,

        /// <summary>
        /// Alpha test enable (<c>0x22</c>).
        /// </summary>
        AlphaTestEnable = 0x22,

        /// <summary>
        /// Depth test enable (<c>0x23</c>).
        /// </summary>
        DepthTestEnable = 0x23,

        /// <summary>
        /// Stencil test enable (<c>0x24</c>).
        /// </summary>
        StencilTestEnable = 0x24,

        /// <summary>
        /// Line anti-aliasing enable (<c>0x25</c>).
        /// </summary>
        AntiAliasEnable = 0x25,

        /// <summary>
        /// Patch culling enable (<c>0x26</c>).
        /// </summary>
        PatchCullEnable = 0x26,

        /// <summary>
        /// Color test enable (<c>0x27</c>).
        /// </summary>
        ColorTestEnable = 0x27,

        /// <summary>
        /// Logical pixel operation enable (<c>0x28</c>).
        /// </summary>
        LogicalOpEnable = 0x28,

        /// <summary>
        /// Bone matrix index (<c>0x2A</c>).
        /// </summary>
        BoneMatrixNumber = 0x2A,

        /// <summary>
        /// Bone matrix element upload (<c>0x2B</c>).
        /// </summary>
        BoneMatrixData = 0x2B,

        /// <summary>
        /// World matrix write index (<c>0x3A</c>).
        /// </summary>
        WorldMatrixNumber = 0x3A,

        /// <summary>
        /// World matrix element upload (<c>0x3B</c>).
        /// </summary>
        WorldMatrixData = 0x3B,

        /// <summary>
        /// View matrix write index (<c>0x3C</c>).
        /// </summary>
        ViewMatrixNumber = 0x3C,

        /// <summary>
        /// View matrix element upload (<c>0x3D</c>).
        /// </summary>
        ViewMatrixData = 0x3D,

        /// <summary>
        /// Projection matrix write index (<c>0x3E</c>).
        /// </summary>
        ProjMatrixNumber = 0x3E,

        /// <summary>
        /// Projection matrix element upload (<c>0x3F</c>).
        /// </summary>
        ProjMatrixData = 0x3F,

        /// <summary>
        /// Texture generation matrix write index (<c>0x40</c>).
        /// </summary>
        TgenMatrixNumber = 0x40,

        /// <summary>
        /// Texture generation matrix element upload (<c>0x41</c>).
        /// </summary>
        TgenMatrixData = 0x41,

        /// <summary>
        /// Viewport X scale (<c>0x42</c>).
        /// </summary>
        ViewportXScale = 0x42,

        /// <summary>
        /// Viewport Y scale (<c>0x43</c>).
        /// </summary>
        ViewportYScale = 0x43,

        /// <summary>
        /// Viewport Z scale (<c>0x44</c>).
        /// </summary>
        ViewportZScale = 0x44,

        /// <summary>
        /// Viewport X center (<c>0x45</c>).
        /// </summary>
        ViewportXCenter = 0x45,

        /// <summary>
        /// Viewport Y center (<c>0x46</c>).
        /// </summary>
        ViewportYCenter = 0x46,

        /// <summary>
        /// Viewport Z center (<c>0x47</c>).
        /// </summary>
        ViewportZCenter = 0x47,

        /// <summary>
        /// Texture U coordinate scale (<c>0x48</c>).
        /// </summary>
        TexScaleU = 0x48,

        /// <summary>
        /// Texture V coordinate scale (<c>0x49</c>).
        /// </summary>
        TexScaleV = 0x49,

        /// <summary>
        /// Texture U coordinate offset (<c>0x4A</c>).
        /// </summary>
        TexOffsetU = 0x4A,

        /// <summary>
        /// Texture V coordinate offset (<c>0x4B</c>).
        /// </summary>
        TexOffsetV = 0x4B,

        /// <summary>
        /// Screen space X offset (<c>0x4C</c>).
        /// </summary>
        OffsetX = 0x4C,

        /// <summary>
        /// Screen space Y offset (<c>0x4D</c>).
        /// </summary>
        OffsetY = 0x4D,

        /// <summary>
        /// Shading model (<c>0x50</c>).
        /// </summary>
        ShadeModel = 0x50,

        /// <summary>
        /// Front face winding order (<c>0x9B</c>).
        /// </summary>
        FrontFace = 0x9B,

        /// <summary>
        /// Framebuffer address low 24 bits (<c>0x9C</c>).
        /// </summary>
        FrameBufPtr = 0x9C,

        /// <summary>
        /// Framebuffer stride width and address high 8 bits (<c>0x9D</c>).
        /// </summary>
        FrameBufWidth = 0x9D,

        /// <summary>
        /// Depth buffer address low 24 bits (<c>0x9E</c>).
        /// </summary>
        ZBufPtr = 0x9E,

        /// <summary>
        /// Depth buffer stride width and address high 8 bits (<c>0x9F</c>).
        /// </summary>
        ZBufWidth = 0x9F,

        /// <summary>
        /// Texture mip level 0 base address (<c>0xA0</c>).
        /// </summary>
        TexAddr0 = 0xA0,

        /// <summary>
        /// Texture mip level 0 stride width and upper address bits (<c>0xA8</c>).
        /// </summary>
        TexBufWidth0 = 0xA8,

        /// <summary>
        /// Texture mip level 0 log2 dimensions (<c>0xB8</c>).
        /// </summary>
        TexSize0 = 0xB8,

        /// <summary>
        /// Texture coordinate mapping mode (<c>0xC0</c>).
        /// </summary>
        TexMapMode = 0xC0,

        /// <summary>
        /// Texture environment map matrix selection (<c>0xC1</c>).
        /// </summary>
        TexEnvMapMatrix = 0xC1,

        /// <summary>
        /// Texture swizzle and mipmap count (<c>0xC2</c>).
        /// </summary>
        TexMode = 0xC2,

        /// <summary>
        /// Texture pixel format (<c>0xC3</c>).
        /// </summary>
        TexPixelFormat = 0xC3,

        /// <summary>
        /// CLUT upload trigger (<c>0xC4</c>).
        /// </summary>
        ClutLoad = 0xC4,

        /// <summary>
        /// CLUT format (<c>0xC5</c>).
        /// </summary>
        ClutFormat = 0xC5,

        /// <summary>
        /// Texture minification and magnification filter (<c>0xC6</c>).
        /// </summary>
        TexFilter = 0xC6,

        /// <summary>
        /// Texture U/V wrap mode (<c>0xC7</c>).
        /// </summary>
        TexWrap = 0xC7,

        /// <summary>
        /// Texture LOD bias (<c>0xC8</c>).
        /// </summary>
        TexLevel = 0xC8,

        /// <summary>
        /// Texture environment combine function (<c>0xC9</c>).
        /// </summary>
        TexFunc = 0xC9,

        /// <summary>
        /// Texture environment constant color (<c>0xCA</c>).
        /// </summary>
        TexEnvColor = 0xCA,

        /// <summary>
        /// Flush texture cache (<c>0xCB</c>).
        /// </summary>
        TexFlush = 0xCB,

        /// <summary>
        /// Synchronize texture uploads (<c>0xCC</c>).
        /// </summary>
        TexSync = 0xCC,

        /// <summary>
        /// Fog far depth (<c>0xCD</c>).
        /// </summary>
        FogFar = 0xCD,

        /// <summary>
        /// Fog distance scale (<c>0xCE</c>).
        /// </summary>
        FogDist = 0xCE,

        /// <summary>
        /// Fog RGB color (<c>0xCF</c>).
        /// </summary>
        FogColor = 0xCF,

        /// <summary>
        /// Framebuffer pixel storage format (<c>0xD2</c>).
        /// </summary>
        FrameBufPsm = 0xD2,

        /// <summary>
        /// Hardware fast clear mode (<c>0xD3</c>).
        /// </summary>
        ClearMode = 0xD3,

        /// <summary>
        /// Scissor rectangle top-left (<c>0xD4</c>).
        /// </summary>
        Scissor1 = 0xD4,

        /// <summary>
        /// Scissor rectangle bottom-right (<c>0xD5</c>).
        /// </summary>
        Scissor2 = 0xD5,

        /// <summary>
        /// Depth range minimum Z (<c>0xD6</c>).
        /// </summary>
        MinZ = 0xD6,

        /// <summary>
        /// Depth range maximum Z (<c>0xD7</c>).
        /// </summary>
        MaxZ = 0xD7,

        /// <summary>
        /// Color test comparison function (<c>0xD8</c>).
        /// </summary>
        ColorTestFunc = 0xD8,

        /// <summary>
        /// Color test reference RGB (<c>0xD9</c>).
        /// </summary>
        ColorRef = 0xD9,

        /// <summary>
        /// Color test mask (<c>0xDA</c>).
        /// </summary>
        ColorTestMask = 0xDA,

        /// <summary>
        /// Alpha test function (<c>0xDB</c>).
        /// </summary>
        AlphaFunc = 0xDB,

        /// <summary>
        /// Stencil test function (<c>0xDC</c>).
        /// </summary>
        StencilFunc = 0xDC,

        /// <summary>
        /// Stencil update operation (<c>0xDD</c>).
        /// </summary>
        StencilOp = 0xDD,

        /// <summary>
        /// Depth comparison function (<c>0xDE</c>).
        /// </summary>
        DepthFunc = 0xDE,

        /// <summary>
        /// Alpha blending equation and factors (<c>0xDF</c>).
        /// </summary>
        BlendFunc = 0xDF,

        /// <summary>
        /// Fixed source blend color (<c>0xE0</c>).
        /// </summary>
        BlendFixA = 0xE0,

        /// <summary>
        /// Fixed destination blend color (<c>0xE1</c>).
        /// </summary>
        BlendFixB = 0xE1
    }
}
