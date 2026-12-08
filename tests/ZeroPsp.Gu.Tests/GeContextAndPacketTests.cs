using System;
using System.Runtime.InteropServices;

using FluentAssertions;

using Xunit;

using ZeroPsp.Sys;

namespace ZeroPsp.Gu.Tests
{
    public sealed unsafe class GeContextAndPacketTests
    {
        #region Public Methods

        [Fact]
        public void GePacket_PackAndPackFloat_ProduceExactWordsAndDecodeBack()
        {
            uint packet = GePacket.Pack(GeCommand.BlendFunc, 0x12345678u);
            packet.Should().Be(0xDF345678u);
            GePacket.DecodeCommand(packet).Should().Be(GeCommand.BlendFunc);
            GePacket.DecodeArgument(packet).Should().Be(0x00345678u);

            uint floatPacket = GePacket.PackFloat(GeCommand.ViewportXScale, 240.0f);
            floatPacket.Should().Be(0x42437000u);
            GePacket.DecodeCommand(floatPacket).Should().Be(GeCommand.ViewportXScale);
            GePacket.DecodeArgument(floatPacket).Should().Be(0x00437000u);
        }

        [Fact]
        public void GuContext_EnableAndDisable_EmitHardwareRenderStateRegisterWords()
        {
            uint[] managedList = new uint[64];

            using (GuContext gu = new GuContext())
            {
                gu.Start(GuContextType.Send, managedList);

                GuState[] states =
                [
                    GuState.Lighting,
                    GuState.ClipPlanes,
                    GuState.CullFace,
                    GuState.Texture2D,
                    GuState.Fog,
                    GuState.Dither,
                    GuState.Blend,
                    GuState.AlphaTest,
                    GuState.DepthTest,
                    GuState.StencilTest,
                    GuState.LineSmooth,
                    GuState.PatchCull,
                    GuState.ColorTest,
                    GuState.ColorLogicOp
                ];

                foreach (GuState state in states)
                {
                    gu.Enable(state);
                    gu.Disable(state);
                }

                int count = gu.EndList();

                // Raw GE register numbers: LTE 0x17, CPE 0x1C, BCE 0x1D, TME 0x1E, FGE 0x1F, DTE 0x20, ABE 0x21,
                // ATE 0x22, ZTE 0x23, STE 0x24, AAE 0x25, PCE 0x26, CTE 0x27, LOE 0x28 (0x18-0x1B are the per-light enables).
                uint[] expectedWords =
                [
                    0x17000001u, 0x17000000u,
                    0x1C000001u, 0x1C000000u,
                    0x1D000001u, 0x1D000000u,
                    0x1E000001u, 0x1E000000u,
                    0x1F000001u, 0x1F000000u,
                    0x20000001u, 0x20000000u,
                    0x21000001u, 0x21000000u,
                    0x22000001u, 0x22000000u,
                    0x23000001u, 0x23000000u,
                    0x24000001u, 0x24000000u,
                    0x25000001u, 0x25000000u,
                    0x26000001u, 0x26000000u,
                    0x27000001u, 0x27000000u,
                    0x28000001u, 0x28000000u,
                    0x0F000000u,
                    0x0C000000u,
                    0x00000000u
                ];

                count.Should().Be(31);
                gu.WrittenWords.ToArray().Should().Equal(expectedWords);
            }
        }

        [Fact]
        public void GuContext_ClearNoneAndTexImageAlignment_BehaveAsSpecified()
        {
            const int capacity = 32;
            uint* list = (uint*)NativeMemory.AlignedAlloc(capacity * sizeof(uint), 16);

            try
            {
                GuContext gu = new();
                gu.Start(GuContextType.Send, list, capacity);
                gu.Clear(GuClearFlags.None);
                gu.WordCount.Should().Be(0);

                Action unalignedTex = () => gu.TexImage(0, 64, 64, 64, (void*)0x04000004);
                unalignedTex.Should().Throw<ArgumentException>()
                    .WithMessage("Texture data pointer must be 16-byte aligned for PSP GE. (Parameter 'data')");

                _ = gu.EndList();
            }
            finally
            {
                NativeMemory.AlignedFree(list);
            }
        }

