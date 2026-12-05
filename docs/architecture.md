# ZeroPsp.Sdk Architecture & Under the Hood

This document explains the architecture of **ZeroPsp.Sdk** and how C# source code becomes a bootable Sony PlayStation Portable (`EBOOT.PBP`) binary without `pspsdk` or `psp-gcc`.

---

## 1. Layered Architecture

ZeroPsp.Sdk separates low-level hardware interop from safe application APIs and host-side build tooling, shipping everything as a single NuGet package (`ZeroPsp.Sdk`):

```
┌──────────────────────────────────────────────────────────────────────┐
│  User Application (100% Safe C#, AllowUnsafeBlocks=false)            │
│  [assembly: PspModule(...)]  +  [PspEntryPoint] class App : PspApp   │
└───────────────────────────────────┬──────────────────────────────────┘
                                    │
        ┌───────────────────────────┼───────────────────────────┐
        ▼                           ▼                           ▼
┌───────────────────┐     ┌───────────────────┐     ┌───────────────────┐
│   ZeroPsp.Core    │     │    ZeroPsp.Gu     │     │   ZeroPsp.Gum     │
│  PspApp lifecycle │     │  GE Command List  │     │  Column-Major 3D  │
│  DebugScreen      │     │  GuContext (safe) │     │  GumMatrixStack   │
│  GamePad, PspFile │     │  TextureSwizzler  │     │  VfpuMath (opt)   │
└─────────┬─────────┘     └─────────┬─────────┘     └─────────┬─────────┘
          └─────────────────────────┼─────────────────────────┘
                                    ▼
┌──────────────────────────────────────────────────────────────────────┐
│  ZeroPsp.Sys (Low-Level C-ABI & Memory Layer)                        │
│  73 SHA-1 Verified NIDs • ABI Structs • PspArena • VramAllocator     │
└───────────────────────────────────┬──────────────────────────────────┘
                                    │
        ┌───────────────────────────┴───────────────────────────┐
        ▼                                                       ▼
┌────────────────────────────────────┐   ┌────────────────────────────────────┐
│  ZeroPsp.Generators (netstandard2) │   │  ZeroPsp.Build + ZeroPsp.Tools     │
│  Roslyn Incremental Generator      │   │  crt0.s • psp.ld • MSBuild targets │
│  [PspModule] -> psp_module_info.s  │   │  extract-asm • clang • ld.lld      │
│  [PspImport] -> psp_stubs.s + P/I  │   │  prxgen • mksfo • pack-pbp         │
│  [PspEntryPoint] -> Program_Main   │   └────────────────────────────────────┘
└────────────────────────────────────┘
```

### Design Invariants
- **Clean-room purity:** Zero dependency on `pspsdk`, `psp-gcc`, or GPL headers. Every binary container, linker script, MIPS32 assembly file, NID binding, and GE command encoder is implemented from scratch.
- **Zero reflection & Native AOT / Zero C# ready:** No reflection-based discovery, `MethodInfo.Invoke`, runtime codegen, or `IL*` trim/AOT warning suppressions.
- **Encapsulated `unsafe`:** All pointer interop lives inside `ZeroPsp.Sys` or `private`/`internal` blocks in `ZeroPsp.Core` and `ZeroPsp.Gu`. Public high-level APIs expose safe `Span<T>`, `ReadOnlySpan<T>`, and lifecycle-managed types so end-user apps compile with `<AllowUnsafeBlocks>false</AllowUnsafeBlocks>`.

---

## 2. Build & Cross-Compilation Pipeline (`-p:ZeroTarget=psp`)

When you build a project with `-p:ZeroTarget=psp`, `ZeroPsp.Build.props` and `ZeroPsp.Build.targets` orchestrate five stages:

