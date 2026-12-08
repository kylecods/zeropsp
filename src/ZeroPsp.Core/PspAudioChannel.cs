using System;

using ZeroPsp.Sys;

namespace ZeroPsp.Core
{
    internal abstract class PspAudioBackend
    {
        #region Public Methods

        public abstract unsafe short* AllocateAlignedBuffer(int shortCount, out int blockId);

        public abstract unsafe void FreeAlignedBuffer(int blockId, short* buffer);

        public abstract int GetRemainingSamples(int channel);

        public abstract unsafe int OutputPanned(int channel, int leftVolume, int rightVolume, short* buffer, int byteLength, bool blocking);

        public abstract void ReleaseChannel(int channel);

        public abstract int ReserveChannel(int requestedChannel, int sampleCount, PspAudioFormat format);

        #endregion
    }

    internal sealed class HardwarePspAudioBackend : PspAudioBackend
    {
        #region Public Methods

        public override unsafe short* AllocateAlignedBuffer(int shortCount, out int blockId)
        {
            uint byteLength = checked((uint)shortCount * (uint)sizeof(short));
            uint allocSize = checked(byteLength + 64u);

            byte* name = stackalloc byte[16];
            name[0] = (byte)'Z';
            name[1] = (byte)'e';
            name[2] = (byte)'r';
            name[3] = (byte)'o';
            name[4] = (byte)'P';
            name[5] = (byte)'s';
            name[6] = (byte)'p';
            name[7] = (byte)'A';
            name[8] = (byte)'u';
            name[9] = (byte)'d';
            name[10] = (byte)'i';
            name[11] = (byte)'o';
            name[12] = 0;

            int uid = SysMemUserForUser.sceKernelAllocPartitionMemory(
                2,
                name,
                0,
                allocSize,
                null);

            if (uid < 0)
            {
                throw new OutOfMemoryException($"sceKernelAllocPartitionMemory failed to allocate {allocSize} bytes for PSP audio buffer (error 0x{uid:X8}).");
            }

            void* rawPtr = SysMemUserForUser.sceKernelGetBlockHeadAddr(uid);

            if (rawPtr is null)
            {
                _ = SysMemUserForUser.sceKernelFreePartitionMemory(uid);

                throw new InvalidOperationException($"sceKernelGetBlockHeadAddr returned null for audio block UID {uid}.");
            }

            nuint alignedAddr = ((nuint)rawPtr + 63u) & ~(nuint)63u;
            blockId = uid;

            return (short*)alignedAddr;
        }

        public override unsafe void FreeAlignedBuffer(int blockId, short* buffer)
        {
            if (blockId >= 0)
            {
                _ = SysMemUserForUser.sceKernelFreePartitionMemory(blockId);
            }
        }

        public override int GetRemainingSamples(int channel)
        {
            return SceAudio.sceAudioGetChannelRestLen(channel);
        }

        public override unsafe int OutputPanned(int channel, int leftVolume, int rightVolume, short* buffer, int byteLength, bool blocking)
        {
            UtilsForUser.sceKernelDcacheWritebackRange(buffer, (uint)byteLength);

            return blocking
                ? SceAudio.sceAudioOutputPannedBlocking(channel, leftVolume, rightVolume, buffer)
                : SceAudio.sceAudioOutputPanned(channel, leftVolume, rightVolume, buffer);
        }

        public override void ReleaseChannel(int channel)
        {
            _ = SceAudio.sceAudioChRelease(channel);
        }

        public override int ReserveChannel(int requestedChannel, int sampleCount, PspAudioFormat format)
        {
            return SceAudio.sceAudioChReserve(requestedChannel, sampleCount, (int)format);
        }

        #endregion
    }

    /// <summary>
    /// Safe PlayStation Portable hardware PCM audio output channel managing 64-byte aligned double-buffered DMA transfers at 44,100 Hz.
    /// </summary>
    /// <example>
    /// <code>
    /// using PspAudioChannel channel = new PspAudioChannel(sampleCount: 512, format: PspAudioFormat.Stereo);
    /// short[] pcm = new short[channel.ShortsPerBuffer];
    /// _ = channel.OutputBlocking(pcm);
    /// </code>
    /// </example>
    /// <remarks>
    /// Encapsulates <c>sceAudio</c> channel reservation, 64-byte alignment, MIPS data-cache writeback, and deterministic release without exposing unsafe pointers.
    /// </remarks>
    public sealed class PspAudioChannel : IDisposable
    {
        #region Fields

        /// <summary>
        /// Maximum sample frame count accepted by <c>sceAudioChReserve</c> (<c>65472</c>).
        /// </summary>
        public const int MaxSampleCount = 65472;

