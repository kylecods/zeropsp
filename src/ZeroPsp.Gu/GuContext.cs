using System;
using System.Numerics;
using System.Runtime.InteropServices;

using ZeroPsp.Sys;
using ZeroPsp.Sys.Memory;

namespace ZeroPsp.Gu
{
    /// <summary>
    /// Clean-room PSP Graphics Engine (GE) display list builder operating on a caller-owned 16-byte aligned command buffer.
    /// </summary>
    /// <remarks>
    /// Exposes a safe managed API while keeping native pointer operations strictly internal.
    /// </remarks>
    public sealed class GuContext : IDisposable
    {
        #region Fields

        private bool _active;
        private int _capacityWords;
        private uint _clearColor;
        private ushort _clearDepth = 0xFFFF;
        private byte _clearStencil;
        private GuContextType _contextType;
        private unsafe uint* _currentPtr;
        private int _dispHeight = 272;
        private uint _dispOffset;
        private int _dispStride = 512;
        private int _dispWidth = 480;
        private PspDisplayPixelFormat _drawFormat = PspDisplayPixelFormat.Psm8888;
        private uint _drawOffset;
        private int _drawStride = 512;
        private int _finalWordCount;
        private uint[]? _managedList;
        private int _managedStartOffset;
        private GCHandle _pinnedListHandle;
        private bool _scissorEnabled = true;
        private int _scissorX0;
        private int _scissorX1 = 479;
        private int _scissorY0;
        private int _scissorY1 = 271;
        private unsafe uint* _startPtr;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the total capacity of the active display list buffer in 32-bit words.
        /// </summary>
        public int CapacityWords => _capacityWords;

        /// <summary>
        /// Gets the active display framebuffer EDRAM offset in bytes.
        /// </summary>
        public uint DisplayOffset => _dispOffset;

        /// <summary>
        /// Gets the active draw render-target framebuffer EDRAM offset in bytes.
        /// </summary>
        public uint DrawOffset => _drawOffset;

        /// <summary>
        /// Gets a value indicating whether a display list recording session is currently active.
        /// </summary>
        public bool IsActive => _active;

        /// <summary>
        /// Gets a value indicating whether custom scissor clipping is enabled.
        /// </summary>
        public bool IsScissorEnabled => _scissorEnabled;

        /// <summary>
        /// Gets the number of 32-bit words written to the current or most recently finished display list.
        /// </summary>
        public int WordCount
        {
            get
            {
                unsafe
                {
                    return _active && _startPtr is not null
                        ? (int)(_currentPtr - _startPtr)
                        : _finalWordCount;
                }
            }
        }

        /// <summary>
        /// Gets a read-only span over the 32-bit GE command words written in the current or most recently finished list.
        /// </summary>
        public ReadOnlySpan<uint> WrittenWords
        {
            get
            {
                if (_managedList is not null)
                {
                    return _managedList.AsSpan(_managedStartOffset, WordCount);
                }

                unsafe
                {
                    if (_startPtr is not null)
                    {
                        return new ReadOnlySpan<uint>(_startPtr, WordCount);
                    }
                }

                return ReadOnlySpan<uint>.Empty;
            }
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Configures framebuffer alpha blending equation and factors.
        /// </summary>
        /// <param name="op">The blend equation (<see cref="GuBlendOp"/>).</param>
        /// <param name="src">The source blend factor.</param>
        /// <param name="dst">The destination blend factor.</param>
        /// <param name="srcFix">24-bit RGB color when <paramref name="src"/> is <see cref="GuBlendFactor.Fix"/>.</param>
        /// <param name="dstFix">24-bit RGB color when <paramref name="dst"/> is <see cref="GuBlendFactor.Fix"/>.</param>
        /// <remarks>
        /// Emits <see cref="GeCommand.BlendFunc"/>, <see cref="GeCommand.BlendFixA"/>, and <see cref="GeCommand.BlendFixB"/>.
        /// </remarks>
        public void BlendFunc(GuBlendOp op, GuBlendFactor src, GuBlendFactor dst, uint srcFix = 0u, uint dstFix = 0u)
        {
            uint blendArg = (uint)src | ((uint)dst << 4) | ((uint)op << 8);
            SendCommand(GeCommand.BlendFunc, blendArg);
            SendCommand(GeCommand.BlendFixA, srcFix & 0x00FFFFFFu);
            SendCommand(GeCommand.BlendFixB, dstFix & 0x00FFFFFFu);
        }

        /// <summary>
        /// Records GE commands to clear the selected buffers across the active display dimensions.
        /// </summary>
        /// <param name="flags">Bitmask of buffers to clear (<see cref="GuClearFlags"/>).</param>
        /// <remarks>
        /// Returns immediately without emitting geometry when <paramref name="flags"/> is <see cref="GuClearFlags.None"/>.
        /// </remarks>
        public void Clear(GuClearFlags flags)
        {
            EnsureActive();

            if (flags == GuClearFlags.None)
            {
                return;
            }

            uint modeArg = 1u | (((uint)flags & 0x07u) << 8);
            SendCommand(GeCommand.ClearMode, modeArg);

            Span<ClearVertex> vertices = GetMemory<ClearVertex>(2);
            uint clearVal = (_clearColor & 0x00FFFFFFu) | ((uint)_clearStencil << 24);

            vertices[0] = new ClearVertex(clearVal, 0, 0, _clearDepth);
            vertices[1] = new ClearVertex(clearVal, (ushort)_dispWidth, (ushort)_dispHeight, _clearDepth);

            DrawArray<ClearVertex>(
                GuPrimitive.Sprites,
                GuVertexFormat.Color8888 | GuVertexFormat.Vertex16Bit | GuVertexFormat.Transform2D,
                vertices);

            SendCommand(GeCommand.ClearMode, 0u);
        }

        /// <summary>
        /// Sets the 32-bit ABGR color used by subsequent <see cref="Clear"/> calls.
        /// </summary>
        /// <param name="abgr">Color in <c>0xAABBGGRR</c> layout.</param>
        /// <remarks>
        /// Does not emit GE commands immediately; consumed when <see cref="Clear"/> runs.
        /// </remarks>
        public void ClearColor(uint abgr)
        {
            _clearColor = abgr;
        }

        /// <summary>
        /// Sets the 16-bit unsigned depth value used by subsequent <see cref="Clear"/> calls.
        /// </summary>
        /// <param name="depth">16-bit depth value (<c>0</c>–<c>65535</c>).</param>
        /// <remarks>
        /// PSP Z-buffer defaults to <c>0xFFFF</c> (far) or <c>0</c> depending on depth test direction.
        /// </remarks>
        public void ClearDepth(ushort depth)
        {
            _clearDepth = depth;
        }

        /// <summary>
        /// Sets the 8-bit stencil value used by subsequent <see cref="Clear"/> calls.
        /// </summary>
        /// <param name="stencil">8-bit stencil value.</param>
        /// <remarks>
        /// Stored in the alpha channel of inline clear vertices.
        /// </remarks>
        public void ClearStencil(byte stencil)
        {
            _clearStencil = stencil;
        }

        /// <summary>
        /// Configures the depth buffer address and stride in VRAM.
        /// </summary>
        /// <param name="vramOffset">16-byte aligned EDRAM relative offset.</param>
        /// <param name="strideWidth">Buffer stride width in pixels (must be a positive multiple of 64).</param>
        /// <remarks>
        /// Emits <see cref="GeCommand.ZBufPtr"/> and <see cref="GeCommand.ZBufWidth"/>.
        /// </remarks>
        public void DepthBuffer(uint vramOffset, int strideWidth)
        {
            ValidateStride(strideWidth);

            if ((vramOffset & 15u) != 0u)
            {
                throw new ArgumentOutOfRangeException(nameof(vramOffset), vramOffset, "Depth buffer VRAM offset must be 16-byte aligned.");
            }

            SendCommand(GeCommand.ZBufPtr, vramOffset & 0x00FFFFFFu);
            SendCommand(GeCommand.ZBufWidth, ((vramOffset >> 8) & 0x00FF0000u) | (uint)strideWidth);
        }

        /// <summary>
        /// Configures the hardware depth buffer comparison function.
        /// </summary>
        /// <param name="func">Comparison function (<see cref="GuTestFunc"/>).</param>
        /// <remarks>
        /// Emits <see cref="GeCommand.DepthFunc"/>.
        /// </remarks>
        public void DepthFunc(GuTestFunc func)
        {
            SendCommand(GeCommand.DepthFunc, (uint)func);
        }

        /// <summary>
        /// Configures the GE depth transform scale, center, and clamping bounds.
        /// </summary>
        /// <param name="near">16-bit depth value mapped to normalized device coordinate <c>-1</c> (<c>0..65535</c>).</param>
        /// <param name="far">16-bit depth value mapped to normalized device coordinate <c>+1</c> (<c>0..65535</c>).</param>
        /// <remarks>
        /// Emits <see cref="GeCommand.ViewportZScale"/>, <see cref="GeCommand.ViewportZCenter"/>, <see cref="GeCommand.MinZ"/>, and <see cref="GeCommand.MaxZ"/>.
        /// </remarks>
        public void DepthRange(int near, int far)
        {
            if (near < 0 || near > ushort.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(near), near, "Depth range near value must be between 0 and 65535.");
            }

            if (far < 0 || far > ushort.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(far), far, "Depth range far value must be between 0 and 65535.");
            }

