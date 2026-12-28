; Assembly listing for method Rill.Samples.ProtocolDriver:Apply(byref,Rill.Reply) (Tier0)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; Tier0 code
; rbp based frame
; partially interruptible
; compiling with minopt

G_M000_IG01:                ;; offset=0x0000
       push     rbp
       sub      rsp, 112
       lea      rbp, [rsp+0x70]
       vxorps   xmm8, xmm8, xmm8
       vmovdqu32 zmmword ptr [rbp-0x60], zmm8
       vmovdqa  xmmword ptr [rbp-0x20], xmm8
       xor      eax, eax
       mov      qword ptr [rbp-0x10], rax
       mov      bword ptr [rbp-0x08], rdi

G_M000_IG02:                ;; offset=0x0028
       lea      rdi, [rbp+0x10]
       call     [Rill.Reply:get_Consumed():int:this]
       test     eax, eax
       jne      SHORT G_M000_IG05
       lea      rdi, [rbp+0x10]
       call     [Rill.Reply:get_Close():bool:this]
       test     eax, eax
       je       SHORT G_M000_IG03
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.ConnectionContext:Abort():this]

G_M000_IG03:                ;; offset=0x004E
       nop

G_M000_IG04:                ;; offset=0x004F
       add      rsp, 112
       pop      rbp
       ret