        [Fact]
        public void GuContext_DisplayListCommands_EmitExactHardwarePackets()
        {
            const int capacity = 256;
            uint* list = (uint*)NativeMemory.AlignedAlloc(capacity * sizeof(uint), 16);

            try
            {
                GuContext gu = new();
                gu.Start(GuContextType.Send, list, capacity);
                gu.IsActive.Should().BeTrue();
                gu.CapacityWords.Should().Be(capacity);

                gu.DrawBuffer(PspDisplayPixelFormat.Psm8888, 0x00000000u, 512);
                gu.DispBuffer(480, 272, 0x00088000u, 512);
                gu.DepthBuffer(0x00110000u, 512);
                gu.Offset(2048 - 240, 2048 - 136);
                gu.Viewport(2048, 2048, 480, 272);
                gu.Scissor(0, 0, 480, 272);
                gu.Enable(GuState.Blend);
                gu.Disable(GuState.CullFace);
                gu.BlendFunc(GuBlendOp.Add, GuBlendFactor.SrcAlpha, GuBlendFactor.OneMinusSrcAlpha, 0x00112233u, 0x00445566u);
                gu.TexMode(GuTexturePixelFormat.Psm8888, 0, swizzled: true);
                gu.TexImage(0, 64, 32, 64, (void*)0x04123400);
                gu.TexFilter(GuTextureFilter.Linear, GuTextureFilter.Nearest);
                gu.TexWrap(GuTextureWrap.Clamp, GuTextureWrap.Repeat);
                gu.TexFunc(GuTextureEffect.Modulate, GuTextureColorComponent.Rgba);
                gu.TexFlush();

                gu.ClearColor(0xFF112233u);
                gu.ClearDepth(0xABCD);
                gu.ClearStencil(0x7F);
                gu.Clear(GuClearFlags.ColorBuffer | GuClearFlags.DepthBuffer);

                int count = gu.EndList();
                gu.IsActive.Should().BeFalse();

                uint* expectedClearVerticesAddr = list + 30 + 2;
                nuint expectedClearResume = (nuint)(expectedClearVerticesAddr + 6);
                nuint vAddr = (nuint)expectedClearVerticesAddr;

                uint[] expectedWords =
                [
                    GePacket.Pack(GeCommand.FrameBufPsm, 3u),
                    GePacket.Pack(GeCommand.FrameBufPtr, 0x00000000u),
                    GePacket.Pack(GeCommand.FrameBufWidth, 512u),
                    GePacket.Pack(GeCommand.Region1, 0u),
                    GePacket.Pack(GeCommand.Region2, (271u << 10) | 479u),
                    GePacket.Pack(GeCommand.ZBufPtr, 0x00110000u),
                    GePacket.Pack(GeCommand.ZBufWidth, 512u),
                    GePacket.Pack(GeCommand.OffsetX, 1808u << 4),
                    GePacket.Pack(GeCommand.OffsetY, 1912u << 4),
                    GePacket.PackFloat(GeCommand.ViewportXScale, 240.0f),
                    GePacket.PackFloat(GeCommand.ViewportYScale, -136.0f),
                    GePacket.PackFloat(GeCommand.ViewportXCenter, 2048.0f),
                    GePacket.PackFloat(GeCommand.ViewportYCenter, 2048.0f),
                    GePacket.Pack(GeCommand.Scissor1, 0u),
                    GePacket.Pack(GeCommand.Scissor2, (272u << 10) | 480u),
                    GePacket.Pack(GeCommand.AlphaBlendEnable, 1u),
                    GePacket.Pack(GeCommand.CullFaceEnable, 0u),
                    GePacket.Pack(GeCommand.BlendFunc, 0x00000032u),
                    GePacket.Pack(GeCommand.BlendFixA, 0x00112233u),
                    GePacket.Pack(GeCommand.BlendFixB, 0x00445566u),
                    GePacket.Pack(GeCommand.TexMode, 1u),
                    GePacket.Pack(GeCommand.TexPixelFormat, 3u),
                    GePacket.Pack(GeCommand.TexAddr0, 0x00123400u),
                    GePacket.Pack(GeCommand.TexBufWidth0, 0x00040040u),
                    GePacket.Pack(GeCommand.TexSize0, (5u << 8) | 6u),
                    GePacket.Pack(GeCommand.TexFilter, 0x00000001u),
                    GePacket.Pack(GeCommand.TexWrap, 0x00000001u),
                    GePacket.Pack(GeCommand.TexFunc, 0x00000100u),
                    GePacket.Pack(GeCommand.TexFlush, 0u),
                    GePacket.Pack(GeCommand.ClearMode, 0x00000501u),
                    GePacket.Pack(GeCommand.Base, (uint)((expectedClearResume >> 8) & 0x00FF0000u)),
                    GePacket.Pack(GeCommand.Jump, (uint)(expectedClearResume & 0x00FFFFFFu)),
                    0x7F112233u,
                    0x00000000u,
                    0x0000ABCDu,
                    0x7F112233u,
                    ((uint)272 << 16) | 480u,
                    0x0000ABCDu,
                    GePacket.Pack(GeCommand.Vtype, (uint)(GuVertexFormat.Color8888 | GuVertexFormat.Vertex16Bit | GuVertexFormat.Transform2D)),
                    GePacket.Pack(GeCommand.Base, (uint)((vAddr >> 8) & 0x00FF0000u)),
                    GePacket.Pack(GeCommand.Vaddr, (uint)(vAddr & 0x00FFFFFFu)),
                    GePacket.Pack(GeCommand.Prim, ((uint)GuPrimitive.Sprites << 16) | 2u),
                    GePacket.Pack(GeCommand.ClearMode, 0u),
                    GePacket.Pack(GeCommand.Finish, 0u),
                    GePacket.Pack(GeCommand.End, 0u),
                    GePacket.Pack(GeCommand.Nop, 0u)
                ];

                count.Should().Be(46);
                new ReadOnlySpan<uint>(list, count).ToArray().Should().Equal(expectedWords);
            }
            finally
            {
                NativeMemory.AlignedFree(list);
            }
        }

