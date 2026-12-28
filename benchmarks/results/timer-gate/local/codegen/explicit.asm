; Assembly listing for method Rill.Timers:ScheduleLocked(byref,long,long,int):this (FullOpts)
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
       mov      rax, gword ptr [rbx+0x20]
       mov      rdi, rax
       mov      gword ptr [rbp-0x40], rdi
       cmp      byte  ptr [rdi], dil
       call     [System.Threading.Lock:EnterAndGetCurrentThreadId():int:this]
       mov      esi, eax
       mov      rdi, gword ptr [rbp-0x40]
       mov      gword ptr [rbp-0x48], rdi
       mov      dword ptr [rbp-0x38], esi

G_M000_IG03:                ;; offset=0x0043
       cmp      byte  ptr [rbx+0x60], 0
       jne      G_M000_IG21

G_M000_IG04:                ;; offset=0x004D
       mov      rax, qword ptr [rbx+0x50]
       mov      qword ptr [rbp-0x30], rax
       mov      ecx, dword ptr [r14]
       test     ecx, ecx
       je       SHORT G_M000_IG07

G_M000_IG05:                ;; offset=0x005C
       mov      rdi, gword ptr [rbx+0x08]
       align    [0 bytes for IG06]

G_M000_IG06:                ;; offset=0x0060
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

G_M000_IG07:                ;; offset=0x0085
       test     ecx, ecx
       je       SHORT G_M000_IG09

G_M000_IG08:                ;; offset=0x0089
       lea      r15d, [rcx-0x01]
       mov      eax, r15d
       jmp      SHORT G_M000_IG10

G_M000_IG09:                ;; offset=0x0092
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

G_M000_IG10:                ;; offset=0x00DB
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

G_M000_IG11:                ;; offset=0x011B
       cmp      esi, -1
       jl       SHORT G_M000_IG12
       test     esi, esi
       jl       SHORT G_M000_IG14
       mov      rdi, rbx
       mov      dword ptr [rbp-0x34], eax
       mov      esi, eax
       call     [Rill.Timers:Unheap(int):this]
       mov      eax, dword ptr [rbp-0x34]
       jmp      SHORT G_M000_IG14

G_M000_IG12:                ;; offset=0x0137
       cmp      r13, r15
       jl       SHORT G_M000_IG13
       cmp      byte  ptr [rdi+0x28], 0
       jne      G_M000_IG25

G_M000_IG13:                ;; offset=0x0146
       mov      rsi, gword ptr [rbx+0x08]
       mov      dword ptr [rbp-0x34], eax
       mov      edx, eax
       cmp      dword ptr [rdi], edi
       call     [Rill.Timers+Wheel:Unlink(Rill.Timers+Entry[],int):this]
       mov      eax, dword ptr [rbp-0x34]

G_M000_IG14:                ;; offset=0x015A
       mov      rdi, gword ptr [rbx+0x38]
       test     rdi, rdi
       je       SHORT G_M000_IG15
       mov      rsi, gword ptr [rbx+0x08]
       mov      dword ptr [rbp-0x34], eax
       mov      edx, eax
       cmp      dword ptr [rdi], edi
       call     [Rill.Timers+Wheel:Insert(Rill.Timers+Entry[],int):bool:this]
       test     eax, eax
       mov      eax, dword ptr [rbp-0x34]
       jne      SHORT G_M000_IG18

G_M000_IG15:                ;; offset=0x017B
       mov      esi, dword ptr [rbx+0x58]
       lea      edi, [rsi+0x01]
       mov      dword ptr [rbx+0x58], edi
       mov      rdi, rbx
       mov      edx, eax
       call     [Rill.Timers:Rebalance(int,int):this]
       jmp      SHORT G_M000_IG18

G_M000_IG16:                ;; offset=0x0191
       test     esi, esi
       jge      SHORT G_M000_IG17
       mov      esi, dword ptr [rbx+0x58]
       lea      edi, [rsi+0x01]
       mov      dword ptr [rbx+0x58], edi

G_M000_IG17:                ;; offset=0x019E
       mov      rdi, rbx
       mov      edx, eax
       call     [Rill.Timers:Rebalance(int,int):this]

G_M000_IG18:                ;; offset=0x01A9
       mov      rdi, rbx
       call     [Rill.Timers:PublishNext():this]
       mov      r15, qword ptr [rbp-0x30]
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

