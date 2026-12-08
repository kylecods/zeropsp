using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

using FluentAssertions;

using Xunit;

using ZeroPsp.Sys;

namespace ZeroPsp.Core.Tests
{
    public sealed class PspAudioTests
    {
        #region Public Methods

        [Fact]
        public void PspAudioChannel_AllocationFailure_ReleasesReservedChannel()
        {
            FakePspAudioBackend backend = new(reservedChannelIndex: 3, failAllocation: true);

            Action act = () => _ = new PspAudioChannel(backend, 512, PspAudioFormat.Stereo);
            act.Should().Throw<OutOfMemoryException>()
                .WithMessage("Simulated audio buffer allocation failure.");

            backend.ReleasedChannels.Should().Equal(3);
        }

        [Fact]
        public void PspAudioChannel_InvalidArgumentsAndDisposedState_ThrowExactExceptions()
        {
            FakePspAudioBackend backend = new(reservedChannelIndex: 1);

            Action badAlignment = () => _ = new PspAudioChannel(backend, 500, PspAudioFormat.Stereo);
            badAlignment.Should().Throw<ArgumentOutOfRangeException>()
                .WithMessage($"Audio sampleCount must be a multiple of 64 between 64 and 65472. (Parameter 'sampleCount'){Environment.NewLine}Actual value was 500.");

            Action badChannel = () => _ = new PspAudioChannel(backend, 512, PspAudioFormat.Stereo, requestedChannel: 8);
            badChannel.Should().Throw<ArgumentOutOfRangeException>()
                .WithMessage($"Requested audio channel must be -1 or between 0 and 7. (Parameter 'requestedChannel'){Environment.NewLine}Actual value was 8.");

            PspAudioChannel channel = new(backend, 64, PspAudioFormat.Stereo);

            Action badLength = () => _ = channel.OutputBlocking(new short[64]);
            badLength.Should().Throw<ArgumentException>()
                .WithMessage("PCM sample buffer length (64) must equal ShortsPerBuffer (128). (Parameter 'samples')");

            Action badVolume = () => _ = channel.OutputBlocking(new short[128], leftVolume: PspAudioChannel.MaxVolume + 1);
            badVolume.Should().Throw<ArgumentOutOfRangeException>()
                .WithMessage($"Left volume must be between 0 and 32768. (Parameter 'leftVolume'){Environment.NewLine}Actual value was 32769.");

            channel.Dispose();
            channel.Dispose();
            channel.IsDisposed.Should().BeTrue();
            backend.ReleasedChannels.Should().Equal(1);
            backend.FreedBlockIds.Should().Equal(42);

            Action afterDispose = () => _ = channel.GetRemainingSamples();
            afterDispose.Should().Throw<ObjectDisposedException>();
        }

        [Fact]
        public void PspAudioChannel_OutputBlockingAndNonBlocking_AlternatesAlignedPingPongBuffersAndCopiesExactSamples()
        {
            FakePspAudioBackend backend = new(reservedChannelIndex: 2, remainingSamples: 192);
            short[] first = new short[128];
            short[] second = new short[128];

            for (int i = 0; i < 128; i++)
            {
                first[i] = (short)(i - 64);
                second[i] = (short)(1000 + i);
            }

            using (PspAudioChannel channel = new(backend, sampleCount: 64, format: PspAudioFormat.Stereo))
            {
                channel.ChannelIndex.Should().Be(2);
                channel.ChannelsPerFrame.Should().Be(2);
                channel.SampleCount.Should().Be(64);
                channel.ShortsPerBuffer.Should().Be(128);
                channel.GetRemainingSamples().Should().Be(192);

                channel.OutputBlocking(first, 0x4000, 0x6000).Should().Be(0);
                channel.OutputNonBlocking(second, 0x7000, 0x8000).Should().Be(0);
            }

            backend.Submissions.Should().HaveCount(2);

            AudioSubmission sub0 = backend.Submissions[0];
            sub0.Channel.Should().Be(2);
            sub0.LeftVolume.Should().Be(0x4000);
            sub0.RightVolume.Should().Be(0x6000);
            sub0.ByteLength.Should().Be(256);
            sub0.Blocking.Should().BeTrue();
            (sub0.BufferAddress & 63u).Should().Be(0u);
            sub0.Samples.Should().Equal(first);

            AudioSubmission sub1 = backend.Submissions[1];
            sub1.Channel.Should().Be(2);
            sub1.LeftVolume.Should().Be(0x7000);
            sub1.RightVolume.Should().Be(0x8000);
            sub1.ByteLength.Should().Be(256);
            sub1.Blocking.Should().BeFalse();
            (sub1.BufferAddress & 63u).Should().Be(0u);
            sub1.BufferAddress.Should().Be(sub0.BufferAddress + 256u);
            sub1.Samples.Should().Equal(second);

            backend.ReleasedChannels.Should().Equal(2);
            backend.FreedBlockIds.Should().Equal(42);
        }

