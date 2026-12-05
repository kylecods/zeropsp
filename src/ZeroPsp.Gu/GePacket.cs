using System;

namespace ZeroPsp.Gu
{
    /// <summary>
    /// Encodes and decodes 32-bit Sony PSP Graphics Engine display list packets.
    /// </summary>
    /// <remarks>
    /// Each GE packet packs an 8-bit <see cref="GeCommand"/> opcode in bits <c>24..31</c> and a 24-bit argument in bits <c>0..23</c>.
    /// </remarks>
    public static class GePacket
    {
        #region Public Methods

        /// <summary>
        /// Extracts the 24-bit unsigned argument from a 32-bit GE command packet.
        /// </summary>
        /// <param name="packet">The encoded 32-bit GE packet.</param>
        /// <returns>
        /// The 24-bit argument value (<c>packet &amp; 0x00FFFFFF</c>).
        /// </returns>
        /// <remarks>
        /// Masks off the upper opcode byte.
        /// </remarks>
        public static uint DecodeArgument(uint packet)
        {
            return packet & 0x00FFFFFFu;
        }

        /// <summary>
        /// Extracts the 8-bit <see cref="GeCommand"/> opcode from a 32-bit GE command packet.
        /// </summary>
        /// <param name="packet">The encoded 32-bit GE packet.</param>
        /// <returns>
        /// The decoded <see cref="GeCommand"/> opcode.
        /// </returns>
        /// <remarks>
        /// Reads bits <c>24..31</c> of the packet word.
        /// </remarks>
        public static GeCommand DecodeCommand(uint packet)
        {
            return (GeCommand)(packet >> 24);
        }

        /// <summary>
        /// Packs a <see cref="GeCommand"/> opcode and 24-bit integer argument into a 32-bit GE display list word.
        /// </summary>
        /// <param name="command">The GE command opcode.</param>
        /// <param name="argument">The 24-bit command argument (upper 8 bits are masked off).</param>
        /// <returns>
        /// The encoded 32-bit GE packet word.
        /// </returns>
        /// <example>
        /// <code>
        /// uint packet = GePacket.Pack(GeCommand.ClearMode, 0x0101u);
        /// </code>
        /// </example>
        /// <remarks>
        /// Produces <c>((uint)command &lt;&lt; 24) | (argument &amp; 0x00FFFFFFu)</c>.
        /// </remarks>
        public static uint Pack(GeCommand command, uint argument = 0u)
        {
            return ((uint)command << 24) | (argument & 0x00FFFFFFu);
        }

        /// <summary>
        /// Packs a <see cref="GeCommand"/> opcode and an IEEE-754 single-precision float shifted to PSP GE 24-bit precision.
        /// </summary>
        /// <param name="command">The GE command opcode.</param>
        /// <param name="value">The single-precision floating-point argument.</param>
        /// <returns>
        /// The encoded 32-bit GE packet word.
        /// </returns>
        /// <remarks>
        /// PSP GE truncates the lowest 8 mantissa bits via <c>BitConverter.SingleToUInt32Bits(value) &gt;&gt; 8</c>.
        /// </remarks>
        public static uint PackFloat(GeCommand command, float value)
        {
            uint encoded24 = BitConverter.SingleToUInt32Bits(value) >> 8;

            return ((uint)command << 24) | (encoded24 & 0x00FFFFFFu);
        }

        #endregion
    }
}