G_M000_IG19:                ;; offset=0x01E4
       mov      rax, gword ptr [rax+0x10]
       test     rax, rax
       jne      SHORT G_M000_IG20
       call     [System.Threading.Thread:InitializeCurrentThread():System.Threading.Thread]

G_M000_IG20:                ;; offset=0x01F3
       cmp      rax, gword ptr [rbx+0x30]
       je       SHORT G_M000_IG25
       mov      rdi, gword ptr [rbx+0x28]
       test     rdi, rdi
       je       SHORT G_M000_IG25
       mov      rax, qword ptr [rdi]
       mov      rax, qword ptr [rax+0x40]
       call     [rax+0x30]Rill.Poller:Wake():this
       jmp      SHORT G_M000_IG25

G_M000_IG21:                ;; offset=0x020E
       mov      rdi, rbx
       call     [System.ThrowHelper:ThrowObjectDisposedException(System.Object)]
       int3

G_M000_IG22:                ;; offset=0x0218
       mov      edi, 2
       call     [CORINFO_HELP_GETDYNAMIC_GCTHREADSTATIC_BASE_NOCTOR_OPTIMIZED]
       jmp      SHORT G_M000_IG19

G_M000_IG23:                ;; offset=0x0225
       call     CORINFO_HELP_RNGCHKFAIL
       int3

G_M000_IG24:                ;; offset=0x022B
       call     CORINFO_HELP_OVERFLOW
       int3

G_M000_IG25:                ;; offset=0x0231
       mov      rdi, gword ptr [rbp-0x48]
       mov      esi, dword ptr [rbp-0x38]
       call     [System.Threading.Lock:Exit(int):this]
       nop

G_M000_IG26:                ;; offset=0x023F
       add      rsp, 40
       pop      rbx
       pop      r12
       pop      r13
       pop      r14
       pop      r15
       pop      rbp
       ret

G_M000_IG27:                ;; offset=0x024E
       push     rax

G_M000_IG28:                ;; offset=0x024F
       cmp      gword ptr [rbp-0x48], 0
       je       SHORT G_M000_IG30

G_M000_IG29:                ;; offset=0x0256
       mov      rdi, gword ptr [rbp-0x48]
       mov      esi, dword ptr [rbp-0x38]
       call     [System.Threading.Lock:Exit(int):this]

G_M000_IG30:                ;; offset=0x0263
       nop

G_M000_IG31:                ;; offset=0x0264
       add      rsp, 8
       ret

; Total bytes of code 617
; Assembly listing for method Rill.Timers:TakeDue(long,byref,byref):System.Action:this (FullOpts)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; FullOpts code
; optimized code
; rbp based frame
; fully interruptible
; No PGO data
; 2 inlinees with PGO data; 4 single block inlinees; 2 inlinees without PGO data

G_M000_IG01:                ;; offset=0x0000
       push     rbp
       push     r15
       push     r14
       push     r13
       push     r12
       push     rbx
       sub      rsp, 40
       lea      rbp, [rsp+0x50]
       xor      eax, eax
       mov      qword ptr [rbp-0x30], rax
       mov      qword ptr [rbp-0x38], rax
       mov      rbx, rdi
       mov      r15, rsi
       mov      r14, rdx
       mov      r13, rcx

G_M000_IG02:                ;; offset=0x0029
       xor      edi, edi
       mov      qword ptr [r14], rdi
       cmp      gword ptr [rbx+0x40], 0
       je       SHORT G_M000_IG07

G_M000_IG03:                ;; offset=0x0035
       mov      rdi, gword ptr [rbx+0x40]
       mov      rax, qword ptr [rdi+0x50]
       mov      rdi, gword ptr [rdi+0x40]
       test     rdi, rdi
       jne      SHORT G_M000_IG04
       jmp      SHORT G_M000_IG05

G_M000_IG04:                ;; offset=0x0048
       mov      rdi, qword ptr [rdi+0x50]
       cmp      rax, rdi
       cmovg    rax, rdi

G_M000_IG05:                ;; offset=0x0053
       mov      rdi, qword ptr [rbx+0x50]
       cmp      rax, rdi
       jne      SHORT G_M000_IG06
       cmp      byte  ptr [rbx+0x61], 0
       sete     cl
       mov      byte  ptr [rbx+0x61], cl