```
C# Source (.cs)
   │
   ▼  (1) CoreCompile + ZeroPsp.Generators (Roslyn Incremental Source Generator)
   ├── ZeroPspGeneratedEntryPoint.g.cs   (Main + [UnmanagedCallersOnly("Program_Main")])
   ├── ZeroPspGeneratedModuleInfo.g.cs   (embeds psp_module_info.s text)
   └── ZeroPspGeneratedStubs.g.cs        (embeds psp_stubs.s text + [DllImport("*")] methods)
   │
   ▼  (2) ZeroPspExtractAssembly (ZeroPsp.Tools extract-asm)
   ├── obj/.../zeropsp-asm/psp_module_info.s
   └── obj/.../zeropsp-asm/psp_stubs.s
   │
   ▼  (3) ZeroPspCompileNative (LLVM clang -target mipsel-unknown-none -mabi=32 -mcpu=mips32r2 ...)
   ├── crt0.o               (MIPS32 O32 startup)
   ├── psp_module_info.o    (.rodata.sceModuleInfo + .lib.ent)
   ├── psp_stubs.o          (.sceStub.text + .rodata.sceNid + .lib.stub)
   └── app.o                (from ZeroPspLlvmBitcode .bc, plus optional libvfpu.a / libcompiler_rt.a)
   │
   ▼  (4) ZeroPspLinkElf (ld.lld -T psp.ld --emit-relocs --gc-sections)
   └── MyApp.elf            (32-bit little-endian MIPS ELF with preserved relocations)
   │
   ▼  (5) ZeroPspBuildPbp (ZeroPsp.Tools)
   ├── prxgen   → MyApp.prx (ET_PSP_PRX 0xFFA0 + PT_PRXRELOC / SHT_PRXRELOC)
   ├── mksfo    → PARAM.SFO (Sony PSF metadata table)
   └── pack-pbp → EBOOT.PBP (40-byte PBP header + PARAM.SFO + optional icons/media + DATA.PSP)
```

### Key Compiler Flags
LLVM `clang` is invoked with Allegrex-compatible MIPS32 flags:

```text
-target mipsel-unknown-none -mabi=32 -mcpu=mips32r2 -msingle-float -fno-pic -mno-abicalls -G0
```

- `-msingle-float`: Matches the PSP Allegrex FPU, which supports hardware 32-bit `float` (64-bit `double` uses soft-float helpers from `libcompiler_rt.a`).
- `-fno-pic -mno-abicalls -G0`: Produces compact, GP-independent code compatible with Sony's PRX relocation model.

---

## 3. Roslyn Source Generation (`ZeroPsp.Generators`)

Because C# does not have inline assembly, `PspSdkGenerator` (`IIncrementalGenerator` targeting `netstandard2.0`) bridges managed C# attributes and MIPS32 assembly using value-equatable, location-free incremental pipeline models.

### `[assembly: PspModule(...)]`
- Validates the module name (ASCII, ≤ 27 bytes + NUL terminator) and emits `psp_module_info.s` containing:
  - `.rodata.sceModuleInfo`: The 52-byte `SceModuleInfo` struct (attributes, minor/major version, 28-byte null-padded name, `_gp`, export table bounds `__lib_ent_top`/`__lib_ent_bottom`, stub table bounds `__lib_stub_top`/`__lib_stub_bottom`).
  - `.lib.ent`: The 16-byte default `SceLibraryEntryTable` exporting `module_start` (NID `0xD632ACDB`) and `module_info` (NID `0xF01D73A7`).

### `[PspLibrary(...)]` & `[PspImport(Nid = ...)]`
- Discovers bindings both in the current compilation **and in referenced assemblies** (such as `ZeroPsp.Sys` or third-party PSP libraries).
- Emits `[DllImport("*", EntryPoint = "...")]` C# declarations for partial classes in the current compilation.
- Emits `psp_stubs.s` containing:
  - One `.section .sceStub.text.<lib>.<func>,"ax",@progbits` per NID containing `jr $ra; nop` (the PSP kernel dynamic loader patches these two instructions into `syscall <num>` at load time).
  - Matching `.rodata.sceNid` (32-bit SHA-1 first-4-bytes little-endian NID) and `.lib.stub` (20-byte `SceLibraryStubTable`) entries linked with `.reloc ., R_MIPS_NONE, ...` so `ld.lld --gc-sections` automatically drops every unused syscall stub from the final binary.

### `[PspEntryPoint]`
- Applied to a concrete, public, non-generic `PspApp` subclass with a parameterless constructor.
- Automatically emits `ZeroPspGeneratedEntryPoint.g.cs` with both `Main()` and `[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)], EntryPoint = "Program_Main")] public static void Program_Main()`, which instantiates the app inside a `using` block and calls `Run()`.
- Diagnostics `ZPSP001`–`ZPSP007` catch invalid module/library names, duplicate NIDs or entry points, invalid `[PspImport]` signatures, and invalid/duplicate `[PspEntryPoint]` classes at compile time.

---

## 4. Bootstrap (`crt0.s`) & Linker Script (`psp.ld`)

