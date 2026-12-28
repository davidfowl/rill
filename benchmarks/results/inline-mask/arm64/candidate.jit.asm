; Assembly listing for method Rill.Samples.WebSocketFrame:Decode(System.ReadOnlySpan`1[byte],System.Span`1[byte],uint) (FullOpts)
; Emitting BLENDED_CODE for arm64 + SVE on Unix
; FullOpts code
; optimized code
; fp based frame
; fully interruptible
; No PGO data
; 3 inlinees with PGO data; 21 single block inlinees; 6 inlinees without PGO data
G_M000_IG01:                ;; offset=0x0000
            stp     fp, lr, [sp, #-0x10]!
            mov     fp, sp
G_M000_IG02:                ;; offset=0x0008
            cmp     w1, w3
            bgt     G_M000_IG17
            mov     w3, w1
            mov     w5, wzr
            cmp     w3, #16
            blt     G_M000_IG09
G_M000_IG03:                ;; offset=0x0020
            dup     v16.4s, w4
            cmp     w3, #64
            blt     G_M000_IG06
            lsr     w1, w3, #6
            mov     w5, wzr
            align   [0 bytes for IG04]
            align   [0 bytes]
            align   [0 bytes]
            align   [0 bytes]
G_M000_IG04:                ;; offset=0x0034
            ubfiz   x6, x5, #6, #32
            add     x7, x0, x6
            add     x6, x2, x6
            ldrsb   wzr, [x6]
            ldrsb   wzr, [x7]
            ldr     q17, [x7]
            eor     v17.4s, v17.4s, v16.4s
            str     q17, [x6]
            add     x8, x6, #16
            ldr     q17, [x7, #0x10]
            eor     v17.4s, v17.4s, v16.4s
            str     q17, [x8]
            add     x8, x6, #32
            ldr     q17, [x7, #0x20]
            eor     v17.4s, v17.4s, v16.4s
            str     q17, [x8]
            add     x6, x6, #48
            ldr     q17, [x7, #0x30]
            eor     v17.4s, v17.4s, v16.4s
            str     q17, [x6]
            add     w5, w5, #1
            cmp     w5, w1
            blt     G_M000_IG04
G_M000_IG05:                ;; offset=0x0090
            lsl     w1, w1, #6
            cmp     w1, w3
            beq     G_M000_IG13
            cmp     w1, w3
            bhi     G_M000_IG17
            mov     w5, w1
            add     x0, x0, x5
            sub     w3, w3, w1
            mov     w1, w1
            add     x2, x2, x1
            mov     w1, w3
            mov     w5, w1
            mov     w1, w3
            mov     w3, w5
G_M000_IG06:                ;; offset=0x00C8
            lsr     w5, w1, #4
            lsr     w6, w3, #4
            mov     w7, wzr
            cbz     w5, G_M000_IG08
            cmp     w5, w6
            bgt     G_M000_IG14
            mov     x6, xzr
            mov     w7, w5
            align   [0 bytes for IG07]
            align   [0 bytes]
            align   [0 bytes]
            align   [0 bytes]
G_M000_IG07:                ;; offset=0x00E8
            ldr     q17, [x0, x6]
            eor     v17.4s, v17.4s, v16.4s
            str     q17, [x2, x6]
            add     x6, x6, #16
            sub     w7, w7, #1
            cbnz    w7, G_M000_IG07
G_M000_IG08:                ;; offset=0x0100
            lsl     w5, w5, #4
G_M000_IG09:                ;; offset=0x0104
            cmp     w5, w1
            beq     G_M000_IG13
            lsr     w6, w1, #2
            lsr     w7, w3, #2
            lsr     w5, w5, #2
            cmp     w5, w6
            bge     G_M000_IG11
            cmp     w6, w7
            bgt     G_M000_IG15
            align   [0 bytes for IG10]
            align   [0 bytes]
            align   [0 bytes]
            align   [0 bytes]
G_M000_IG10:                ;; offset=0x0128
            mov     w7, w5
            ldr     w8, [x0, x7, LSL #2]
            eor     w8, w8, w4
            str     w8, [x2, x7, LSL #2]
            add     w5, w5, #1
            cmp     w5, w6
            blt     G_M000_IG10
G_M000_IG11:                ;; offset=0x0144
            lsl     w5, w6, #2
            cmp     w5, w1
            bge     G_M000_IG13
            cmp     w1, w3
            bgt     G_M000_IG16
            align   [0 bytes for IG12]
            align   [0 bytes]
            align   [0 bytes]
            align   [0 bytes]
G_M000_IG12:                ;; offset=0x0158
            mov     w3, w5
            ldrb    w6, [x0, x3]
            and     w7, w5, #3
            lsl     w7, w7, #3
            lsr     w7, w4, w7
            eor     w6, w6, w7
            strb    w6, [x2, x3]
            add     w5, w5, #1
            cmp     w5, w1
            blt     G_M000_IG12
G_M000_IG13:                ;; offset=0x0180
            ldp     fp, lr, [sp], #0x10
            ret     lr
G_M000_IG14:                ;; offset=0x0188
            cmp     w7, w6
            bhs     G_M000_IG18
            ubfiz   x8, x7, #4, #32
            ldr     q17, [x0, x8]
            eor     v17.4s, v17.4s, v16.4s
            str     q17, [x2, x8]
            add     w7, w7, #1
            cmp     w7, w5
            blt     G_M000_IG14
            b       G_M000_IG08
G_M000_IG15:                ;; offset=0x01B0
            cmp     w5, w7
            bhs     G_M000_IG18
            ldr     w8, [x0, w5, UXTW #2]
            eor     w8, w8, w4
            str     w8, [x2, w5, UXTW #2]
            add     w5, w5, #1
            cmp     w5, w6
            blt     G_M000_IG15
            b       G_M000_IG11
G_M000_IG16:                ;; offset=0x01D4
            cmp     w5, w3
            bhs     G_M000_IG18
            cmp     w5, w1
            bhs     G_M000_IG18
            ldrb    w6, [x0, w5, UXTW #2]
            and     w7, w5, #3
            lsl     w7, w7, #3
            lsr     w7, w4, w7
            eor     w6, w6, w7
            strb    w6, [x2, w5, UXTW #2]
            add     w5, w5, #1
            cmp     w5, w1
            blt     G_M000_IG16
            b       G_M000_IG13
G_M000_IG17:                ;; offset=0x020C
            movz    x0, #0xE700
            movk    x0, #0x6997 LSL #16
            movk    x0, #0xFF46 LSL #32
            ldr     x0, [x0]
            blr     x0      // code for System.ThrowHelper:ThrowArgumentOutOfRangeException()
            brk     #0
G_M000_IG18:                ;; offset=0x0224
            bl      CORINFO_HELP_RNGCHKFAIL
            brk     #0
; Total bytes of code 556