            int minZ = Math.Min(near, far);
            int maxZ = Math.Max(near, far);

            SendCommandFloat(GeCommand.ViewportZScale, (far - near) * 0.5f);
            SendCommandFloat(GeCommand.ViewportZCenter, (far + near) * 0.5f);
            SendCommand(GeCommand.MinZ, (uint)minZ);
            SendCommand(GeCommand.MaxZ, (uint)maxZ);
        }

        /// <summary>
        /// Disables a GE hardware pipeline state.
        /// </summary>
        /// <param name="state">The pipeline state to disable.</param>
        /// <remarks>
        /// Disabling <see cref="GuState.ScissorTest"/> resets <c>Scissor1</c>/<c>Scissor2</c> to the full display bounds without modifying <see cref="GeCommand.ClipEnable"/>.
        /// </remarks>
        public void Disable(GuState state)
        {
            if (state == GuState.ScissorTest)
            {
                _scissorEnabled = false;
                EmitScissorRect(0, 0, _dispWidth - 1, _dispHeight - 1);

                return;
            }

            SendCommand(MapStateCommand(state), 0u);
        }

        /// <summary>
        /// Configures the display buffer parameters used by <see cref="SwapBuffers(VramAllocator)"/> and <see cref="Clear"/>.
        /// </summary>
        /// <param name="width">Visible display width in pixels (typically <c>480</c>).</param>
        /// <param name="height">Visible display height in pixels (typically <c>272</c>).</param>
        /// <param name="vramOffset">64-byte aligned EDRAM relative offset.</param>
        /// <param name="strideWidth">Framebuffer stride in pixels (must be a positive multiple of 64).</param>
        /// <remarks>
        /// Updates display geometry stored on this context for <see cref="SwapBuffers(VramAllocator)"/>.
        /// </remarks>
        public void DispBuffer(int width, int height, uint vramOffset, int strideWidth)
        {
            if (width <= 0 || width > 512)
            {
                throw new ArgumentOutOfRangeException(nameof(width), width, "Display width must be between 1 and 512 pixels.");
            }

            if (height <= 0 || height > 512)
            {
                throw new ArgumentOutOfRangeException(nameof(height), height, "Display height must be between 1 and 512 pixels.");
            }

            ValidateStride(strideWidth);

            if ((vramOffset & 63u) != 0u)
            {
                throw new ArgumentOutOfRangeException(nameof(vramOffset), vramOffset, "Display buffer VRAM offset must be 64-byte aligned.");
            }

            _dispWidth = width;
            _dispHeight = height;
            _dispOffset = vramOffset;
            _dispStride = strideWidth;

            if (_active)
            {
                SendCommand(GeCommand.Region1, 0u);
                SendCommand(GeCommand.Region2, ((uint)(height - 1) << 10) | (uint)(width - 1));
            }
        }