G_M000_IG05:                ;; offset=0x0055
       lea      rdi, [rbp+0x10]
       call     [Rill.Reply:get_Consumed():int:this]
       mov      dword ptr [rbp-0x68], eax
       mov      esi, dword ptr [rbp-0x68]
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.ConnectionContext:Consume(int):this]
       lea      rdi, [rbp+0x10]
       call     [Rill.Reply:get_Output():System.ReadOnlyMemory`1[byte]:this]
       mov      gword ptr [rbp-0x38], rax
       mov      qword ptr [rbp-0x30], rdx

G_M000_IG06:                ;; offset=0x0081
       vmovdqu  xmm0, xmmword ptr [rbp-0x38]
       vmovdqu  xmmword ptr [rbp-0x18], xmm0

G_M000_IG07:                ;; offset=0x008B
       lea      rdi, [rbp-0x18]
       call     [System.ReadOnlyMemory`1[byte]:get_IsEmpty():bool:this]
       test     eax, eax
       jne      G_M000_IG09
       lea      rdi, [rbp+0x10]
       call     [Rill.Reply:get_Output():System.ReadOnlyMemory`1[byte]:this]
       mov      gword ptr [rbp-0x48], rax
       mov      qword ptr [rbp-0x40], rdx
       lea      rdx, [rbp-0x28]
       mov      rdi, gword ptr [rbp-0x48]
       mov      rsi, qword ptr [rbp-0x40]
       call     [System.Runtime.InteropServices.MemoryMarshal:TryGetArray[byte](System.ReadOnlyMemory`1[byte],byref):bool]
       test     eax, eax
       je       SHORT G_M000_IG08
       lea      rdi, [rbp-0x28]
       call     [System.ArraySegment`1[byte]:get_Array():byte[]:this]
       mov      gword ptr [rbp-0x60], rax
       lea      rdi, [rbp-0x28]
       call     [System.ArraySegment`1[byte]:get_Offset():int:this]
       mov      dword ptr [rbp-0x64], eax
       lea      rdi, [rbp-0x28]
       call     [System.ArraySegment`1[byte]:get_Count():int:this]
       mov      dword ptr [rbp-0x6C], eax
       mov      ecx, dword ptr [rbp-0x6C]
       mov      rsi, gword ptr [rbp-0x60]
       mov      edx, dword ptr [rbp-0x64]
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.ConnectionContext:Write(byte[],int,int):this]
       jmp      SHORT G_M000_IG09

G_M000_IG08:                ;; offset=0x0103
       lea      rdi, [rbp+0x10]
       call     [Rill.Reply:get_Output():System.ReadOnlyMemory`1[byte]:this]
       mov      gword ptr [rbp-0x58], rax
       mov      qword ptr [rbp-0x50], rdx
       mov      rsi, gword ptr [rbp-0x58]
       mov      rdx, qword ptr [rbp-0x50]
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.ConnectionContext:Write(System.ReadOnlyMemory`1[byte]):this]

G_M000_IG09:                ;; offset=0x0127
       lea      rdi, [rbp+0x10]
       call     [Rill.Reply:get_Close():bool:this]
       test     eax, eax
       je       SHORT G_M000_IG11
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.ConnectionContext:Close():this]
       nop

G_M000_IG10:                ;; offset=0x0140
       add      rsp, 112
       pop      rbp
       ret

G_M000_IG11:                ;; offset=0x0146
       movzx    rax, byte  ptr [(reloc 0xADDR)]
       test     eax, eax
       je       SHORT G_M000_IG12
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.Samples.ProtocolDriver:Reset(byref)]

G_M000_IG12:                ;; offset=0x015B
       nop

G_M000_IG13:                ;; offset=0x015C
       add      rsp, 112
       pop      rbp
       ret

; Total bytes of code 354
; Assembly listing for method Rill.PendingWrite:Set(byte[],int,int):this (Tier0)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; Tier0 code
; rbp based frame
; partially interruptible
; compiling with minopt

G_M000_IG01:                ;; offset=0x0000
       push     rbp
       sub      rsp, 32
       lea      rbp, [rsp+0x20]
       mov      bword ptr [rbp-0x08], rdi
       mov      gword ptr [rbp-0x10], rsi
       mov      dword ptr [rbp-0x14], edx
       mov      dword ptr [rbp-0x18], ecx

G_M000_IG02:                ;; offset=0x0018
       mov      rdi, bword ptr [rbp-0x08]
       mov      rsi, gword ptr [rbp-0x10]
       call     CORINFO_HELP_CHECKED_ASSIGN_REF
       mov      rax, bword ptr [rbp-0x08]
       mov      ecx, dword ptr [rbp-0x14]
       mov      dword ptr [rax+0x08], ecx
       mov      rdi, bword ptr [rbp-0x08]
       mov      esi, dword ptr [rbp-0x18]
       call     [Rill.PendingWrite:set_Length(int):this]
       nop

G_M000_IG03:                ;; offset=0x003D
       add      rsp, 32
       pop      rbp
       ret

; Total bytes of code 67
; Assembly listing for method Rill.Samples.ProtocolDriver:Apply(byref,Rill.Reply) (Instrumented Tier0)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; Instrumented Tier0 code
; rbp based frame
; partially interruptible
; compiling with minopt

G_M000_IG01:                ;; offset=0x0000
       push     rbp
       sub      rsp, 112
       lea      rbp, [rsp+0x70]
       vxorps   xmm8, xmm8, xmm8
       vmovdqu32 zmmword ptr [rbp-0x60], zmm8
       vmovdqa  xmmword ptr [rbp-0x20], xmm8
       xor      eax, eax
       mov      qword ptr [rbp-0x10], rax
       mov      bword ptr [rbp-0x08], rdi

G_M000_IG02:                ;; offset=0x0028
       lea      rdi, [rbp+0x10]
       call     [Rill.Reply:get_Consumed():int:this]
       test     eax, eax
       jne      SHORT G_M000_IG05
       lea      rdi, [rbp+0x10]
       call     [Rill.Reply:get_Close():bool:this]
       test     eax, eax
       je       SHORT G_M000_IG03
       mov      rdi, 0xADDR
       call     CORINFO_HELP_COUNTPROFILE32
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.ConnectionContext:Abort():this]

G_M000_IG03:                ;; offset=0x005D
       mov      rdi, 0xADDR
       call     CORINFO_HELP_COUNTPROFILE32
       nop

G_M000_IG04:                ;; offset=0x006D
       add      rsp, 112
       pop      rbp
       ret

G_M000_IG05:                ;; offset=0x0073
       lea      rdi, [rbp+0x10]
       call     [Rill.Reply:get_Consumed():int:this]
       mov      dword ptr [rbp-0x68], eax
       mov      esi, dword ptr [rbp-0x68]
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.ConnectionContext:Consume(int):this]
       lea      rdi, [rbp+0x10]
       call     [Rill.Reply:get_Output():System.ReadOnlyMemory`1[byte]:this]
       mov      gword ptr [rbp-0x38], rax
       mov      qword ptr [rbp-0x30], rdx

G_M000_IG06:                ;; offset=0x009F
       vmovdqu  xmm0, xmmword ptr [rbp-0x38]
       vmovdqu  xmmword ptr [rbp-0x18], xmm0