### `crt0.s`
- Entry point `_start` (exported as `module_start`):
  1. Loads the global pointer (`la $gp, _gp`).
  2. Zeroes `.bss` word-by-word from `__bss_start` to `__bss_end` using unsigned comparison (`sltu` + `bnez`) so empty or unaligned bounds cannot wrap.
  3. Allocates a 24-byte, 8-byte-aligned MIPS O32 caller stack frame (`addiu $sp, $sp, -24`, saving `$ra`) before invoking `Program_Main` (with weak fallback to `main`).
  4. Calls `sceKernelExitGame()` on return.

### `psp.ld`
- Places executable code (`.text`, `.sceStub.text`), PSP metadata (`.lib.ent.*`, `.lib.stub.*`, `.rodata.sceModuleInfo`, `.rodata.sceResident`, `.rodata.sceNid`), `_gp = ALIGN(16) + 0x7FF0`, `.data`/`.sdata`, and `.sbss`/`.bss` (with `__bss_start` and `__bss_end` defined inside the `.bss` output section so `ld.lld` emits section-relative symbols rather than `SHN_ABS`).
- Uses `KEEP(...)` on `.rodata.sceModuleInfo` and `.lib.ent*` so `--gc-sections` never strips module headers, and `/DISCARD/`s `.MIPS.abiflags`, `.reginfo`, `.eh_frame*`, and `.comment` so LLVM metadata cannot shift segment VMAs.

---

## 5. Binary Packaging (`ZeroPsp.Tools`)

### `PrxGenerator` (`prxgen`)
Converts a 32-bit little-endian MIPS ELF (linked with `--emit-relocs`) into a Sony PSP relocatable PRX:
1. Validates ELF32/LSB/`EM_MIPS` headers, program headers, and `.rodata.sceModuleInfo`.
2. Converts `SHT_REL` MIPS relocations (`R_MIPS_32`, `R_MIPS_26`, `R_MIPS_HI16`, `R_MIPS_LO16`, etc.) into PSP Type-1 PRX relocations (`SHT_PRXRELOC = 0x700000A0`), encoding `ofsbase` and `addrbase` `PT_LOAD` segment indices and preserving linker symbols (`_gp`, `__bss_end`) while rejecting strong undefined symbols and `SHT_RELA` on `SHF_ALLOC` sections.
3. Emits a **`PT_PRXRELOC` (`0x700000A0`)** program header covering the contiguous PRX relocation table (required by real PSP `LoadCoreForKernel` firmware, alongside `SHT_PRXRELOC` section headers used by emulators).
4. Updates `e_type` to `ET_PSP_PRX` (`0xFFA0`) and writes `.rodata.sceModuleInfo`'s file offset into `PT_LOAD[0].p_paddr` (ORing `0x80000000u` for kernel-mode modules where `(modattribute & 0x1000) != 0`).

### `SfoWriter` / `SfoReader` (`mksfo`)
Builds and parses Sony's binary `PARAM.SFO` key-value table: 20-byte `\0PSF` header (version `0x00000101`), ordinal-sorted 16-byte index entries (`0x0004` UTF-8 raw, `0x0204` UTF-8 NUL-terminated, `0x0404` `uint32`), NUL-terminated key table, and 4-byte aligned data table.

### `PbpPacker` / `PbpUnpacker` (`pack-pbp`)
Writes and reads the `EBOOT.PBP` container: 40-byte header (`\0PBP`, version `0x00010000`, and 8 little-endian `uint32` offsets for `PARAM.SFO`, `ICON0.PNG`, `ICON1.PMF`, `PIC0.PNG`, `PIC1.PNG`, `SND0.AT3`, `DATA.PSP`, and `DATA.PSAR`) followed by concatenated payloads where omitted optional slots share the offset of the next section.

---

## 6. Memory Model (`PspArena` & `VramAllocator`)

- **`PspArena` (`ZeroPsp.Sys.Memory`):** Deterministic bump allocator backed on PSP by `sceKernelAllocPartitionMemory(PspMemoryPartition.User, ...)` + `sceKernelGetBlockHeadAddr` + `sceKernelFreePartitionMemory` (and constructible over caller-owned buffers for host testing). Aligns the actual native pointer address `(nuint)base + offset` to caller-specified power-of-2 alignments with checked overflow guards and O(1) `Reset()`.
- **`VramAllocator` (`ZeroPsp.Sys.Memory`):** Bump allocator over the PSP's 2 MiB EDRAM (`0x00200000` bytes starting at `sceGeEdramGetAddr()`), returning `VramAllocation` descriptors containing both EDRAM-relative `Offset` (for GE registers) and uncached/absolute `Pointer` (for CPU framebuffer writes). `AllocateFramebuffer` validates PSP's mandatory 64-pixel stride multiple rule.