        /// <summary>
        /// Releases any pinned managed display list handle held by this context.
        /// </summary>
        /// <remarks>
        /// Safe to call multiple times.
        /// </remarks>
        public void Dispose()
        {
            ReleasePinnedManagedList();
            _active = false;
        }

        /// <summary>
        /// Issues a primitive draw call using the currently bound <c>Vaddr</c>/<c>Iaddr</c> registers.
        /// </summary>
        /// <param name="primitive">Primitive topology (<see cref="GuPrimitive"/>).</param>
        /// <param name="vertexType">Vertex component format bitmask (<see cref="GuVertexFormat"/>).</param>
        /// <param name="vertexCount">Number of vertices or indices (<c>0..65535</c>).</param>
        /// <remarks>
        /// Emits <see cref="GeCommand.Vtype"/> and <see cref="GeCommand.Prim"/>.
        /// </remarks>
        public void DrawArray(GuPrimitive primitive, GuVertexFormat vertexType, int vertexCount)
        {
            unsafe
            {
                DrawArrayCore(primitive, vertexType, vertexCount, null, null);
            }
        }

        /// <summary>
        /// Submits a non-indexed primitive draw call, staging external vertex spans inline inside the active display list when not already allocated via <see cref="GetMemory{TVertex}"/>.
        /// </summary>
        /// <typeparam name="TVertex">Unmanaged vertex struct type.</typeparam>
        /// <param name="primitive">Primitive topology (<see cref="GuPrimitive"/>).</param>
        /// <param name="vertexType">Vertex component format bitmask (<see cref="GuVertexFormat"/>).</param>
        /// <param name="vertices">Non-empty span of vertices (copied inline into the display list if external to it).</param>
        /// <remarks>
        /// Ensures vertices remain alive, pinned, and D-cache flushed until <see cref="Finish"/> completes hardware submission.
        /// </remarks>
        public void DrawArray<TVertex>(GuPrimitive primitive, GuVertexFormat vertexType, ReadOnlySpan<TVertex> vertices)
            where TVertex : unmanaged
        {
            unsafe
            {
                TVertex* vertexPtr = ResolveDisplayListSpan(vertices, nameof(vertices));
                DrawArrayCore(primitive, vertexType, vertices.Length, null, vertexPtr);
            }
        }

        /// <summary>
        /// Submits an indexed primitive draw call, staging external vertex or index spans inline inside the active display list when not already allocated via <see cref="GetMemory{T}"/>.
        /// </summary>
        /// <typeparam name="TVertex">Unmanaged vertex struct type.</typeparam>
        /// <typeparam name="TIndex">Unmanaged index type (<see cref="byte"/> or <see cref="ushort"/>).</typeparam>
        /// <param name="primitive">Primitive topology (<see cref="GuPrimitive"/>).</param>
        /// <param name="vertexType">Vertex component format bitmask (<see cref="GuVertexFormat"/>).</param>
        /// <param name="indices">Non-empty span of vertex indices (copied inline into the display list if external to it).</param>
        /// <param name="vertices">Non-empty span of vertices (copied inline into the display list if external to it).</param>
        /// <remarks>
        /// Ensures both vertices and indices remain alive, pinned, and D-cache flushed until <see cref="Finish"/> completes hardware submission.
        /// </remarks>
        public void DrawArray<TVertex, TIndex>(
            GuPrimitive primitive,
            GuVertexFormat vertexType,
            ReadOnlySpan<TIndex> indices,
            ReadOnlySpan<TVertex> vertices)
            where TVertex : unmanaged
            where TIndex : unmanaged
        {
            EnsureActive();

            if (indices.IsEmpty)
            {
                throw new ArgumentException("Span cannot be empty.", nameof(indices));
            }

            if (vertices.IsEmpty)
            {
                throw new ArgumentException("Span cannot be empty.", nameof(vertices));
            }

            unsafe
            {
                TVertex* vertexPtr = ResolveDisplayListSpan(vertices, nameof(vertices));
                TIndex* indexPtr = ResolveDisplayListSpan(indices, nameof(indices));
                DrawArrayCore(primitive, vertexType, indices.Length, indexPtr, vertexPtr);
            }
        }

        /// <summary>
        /// Configures the active render target framebuffer format, VRAM offset, and stride.
        /// </summary>
        /// <param name="format">Pixel storage format (<see cref="PspDisplayPixelFormat"/>).</param>
        /// <param name="vramOffset">64-byte aligned EDRAM relative offset.</param>
        /// <param name="strideWidth">Buffer stride width in pixels (must be a positive multiple of 64).</param>
        /// <remarks>
        /// Emits <see cref="GeCommand.FrameBufPsm"/>, <see cref="GeCommand.FrameBufPtr"/>, and <see cref="GeCommand.FrameBufWidth"/>.
        /// </remarks>
        public void DrawBuffer(PspDisplayPixelFormat format, uint vramOffset, int strideWidth)
        {
            ValidateStride(strideWidth);

            if ((vramOffset & 63u) != 0u)
            {
                throw new ArgumentOutOfRangeException(nameof(vramOffset), vramOffset, "Draw buffer VRAM offset must be 64-byte aligned.");
            }

            _drawFormat = format;
            _drawOffset = vramOffset;
            _drawStride = strideWidth;

            SendCommand(GeCommand.FrameBufPsm, (uint)format);
            EmitDrawBufferAddress();
        }

        /// <summary>
        /// Enables a GE hardware pipeline state.
        /// </summary>
        /// <param name="state">The pipeline state to enable.</param>
        /// <remarks>
        /// Enabling <see cref="GuState.ScissorTest"/> restores the configured <c>Scissor1</c>/<c>Scissor2</c> rectangle without modifying <see cref="GeCommand.ClipEnable"/>.
        /// </remarks>
        public void Enable(GuState state)
        {
            if (state == GuState.ScissorTest)
            {
                _scissorEnabled = true;
                EmitScissorRect(_scissorX0, _scissorY0, _scissorX1, _scissorY1);

                return;
            }

            SendCommand(MapStateCommand(state), 1u);
        }

