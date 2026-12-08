using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;

using ZeroPsp.Sys;

namespace ZeroPsp.Core
{
    /// <summary>
    /// Base class for zero-allocation procedural or decoded PCM audio generators driven by <see cref="PspAudioStream"/>.
    /// </summary>
    /// <remarks>
    /// Subclasses fill 16-bit signed PCM frames at 44,100 Hz without allocating heap memory on the audio thread.
    /// </remarks>
    public abstract class PspAudioSource
    {
        #region Public Methods

        /// <summary>
        /// Fills <paramref name="pcmBuffer"/> with 16-bit signed PCM samples for the next hardware audio buffer.
        /// </summary>
        /// <param name="pcmBuffer">Interleaved stereo (<c>sampleCount * 2</c>) or mono (<c>sampleCount</c>) sample buffer.</param>
        /// <param name="sampleCount">Number of sample frames to synthesize.</param>
        /// <param name="format">Channel layout (<see cref="PspAudioFormat.Stereo"/> or <see cref="PspAudioFormat.Mono"/>).</param>
        /// <remarks>
        /// Invoked on a dedicated PSP audio thread when driven by <see cref="PspAudioStream"/>.
        /// </remarks>
        public abstract void FillSamples(Span<short> pcmBuffer, int sampleCount, PspAudioFormat format);

        #endregion
    }

    /// <summary>
    /// Runs a <see cref="PspAudioSource"/> continuously on a dedicated PlayStation Portable kernel audio thread feeding a <see cref="PspAudioChannel"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// using PspAudioStream stream = new PspAudioStream(mySynth, sampleCount: 512);
    /// stream.Start();
    /// </code>
    /// </example>
    /// <remarks>
    /// Keeps audio locked to the exact 44,100 Hz hardware DMA clock independently of video frame pacing and tears down deterministically on <see cref="Dispose"/>.
    /// </remarks>
    public sealed class PspAudioStream : IDisposable
    {
        #region Fields

        private const int AudioThreadPriority = 0x18;
        private const int AudioThreadStackBytes = 0x4000;
        private const int MaxHardwareChannels = 8;

        private static GCHandle s_slot0;
        private static GCHandle s_slot1;
        private static GCHandle s_slot2;
        private static GCHandle s_slot3;
        private static GCHandle s_slot4;
        private static GCHandle s_slot5;
        private static GCHandle s_slot6;
        private static GCHandle s_slot7;

        private readonly PspAudioChannel _channel;
        private bool _disposed;
        private int _leftVolume = PspAudioChannel.MaxVolume;
        private int _rightVolume = PspAudioChannel.MaxVolume;
        private int _running;
        private readonly short[] _scratchBuffer;
        private readonly PspAudioSource _source;
        private int _threadId = -1;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the underlying <see cref="PspAudioChannel"/> reserved by this stream.
        /// </summary>
        public PspAudioChannel Channel => _channel;

        /// <summary>
        /// Gets a value indicating whether this stream has been disposed.
        /// </summary>
        public bool IsDisposed => _disposed;

        /// <summary>
        /// Gets a value indicating whether the background audio thread is currently running.
        /// </summary>
        public bool IsRunning => Volatile.Read(ref _running) != 0;

        /// <summary>
        /// Gets the active left-channel output volume (<c>0..0x8000</c>).
        /// </summary>
        public int LeftVolume => Volatile.Read(ref _leftVolume);

        /// <summary>
        /// Gets the active right-channel output volume (<c>0..0x8000</c>).
        /// </summary>
        public int RightVolume => Volatile.Read(ref _rightVolume);

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a <see cref="PspAudioStream"/> that reserves a PSP hardware audio channel for <paramref name="source"/>.
        /// </summary>
        /// <param name="source">The PCM audio generator to stream.</param>
        /// <param name="sampleCount">Sample frames per audio DMA buffer (multiple of <c>64</c>, default <c>512</c>).</param>
        /// <param name="format">Channel layout (default <see cref="PspAudioFormat.Stereo"/>).</param>
        /// <remarks>
        /// Call <see cref="Start"/> to spawn the PSP audio thread and begin playback.
        /// </remarks>
        public PspAudioStream(PspAudioSource source, int sampleCount = 512, PspAudioFormat format = PspAudioFormat.Stereo)
            : this(source, new PspAudioChannel(sampleCount, format))
        {
        }