        /// <summary>
        /// Maximum hardware audio output volume (<c>0x8000</c>).
        /// </summary>
        public const int MaxVolume = 0x8000;

        /// <summary>
        /// Minimum sample frame count accepted by <c>sceAudioChReserve</c> (<c>64</c>).
        /// </summary>
        public const int MinSampleCount = 64;

        /// <summary>
        /// Required sample count granularity for PSP hardware audio buffers (<c>64</c>).
        /// </summary>
        public const int SampleAlignment = 64;

        /// <summary>
        /// Fixed PSP hardware PCM playback sample rate in Hz (<c>44100</c>).
        /// </summary>
        public const int SampleRateHz = 44100;

        private int _activeBufferIndex;
        private readonly PspAudioBackend _backend;
        private readonly int _blockId;
        private unsafe short* _bufferBase;
        private readonly int _channelIndex;
        private readonly int _channelsPerFrame;
        private bool _disposed;
        private readonly PspAudioFormat _format;
        private readonly int _sampleCount;
        private readonly int _shortsPerBuffer;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the reserved PSP hardware audio channel index (<c>0..7</c>).
        /// </summary>
        public int ChannelIndex => _channelIndex;

        /// <summary>
        /// Gets the number of 16-bit PCM values per sample frame (<c>2</c> for stereo, <c>1</c> for mono).
        /// </summary>
        public int ChannelsPerFrame => _channelsPerFrame;

        /// <summary>
        /// Gets the channel layout format (<see cref="PspAudioFormat.Stereo"/> or <see cref="PspAudioFormat.Mono"/>).
        /// </summary>
        public PspAudioFormat Format => _format;

        /// <summary>
        /// Gets a value indicating whether this channel has been disposed.
        /// </summary>
        public bool IsDisposed => _disposed;

        /// <summary>
        /// Gets the number of sample frames submitted per audio output call.
        /// </summary>
        public int SampleCount => _sampleCount;

        /// <summary>
        /// Gets the total number of 16-bit signed PCM elements required per submission (<see cref="SampleCount"/> * <see cref="ChannelsPerFrame"/>).
        /// </summary>
        public int ShortsPerBuffer => _shortsPerBuffer;

        #endregion

        #region Constructors

        /// <summary>
        /// Reserves a PSP hardware audio channel and allocates 64-byte aligned ping-pong DMA buffers.
        /// </summary>
        /// <param name="sampleCount">Sample frames per submission (multiple of <c>64</c>, between <c>64</c> and <c>65472</c>).</param>
        /// <param name="format">PCM channel layout (<see cref="PspAudioFormat.Stereo"/> or <see cref="PspAudioFormat.Mono"/>).</param>
        /// <param name="requestedChannel">Hardware channel index (<c>0..7</c>), or <c>-1</c> to allocate the next available channel.</param>
        /// <remarks>
        /// Throws <see cref="InvalidOperationException"/> if the PSP firmware refuses channel reservation.
        /// </remarks>
        public PspAudioChannel(int sampleCount = 512, PspAudioFormat format = PspAudioFormat.Stereo, int requestedChannel = -1)
            : this(new HardwarePspAudioBackend(), sampleCount, format, requestedChannel)
        {
        }

        internal PspAudioChannel(PspAudioBackend backend, int sampleCount, PspAudioFormat format, int requestedChannel = -1)
        {
            ArgumentNullException.ThrowIfNull(backend);
            ValidateChannelArguments(sampleCount, format, requestedChannel);

            _backend = backend;
            _sampleCount = sampleCount;
            _format = format;
            _channelsPerFrame = format == PspAudioFormat.Stereo ? 2 : 1;
            _shortsPerBuffer = checked(sampleCount * _channelsPerFrame);

            int reserved = _backend.ReserveChannel(requestedChannel, sampleCount, format);

            if (reserved < 0)
            {
                throw new InvalidOperationException($"sceAudioChReserve failed with error 0x{reserved:X8}.");
            }

            _channelIndex = reserved;

            try
            {
                unsafe
                {
                    _bufferBase = _backend.AllocateAlignedBuffer(checked(_shortsPerBuffer * 2), out _blockId);
                }
            }
            catch
            {
                _backend.ReleaseChannel(_channelIndex);

                throw;
            }
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Releases the hardware audio channel and frees its aligned PCM DMA buffers.
        /// </summary>
        /// <remarks>
        /// Safe to call multiple times.
        /// </remarks>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            try
            {
                _backend.ReleaseChannel(_channelIndex);
            }
            finally
            {
                unsafe
                {
                    _backend.FreeAlignedBuffer(_blockId, _bufferBase);
                    _bufferBase = null;
                }
            }
        }