---

## 7. Graphics Engine (`ZeroPsp.Gu`) & 3D Math (`ZeroPsp.Gum`)

### Pure C# GE Command Builder (`GuContext`)
The PSP GPU (Graphics Engine) executes 32-bit command packets packed as:

```text
packet = ((uint)GeCommand << 24) | (argument & 0x00FFFFFFu)
```

Floating-point GE parameters (`Viewport`, `MatrixData`, etc.) are encoded as the top 24 bits of IEEE-754 single-precision `float` (`BitConverter.SingleToUInt32Bits(value) >> 8`).

- **Display-list lifecycle:** `Start` → state/draw commands → `Finish` (appends `Finish`, `End`, `Nop`, flushes MIPS D-cache, and submits via `sceGeListEnQueue` + `sceGeListSync` / `sceGeDrawSync`). Managed `uint[]` display lists are pinned with `GCHandle` and guaranteed unpinned in `finally`.
- **Safe inline vertex allocation:** `Span<TVertex> Gu.GetMemory<TVertex>(int count)` reserves 4-byte-aligned inline space directly inside the active display list and emits `Base` + `Jump` packets so the GE skips over the vertex payload while executing commands. `Gu.DrawArray(ReadOnlySpan<TVertex>)` stages external spans inline via `GetMemory<T>` so no transient stack/managed pointers ever escape into hardware command buffers.
- **Double-buffered presentation & Scissor:** `SwapBuffers` alternates draw and display VRAM offsets and re-emits `FrameBufPtr`/`FrameBufWidth`. `Enable`/`Disable(GuState.ScissorTest)` manages `Scissor1`/`Scissor2` directly without touching `ClipEnable`.
- **`TextureSwizzler`:** Pure C# 16×8-byte PSP texture swizzle/unswizzle over `ReadOnlySpan<byte>` / `Span<byte>` with overlap and alignment validation.

### `ZeroPsp.Gum` & Optional VFPU
- Pure C# single-precision `PspVector3`, `PspVector4`, `PspMatrix4x4` (column-major matching GE 3×4 and 4×4 matrix upload formats), and 32-deep `GumMatrixStack` (`Perspective`, `Ortho`, `LookAt`, `Translate`, `RotateX/Y/Z`, `Scale`, `UploadTo(GuContext, GuMatrixMode)`).
- Optional `vfpu_math.s` / `libvfpu.a` (`VfpuMath`) for hardware VFPU acceleration when enabled via `ZeroPspVfpuLibPath` or `ZeroPspEnableVfpu=true`.

---

## 8. Safe Application Lifecycle (`PspApp` in `ZeroPsp.Core`)

`PspApp` (modeled after `SharpProspero`'s `ProsperoApp`) hides hardware initialization and teardown behind a deterministic frame loop:

1. **Startup (`Run()`):** Registers PSP Home-button exit callbacks (`PspCallbacks.SetupExitCallbacks`), allocates the user `PspArena` and VRAM framebuffers/depth buffer, initializes `sceDisplaySetMode`, `DebugScreen` (embedded 8×8 ASCII bitmap font `0x20..0x7E`), `GuContext`, and `GamePad` (typed button edge tracking + deadzone-normalized analog stick), then calls `OnLoad()`.
2. **Frame loop:** Reads high-resolution ticks (`sceRtcGetCurrentTick` / `sceRtcGetTickResolution`) to compute `DeltaSeconds` and `TotalSeconds`, polls `GamePad`, begins the GE display list (re-emitting `DrawBuffer` for the active back buffer), invokes `OnFrame(PspFrameContext)`, waits for VBlank, and swaps draw/display buffers until `RequestExit()` or the Home-button exit callback fires.
3. **Teardown (`finally` + `Dispose()`):** Guarantees `OnUnload()` runs even if `OnFrame` throws (without masking the original exception), disposes `GuContext` and `PspArena` via an `Interlocked.Exchange` idempotent guard, and finally shuts down cleanly.
4. **Host testability:** `PspApp` delegates hardware calls through an internal `PspAppBackend`, allowing `ZeroPsp.Core.Tests` to verify the complete `Run()` lifecycle, double-buffering, timing, exception handling, and teardown deterministically on Windows/Linux/macOS without native PSP hardware.
