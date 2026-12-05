using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

using FluentAssertions;

using Xunit;

using ZeroPsp.Gu;
using ZeroPsp.Sys;
using ZeroPsp.Sys.Memory;

namespace ZeroPsp.Core.Tests
{
    public sealed class PspAppTests
    {
        #region Public Methods

        [Fact]
        public void PspApp_BeginFrameOnFrame1Plus_EmitsDrawBufferForSwappedOffset()
        {
            FakePspAppBackend backend = new(maxBackendFrames: 3, swapGuOffsetsOnEndFrame: true);
            using RecordingApp app = new(new PspAppConfig
            {
                EnableDebugScreen = false,
                EnableGu = true
            });

            app.Run(backend);

            app.Events.Should().Equal("OnLoad", "OnFrame:0", "OnFrame:1", "OnFrame:2", "OnUnload");
            app.FrameDrawOffsets.Should().Equal(0x00000000u, 0x00088000u, 0x00000000u);
        }

        [Fact]
        public void PspApp_ExitViaCallbacks_TerminatesLoopAndInvokesOnUnload()
        {
            FakePspAppBackend backend = new(maxBackendFrames: 2);
            using RecordingApp app = new(new PspAppConfig
            {
                EnableDebugScreen = true,
                EnableGu = false
            });

            app.Run(backend);

            app.Events.Should().Equal("OnLoad", "OnFrame:0", "OnFrame:1", "OnUnload");
            app.Frames.Should().HaveCount(2);
            app.IsRunning.Should().BeFalse();
            backend.ShutdownCleanExit.Should().BeTrue();
        }

        [Fact]
        public void PspApp_InvalidConfigAndLifecycleGuards_ThrowExactExceptions()
        {
            using RecordingApp unstarted = new(new PspAppConfig());

            Action readArena = () => _ = unstarted.Arena;
            readArena.Should().Throw<InvalidOperationException>()
                .WithMessage("Arena is only available while the application is running inside OnLoad, OnFrame, or OnUnload.");

            Action readGamePad = () => _ = unstarted.GamePad;
            readGamePad.Should().Throw<InvalidOperationException>()
                .WithMessage("GamePad is only available while the application is running.");

            Action readGu = () => _ = unstarted.Gu;
            readGu.Should().Throw<InvalidOperationException>()
                .WithMessage("Gu is only available while the application is running and EnableGu is true.");

            Action readScreen = () => _ = unstarted.Screen;
            readScreen.Should().Throw<InvalidOperationException>()
                .WithMessage("Screen is only available while the application is running and EnableDebugScreen is true.");

            using RecordingApp badStride = new(new PspAppConfig { FramebufferStride = 500 });
            Action runBadStride = () => badStride.Run(new FakePspAppBackend(1));
            runBadStride.Should().Throw<ArgumentOutOfRangeException>()
                .WithMessage($"FramebufferStride must be a multiple of 64 pixels and at least FramebufferWidth. (Parameter 'FramebufferStride'){Environment.NewLine}Actual value was 500.");

            using RecordingApp badDebugFmt = new(new PspAppConfig
            {
                EnableDebugScreen = true,
                PixelFormat = PspDisplayPixelFormat.Psm5650
            });
            Action runBadDebugFmt = () => badDebugFmt.Run(new FakePspAppBackend(1));
            runBadDebugFmt.Should().Throw<InvalidOperationException>()
                .WithMessage("DebugScreen requires PspDisplayPixelFormat.Psm8888.");

            using RecordingApp tooSmallArena = new(new PspAppConfig
            {
                ArenaSize = 4096u,
                DisplayListCapacityWords = 2048,
                EnableDebugScreen = false,
                EnableGu = true
            });
            Action runTooSmallArena = () => tooSmallArena.Run(new FakePspAppBackend(1));
            runTooSmallArena.Should().Throw<InvalidOperationException>()
                .WithMessage("ArenaSize (4096 bytes) must be at least 8192 bytes to allocate DisplayListCapacityWords (2048) when EnableGu is true.");

            RecordingApp disposedApp = new(new PspAppConfig());
            disposedApp.Dispose();
            Action runDisposed = () => disposedApp.Run(new FakePspAppBackend(1));
            runDisposed.Should().Throw<ObjectDisposedException>();
        }

        [Fact]
        public void PspApp_OnFrameThrows_StillInvokesOnUnloadAndTearsDownResources()
        {
            FakePspAppBackend backend = new(maxBackendFrames: 5);
            using ThrowingApp app = new(throwOnFrameIndex: 1uL, throwInOnUnload: false);

            Action act = () => app.Run(backend);
            act.Should().Throw<InvalidOperationException>()
                .WithMessage("Simulated failure inside OnFrame.");

            app.Events.Should().Equal("OnLoad", "OnFrame:0", "OnFrame:1", "OnUnload");
            app.IsRunning.Should().BeFalse();
            backend.ShutdownCleanExit.Should().BeFalse();
            backend.ShutdownCalled.Should().BeTrue();
        }

