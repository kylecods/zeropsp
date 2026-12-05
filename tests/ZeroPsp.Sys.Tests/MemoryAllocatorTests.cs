using System;
using System.Runtime.InteropServices;

using FluentAssertions;

using Xunit;

using ZeroPsp.Sys.Memory;

namespace ZeroPsp.Sys.Tests
{
    public sealed unsafe class MemoryAllocatorTests
    {
        #region Public Methods

        [Fact]
        public void PspArena_AlignedTypedAllocationsResetAndDispose_BehaveDeterministically()
        {
            const nuint capacity = 1024;
            byte* rawBuffer = (byte*)NativeMemory.AlignedAlloc(capacity, 64);
            NativeMemory.Clear(rawBuffer, capacity);

            try
            {
                using PspArena arena = new(rawBuffer, capacity);
                ((nint)arena.BaseAddress).Should().Be((nint)rawBuffer);
                arena.Capacity.Should().Be(capacity);
                arena.Used.Should().Be(0);
                arena.Remaining.Should().Be(capacity);

                void* first = arena.Allocate(3, alignment: 1);
                ((byte*)first - rawBuffer).Should().Be(0);
                arena.Used.Should().Be(3);

                void* second = arena.Allocate(16, alignment: 64);
                ((nuint)second % 64).Should().Be(0);
                ((byte*)second - rawBuffer).Should().Be(64);
                arena.Used.Should().Be(80);

                uint* words = arena.Allocate<uint>(count: 4, alignment: 16);
                ((byte*)words - rawBuffer).Should().Be(80);
                words[0] = 0xDEADBEEFu;
                words[3] = 0xCAFEBABEu;
                arena.Used.Should().Be(96);
                arena.Remaining.Should().Be(capacity - 96);

                arena.TryAllocate(capacity, alignment: 16, out void* tooBig).Should().BeFalse();
                ((nint)tooBig).Should().Be(0);

                Action oom = () => _ = arena.Allocate(capacity, alignment: 16);
                oom.Should().Throw<OutOfMemoryException>()
                    .WithMessage("PspArena out of memory: requested 1024 bytes (alignment 16), remaining 928 bytes of 1024.");

                arena.Reset(zeroMemory: true);
                arena.Used.Should().Be(0);
                arena.Remaining.Should().Be(capacity);
                words[0].Should().Be(0u);
                words[3].Should().Be(0u);

                arena.Dispose();
                arena.Dispose();

                Action afterDisposeAlloc = () => _ = arena.Allocate(16);
                afterDisposeAlloc.Should().Throw<ObjectDisposedException>()
                    .WithMessage($"Cannot access a disposed object.{Environment.NewLine}Object name: 'ZeroPsp.Sys.Memory.PspArena'.");

                Action afterDisposeReset = () => arena.Reset();
                afterDisposeReset.Should().Throw<ObjectDisposedException>()
                    .WithMessage($"Cannot access a disposed object.{Environment.NewLine}Object name: 'ZeroPsp.Sys.Memory.PspArena'.");
            }
            finally
            {
                NativeMemory.AlignedFree(rawBuffer);
            }
        }

        [Fact]
        public void PspArena_InvalidInputs_ThrowExactExceptions()
        {
            Action nullBuffer = static () => _ = new PspArena(null, 64);
            nullBuffer.Should().Throw<ArgumentNullException>()
                .WithMessage("Arena backing buffer pointer cannot be null. (Parameter 'buffer')");

            byte* rawBuffer = (byte*)NativeMemory.AlignedAlloc(64, 64);

            try
            {
                Action zeroCapacity = () => _ = new PspArena(rawBuffer, 0);
                zeroCapacity.Should().Throw<ArgumentOutOfRangeException>()
                    .WithMessage($"Arena capacity must be greater than zero. (Parameter 'capacity'){Environment.NewLine}Actual value was 0.");

                Action addressOverflow = () => _ = new PspArena((byte*)(nuint.MaxValue - 16), 32);
                addressOverflow.Should().Throw<ArgumentOutOfRangeException>()
                    .WithMessage($"Arena buffer range overflows native address space. (Parameter 'capacity'){Environment.NewLine}Actual value was 32.");

                using PspArena arena = new(rawBuffer, 64);

                Action zeroSize = () => _ = arena.Allocate(0);
                zeroSize.Should().Throw<ArgumentOutOfRangeException>()
                    .WithMessage($"Allocation size must be greater than zero. (Parameter 'size'){Environment.NewLine}Actual value was 0.");

                Action badAlign = () => _ = arena.Allocate(8, alignment: 12);
                badAlign.Should().Throw<ArgumentOutOfRangeException>()
                    .WithMessage($"Alignment must be a non-zero power of two. (Parameter 'alignment'){Environment.NewLine}Actual value was 12.");

                Action zeroCount = () => _ = arena.Allocate<uint>(0);
                zeroCount.Should().Throw<ArgumentOutOfRangeException>()
                    .WithMessage($"Element count must be greater than zero. (Parameter 'count'){Environment.NewLine}Actual value was 0.");

                if (nuint.Size == 4)
                {
                    Action hugeCount = () => _ = arena.Allocate<uint>(int.MaxValue);
                    hugeCount.Should().Throw<OverflowException>()
                        .WithMessage("Requested typed arena allocation size overflows native pointer range.");
                }
                else
                {
                    Action hugeCount = () => _ = arena.Allocate<uint>(int.MaxValue);
                    hugeCount.Should().Throw<OutOfMemoryException>()
                        .WithMessage("PspArena out of memory: requested 8589934588 bytes (alignment 16), remaining 64 bytes of 64.");
                }
            }
            finally
            {
                NativeMemory.AlignedFree(rawBuffer);
            }
        }