        [Fact]
        public void GuContext_DepthRangeDepthFuncFrontFaceShadeModelAndTexTransform_EmitExactPacketsAndValidateBounds()
        {
            uint[] managedList = new uint[64];

            using (GuContext gu = new GuContext())
            {
                gu.Start(GuContextType.Send, managedList);

                Action badNear = () => gu.DepthRange(-1, 65535);
                badNear.Should().Throw<ArgumentOutOfRangeException>()
                    .WithMessage($"Depth range near value must be between 0 and 65535. (Parameter 'near'){Environment.NewLine}Actual value was -1.");

                Action badFar = () => gu.DepthRange(0, 65536);
                badFar.Should().Throw<ArgumentOutOfRangeException>()
                    .WithMessage($"Depth range far value must be between 0 and 65535. (Parameter 'far'){Environment.NewLine}Actual value was 65536.");

                gu.DepthRange(0, 65535);
                gu.DepthFunc(GuTestFunc.LessOrEqual);
                gu.FrontFace(GuFrontFace.CounterClockwise);
                gu.FrontFace(GuFrontFace.Clockwise);
                gu.ShadeModel(GuShadeModel.Smooth);
                gu.TexScale(1.0f, 2.0f);
                gu.TexOffset(0.25f, 0.5f);

                int words = gu.EndList();
                words.Should().Be(15);

                uint[] expected =
                [
                    GePacket.PackFloat(GeCommand.ViewportZScale, 32767.5f),
                    GePacket.PackFloat(GeCommand.ViewportZCenter, 32767.5f),
                    GePacket.Pack(GeCommand.MinZ, 0u),
                    GePacket.Pack(GeCommand.MaxZ, 65535u),
                    GePacket.Pack(GeCommand.DepthFunc, 5u),
                    GePacket.Pack(GeCommand.FrontFace, 0u),
                    GePacket.Pack(GeCommand.FrontFace, 1u),
                    GePacket.Pack(GeCommand.ShadeModel, 1u),
                    GePacket.PackFloat(GeCommand.TexScaleU, 1.0f),
                    GePacket.PackFloat(GeCommand.TexScaleV, 2.0f),
                    GePacket.PackFloat(GeCommand.TexOffsetU, 0.25f),
                    GePacket.PackFloat(GeCommand.TexOffsetV, 0.5f),
                    GePacket.Pack(GeCommand.Finish, 0u),
                    GePacket.Pack(GeCommand.End, 0u),
                    GePacket.Pack(GeCommand.Nop, 0u)
                ];

                gu.WrittenWords.ToArray().Should().Equal(expected);
            }
        }