G_M000_IG07:                ;; offset=0x00A9
       lea      rdi, [rbp-0x18]
       call     [System.ReadOnlyMemory`1[byte]:get_IsEmpty():bool:this]
       test     eax, eax
       jne      G_M000_IG09
       lea      rdi, [rbp+0x10]
       call     [Rill.Reply:get_Output():System.ReadOnlyMemory`1[byte]:this]
       mov      gword ptr [rbp-0x48], rax
       mov      qword ptr [rbp-0x40], rdx
       lea      rdx, [rbp-0x28]
       mov      rdi, gword ptr [rbp-0x48]
       mov      rsi, qword ptr [rbp-0x40]
       call     [System.Runtime.InteropServices.MemoryMarshal:TryGetArray[byte](System.ReadOnlyMemory`1[byte],byref):bool]
       test     eax, eax
       je       SHORT G_M000_IG08
       mov      rdi, 0xADDR
       call     CORINFO_HELP_COUNTPROFILE32
       lea      rdi, [rbp-0x28]
       call     [System.ArraySegment`1[byte]:get_Array():byte[]:this]
       mov      gword ptr [rbp-0x60], rax
       lea      rdi, [rbp-0x28]
       call     [System.ArraySegment`1[byte]:get_Offset():int:this]
       mov      dword ptr [rbp-0x64], eax
       lea      rdi, [rbp-0x28]
       call     [System.ArraySegment`1[byte]:get_Count():int:this]
       mov      dword ptr [rbp-0x6C], eax
       mov      ecx, dword ptr [rbp-0x6C]
       mov      rsi, gword ptr [rbp-0x60]
       mov      edx, dword ptr [rbp-0x64]
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.ConnectionContext:Write(byte[],int,int):this]
       jmp      SHORT G_M000_IG09

G_M000_IG08:                ;; offset=0x0130
       mov      rdi, 0xADDR
       call     CORINFO_HELP_COUNTPROFILE32
       lea      rdi, [rbp+0x10]
       call     [Rill.Reply:get_Output():System.ReadOnlyMemory`1[byte]:this]
       mov      gword ptr [rbp-0x58], rax
       mov      qword ptr [rbp-0x50], rdx
       mov      rsi, gword ptr [rbp-0x58]
       mov      rdx, qword ptr [rbp-0x50]
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.ConnectionContext:Write(System.ReadOnlyMemory`1[byte]):this]

G_M000_IG09:                ;; offset=0x0163
       lea      rdi, [rbp+0x10]
       call     [Rill.Reply:get_Close():bool:this]
       test     eax, eax
       je       SHORT G_M000_IG11
       mov      rdi, 0xADDR
       call     CORINFO_HELP_COUNTPROFILE32
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.ConnectionContext:Close():this]
       nop

G_M000_IG10:                ;; offset=0x018B
       add      rsp, 112
       pop      rbp
       ret

G_M000_IG11:                ;; offset=0x0191
       movzx    rax, byte  ptr [(reloc 0xADDR)]
       test     eax, eax
       je       SHORT G_M000_IG12
       mov      rdi, 0xADDR
       call     CORINFO_HELP_COUNTPROFILE32
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.Samples.ProtocolDriver:Reset(byref)]

G_M000_IG12:                ;; offset=0x01B5
       mov      rdi, 0xADDR
       call     CORINFO_HELP_COUNTPROFILE32
       nop

G_M000_IG13:                ;; offset=0x01C5
       add      rsp, 112
       pop      rbp
       ret

; Total bytes of code 459
; Assembly listing for method Rill.PendingWrite:Set(byte[],int,int):this (Instrumented Tier0)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; Instrumented Tier0 code
; rbp based frame
; partially interruptible
; compiling with minopt

G_M000_IG01:                ;; offset=0x0000
       push     rbp
       sub      rsp, 32
       lea      rbp, [rsp+0x20]
       mov      bword ptr [rbp-0x08], rdi
       mov      gword ptr [rbp-0x10], rsi
       mov      dword ptr [rbp-0x14], edx
       mov      dword ptr [rbp-0x18], ecx

G_M000_IG02:                ;; offset=0x0018
       mov      rdi, bword ptr [rbp-0x08]
       mov      rsi, gword ptr [rbp-0x10]
       call     CORINFO_HELP_CHECKED_ASSIGN_REF
       mov      rax, bword ptr [rbp-0x08]
       mov      ecx, dword ptr [rbp-0x14]
       mov      dword ptr [rax+0x08], ecx
       mov      rdi, bword ptr [rbp-0x08]
       mov      esi, dword ptr [rbp-0x18]
       call     [Rill.PendingWrite:set_Length(int):this]
       nop

