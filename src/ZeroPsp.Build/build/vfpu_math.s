    .set noreorder

    .section .text.vfpu_mat4_mul,"ax",@progbits
    .p2align 2
    .globl vfpu_mat4_mul
    .type vfpu_mat4_mul, @function
vfpu_mat4_mul:
    lv.q C000, 0($a1)
    lv.q C010, 16($a1)
    lv.q C020, 32($a1)
    lv.q C030, 48($a1)

    lv.q C100, 0($a2)
    lv.q C110, 16($a2)
    lv.q C120, 32($a2)
    lv.q C130, 48($a2)

    vmmul.q M200, M000, M100

    sv.q C200, 0($a0)
    sv.q C210, 16($a0)
    sv.q C220, 32($a0)
    sv.q C230, 48($a0)
    jr $ra
    nop

    .section .text.vfpu_vec3_normalize,"ax",@progbits
    .p2align 2
    .globl vfpu_vec3_normalize
    .type vfpu_vec3_normalize, @function
vfpu_vec3_normalize:
    lv.s S000, 0($a1)
    lv.s S001, 4($a1)
    lv.s S002, 8($a1)

    vdot.t S010, C000, C000
    mfv $t0, S010
    sll $t1, $t0, 1
    beqz $t1, 1f
    nop

    vrsq.s S010, S010
    vscl.t C000, C000, S010

    sv.s S000, 0($a0)
    sv.s S001, 4($a0)
    sv.s S002, 8($a0)
    jr $ra
    nop
1:
    sw $zero, 0($a0)
    sw $zero, 4($a0)
    sw $zero, 8($a0)
    jr $ra
    nop

    .section .text.vfpu_sinf,"ax",@progbits
    .p2align 2
    .globl vfpu_sinf
    .type vfpu_sinf, @function
vfpu_sinf:
    mfc1 $t0, $f12
    mtv $t0, S000
    vcst.s S001, VFPU_2_PI
    vmul.s S000, S000, S001
    vsin.s S000, S000
    mfv $t0, S000
    mtc1 $t0, $f0
    jr $ra
    nop

    .section .text.vfpu_cosf,"ax",@progbits
    .p2align 2
    .globl vfpu_cosf
    .type vfpu_cosf, @function
vfpu_cosf:
    mfc1 $t0, $f12
    mtv $t0, S000
    vcst.s S001, VFPU_2_PI
    vmul.s S000, S000, S001
    vcos.s S000, S000
    mfv $t0, S000
    mtc1 $t0, $f0
    jr $ra
    nop