        [Fact]
        public void GuContext_DrawArrayExternalManagedAndIndexedSpans_StageCopiesInlineIntoDisplayList()
        {
            uint[] managedList = new uint[128];
            TestVertex[] externalVertices =
            [
                new TestVertex(1.0f, 2.0f, 3.0f),
                new TestVertex(4.0f, 5.0f, 6.0f),
                new TestVertex(7.0f, 8.0f, 9.0f)
            ];
            ushort[] externalIndices = [0, 1, 2];

            using (GuContext gu = new GuContext())
            {
                gu.Start(GuContextType.Send, managedList);

                Action emptyVerts = () => gu.DrawArray(
                    GuPrimitive.Triangles,
                    GuVertexFormat.Vertex32BitF | GuVertexFormat.Transform3D,
                    ReadOnlySpan<TestVertex>.Empty);
                emptyVerts.Should().Throw<ArgumentException>()
                    .WithMessage("Span cannot be empty. (Parameter 'vertices')");

                Action emptyIndices = () => gu.DrawArray<TestVertex, ushort>(
                    GuPrimitive.Triangles,
                    GuVertexFormat.Index16Bit | GuVertexFormat.Vertex32BitF | GuVertexFormat.Transform3D,
                    ReadOnlySpan<ushort>.Empty,
                    externalVertices);
                emptyIndices.Should().Throw<ArgumentException>()
                    .WithMessage("Span cannot be empty. (Parameter 'indices')");

                Action missingVerticesWithIndices = () => gu.DrawArray<TestVertex, ushort>(
                    GuPrimitive.Triangles,
                    GuVertexFormat.Index16Bit | GuVertexFormat.Vertex32BitF | GuVertexFormat.Transform3D,
                    externalIndices,
                    ReadOnlySpan<TestVertex>.Empty);
                missingVerticesWithIndices.Should().Throw<ArgumentException>()
                    .WithMessage("Span cannot be empty. (Parameter 'vertices')");

                gu.WordCount.Should().Be(0);

                gu.DrawArray<TestVertex>(
                    GuPrimitive.Triangles,
                    GuVertexFormat.Vertex32BitF | GuVertexFormat.Transform3D,
                    externalVertices);

                gu.DrawArray<TestVertex, ushort>(
                    GuPrimitive.Triangles,
                    GuVertexFormat.Index16Bit | GuVertexFormat.Vertex32BitF | GuVertexFormat.Transform3D,
                    externalIndices,
                    externalVertices);

                int wordCount = gu.EndList();

                wordCount.Should().Be(39);
                ReadOnlySpan<uint> words = gu.WrittenWords;
                words.Length.Should().Be(39);

                GePacket.DecodeCommand(words[0]).Should().Be(GeCommand.Base);
                GePacket.DecodeCommand(words[1]).Should().Be(GeCommand.Jump);
                words[2].Should().Be(BitConverter.SingleToUInt32Bits(1.0f));
                words[10].Should().Be(BitConverter.SingleToUInt32Bits(9.0f));
                words[11].Should().Be(GePacket.Pack(GeCommand.Vtype, (uint)(GuVertexFormat.Vertex32BitF | GuVertexFormat.Transform3D)));
                words[14].Should().Be(GePacket.Pack(GeCommand.Prim, ((uint)GuPrimitive.Triangles << 16) | 3u));

                GePacket.DecodeCommand(words[15]).Should().Be(GeCommand.Base);
                GePacket.DecodeCommand(words[16]).Should().Be(GeCommand.Jump);
                words[17].Should().Be(BitConverter.SingleToUInt32Bits(1.0f));
                words[25].Should().Be(BitConverter.SingleToUInt32Bits(9.0f));

                GePacket.DecodeCommand(words[26]).Should().Be(GeCommand.Base);
                GePacket.DecodeCommand(words[27]).Should().Be(GeCommand.Jump);
                words[28].Should().Be(0x00010000u);
                words[29].Should().Be(0x00000002u);

                words[30].Should().Be(GePacket.Pack(GeCommand.Vtype, (uint)(GuVertexFormat.Index16Bit | GuVertexFormat.Vertex32BitF | GuVertexFormat.Transform3D)));
                GePacket.DecodeCommand(words[31]).Should().Be(GeCommand.Base);
                GePacket.DecodeCommand(words[32]).Should().Be(GeCommand.Vaddr);
                GePacket.DecodeCommand(words[33]).Should().Be(GeCommand.Base);
                GePacket.DecodeCommand(words[34]).Should().Be(GeCommand.Iaddr);
                words[35].Should().Be(GePacket.Pack(GeCommand.Prim, ((uint)GuPrimitive.Triangles << 16) | 3u));
                words[36].Should().Be(GePacket.Pack(GeCommand.Finish, 0u));
                words[37].Should().Be(GePacket.Pack(GeCommand.End, 0u));
                words[38].Should().Be(GePacket.Pack(GeCommand.Nop, 0u));

                fixed (uint* wordsPtr = words)
                fixed (TestVertex* extVertPtr = externalVertices)
                fixed (ushort* extIndexPtr = externalIndices)
                {
                    nuint stagedVertAddr1 = (nuint)(wordsPtr + 2);
                    uint encodedVertAddr1 = GePacket.DecodeArgument(words[13]) | ((GePacket.DecodeArgument(words[12]) & 0x00FF0000u) << 8);
                    encodedVertAddr1.Should().Be((uint)stagedVertAddr1);
                    ((nuint)encodedVertAddr1).Should().NotBe((nuint)extVertPtr);

                    nuint stagedVertAddr2 = (nuint)(wordsPtr + 17);
                    uint encodedVertAddr2 = GePacket.DecodeArgument(words[32]) | ((GePacket.DecodeArgument(words[31]) & 0x00FF0000u) << 8);
                    encodedVertAddr2.Should().Be((uint)stagedVertAddr2);

                    nuint stagedIndexAddr2 = (nuint)(wordsPtr + 28);
                    uint encodedIndexAddr2 = GePacket.DecodeArgument(words[34]) | ((GePacket.DecodeArgument(words[33]) & 0x00FF0000u) << 8);
                    encodedIndexAddr2.Should().Be((uint)stagedIndexAddr2);
                    ((nuint)encodedIndexAddr2).Should().NotBe((nuint)extIndexPtr);
                }
            }
        }