G_M000_IG06:                ;; offset=0x0066
       cmp      rax, rdi
       jl       G_M000_IG15
       jne      SHORT G_M000_IG07
       cmp      byte  ptr [rbx+0x61], 0
       jne      G_M000_IG15

G_M000_IG07:                ;; offset=0x007B
       mov      r12, gword ptr [rbx+0x20]
       cmp      byte  ptr [r12], r12b
       mov      rdi, r12
       call     [System.Threading.Lock:EnterAndGetCurrentThreadId():int:this]
       mov      dword ptr [rbp-0x3C], eax
       mov      gword ptr [rbp-0x48], r12
       mov      dword ptr [rbp-0x40], eax

G_M000_IG08:                ;; offset=0x0096
       mov      eax, dword ptr [rbp-0x3C]
       mov      rdx, qword ptr [rbx+0x50]
       mov      rcx, 0xADDR
       cmp      rdx, rcx
       je       G_M000_IG11
       cmp      rdx, r15
       jg       G_M000_IG11
       cmp      gword ptr [rbx+0x38], 0
       je       SHORT G_M000_IG09
       mov      rdi, rbx
       mov      rsi, r15
       mov      rdx, r13
       call     [Rill.Timers:Advance(long,byref):bool:this]
       test     eax, eax
       mov      eax, dword ptr [rbp-0x3C]
       je       G_M000_IG11

G_M000_IG09:                ;; offset=0x00DA
       cmp      dword ptr [rbx+0x58], 0
       je       SHORT G_M000_IG11
       mov      rcx, gword ptr [rbx+0x08]
       mov      rdx, rcx
       mov      r8, gword ptr [rbx+0x18]
       cmp      dword ptr [r8+0x08], 0
       jbe      SHORT G_M000_IG12
       mov      r8d, dword ptr [r8+0x10]
       mov      r9d, r8d
       mov      r10d, dword ptr [rdx+0x08]
       cmp      r9d, r10d
       jae      SHORT G_M000_IG12
       lea      r9, [r9+4*r9]
       mov      rdx, qword ptr [rdx+8*r9+0x10]
       cmp      rdx, r15
       jg       SHORT G_M000_IG11
       mov      rcx, qword ptr [rcx+8*r9+0x20]
       mov      qword ptr [r14], rcx
       cmp      qword ptr [r14], 0
       jne      SHORT G_M000_IG10
       mov      rcx, gword ptr [rbx+0x10]
       cmp      r8d, dword ptr [rcx+0x08]
       jae      SHORT G_M000_IG12
       mov      edx, r8d
       mov      r15, gword ptr [rcx+8*rdx+0x10]
       mov      rdi, rbx
       mov      esi, r8d
       call     [Rill.Timers:Remove(int):this]
       mov      eax, dword ptr [rbp-0x3C]
       jmp      SHORT G_M000_IG13

G_M000_IG10:                ;; offset=0x0141
       mov      rdi, rbx
       mov      esi, r8d
       call     [Rill.Timers:Unheap(int):this]
       mov      rdi, rbx
       call     [Rill.Timers:PublishNext():this]
       mov      eax, dword ptr [rbp-0x3C]

G_M000_IG11:                ;; offset=0x0159
       xor      r15, r15
       jmp      SHORT G_M000_IG13

G_M000_IG12:                ;; offset=0x015E
       call     CORINFO_HELP_RNGCHKFAIL
       int3

G_M000_IG13:                ;; offset=0x0164
       mov      rdi, r12
       mov      esi, eax
       call     [System.Threading.Lock:Exit(int):this]
       mov      rax, r15

G_M000_IG14:                ;; offset=0x0172
       add      rsp, 40
       pop      rbx
       pop      r12
       pop      r13
       pop      r14
       pop      r15
       pop      rbp
       ret

G_M000_IG15:                ;; offset=0x0181
       mov      rdi, gword ptr [rbx+0x40]
       cmp      byte  ptr [rdi], dil
       mov      dword ptr [rbp-0x38], 0xADDR
       lea      rdx, [rbp-0x30]
       lea      rcx, [rbp-0x38]
       mov      rsi, r15
       call     [Rill.Timers:TakeDue(long,byref,byref):System.Action:this]
       nop