        internal PspAudioStream(PspAudioSource source, PspAudioChannel channel)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(channel);

            _source = source;
            _channel = channel;
            _scratchBuffer = new short[channel.ShortsPerBuffer];
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Stops the background audio thread (if running) and releases the underlying <see cref="PspAudioChannel"/>.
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
                StopCore();
            }
            finally
            {
                _channel.Dispose();
            }
        }

        /// <summary>
        /// Updates the left and right stereo playback volume applied on subsequent audio buffers.
        /// </summary>
        /// <param name="leftVolume">Left channel volume (<c>0..0x8000</c>).</param>
        /// <param name="rightVolume">Right channel volume (<c>0..0x8000</c>).</param>
        /// <remarks>
        /// Thread-safe and lock-free via <see cref="Volatile.Write(ref int, int)"/>.
        /// </remarks>
        public void SetVolume(int leftVolume, int rightVolume)
        {
            if (leftVolume < 0 || leftVolume > PspAudioChannel.MaxVolume)
            {
                throw new ArgumentOutOfRangeException(nameof(leftVolume), leftVolume, $"Left volume must be between 0 and {PspAudioChannel.MaxVolume}.");
            }

            if (rightVolume < 0 || rightVolume > PspAudioChannel.MaxVolume)
            {
                throw new ArgumentOutOfRangeException(nameof(rightVolume), rightVolume, $"Right volume must be between 0 and {PspAudioChannel.MaxVolume}.");
            }

            Volatile.Write(ref _leftVolume, leftVolume);
            Volatile.Write(ref _rightVolume, rightVolume);
        }

        /// <summary>
        /// Spawns the PSP kernel audio thread and starts streaming samples from the configured <see cref="PspAudioSource"/>.
        /// </summary>
        /// <remarks>
        /// Throws <see cref="InvalidOperationException"/> if the stream is already running or thread creation fails.
        /// </remarks>
        public void Start()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (Volatile.Read(ref _running) != 0)
            {
                throw new InvalidOperationException("PspAudioStream is already running.");
            }

            int slot = _channel.ChannelIndex;

            if (slot < 0 || slot >= MaxHardwareChannels)
            {
                throw new InvalidOperationException($"Audio channel index {slot} is outside the valid PSP range 0..7.");
            }

            SetSlotHandle(slot, GCHandle.Alloc(this, GCHandleType.Normal));
            Volatile.Write(ref _running, 1);

            unsafe
            {
                byte* threadName = stackalloc byte[20];
                CopyAscii("ZeroPspAudioThread", threadName, 20);

                delegate* unmanaged[Cdecl]<uint, void*, int> entry = &AudioThreadEntry;
                int threadId = ThreadManForUser.sceKernelCreateThread(
                    threadName,
                    entry,
                    AudioThreadPriority,
                    AudioThreadStackBytes,
                    0u,
                    null);

                if (threadId < 0)
                {
                    Volatile.Write(ref _running, 0);
                    ClearSlotHandle(slot, this);

                    throw new InvalidOperationException($"sceKernelCreateThread failed for audio stream (error 0x{threadId:X8}).");
                }

                int startResult = ThreadManForUser.sceKernelStartThread(threadId, sizeof(int), &slot);

                if (startResult < 0)
                {
                    Volatile.Write(ref _running, 0);
                    ClearSlotHandle(slot, this);
                    _ = ThreadManForUser.sceKernelDeleteThread(threadId);

                    throw new InvalidOperationException($"sceKernelStartThread failed for audio stream (error 0x{startResult:X8}).");
                }

                _threadId = threadId;
            }
        }

        /// <summary>
        /// Stops the background audio thread and waits for it to terminate cleanly.
        /// </summary>
        /// <remarks>
        /// Safe to call when the stream is not currently running.
        /// </remarks>
        public void Stop()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            StopCore();
        }

        #endregion

        #region Internal Methods

        internal void PumpSingleBuffer()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            _source.FillSamples(_scratchBuffer.AsSpan(), _channel.SampleCount, _channel.Format);
            _ = _channel.OutputBlocking(
                _scratchBuffer,
                Volatile.Read(ref _leftVolume),
                Volatile.Read(ref _rightVolume));
        }

        #endregion

        #region Private Methods

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
        private static unsafe int AudioThreadEntry(uint args, void* argp)
        {
            if (args < sizeof(int) || argp is null)
            {
                return -1;
            }

            int slot = *(int*)argp;

            if (slot < 0 || slot >= MaxHardwareChannels)
            {
                return -1;
            }

            PspAudioStream? stream = GetStreamAtSlot(slot);

            if (stream is null)
            {
                return -1;
            }

            stream.RunAudioLoop();

            return 0;
        }

        private static void ClearSlotHandle(int slot, PspAudioStream expected)
        {
            GCHandle handle = GetSlotHandle(slot);

            if (handle.IsAllocated && ReferenceEquals(handle.Target, expected))
            {
                SetSlotHandle(slot, default);
                handle.Free();
            }
        }

        private static unsafe void CopyAscii(string source, byte* destination, int capacity)
        {
            int count = source.Length < (capacity - 1) ? source.Length : (capacity - 1);

            for (int i = 0; i < count; i++)
            {
                destination[i] = (byte)source[i];
            }

            destination[count] = 0;
        }

        private static GCHandle GetSlotHandle(int slot)
        {
            return slot switch
            {
                0 => s_slot0,
                1 => s_slot1,
                2 => s_slot2,
                3 => s_slot3,
                4 => s_slot4,
                5 => s_slot5,
                6 => s_slot6,
                7 => s_slot7,
                _ => default
            };
        }

        private static PspAudioStream? GetStreamAtSlot(int slot)
        {
            GCHandle handle = GetSlotHandle(slot);

            return handle.IsAllocated ? handle.Target as PspAudioStream : null;
        }

        private void RunAudioLoop()
        {
            while (Volatile.Read(ref _running) != 0)
            {
                _source.FillSamples(_scratchBuffer.AsSpan(), _channel.SampleCount, _channel.Format);
                int result = _channel.OutputBlocking(
                    _scratchBuffer,
                    Volatile.Read(ref _leftVolume),
                    Volatile.Read(ref _rightVolume));

                if (result < 0)
                {
                    break;
                }
            }
        }

        private static void SetSlotHandle(int slot, GCHandle handle)
        {
            switch (slot)
            {
                case 0:
                    s_slot0 = handle;
                    break;
                case 1:
                    s_slot1 = handle;
                    break;
                case 2:
                    s_slot2 = handle;
                    break;
                case 3:
                    s_slot3 = handle;
                    break;
                case 4:
                    s_slot4 = handle;
                    break;
                case 5:
                    s_slot5 = handle;
                    break;
                case 6:
                    s_slot6 = handle;
                    break;
                case 7:
                    s_slot7 = handle;
                    break;
            }
        }

        private void StopCore()
        {
            Volatile.Write(ref _running, 0);

            int threadId = _threadId;
            _threadId = -1;

            if (threadId >= 0)
            {
                unsafe
                {
                    uint timeoutMicros = 500_000u;
                    _ = ThreadManForUser.sceKernelWaitThreadEnd(threadId, &timeoutMicros);
                }

                _ = ThreadManForUser.sceKernelDeleteThread(threadId);
            }

            int slot = _channel.ChannelIndex;

            if (slot >= 0 && slot < MaxHardwareChannels)
            {
                ClearSlotHandle(slot, this);
            }
        }

        #endregion
    }
}