        /// <summary>
        /// Terminates the current display list cleanly without calling PSP kernel syscalls.
        /// </summary>
        /// <returns>
        /// Total number of 32-bit words written to the display list buffer.
        /// </returns>
        /// <remarks>
        /// Emits <see cref="GeCommand.Finish"/>, <see cref="GeCommand.End"/>, and <see cref="GeCommand.Nop"/>; suitable for unit testing and <see cref="GuContextType.Send"/> lists.
        /// </remarks>
        public int EndList()
        {
            EnsureActive();
            EnsureCapacity(3);

            SendCommand(GeCommand.Finish, 0u);
            SendCommand(GeCommand.End, 0u);
            SendCommand(GeCommand.Nop, 0u);

            int words = WordCount;
            _finalWordCount = words;
            _active = false;
            ReleasePinnedManagedList();

            return words;
        }

        /// <summary>
        /// Terminates the display list and optionally flushes cache and submits it to the PSP GE hardware queue.
        /// </summary>
        /// <param name="submitToHardware">If <see langword="true"/> and started as <see cref="GuContextType.Direct"/>, flushes D-cache and submits via <c>sceGeListEnQueue</c>/<c>sceGeListSync</c>.</param>
        /// <returns>
        /// Total number of 32-bit words written to the display list buffer.
        /// </returns>
        /// <remarks>
        /// Pass <see langword="false"/> on host builds or when deferring submission via <c>sceGeListEnQueue</c>.
        /// </remarks>
        public int Finish(bool submitToHardware = false)
        {
            if (!submitToHardware || _contextType != GuContextType.Direct)
            {
                return EndList();
            }

            EnsureActive();
            EnsureCapacity(3);

            SendCommand(GeCommand.Finish, 0u);
            SendCommand(GeCommand.End, 0u);
            SendCommand(GeCommand.Nop, 0u);

            int words = WordCount;
            _finalWordCount = words;
            _active = false;

            try
            {
                unsafe
                {
                    uint byteLength = checked((uint)words * 4u);
                    UtilsForUser.sceKernelDcacheWritebackRange(_startPtr, byteLength);
                    int qid = SceGeUser.sceGeListEnQueue(_startPtr, null, -1, null);

                    if (qid >= 0)
                    {
                        _ = SceGeUser.sceGeListSync(qid, 0);
                        _ = SceGeUser.sceGeDrawSync(0);
                    }
                }
            }
            finally
            {
                ReleasePinnedManagedList();
            }

            return words;
        }

        /// <summary>
        /// Sets the front-facing triangle winding order used for backface culling.
        /// </summary>
        /// <param name="order">Front-face winding convention (<see cref="GuFrontFace"/>).</param>
        /// <remarks>
        /// Emits <see cref="GeCommand.FrontFace"/>. The GE register is inverted relative to <see cref="GuFrontFace"/>: it takes <c>1</c> for <see cref="GuFrontFace.Clockwise"/> and <c>0</c> for <see cref="GuFrontFace.CounterClockwise"/>.
        /// </remarks>
        public void FrontFace(GuFrontFace order)
        {
            uint registerValue = order switch
            {
                GuFrontFace.Clockwise => 1u,
                GuFrontFace.CounterClockwise => 0u,
                _ => throw new ArgumentOutOfRangeException(nameof(order), order, "Unsupported GE front-face winding order.")
            };

            SendCommand(GeCommand.FrontFace, registerValue);
        }

        /// <summary>
        /// Reserves inline vertex memory inside the display list and emits <see cref="GeCommand.Base"/> + <see cref="GeCommand.Jump"/> to skip past it during GE execution.
        /// </summary>
        /// <typeparam name="TVertex">Unmanaged vertex struct type.</typeparam>
        /// <param name="count">Number of vertex elements to reserve.</param>
        /// <returns>
        /// A <see cref="Span{T}"/> over the reserved inline vertex storage inside the display list buffer.
        /// </returns>
        /// <remarks>
        /// Pads reserved storage to a 4-byte word boundary so subsequent GE commands remain word-aligned.
        /// </remarks>
        public Span<TVertex> GetMemory<TVertex>(int count) where TVertex : unmanaged
        {
            unsafe
            {
                TVertex* ptr = GetMemoryPointer<TVertex>(count);

                return new Span<TVertex>(ptr, count);
            }
        }

        /// <summary>
        /// Sets the GE screen coordinate origin offset.
        /// </summary>
        /// <param name="offsetX">Horizontal offset in pixels (typically <c>2048 - 240</c>).</param>
        /// <param name="offsetY">Vertical offset in pixels (typically <c>2048 - 136</c>).</param>
        /// <remarks>
        /// Encoded in 1/16th pixel fixed-point (<c>offset &lt;&lt; 4</c>).
        /// </remarks>
        public void Offset(int offsetX, int offsetY)
        {
            if (offsetX < 0 || offsetX > 4095)
            {
                throw new ArgumentOutOfRangeException(nameof(offsetX), offsetX, "GE X offset must be between 0 and 4095.");
            }

            if (offsetY < 0 || offsetY > 4095)
            {
                throw new ArgumentOutOfRangeException(nameof(offsetY), offsetY, "GE Y offset must be between 0 and 4095.");
            }

            SendCommand(GeCommand.OffsetX, (uint)offsetX << 4);
            SendCommand(GeCommand.OffsetY, (uint)offsetY << 4);
        }