G_M000_IG16:                ;; offset=0x01A1
       add      rsp, 40
       pop      rbx
       pop      r12
       pop      r13
       pop      r14
       pop      r15
       pop      rbp
       ret

G_M000_IG17:                ;; offset=0x01B0
       push     rax

G_M000_IG18:                ;; offset=0x01B1
       mov      rdi, gword ptr [rbp-0x48]
       test     rdi, rdi
       je       SHORT G_M000_IG20

G_M000_IG19:                ;; offset=0x01BA
       mov      esi, dword ptr [rbp-0x40]
       call     [System.Threading.Lock:Exit(int):this]

G_M000_IG20:                ;; offset=0x01C3
       nop

G_M000_IG21:                ;; offset=0x01C4
       add      rsp, 8
       ret

; Total bytes of code 457
; Assembly listing for method Rill.Timers:CancelBound(byref,int):bool:this (FullOpts)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; FullOpts code
; optimized code
; rbp based frame
; fully interruptible
; No PGO data
; 1 inlinees with PGO data; 2 single block inlinees; 0 inlinees without PGO data

G_M000_IG01:                ;; offset=0x0000
       push     rbp
       push     r15
       push     r14
       push     r13
       push     rbx
       sub      rsp, 16
       lea      rbp, [rsp+0x30]
       mov      r15, rdi
       mov      r14, rsi
       mov      ebx, edx

G_M000_IG02:                ;; offset=0x0019
       mov      r13, gword ptr [r15+0x20]
       cmp      byte  ptr [r13], r13b
       mov      rdi, r13
       call     [System.Threading.Lock:EnterAndGetCurrentThreadId():int:this]
       mov      esi, eax
       mov      gword ptr [rbp-0x30], r13
       mov      dword ptr [rbp-0x24], esi

G_M000_IG03:                ;; offset=0x0033
       cmp      dword ptr [r14], 0
       je       SHORT G_M000_IG06

G_M000_IG04:                ;; offset=0x0039
       mov      rdi, gword ptr [r15+0x08]
       align    [3 bytes for IG05]

G_M000_IG05:                ;; offset=0x0040
       mov      eax, dword ptr [r14]
       dec      eax
       mov      rcx, rdi
       cmp      eax, dword ptr [rcx+0x08]
       jae      SHORT G_M000_IG08
       mov      edx, eax
       lea      rdx, [rdx+4*rdx]
       lea      rcx, bword ptr [rcx+8*rdx+0x10]
       cmp      dword ptr [rcx+0x1C], ebx
       je       SHORT G_M000_IG07
       lea      r14, bword ptr [rcx+0x20]
       cmp      dword ptr [r14], 0
       jne      SHORT G_M000_IG05

G_M000_IG06:                ;; offset=0x0067
       xor      ebx, ebx
       jmp      SHORT G_M000_IG09

G_M000_IG07:                ;; offset=0x006B
       mov      edi, dword ptr [rcx+0x20]
       mov      dword ptr [r14], edi
       mov      rdi, r15
       mov      esi, eax
       call     [Rill.Timers:Remove(int):this]
       mov      ebx, 1
       jmp      SHORT G_M000_IG09

G_M000_IG08:                ;; offset=0x0083
       call     CORINFO_HELP_RNGCHKFAIL
       int3

G_M000_IG09:                ;; offset=0x0089
       mov      rdi, r13
       mov      esi, dword ptr [rbp-0x24]
       call     [System.Threading.Lock:Exit(int):this]
       mov      eax, ebx

G_M000_IG10:                ;; offset=0x0097
       add      rsp, 16
       pop      rbx
       pop      r13
       pop      r14
       pop      r15
       pop      rbp
       ret

G_M000_IG11:                ;; offset=0x00A4
       push     rax

G_M000_IG12:                ;; offset=0x00A5
       mov      r13, gword ptr [rbp-0x30]
       test     r13, r13
       je       SHORT G_M000_IG14

G_M000_IG13:                ;; offset=0x00AE
       mov      rdi, r13
       mov      esi, dword ptr [rbp-0x24]
       call     [System.Threading.Lock:Exit(int):this]

G_M000_IG14:                ;; offset=0x00BA
       nop

G_M000_IG15:                ;; offset=0x00BB
       add      rsp, 8
       ret

; Total bytes of code 192
