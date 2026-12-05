using System;

namespace ZeroPsp.Tools
{
    /// <summary>
    /// Represents the eight payload slots of a Sony PSP <c>EBOOT.PBP</c> container.
    /// </summary>
    /// <remarks>
    /// Standard slots are ordered as <c>PARAM.SFO</c>, <c>ICON0.PNG</c>, <c>ICON1.PMF</c>, <c>PIC0.PNG</c>, <c>PIC1.PNG</c>, <c>SND0.AT3</c>, <c>DATA.PSP</c>, and <c>DATA.PSAR</c>.
    /// </remarks>
    public sealed class PbpArchive
    {
        #region Fields

        private readonly byte[] _dataPsar;
        private readonly byte[] _dataPsp;
        private readonly byte[] _icon0Png;
        private readonly byte[] _icon1Pmf;
        private readonly byte[] _paramSfo;
        private readonly byte[] _pic0Png;
        private readonly byte[] _pic1Png;
        private readonly byte[] _snd0At3;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the <c>DATA.PSAR</c> payload bytes (optional PS1/data archive).
        /// </summary>
        public byte[] DataPsar => _dataPsar;

        /// <summary>
        /// Gets the <c>DATA.PSP</c> payload bytes (main PSP PRX/ELF executable).
        /// </summary>
        public byte[] DataPsp => _dataPsp;

        /// <summary>
        /// Gets the <c>ICON0.PNG</c> payload bytes (optional 144x80 XMB icon).
        /// </summary>
        public byte[] Icon0Png => _icon0Png;

        /// <summary>
        /// Gets the <c>ICON1.PMF</c> payload bytes (optional animated XMB icon).
        /// </summary>
        public byte[] Icon1Pmf => _icon1Pmf;

        /// <summary>
        /// Gets the <c>PARAM.SFO</c> payload bytes (title and system metadata).
        /// </summary>
        public byte[] ParamSfo => _paramSfo;

        /// <summary>
        /// Gets the <c>PIC0.PNG</c> payload bytes (optional XMB overlay image).
        /// </summary>
        public byte[] Pic0Png => _pic0Png;

        /// <summary>
        /// Gets the <c>PIC1.PNG</c> payload bytes (optional 480x272 XMB background).
        /// </summary>
        public byte[] Pic1Png => _pic1Png;

        /// <summary>
        /// Gets the <c>SND0.AT3</c> payload bytes (optional ATRAC3 XMB music).
        /// </summary>
        public byte[] Snd0At3 => _snd0At3;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new <see cref="PbpArchive"/> with the eight ordered PBP payload slots.
        /// </summary>
        /// <param name="paramSfo">The <c>PARAM.SFO</c> bytes.</param>
        /// <param name="dataPsp">The <c>DATA.PSP</c> executable bytes.</param>
        /// <param name="icon0Png">Optional <c>ICON0.PNG</c> bytes.</param>
        /// <param name="icon1Pmf">Optional <c>ICON1.PMF</c> bytes.</param>
        /// <param name="pic0Png">Optional <c>PIC0.PNG</c> bytes.</param>
        /// <param name="pic1Png">Optional <c>PIC1.PNG</c> bytes.</param>
        /// <param name="snd0At3">Optional <c>SND0.AT3</c> bytes.</param>
        /// <param name="dataPsar">Optional <c>DATA.PSAR</c> bytes.</param>
        /// <remarks>
        /// Null optional slots are normalized to empty byte arrays.
        /// </remarks>
        public PbpArchive(
            byte[] paramSfo,
            byte[] dataPsp,
            byte[]? icon0Png = null,
            byte[]? icon1Pmf = null,
            byte[]? pic0Png = null,
            byte[]? pic1Png = null,
            byte[]? snd0At3 = null,
            byte[]? dataPsar = null)
        {
            ArgumentNullException.ThrowIfNull(paramSfo);
            ArgumentNullException.ThrowIfNull(dataPsp);

            _paramSfo = paramSfo;
            _icon0Png = icon0Png ?? [];
            _icon1Pmf = icon1Pmf ?? [];
            _pic0Png = pic0Png ?? [];
            _pic1Png = pic1Png ?? [];
            _snd0At3 = snd0At3 ?? [];
            _dataPsp = dataPsp;
            _dataPsar = dataPsar ?? [];
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Returns the eight section buffers in canonical PBP header order.
        /// </summary>
        /// <returns>
        /// An array of length 8 containing the payload buffers.
        /// </returns>
        /// <remarks>
        /// Order is <c>PARAM.SFO</c>, <c>ICON0.PNG</c>, <c>ICON1.PMF</c>, <c>PIC0.PNG</c>, <c>PIC1.PNG</c>, <c>SND0.AT3</c>, <c>DATA.PSP</c>, and <c>DATA.PSAR</c>.
        /// </remarks>
        public byte[][] GetOrderedSections()
        {
            return
            [
                _paramSfo,
                _icon0Png,
                _icon1Pmf,
                _pic0Png,
                _pic1Png,
                _snd0At3,
                _dataPsp,
                _dataPsar
            ];
        }

        #endregion
    }
}
