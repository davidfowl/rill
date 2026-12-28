; Assembly listing for method Rill.Samples.ProtocolDriver:Apply(byref,Rill.Reply) (FullOpts)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; FullOpts code
; optimized code
; rbp based frame
; partially interruptible
; No PGO data
; 0 inlinees with PGO data; 16 single block inlinees; 2 inlinees without PGO data

G_M000_IG01:                ;; offset=0x0000
       push     rbp
       push     r15
       push     r14
       push     r13
       push     r12
       push     rbx
       sub      rsp, 24
       lea      rbp, [rsp+0x40]
       xor      eax, eax
       mov      qword ptr [rbp-0x38], rax
       mov      qword ptr [rbp-0x30], rax
       mov      rbx, rdi

G_M000_IG02:                ;; offset=0x0020
       mov      esi, dword ptr [rbp+0x10]
       movzx    r15, byte  ptr [rbp+0x14]
       test     esi, esi
       je       G_M000_IG06

G_M000_IG03:                ;; offset=0x0030
       mov      rdi, rbx
       call     [Rill.ConnectionContext:Consume(int):this]
       mov      edi, dword ptr [rbp+0x24]
       test     edi, edi
       je       SHORT G_M000_IG05
       mov      rdi, gword ptr [rbp+0x18]
       mov      rsi, qword ptr [rbp+0x20]
       lea      rdx, [rbp-0x38]
       call     [System.Runtime.InteropServices.MemoryMarshal:TryGetArray[byte](System.ReadOnlyMemory`1[byte],byref):bool]
       test     eax, eax
       jne      SHORT G_M000_IG04
       mov      rsi, gword ptr [rbp+0x18]
       mov      rdx, qword ptr [rbp+0x20]
       mov      rdi, rbx
       call     [Rill.ConnectionContext:TryWrite(System.ReadOnlyMemory`1[byte]):bool:this]
       test     eax, eax
       jne      SHORT G_M000_IG05
       jmp      G_M000_IG10

G_M000_IG04:                ;; offset=0x0070
       mov      r14, gword ptr [rbp-0x38]
       mov      r13d, dword ptr [rbp-0x30]
       mov      r12d, dword ptr [rbp-0x2C]
       test     r14, r14
       je       SHORT G_M000_IG09
       mov      esi, dword ptr [r14+0x08]
       mov      rdi, rbx
       mov      edx, r13d
       mov      ecx, r12d
       call     [Rill.ConnectionContext:CheckRange(int,int,int):this]
       mov      rax, bword ptr [rbx+0x08]
       add      rax, 40
       mov      bword ptr [rbp-0x40], rax
       mov      rdi, rax
       mov      rsi, r14
       call     CORINFO_HELP_CHECKED_ASSIGN_REF
       mov      r14, bword ptr [rbp-0x40]
       mov      dword ptr [r14+0x08], r13d
       mov      dword ptr [r14+0x0C], r12d

G_M000_IG05:                ;; offset=0x00B7
       test     r15d, r15d
       jne      SHORT G_M000_IG07
       mov      rdi, rbx
       call     [Rill.Samples.ProtocolDriver:Reset(byref)]
       jmp      SHORT G_M000_IG08

G_M000_IG06:                ;; offset=0x00C7
       test     r15d, r15d
       je       SHORT G_M000_IG08
       mov      rax, bword ptr [rbx+0x08]
       xor      ecx, ecx
       mov      qword ptr [rax+0x28], rcx
       mov      qword ptr [rax+0x30], rcx

G_M000_IG07:                ;; offset=0x00DA
       mov      rax, bword ptr [rbx+0x08]
       mov      byte  ptr [rax+0x25], 1

G_M000_IG08:                ;; offset=0x00E2
       add      rsp, 24
       pop      rbx
       pop      r12
       pop      r13
       pop      r14
       pop      r15
       pop      rbp
       ret

G_M000_IG09:                ;; offset=0x00F1
       mov      rdi, 0xADDR
       call     [System.ArgumentNullException:Throw(System.String)]
       int3

G_M000_IG10:                ;; offset=0x0102
       mov      rdi, 0xADDR
       call     CORINFO_HELP_NEWSFAST
       mov      rbx, rax
       mov      rdi, rbx
       mov      rsi, 0xADDR
       call     [System.InvalidOperationException:.ctor(System.String):this]
       mov      rdi, rbx
       call     CORINFO_HELP_THROW
       int3

; Total bytes of code 304