        /// <summary>
        /// Configures and activates the hardware clipping scissor rectangle.
        /// </summary>
        /// <param name="x0">Left inclusive pixel coordinate (<c>0..1023</c>).</param>
        /// <param name="y0">Top inclusive pixel coordinate (<c>0..1023</c>).</param>
        /// <param name="x1">Right inclusive pixel coordinate (<c>0..1023</c>).</param>
        /// <param name="y1">Bottom inclusive pixel coordinate (<c>0..1023</c>).</param>
        /// <remarks>
        /// Emits <see cref="GeCommand.Scissor1"/> and <see cref="GeCommand.Scissor2"/> and records the bounds for <see cref="Enable"/> / <see cref="Disable"/> of <see cref="GuState.ScissorTest"/>.
        /// </remarks>
        public void Scissor(int x0, int y0, int x1, int y1)
        {
            if (x0 < 0 || x0 > 1023 || x1 < x0 || x1 > 1023)
            {
                throw new ArgumentOutOfRangeException(nameof(x0), $"Invalid horizontal scissor bounds [{x0}..{x1}].");
            }

            if (y0 < 0 || y0 > 1023 || y1 < y0 || y1 > 1023)
            {
                throw new ArgumentOutOfRangeException(nameof(y0), $"Invalid vertical scissor bounds [{y0}..{y1}].");
            }

            _scissorX0 = x0;
            _scissorY0 = y0;
            _scissorX1 = x1;
            _scissorY1 = y1;
            _scissorEnabled = true;

            EmitScissorRect(x0, y0, x1, y1);
        }

        /// <summary>
        /// Appends a single 32-bit GE command packet to the active display list.
        /// </summary>
        /// <param name="command">The 8-bit GE opcode.</param>
        /// <param name="argument">The 24-bit argument value.</param>
        /// <remarks>
        /// Throws <see cref="InvalidOperationException"/> if the context is not started or the buffer is full.
        /// </remarks>
        public void SendCommand(GeCommand command, uint argument = 0u)
        {
            EnsureActive();
            EnsureCapacity(1);

            unsafe
            {
                *_currentPtr = GePacket.Pack(command, argument);
                _currentPtr++;
            }
        }

        /// <summary>
        /// Appends a single 32-bit GE command packet carrying a 24-bit truncated IEEE-754 float argument.
        /// </summary>
        /// <param name="command">The 8-bit GE opcode.</param>
        /// <param name="value">The floating-point argument.</param>
        /// <remarks>
        /// Encodes <paramref name="value"/> via <see cref="GePacket.PackFloat"/>.
        /// </remarks>
        public void SendCommandFloat(GeCommand command, float value)
        {
            EnsureActive();
            EnsureCapacity(1);

            unsafe
            {
                *_currentPtr = GePacket.PackFloat(command, value);
                _currentPtr++;
            }
        }

        /// <summary>
        /// Uploads a column-major 4x4 matrix to the specified GE hardware matrix register set.
        /// </summary>
        /// <param name="mode">Target matrix (<see cref="GuMatrixMode"/>).</param>
        /// <param name="columnMajor16">Span of 16 column-major floats.</param>
        /// <remarks>
        /// Projection uploads all 16 elements; World, View, and Texture upload 12 elements (4 columns of 3 elements each) per PSP GE hardware format.
        /// </remarks>
        public void SetMatrix(GuMatrixMode mode, ReadOnlySpan<float> columnMajor16)
        {
            if (columnMajor16.Length < 16)
            {
                throw new ArgumentException("Matrix span must contain at least 16 column-major floats.", nameof(columnMajor16));
            }

            if (mode == GuMatrixMode.Projection)
            {
                SendCommand(GeCommand.ProjMatrixNumber, 0u);

                for (int i = 0; i < 16; i++)
                {
                    SendCommandFloat(GeCommand.ProjMatrixData, columnMajor16[i]);
                }

                return;
            }

            (GeCommand numCmd, GeCommand dataCmd) = mode switch
            {
                GuMatrixMode.View => (GeCommand.ViewMatrixNumber, GeCommand.ViewMatrixData),
                GuMatrixMode.World => (GeCommand.WorldMatrixNumber, GeCommand.WorldMatrixData),
                GuMatrixMode.Texture => (GeCommand.TgenMatrixNumber, GeCommand.TgenMatrixData),
                _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unsupported GE matrix mode.")
            };

            SendCommand(numCmd, 0u);

            for (int col = 0; col < 4; col++)
            {
                int colOffset = col * 4;
                SendCommandFloat(dataCmd, columnMajor16[colOffset + 0]);
                SendCommandFloat(dataCmd, columnMajor16[colOffset + 1]);
                SendCommandFloat(dataCmd, columnMajor16[colOffset + 2]);
            }
        }

        /// <summary>
        /// Configures the polygon color shading model.
        /// </summary>
        /// <param name="mode">Shading mode (<see cref="GuShadeModel"/>).</param>
        /// <remarks>
        /// Emits <see cref="GeCommand.ShadeModel"/>.
        /// </remarks>
        public void ShadeModel(GuShadeModel mode)
        {
            SendCommand(GeCommand.ShadeModel, (uint)mode);
        }

        /// <summary>
        /// Begins recording a new GE display list into the specified managed <see cref="uint"/> array, pinning and aligning to 16 bytes internally.
        /// </summary>
        /// <param name="contextType">The execution mode (<see cref="GuContextType"/>).</param>
        /// <param name="list">Managed command buffer array (minimum 8 words to accommodate 16-byte alignment padding).</param>
        /// <remarks>
        /// Releases the internal pin automatically when <see cref="EndList"/>, <see cref="Finish"/>, or <see cref="Dispose"/> is called.
        /// </remarks>
        public void Start(GuContextType contextType, uint[] list)
        {
            ArgumentNullException.ThrowIfNull(list);

            if (list.Length < 8)
            {
                throw new ArgumentOutOfRangeException(nameof(list), list.Length, "Managed display list buffer must contain at least 8 words.");
            }

            ReleasePinnedManagedList();

            GCHandle handle = GCHandle.Alloc(list, GCHandleType.Pinned);

            unsafe
            {
                uint* basePtr = (uint*)handle.AddrOfPinnedObject();
                nuint misalignBytes = (16u - ((nuint)basePtr & 15u)) & 15u;
                int alignWords = (int)(misalignBytes / 4u);
                int usableCapacity = list.Length - alignWords;

                if (usableCapacity < 4)
                {
                    handle.Free();

                    throw new ArgumentOutOfRangeException(nameof(list), list.Length, "Managed display list buffer capacity after 16-byte alignment must be at least 4 words.");
                }

                _pinnedListHandle = handle;
                _managedList = list;
                _managedStartOffset = alignWords;
                _finalWordCount = 0;
                _contextType = contextType;
                _startPtr = basePtr + alignWords;
                _currentPtr = _startPtr;
                _capacityWords = usableCapacity;
                _active = true;
            }
        }

