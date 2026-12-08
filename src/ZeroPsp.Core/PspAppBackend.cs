using System;
using System.Runtime.InteropServices;

using ZeroPsp.Gu;
using ZeroPsp.Sys;
using ZeroPsp.Sys.Memory;

namespace ZeroPsp.Core
{
    internal abstract class PspAppBackend
    {
        #region Public Methods

        public abstract void BeginFrame(PspAppConfig config, GuContext? gu, DebugScreen? screen);

        public abstract PspArena CreateArena(PspAppConfig config);

        public abstract void EndFrame(PspAppConfig config, GuContext? gu, DebugScreen? screen);

        public abstract ulong GetCurrentTicks();

        public abstract ulong GetTickResolution();

        public abstract void Initialize(PspAppConfig config, PspArena arena, out DebugScreen? screen, out GuContext? gu);

        public abstract void PollController(GamePad gamePad);

        public abstract void Setup(PspAppConfig config);

        public abstract bool ShouldContinue(PspAppConfig config);

        public abstract void Shutdown(PspAppConfig config, bool cleanExit);

        #endregion
    }

    internal sealed class HardwarePspAppBackend : PspAppBackend
    {
        #region Fields

        private const int FontAtlasHeight = 64;
        private const int FontAtlasWidth = 128;
        private const int OverlayChunkCells = 128;

        private VramAllocation _depth;
        private unsafe uint* _displayList;
        private int _displayListCapacity;
        private VramAllocation _fb0;
        private VramAllocation _fb1;
        private VramAllocation _fontAtlas;
        private bool _guInitialized;
        private bool _hasFontAtlas;
        private VramAllocator? _vram;

        #endregion

        #region Public Methods

        public override void BeginFrame(PspAppConfig config, GuContext? gu, DebugScreen? screen)
        {
            if (gu is null)
            {
                return;
            }

            unsafe
            {
                gu.Start(GuContextType.Direct, _displayList, _displayListCapacity);
            }

            if (!_guInitialized)
            {
                gu.DrawBuffer(config.PixelFormat, _fb0.Offset, config.FramebufferStride);
                gu.DispBuffer(config.FramebufferWidth, config.FramebufferHeight, _fb1.Offset, config.FramebufferStride);

                if (config.EnableDepthBuffer)
                {
                    gu.DepthBuffer(_depth.Offset, config.FramebufferStride);
                    gu.DepthRange(0, ushort.MaxValue);
                    gu.DepthFunc(GuTestFunc.LessOrEqual);
                    gu.Enable(GuState.DepthTest);
                }
                else
                {
                    gu.DepthRange(0, ushort.MaxValue);
                    gu.Disable(GuState.DepthTest);
                }

                gu.Offset(2048 - (config.FramebufferWidth / 2), 2048 - (config.FramebufferHeight / 2));
                gu.Viewport(2048, 2048, config.FramebufferWidth, config.FramebufferHeight);
                gu.Scissor(0, 0, config.FramebufferWidth - 1, config.FramebufferHeight - 1);
                gu.Enable(GuState.ScissorTest);
                gu.Enable(GuState.ClipPlanes);
                gu.ShadeModel(GuShadeModel.Smooth);
                gu.FrontFace(GuFrontFace.CounterClockwise);
                gu.TexScale(1.0f, 1.0f);
                gu.TexOffset(0.0f, 0.0f);
                gu.Disable(GuState.CullFace);
                gu.Disable(GuState.Texture2D);
                gu.Disable(GuState.Lighting);
                gu.Disable(GuState.Blend);
                gu.Disable(GuState.AlphaTest);
                gu.Disable(GuState.Fog);
                gu.Disable(GuState.StencilTest);
                gu.Disable(GuState.ColorTest);
                gu.Disable(GuState.ColorLogicOp);

                _guInitialized = true;
            }
            else
            {
                gu.DrawBuffer(config.PixelFormat, gu.DrawOffset, config.FramebufferStride);
                gu.Scissor(0, 0, config.FramebufferWidth - 1, config.FramebufferHeight - 1);
                gu.Enable(GuState.ScissorTest);
                gu.ShadeModel(GuShadeModel.Smooth);
                gu.Disable(GuState.Texture2D);
                gu.Disable(GuState.Blend);
                gu.Disable(GuState.Lighting);
                gu.Disable(GuState.AlphaTest);
                gu.Disable(GuState.CullFace);

                if (config.EnableDepthBuffer)
                {
                    gu.Enable(GuState.DepthTest);
                }
                else
                {
                    gu.Disable(GuState.DepthTest);
                }
            }
        }

