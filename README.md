# ZeroPsp.Sdk

**ZeroPsp.Sdk** is a clean-room PlayStation Portable (PSP) SDK for **C# / Zero C#** (`onurgumus/zero-csharp`), modeled after `rust-psp` and `SharpProspero` — with **zero dependency on `pspsdk`, `psp-gcc`, or GPL-encumbered headers/libraries**.

Instead of relying on inline assembly or a custom GCC toolchain, ZeroPsp.Sdk pairs **Roslyn Incremental Source Generators**, **MSBuild**, **LLVM (`clang` / `ld.lld`)**, and **pure C# packaging tools** (`prxgen`, `mksfo`, `pack-pbp`) to compile safe C# applications directly into bootable PSP `EBOOT.PBP` packages.

---

## Features

- **100% Safe C# End-User API (`ZeroPsp.Core`):** Derive from `PspApp`, decorate with `[PspEntryPoint]` and `[assembly: PspModule(...)]`, and override `OnLoad()`, `OnFrame(PspFrameContext)`, and `OnUnload()`. No `unsafe`, no raw pointers, and no `<AllowUnsafeBlocks>` required in user projects.
- **Clean-Room GE Graphics & 3D Math (`ZeroPsp.Gu`, `ZeroPsp.Gum`):** Pure C# Graphics Engine display-list builder (`GuContext`), safe inline vertex allocation (`Span<TVertex> Gu.GetMemory<TVertex>(int)`), 16×8-byte PSP texture swizzler (`TextureSwizzler`), single-precision column-major 3D math (`GumMatrixStack`), and optional VFPU assembly bindings (`vfpu_math.s`).
- **Clean-Room NID Syscall Bindings (`ZeroPsp.Sys` + `ZeroPsp.Generators`):** 73 SHA-1 verified Tier 1–3 PSP NID bindings (`ThreadManForUser`, `SysMemUserForUser`, `LoadExecForUser`, `UtilsForUser`, `sceDisplay`, `sceCtrl`, `IoFileMgrForUser`, `sceRtc`, `sceGe_user`, `sceAudio`, `scePower`, `sceUtility`) plus `PspArena` and `VramAllocator`. Unused stubs are automatically stripped by `ld.lld --gc-sections`.
- **Pure C# PSP Binary Packaging (`ZeroPsp.Tools`):** Built-in `prxgen` (ELF32 MIPS → `ET_PSP_PRX` `0xFFA0` with `PT_PRXRELOC` + `SHT_PRXRELOC`), `mksfo` (`PARAM.SFO`), `pack-pbp` (`EBOOT.PBP`), and `extract-asm`.
- **Zero-Config Project Template (`templates/zeropsp`):** Scaffold new PSP apps with `dotnet new zeropsp`.

---

## Prerequisites