        [Fact]
        public void PspApp_OnFrameAndOnUnloadBothThrow_PreservesOriginalOnFrameExceptionAndSetsCleanExitFalse()
        {
            FakePspAppBackend backend = new(maxBackendFrames: 5);
            using ThrowingApp app = new(throwOnFrameIndex: 0uL, throwInOnUnload: true);

            Action act = () => app.Run(backend);
            act.Should().Throw<InvalidOperationException>()
                .WithMessage("Simulated failure inside OnFrame.");

            app.Events.Should().Equal("OnLoad", "OnFrame:0", "OnUnload");
            app.IsRunning.Should().BeFalse();
            backend.ShutdownCalled.Should().BeTrue();
            backend.ShutdownCleanExit.Should().BeFalse();
        }

        [Fact]
        public void PspApp_OnLoadRequestsExit_SkipsFrameLoopAndRunsOnUnload()
        {
            FakePspAppBackend backend = new(maxBackendFrames: 5);
            using RecordingApp app = new(
                new PspAppConfig { EnableDebugScreen = false, EnableGu = false },
                exitInOnLoad: true);

            app.Run(backend);

            app.Events.Should().Equal("OnLoad", "OnUnload");
            app.Frames.Should().BeEmpty();
            backend.BeginFrameCount.Should().Be(0);
            backend.EndFrameCount.Should().Be(0);
            backend.ShutdownCleanExit.Should().BeTrue();
        }

        [Fact]
        public void PspApp_OnUnloadThrows_SetsCleanExitFalseAndDisposesBeforeShutdown()
        {
            FakePspAppBackend backend = new(maxBackendFrames: 1);
            using ThrowingApp app = new(throwOnFrameIndex: null, throwInOnUnload: true);

            Action act = () => app.Run(backend);
            act.Should().Throw<InvalidOperationException>()
                .WithMessage("Simulated failure inside OnUnload.");

            app.Events.Should().Equal("OnLoad", "OnFrame:0", "OnUnload");
            app.IsRunning.Should().BeFalse();
            backend.ShutdownCalled.Should().BeTrue();
            backend.ShutdownCleanExit.Should().BeFalse();
            backend.ArenaDisposedBeforeShutdown.Should().BeTrue();
            backend.GuInactiveBeforeShutdown.Should().BeTrue();
        }

        [Fact]
        public void PspApp_ReentrantRun_ThrowsExactInvalidOperationException()
        {
            FakePspAppBackend backend = new(maxBackendFrames: 2);
            using ReentrantApp app = new(backend);

            Action act = () => app.Run(backend);
            act.Should().Throw<InvalidOperationException>()
                .WithMessage("PspApp.Run() cannot be re-entered while the application is already running.");

            backend.ShutdownCalled.Should().BeTrue();
            backend.ShutdownCleanExit.Should().BeFalse();
        }

        [Fact]
        public void PspApp_RunsMultiFrameLifecycle_RecordsTimingGuPacketsScreenAndControllerInput()
        {
            FakePspAppBackend backend = new(
                maxBackendFrames: 10,
                samples:
                [
                    new SceCtrlData { Buttons = PspCtrlButtons.None, Lx = 128, Ly = 128 },
                    new SceCtrlData { Buttons = PspCtrlButtons.Cross, Lx = 255, Ly = 0 },
                    new SceCtrlData { Buttons = PspCtrlButtons.Start, Lx = 128, Ly = 128 }
                ]);

            using RecordingApp app = new(
                new PspAppConfig
                {
                    EnableDebugScreen = true,
                    EnableGu = true
                },
                exitOnStartPress: true);

            app.Run(backend);

            app.Events.Should().Equal("OnLoad", "OnFrame:0", "OnFrame:1", "OnFrame:2", "OnUnload");
            app.Frames.Should().HaveCount(3);

            app.Frames[0].FrameIndex.Should().Be(0uL);
            app.Frames[0].DeltaSeconds.Should().Be(0.0f);
            app.Frames[0].TotalSeconds.Should().Be(0.0f);

            app.Frames[1].FrameIndex.Should().Be(1uL);
            app.Frames[1].DeltaSeconds.Should().BeApproximately(0.016f, 0.0001f);
            app.Frames[1].TotalSeconds.Should().BeApproximately(0.016f, 0.0001f);

            app.Frames[2].FrameIndex.Should().Be(2uL);
            app.Frames[2].DeltaSeconds.Should().BeApproximately(0.016f, 0.0001f);
            app.Frames[2].TotalSeconds.Should().BeApproximately(0.032f, 0.0001f);

            app.SawCrossJustPressedOnFrame1.Should().BeTrue();
            app.LastGuWordCount.Should().Be(17);
            backend.BeginFrameCount.Should().Be(3);
            backend.EndFrameCount.Should().Be(3);
            backend.ShutdownCleanExit.Should().BeTrue();
            backend.ArenaDisposedBeforeShutdown.Should().BeTrue();
            backend.GuInactiveBeforeShutdown.Should().BeTrue();
            app.IsExitRequested.Should().BeTrue();
            app.IsRunning.Should().BeFalse();
        }