        /// <summary>
        /// Swaps <see cref="DrawOffset"/> and <see cref="DisplayOffset"/> without invoking display syscalls.
        /// </summary>
        /// <returns>
        /// The new draw buffer EDRAM offset in bytes.
        /// </returns>
        /// <remarks>
        /// Emits <see cref="GeCommand.FrameBufPtr"/> and <see cref="GeCommand.FrameBufWidth"/> for the new draw buffer when a display list is currently active.
        /// </remarks>
        public uint SwapBufferOffsets()
        {
            (_drawOffset, _dispOffset) = (_dispOffset, _drawOffset);

            if (_active)
            {
                EmitDrawBufferAddress();
            }

            return _drawOffset;
        }

        /// <summary>
        /// Swaps the active draw and display buffers and presents the newly completed frame via <c>sceDisplaySetFrameBuf</c>.
        /// </summary>
        /// <param name="vram">The <see cref="VramAllocator"/> whose EDRAM base owns the draw and display buffers.</param>
        /// <returns>
        /// The new draw buffer EDRAM offset in bytes.
        /// </returns>
        /// <remarks>
        /// Swaps <see cref="DrawOffset"/> and <see cref="DisplayOffset"/> first so the just-rendered draw buffer becomes the active display buffer.
        /// </remarks>
        public uint SwapBuffers(VramAllocator vram)
        {
            ArgumentNullException.ThrowIfNull(vram);

            unsafe
            {
                return SwapBuffers(vram.BaseAddress);
            }
        }

        /// <summary>
        /// Sets texture minification and magnification sampling filters.
        /// </summary>
        /// <param name="minFilter">Minification filter.</param>
        /// <param name="magFilter">Magnification filter (<see cref="GuTextureFilter.Nearest"/> or <see cref="GuTextureFilter.Linear"/>).</param>
        /// <remarks>
        /// Emits <see cref="GeCommand.TexFilter"/>.
        /// </remarks>
        public void TexFilter(GuTextureFilter minFilter, GuTextureFilter magFilter)
        {
            SendCommand(GeCommand.TexFilter, (uint)minFilter | ((uint)magFilter << 8));
        }

        /// <summary>
        /// Flushes the GE texture cache.
        /// </summary>
        /// <remarks>
        /// Emits <see cref="GeCommand.TexFlush"/>.
        /// </remarks>
        public void TexFlush()
        {
            SendCommand(GeCommand.TexFlush, 0u);
        }

        /// <summary>
        /// Sets the texture environment combine function and alpha usage.
        /// </summary>
        /// <param name="effect">Texture combine effect (<see cref="GuTextureEffect"/>).</param>
        /// <param name="component">Color/alpha usage (<see cref="GuTextureColorComponent"/>).</param>
        /// <param name="fragmentDouble">If <see langword="true"/>, doubles the resulting fragment brightness.</param>
        /// <remarks>
        /// Emits <see cref="GeCommand.TexFunc"/>.
        /// </remarks>
        public void TexFunc(GuTextureEffect effect, GuTextureColorComponent component, bool fragmentDouble = false)
        {
            uint arg = (uint)effect | ((uint)component << 8) | (fragmentDouble ? (1u << 16) : 0u);
            SendCommand(GeCommand.TexFunc, arg);
        }

        /// <summary>
        /// Binds a VRAM texture allocation and its dimensions for the specified mipmap level.
        /// </summary>
        /// <param name="mipmapLevel">Mipmap level (<c>0..7</c>).</param>
        /// <param name="width">Power-of-two texture width (<c>1..512</c>).</param>
        /// <param name="height">Power-of-two texture height (<c>1..512</c>).</param>
        /// <param name="bufferWidth">Texture row stride in texels.</param>
        /// <param name="vramTexture">16-byte aligned VRAM texture allocation.</param>
        /// <remarks>
        /// Emits <c>TexAddr0+level</c>, <c>TexBufWidth0+level</c>, and <c>TexSize0+level</c>.
        /// </remarks>
        public void TexImage(int mipmapLevel, int width, int height, int bufferWidth, VramAllocation vramTexture)
        {
            unsafe
            {
                TexImage(mipmapLevel, width, height, bufferWidth, vramTexture.Pointer);
            }
        }

        /// <summary>
        /// Configures texture pixel format, mipmap count, and hardware swizzle flag.
        /// </summary>
        /// <param name="format">Texel pixel format (<see cref="GuTexturePixelFormat"/>).</param>
        /// <param name="maxMipmaps">Maximum mipmap level (<c>0..7</c>).</param>
        /// <param name="swizzled">Whether the texture data is 16x8-byte swizzled.</param>
        /// <remarks>
        /// Emits <see cref="GeCommand.TexMode"/> and <see cref="GeCommand.TexPixelFormat"/>.
        /// </remarks>
        public void TexMode(GuTexturePixelFormat format, int maxMipmaps, bool swizzled)
        {
            if (maxMipmaps < 0 || maxMipmaps > 7)
            {
                throw new ArgumentOutOfRangeException(nameof(maxMipmaps), maxMipmaps, "Max mipmaps must be between 0 and 7.");
            }

            SendCommand(GeCommand.TexMode, (swizzled ? 1u : 0u) | ((uint)maxMipmaps << 16));
            SendCommand(GeCommand.TexPixelFormat, (uint)format);
        }

        /// <summary>
        /// Sets the UV texture coordinate translation offset.
        /// </summary>
        /// <param name="u">Horizontal texture coordinate offset.</param>
        /// <param name="v">Vertical texture coordinate offset.</param>
        /// <remarks>
        /// Emits <see cref="GeCommand.TexOffsetU"/> and <see cref="GeCommand.TexOffsetV"/>.
        /// </remarks>
        public void TexOffset(float u, float v)
        {
            SendCommandFloat(GeCommand.TexOffsetU, u);
            SendCommandFloat(GeCommand.TexOffsetV, v);
        }

