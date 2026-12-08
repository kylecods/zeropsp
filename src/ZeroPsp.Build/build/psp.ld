ENTRY(_start)

PHDRS
{
    text PT_LOAD FLAGS(7);
}

SECTIONS
{
    . = 0x00000000;

    .text :
    {
        *(.text.startup .text.startup.*)
        *(.text .text.* .gnu.linkonce.t.*)
    } :text

    .sceStub.text :
    {
        *(.sceStub.text .sceStub.text.*)
    }

    .lib.ent.top :
    {
        KEEP(*(.lib.ent.top))
    }

    .lib.ent :
    {
        __lib_ent_top = .;
        KEEP(*(.lib.ent .lib.ent.*))
        __lib_ent_bottom = .;
    }

    .lib.ent.btm :
    {
        KEEP(*(.lib.ent.btm))
    }

    .lib.stub.top :
    {
        KEEP(*(.lib.stub.top))
    }

    .lib.stub :
    {
        __lib_stub_top = .;
        *(.lib.stub .lib.stub.*)
        __lib_stub_bottom = .;
    }

    .lib.stub.btm :
    {
        KEEP(*(.lib.stub.btm))
    }

    .rodata.sceModuleInfo :
    {
        KEEP(*(.rodata.sceModuleInfo))
    }

    .rodata.sceResident :
    {
        *(.rodata.sceResident .rodata.sceResident.*)
    }

    .rodata.sceNid :
    {
        *(.rodata.sceNid .rodata.sceNid.*)
    }

    .rodata :
    {
        *(.rodata .rodata.* .gnu.linkonce.r.*)
    }

    . = ALIGN(16);
    _gp = . + 0x7FF0;

    .data :
    {
        *(.data .data.* .gnu.linkonce.d.*)
    }

    .sdata :
    {
        *(.sdata .sdata.* .gnu.linkonce.s.*)
    }

    /* Linker-synthesised MIPS GOT header. It must be placed explicitly ahead of .bss:
       as an orphan it lands after .bss, which forces the whole zero-initialised .bss
       (including the runtime heap) to be written into the ELF/PRX/EBOOT as file data. */
    .got :
    {
        *(.got .got.*)
    }

    .bss :
    {
        . = ALIGN(4);
        __bss_start = .;
        *(.sbss .sbss.* .gnu.linkonce.sb.* .scommon)
        *(.bss .bss.* .gnu.linkonce.b.* COMMON)
        . = ALIGN(4);
        __bss_end = .;
    }

    /DISCARD/ :
    {
        *(.MIPS.abiflags)
        *(.reginfo)
        *(.eh_frame*)
        *(.comment)
        *(.note.GNU-stack)
        *(.gnu_debuglink)
        *(.pdr)
    }
}
