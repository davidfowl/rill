; Assembly listing for method Rill.InputReplay:Visit(byref,int,byte):int (FullOpts)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; FullOpts code
; optimized code
; rbp based frame
; partially interruptible
; No PGO data
; 4 inlinees with PGO data; 3 single block inlinees; 3 inlinees without PGO data

G_M000_IG01:
       push     rbp
       push     r15
       push     r14
       push     r13
       push     r12
       push     rbx
       push     rax
       lea      rbp, [rsp+0x30]
       mov      rbx, rdi
       mov      r14d, esi
       mov      r15d, edx

G_M000_IG02:
       mov      r13, gword ptr [rbx]
       test     r13, r13
       jne      SHORT G_M000_IG05

G_M000_IG03:
       mov      rdi, 0xD1FFAB1E
       mov      r13, gword ptr [rdi]
       test     r13, r13
       jne      SHORT G_M000_IG04
       mov      edi, 512
       call     [Rill.Connection:RentInput(int):byte[]]
       mov      r13, rax

G_M000_IG04:
       mov      rdi, rbx
       mov      rsi, r13
       call     CORINFO_HELP_CHECKED_ASSIGN_REF
       xor      rdi, rdi
       mov      rsi, 0xD1FFAB1E
       mov      gword ptr [rsi], rdi

G_M000_IG05:
       mov      edx, dword ptr [r13+0x08]
       mov      edi, 512
       cmp      edx, 512
       cmovg    edx, edi
       mov      r12d, dword ptr [rbx+0x18]
       cmp      r12d, edx
       jne      SHORT G_M000_IG07

G_M000_IG06:
       mov      rdi, rbx
       mov      rsi, r13
       mov      ecx, 512
       call     [Rill.Connection:MakeRoom(byte[],int,int):System.Span`1[byte]:this]
       jmp      SHORT G_M000_IG08

G_M000_IG07:
       mov      eax, r12d
       sub      edx, r12d
       mov      edi, eax
       mov      ecx, edx
       add      rdi, rcx
       mov      ecx, dword ptr [r13+0x08]
       cmp      rdi, rcx
       ja       G_M000_IG21
       mov      edi, eax
       lea      rax, bword ptr [r13+rdi+0x10]

G_M000_IG08:
       cmp      edx, 512
       jne      G_M000_IG22
       mov      rdi, 0xD1FFAB1E
       cmp      gword ptr [rdi], 0
       jne      G_M000_IG22
       mov      edi, 505
       xor      ecx, ecx
       cmp      r14d, 2
       cmovne   edi, ecx
       mov      ecx, edi
       mov      byte  ptr [rax+rcx], r15b
       test     r14d, r14d
       je       G_M000_IG14

G_M000_IG09:
       mov      dword ptr [rbx+0x14], edi
       add      edi, 7
       mov      dword ptr [rbx+0x18], edi
       mov      r14, gword ptr [rbx]
       test     r14, r14
       jne      SHORT G_M000_IG11
       mov      rdi, 0xD1FFAB1E
       mov      r14, gword ptr [rdi]
       test     r14, r14
       jne      SHORT G_M000_IG10
       mov      edi, 512
       call     [Rill.Connection:RentInput(int):byte[]]
       mov      r14, rax

G_M000_IG10:
       mov      rdi, rbx
       mov      rsi, r14
       call     CORINFO_HELP_CHECKED_ASSIGN_REF
       xor      rdi, rdi
       mov      rsi, 0xD1FFAB1E
       mov      gword ptr [rsi], rdi

G_M000_IG11:
       mov      r13d, dword ptr [r14+0x08]
       mov      edx, r13d
       mov      edi, 512
       cmp      edx, 512
       cmovg    edx, edi
       mov      r12d, dword ptr [rbx+0x18]
       cmp      r12d, edx
       jne      SHORT G_M000_IG12
       mov      rdi, rbx
       mov      rsi, r14
       mov      ecx, 512
       call     [Rill.Connection:MakeRoom(byte[],int,int):System.Span`1[byte]:this]
       jmp      SHORT G_M000_IG13

G_M000_IG12:
       mov      eax, r12d
       sub      edx, r12d
       mov      edi, eax
       mov      ecx, edx
       add      rdi, rcx
       mov      ecx, r13d
       cmp      rdi, rcx
       ja       G_M000_IG21
       mov      edi, eax
       lea      rax, bword ptr [r14+rdi+0x10]

G_M000_IG13:
       cmp      edx, 505
       jne      G_M000_IG23
       mov      byte  ptr [rax+0x0E], r15b
       jmp      SHORT G_M000_IG15

G_M000_IG14:
       mov      byte  ptr [rax+0x15], r15b

G_M000_IG15:
       mov      dword ptr [rbx+0x18], 22
       mov      dword ptr [rbx+0x14], 22
       mov      rsi, gword ptr [rbx]
       mov      rdi, rsi
       mov      eax, dword ptr [rdi+0x08]
       test     eax, eax
       je       G_M000_IG24
       movzx    r15, byte  ptr [rdi+0x10]
       mov      rdi, rsi
       cmp      eax, 21
       jbe      G_M000_IG24
       movzx    r14, byte  ptr [rdi+0x25]
       add      r15d, r14d
       mov      rdi, 0xD1FFAB1E
       call     CORINFO_HELP_ASSIGN_REF
       xor      rsi, rsi
       mov      gword ptr [rbx], rsi
       cmp      gword ptr [rbx], 0
       je       SHORT G_M000_IG17

G_M000_IG16:
       mov      rsi, gword ptr [rbx]
       mov      rdi, 0xD1FFAB1E
       mov      rdi, gword ptr [rdi]
       xor      edx, edx
       call     [System.Buffers.SharedArrayPool`1[byte]:Return(byte[],bool):this]

G_M000_IG17:
       xor      rax, rax
       mov      gword ptr [rbx], rax

G_M000_IG18:
       mov      dword ptr [rbx+0x18], eax

G_M000_IG19:
       mov      dword ptr [rbx+0x14], eax
       mov      eax, r15d

G_M000_IG20:
       add      rsp, 8
       pop      rbx
       pop      r12
       pop      r13
       pop      r14
       pop      r15
       pop      rbp
       ret

G_M000_IG21:
       call     [System.ThrowHelper:ThrowArgumentOutOfRangeException()]
       int3

G_M000_IG22:
       mov      rdi, 0xD1FFAB1E
       call     CORINFO_HELP_NEWSFAST
       mov      rbx, rax
       mov      rdi, rbx
       call     [System.InvalidOperationException:.ctor():this]
       mov      rdi, rbx
       call     CORINFO_HELP_THROW
       int3

G_M000_IG23:
       mov      rdi, 0xD1FFAB1E
       call     CORINFO_HELP_NEWSFAST
       mov      r15, rax
       mov      rdi, r15
       call     [System.InvalidOperationException:.ctor():this]
       mov      rdi, r15
       call     CORINFO_HELP_THROW
       int3

G_M000_IG24:
       call     CORINFO_HELP_RNGCHKFAIL
       int3

; Total bytes of code 629