        [Fact]
        public void GuContext_EnableDisableScissorTest_RestoresAndResetsScissorRectWithoutTouchingClipEnable()
        {
            const int capacity = 32;
            uint* list = (uint*)NativeMemory.AlignedAlloc(capacity * sizeof(uint), 16);

            try
            {
                GuContext gu = new();
                gu.Start(GuContextType.Send, list, capacity);
                gu.DispBuffer(480, 272, 0u, 512);
                gu.Scissor(10, 20, 100, 200);
                gu.IsScissorEnabled.Should().BeTrue();

                gu.Disable(GuState.ScissorTest);
                gu.IsScissorEnabled.Should().BeFalse();

                gu.Enable(GuState.ScissorTest);
                gu.IsScissorEnabled.Should().BeTrue();

                gu.Disable(GuState.ClipPlanes);
                int words = gu.EndList();

                uint[] expected =
                [
                    GePacket.Pack(GeCommand.Region1, 0u),
                    GePacket.Pack(GeCommand.Region2, (271u << 10) | 479u),
                    GePacket.Pack(GeCommand.Scissor1, (20u << 10) | 10u),
                    GePacket.Pack(GeCommand.Scissor2, (200u << 10) | 100u),
                    GePacket.Pack(GeCommand.Scissor1, 0u),
                    GePacket.Pack(GeCommand.Scissor2, (271u << 10) | 479u),
                    GePacket.Pack(GeCommand.Scissor1, (20u << 10) | 10u),
                    GePacket.Pack(GeCommand.Scissor2, (200u << 10) | 100u),
                    GePacket.Pack(GeCommand.ClipEnable, 0u),
                    GePacket.Pack(GeCommand.Finish, 0u),
                    GePacket.Pack(GeCommand.End, 0u),
                    GePacket.Pack(GeCommand.Nop, 0u)
                ];

                new ReadOnlySpan<uint>(list, words).ToArray().Should().Equal(expected);
            }
            finally
            {
                NativeMemory.AlignedFree(list);
            }
        }