G_M000_IG03:                ;; offset=0x003D
       add      rsp, 32
       pop      rbp
       ret

; Total bytes of code 67
; Assembly listing for method Rill.Samples.ProtocolDriver:Apply(byref,Rill.Reply) (Tier1)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; Tier1 code
; optimized code
; optimized using Synthesized PGO
; rbp based frame
; partially interruptible
; with Synthesized PGO: fgCalledCount is 1959
; 4 inlinees with PGO data; 23 single block inlinees; 2 inlinees without PGO data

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
       mov      qword ptr [rbp-0x48], rax
       vxorps   xmm8, xmm8, xmm8
       vmovdqa  xmmword ptr [rbp-0x40], xmm8
       mov      qword ptr [rbp-0x30], rax
       mov      rbx, rdi

G_M000_IG02:                ;; offset=0x002A
       mov      edi, dword ptr [rbp+0x10]
       mov      r15, gword ptr [rbp+0x18]
       mov      r14d, dword ptr [rbp+0x20]
       mov      r13d, dword ptr [rbp+0x24]
       test     edi, edi
       je       G_M000_IG07
       cmp      byte  ptr [rbx+0x1C], 0
       je       G_M000_IG08
       mov      rsi, bword ptr [rbx+0x08]
       mov      edx, dword ptr [rsi+0x18]
       mov      eax, dword ptr [rsi+0x14]
       sub      edx, eax
       cmp      edx, edi
       jb       G_M000_IG09
       add      rsi, 20
       add      edi, eax
       mov      dword ptr [rsi], edi
       test     r13d, r13d
       je       G_M000_IG04
       test     r15, r15
       je       G_M000_IG12
       mov      rdi, qword ptr [r15]
       test     dword ptr [rdi], 0xADDR
       je       G_M000_IG11
       mov      esi, r14d
       and      esi, 0xADDR
       mov      r12d, esi
       mov      edi, dword ptr [r15+0x08]
       cmp      edi, r12d
       jb       G_M000_IG10
       sub      edi, r12d
       cmp      edi, r13d
       jb       G_M000_IG10
       mov      rsi, r15

G_M000_IG03:                ;; offset=0x00B0
       test     rsi, rsi
       je       G_M000_IG13
       mov      edi, dword ptr [rsi+0x08]
       cmp      r12d, edi
       jae      G_M000_IG14
       test     r13d, r13d
       jle      G_M000_IG15
       cmp      r13d, dword ptr [rbx+0x18]
       jg       G_M000_IG15
       sub      edi, r12d
       cmp      edi, r13d
       jl       G_M000_IG15
       mov      rdi, bword ptr [rbx+0x08]
       cmp      byte  ptr [rdi+0x25], 0
       jne      G_M000_IG16
       cmp      dword ptr [rdi+0x34], 0
       jne      G_M000_IG16
       lea      r15, bword ptr [rdi+0x28]
       mov      rdi, r15
       call     CORINFO_HELP_CHECKED_ASSIGN_REF
       mov      dword ptr [r15+0x08], r12d
       mov      dword ptr [r15+0x0C], r13d

G_M000_IG04:                ;; offset=0x0110
       cmp      byte  ptr [rbp+0x14], 0
       jne      G_M000_IG17
       mov      rdi, rbx
       call     [Rill.Samples.ProtocolDriver:Reset(byref)]

G_M000_IG05:                ;; offset=0x0123
       nop

G_M000_IG06:                ;; offset=0x0124
       add      rsp, 40
       pop      rbx
       pop      r12
       pop      r13
       pop      r14
       pop      r15
       pop      rbp
       ret

G_M000_IG07:                ;; offset=0x0133
       cmp      byte  ptr [rbp+0x14], 0
       je       SHORT G_M000_IG05
       mov      rdi, rbx
       call     [Rill.ConnectionContext:Abort():this]
       jmp      SHORT G_M000_IG05

G_M000_IG08:                ;; offset=0x0144
       mov      rdi, 0xADDR
       call     CORINFO_HELP_NEWSFAST
       mov      rbx, rax
       mov      rdi, rbx
       mov      rsi, 0xADDR
       call     [System.InvalidOperationException:.ctor(System.String):this]
       mov      rdi, rbx
       call     CORINFO_HELP_THROW
       int3

