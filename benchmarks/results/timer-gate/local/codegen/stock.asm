; Assembly listing for method Rill.Timers:ScheduleLocked(byref,long,long,int):this (FullOpts)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; FullOpts code
; optimized code
; rbp based frame
; fully interruptible
; No PGO data
; 2 inlinees with PGO data; 0 single block inlinees; 2 inlinees without PGO data

G_M000_IG01:                ;; offset=0x0000
       push     rbp
       push     r15
       push     r14
       push     r13
       push     r12
       push     rbx
       sub      rsp, 40
       lea      rbp, [rsp+0x50]
       mov      rbx, rdi
       mov      r14, rsi
       mov      r12, rdx
       mov      r13, rcx
       mov      r15d, r8d

G_M000_IG02:                ;; offset=0x0022
       mov      rdi, gword ptr [rbx+0x20]
       mov      gword ptr [rbp-0x48], rdi
       xor      eax, eax
       mov      dword ptr [rbp-0x2C], eax

G_M000_IG03:                ;; offset=0x002F
       call     [System.Threading.Monitor:Enter(System.Object)]
       mov      dword ptr [rbp-0x2C], 1
       cmp      byte  ptr [rbx+0x60], 0
       jne      G_M000_IG21

G_M000_IG04:                ;; offset=0x0046
       mov      rax, qword ptr [rbx+0x50]
       mov      qword ptr [rbp-0x38], rax
       mov      ecx, dword ptr [r14]
       test     ecx, ecx
       je       SHORT G_M000_IG07

G_M000_IG05:                ;; offset=0x0055
       mov      rdi, gword ptr [rbx+0x08]
       align    [0 bytes for IG06]

G_M000_IG06:                ;; offset=0x0059
       mov      rdx, rdi
       lea      esi, [rcx-0x01]
       cmp      esi, dword ptr [rdx+0x08]
       jae      G_M000_IG23
       lea      rsi, [rsi+4*rsi]
       lea      rdx, bword ptr [rdx+8*rsi+0x10]
       cmp      dword ptr [rdx+0x1C], r15d
       je       SHORT G_M000_IG07
       mov      ecx, dword ptr [rdx+0x20]
       test     ecx, ecx
       jne      SHORT G_M000_IG06

G_M000_IG07:                ;; offset=0x007E
       test     ecx, ecx
       je       SHORT G_M000_IG09

G_M000_IG08:                ;; offset=0x0082
       lea      r15d, [rcx-0x01]
       mov      eax, r15d
       jmp      SHORT G_M000_IG10

G_M000_IG09:                ;; offset=0x008B
       mov      rdi, rbx
       call     [Rill.Timers:Rent():int:this]
       mov      rdi, gword ptr [rbx+0x08]
       mov      esi, dword ptr [r14]
       cmp      eax, dword ptr [rdi+0x08]
       jae      G_M000_IG23
       mov      ecx, eax
       lea      rcx, [rcx+4*rcx]
       lea      rdi, bword ptr [rdi+8*rcx+0x10]
       vxorps   ymm0, ymm0, ymm0
       vmovdqu  ymmword ptr [rdi], ymm0
       vmovdqu  xmmword ptr [rdi+0x18], xmm0
       mov      qword ptr [rdi+0x10], r12
       mov      dword ptr [rdi+0x18], -1
       mov      dword ptr [rdi+0x1C], r15d
       mov      dword ptr [rdi+0x20], esi
       lea      edi, [rax+0x01]
       mov      dword ptr [r14], edi