        [Fact]
        public void GuContext_FinishHardwareException_UnpinsManagedListInFinally()
        {
            uint[] managedList = new uint[32];

            using (GuContext gu = new GuContext())
            {
                gu.Start(GuContextType.Direct, managedList);
                gu.SendCommand(GeCommand.Nop);

                Action hostSubmit = () => _ = gu.Finish(submitToHardware: true);
                hostSubmit.Should().Throw<DllNotFoundException>();

                gu.IsActive.Should().BeFalse();
                gu.WordCount.Should().Be(4);
                gu.WrittenWords.Length.Should().Be(4);

                uint[] secondList = new uint[32];
                gu.Start(GuContextType.Send, secondList);
                gu.IsActive.Should().BeTrue();
                _ = gu.EndList();
            }
        }

        [Fact]
        public void GuContext_GetMemory_EmitsBaseAndJumpOverAlignedPayloadAndAdvancesPointer()
        {
            const int capacity = 64;
            uint* list = (uint*)NativeMemory.AlignedAlloc(capacity * sizeof(uint), 16);

            try
            {
                GuContext gu = new();
                gu.Start(GuContextType.Send, list, capacity);

                TestVertex* verts = gu.GetMemoryPointer<TestVertex>(2);
                verts[0] = new TestVertex(1.0f, 2.0f, 3.0f);
                verts[1] = new TestVertex(4.0f, 5.0f, 6.0f);
                gu.DrawArray(GuPrimitive.Lines, GuVertexFormat.Vertex32BitF | GuVertexFormat.Transform3D, 2, null, verts);
                int totalWords = gu.EndList();

                totalWords.Should().Be(15);
                ((nint)verts).Should().Be((nint)(list + 2));

                nuint resumeAddr = (nuint)(list + 8);
                list[0].Should().Be(GePacket.Pack(GeCommand.Base, (uint)((resumeAddr >> 8) & 0x00FF0000u)));
                list[1].Should().Be(GePacket.Pack(GeCommand.Jump, (uint)(resumeAddr & 0x00FFFFFFu)));
                list[2].Should().Be(BitConverter.SingleToUInt32Bits(1.0f));
                list[7].Should().Be(BitConverter.SingleToUInt32Bits(6.0f));
                GePacket.DecodeCommand(list[8]).Should().Be(GeCommand.Vtype);
                GePacket.DecodeCommand(list[11]).Should().Be(GeCommand.Prim);
                list[12].Should().Be(GePacket.Pack(GeCommand.Finish, 0u));
            }
            finally
            {
                NativeMemory.AlignedFree(list);
            }
        }