        #endregion

        #region Nested Types

        private sealed class FakePspAppBackend : PspAppBackend
        {
            #region Fields

            private PspArena? _arena;
            private byte[]? _arenaBacking;
            private GCHandle _arenaHandle;
            private readonly List<uint[]> _displayLists = new();
            private int _frameCounter;
            private uint[]? _framebuffer;
            private GuContext? _gu;
            private bool _guInitialized;
            private readonly int _maxBackendFrames;
            private readonly SceCtrlData[] _samples;
            private readonly bool _swapGuOffsetsOnEndFrame;
            private ulong _ticks = 1_000_000uL;

            #endregion

            #region Properties

            public bool ArenaDisposedBeforeShutdown { get; private set; }

            public int BeginFrameCount { get; private set; }

            public int EndFrameCount { get; private set; }

            public bool GuInactiveBeforeShutdown { get; private set; }

            public bool ShutdownCalled { get; private set; }

            public bool ShutdownCleanExit { get; private set; }

            #endregion

            #region Constructors

            public FakePspAppBackend(
                int maxBackendFrames,
                bool swapGuOffsetsOnEndFrame = false,
                params SceCtrlData[] samples)
            {
                _maxBackendFrames = maxBackendFrames;
                _swapGuOffsetsOnEndFrame = swapGuOffsetsOnEndFrame;
                _samples = samples;
            }

            #endregion

            #region Public Methods

            public override void BeginFrame(PspAppConfig config, GuContext? gu, DebugScreen? screen)
            {
                BeginFrameCount++;

                if (gu is null)
                {
                    return;
                }

                uint[] list = new uint[config.DisplayListCapacityWords];
                _displayLists.Add(list);
                gu.Start(GuContextType.Send, list);

                if (!_guInitialized)
                {
                    gu.DrawBuffer(config.PixelFormat, 0x00000000u, config.FramebufferStride);
                    gu.DispBuffer(config.FramebufferWidth, config.FramebufferHeight, 0x00088000u, config.FramebufferStride);
                    _guInitialized = true;
                }
                else
                {
                    gu.DrawBuffer(config.PixelFormat, gu.DrawOffset, config.FramebufferStride);
                }
            }

            public override unsafe PspArena CreateArena(PspAppConfig config)
            {
                _arenaBacking = new byte[config.ArenaSize];
                _arenaHandle = GCHandle.Alloc(_arenaBacking, GCHandleType.Pinned);
                _arena = new PspArena((byte*)_arenaHandle.AddrOfPinnedObject(), config.ArenaSize);

                return _arena;
            }

            public override void EndFrame(PspAppConfig config, GuContext? gu, DebugScreen? screen)
            {
                EndFrameCount++;

                if (gu is not null)
                {
                    if (gu.IsActive)
                    {
                        _ = gu.EndList();
                    }

                    if (_swapGuOffsetsOnEndFrame)
                    {
                        _ = gu.SwapBufferOffsets();
                    }
                }

                _frameCounter++;
                _ticks += 16_000uL;
            }

            public override ulong GetCurrentTicks()
            {
                return _ticks;
            }

            public override ulong GetTickResolution()
            {
                return 1_000_000uL;
            }

            public override void Initialize(PspAppConfig config, PspArena arena, out DebugScreen? screen, out GuContext? gu)
            {
                screen = null;
                gu = null;

                if (config.EnableDebugScreen)
                {
                    _framebuffer = new uint[config.FramebufferStride * config.FramebufferHeight];
                    screen = new DebugScreen(_framebuffer, config.FramebufferWidth, config.FramebufferHeight, config.FramebufferStride);
                }

                if (config.EnableGu)
                {
                    gu = new GuContext();
                    _gu = gu;
                }
            }

            public override void PollController(GamePad gamePad)
            {
                if (_samples.Length == 0)
                {
                    gamePad.Update(new SceCtrlData { Lx = 128, Ly = 128 });

                    return;
                }

                int index = _frameCounter < _samples.Length ? _frameCounter : _samples.Length - 1;
                gamePad.Update(_samples[index]);
            }

            public override void Setup(PspAppConfig config)
            {
            }

