using System;

namespace ZeroPsp.Sys
{
    /// <summary>
    /// Bitmask of Sony PSP controller button flags returned in <see cref="SceCtrlData.Buttons"/>.
    /// </summary>
    /// <remarks>
    /// Values match the hardware bit positions reported by <c>sceCtrlReadBufferPositive</c>.
    /// </remarks>
    [Flags]
    public enum PspCtrlButtons : uint
    {
        /// <summary>
        /// No buttons pressed.
        /// </summary>
        None = 0x00000000u,

        /// <summary>
        /// Select button.
        /// </summary>
        Select = 0x00000001u,

        /// <summary>
        /// Start button.
        /// </summary>
        Start = 0x00000008u,

        /// <summary>
        /// D-pad Up.
        /// </summary>
        Up = 0x00000010u,

        /// <summary>
        /// D-pad Right.
        /// </summary>
        Right = 0x00000020u,

        /// <summary>
        /// D-pad Down.
        /// </summary>
        Down = 0x00000040u,

        /// <summary>
        /// D-pad Left.
        /// </summary>
        Left = 0x00000080u,

        /// <summary>
        /// Left shoulder trigger.
        /// </summary>
        LTrigger = 0x00000100u,

        /// <summary>
        /// Right shoulder trigger.
        /// </summary>
        RTrigger = 0x00000200u,

        /// <summary>
        /// Triangle face button.
        /// </summary>
        Triangle = 0x00001000u,

        /// <summary>
        /// Circle face button.
        /// </summary>
        Circle = 0x00002000u,

        /// <summary>
        /// Cross face button.
        /// </summary>
        Cross = 0x00004000u,

        /// <summary>
        /// Square face button.
        /// </summary>
        Square = 0x00008000u,

        /// <summary>
        /// Home button (kernel/system).
        /// </summary>
        Home = 0x00010000u,

        /// <summary>
        /// Hold switch engaged.
        /// </summary>
        Hold = 0x00020000u,

        /// <summary>
        /// WLAN switch active.
        /// </summary>
        WlanUp = 0x00040000u,

        /// <summary>
        /// Remote control input present.
        /// </summary>
        Remote = 0x00080000u,

        /// <summary>
        /// Volume up button.
        /// </summary>
        VolUp = 0x00100000u,

        /// <summary>
        /// Volume down button.
        /// </summary>
        VolDown = 0x00200000u,

        /// <summary>
        /// Screen brightness button.
        /// </summary>
        Screen = 0x00400000u,

        /// <summary>
        /// Music note button.
        /// </summary>
        Note = 0x00800000u,

        /// <summary>
        /// UMD disc presence flag.
        /// </summary>
        Disc = 0x01000000u,

        /// <summary>
        /// Memory Stick presence flag.
        /// </summary>
        MemoryStick = 0x02000000u
    }
}