G_M000_IG10:                ;; offset=0x00D4
       mov      rdi, gword ptr [rbx+0x08]
       cmp      eax, dword ptr [rdi+0x08]
       jae      G_M000_IG23
       mov      esi, eax
       lea      rsi, [rsi+4*rsi]
       lea      rdi, bword ptr [rdi+8*rsi+0x10]
       mov      r15, qword ptr [rdi]
       mov      qword ptr [rdi], r13
       mov      rsi, qword ptr [rbx+0x48]
       add      rsi, 1
       jo       G_M000_IG24
       mov      qword ptr [rbx+0x48], rsi
       mov      qword ptr [rdi+0x08], rsi
       mov      esi, dword ptr [rdi+0x18]
       mov      rdi, gword ptr [rbx+0x38]
       test     rdi, rdi
       je       SHORT G_M000_IG16

G_M000_IG11:                ;; offset=0x0114
       cmp      esi, -1
       jl       SHORT G_M000_IG12
       test     esi, esi
       jl       SHORT G_M000_IG14
       mov      rdi, rbx
       mov      dword ptr [rbp-0x3C], eax
       mov      esi, eax
       call     [Rill.Timers:Unheap(int):this]
       mov      eax, dword ptr [rbp-0x3C]
       jmp      SHORT G_M000_IG14

G_M000_IG12:                ;; offset=0x0130
       cmp      r13, r15
       jl       SHORT G_M000_IG13
       cmp      byte  ptr [rdi+0x28], 0
       jne      G_M000_IG25

G_M000_IG13:                ;; offset=0x013F
       mov      rsi, gword ptr [rbx+0x08]
       mov      dword ptr [rbp-0x3C], eax
       mov      edx, eax
       cmp      dword ptr [rdi], edi
       call     [Rill.Timers+Wheel:Unlink(Rill.Timers+Entry[],int):this]
       mov      eax, dword ptr [rbp-0x3C]

G_M000_IG14:                ;; offset=0x0153
       mov      rdi, gword ptr [rbx+0x38]
       test     rdi, rdi
       je       SHORT G_M000_IG15
       mov      rsi, gword ptr [rbx+0x08]
       mov      dword ptr [rbp-0x3C], eax
       mov      edx, eax
       cmp      dword ptr [rdi], edi
       call     [Rill.Timers+Wheel:Insert(Rill.Timers+Entry[],int):bool:this]
       test     eax, eax
       mov      eax, dword ptr [rbp-0x3C]
       jne      SHORT G_M000_IG18

G_M000_IG15:                ;; offset=0x0174
       mov      esi, dword ptr [rbx+0x58]
       lea      edi, [rsi+0x01]
       mov      dword ptr [rbx+0x58], edi
       mov      rdi, rbx
       mov      edx, eax
       call     [Rill.Timers:Rebalance(int,int):this]
       jmp      SHORT G_M000_IG18

G_M000_IG16:                ;; offset=0x018A
       test     esi, esi
       jge      SHORT G_M000_IG17
       mov      esi, dword ptr [rbx+0x58]
       lea      edi, [rsi+0x01]
       mov      dword ptr [rbx+0x58], edi

G_M000_IG17:                ;; offset=0x0197
       mov      rdi, rbx
       mov      edx, eax
       call     [Rill.Timers:Rebalance(int,int):this]

G_M000_IG18:                ;; offset=0x01A2
       mov      rdi, rbx
       call     [Rill.Timers:PublishNext():this]
       mov      r15, qword ptr [rbp-0x38]
       cmp      qword ptr [rbx+0x50], r15
       jge      SHORT G_M000_IG25
       mov      rdi, 0xADDR
       mov      rax, 0xADDR
       call     rax
       cmp      dword ptr [rax], 2
       jle      SHORT G_M000_IG22
       mov      rdi, gword ptr [rax+0x08]
       mov      rax, bword ptr [rdi+0x10]
       test     rax, rax
       je       SHORT G_M000_IG22

G_M000_IG19:                ;; offset=0x01DD
       mov      rax, gword ptr [rax+0x10]
       test     rax, rax
       jne      SHORT G_M000_IG20
       call     [System.Threading.Thread:InitializeCurrentThread():System.Threading.Thread]