        /// <summary>
        /// Sets the UV texture coordinate scale factors.
        /// </summary>
        /// <param name="u">Horizontal texture coordinate scale.</param>
        /// <param name="v">Vertical texture coordinate scale.</param>
        /// <remarks>
        /// Emits <see cref="GeCommand.TexScaleU"/> and <see cref="GeCommand.TexScaleV"/>.
        /// </remarks>
        public void TexScale(float u, float v)
        {
            SendCommandFloat(GeCommand.TexScaleU, u);
            SendCommandFloat(GeCommand.TexScaleV, v);
        }

        /// <summary>
        /// Sets texture coordinate wrapping modes for U and V axes.
        /// </summary>
        /// <param name="u">Horizontal wrap mode.</param>
        /// <param name="v">Vertical wrap mode.</param>
        /// <remarks>
        /// Emits <see cref="GeCommand.TexWrap"/>.
        /// </remarks>
        public void TexWrap(GuTextureWrap u, GuTextureWrap v)
        {
            SendCommand(GeCommand.TexWrap, (uint)u | ((uint)v << 8));
        }

        /// <summary>
        /// Configures the GE screen viewport scale and center transforms.
        /// </summary>
        /// <param name="centerX">Horizontal center in GE virtual screen space (typically <c>2048</c>).</param>
        /// <param name="centerY">Vertical center in GE virtual screen space (typically <c>2048</c>).</param>
        /// <param name="width">Viewport width in pixels (typically <c>480</c>).</param>
        /// <param name="height">Viewport height in pixels (typically <c>272</c>).</param>
        /// <remarks>
        /// Emits <see cref="GeCommand.ViewportXScale"/>, <see cref="GeCommand.ViewportYScale"/>, <see cref="GeCommand.ViewportXCenter"/>, and <see cref="GeCommand.ViewportYCenter"/>.
        /// </remarks>
        public void Viewport(int centerX, int centerY, int width, int height)
        {
            SendCommandFloat(GeCommand.ViewportXScale, width * 0.5f);
            SendCommandFloat(GeCommand.ViewportYScale, -height * 0.5f);
            SendCommandFloat(GeCommand.ViewportXCenter, centerX);
            SendCommandFloat(GeCommand.ViewportYCenter, centerY);
        }

        #endregion

        #region Internal Methods

        internal unsafe void DrawArray(GuPrimitive primitive, GuVertexFormat vertexType, int vertexCount, void* indices, void* vertices)
        {
            DrawArrayCore(primitive, vertexType, vertexCount, indices, vertices);
        }

        internal unsafe TVertex* GetMemoryPointer<TVertex>(int count) where TVertex : unmanaged
        {
            EnsureActive();

            if (count <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "Inline vertex count must be greater than zero.");
            }

            long totalBytes = (long)count * sizeof(TVertex);
            long payloadWordsLong = (totalBytes + 3L) / 4L;

