using System;
using System.Runtime.InteropServices;

using ZeroPsp.Sys;

[assembly: PspModule("HelloZeroCSharp", Attributes = 0, Major = 1, Minor = 0)]

namespace ZeroPsp.Sys
{
    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false)]
    public sealed class PspModuleAttribute : Attribute
    {
        public ushort Attributes { get; set; }

        public byte Major { get; set; } = 1;

        public byte Minor { get; set; }

        public string Name { get; }

        public PspModuleAttribute(string name)
        {
            Name = name;
        }
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class PspLibraryAttribute : Attribute
    {
        public ushort Flags { get; set; } = 0x4001;

        public string LibraryName { get; }

        public ushort Version { get; set; }

        public PspLibraryAttribute(string libraryName)
        {
            LibraryName = libraryName;
        }
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    public sealed class PspImportAttribute : Attribute
    {
        public string EntryPoint { get; set; }

        public uint Nid { get; }

        public PspImportAttribute(uint nid)
        {
            Nid = nid;
        }
    }
}

namespace HelloZeroCSharp
{
    [StructLayout(LayoutKind.Sequential)]
    public struct SceCtrlData
    {
        public uint TimeStamp;
        public uint Buttons;
        public byte Lx;
        public byte Ly;
        public byte Rsrv0;
        public byte Rsrv1;
        public byte Rsrv2;
        public byte Rsrv3;
        public byte Rsrv4;
        public byte Rsrv5;
    }

    [PspLibrary("IoFileMgrForUser", Version = 0x0000, Flags = 0x4001)]
    public static unsafe partial class IoFileMgrForUser
    {
        [PspImport(0x42EC03ACu)]
        public static partial int sceIoWrite(int fd, byte* data, int size);
    }

    [PspLibrary("LoadExecForUser", Version = 0x0000, Flags = 0x4001)]
    public static partial class LoadExecForUser
    {
        [PspImport(0x05572A5Fu)]
        public static partial void sceKernelExitGame();
    }

    [PspLibrary("sceDisplay", Version = 0x0000, Flags = 0x4001)]
    public static unsafe partial class SceDisplay
    {
        [PspImport(0x289D82FEu)]
        public static partial int sceDisplaySetFrameBuf(void* topaddr, int bufferwidth, int pixelformat, int sync);

        [PspImport(0x0E20F177u)]
        public static partial int sceDisplaySetMode(int mode, int width, int height);

        [PspImport(0x984C27E7u)]
        public static partial int sceDisplayWaitVblankStart();
    }

    [PspLibrary("sceCtrl", Version = 0x0000, Flags = 0x4001)]
    public static unsafe partial class SceCtrl
    {
        [PspImport(0x3A622550u)]
        public static partial int sceCtrlPeekBufferPositive(SceCtrlData* padData, int count);

        [PspImport(0x6A2774F3u)]
        public static partial int sceCtrlSetSamplingCycle(int cycle);

        [PspImport(0x1F4011E6u)]
        public static partial int sceCtrlSetSamplingMode(int mode);
    }

    public static unsafe class Program
    {
        private const uint PspCtrlStart = 0x00000008u;
        private const int ScreenHeight = 272;
        private const int ScreenWidth = 480;
        private const int Stride = 512;

        [UnmanagedCallersOnly(EntryPoint = "Program_Main")]
        public static void Program_Main()
        {
            byte* msg = stackalloc byte[32];
            msg[0] = (byte)'H'; msg[1] = (byte)'e'; msg[2] = (byte)'l'; msg[3] = (byte)'l'; msg[4] = (byte)'o';
            msg[5] = (byte)' '; msg[6] = (byte)'f'; msg[7] = (byte)'r'; msg[8] = (byte)'o'; msg[9] = (byte)'m';
            msg[10] = (byte)' '; msg[11] = (byte)'Z'; msg[12] = (byte)'e'; msg[13] = (byte)'r'; msg[14] = (byte)'o';
            msg[15] = (byte)' '; msg[16] = (byte)'C'; msg[17] = (byte)'#'; msg[18] = (byte)' '; msg[19] = (byte)'P';
            msg[20] = (byte)'S'; msg[21] = (byte)'P'; msg[22] = (byte)'!'; msg[23] = (byte)'\n';
            _ = IoFileMgrForUser.sceIoWrite(1, msg, 24);

            _ = SceDisplay.sceDisplaySetMode(0, ScreenWidth, ScreenHeight);
            _ = SceDisplay.sceDisplaySetFrameBuf((void*)0x04000000u, Stride, 3, 1);
            _ = SceCtrl.sceCtrlSetSamplingCycle(0);
            _ = SceCtrl.sceCtrlSetSamplingMode(1);

            uint* fb = (uint*)0x44000000u;
            uint frame = 0u;
            SceCtrlData pad;

            while (true)
            {
                FillRect(fb, 0, 0, ScreenWidth, ScreenHeight, 0xFF3A1A0Cu);
                FillRect(fb, 16, 16, 448, 44, 0xFF884418u);
                FillRect(fb, 16, 76, 448, 124, 0xFF24140Au);

                FillRect(fb, 28, 164, 424, 18, 0xFF443322u);
                int barX = 28 + (int)((frame * 4u) % 364u);
                FillRect(fb, barX, 164, 60, 18, 0xFF00D7FFu);

                _ = SceDisplay.sceDisplayWaitVblankStart();

                pad.Buttons = 0u;
                _ = SceCtrl.sceCtrlPeekBufferPositive(&pad, 1);

                if ((pad.Buttons & PspCtrlStart) != 0u)
                {
                    break;
                }

                frame++;
            }

            LoadExecForUser.sceKernelExitGame();
        }

        private static void FillRect(uint* fb, int x0, int y0, int width, int height, uint color)
        {
            for (int y = y0; y < y0 + height; y++)
            {
                uint* row = fb + (y * Stride);

                for (int x = x0; x < x0 + width; x++)
                {
                    row[x] = color;
                }
            }
        }
    }
}