G_M000_IG20:                ;; offset=0x01EC
       cmp      rax, gword ptr [rbx+0x30]
       je       SHORT G_M000_IG25
       mov      rdi, gword ptr [rbx+0x28]
       test     rdi, rdi
       je       SHORT G_M000_IG25
       mov      rax, qword ptr [rdi]
       mov      rax, qword ptr [rax+0x40]
       call     [rax+0x30]Rill.Poller:Wake():this
       jmp      SHORT G_M000_IG25

G_M000_IG21:                ;; offset=0x0207
       mov      rdi, rbx
       call     [System.ThrowHelper:ThrowObjectDisposedException(System.Object)]
       int3

G_M000_IG22:                ;; offset=0x0211
       mov      edi, 2
       call     [CORINFO_HELP_GETDYNAMIC_GCTHREADSTATIC_BASE_NOCTOR_OPTIMIZED]
       jmp      SHORT G_M000_IG19

G_M000_IG23:                ;; offset=0x021E
       call     CORINFO_HELP_RNGCHKFAIL
       int3

G_M000_IG24:                ;; offset=0x0224
       call     CORINFO_HELP_OVERFLOW
       int3

G_M000_IG25:                ;; offset=0x022A
       mov      rdi, gword ptr [rbp-0x48]
       call     [System.Threading.Monitor:Exit(System.Object)]
       nop

G_M000_IG26:                ;; offset=0x0235
       add      rsp, 40
       pop      rbx
       pop      r12
       pop      r13
       pop      r14
       pop      r15
       pop      rbp
       ret

G_M000_IG27:                ;; offset=0x0244
       push     rax

G_M000_IG28:                ;; offset=0x0245
       cmp      dword ptr [rbp-0x2C], 0
       je       SHORT G_M000_IG29
       mov      rdi, gword ptr [rbp-0x48]
       call     [System.Threading.Monitor:Exit(System.Object)]

G_M000_IG29:                ;; offset=0x0255
       nop

G_M000_IG30:                ;; offset=0x0256
       add      rsp, 8
       ret

; Total bytes of code 603
; Assembly listing for method Rill.Timers:TakeDue(long,byref,byref):System.Action:this (FullOpts)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; FullOpts code
; optimized code
; rbp based frame
; fully interruptible
; No PGO data
; 2 inlinees with PGO data; 2 single block inlinees; 2 inlinees without PGO data

G_M000_IG01:                ;; offset=0x0000
       push     rbp
       push     r15
       push     r14
       push     r13
       push     rbx
       sub      rsp, 32
       lea      rbp, [rsp+0x40]
       xor      eax, eax
       mov      qword ptr [rbp-0x30], rax
       mov      qword ptr [rbp-0x38], rax
       mov      rbx, rdi
       mov      r15, rsi
       mov      r14, rdx
       mov      r13, rcx

G_M000_IG02:                ;; offset=0x0027
       xor      edi, edi
       mov      qword ptr [r14], rdi
       cmp      gword ptr [rbx+0x40], 0
       je       SHORT G_M000_IG07

G_M000_IG03:                ;; offset=0x0033
       mov      rdi, gword ptr [rbx+0x40]
       mov      rax, qword ptr [rdi+0x50]
       mov      rdi, gword ptr [rdi+0x40]
       test     rdi, rdi
       jne      SHORT G_M000_IG04
       jmp      SHORT G_M000_IG05

G_M000_IG04:                ;; offset=0x0046
       mov      rdi, qword ptr [rdi+0x50]
       cmp      rax, rdi
       cmovg    rax, rdi

G_M000_IG05:                ;; offset=0x0051
       mov      rdi, qword ptr [rbx+0x50]
       cmp      rax, rdi
       jne      SHORT G_M000_IG06
       cmp      byte  ptr [rbx+0x61], 0
       sete     cl
       mov      byte  ptr [rbx+0x61], cl