        public override PspArena CreateArena(PspAppConfig config)
        {
            return PspArena.CreateFromUserPartition(config.ArenaSize, "ZeroPspAppArena");
        }

        public override void EndFrame(PspAppConfig config, GuContext? gu, DebugScreen? screen)
        {
            if (gu is not null)
            {
                if (gu.IsActive)
                {
                    _ = gu.Finish(submitToHardware: true);
                }

                if (screen is not null && screen.HasDrawnCells && _hasFontAtlas)
                {
                    RenderDebugScreenOverlay(config, gu, screen);
                }

                if (config.WaitForVblank)
                {
                    _ = SceDisplay.sceDisplayWaitVblankStart();
                }

                uint newDrawOffset = gu.SwapBuffers(_vram!);

                if (screen is not null)
                {
                    unsafe
                    {
                        screen.SetNativeBuffer((uint*)((byte*)_vram!.BaseAddress + newDrawOffset));
                    }
                }

                return;
            }

            if (config.WaitForVblank)
            {
                _ = SceDisplay.sceDisplayWaitVblankStart();
            }
        }

        public override ulong GetCurrentTicks()
        {
            ulong tick = 0uL;

            unsafe
            {
                _ = SceRtc.sceRtcGetCurrentTick(&tick);
            }

            return tick;
        }

        public override ulong GetTickResolution()
        {
            return SceRtc.sceRtcGetTickResolution();
        }

        public override void Initialize(PspAppConfig config, PspArena arena, out DebugScreen? screen, out GuContext? gu)
        {
            _vram = VramAllocator.CreateFromHardware();
            int bpp = GetBytesPerPixel(config.PixelFormat);
            _fb0 = _vram.AllocateFramebuffer(config.FramebufferStride, config.FramebufferHeight, bpp);

            if (config.EnableGu)
            {
                _fb1 = _vram.AllocateFramebuffer(config.FramebufferStride, config.FramebufferHeight, bpp);
            }

            screen = null;

            if (config.EnableDebugScreen)
            {
                unsafe
                {
                    screen = new DebugScreen((uint*)_fb0.Pointer, config.FramebufferWidth, config.FramebufferHeight, config.FramebufferStride);
                }
            }

            gu = null;
            _hasFontAtlas = false;

            if (config.EnableGu)
            {
                if (config.EnableDepthBuffer)
                {
                    _depth = _vram.AllocateFramebuffer(config.FramebufferStride, config.FramebufferHeight, 2);
                }

                if (screen is not null)
                {
                    uint atlasBytes = (uint)(FontAtlasWidth * FontAtlasHeight * 4);

                    if (_vram.TryAllocateStatic(atlasBytes, alignment: 16u, out _fontAtlas))
                    {
                        PopulateFontAtlas(_fontAtlas);
                        _hasFontAtlas = true;
                        screen.SetPixelWritesEnabled(false);
                    }
                }

                _displayListCapacity = config.DisplayListCapacityWords;

                unsafe
                {
                    _displayList = arena.Allocate<uint>(_displayListCapacity, alignment: 16);
                }

                gu = new GuContext();
            }
        }

        public override void PollController(GamePad gamePad)
        {
            _ = gamePad.Poll();
        }

        public override void Setup(PspAppConfig config)
        {
            if (config.EnableCallbacks)
            {
                _ = PspCallbacks.SetupExitCallbacks();
            }

            GamePad.InitializeHardware();
            _ = SceDisplay.sceDisplaySetMode(0, config.FramebufferWidth, config.FramebufferHeight);

            unsafe
            {
                void* initialDisplayPtr = config.EnableGu ? _fb1.Pointer : _fb0.Pointer;
                _ = SceDisplay.sceDisplaySetFrameBuf(
                    initialDisplayPtr,
                    config.FramebufferStride,
                    (int)config.PixelFormat,
                    (int)PspDisplaySetBufSync.NextVblank);
            }
        }

        public override bool ShouldContinue(PspAppConfig config)
        {
            return !config.EnableCallbacks || PspCallbacks.IsRunning;
        }

        public override void Shutdown(PspAppConfig config, bool cleanExit)
        {
            _guInitialized = false;
            _hasFontAtlas = false;
            _vram = null;

            unsafe
            {
                _displayList = null;
            }

            if (cleanExit && config.ExitGameOnShutdown)
            {
                LoadExecForUser.sceKernelExitGame();
            }
        }

        #endregion

        #region Private Methods