        [Fact]
        public void PspAudioStream_PumpSingleBufferAndSetVolume_StreamsGeneratedSamplesAndCleansUp()
        {
            FakePspAudioBackend backend = new(reservedChannelIndex: 0);
            PspAudioChannel channel = new(backend, sampleCount: 64, format: PspAudioFormat.Mono);
            RampAudioSource source = new();

            using (PspAudioStream stream = new(source, channel))
            {
                stream.SetVolume(0x2000, 0x3000);
                stream.LeftVolume.Should().Be(0x2000);
                stream.RightVolume.Should().Be(0x3000);

                stream.PumpSingleBuffer();
            }

            backend.Submissions.Should().HaveCount(1);
            backend.Submissions[0].LeftVolume.Should().Be(0x2000);
            backend.Submissions[0].RightVolume.Should().Be(0x3000);
            backend.Submissions[0].ByteLength.Should().Be(128);
            backend.Submissions[0].Samples[0].Should().Be(0);
            backend.Submissions[0].Samples[63].Should().Be(63);
            backend.ReleasedChannels.Should().Equal(0);
            channel.IsDisposed.Should().BeTrue();
        }

        #endregion

        #region Nested Types

        private readonly struct AudioSubmission
        {
            #region Fields

            public readonly bool Blocking;
            public readonly nuint BufferAddress;
            public readonly int ByteLength;
            public readonly int Channel;
            public readonly int LeftVolume;
            public readonly int RightVolume;
            public readonly short[] Samples;

            #endregion

            #region Constructors

            public AudioSubmission(int channel, int leftVolume, int rightVolume, nuint bufferAddress, int byteLength, bool blocking, short[] samples)
            {
                Channel = channel;
                LeftVolume = leftVolume;
                RightVolume = rightVolume;
                BufferAddress = bufferAddress;
                ByteLength = byteLength;
                Blocking = blocking;
                Samples = samples;
            }

            #endregion
        }

        private sealed class FakePspAudioBackend : PspAudioBackend
        {
            #region Fields

            private readonly bool _failAllocation;
            private readonly int _remainingSamples;
            private readonly int _reservedChannelIndex;

            #endregion

            #region Properties

            public List<int> FreedBlockIds { get; } = new();

            public List<int> ReleasedChannels { get; } = new();

            public List<AudioSubmission> Submissions { get; } = new();

            #endregion

            #region Constructors

            public FakePspAudioBackend(int reservedChannelIndex, int remainingSamples = 0, bool failAllocation = false)
            {
                _reservedChannelIndex = reservedChannelIndex;
                _remainingSamples = remainingSamples;
                _failAllocation = failAllocation;
            }

            #endregion

            #region Public Methods

            public override unsafe short* AllocateAlignedBuffer(int shortCount, out int blockId)
            {
                if (_failAllocation)
                {
                    throw new OutOfMemoryException("Simulated audio buffer allocation failure.");
                }

                blockId = 42;

                return (short*)NativeMemory.AlignedAlloc((nuint)(shortCount * sizeof(short)), 64);
            }

            public override unsafe void FreeAlignedBuffer(int blockId, short* buffer)
            {
                FreedBlockIds.Add(blockId);

                if (buffer is not null)
                {
                    NativeMemory.AlignedFree(buffer);
                }
            }

            public override int GetRemainingSamples(int channel)
            {
                return _remainingSamples;
            }

            public override unsafe int OutputPanned(int channel, int leftVolume, int rightVolume, short* buffer, int byteLength, bool blocking)
            {
                int count = byteLength / sizeof(short);
                short[] copy = new short[count];
                new ReadOnlySpan<short>(buffer, count).CopyTo(copy);

                Submissions.Add(new AudioSubmission(channel, leftVolume, rightVolume, (nuint)buffer, byteLength, blocking, copy));

                return 0;
            }

            public override void ReleaseChannel(int channel)
            {
                ReleasedChannels.Add(channel);
            }

            public override int ReserveChannel(int requestedChannel, int sampleCount, PspAudioFormat format)
            {
                return _reservedChannelIndex;
            }

            #endregion
        }

        private sealed class RampAudioSource : PspAudioSource
        {
            #region Public Methods

            public override void FillSamples(Span<short> pcmBuffer, int sampleCount, PspAudioFormat format)
            {
                for (int i = 0; i < pcmBuffer.Length; i++)
                {
                    pcmBuffer[i] = (short)i;
                }
            }

            #endregion
        }

        #endregion
    }
}
