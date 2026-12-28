; Assembly listing for method Rill.InputReplay:Visit(byref,int,byte):int (FullOpts)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; FullOpts code
; optimized code
; rbp based frame
; partially interruptible
; No PGO data
; 0 inlinees with PGO data; 1 single block inlinees; 1 inlinees without PGO data

G_M000_IG01:
       push     rbp
       push     r15
       push     r14
       push     r13
       push     rbx
       lea      rbp, [rsp+0x20]
       mov      rbx, rdi
       mov      r14d, esi
       mov      r15d, edx

G_M000_IG02:
       mov      rdi, rbx
       mov      esi, 512
       mov      r13, 0xD1FFAB1E
       mov      rdx, r13
       call     [Rill.Connection:Tail(int,byref):System.Span`1[byte]:this]
       cmp      edx, 512
       jne      G_M000_IG11
       cmp      gword ptr [r13], 0
       jne      G_M000_IG11
       mov      edi, 505
       xor      esi, esi
       cmp      r14d, 2
       cmovne   edi, esi
       mov      esi, edi
       mov      byte  ptr [rax+rsi], r15b
       test     r14d, r14d
       je       SHORT G_M000_IG04

G_M000_IG03:
       mov      dword ptr [rbx+0x14], edi
       add      edi, 7
       mov      dword ptr [rbx+0x18], edi
       mov      rdi, rbx
       mov      esi, 512
       mov      rdx, r13
       call     [Rill.Connection:Tail(int,byref):System.Span`1[byte]:this]
       cmp      edx, 505
       jne      G_M000_IG12
       mov      byte  ptr [rax+0x0E], r15b
       jmp      SHORT G_M000_IG05

G_M000_IG04:
       mov      byte  ptr [rax+0x15], r15b

G_M000_IG05:
       mov      dword ptr [rbx+0x18], 22
       mov      dword ptr [rbx+0x14], 22
       mov      rsi, gword ptr [rbx]
       mov      rdi, rsi
       mov      eax, dword ptr [rdi+0x08]
       test     eax, eax
       je       G_M000_IG13
       movzx    r15, byte  ptr [rdi+0x10]
       mov      rdi, rsi
       cmp      eax, 21
       jbe      G_M000_IG13
       movzx    r14, byte  ptr [rdi+0x25]
       add      r15d, r14d
       mov      rdi, r13
       call     CORINFO_HELP_ASSIGN_REF
       xor      rsi, rsi
       mov      gword ptr [rbx], rsi
       cmp      gword ptr [rbx], 0
       je       SHORT G_M000_IG07

G_M000_IG06:
       mov      rsi, gword ptr [rbx]
       mov      rdi, 0xD1FFAB1E
       mov      rdi, gword ptr [rdi]
       xor      edx, edx
       call     [System.Buffers.SharedArrayPool`1[byte]:Return(byte[],bool):this]

G_M000_IG07:
       xor      rax, rax
       mov      gword ptr [rbx], rax

G_M000_IG08:
       mov      dword ptr [rbx+0x18], eax

G_M000_IG09:
       mov      dword ptr [rbx+0x14], eax
       mov      eax, r15d

G_M000_IG10:
       pop      rbx
       pop      r13
       pop      r14
       pop      r15
       pop      rbp
       ret

G_M000_IG11:
       mov      rdi, 0xD1FFAB1E
       call     CORINFO_HELP_NEWSFAST
       mov      rbx, rax
       mov      rdi, rbx
       call     [System.InvalidOperationException:.ctor():this]
       mov      rdi, rbx
       call     CORINFO_HELP_THROW
       int3

G_M000_IG12:
       mov      rdi, 0xD1FFAB1E
       call     CORINFO_HELP_NEWSFAST
       mov      r15, rax
       mov      rdi, r15
       call     [System.InvalidOperationException:.ctor():this]
       mov      rdi, r15
       call     CORINFO_HELP_THROW
       int3

G_M000_IG13:
       call     CORINFO_HELP_RNGCHKFAIL
       int3

; Total bytes of code 345
