    .set noreorder

    .section .text.startup,"ax",@progbits
    .p2align 2
    .globl _start
    .type _start, @function
    .weak Program_Main
    .weak main
_start:
    addiu $sp, $sp, -24
    sw $ra, 20($sp)

    la $gp, _gp

    la $t0, __bss_start
    la $t1, __bss_end
    sltu $t2, $t0, $t1
    beqz $t2, 2f
    nop
1:
    sw $zero, 0($t0)
    addiu $t0, $t0, 4
    sltu $t2, $t0, $t1
    bnez $t2, 1b
    nop
2:
    la $t9, Program_Main
    beqz $t9, 3f
    nop
    jalr $t9
    nop
    b 4f
    nop
3:
    la $t9, main
    beqz $t9, 4f
    nop
    jalr $t9
    nop
4:
    jal sceKernelExitGame
    nop
5:
    b 5b
    nop

    .section .text.zeropsp_rt,"ax",@progbits
    .p2align 2
    .weak RhpPInvoke
    .weak RhpPInvokeReturn
    .weak RhpReversePInvoke
    .weak RhpReversePInvokeReturn
RhpPInvoke:
RhpPInvokeReturn:
RhpReversePInvoke:
RhpReversePInvokeReturn:
    jr $ra
    nop

    .section .bss.zeropsp_rt,"aw",@nobits
    .p2align 2
    .weak RhpExceptionThrown
RhpExceptionThrown:
    .word 0