        [Fact]
        public void GuContext_InvalidArguments_ThrowExactExceptions()
        {
            GuContext gu = new();

            Action nullPtr = () => gu.Start(GuContextType.Send, null, 16);
            nullPtr.Should().Throw<ArgumentNullException>()
                .WithMessage("Display list buffer pointer cannot be null. (Parameter 'list')");

            byte* aligned = (byte*)NativeMemory.AlignedAlloc(256, 16);

            try
            {
                Action unaligned = () => gu.Start(GuContextType.Send, (uint*)(aligned + 4), 16);
                unaligned.Should().Throw<ArgumentException>()
                    .WithMessage("Display list buffer must be 16-byte aligned for PSP GE DMA. (Parameter 'list')");

                Action smallCap = () => gu.Start(GuContextType.Send, (uint*)aligned, 3);
                smallCap.Should().Throw<ArgumentOutOfRangeException>()
                    .WithMessage($"Display list capacity must be at least 4 words. (Parameter 'capacityWords'){Environment.NewLine}Actual value was 3.");

                Action notActive = () => gu.SendCommand(GeCommand.Nop);
                notActive.Should().Throw<InvalidOperationException>()
                    .WithMessage("GuContext is not active; call Start() before issuing GE commands.");

                gu.Start(GuContextType.Send, (uint*)aligned, 4);
                gu.SendCommand(GeCommand.Nop);
                gu.SendCommand(GeCommand.Nop);
                Action overflow = () => _ = gu.EndList();
                overflow.Should().Throw<InvalidOperationException>()
                    .WithMessage("GuContext display list buffer overflow: required 3 word(s), remaining 2 of 4.");
            }
            finally
            {
                NativeMemory.AlignedFree(aligned);
            }
        }

        [Fact]
        public void GuContext_SafeManagedApi_StartGetMemoryAndDrawArray_EmitExactPackets()
        {
            uint[] managedList = new uint[64];

            using (GuContext gu = new GuContext())
            {
                gu.Start(GuContextType.Send, managedList);
                gu.IsActive.Should().BeTrue();
                gu.CapacityWords.Should().BeGreaterThanOrEqualTo(60);

                Span<TestVertex> verts = gu.GetMemory<TestVertex>(2);
                verts[0] = new TestVertex(1.0f, 2.0f, 3.0f);
                verts[1] = new TestVertex(4.0f, 5.0f, 6.0f);
                gu.DrawArray<TestVertex>(GuPrimitive.Lines, GuVertexFormat.Vertex32BitF | GuVertexFormat.Transform3D, verts);

                int count = gu.EndList();
                count.Should().Be(15);

                ReadOnlySpan<uint> words = gu.WrittenWords;
                words.Length.Should().Be(15);
                GePacket.DecodeCommand(words[0]).Should().Be(GeCommand.Base);
                GePacket.DecodeCommand(words[1]).Should().Be(GeCommand.Jump);
                words[2].Should().Be(BitConverter.SingleToUInt32Bits(1.0f));
                words[7].Should().Be(BitConverter.SingleToUInt32Bits(6.0f));
                words[8].Should().Be(GePacket.Pack(GeCommand.Vtype, (uint)(GuVertexFormat.Vertex32BitF | GuVertexFormat.Transform3D)));
                GePacket.DecodeCommand(words[9]).Should().Be(GeCommand.Base);
                GePacket.DecodeCommand(words[10]).Should().Be(GeCommand.Vaddr);
                words[11].Should().Be(GePacket.Pack(GeCommand.Prim, ((uint)GuPrimitive.Lines << 16) | 2u));
                words[12].Should().Be(GePacket.Pack(GeCommand.Finish, 0u));
                words[13].Should().Be(GePacket.Pack(GeCommand.End, 0u));
                words[14].Should().Be(GePacket.Pack(GeCommand.Nop, 0u));
            }
        }