        private void BeginOverlayPass(PspAppConfig config, GuContext gu, bool textured)
        {
            unsafe
            {
                gu.Start(GuContextType.Direct, _displayList, _displayListCapacity);
            }

            gu.DrawBuffer(config.PixelFormat, gu.DrawOffset, config.FramebufferStride);
            gu.Scissor(0, 0, config.FramebufferWidth - 1, config.FramebufferHeight - 1);
            gu.Enable(GuState.ScissorTest);
            gu.Disable(GuState.DepthTest);
            gu.Disable(GuState.CullFace);
            gu.Disable(GuState.Lighting);
            gu.Disable(GuState.AlphaTest);
            gu.Enable(GuState.Blend);
            gu.BlendFunc(GuBlendOp.Add, GuBlendFactor.SrcAlpha, GuBlendFactor.OneMinusSrcAlpha);

            if (textured)
            {
                gu.Enable(GuState.Texture2D);
                gu.TexMode(GuTexturePixelFormat.Psm8888, 0, swizzled: false);
                gu.TexImage(0, FontAtlasWidth, FontAtlasHeight, FontAtlasWidth, _fontAtlas);
                gu.TexFilter(GuTextureFilter.Nearest, GuTextureFilter.Nearest);
                gu.TexWrap(GuTextureWrap.Clamp, GuTextureWrap.Clamp);
                gu.TexFunc(GuTextureEffect.Modulate, GuTextureColorComponent.Rgba);
                gu.TexFlush();
            }
            else
            {
                gu.Disable(GuState.Texture2D);
            }
        }

        private void FlushGlyphOverlayChunk(PspAppConfig config, GuContext gu, ReadOnlySpan<TexturedSpriteVertex> vertices, ref bool listActive)
        {
            int requiredWords = (vertices.Length * 4) + 32;

            if (listActive && gu.CapacityWords - gu.WordCount < requiredWords)
            {
                _ = gu.Finish(submitToHardware: true);
                listActive = false;
            }

            if (!listActive)
            {
                BeginOverlayPass(config, gu, textured: true);
                listActive = true;
            }

            gu.DrawArray(
                GuPrimitive.Sprites,
                GuVertexFormat.Texture16Bit | GuVertexFormat.Color8888 | GuVertexFormat.Vertex16Bit | GuVertexFormat.Transform2D,
                vertices);
        }

        private void FlushSolidOverlayChunk(PspAppConfig config, GuContext gu, ReadOnlySpan<SolidSpriteVertex> vertices, ref bool listActive)
        {
            int requiredWords = (vertices.Length * 3) + 32;

            if (listActive && gu.CapacityWords - gu.WordCount < requiredWords)
            {
                _ = gu.Finish(submitToHardware: true);
                listActive = false;
            }

            if (!listActive)
            {
                BeginOverlayPass(config, gu, textured: false);
                listActive = true;
            }

            gu.DrawArray(
                GuPrimitive.Sprites,
                GuVertexFormat.Color8888 | GuVertexFormat.Vertex16Bit | GuVertexFormat.Transform2D,
                vertices);
        }

        private static int GetBytesPerPixel(PspDisplayPixelFormat format)
        {
            return format == PspDisplayPixelFormat.Psm8888 ? 4 : 2;
        }

        private static unsafe void PopulateFontAtlas(VramAllocation atlas)
        {
            nuint rawAddr = (nuint)atlas.Pointer;
            uint* pixels = (rawAddr >= 0x04000000u && rawAddr < 0x04200000u)
                ? (uint*)(rawAddr | 0x40000000u)
                : (uint*)atlas.Pointer;

            int totalPixels = FontAtlasWidth * FontAtlasHeight;

            for (int i = 0; i < totalPixels; i++)
            {
                pixels[i] = 0x00000000u;
            }

            for (int glyphIndex = 0; glyphIndex < 95; glyphIndex++)
            {
                char ch = (char)(' ' + glyphIndex);
                ReadOnlySpan<byte> glyph = BitmapFont8x8.GetGlyph(ch);
                int baseX = (glyphIndex & 15) * 8;
                int baseY = (glyphIndex >> 4) * 8;

                for (int py = 0; py < 8; py++)
                {
                    byte rowBits = glyph[py];
                    int rowOffset = ((baseY + py) * FontAtlasWidth) + baseX;

                    for (int px = 0; px < 8; px++)
                    {
                        bool set = (rowBits & (0x80 >> px)) != 0;
                        pixels[rowOffset + px] = set ? 0xFFFFFFFFu : 0x00000000u;
                    }
                }
            }

            UtilsForUser.sceKernelDcacheWritebackRange(atlas.Pointer, atlas.Size);
        }