            public override bool ShouldContinue(PspAppConfig config)
            {
                return _frameCounter < _maxBackendFrames;
            }

            public override void Shutdown(PspAppConfig config, bool cleanExit)
            {
                ShutdownCalled = true;
                ShutdownCleanExit = cleanExit;
                GuInactiveBeforeShutdown = _gu is null || !_gu.IsActive;

                if (_arena is not null)
                {
                    try
                    {
                        unsafe
                        {
                            _ = _arena.Allocate(16);
                        }

                        ArenaDisposedBeforeShutdown = false;
                    }
                    catch (ObjectDisposedException)
                    {
                        ArenaDisposedBeforeShutdown = true;
                    }
                }

                if (_arenaHandle.IsAllocated)
                {
                    _arenaHandle.Free();
                }
            }

            #endregion
        }

        private sealed class RecordingApp : PspApp
        {
            #region Fields

            private readonly List<string> _events = new();
            private readonly bool _exitInOnLoad;
            private readonly bool _exitOnStartPress;
            private readonly List<uint> _frameDrawOffsets = new();
            private readonly List<PspFrameContext> _frames = new();

            #endregion

            #region Properties

            public IReadOnlyList<string> Events => _events;

            public IReadOnlyList<uint> FrameDrawOffsets => _frameDrawOffsets;

            public IReadOnlyList<PspFrameContext> Frames => _frames;

            public int LastGuWordCount { get; private set; }

            public bool SawCrossJustPressedOnFrame1 { get; private set; }

            #endregion

            #region Constructors

            public RecordingApp(PspAppConfig config, bool exitOnStartPress = false, bool exitInOnLoad = false)
                : base(config)
            {
                _exitOnStartPress = exitOnStartPress;
                _exitInOnLoad = exitInOnLoad;
            }

            #endregion

            #region Protected Methods

            protected override void OnFrame(PspFrameContext frame)
            {
                _events.Add($"OnFrame:{frame.FrameIndex}");
                _frames.Add(frame);

                if (frame.FrameIndex == 1uL && GamePad.WasPressed(PspCtrlButtons.Cross))
                {
                    SawCrossJustPressedOnFrame1 = true;
                }

                if (Config.EnableGu)
                {
                    _frameDrawOffsets.Add(Gu.DrawOffset);
                    Gu.ClearColor(0xFF201000u);
                    Gu.Clear(GuClearFlags.ColorBuffer);
                    LastGuWordCount = Gu.WordCount;
                }

                if (Config.EnableDebugScreen)
                {
                    Screen.WriteLine($"Frame {frame.FrameIndex}");
                }

                if (_exitOnStartPress && GamePad.WasPressed(PspCtrlButtons.Start))
                {
                    RequestExit();
                }
            }

            protected override void OnLoad()
            {
                _ = Arena;
                _events.Add("OnLoad");

                if (_exitInOnLoad)
                {
                    RequestExit();
                }
            }

            protected override void OnUnload()
            {
                _events.Add("OnUnload");
            }

            #endregion
        }

        private sealed class ReentrantApp : PspApp
        {
            #region Fields

            private readonly PspAppBackend _backend;

            #endregion

            #region Constructors

            public ReentrantApp(PspAppBackend backend)
                : base(new PspAppConfig { EnableDebugScreen = false, EnableGu = false })
            {
                _backend = backend;
            }

            #endregion

            #region Protected Methods

            protected override void OnFrame(PspFrameContext frame)
            {
                Run(_backend);
            }

            #endregion
        }

        private sealed class ThrowingApp : PspApp
        {
            #region Fields

            private readonly List<string> _events = new();
            private readonly bool _throwInOnUnload;
            private readonly ulong? _throwOnFrameIndex;

            #endregion

            #region Properties

            public IReadOnlyList<string> Events => _events;

            #endregion

            #region Constructors

            public ThrowingApp(ulong? throwOnFrameIndex, bool throwInOnUnload)
                : base(new PspAppConfig { EnableDebugScreen = false, EnableGu = true })
            {
                _throwOnFrameIndex = throwOnFrameIndex;
                _throwInOnUnload = throwInOnUnload;
            }

            #endregion

            #region Protected Methods

            protected override void OnFrame(PspFrameContext frame)
            {
                _events.Add($"OnFrame:{frame.FrameIndex}");

                if (_throwOnFrameIndex == frame.FrameIndex)
                {
                    throw new InvalidOperationException("Simulated failure inside OnFrame.");
                }
            }

            protected override void OnLoad()
            {
                _events.Add("OnLoad");
            }

            protected override void OnUnload()
            {
                _events.Add("OnUnload");

                if (_throwInOnUnload)
                {
                    throw new InvalidOperationException("Simulated failure inside OnUnload.");
                }
            }

            #endregion
        }

        #endregion
    }
}
