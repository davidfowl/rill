; binder Rill_Rill_Native__recv 316 bytes
ca4e0: stp x29, x30, [sp, #-176]!
ca4e4: stp x19, x20, [sp, #96]
ca4e8: stp x21, x22, [sp, #112]
ca4ec: stp x23, x24, [sp, #128]
ca4f0: stp x25, x26, [sp, #144]
ca4f4: stp x27, x28, [sp, #160]
ca4f8: mov x29, sp
ca4fc: mov x19, x0
ca500: mov x20, x1
ca504: mov x21, x2
ca508: mov w22, w3
ca50c: adrp x0, 245000
ca510: add x0, x0, #0xce8
ca514: sub x0, x0, #0x8
ca518: ldar x0, [x0]
ca51c: cbnz x0, ca5f8
ca520: adrp x0, 220000
ca524: add x0, x0, #0x420
ca528: ldr x23, [x0]
ca52c: cbnz x23, ca544
ca530: adrp x0, 220000
ca534: add x0, x0, #0x420
ca538: bl 12df00 <S_P_CoreLib_Internal_Runtime_CompilerHelpers_InteropHelpers__ResolvePInvokeSlow>
ca53c: mov x24, x0
ca540: b ca548
ca544: mov x24, x23
ca548: mov w0, wzr
ca54c: bl 27228 <SystemNative_SetErrNo>
ca550: mov x0, x19
ca554: stur x0, [x29, #36]
ca558: mov x1, x20
ca55c: stur x1, [x29, #28]
ca560: mov x2, x21
ca564: stur x2, [x29, #20]
ca568: mov w3, w22
ca56c: str w3, [x29, #44]
ca570: add x0, x29, #0x38
ca574: bl 3e634 <RhpPInvoke>
ca578: ldur x0, [x29, #36]
ca57c: ldur x1, [x29, #28]
ca580: ldur x2, [x29, #20]
ca584: ldr w3, [x29, #44]
ca588: blr x24
ca58c: mov w19, w0
ca590: add x0, x29, #0x38
ca594: bl 3e678 <RhpPInvokeReturn>
ca598: mrs x1, tpidr_el0
ca59c: movz x0, #0x0, lsl #16
ca5a0: movk x0, #0x10
ca5a4: nop
ca5a8: nop
ca5ac: add x0, x1, x0
ca5b0: ldr x20, [x0]
ca5b4: cbz x20, ca600
ca5b8: str x20, [x29, #48]
ca5bc: bl 27210 <SystemNative_GetErrNo>
ca5c0: ldr x20, [x29, #48]
ca5c4: str w0, [x20, #128]
ca5c8: adrp x0, 229000
ca5cc: add x0, x0, #0x438
ca5d0: ldr w0, [x0]
ca5d4: cbnz w0, ca614
ca5d8: mov w0, w19
ca5dc: ldp x27, x28, [sp, #160]
ca5e0: ldp x25, x26, [sp, #144]
ca5e4: ldp x23, x24, [sp, #128]
ca5e8: ldp x21, x22, [sp, #112]
ca5ec: ldp x19, x20, [sp, #96]
ca5f0: ldp x29, x30, [sp], #176
ca5f4: ret
ca5f8: bl 26318 <__GetNonGCStaticBase_Rill_Rill_Native>
ca5fc: b ca520
ca600: adrp x1, 12c000
ca604: add x1, x1, #0x780
ca608: blr x1
ca60c: str x0, [x29, #48]
ca610: b ca5bc
ca614: bl 3e58c <RhpGcPoll>
ca618: b ca5d8
; binder Rill_Rill_Native__send 316 bytes
ca620: stp x29, x30, [sp, #-176]!
ca624: stp x19, x20, [sp, #96]
ca628: stp x21, x22, [sp, #112]
ca62c: stp x23, x24, [sp, #128]
ca630: stp x25, x26, [sp, #144]
ca634: stp x27, x28, [sp, #160]
ca638: mov x29, sp
ca63c: mov x19, x0
ca640: mov x20, x1
ca644: mov x21, x2
ca648: mov w22, w3
ca64c: adrp x0, 245000
ca650: add x0, x0, #0xce8
ca654: sub x0, x0, #0x8
ca658: ldar x0, [x0]
ca65c: cbnz x0, ca738
ca660: adrp x0, 220000
ca664: add x0, x0, #0x480
ca668: ldr x23, [x0]
ca66c: cbnz x23, ca684
ca670: adrp x0, 220000
ca674: add x0, x0, #0x480
ca678: bl 12df00 <S_P_CoreLib_Internal_Runtime_CompilerHelpers_InteropHelpers__ResolvePInvokeSlow>
ca67c: mov x24, x0
ca680: b ca688
ca684: mov x24, x23
ca688: mov w0, wzr
ca68c: bl 27228 <SystemNative_SetErrNo>
ca690: mov x0, x19
ca694: stur x0, [x29, #36]
ca698: mov x1, x20
ca69c: stur x1, [x29, #28]
ca6a0: mov x2, x21
ca6a4: stur x2, [x29, #20]
ca6a8: mov w3, w22
ca6ac: str w3, [x29, #44]
ca6b0: add x0, x29, #0x38
ca6b4: bl 3e634 <RhpPInvoke>
ca6b8: ldur x0, [x29, #36]
ca6bc: ldur x1, [x29, #28]
ca6c0: ldur x2, [x29, #20]
ca6c4: ldr w3, [x29, #44]
ca6c8: blr x24
ca6cc: mov w19, w0
ca6d0: add x0, x29, #0x38
ca6d4: bl 3e678 <RhpPInvokeReturn>
ca6d8: mrs x1, tpidr_el0
ca6dc: movz x0, #0x0, lsl #16
ca6e0: movk x0, #0x10
ca6e4: nop
ca6e8: nop
ca6ec: add x0, x1, x0
ca6f0: ldr x20, [x0]
ca6f4: cbz x20, ca740
ca6f8: str x20, [x29, #48]
ca6fc: bl 27210 <SystemNative_GetErrNo>
ca700: ldr x20, [x29, #48]
ca704: str w0, [x20, #128]
ca708: adrp x0, 229000
ca70c: add x0, x0, #0x438
ca710: ldr w0, [x0]
ca714: cbnz w0, ca754
ca718: mov w0, w19
ca71c: ldp x27, x28, [sp, #160]
ca720: ldp x25, x26, [sp, #144]
ca724: ldp x23, x24, [sp, #128]
ca728: ldp x21, x22, [sp, #112]
ca72c: ldp x19, x20, [sp, #96]
ca730: ldp x29, x30, [sp], #176
ca734: ret
ca738: bl 26318 <__GetNonGCStaticBase_Rill_Rill_Native>
ca73c: b ca660
ca740: adrp x1, 12c000
ca744: add x1, x1, #0x780
ca748: blr x1
ca74c: str x0, [x29, #48]
ca750: b ca6fc
ca754: bl 3e58c <RhpGcPoll>
ca758: b ca718
; direct Rill_Rill_Native__recv 276 bytes
cc520: stp x29, x30, [sp, #-176]!
cc524: stp x19, x20, [sp, #96]
cc528: stp x21, x22, [sp, #112]
cc52c: stp x23, x24, [sp, #128]
cc530: stp x25, x26, [sp, #144]
cc534: stp x27, x28, [sp, #160]
cc538: mov x29, sp
cc53c: mov x19, x0
cc540: mov x20, x1
cc544: mov x21, x2
cc548: mov w22, w3
cc54c: adrp x0, 245000
cc550: add x0, x0, #0xc68
cc554: sub x0, x0, #0x8
cc558: ldar x0, [x0]
cc55c: cbnz x0, cc610
cc560: mov w0, wzr
cc564: bl 27268 <SystemNative_SetErrNo>
cc568: mov x0, x19
cc56c: stur x0, [x29, #36]
cc570: mov x1, x20
cc574: stur x1, [x29, #28]
cc578: mov x2, x21
cc57c: stur x2, [x29, #20]
cc580: mov w3, w22
cc584: str w3, [x29, #44]
cc588: add x0, x29, #0x38
cc58c: bl 3e674 <RhpPInvoke>
cc590: ldur x0, [x29, #36]
cc594: ldur x1, [x29, #28]
cc598: ldur x2, [x29, #20]
cc59c: ldr w3, [x29, #44]
cc5a0: bl 7b70 <recv@plt>
cc5a4: mov w19, w0
cc5a8: add x0, x29, #0x38
cc5ac: bl 3e6b8 <RhpPInvokeReturn>
cc5b0: mrs x1, tpidr_el0
cc5b4: movz x0, #0x0, lsl #16
cc5b8: movk x0, #0x10
cc5bc: nop
cc5c0: nop
cc5c4: add x0, x1, x0
cc5c8: ldr x20, [x0]
cc5cc: cbz x20, cc618
cc5d0: str x20, [x29, #48]
cc5d4: bl 27250 <SystemNative_GetErrNo>
cc5d8: ldr x20, [x29, #48]
cc5dc: str w0, [x20, #128]
cc5e0: adrp x0, 229000
cc5e4: add x0, x0, #0x3b8
cc5e8: ldr w0, [x0]
cc5ec: cbnz w0, cc62c
cc5f0: mov w0, w19
cc5f4: ldp x27, x28, [sp, #160]
cc5f8: ldp x25, x26, [sp, #144]
cc5fc: ldp x23, x24, [sp, #128]
cc600: ldp x21, x22, [sp, #112]
cc604: ldp x19, x20, [sp, #96]
cc608: ldp x29, x30, [sp], #176
cc60c: ret
cc610: bl 26358 <__GetNonGCStaticBase_Rill_Rill_Native>
cc614: b cc560
cc618: adrp x1, 12e000
cc61c: add x1, x1, #0x780
cc620: blr x1
cc624: str x0, [x29, #48]
cc628: b cc5d4
cc62c: bl 3e5cc <RhpGcPoll>
cc630: b cc5f0
; direct Rill_Rill_Native__send 276 bytes
cc640: stp x29, x30, [sp, #-176]!
cc644: stp x19, x20, [sp, #96]
cc648: stp x21, x22, [sp, #112]
cc64c: stp x23, x24, [sp, #128]
cc650: stp x25, x26, [sp, #144]
cc654: stp x27, x28, [sp, #160]
cc658: mov x29, sp
cc65c: mov x19, x0
cc660: mov x20, x1
cc664: mov x21, x2
cc668: mov w22, w3
cc66c: adrp x0, 245000
cc670: add x0, x0, #0xc68
cc674: sub x0, x0, #0x8
cc678: ldar x0, [x0]
cc67c: cbnz x0, cc730
cc680: mov w0, wzr
cc684: bl 27268 <SystemNative_SetErrNo>
cc688: mov x0, x19
cc68c: stur x0, [x29, #36]
cc690: mov x1, x20
cc694: stur x1, [x29, #28]
cc698: mov x2, x21
cc69c: stur x2, [x29, #20]
cc6a0: mov w3, w22
cc6a4: str w3, [x29, #44]
cc6a8: add x0, x29, #0x38
cc6ac: bl 3e674 <RhpPInvoke>
cc6b0: ldur x0, [x29, #36]
cc6b4: ldur x1, [x29, #28]
cc6b8: ldur x2, [x29, #20]
cc6bc: ldr w3, [x29, #44]
cc6c0: bl 7670 <send@plt>
cc6c4: mov w19, w0
cc6c8: add x0, x29, #0x38
cc6cc: bl 3e6b8 <RhpPInvokeReturn>
cc6d0: mrs x1, tpidr_el0
cc6d4: movz x0, #0x0, lsl #16
cc6d8: movk x0, #0x10
cc6dc: nop
cc6e0: nop
cc6e4: add x0, x1, x0
cc6e8: ldr x20, [x0]
cc6ec: cbz x20, cc738
cc6f0: str x20, [x29, #48]
cc6f4: bl 27250 <SystemNative_GetErrNo>
cc6f8: ldr x20, [x29, #48]
cc6fc: str w0, [x20, #128]
cc700: adrp x0, 229000
cc704: add x0, x0, #0x3b8
cc708: ldr w0, [x0]
cc70c: cbnz w0, cc74c
cc710: mov w0, w19
cc714: ldp x27, x28, [sp, #160]
cc718: ldp x25, x26, [sp, #144]
cc71c: ldp x23, x24, [sp, #128]
cc720: ldp x21, x22, [sp, #112]
cc724: ldp x19, x20, [sp, #96]
cc728: ldp x29, x30, [sp], #176
cc72c: ret
cc730: bl 26358 <__GetNonGCStaticBase_Rill_Rill_Native>
cc734: b cc680
cc738: adrp x1, 12e000
cc73c: add x1, x1, #0x780
cc740: blr x1
cc744: str x0, [x29, #48]
cc748: b cc6f4
cc74c: bl 3e5cc <RhpGcPoll>
cc750: b cc710
; bridge Rill_Rill_Native__rill_recv 176 bytes
cb580: stp x29, x30, [sp, #-176]!
cb584: stp x19, x20, [sp, #96]
cb588: stp x21, x22, [sp, #112]
cb58c: stp x23, x24, [sp, #128]
cb590: stp x25, x26, [sp, #144]
cb594: stp x27, x28, [sp, #160]
cb598: mov x29, sp
cb59c: mov x19, x0
cb5a0: mov x20, x1
cb5a4: mov x21, x2
cb5a8: mov w22, w3
cb5ac: adrp x0, 245000
cb5b0: add x0, x0, #0xc68
cb5b4: sub x0, x0, #0x8
cb5b8: ldar x0, [x0]
cb5bc: cbnz x0, cb628
cb5c0: mov x0, x19
cb5c4: stur x0, [x29, #44]
cb5c8: mov x1, x20
cb5cc: stur x1, [x29, #36]
cb5d0: mov x2, x21
cb5d4: stur x2, [x29, #28]
cb5d8: mov w3, w22
cb5dc: str w3, [x29, #52]
cb5e0: add x0, x29, #0x38
cb5e4: bl 3e6c4 <RhpPInvoke>
cb5e8: ldur x0, [x29, #44]
cb5ec: ldur x1, [x29, #36]
cb5f0: ldur x2, [x29, #28]
cb5f4: ldr w3, [x29, #52]
cb5f8: bl 26e90 <rill_recv>
cb5fc: mov w19, w0
cb600: add x0, x29, #0x38
cb604: bl 3e708 <RhpPInvokeReturn>
cb608: mov w0, w19
cb60c: ldp x27, x28, [sp, #160]
cb610: ldp x25, x26, [sp, #144]
cb614: ldp x23, x24, [sp, #128]
cb618: ldp x21, x22, [sp, #112]
cb61c: ldp x19, x20, [sp, #96]
cb620: ldp x29, x30, [sp], #176
cb624: ret
cb628: bl 26358 <__GetNonGCStaticBase_Rill_Rill_Native>
cb62c: b cb5c0
; bridge rill_recv 36 bytes
26e90: stp x29, x30, [sp, #-16]!
26e94: mov x29, sp
26e98: bl 7b70 <recv@plt>
26e9c: tbz x0, #63, 26eac
26ea0: bl 7d00 <__errno_location@plt>
26ea4: ldr w0, [x0]
26ea8: neg w0, w0
26eac: ldp x29, x30, [sp], #16
26eb0: ret
; bridge Rill_Rill_Native__rill_send 176 bytes
cb630: stp x29, x30, [sp, #-176]!
cb634: stp x19, x20, [sp, #96]
cb638: stp x21, x22, [sp, #112]
cb63c: stp x23, x24, [sp, #128]
cb640: stp x25, x26, [sp, #144]
cb644: stp x27, x28, [sp, #160]
cb648: mov x29, sp
cb64c: mov x19, x0
cb650: mov x20, x1
cb654: mov x21, x2
cb658: mov w22, w3
cb65c: adrp x0, 245000
cb660: add x0, x0, #0xc68
cb664: sub x0, x0, #0x8
cb668: ldar x0, [x0]
cb66c: cbnz x0, cb6d8
cb670: mov x0, x19
cb674: stur x0, [x29, #44]
cb678: mov x1, x20
cb67c: stur x1, [x29, #36]
cb680: mov x2, x21
cb684: stur x2, [x29, #28]
cb688: mov w3, w22
cb68c: str w3, [x29, #52]
cb690: add x0, x29, #0x38
cb694: bl 3e6c4 <RhpPInvoke>
cb698: ldur x0, [x29, #44]
cb69c: ldur x1, [x29, #36]
cb6a0: ldur x2, [x29, #28]
cb6a4: ldr w3, [x29, #52]
cb6a8: bl 26eb4 <rill_send>
cb6ac: mov w19, w0
cb6b0: add x0, x29, #0x38
cb6b4: bl 3e708 <RhpPInvokeReturn>
cb6b8: mov w0, w19
cb6bc: ldp x27, x28, [sp, #160]
cb6c0: ldp x25, x26, [sp, #144]
cb6c4: ldp x23, x24, [sp, #128]
cb6c8: ldp x21, x22, [sp, #112]
cb6cc: ldp x19, x20, [sp, #96]
cb6d0: ldp x29, x30, [sp], #176
cb6d4: ret
cb6d8: bl 26358 <__GetNonGCStaticBase_Rill_Rill_Native>
cb6dc: b cb670
; bridge rill_send 36 bytes
26eb4: stp x29, x30, [sp, #-16]!
26eb8: mov x29, sp
26ebc: bl 7670 <send@plt>
26ec0: tbz x0, #63, 26ed0
26ec4: bl 7d00 <__errno_location@plt>
26ec8: ldr w0, [x0]
26ecc: neg w0, w0
26ed0: ldp x29, x30, [sp], #16
26ed4: ret