G_M000_IG09:                ;; offset=0x0172
       mov      rdi, 0xADDR
       call     CORINFO_HELP_NEWSFAST
       mov      rbx, rax
       mov      rdi, rbx
       mov      rsi, 0xADDR
       call     [System.ArgumentOutOfRangeException:.ctor(System.String):this]
       mov      rdi, rbx
       call     CORINFO_HELP_THROW
       int3

G_M000_IG10:                ;; offset=0x01A0
       mov      rdi, r15
       mov      esi, r12d
       mov      edx, r13d
       call     [System.ThrowHelper:ThrowArraySegmentCtorValidationFailedExceptions(System.Array,int,int)]
       int3

G_M000_IG11:                ;; offset=0x01B0
       lea      rsi, [rbp-0x38]
       mov      rdi, r15
       mov      rax, qword ptr [r15]
       mov      rax, qword ptr [rax+0x48]
       call     [rax]System.Buffers.MemoryManager`1[byte]:TryGetArray(byref):bool:this
       test     eax, eax
       je       SHORT G_M000_IG12
       mov      rsi, gword ptr [rbp-0x38]
       vxorps   xmm0, xmm0, xmm0
       vmovdqu  xmmword ptr [rbp-0x48], xmm0
       mov      edx, r14d
       add      edx, dword ptr [rbp-0x30]
       lea      rdi, [rbp-0x48]
       mov      ecx, r13d
       call     [System.ArraySegment`1[byte]:.ctor(byte[],int,int):this]
       mov      rsi, gword ptr [rbp-0x48]
       mov      r12d, dword ptr [rbp-0x40]
       mov      r13d, dword ptr [rbp-0x3C]
       jmp      G_M000_IG03

G_M000_IG12:                ;; offset=0x01F5
       mov      rsi, r15
       mov      edx, r13d
       shl      rdx, 32
       mov      edi, r14d
       or       rdx, rdi
       mov      rdi, rbx
       call     [Rill.ConnectionContext:Write(System.ReadOnlyMemory`1[byte]):this]
       jmp      G_M000_IG04

G_M000_IG13:                ;; offset=0x0213
       mov      rdi, 0xADDR
       call     [System.ArgumentNullException:Throw(System.String)]
       int3

G_M000_IG14:                ;; offset=0x0224
       mov      rdi, 0xADDR
       call     CORINFO_HELP_NEWSFAST
       mov      rbx, rax
       mov      rdi, rbx
       mov      rsi, 0xADDR
       call     [System.ArgumentOutOfRangeException:.ctor(System.String):this]
       mov      rdi, rbx
       call     CORINFO_HELP_THROW
       int3

G_M000_IG15:                ;; offset=0x0252
       mov      rdi, 0xADDR
       call     CORINFO_HELP_NEWSFAST
       mov      rbx, rax
       mov      rdi, rbx
       mov      rsi, 0xADDR
       call     [System.ArgumentOutOfRangeException:.ctor(System.String):this]
       mov      rdi, rbx
       call     CORINFO_HELP_THROW
       int3

G_M000_IG16:                ;; offset=0x0280
       mov      rdi, 0xADDR
       call     CORINFO_HELP_NEWSFAST
       mov      r14, rax
       mov      rdi, r14
       mov      rsi, 0xADDR
       call     [System.InvalidOperationException:.ctor(System.String):this]
       mov      rdi, r14
       call     CORINFO_HELP_THROW
       int3

G_M000_IG17:                ;; offset=0x02AE
       mov      rdi, bword ptr [rbx+0x08]
       mov      byte  ptr [rdi+0x25], 1
       jmp      G_M000_IG05

; Total bytes of code 699
; Assembly listing for method Rill.PendingWrite:Set(byte[],int,int):this (Tier1)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; Tier1 code
; optimized code
; optimized using Synthesized PGO
; rsp based frame
; partially interruptible
; with Synthesized PGO: fgCalledCount is 100
; No PGO data
; 0 inlinees with PGO data; 1 single block inlinees; 0 inlinees without PGO data

G_M000_IG01:                ;; offset=0x0000
       push     r15
       push     r14
       push     rbx
       mov      rbx, rdi
       mov      r15d, edx
       mov      r14d, ecx

G_M000_IG02:                ;; offset=0x000E
       mov      rdi, rbx
       call     CORINFO_HELP_CHECKED_ASSIGN_REF
       mov      dword ptr [rbx+0x08], r15d
       mov      dword ptr [rbx+0x0C], r14d

G_M000_IG03:                ;; offset=0x001E
       pop      rbx
       pop      r14
       pop      r15
       ret

; Total bytes of code 36
