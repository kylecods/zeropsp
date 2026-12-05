namespace ZeroPsp.Sys
{
    /// <summary>
    /// Specifies the sample channel layout for <c>SceAudio.sceAudioChReserve</c>.
    /// </summary>
    /// <remarks>
    /// Values match <c>PSP_AUDIO_FORMAT_STEREO</c> and <c>PSP_AUDIO_FORMAT_MONO</c>.
    /// </remarks>
    public enum PspAudioFormat : int
    {
        /// <summary>
        /// Interleaved 16-bit stereo samples (<c>0x00</c>).
        /// </summary>
        Stereo = 0x00,

        /// <summary>
        /// 16-bit monaural samples (<c>0x10</c>).
        /// </summary>
        Mono = 0x10
    }
}
