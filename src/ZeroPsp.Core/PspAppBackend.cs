using System;

using ZeroPsp.Gu;
using ZeroPsp.Sys;
using ZeroPsp.Sys.Memory;

namespace ZeroPsp.Core
{
    internal abstract class PspAppBackend
    {
        #region Public Methods

        public abstract void BeginFrame(PspAppConfig config, GuContext? gu, DebugScreen? screen);

        public abstract PspArena CreateArena(PspAppConfig config);

        public abstract void EndFrame(PspAppConfig config, GuContext? gu, DebugScreen? screen);

        public abstract ulong GetCurrentTicks();

        public abstract ulong GetTickResolution();

        public abstract void Initialize(PspAppConfig config, PspArena arena, out DebugScreen? screen, out GuContext? gu);

        public abstract void PollController(GamePad gamePad);

        public abstract void Setup(PspAppConfig config);

        public abstract bool ShouldContinue(PspAppConfig config);

        public abstract void Shutdown(PspAppConfig config, bool cleanExit);

        #endregion
    }

    internal sealed class HardwarePspAppBackend : PspAppBackend
    {
        #region Fields

        private VramAllocation _depth;
        private unsafe uint* _displayList;
        private int _displayListCapacity;
        private VramAllocation _fb0;
        private VramAllocation _fb1;
        private bool _guInitialized;
        private VramAllocator? _vram;

        #endregion

        #region Public Methods

        public override void BeginFrame(PspAppConfig config, GuContext? gu, DebugScreen? screen)
        {
            if (gu is null)
            {
                return;
            }

            unsafe
            {
                gu.Start(GuContextType.Direct, _displayList, _displayListCapacity);
            }

            if (!_guInitialized)
            {
                gu.DrawBuffer(config.PixelFormat, _fb0.Offset, config.FramebufferStride);
                gu.DispBuffer(config.FramebufferWidth, config.FramebufferHeight, _fb1.Offset, config.FramebufferStride);

                if (config.EnableDepthBuffer)
                {
                    gu.DepthBuffer(_depth.Offset, config.FramebufferStride);
                }

                gu.Offset(2048 - (config.FramebufferWidth / 2), 2048 - (config.FramebufferHeight / 2));
                gu.Viewport(2048, 2048, config.FramebufferWidth, config.FramebufferHeight);
                gu.Scissor(0, 0, config.FramebufferWidth - 1, config.FramebufferHeight - 1);
                gu.Enable(GuState.ScissorTest);

                _guInitialized = true;
            }
            else
            {
                gu.DrawBuffer(config.PixelFormat, gu.DrawOffset, config.FramebufferStride);
            }
        }

        public override PspArena CreateArena(PspAppConfig config)
        {
            return PspArena.CreateFromUserPartition(config.ArenaSize, "ZeroPspAppArena");
        }

        public override void EndFrame(PspAppConfig config, GuContext? gu, DebugScreen? screen)
        {
            if (gu is not null)
            {
                if (gu.IsActive)
                {
                    _ = gu.Finish(submitToHardware: true);
                }

                if (config.WaitForVblank)
                {
                    _ = SceDisplay.sceDisplayWaitVblankStart();
                }

                uint newDrawOffset = gu.SwapBuffers(_vram!);

                if (screen is not null)
                {
                    unsafe
                    {
                        screen.SetNativeBuffer((uint*)((byte*)_vram!.BaseAddress + newDrawOffset));
                    }
                }

                return;
            }

            if (config.WaitForVblank)
            {
                _ = SceDisplay.sceDisplayWaitVblankStart();
            }
        }

        public override ulong GetCurrentTicks()
        {
            ulong tick = 0uL;

            unsafe
            {
                _ = SceRtc.sceRtcGetCurrentTick(&tick);
            }

            return tick;
        }

        public override ulong GetTickResolution()
        {
            return SceRtc.sceRtcGetTickResolution();
        }

        public override void Initialize(PspAppConfig config, PspArena arena, out DebugScreen? screen, out GuContext? gu)
        {
            _vram = VramAllocator.CreateFromHardware();
            int bpp = GetBytesPerPixel(config.PixelFormat);
            _fb0 = _vram.AllocateFramebuffer(config.FramebufferStride, config.FramebufferHeight, bpp);

            if (config.EnableGu)
            {
                _fb1 = _vram.AllocateFramebuffer(config.FramebufferStride, config.FramebufferHeight, bpp);
            }

            screen = null;

            if (config.EnableDebugScreen)
            {
                unsafe
                {
                    screen = new DebugScreen((uint*)_fb0.Pointer, config.FramebufferWidth, config.FramebufferHeight, config.FramebufferStride);
                }
            }

            gu = null;

            if (config.EnableGu)
            {
                if (config.EnableDepthBuffer)
                {
                    _depth = _vram.AllocateFramebuffer(config.FramebufferStride, config.FramebufferHeight, 2);
                }

                _displayListCapacity = config.DisplayListCapacityWords;

                unsafe
                {
                    _displayList = arena.Allocate<uint>(_displayListCapacity, alignment: 16);
                }

                gu = new GuContext();
            }
        }

        public override void PollController(GamePad gamePad)
        {
            _ = gamePad.Poll();
        }

        public override void Setup(PspAppConfig config)
        {
            if (config.EnableCallbacks)
            {
                _ = PspCallbacks.SetupExitCallbacks();
            }

            GamePad.InitializeHardware();
            _ = SceDisplay.sceDisplaySetMode(0, config.FramebufferWidth, config.FramebufferHeight);

            unsafe
            {
                void* initialDisplayPtr = config.EnableGu ? _fb1.Pointer : _fb0.Pointer;
                _ = SceDisplay.sceDisplaySetFrameBuf(
                    initialDisplayPtr,
                    config.FramebufferStride,
                    (int)config.PixelFormat,
                    (int)PspDisplaySetBufSync.NextVblank);
            }
        }

        public override bool ShouldContinue(PspAppConfig config)
        {
            return !config.EnableCallbacks || PspCallbacks.IsRunning;
        }

        public override void Shutdown(PspAppConfig config, bool cleanExit)
        {
            _guInitialized = false;
            _vram = null;

            unsafe
            {
                _displayList = null;
            }

            if (cleanExit && config.ExitGameOnShutdown)
            {
                LoadExecForUser.sceKernelExitGame();
            }
        }

        #endregion

        #region Private Methods

        private static int GetBytesPerPixel(PspDisplayPixelFormat format)
        {
            return format == PspDisplayPixelFormat.Psm8888 ? 4 : 2;
        }

        #endregion
    }
}