G_M000_IG06:                ;; offset=0x0064
       cmp      rax, rdi
       jl       G_M000_IG15
       jne      SHORT G_M000_IG07
       cmp      byte  ptr [rbx+0x61], 0
       jne      G_M000_IG15

G_M000_IG07:                ;; offset=0x0079
       mov      rdi, gword ptr [rbx+0x20]
       mov      gword ptr [rbp-0x40], rdi
       xor      eax, eax
       mov      dword ptr [rbp-0x24], eax

G_M000_IG08:                ;; offset=0x0086
       call     [System.Threading.Monitor:Enter(System.Object)]
       mov      dword ptr [rbp-0x24], 1
       mov      rdi, qword ptr [rbx+0x50]
       mov      rsi, 0xADDR
       cmp      rdi, rsi
       je       G_M000_IG11
       cmp      rdi, r15
       jg       G_M000_IG11
       cmp      gword ptr [rbx+0x38], 0
       je       SHORT G_M000_IG09
       mov      rdi, rbx
       mov      rsi, r15
       mov      rdx, r13
       call     [Rill.Timers:Advance(long,byref):bool:this]
       test     eax, eax
       je       SHORT G_M000_IG11

G_M000_IG09:                ;; offset=0x00CD
       cmp      dword ptr [rbx+0x58], 0
       je       SHORT G_M000_IG11
       mov      rdi, gword ptr [rbx+0x08]
       mov      rsi, rdi
       mov      rax, gword ptr [rbx+0x18]
       cmp      dword ptr [rax+0x08], 0
       jbe      SHORT G_M000_IG12
       mov      eax, dword ptr [rax+0x10]
       mov      ecx, eax
       mov      edx, dword ptr [rsi+0x08]
       cmp      ecx, edx
       jae      SHORT G_M000_IG12
       lea      rcx, [rcx+4*rcx]
       mov      rsi, qword ptr [rsi+8*rcx+0x10]
       cmp      rsi, r15
       jg       SHORT G_M000_IG11
       mov      rdi, qword ptr [rdi+8*rcx+0x20]
       mov      qword ptr [r14], rdi
       cmp      qword ptr [r14], 0
       jne      SHORT G_M000_IG10
       mov      rdi, gword ptr [rbx+0x10]
       cmp      eax, dword ptr [rdi+0x08]
       jae      SHORT G_M000_IG12
       mov      esi, eax
       mov      r15, gword ptr [rdi+8*rsi+0x10]
       mov      rdi, rbx
       mov      esi, eax
       call     [Rill.Timers:Remove(int):this]
       jmp      SHORT G_M000_IG13

G_M000_IG10:                ;; offset=0x0129
       mov      rdi, rbx
       mov      esi, eax
       call     [Rill.Timers:Unheap(int):this]
       mov      rdi, rbx
       call     [Rill.Timers:PublishNext():this]

G_M000_IG11:                ;; offset=0x013D
       xor      r15, r15
       jmp      SHORT G_M000_IG13

G_M000_IG12:                ;; offset=0x0142
       call     CORINFO_HELP_RNGCHKFAIL
       int3

G_M000_IG13:                ;; offset=0x0148
       mov      rdi, gword ptr [rbp-0x40]
       call     [System.Threading.Monitor:Exit(System.Object)]
       mov      rax, r15

G_M000_IG14:                ;; offset=0x0155
       add      rsp, 32
       pop      rbx
       pop      r13
       pop      r14
       pop      r15
       pop      rbp
       ret

G_M000_IG15:                ;; offset=0x0162
       mov      rdi, gword ptr [rbx+0x40]
       cmp      byte  ptr [rdi], dil
       mov      dword ptr [rbp-0x38], 0xADDR
       lea      rdx, [rbp-0x30]
       lea      rcx, [rbp-0x38]
       mov      rsi, r15
       call     [Rill.Timers:TakeDue(long,byref,byref):System.Action:this]
       nop