### Building & Testing the SDK on Your Host
- **.NET 11 SDK** (`11.0.100` or newer; C# 15).

### Cross-Compiling & Running `EBOOT.PBP` for PSP
- **LLVM** with `clang` and `ld.lld` in your `PATH` (or configured via `-p:ZeroPspClangPath=...` and `-p:ZeroPspLldPath=...`).
- **Zero C# / NativeAOT-LLVM** bitcode (`.bc`) for compiling managed C# IL to 32-bit little-endian MIPS Allegrex object code (`-p:ZeroPspLlvmBitcode=<path-to-app.bc>`), plus an optional `mipsel` `libcompiler_rt.a` (`-p:ZeroPspCompilerRtPath=...`).
- **PPSSPP** or **PPSSPPHeadless** (optional, for `dotnet run -p:ZeroTarget=psp`).

> You do **not** need `pspdev`, `pspsdk`, or `psp-gcc`.

### Automated Setup Scripts

Check what is installed or automatically install missing prerequisites (`.NET 11 SDK`, `LLVM`, optional `PPSSPP`, and the `zeropsp` project template):

- **Windows (PowerShell):**
  ```powershell
  .\scripts\setup.ps1              # Check and install missing tools
  .\scripts\setup.ps1 -CheckOnly   # Check only without installing
  ```
- **Linux / macOS (Bash):**
  ```bash
  chmod +x ./scripts/setup.sh
  ./scripts/setup.sh               # Check and install missing tools
  ./scripts/setup.sh --check-only  # Check only without installing
  ```

---

## Quick Start

### 1. Write a Safe PSP App

```csharp
using ZeroPsp.Core;
using ZeroPsp.Sys;

[assembly: PspModule("ZeroPspApp", Attributes = 0, Major = 1, Minor = 0)]

namespace ZeroPspApp
{
    [PspEntryPoint]
    public sealed class App : PspApp
    {
        public App()
            : base(new PspAppConfig
            {
                EnableGu = false,
                EnableDebugScreen = true,
                WaitForVblank = true
            })
        {
        }

        protected override void OnLoad()
        {
            Screen.Clear();
            Screen.WriteLine("Hello from Zero C# PSP SDK!");
            Screen.WriteLine("Press START to exit.");
        }

        protected override void OnFrame(PspFrameContext frame)
        {
            if (GamePad.WasPressed(PspCtrlButtons.Start))
            {
                RequestExit();
            }
        }
    }
}
```

See [samples/HelloPsp/Program.cs](samples/HelloPsp/Program.cs) for a full 100% safe 3D hardware-accelerated example using `GuContext`, `GumMatrixStack`, `DebugScreen`, and `GamePad`.

### 2. Create a Project from the Template

```bash
dotnet new install ./templates/zeropsp
dotnet new zeropsp -n MyPspGame
cd MyPspGame
```

### 3. Build for PSP (`EBOOT.PBP`)

Use the helper build scripts (auto-detects LLVM `clang`/`ld.lld`, validates paths, and passes `-p:ZeroTarget=psp`):

- **Windows (PowerShell):**
  ```powershell
  .\scripts\build-psp.ps1 -Project .\samples\HelloPsp\HelloPsp.csproj -Bitcode path\to\HelloPsp.bc
  .\scripts\build-psp.ps1 -Project .\samples\HelloPsp\HelloPsp.csproj -Bitcode path\to\HelloPsp.bc -Run
  ```
- **Linux / macOS (Bash):**
  ```bash
  chmod +x ./scripts/build-psp.sh
  ./scripts/build-psp.sh --project ./samples/HelloPsp/HelloPsp.csproj --bitcode path/to/HelloPsp.bc
  ./scripts/build-psp.sh --project ./samples/HelloPsp/HelloPsp.csproj --bitcode path/to/HelloPsp.bc --run
  ```

Or invoke `dotnet build` directly:

```bash
dotnet build -c Release -p:ZeroTarget=psp -p:ZeroPspLlvmBitcode=path/to/MyPspGame.bc
```

The build pipeline automatically extracts generated MIPS32 assembly (`psp_module_info.s`, `psp_stubs.s`), assembles `crt0.s` and stubs with `clang`, links with `ld.lld -T psp.ld --emit-relocs --gc-sections`, converts the ELF to a PSP PRX (`prxgen`), generates `PARAM.SFO` (`mksfo`), and packs `bin/Release/net11.0/psp/EBOOT.PBP` (`pack-pbp`).

### 4. Run in PPSSPP

```bash
dotnet run -c Release -p:ZeroTarget=psp -p:ZeroPspLlvmBitcode=path/to/MyPspGame.bc -p:ZeroPspPpssppPath=PPSSPPHeadless
```

### Common MSBuild Properties (`-p:ZeroTarget=psp`)

| Property | Default | Description |
| :--- | :--- | :--- |
| `ZeroTarget` | *(unset)* | Set to `psp` to activate the PSP cross-compilation & packaging pipeline. |
| `ZeroPspLlvmBitcode` | *(empty)* | Path to LLVM `.bc` emitted by Zero C# / NativeAOT-LLVM. |
| `ZeroPspCompilerRtPath` | *(empty)* | Optional path to a `mipsel` `libcompiler_rt.a` archive. |
| `ZeroPspVfpuLibPath` | *(empty)* | Optional path to a pre-assembled `libvfpu.a` VFPU math library. |
| `ZeroPspEnableVfpu` | `false` | Opt-in flag to assemble `vfpu_math.s` when using a VFPU-capable assembler. |
| `ZeroPspClangPath` | `clang` | Path to LLVM `clang`. |
| `ZeroPspLldPath` | `ld.lld` | Path to LLVM `ld.lld`. |
| `ZeroPspPpssppPath` | `PPSSPPHeadless` | Path to `PPSSPP` or `PPSSPPHeadless` for `dotnet run`. |
| `ZeroPspTitle` | `$(AssemblyName)` | Title written into `PARAM.SFO`. |
| `ZeroPspDiscId` | `UCJS10041` | Disc ID written into `PARAM.SFO`. |
| `ZeroPspIcon0Path` / `ZeroPspPic1Path` | `NULL` | Optional `ICON0.PNG` / `PIC1.PNG` (plus `Icon1`, `Pic0`, `Snd0`, `DataPsar`) packed into `EBOOT.PBP`. |

---

## Building & Testing This Repository

```bash
# Build all 13 projects (SDK libraries, source generator, CLI tools, sample, and tests)
dotnet build -c Release ZeroPsp.slnx

# Run the full unit & integration test suite (62 tests)
dotnet test -c Release --no-build ZeroPsp.slnx

# Pack the unified ZeroPsp.Sdk NuGet package
dotnet pack -c Release --no-build src/ZeroPsp.Build/ZeroPsp.Sdk.csproj
```

### Standalone Packaging CLI (`ZeroPsp.Tools`)

You can also invoke `ZeroPsp.Tools` directly:

```bash
dotnet run -c Release --project src/ZeroPsp.Tools -- prxgen input.elf output.prx
dotnet run -c Release --project src/ZeroPsp.Tools -- mksfo "My Game" PARAM.SFO --disc-id ULUS12345
dotnet run -c Release --project src/ZeroPsp.Tools -- pack-pbp EBOOT.PBP PARAM.SFO NULL NULL NULL NULL NULL output.prx NULL
dotnet run -c Release --project src/ZeroPsp.Tools -- extract-asm obj/Release/net11.0/zeropsp-gen obj/Release/net11.0/zeropsp-asm
```

---

## Documentation

- **[Architecture & Under the Hood](docs/architecture.md)** — Deep dive into the layered architecture, Roslyn source generation of MIPS32 stubs, ELF-to-PRX relocation conversion, GE command lists, memory arenas, and the `PspApp` runtime lifecycle.

---

## Credits & Acknowledgments

- **[SharpProspero](https://github.com/SvenGDK/SharpProspero)** by SvenGDK — Inspiration for the safe, lifecycle-managed `PspApp` (`OnLoad` / `OnFrame` / `OnUnload`) application model.
- **[zero-csharp](https://github.com/OnurGumus/zero-csharp)** by Onur Gumus — The Zero C# / NativeAOT-LLVM compilation and arena-backed memory model that ZeroPsp.Sdk targets.
- **[rust-psp](https://github.com/AndrewAltimit/rust-psp)** — Architectural inspiration for a clean-room, LLVM-based PSP SDK with pure display-list `gu` bindings and zero `psp-gcc` dependency.
- **[pspsdk](https://github.com/pspdev/pspsdk)** (`pspdev`) — Community hardware documentation, NID/syscall conventions, and PSP homebrew ecosystem reference.

---

## License

This project is licensed under the **GNU General Public License v3.0 (GPL-3.0)** — see the [LICENSE](LICENSE) file for details.