        [Fact]
        public void PspArena_UnalignedBaseBuffer_ReturnsAlignedPointerAddress()
        {
            const nuint totalBytes = 256;
            byte* alignedBase = (byte*)NativeMemory.AlignedAlloc(totalBytes, 64);

            try
            {
                byte* unalignedBase = alignedBase + 3;
                using PspArena arena = new(unalignedBase, 192);

                void* alignedPtr = arena.Allocate(32, alignment: 64);
                ((nuint)alignedPtr % 64).Should().Be(0);
                ((byte*)alignedPtr - unalignedBase).Should().Be(61);
                arena.Used.Should().Be(93);
                arena.Remaining.Should().Be(99);
            }
            finally
            {
                NativeMemory.AlignedFree(alignedBase);
            }
        }

        [Fact]
        public void VramAllocator_FramebuffersStaticAllocationsAndBounds_ComputeExactOffsets()
        {
            byte* simulatedEdram = (byte*)0x04000000;
            VramAllocator vram = new(simulatedEdram, VramAllocator.EdramSize);

            vram.Capacity.Should().Be(0x00200000u);
            vram.Used.Should().Be(0u);
            vram.Remaining.Should().Be(0x00200000u);

            VramAllocation fb0 = vram.AllocateFramebuffer(strideWidth: 512, height: 272, bytesPerPixel: 4);
            fb0.Offset.Should().Be(0u);
            ((nint)fb0.Pointer).Should().Be((nint)0x04000000);
            fb0.Size.Should().Be(557056u);

            VramAllocation fb0Copy = new(0u, (void*)0x04000000, 557056u);
            fb0.Equals(fb0Copy).Should().BeTrue();
            fb0.Equals((object)fb0Copy).Should().BeTrue();
            fb0.GetHashCode().Should().Be(fb0Copy.GetHashCode());

            VramAllocation fb1 = vram.AllocateFramebuffer(strideWidth: 512, height: 272, bytesPerPixel: 4);
            fb1.Offset.Should().Be(557056u);
            ((nint)fb1.Pointer).Should().Be((nint)(0x04000000 + 557056u));
            fb1.Size.Should().Be(557056u);
            fb0.Equals(fb1).Should().BeFalse();

            VramAllocation zbuf = vram.AllocateFramebuffer(strideWidth: 512, height: 272, bytesPerPixel: 2);
            zbuf.Offset.Should().Be(1114112u);
            zbuf.Size.Should().Be(278528u);

            VramAllocation unalignedPrefix = vram.AllocateStatic(3u, alignment: 16u);
            unalignedPrefix.Offset.Should().Be(1392640u);

            VramAllocation alignedTex = vram.AllocateStatic(256u, alignment: 64u);
            alignedTex.Offset.Should().Be(1392704u);
            (alignedTex.Offset % 64u).Should().Be(0u);

            vram.TryAllocateStatic(VramAllocator.EdramSize, 16u, out VramAllocation failAlloc).Should().BeFalse();
            failAlloc.Should().Be(default(VramAllocation));

            Action oom = () => _ = vram.AllocateStatic(VramAllocator.EdramSize, 16u);
            oom.Should().Throw<OutOfMemoryException>()
                .WithMessage("VRAM out of memory: requested 2097152 bytes (alignment 16), remaining 704192 bytes of 2097152.");

            vram.Reset();
            vram.Used.Should().Be(0u);
            vram.Remaining.Should().Be(VramAllocator.EdramSize);
        }

        [Fact]
        public void VramAllocator_InvalidInputs_ThrowExactExceptions()
        {
            Action nullBase = static () => _ = new VramAllocator(null);
            nullBase.Should().Throw<ArgumentNullException>()
                .WithMessage("EDRAM base pointer cannot be null. (Parameter 'edramBase')");

            byte* simulatedEdram = (byte*)0x04000000;
            Action zeroTotal = () => _ = new VramAllocator(simulatedEdram, 0u);
            zeroTotal.Should().Throw<ArgumentOutOfRangeException>()
                .WithMessage($"VRAM capacity must be greater than zero. (Parameter 'totalSize'){Environment.NewLine}Actual value was 0.");

            VramAllocator vram = new(simulatedEdram);
            Action badStride = () => _ = vram.AllocateFramebuffer(480, 272, 4);
            badStride.Should().Throw<ArgumentOutOfRangeException>()
                .WithMessage($"Framebuffer stride width must be a positive multiple of 64 pixels. (Parameter 'strideWidth'){Environment.NewLine}Actual value was 480.");

            Action badBpp = () => _ = vram.AllocateFramebuffer(512, 272, 3);
            badBpp.Should().Throw<ArgumentOutOfRangeException>()
                .WithMessage($"Bytes per pixel must be 2 or 4. (Parameter 'bytesPerPixel'){Environment.NewLine}Actual value was 3.");

            Action badAlign = () => _ = vram.AllocateStatic(16u, alignment: 24u);
            badAlign.Should().Throw<ArgumentOutOfRangeException>()
                .WithMessage($"Alignment must be a non-zero power of two. (Parameter 'alignment'){Environment.NewLine}Actual value was 24.");
        }

        #endregion
    }
}