        private void RenderDebugScreenOverlay(PspAppConfig config, GuContext gu, DebugScreen screen)
        {
            int rows = screen.Rows;
            int cols = screen.Columns;

            Span<SolidSpriteVertex> bgChunk = stackalloc SolidSpriteVertex[OverlayChunkCells * 2];
            int bgVertexCount = 0;
            bool bgListActive = false;

            for (int row = 0; row < rows; row++)
            {
                short y0 = (short)(row * 8);
                short y1 = (short)(y0 + 8);

                for (int col = 0; col < cols; col++)
                {
                    if (!screen.TryGetCell(col, row, out _, out _, out uint bgColor) || (bgColor & 0xFF000000u) == 0u)
                    {
                        continue;
                    }

                    short x0 = (short)(col * 8);
                    short x1 = (short)(x0 + 8);

                    bgChunk[bgVertexCount++] = new SolidSpriteVertex(bgColor, x0, y0, 0);
                    bgChunk[bgVertexCount++] = new SolidSpriteVertex(bgColor, x1, y1, 0);

                    if (bgVertexCount == bgChunk.Length)
                    {
                        FlushSolidOverlayChunk(config, gu, bgChunk.Slice(0, bgVertexCount), ref bgListActive);
                        bgVertexCount = 0;
                    }
                }
            }

            if (bgVertexCount > 0)
            {
                FlushSolidOverlayChunk(config, gu, bgChunk.Slice(0, bgVertexCount), ref bgListActive);
            }

            if (bgListActive)
            {
                _ = gu.Finish(submitToHardware: true);
            }

            Span<TexturedSpriteVertex> glyphChunk = stackalloc TexturedSpriteVertex[OverlayChunkCells * 2];
            int glyphVertexCount = 0;
            bool glyphListActive = false;

            for (int row = 0; row < rows; row++)
            {
                short y0 = (short)(row * 8);
                short y1 = (short)(y0 + 8);

                for (int col = 0; col < cols; col++)
                {
                    if (!screen.TryGetCell(col, row, out char ch, out uint fgColor, out _) || ch == ' ')
                    {
                        continue;
                    }

                    int glyphIndex = ch is >= ' ' and <= '~' ? ch - ' ' : '?' - ' ';
                    ushort u0 = (ushort)((glyphIndex & 15) * 8);
                    ushort v0 = (ushort)((glyphIndex >> 4) * 8);
                    ushort u1 = (ushort)(u0 + 8);
                    ushort v1 = (ushort)(v0 + 8);
                    short x0 = (short)(col * 8);
                    short x1 = (short)(x0 + 8);

                    glyphChunk[glyphVertexCount++] = new TexturedSpriteVertex(u0, v0, fgColor, x0, y0, 0);
                    glyphChunk[glyphVertexCount++] = new TexturedSpriteVertex(u1, v1, fgColor, x1, y1, 0);

                    if (glyphVertexCount == glyphChunk.Length)
                    {
                        FlushGlyphOverlayChunk(config, gu, glyphChunk.Slice(0, glyphVertexCount), ref glyphListActive);
                        glyphVertexCount = 0;
                    }
                }
            }

            if (glyphVertexCount > 0)
            {
                FlushGlyphOverlayChunk(config, gu, glyphChunk.Slice(0, glyphVertexCount), ref glyphListActive);
            }

            if (glyphListActive)
            {
                _ = gu.Finish(submitToHardware: true);
            }
        }

        #endregion
    }

    [StructLayout(LayoutKind.Sequential)]
    internal readonly struct SolidSpriteVertex
    {
        #region Fields

        public readonly uint Color;
        public readonly short X;
        public readonly short Y;
        public readonly short Z;
        public readonly short Padding;

        #endregion

        #region Constructors

        public SolidSpriteVertex(uint color, short x, short y, short z)
        {
            Color = color;
            X = x;
            Y = y;
            Z = z;
            Padding = 0;
        }

        #endregion
    }

    [StructLayout(LayoutKind.Sequential)]
    internal readonly struct TexturedSpriteVertex
    {
        #region Fields

        public readonly ushort U;
        public readonly ushort V;
        public readonly uint Color;
        public readonly short X;
        public readonly short Y;
        public readonly short Z;
        public readonly short Padding;

        #endregion

        #region Constructors

        public TexturedSpriteVertex(ushort u, ushort v, uint color, short x, short y, short z)
        {
            U = u;
            V = v;
            Color = color;
            X = x;
            Y = y;
            Z = z;
            Padding = 0;
        }

        #endregion
    }
}