G_M000_IG16:                ;; offset=0x0182
       add      rsp, 32
       pop      rbx
       pop      r13
       pop      r14
       pop      r15
       pop      rbp
       ret

G_M000_IG17:                ;; offset=0x018F
       push     rax

G_M000_IG18:                ;; offset=0x0190
       cmp      dword ptr [rbp-0x24], 0
       je       SHORT G_M000_IG19
       mov      rdi, gword ptr [rbp-0x40]
       call     [System.Threading.Monitor:Exit(System.Object)]

G_M000_IG19:                ;; offset=0x01A0
       nop

G_M000_IG20:                ;; offset=0x01A1
       add      rsp, 8
       ret

; Total bytes of code 422
; Assembly listing for method Rill.Timers:CancelBound(byref,int):bool:this (FullOpts)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; FullOpts code
; optimized code
; rbp based frame
; fully interruptible
; No PGO data
; 1 inlinees with PGO data; 0 single block inlinees; 0 inlinees without PGO data

G_M000_IG01:                ;; offset=0x0000
       push     rbp
       push     r15
       push     r14
       push     rbx
       sub      rsp, 24
       lea      rbp, [rsp+0x30]
       mov      r15, rdi
       mov      r14, rsi
       mov      ebx, edx

G_M000_IG02:                ;; offset=0x0017
       mov      rdi, gword ptr [r15+0x20]
       mov      gword ptr [rbp-0x28], rdi
       xor      eax, eax
       mov      dword ptr [rbp-0x1C], eax

G_M000_IG03:                ;; offset=0x0024
       call     [System.Threading.Monitor:Enter(System.Object)]
       mov      dword ptr [rbp-0x1C], 1
       cmp      dword ptr [r14], 0
       je       SHORT G_M000_IG06

G_M000_IG04:                ;; offset=0x0037
       mov      rdi, gword ptr [r15+0x08]
       align    [5 bytes for IG05]

G_M000_IG05:                ;; offset=0x0040
       mov      esi, dword ptr [r14]
       dec      esi
       mov      rax, rdi
       cmp      esi, dword ptr [rax+0x08]
       jae      SHORT G_M000_IG08
       mov      ecx, esi
       lea      rcx, [rcx+4*rcx]
       lea      rax, bword ptr [rax+8*rcx+0x10]
       cmp      dword ptr [rax+0x1C], ebx
       je       SHORT G_M000_IG07
       lea      r14, bword ptr [rax+0x20]
       cmp      dword ptr [r14], 0
       jne      SHORT G_M000_IG05

G_M000_IG06:                ;; offset=0x0067
       xor      ebx, ebx
       jmp      SHORT G_M000_IG09

G_M000_IG07:                ;; offset=0x006B
       mov      edi, dword ptr [rax+0x20]
       mov      dword ptr [r14], edi
       mov      rdi, r15
       call     [Rill.Timers:Remove(int):this]
       mov      ebx, 1
       jmp      SHORT G_M000_IG09

G_M000_IG08:                ;; offset=0x0081
       call     CORINFO_HELP_RNGCHKFAIL
       int3

G_M000_IG09:                ;; offset=0x0087
       mov      rdi, gword ptr [rbp-0x28]
       call     [System.Threading.Monitor:Exit(System.Object)]
       mov      eax, ebx

G_M000_IG10:                ;; offset=0x0093
       add      rsp, 24
       pop      rbx
       pop      r14
       pop      r15
       pop      rbp
       ret

G_M000_IG11:                ;; offset=0x009E
       push     rax

G_M000_IG12:                ;; offset=0x009F
       cmp      dword ptr [rbp-0x1C], 0
       je       SHORT G_M000_IG13
       mov      rdi, gword ptr [rbp-0x28]
       call     [System.Threading.Monitor:Exit(System.Object)]

G_M000_IG13:                ;; offset=0x00AF
       nop

G_M000_IG14:                ;; offset=0x00B0
       add      rsp, 8
       ret

; Total bytes of code 181