            if (payloadWordsLong > int.MaxValue - 2)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "Requested inline vertex buffer exceeds display list word capacity.");
            }

            int payloadWords = (int)payloadWordsLong;
            EnsureCapacity(2 + payloadWords);

            uint* payloadPtr = _currentPtr + 2;
            uint* resumePtr = payloadPtr + payloadWords;
            nuint resumeAddr = (nuint)resumePtr;

            SendCommand(GeCommand.Base, (uint)((resumeAddr >> 8) & 0x00FF0000u));
            SendCommand(GeCommand.Jump, (uint)(resumeAddr & 0x00FFFFFFu));

            _currentPtr = resumePtr;

            return (TVertex*)payloadPtr;
        }

        internal unsafe void Start(GuContextType contextType, uint* list, int capacityWords)
        {
            if (list is null)
            {
                throw new ArgumentNullException(nameof(list), "Display list buffer pointer cannot be null.");
            }

            if (((nuint)list & 15u) != 0u)
            {
                throw new ArgumentException("Display list buffer must be 16-byte aligned for PSP GE DMA.", nameof(list));
            }

            if (capacityWords < 4)
            {
                throw new ArgumentOutOfRangeException(nameof(capacityWords), capacityWords, "Display list capacity must be at least 4 words.");
            }

            ReleasePinnedManagedList();

            _managedList = null;
            _managedStartOffset = 0;
            _finalWordCount = 0;
            _contextType = contextType;
            _startPtr = list;
            _currentPtr = list;
            _capacityWords = capacityWords;
            _active = true;
        }

        internal unsafe uint SwapBuffers(void* edramBase)
        {
            if (edramBase is null)
            {
                throw new ArgumentNullException(nameof(edramBase), "EDRAM base pointer cannot be null.");
            }

            uint newDrawOffset = SwapBufferOffsets();

            _ = SceDisplay.sceDisplaySetFrameBuf(
                (byte*)edramBase + _dispOffset,
                _dispStride,
                (int)_drawFormat,
                (int)PspDisplaySetBufSync.NextVblank);

            return newDrawOffset;
        }

        internal unsafe void TexImage(int mipmapLevel, int width, int height, int bufferWidth, void* data)
        {
            if (mipmapLevel < 0 || mipmapLevel > 7)
            {
                throw new ArgumentOutOfRangeException(nameof(mipmapLevel), mipmapLevel, "Mipmap level must be between 0 and 7.");
            }

            if (data is null)
            {
                throw new ArgumentNullException(nameof(data), "Texture data pointer cannot be null.");
            }

            if (((nuint)data & 15u) != 0u)
            {
                throw new ArgumentException("Texture data pointer must be 16-byte aligned for PSP GE.", nameof(data));
            }

            if (bufferWidth <= 0 || bufferWidth > 2048)
            {
                throw new ArgumentOutOfRangeException(nameof(bufferWidth), bufferWidth, "Texture buffer stride must be between 1 and 2048.");
            }

            uint logW = ValidatePowerOfTwoDimension(width, nameof(width));
            uint logH = ValidatePowerOfTwoDimension(height, nameof(height));
            nuint addr = (nuint)data;

            SendCommand((GeCommand)((byte)GeCommand.TexAddr0 + mipmapLevel), (uint)(addr & 0x00FFFFFFu));
            SendCommand((GeCommand)((byte)GeCommand.TexBufWidth0 + mipmapLevel), ((uint)((addr >> 8) & 0x00FF0000u)) | (uint)bufferWidth);
            SendCommand((GeCommand)((byte)GeCommand.TexSize0 + mipmapLevel), (logH << 8) | logW);
        }

        #endregion

        #region Private Methods

        private unsafe void DrawArrayCore(GuPrimitive primitive, GuVertexFormat vertexType, int vertexCount, void* indices, void* vertices)
        {
            if (vertexCount < 0 || vertexCount > ushort.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(vertexCount), vertexCount, "Vertex count must be between 0 and 65535.");
            }

            SendCommand(GeCommand.Vtype, (uint)vertexType);

            if (vertices is not null)
            {
                nuint vAddr = (nuint)vertices;
                SendCommand(GeCommand.Base, (uint)((vAddr >> 8) & 0x00FF0000u));
                SendCommand(GeCommand.Vaddr, (uint)(vAddr & 0x00FFFFFFu));
            }

            if (indices is not null)
            {
                nuint iAddr = (nuint)indices;
                SendCommand(GeCommand.Base, (uint)((iAddr >> 8) & 0x00FF0000u));
                SendCommand(GeCommand.Iaddr, (uint)(iAddr & 0x00FFFFFFu));
            }

            uint primArg = ((uint)primitive << 16) | (uint)vertexCount;
            SendCommand(GeCommand.Prim, primArg);
        }

        private void EmitDrawBufferAddress()
        {
            SendCommand(GeCommand.FrameBufPtr, _drawOffset & 0x00FFFFFFu);
            SendCommand(GeCommand.FrameBufWidth, ((_drawOffset >> 8) & 0x00FF0000u) | (uint)_drawStride);
        }

        private void EmitScissorRect(int x0, int y0, int x1, int y1)
        {
            SendCommand(GeCommand.Scissor1, ((uint)y0 << 10) | (uint)x0);
            SendCommand(GeCommand.Scissor2, ((uint)y1 << 10) | (uint)x1);
        }

        private unsafe void EnsureActive()
        {
            if (!_active || _startPtr is null)
            {
                throw new InvalidOperationException("GuContext is not active; call Start() before issuing GE commands.");
            }
        }

        private void EnsureCapacity(int requiredWords)
        {
            int used = WordCount;

            if (used + requiredWords > _capacityWords)
            {
                throw new InvalidOperationException($"GuContext display list buffer overflow: required {requiredWords} word(s), remaining {_capacityWords - used} of {_capacityWords}.");
            }
        }

        private unsafe bool IsInsideActiveList(void* ptr, nuint byteLength)
        {
            if (_startPtr is null || _currentPtr is null || ptr is null)
            {
                return false;
            }

            nuint startAddr = (nuint)_startPtr;
            nuint endAddr = (nuint)_currentPtr;
            nuint addr = (nuint)ptr;

            return addr >= startAddr && addr <= endAddr && byteLength <= endAddr - addr;
        }

        private static GeCommand MapStateCommand(GuState state)
        {
            return state switch
            {
                GuState.AlphaTest => GeCommand.AlphaTestEnable,
                GuState.DepthTest => GeCommand.DepthTestEnable,
                GuState.StencilTest => GeCommand.StencilTestEnable,
                GuState.Blend => GeCommand.AlphaBlendEnable,
                GuState.CullFace => GeCommand.CullFaceEnable,
                GuState.Dither => GeCommand.DitherEnable,
                GuState.Fog => GeCommand.FogEnable,
                GuState.ClipPlanes => GeCommand.ClipEnable,
                GuState.Texture2D => GeCommand.Texture2DEnable,
                GuState.Lighting => GeCommand.LightEnable,
                GuState.LineSmooth => GeCommand.AntiAliasEnable,
                GuState.PatchCull => GeCommand.PatchCullEnable,
                GuState.ColorTest => GeCommand.ColorTestEnable,
                GuState.ColorLogicOp => GeCommand.LogicalOpEnable,
                _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Unsupported GE render state.")
            };
        }

        private unsafe void ReleasePinnedManagedList()
        {
            if (_pinnedListHandle.IsAllocated)
            {
                _pinnedListHandle.Free();
                _startPtr = null;
                _currentPtr = null;
            }
        }

        private unsafe T* ResolveDisplayListSpan<T>(ReadOnlySpan<T> data, string paramName)
            where T : unmanaged
        {
            EnsureActive();

            if (data.IsEmpty)
            {
                throw new ArgumentException("Span cannot be empty.", paramName);
            }

            nuint byteLength = checked((nuint)data.Length * (nuint)sizeof(T));

            fixed (T* srcPtr = data)
            {
                if (IsInsideActiveList(srcPtr, byteLength))
                {
                    return srcPtr;
                }
            }

            T* stagedPtr = GetMemoryPointer<T>(data.Length);
            data.CopyTo(new Span<T>(stagedPtr, data.Length));

            return stagedPtr;
        }

        private static uint ValidatePowerOfTwoDimension(int dimension, string paramName)
        {
            if (dimension <= 0 || dimension > 512 || (dimension & (dimension - 1)) != 0)
            {
                throw new ArgumentOutOfRangeException(paramName, dimension, "PSP GE texture dimension must be a power of two between 1 and 512.");
            }

            return (uint)BitOperations.TrailingZeroCount(dimension);
        }

        private static void ValidateStride(int strideWidth)
        {
            if (strideWidth <= 0 || (strideWidth & 63) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(strideWidth), strideWidth, "Buffer stride width must be a positive multiple of 64 pixels.");
            }
        }

        #endregion
    }

    [StructLayout(LayoutKind.Sequential)]
    internal readonly struct ClearVertex
    {
        #region Fields

        public readonly uint Color;
        public readonly ushort X;
        public readonly ushort Y;
        public readonly ushort Z;
        public readonly ushort Padding;

        #endregion

        #region Constructors

        public ClearVertex(uint color, ushort x, ushort y, ushort z)
        {
            Color = color;
            X = x;
            Y = y;
            Z = z;
            Padding = 0;
        }

        #endregion
    }
}