        /// <summary>
        /// Queries the number of PCM sample frames still queued for playback on this channel.
        /// </summary>
        /// <returns>
        /// Remaining sample frames (<c>0</c> when ready), or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// Invokes <c>sceAudioGetChannelRestLen</c>.
        /// </remarks>
        public int GetRemainingSamples()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            return _backend.GetRemainingSamples(_channelIndex);
        }

        /// <summary>
        /// Copies 16-bit PCM samples into the next aligned DMA buffer, flushes cache, and blocks until the hardware accepts playback.
        /// </summary>
        /// <param name="samples">PCM sample buffer whose length equals <see cref="ShortsPerBuffer"/>.</param>
        /// <param name="leftVolume">Left channel volume (<c>0..0x8000</c>).</param>
        /// <param name="rightVolume">Right channel volume (<c>0..0x8000</c>).</param>
        /// <returns>
        /// <c>0</c> or queued sample count on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// Alternating ping-pong buffers prevent CPU writes from overwriting the buffer currently being read by audio DMA.
        /// </remarks>
        public int OutputBlocking(ReadOnlySpan<short> samples, int leftVolume = MaxVolume, int rightVolume = MaxVolume)
        {
            return OutputCore(samples, leftVolume, rightVolume, blocking: true);
        }

        /// <summary>
        /// Copies 16-bit PCM samples into the next aligned DMA buffer, flushes cache, and submits playback without blocking.
        /// </summary>
        /// <param name="samples">PCM sample buffer whose length equals <see cref="ShortsPerBuffer"/>.</param>
        /// <param name="leftVolume">Left channel volume (<c>0..0x8000</c>).</param>
        /// <param name="rightVolume">Right channel volume (<c>0..0x8000</c>).</param>
        /// <returns>
        /// Non-negative result on success, or a negative PSP error code when the channel is busy.
        /// </returns>
        /// <remarks>
        /// Suitable when polling <see cref="GetRemainingSamples"/> instead of using a dedicated audio thread.
        /// </remarks>
        public int OutputNonBlocking(ReadOnlySpan<short> samples, int leftVolume = MaxVolume, int rightVolume = MaxVolume)
        {
            return OutputCore(samples, leftVolume, rightVolume, blocking: false);
        }

        #endregion

        #region Private Methods

        private int OutputCore(ReadOnlySpan<short> samples, int leftVolume, int rightVolume, bool blocking)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (samples.Length != _shortsPerBuffer)
            {
                throw new ArgumentException($"PCM sample buffer length ({samples.Length}) must equal ShortsPerBuffer ({_shortsPerBuffer}).", nameof(samples));
            }

            if (leftVolume < 0 || leftVolume > MaxVolume)
            {
                throw new ArgumentOutOfRangeException(nameof(leftVolume), leftVolume, $"Left volume must be between 0 and {MaxVolume}.");
            }

            if (rightVolume < 0 || rightVolume > MaxVolume)
            {
                throw new ArgumentOutOfRangeException(nameof(rightVolume), rightVolume, $"Right volume must be between 0 and {MaxVolume}.");
            }

            unsafe
            {
                short* targetPtr = _bufferBase + (_activeBufferIndex * _shortsPerBuffer);
                samples.CopyTo(new Span<short>(targetPtr, _shortsPerBuffer));
                _activeBufferIndex ^= 1;

                return _backend.OutputPanned(
                    _channelIndex,
                    leftVolume,
                    rightVolume,
                    targetPtr,
                    _shortsPerBuffer * sizeof(short),
                    blocking);
            }
        }

        private static void ValidateChannelArguments(int sampleCount, PspAudioFormat format, int requestedChannel)
        {
            if (sampleCount < MinSampleCount || sampleCount > MaxSampleCount || (sampleCount & (SampleAlignment - 1)) != 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(sampleCount),
                    sampleCount,
                    $"Audio sampleCount must be a multiple of {SampleAlignment} between {MinSampleCount} and {MaxSampleCount}.");
            }

            if (format is not (PspAudioFormat.Stereo or PspAudioFormat.Mono))
            {
                throw new ArgumentOutOfRangeException(nameof(format), format, "Audio format must be Stereo or Mono.");
            }

            if (requestedChannel < -1 || requestedChannel > 7)
            {
                throw new ArgumentOutOfRangeException(nameof(requestedChannel), requestedChannel, "Requested audio channel must be -1 or between 0 and 7.");
            }
        }

        #endregion
    }
}