        [Fact]
        public void GuContext_SetMatrix_Emits16WordsForProjectionAnd12WordsForWorld()
        {
            const int capacity = 64;
            uint* list = (uint*)NativeMemory.AlignedAlloc(capacity * sizeof(uint), 16);

            try
            {
                float[] mat =
                [
                    1.0f, 2.0f, 3.0f, 4.0f,
                    5.0f, 6.0f, 7.0f, 8.0f,
                    9.0f, 10.0f, 11.0f, 12.0f,
                    13.0f, 14.0f, 15.0f, 16.0f
                ];

                GuContext gu = new();
                gu.Start(GuContextType.Send, list, capacity);
                gu.SetMatrix(GuMatrixMode.Projection, mat);
                gu.SetMatrix(GuMatrixMode.World, mat);
                int words = gu.EndList();

                words.Should().Be(1 + 16 + 1 + 12 + 3);
                list[0].Should().Be(GePacket.Pack(GeCommand.ProjMatrixNumber, 0u));
                list[16].Should().Be(GePacket.PackFloat(GeCommand.ProjMatrixData, 16.0f));
                list[17].Should().Be(GePacket.Pack(GeCommand.WorldMatrixNumber, 0u));
                list[18].Should().Be(GePacket.PackFloat(GeCommand.WorldMatrixData, 1.0f));
                list[20].Should().Be(GePacket.PackFloat(GeCommand.WorldMatrixData, 3.0f));
                list[21].Should().Be(GePacket.PackFloat(GeCommand.WorldMatrixData, 5.0f));
                list[29].Should().Be(GePacket.PackFloat(GeCommand.WorldMatrixData, 15.0f));
            }
            finally
            {
                NativeMemory.AlignedFree(list);
            }
        }

        [Fact]
        public void GuContext_SwapBufferOffsets_AlternatesDrawAndDisplayOffsetsAndEmitsFrameBuf()
        {
            const int capacity = 32;
            uint* list = (uint*)NativeMemory.AlignedAlloc(capacity * sizeof(uint), 16);

            try
            {
                GuContext gu = new();
                gu.Start(GuContextType.Send, list, capacity);
                gu.DrawBuffer(PspDisplayPixelFormat.Psm8888, 0x00000000u, 512);
                gu.DispBuffer(480, 272, 0x00088000u, 512);

                gu.DrawOffset.Should().Be(0x00000000u);
                gu.DisplayOffset.Should().Be(0x00088000u);

                uint firstSwapDraw = gu.SwapBufferOffsets();
                firstSwapDraw.Should().Be(0x00088000u);
                gu.DrawOffset.Should().Be(0x00088000u);
                gu.DisplayOffset.Should().Be(0x00000000u);

                uint secondSwapDraw = gu.SwapBufferOffsets();
                secondSwapDraw.Should().Be(0x00000000u);
                gu.DrawOffset.Should().Be(0x00000000u);
                gu.DisplayOffset.Should().Be(0x00088000u);

                int words = gu.EndList();

                uint[] expected =
                [
                    GePacket.Pack(GeCommand.FrameBufPsm, 3u),
                    GePacket.Pack(GeCommand.FrameBufPtr, 0x00000000u),
                    GePacket.Pack(GeCommand.FrameBufWidth, 512u),
                    GePacket.Pack(GeCommand.Region1, 0u),
                    GePacket.Pack(GeCommand.Region2, (271u << 10) | 479u),
                    GePacket.Pack(GeCommand.FrameBufPtr, 0x00088000u),
                    GePacket.Pack(GeCommand.FrameBufWidth, 512u),
                    GePacket.Pack(GeCommand.FrameBufPtr, 0x00000000u),
                    GePacket.Pack(GeCommand.FrameBufWidth, 512u),
                    GePacket.Pack(GeCommand.Finish, 0u),
                    GePacket.Pack(GeCommand.End, 0u),
                    GePacket.Pack(GeCommand.Nop, 0u)
                ];

                new ReadOnlySpan<uint>(list, words).ToArray().Should().Equal(expected);
            }
            finally
            {
                NativeMemory.AlignedFree(list);
            }
        }

        #endregion
    }

    [StructLayout(LayoutKind.Sequential)]
    internal readonly struct TestVertex
    {
        #region Fields

        public readonly float X;
        public readonly float Y;
        public readonly float Z;

        #endregion

        #region Constructors

        public TestVertex(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        #endregion
    }
}
