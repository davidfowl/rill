; Assembly listing for method Rill.Samples.ProtocolDriver:Apply(byref,Rill.Reply) (FullOpts)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; FullOpts code
; optimized code
; rbp based frame
; partially interruptible
; No PGO data
; 0 inlinees with PGO data; 9 single block inlinees; 1 inlinees without PGO data

G_M000_IG01:                ;; offset=0x0000
       push     rbp
       push     r15
       push     rbx
       lea      rbp, [rsp+0x10]
       mov      rbx, rdi

G_M000_IG02:                ;; offset=0x000C
       mov      esi, dword ptr [rbp+0x10]
       movzx    r15, byte  ptr [rbp+0x14]
       test     esi, esi
       je       SHORT G_M000_IG06

G_M000_IG03:                ;; offset=0x0018
       mov      rdi, rbx
       call     [Rill.ConnectionContext:Consume(int):this]
       mov      esi, dword ptr [rbp+0x24]
       test     esi, esi
       je       SHORT G_M000_IG04
       mov      rsi, gword ptr [rbp+0x18]
       mov      rdx, qword ptr [rbp+0x20]
       mov      rdi, rbx
       call     [Rill.ConnectionContext:TryWrite(System.ReadOnlyMemory`1[byte]):bool:this]
       test     eax, eax
       je       SHORT G_M000_IG09

G_M000_IG04:                ;; offset=0x003D
       test     r15d, r15d
       jne      SHORT G_M000_IG07
       mov      rdi, rbx

G_M000_IG05:                ;; offset=0x0045
       pop      rbx
       pop      r15
       pop      rbp
       tail.jmp [Rill.Samples.ProtocolDriver:Reset(byref)]

G_M000_IG06:                ;; offset=0x004F
       test     r15d, r15d
       je       SHORT G_M000_IG08
       mov      rax, bword ptr [rbx+0x08]
       xor      ecx, ecx
       mov      qword ptr [rax+0x28], rcx
       mov      qword ptr [rax+0x30], rcx

G_M000_IG07:                ;; offset=0x0062
       mov      rax, bword ptr [rbx+0x08]
       mov      byte  ptr [rax+0x25], 1

G_M000_IG08:                ;; offset=0x006A
       pop      rbx
       pop      r15
       pop      rbp
       ret

G_M000_IG09:                ;; offset=0x006F
       mov      rdi, 0xADDR
       call     CORINFO_HELP_NEWSFAST
       mov      r15, rax
       mov      rdi, r15
       mov      rsi, 0xADDR
       call     [System.InvalidOperationException:.ctor(System.String):this]
       mov      rdi, r15
       call     CORINFO_HELP_THROW
       int3

; Total bytes of code 157
; Assembly listing for method Rill.ConnectionContext:TryWrite(System.ReadOnlyMemory`1[byte]):bool:this (FullOpts)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; FullOpts code
; optimized code
; rbp based frame
; partially interruptible
; No PGO data
; 0 inlinees with PGO data; 4 single block inlinees; 1 inlinees without PGO data

G_M000_IG01:                ;; offset=0x0000
       push     rbp
       push     rbx
       sub      rsp, 24
       lea      rbp, [rsp+0x20]
       mov      gword ptr [rbp-0x18], rsi
       mov      qword ptr [rbp-0x10], rdx

G_M000_IG02:                ;; offset=0x0013
       shr      rdx, 32
       test     edx, edx
       je       SHORT G_M000_IG07
       cmp      edx, dword ptr [rdi+0x18]
       jg       SHORT G_M000_IG07
       mov      rdi, bword ptr [rdi+0x08]
       cmp      byte  ptr [rdi+0x25], 0
       jne      SHORT G_M000_IG05

G_M000_IG03:                ;; offset=0x002A
       cmp      dword ptr [rdi+0x34], 0
       jne      SHORT G_M000_IG05
       cmp      byte  ptr [rdi], dil
       add      rdi, 40
       mov      rsi, gword ptr [rbp-0x18]
       mov      rdx, qword ptr [rbp-0x10]
       call     [Rill.PendingWrite:Set(System.ReadOnlyMemory`1[byte]):this]
       mov      eax, 1

G_M000_IG04:                ;; offset=0x004A
       add      rsp, 24
       pop      rbx
       pop      rbp
       ret

G_M000_IG05:                ;; offset=0x0051
       xor      eax, eax

G_M000_IG06:                ;; offset=0x0053
       add      rsp, 24
       pop      rbx
       pop      rbp
       ret

G_M000_IG07:                ;; offset=0x005A
       mov      rdi, 0xADDR
       call     CORINFO_HELP_NEWSFAST
       mov      rbx, rax
       mov      rdi, rbx
       mov      rsi, 0xADDR
       call     [System.ArgumentOutOfRangeException:.ctor(System.String):this]
       mov      rdi, rbx
       call     CORINFO_HELP_THROW
       int3

; Total bytes of code 136
; Assembly listing for method Rill.PendingWrite:Set(System.ReadOnlyMemory`1[byte]):this (FullOpts)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; FullOpts code
; optimized code
; rbp based frame
; partially interruptible
; No PGO data
; 0 inlinees with PGO data; 7 single block inlinees; 1 inlinees without PGO data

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
       mov      qword ptr [rbp-0x40], rax
       mov      qword ptr [rbp-0x38], rax
       mov      rbx, rdi

G_M000_IG02:                ;; offset=0x0020
       mov      r15, rsi
       mov      r14d, edx
       shr      rdx, 32
       mov      r13d, edx
       lea      r12, bword ptr [rbx+0x08]
       mov      dword ptr [r12], r14d
       mov      dword ptr [rbp-0x2C], r13d
       mov      rsi, r15
       mov      rdi, 0xADDR
       call     CORINFO_HELP_ISINSTANCEOFCLASS
       test     rax, rax
       je       SHORT G_M000_IG04

G_M000_IG03:                ;; offset=0x0050
       mov      rdi, rbx
       mov      rsi, rax
       call     CORINFO_HELP_CHECKED_ASSIGN_REF
       mov      r12d, dword ptr [rbp-0x2C]
       mov      dword ptr [rbx+0x0C], r12d
       jmp      SHORT G_M000_IG05

G_M000_IG04:                ;; offset=0x0065
       xor      edi, edi
       mov      dword ptr [r12], edi
       mov      rdi, r15
       mov      esi, r13d
       shl      rsi, 32
       mov      edx, r14d
       or       rsi, rdx
       lea      rdx, [rbp-0x40]
       call     [System.Runtime.InteropServices.MemoryMarshal:TryGetArray[byte](System.ReadOnlyMemory`1[byte],byref):bool]
       test     eax, eax
       je       SHORT G_M000_IG06
       mov      rsi, gword ptr [rbp-0x40]
       mov      r15d, dword ptr [rbp-0x38]
       mov      r14d, dword ptr [rbp-0x34]
       mov      rdi, rbx
       call     CORINFO_HELP_CHECKED_ASSIGN_REF
       mov      dword ptr [rbx+0x08], r15d
       mov      dword ptr [rbx+0x0C], r14d

G_M000_IG05:                ;; offset=0x00A5
       add      rsp, 24
       pop      rbx
       pop      r12
       pop      r13
       pop      r14
       pop      r15
       pop      rbp
       ret

G_M000_IG06:                ;; offset=0x00B4
       mov      rdi, 0xADDR
       call     CORINFO_HELP_NEWSFAST
       mov      rbx, rax
       mov      rdi, rbx
       mov      rsi, 0xADDR
       mov      rdx, 0xADDR
       call     [System.ArgumentException:.ctor(System.String,System.String):this]
       mov      rdi, rbx
       call     CORINFO_HELP_THROW
       int3

; Total bytes of code 236
