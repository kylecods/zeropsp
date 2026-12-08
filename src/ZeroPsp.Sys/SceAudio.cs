namespace ZeroPsp.Sys
{
    /// <summary>
    /// Clean-room NID bindings for the PSP <c>sceAudio</c> hardware PCM audio output library.
    /// </summary>
    /// <remarks>
    /// Reserves hardware audio channels and outputs 16-bit PCM sample buffers.
    /// </remarks>
    [PspLibrary("sceAudio", Flags = 0x4001)]
    public static unsafe partial class SceAudio
    {
        #region Public Methods

        /// <summary>
        /// Releases a previously reserved hardware audio channel.
        /// </summary>
        /// <param name="channel">Audio channel index returned by <see cref="sceAudioChReserve"/>.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x6FC46853</c>.
        /// </remarks>
        [PspImport(Nid = 0x6FC46853u)]
        public static partial int sceAudioChRelease(int channel);

        /// <summary>
        /// Reserves a hardware audio output channel.
        /// </summary>
        /// <param name="channel">Requested channel index (<c>0</c>–<c>7</c>), or <c>-1</c> to allocate the next free channel.</param>
        /// <param name="sampleCount">Samples per output frame (must be a multiple of <c>64</c>, from <c>64</c> to <c>65472</c>).</param>
        /// <param name="format">Channel layout encoded as <see cref="PspAudioFormat"/>.</param>
        /// <returns>
        /// The allocated channel index on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x5EC81C55</c>.
        /// </remarks>
        [PspImport(Nid = 0x5EC81C55u)]
        public static partial int sceAudioChReserve(int channel, int sampleCount, int format);

        /// <summary>
        /// Queries the number of remaining queued PCM samples awaiting playback on a channel.
        /// </summary>
        /// <param name="channel">Audio channel index returned by <see cref="sceAudioChReserve"/>.</param>
        /// <returns>
        /// The remaining sample count (<c>0</c> when ready for immediate submission), or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0xE9D97901</c>.
        /// </remarks>
        [PspImport(Nid = 0xE9D97901u)]
        public static partial int sceAudioGetChannelRestLen(int channel);

        /// <summary>
        /// Outputs PCM samples on a reserved audio channel with uniform volume without blocking.
        /// </summary>
        /// <param name="channel">Audio channel index.</param>
        /// <param name="vol">Output volume (<c>0</c>–<c>0x8000</c>).</param>
        /// <param name="buf">Pointer to 64-byte aligned 16-bit PCM sample buffer.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code if the channel is busy.
        /// </returns>
        /// <remarks>
        /// NID <c>0x8C1009B2</c>.
        /// </remarks>
        [PspImport(Nid = 0x8C1009B2u)]
        public static partial int sceAudioOutput(int channel, int vol, void* buf);

        /// <summary>
        /// Outputs PCM samples on a reserved audio channel with uniform volume, blocking until queued.
        /// </summary>
        /// <param name="channel">Audio channel index.</param>
        /// <param name="vol">Output volume (<c>0</c>–<c>0x8000</c>).</param>
        /// <param name="buf">Pointer to 64-byte aligned 16-bit PCM sample buffer.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x136CAF51</c>.
        /// </remarks>
        [PspImport(Nid = 0x136CAF51u)]
        public static partial int sceAudioOutputBlocking(int channel, int vol, void* buf);

        /// <summary>
        /// Outputs PCM samples on a reserved audio channel with independent left/right volume without blocking.
        /// </summary>
        /// <param name="channel">Audio channel index.</param>
        /// <param name="leftVol">Left channel volume (<c>0</c>–<c>0x8000</c>).</param>
        /// <param name="rightVol">Right channel volume (<c>0</c>–<c>0x8000</c>).</param>
        /// <param name="buf">Pointer to 64-byte aligned 16-bit PCM sample buffer.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code if the channel is busy.
        /// </returns>
        /// <remarks>
        /// NID <c>0xE2D56B2D</c>.
        /// </remarks>
        [PspImport(Nid = 0xE2D56B2Du)]
        public static partial int sceAudioOutputPanned(int channel, int leftVol, int rightVol, void* buf);

        /// <summary>
        /// Outputs PCM samples on a reserved audio channel with independent left/right volume, blocking until queued.
        /// </summary>
        /// <param name="channel">Audio channel index.</param>
        /// <param name="leftVol">Left channel volume (<c>0</c>–<c>0x8000</c>).</param>
        /// <param name="rightVol">Right channel volume (<c>0</c>–<c>0x8000</c>).</param>
        /// <param name="buf">Pointer to 64-byte aligned 16-bit PCM sample buffer.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x13F592BC</c>.
        /// </remarks>
        [PspImport(Nid = 0x13F592BCu)]
        public static partial int sceAudioOutputPannedBlocking(int channel, int leftVol, int rightVol, void* buf);

        /// <summary>
        /// Updates the sample count per output buffer on a reserved audio channel.
        /// </summary>
        /// <param name="channel">Audio channel index.</param>
        /// <param name="sampleCount">New sample count (multiple of <c>64</c>).</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0xCB2E439E</c>.
        /// </remarks>
        [PspImport(Nid = 0xCB2E439Eu)]
        public static partial int sceAudioSetChannelDataLen(int channel, int sampleCount);

        #endregion
    }
}
