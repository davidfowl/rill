; Assembly listing for method Rill.Samples.ProtocolDriver:Apply(byref,Rill.Reply) (Tier0)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; Tier0 code
; rbp based frame
; partially interruptible
; compiling with minopt

G_M000_IG01:                ;; offset=0x0000
       push     rbp
       sub      rsp, 64
       lea      rbp, [rsp+0x40]
       xor      eax, eax
       mov      qword ptr [rbp-0x38], rax
       vxorps   xmm8, xmm8, xmm8
       vmovdqu  ymmword ptr [rbp-0x30], ymm8
       mov      qword ptr [rbp-0x10], rax
       mov      bword ptr [rbp-0x08], rdi

G_M000_IG02:                ;; offset=0x0022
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

G_M000_IG03:                ;; offset=0x0048
       nop

G_M000_IG04:                ;; offset=0x0049
       add      rsp, 64
       pop      rbp
       ret

G_M000_IG05:                ;; offset=0x004F
       lea      rdi, [rbp+0x10]
       call     [Rill.Reply:get_Consumed():int:this]
       mov      dword ptr [rbp-0x3C], eax
       mov      esi, dword ptr [rbp-0x3C]
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.ConnectionContext:Consume(int):this]
       lea      rdi, [rbp+0x10]
       call     [Rill.Reply:get_Output():System.ReadOnlyMemory`1[byte]:this]
       mov      gword ptr [rbp-0x28], rax
       mov      qword ptr [rbp-0x20], rdx

G_M000_IG06:                ;; offset=0x007B
       vmovdqu  xmm0, xmmword ptr [rbp-0x28]
       vmovdqu  xmmword ptr [rbp-0x18], xmm0

G_M000_IG07:                ;; offset=0x0085
       lea      rdi, [rbp-0x18]
       call     [System.ReadOnlyMemory`1[byte]:get_IsEmpty():bool:this]
       test     eax, eax
       jne      SHORT G_M000_IG08
       lea      rdi, [rbp+0x10]
       call     [Rill.Reply:get_Output():System.ReadOnlyMemory`1[byte]:this]
       mov      gword ptr [rbp-0x38], rax
       mov      qword ptr [rbp-0x30], rdx
       mov      rsi, gword ptr [rbp-0x38]
       mov      rdx, qword ptr [rbp-0x30]
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.ConnectionContext:Write(System.ReadOnlyMemory`1[byte]):this]

G_M000_IG08:                ;; offset=0x00B7
       lea      rdi, [rbp+0x10]
       call     [Rill.Reply:get_Close():bool:this]
       test     eax, eax
       je       SHORT G_M000_IG10
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.ConnectionContext:Close():this]
       nop

G_M000_IG09:                ;; offset=0x00D0
       add      rsp, 64
       pop      rbp
       ret

G_M000_IG10:                ;; offset=0x00D6
       movzx    rax, byte  ptr [(reloc 0xADDR)]
       test     eax, eax
       je       SHORT G_M000_IG11
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.Samples.ProtocolDriver:Reset(byref)]

G_M000_IG11:                ;; offset=0x00EB
       nop

G_M000_IG12:                ;; offset=0x00EC
       add      rsp, 64
       pop      rbp
       ret

; Total bytes of code 242
; Assembly listing for method Rill.ConnectionContext:TryWrite(System.ReadOnlyMemory`1[byte]):bool:this (Tier0)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; Tier0 code
; rbp based frame
; partially interruptible
; compiling with minopt

G_M000_IG01:                ;; offset=0x0000
       push     rbp
       sub      rsp, 48
       lea      rbp, [rsp+0x30]
       vxorps   xmm8, xmm8, xmm8
       vmovdqa  xmmword ptr [rbp-0x30], xmm8
       xor      eax, eax
       mov      qword ptr [rbp-0x20], rax
       mov      bword ptr [rbp-0x08], rdi
       mov      gword ptr [rbp-0x18], rsi
       mov      qword ptr [rbp-0x10], rdx

G_M000_IG02:                ;; offset=0x0026
       lea      rdi, [rbp-0x18]
       call     [System.ReadOnlyMemory`1[byte]:get_IsEmpty():bool:this]
       test     eax, eax
       jne      SHORT G_M000_IG03
       lea      rdi, [rbp-0x18]
       call     [System.ReadOnlyMemory`1[byte]:get_Length():int:this]
       mov      rcx, bword ptr [rbp-0x08]
       cmp      eax, dword ptr [rcx+0x18]
       jle      SHORT G_M000_IG04

G_M000_IG03:                ;; offset=0x0047
       mov      rdi, 0xADDR
       call     CORINFO_HELP_NEWSFAST
       mov      gword ptr [rbp-0x20], rax
       mov      rdi, gword ptr [rbp-0x20]
       mov      rsi, 0xADDR
       call     [System.ArgumentOutOfRangeException:.ctor(System.String):this]
       mov      rdi, gword ptr [rbp-0x20]
       call     CORINFO_HELP_THROW
       int3

G_M000_IG04:                ;; offset=0x0078
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.ConnectionContext:get_CanWrite():bool:this]
       test     eax, eax
       jne      SHORT G_M000_IG06
       xor      eax, eax

G_M000_IG05:                ;; offset=0x0088
       add      rsp, 48
       pop      rbp
       ret

G_M000_IG06:                ;; offset=0x008E
       mov      rax, bword ptr [rbp-0x08]
       mov      rax, bword ptr [rax+0x08]
       mov      bword ptr [rbp-0x28], rax
       mov      rax, bword ptr [rbp-0x28]
       cmp      byte  ptr [rax], al
       mov      rax, bword ptr [rbp-0x28]
       add      rax, 40
       mov      bword ptr [rbp-0x30], rax
       mov      rdi, bword ptr [rbp-0x30]
       mov      rsi, gword ptr [rbp-0x18]
       mov      rdx, qword ptr [rbp-0x10]
       call     [Rill.PendingWrite:Set(System.ReadOnlyMemory`1[byte]):this]
       mov      eax, 1

G_M000_IG07:                ;; offset=0x00C3
       add      rsp, 48
       pop      rbp
       ret

; Total bytes of code 201
; Assembly listing for method Rill.PendingWrite:Set(System.ReadOnlyMemory`1[byte]):this (Tier0)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; Tier0 code
; rbp based frame
; partially interruptible
; compiling with minopt

G_M000_IG01:                ;; offset=0x0000
       push     rbp
       sub      rsp, 80
       lea      rbp, [rsp+0x50]
       xor      eax, eax
       mov      qword ptr [rbp-0x48], rax
       vxorps   xmm8, xmm8, xmm8
       vmovdqu  ymmword ptr [rbp-0x40], ymm8
       mov      qword ptr [rbp-0x20], rax
       mov      bword ptr [rbp-0x08], rdi
       mov      gword ptr [rbp-0x18], rsi
       mov      qword ptr [rbp-0x10], rdx

G_M000_IG02:                ;; offset=0x002A
       mov      rax, bword ptr [rbp-0x08]
       cmp      byte  ptr [rax], al
       mov      rax, bword ptr [rbp-0x08]
       lea      r8, bword ptr [rax+0x08]
       lea      r9, [rbp-0x28]
       mov      rsi, gword ptr [rbp-0x18]
       mov      rdx, qword ptr [rbp-0x10]
       lea      rcx, [rbp-0x20]
       mov      rdi, 0xADDR
       call     [System.Runtime.InteropServices.MemoryMarshal:TryGetMemoryManager[byte,System.__Canon](System.ReadOnlyMemory`1[byte],byref,byref,byref):bool]
       test     eax, eax
       je       SHORT G_M000_IG04
       mov      rdi, bword ptr [rbp-0x08]
       mov      rsi, gword ptr [rbp-0x20]
       call     CORINFO_HELP_CHECKED_ASSIGN_REF
       mov      rdi, bword ptr [rbp-0x08]
       mov      esi, dword ptr [rbp-0x28]
       call     [Rill.PendingWrite:set_Length(int):this]
       nop

G_M000_IG03:                ;; offset=0x0077
       add      rsp, 80
       pop      rbp
       ret

G_M000_IG04:                ;; offset=0x007D
       lea      rdx, [rbp-0x38]
       mov      rdi, gword ptr [rbp-0x18]
       mov      rsi, qword ptr [rbp-0x10]
       call     [System.Runtime.InteropServices.MemoryMarshal:TryGetArray[byte](System.ReadOnlyMemory`1[byte],byref):bool]
       test     eax, eax
       je       SHORT G_M000_IG06
       lea      rdi, [rbp-0x38]
       call     [System.ArraySegment`1[byte]:get_Array():byte[]:this]
       mov      gword ptr [rbp-0x48], rax
       lea      rdi, [rbp-0x38]
       call     [System.ArraySegment`1[byte]:get_Offset():int:this]
       mov      dword ptr [rbp-0x4C], eax
       lea      rdi, [rbp-0x38]
       call     [System.ArraySegment`1[byte]:get_Count():int:this]
       mov      dword ptr [rbp-0x50], eax
       mov      ecx, dword ptr [rbp-0x50]
       mov      rsi, gword ptr [rbp-0x48]
       mov      edx, dword ptr [rbp-0x4C]
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.PendingWrite:Set(byte[],int,int):this]
       nop

G_M000_IG05:                ;; offset=0x00D0
       add      rsp, 80
       pop      rbp
       ret

G_M000_IG06:                ;; offset=0x00D6
       mov      rdi, 0xADDR
       call     CORINFO_HELP_NEWSFAST
       mov      gword ptr [rbp-0x40], rax
       mov      rdi, gword ptr [rbp-0x40]
       mov      rsi, 0xADDR
       mov      rdx, 0xADDR
       call     [System.ArgumentException:.ctor(System.String,System.String):this]
       mov      rdi, gword ptr [rbp-0x40]
       call     CORINFO_HELP_THROW
       int3

; Total bytes of code 273
; Assembly listing for method System.Runtime.InteropServices.MemoryMarshal:TryGetMemoryManager[byte,System.__Canon](System.ReadOnlyMemory`1[byte],byref,byref,byref):bool (Tier0)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; Tier0 code
; rbp based frame
; partially interruptible
; compiling with minopt

G_M000_IG01:                ;; offset=0x0000
       push     rbp
       sub      rsp, 96
       lea      rbp, [rsp+0x60]
       xor      eax, eax
       mov      qword ptr [rbp-0x58], rax
       vxorps   xmm8, xmm8, xmm8
       vmovdqa  xmmword ptr [rbp-0x50], xmm8
       mov      qword ptr [rbp-0x40], rax
       mov      qword ptr [rbp-0x08], rdi
       mov      qword ptr [rbp-0x10], rdi
       mov      gword ptr [rbp-0x20], rsi
       mov      qword ptr [rbp-0x18], rdx
       mov      bword ptr [rbp-0x28], rcx
       mov      bword ptr [rbp-0x30], r8
       mov      bword ptr [rbp-0x38], r9

G_M000_IG02:                ;; offset=0x003A
       lea      rdi, [rbp-0x20]
       mov      rsi, bword ptr [rbp-0x30]
       mov      rdx, bword ptr [rbp-0x38]
       call     [System.ReadOnlyMemory`1[byte]:GetObjectStartLength(byref,byref):System.Object:this]
       mov      gword ptr [rbp-0x50], rax
       mov      rsi, gword ptr [rbp-0x50]
       mov      rax, qword ptr [rbp-0x10]
       mov      rax, qword ptr [rax+0x18]
       mov      rdi, qword ptr [rax+0x08]
       call     [CORINFO_HELP_ISINSTANCEOFANY]
       mov      gword ptr [rbp-0x58], rax
       mov      rsi, gword ptr [rbp-0x58]
       mov      rax, qword ptr [rbp-0x10]
       mov      rax, qword ptr [rax+0x18]
       mov      rdi, qword ptr [rax+0x08]
       call     [CORINFO_HELP_CHKCASTANY]
       mov      gword ptr [rbp-0x48], rax
       mov      rax, gword ptr [rbp-0x48]
       mov      gword ptr [rbp-0x40], rax
       mov      rdi, bword ptr [rbp-0x28]
       mov      rsi, gword ptr [rbp-0x48]
       call     CORINFO_HELP_CHECKED_ASSIGN_REF
       cmp      gword ptr [rbp-0x40], 0
       jne      SHORT G_M000_IG04
       mov      rax, bword ptr [rbp-0x30]
       xor      ecx, ecx
       mov      dword ptr [rax], ecx
       mov      rax, bword ptr [rbp-0x38]
       xor      ecx, ecx
       mov      dword ptr [rax], ecx
       xor      eax, eax

G_M000_IG03:                ;; offset=0x00B2
       add      rsp, 96
       pop      rbp
       ret

G_M000_IG04:                ;; offset=0x00B8
       mov      eax, 1

G_M000_IG05:                ;; offset=0x00BD
       add      rsp, 96
       pop      rbp
       ret

; Total bytes of code 195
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
       sub      rsp, 64
       lea      rbp, [rsp+0x40]
       xor      eax, eax
       mov      qword ptr [rbp-0x38], rax
       vxorps   xmm8, xmm8, xmm8
       vmovdqu  ymmword ptr [rbp-0x30], ymm8
       mov      qword ptr [rbp-0x10], rax
       mov      bword ptr [rbp-0x08], rdi

G_M000_IG02:                ;; offset=0x0022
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

G_M000_IG03:                ;; offset=0x0057
       mov      rdi, 0xADDR
       call     CORINFO_HELP_COUNTPROFILE32
       nop

G_M000_IG04:                ;; offset=0x0067
       add      rsp, 64
       pop      rbp
       ret

G_M000_IG05:                ;; offset=0x006D
       lea      rdi, [rbp+0x10]
       call     [Rill.Reply:get_Consumed():int:this]
       mov      dword ptr [rbp-0x3C], eax
       mov      esi, dword ptr [rbp-0x3C]
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.ConnectionContext:Consume(int):this]
       lea      rdi, [rbp+0x10]
       call     [Rill.Reply:get_Output():System.ReadOnlyMemory`1[byte]:this]
       mov      gword ptr [rbp-0x28], rax
       mov      qword ptr [rbp-0x20], rdx

G_M000_IG06:                ;; offset=0x0099
       vmovdqu  xmm0, xmmword ptr [rbp-0x28]
       vmovdqu  xmmword ptr [rbp-0x18], xmm0

G_M000_IG07:                ;; offset=0x00A3
       lea      rdi, [rbp-0x18]
       call     [System.ReadOnlyMemory`1[byte]:get_IsEmpty():bool:this]
       test     eax, eax
       jne      SHORT G_M000_IG08
       mov      rdi, 0xADDR
       call     CORINFO_HELP_COUNTPROFILE32
       lea      rdi, [rbp+0x10]
       call     [Rill.Reply:get_Output():System.ReadOnlyMemory`1[byte]:this]
       mov      gword ptr [rbp-0x38], rax
       mov      qword ptr [rbp-0x30], rdx
       mov      rsi, gword ptr [rbp-0x38]
       mov      rdx, qword ptr [rbp-0x30]
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.ConnectionContext:Write(System.ReadOnlyMemory`1[byte]):this]

G_M000_IG08:                ;; offset=0x00E4
       lea      rdi, [rbp+0x10]
       call     [Rill.Reply:get_Close():bool:this]
       test     eax, eax
       je       SHORT G_M000_IG10
       mov      rdi, 0xADDR
       call     CORINFO_HELP_COUNTPROFILE32
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.ConnectionContext:Close():this]
       nop

G_M000_IG09:                ;; offset=0x010C
       add      rsp, 64
       pop      rbp
       ret

G_M000_IG10:                ;; offset=0x0112
       movzx    rax, byte  ptr [(reloc 0xADDR)]
       test     eax, eax
       je       SHORT G_M000_IG11
       mov      rdi, 0xADDR
       call     CORINFO_HELP_COUNTPROFILE32
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.Samples.ProtocolDriver:Reset(byref)]

G_M000_IG11:                ;; offset=0x0136
       mov      rdi, 0xADDR
       call     CORINFO_HELP_COUNTPROFILE32
       nop

G_M000_IG12:                ;; offset=0x0146
       add      rsp, 64
       pop      rbp
       ret

; Total bytes of code 332
; Assembly listing for method Rill.ConnectionContext:TryWrite(System.ReadOnlyMemory`1[byte]):bool:this (Instrumented Tier0)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; Instrumented Tier0 code
; rbp based frame
; partially interruptible
; compiling with minopt

G_M000_IG01:                ;; offset=0x0000
       push     rbp
       sub      rsp, 48
       lea      rbp, [rsp+0x30]
       vxorps   xmm8, xmm8, xmm8
       vmovdqa  xmmword ptr [rbp-0x30], xmm8
       xor      eax, eax
       mov      qword ptr [rbp-0x20], rax
       mov      bword ptr [rbp-0x08], rdi
       mov      gword ptr [rbp-0x18], rsi
       mov      qword ptr [rbp-0x10], rdx

G_M000_IG02:                ;; offset=0x0026
       lea      rdi, [rbp-0x18]
       call     [System.ReadOnlyMemory`1[byte]:get_IsEmpty():bool:this]
       test     eax, eax
       jne      SHORT G_M000_IG04
       lea      rdi, [rbp-0x18]
       call     [System.ReadOnlyMemory`1[byte]:get_Length():int:this]
       mov      rcx, bword ptr [rbp-0x08]
       cmp      eax, dword ptr [rcx+0x18]
       jle      SHORT G_M000_IG05

G_M000_IG03:                ;; offset=0x0047
       mov      rdi, 0xADDR
       call     CORINFO_HELP_COUNTPROFILE32

G_M000_IG04:                ;; offset=0x0056
       mov      rdi, 0xADDR
       call     CORINFO_HELP_NEWSFAST
       mov      gword ptr [rbp-0x20], rax
       mov      rdi, gword ptr [rbp-0x20]
       mov      rsi, 0xADDR
       call     [System.ArgumentOutOfRangeException:.ctor(System.String):this]
       mov      rdi, gword ptr [rbp-0x20]
       call     CORINFO_HELP_THROW
       int3

G_M000_IG05:                ;; offset=0x0087
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.ConnectionContext:get_CanWrite():bool:this]
       test     eax, eax
       jne      SHORT G_M000_IG07
       mov      rdi, 0xADDR
       call     CORINFO_HELP_COUNTPROFILE32
       xor      eax, eax

G_M000_IG06:                ;; offset=0x00A6
       add      rsp, 48
       pop      rbp
       ret

G_M000_IG07:                ;; offset=0x00AC
       mov      rdi, 0xADDR
       call     CORINFO_HELP_COUNTPROFILE32
       mov      rax, bword ptr [rbp-0x08]
       mov      rax, bword ptr [rax+0x08]
       mov      bword ptr [rbp-0x28], rax
       mov      rax, bword ptr [rbp-0x28]
       cmp      byte  ptr [rax], al
       mov      rax, bword ptr [rbp-0x28]
       add      rax, 40
       mov      bword ptr [rbp-0x30], rax
       mov      rdi, bword ptr [rbp-0x30]
       mov      rsi, gword ptr [rbp-0x18]
       mov      rdx, qword ptr [rbp-0x10]
       call     [Rill.PendingWrite:Set(System.ReadOnlyMemory`1[byte]):this]
       mov      eax, 1

G_M000_IG08:                ;; offset=0x00F0
       add      rsp, 48
       pop      rbp
       ret

; Total bytes of code 246
; Assembly listing for method Rill.PendingWrite:Set(System.ReadOnlyMemory`1[byte]):this (Instrumented Tier0)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; Instrumented Tier0 code
; rbp based frame
; partially interruptible
; compiling with minopt

G_M000_IG01:                ;; offset=0x0000
       push     rbp
       sub      rsp, 80
       lea      rbp, [rsp+0x50]
       xor      eax, eax
       mov      qword ptr [rbp-0x48], rax
       vxorps   xmm8, xmm8, xmm8
       vmovdqu  ymmword ptr [rbp-0x40], ymm8
       mov      qword ptr [rbp-0x20], rax
       mov      bword ptr [rbp-0x08], rdi
       mov      gword ptr [rbp-0x18], rsi
       mov      qword ptr [rbp-0x10], rdx

G_M000_IG02:                ;; offset=0x002A
       mov      rax, bword ptr [rbp-0x08]
       cmp      byte  ptr [rax], al
       mov      rax, bword ptr [rbp-0x08]
       lea      r8, bword ptr [rax+0x08]
       lea      r9, [rbp-0x28]
       mov      rsi, gword ptr [rbp-0x18]
       mov      rdx, qword ptr [rbp-0x10]
       lea      rcx, [rbp-0x20]
       mov      rdi, 0xADDR
       call     [System.Runtime.InteropServices.MemoryMarshal:TryGetMemoryManager[byte,System.__Canon](System.ReadOnlyMemory`1[byte],byref,byref,byref):bool]
       test     eax, eax
       je       SHORT G_M000_IG04
       mov      rdi, 0xADDR
       call     CORINFO_HELP_COUNTPROFILE32
       mov      rdi, bword ptr [rbp-0x08]
       mov      rsi, gword ptr [rbp-0x20]
       call     CORINFO_HELP_CHECKED_ASSIGN_REF
       mov      rdi, bword ptr [rbp-0x08]
       mov      esi, dword ptr [rbp-0x28]
       call     [Rill.PendingWrite:set_Length(int):this]
       nop

G_M000_IG03:                ;; offset=0x0086
       add      rsp, 80
       pop      rbp
       ret

G_M000_IG04:                ;; offset=0x008C
       lea      rdx, [rbp-0x38]
       mov      rdi, gword ptr [rbp-0x18]
       mov      rsi, qword ptr [rbp-0x10]
       call     [System.Runtime.InteropServices.MemoryMarshal:TryGetArray[byte](System.ReadOnlyMemory`1[byte],byref):bool]
       test     eax, eax
       je       SHORT G_M000_IG06
       mov      rdi, 0xADDR
       call     CORINFO_HELP_COUNTPROFILE32
       lea      rdi, [rbp-0x38]
       call     [System.ArraySegment`1[byte]:get_Array():byte[]:this]
       mov      gword ptr [rbp-0x48], rax
       lea      rdi, [rbp-0x38]
       call     [System.ArraySegment`1[byte]:get_Offset():int:this]
       mov      dword ptr [rbp-0x4C], eax
       lea      rdi, [rbp-0x38]
       call     [System.ArraySegment`1[byte]:get_Count():int:this]
       mov      dword ptr [rbp-0x50], eax
       mov      ecx, dword ptr [rbp-0x50]
       mov      rsi, gword ptr [rbp-0x48]
       mov      edx, dword ptr [rbp-0x4C]
       mov      rdi, bword ptr [rbp-0x08]
       call     [Rill.PendingWrite:Set(byte[],int,int):this]
       nop

G_M000_IG05:                ;; offset=0x00EE
       add      rsp, 80
       pop      rbp
       ret

G_M000_IG06:                ;; offset=0x00F4
       mov      rdi, 0xADDR
       call     CORINFO_HELP_NEWSFAST
       mov      gword ptr [rbp-0x40], rax
       mov      rdi, gword ptr [rbp-0x40]
       mov      rsi, 0xADDR
       mov      rdx, 0xADDR
       call     [System.ArgumentException:.ctor(System.String,System.String):this]
       mov      rdi, gword ptr [rbp-0x40]
       call     CORINFO_HELP_THROW
       int3

; Total bytes of code 303
; Assembly listing for method System.Runtime.InteropServices.MemoryMarshal:TryGetMemoryManager[byte,System.__Canon](System.ReadOnlyMemory`1[byte],byref,byref,byref):bool (Instrumented Tier0)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; Instrumented Tier0 code
; rbp based frame
; partially interruptible
; compiling with minopt

G_M000_IG01:                ;; offset=0x0000
       push     rbp
       sub      rsp, 96
       lea      rbp, [rsp+0x60]
       xor      eax, eax
       mov      qword ptr [rbp-0x58], rax
       vxorps   xmm8, xmm8, xmm8
       vmovdqa  xmmword ptr [rbp-0x50], xmm8
       mov      qword ptr [rbp-0x40], rax
       mov      qword ptr [rbp-0x08], rdi
       mov      qword ptr [rbp-0x10], rdi
       mov      gword ptr [rbp-0x20], rsi
       mov      qword ptr [rbp-0x18], rdx
       mov      bword ptr [rbp-0x28], rcx
       mov      bword ptr [rbp-0x30], r8
       mov      bword ptr [rbp-0x38], r9

G_M000_IG02:                ;; offset=0x003A
       lea      rdi, [rbp-0x20]
       mov      rsi, bword ptr [rbp-0x30]
       mov      rdx, bword ptr [rbp-0x38]
       call     [System.ReadOnlyMemory`1[byte]:GetObjectStartLength(byref,byref):System.Object:this]
       mov      gword ptr [rbp-0x50], rax
       mov      rsi, gword ptr [rbp-0x50]
       mov      rax, qword ptr [rbp-0x10]
       mov      rax, qword ptr [rax+0x18]
       mov      rdi, qword ptr [rax+0x08]
       call     [CORINFO_HELP_ISINSTANCEOFANY]
       mov      gword ptr [rbp-0x58], rax
       mov      rsi, gword ptr [rbp-0x58]
       mov      rax, qword ptr [rbp-0x10]
       mov      rax, qword ptr [rax+0x18]
       mov      rdi, qword ptr [rax+0x08]
       call     [CORINFO_HELP_CHKCASTANY]
       mov      gword ptr [rbp-0x48], rax
       mov      rax, gword ptr [rbp-0x48]
       mov      gword ptr [rbp-0x40], rax
       mov      rdi, bword ptr [rbp-0x28]
       mov      rsi, gword ptr [rbp-0x48]
       call     CORINFO_HELP_CHECKED_ASSIGN_REF
       cmp      gword ptr [rbp-0x40], 0
       jne      SHORT G_M000_IG04
       mov      rdi, 0xADDR
       call     CORINFO_HELP_COUNTPROFILE32
       mov      rax, bword ptr [rbp-0x30]
       xor      ecx, ecx
       mov      dword ptr [rax], ecx
       mov      rax, bword ptr [rbp-0x38]
       xor      ecx, ecx
       mov      dword ptr [rax], ecx
       xor      eax, eax

G_M000_IG03:                ;; offset=0x00C1
       add      rsp, 96
       pop      rbp
       ret

G_M000_IG04:                ;; offset=0x00C7
       mov      rdi, 0xADDR
       call     CORINFO_HELP_COUNTPROFILE32
       mov      eax, 1

G_M000_IG05:                ;; offset=0x00DB
       add      rsp, 96
       pop      rbp
       ret

; Total bytes of code 225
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
; with Synthesized PGO: fgCalledCount is 24484
; 6 inlinees with PGO data; 25 single block inlinees; 2 inlinees without PGO data

G_M000_IG01:                ;; offset=0x0000
       push     rbp
       push     r15
       push     r14
       push     r13
       push     r12
       push     rbx
       sub      rsp, 56
       lea      rbp, [rsp+0x60]
       vxorps   xmm8, xmm8, xmm8
       vmovdqu  ymmword ptr [rbp-0x50], ymm8
       mov      rbx, rdi

G_M000_IG02:                ;; offset=0x0020
       mov      esi, dword ptr [rbp+0x10]
       mov      r15, gword ptr [rbp+0x18]
       mov      r14d, dword ptr [rbp+0x20]
       mov      r13d, dword ptr [rbp+0x24]
       test     esi, esi
       je       G_M000_IG08
       cmp      byte  ptr [rbx+0x1C], 0
       je       G_M000_IG09
       mov      rdi, bword ptr [rbx+0x08]
       mov      eax, dword ptr [rdi+0x18]
       mov      ecx, dword ptr [rdi+0x14]
       sub      eax, ecx
       cmp      eax, esi
       jb       G_M000_IG10
       add      rdi, 20
       add      esi, ecx
       mov      dword ptr [rdi], esi
       test     r13d, r13d
       je       G_M000_IG05

G_M000_IG03:                ;; offset=0x0066
       cmp      r13d, dword ptr [rbx+0x18]
       jg       G_M000_IG11
       mov      rdi, bword ptr [rbx+0x08]
       cmp      byte  ptr [rdi+0x25], 0
       jne      G_M000_IG12
       cmp      dword ptr [rdi+0x34], 0
       jne      G_M000_IG12
       lea      r12, bword ptr [rdi+0x28]
       lea      rax, bword ptr [r12+0x08]
       mov      bword ptr [rbp-0x58], rax
       mov      dword ptr [rax], r14d
       mov      dword ptr [rbp-0x2C], r13d
       mov      rsi, r15
       mov      rdi, 0xADDR
       call     [CORINFO_HELP_ISINSTANCEOFCLASS]
       test     rax, rax
       jne      G_M000_IG13
       xor      edi, edi
       mov      rsi, bword ptr [rbp-0x58]
       mov      dword ptr [rsi], edi
       test     r15, r15
       je       G_M000_IG16
       mov      rdi, qword ptr [r15]
       test     dword ptr [rdi], 0xADDR
       je       G_M000_IG15
       mov      esi, r14d
       and      esi, 0xADDR
       mov      r14d, esi
       mov      edi, dword ptr [r15+0x08]
       cmp      edi, r14d
       jb       G_M000_IG14
       sub      edi, r14d
       cmp      edi, r13d
       jb       G_M000_IG14
       mov      rsi, r15

G_M000_IG04:                ;; offset=0x0100
       mov      rdi, r12
       call     CORINFO_HELP_CHECKED_ASSIGN_REF
       mov      dword ptr [r12+0x08], r14d
       mov      dword ptr [r12+0x0C], r13d

G_M000_IG05:                ;; offset=0x0112
       cmp      byte  ptr [rbp+0x14], 0
       jne      G_M000_IG17
       mov      rdi, rbx
       call     [Rill.Samples.ProtocolDriver:Reset(byref)]

G_M000_IG06:                ;; offset=0x0125
       nop

G_M000_IG07:                ;; offset=0x0126
       add      rsp, 56
       pop      rbx
       pop      r12
       pop      r13
       pop      r14
       pop      r15
       pop      rbp
       ret

G_M000_IG08:                ;; offset=0x0135
       cmp      byte  ptr [rbp+0x14], 0
       je       SHORT G_M000_IG06
       mov      rdi, rbx
       call     [Rill.ConnectionContext:Abort():this]
       jmp      SHORT G_M000_IG06

G_M000_IG09:                ;; offset=0x0146
       mov      rdi, 0xADDR
       call     CORINFO_HELP_NEWSFAST
       mov      rbx, rax
       mov      rdi, rbx
       mov      rsi, 0xADDR
       call     [System.InvalidOperationException:.ctor(System.String):this]
       mov      rdi, rbx
       call     CORINFO_HELP_THROW
       int3

G_M000_IG10:                ;; offset=0x0174
       mov      rdi, 0xADDR
       call     CORINFO_HELP_NEWSFAST
       mov      rbx, rax
       mov      rdi, rbx
       mov      rsi, 0xADDR
       call     [System.ArgumentOutOfRangeException:.ctor(System.String):this]
       mov      rdi, rbx
       call     CORINFO_HELP_THROW
       int3

G_M000_IG11:                ;; offset=0x01A2
       mov      rdi, 0xADDR
       call     CORINFO_HELP_NEWSFAST
       mov      rbx, rax
       mov      rdi, rbx
       mov      rsi, 0xADDR
       call     [System.ArgumentOutOfRangeException:.ctor(System.String):this]
       mov      rdi, rbx
       call     CORINFO_HELP_THROW
       int3

G_M000_IG12:                ;; offset=0x01D0
       mov      rdi, 0xADDR
       call     CORINFO_HELP_NEWSFAST
       mov      rbx, rax
       mov      rdi, rbx
       mov      rsi, 0xADDR
       call     [System.InvalidOperationException:.ctor(System.String):this]
       mov      rdi, rbx
       call     CORINFO_HELP_THROW
       int3

G_M000_IG13:                ;; offset=0x01FE
       mov      rdi, r12
       mov      rsi, rax
       call     CORINFO_HELP_CHECKED_ASSIGN_REF
       mov      r15d, dword ptr [rbp-0x2C]
       mov      dword ptr [r12+0x0C], r15d
       jmp      G_M000_IG05

G_M000_IG14:                ;; offset=0x0217
       mov      rdi, r15
       mov      esi, r14d
       mov      edx, r13d
       call     [System.ThrowHelper:ThrowArraySegmentCtorValidationFailedExceptions(System.Array,int,int)]
       int3

G_M000_IG15:                ;; offset=0x0227
       lea      rsi, [rbp-0x40]
       mov      rdi, r15
       mov      rax, qword ptr [r15]
       mov      rax, qword ptr [rax+0x48]
       call     [rax]System.Buffers.MemoryManager`1[byte]:TryGetArray(byref):bool:this
       test     eax, eax
       je       SHORT G_M000_IG16
       mov      rsi, gword ptr [rbp-0x40]
       vxorps   xmm0, xmm0, xmm0
       vmovdqu  xmmword ptr [rbp-0x50], xmm0
       mov      edx, r14d
       add      edx, dword ptr [rbp-0x38]
       lea      rdi, [rbp-0x50]
       mov      ecx, r13d
       call     [System.ArraySegment`1[byte]:.ctor(byte[],int,int):this]
       mov      rsi, gword ptr [rbp-0x50]
       mov      r14d, dword ptr [rbp-0x48]
       mov      r13d, dword ptr [rbp-0x44]
       jmp      G_M000_IG04

G_M000_IG16:                ;; offset=0x026C
       mov      rdi, 0xADDR
       call     CORINFO_HELP_NEWSFAST
       mov      r12, rax
       mov      rdi, r12
       mov      rsi, 0xADDR
       mov      rdx, 0xADDR
       call     [System.ArgumentException:.ctor(System.String,System.String):this]
       mov      rdi, r12
       call     CORINFO_HELP_THROW
       int3

G_M000_IG17:                ;; offset=0x02A4
       mov      rdi, bword ptr [rbx+0x08]
       mov      byte  ptr [rdi+0x25], 1
       jmp      G_M000_IG06

; Total bytes of code 689
; Assembly listing for method Rill.ConnectionContext:TryWrite(System.ReadOnlyMemory`1[byte]):bool:this (Tier1)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; Tier1 code
; optimized code
; optimized using Synthesized PGO
; rbp based frame
; partially interruptible
; with Synthesized PGO: fgCalledCount is 24820
; 5 inlinees with PGO data; 17 single block inlinees; 0 inlinees without PGO data

G_M000_IG01:                ;; offset=0x0000
       push     rbp
       push     r15
       push     r14
       push     r13
       push     r12
       push     rbx
       sub      rsp, 40
       lea      rbp, [rsp+0x50]
       vxorps   xmm8, xmm8, xmm8
       vmovdqu  ymmword ptr [rbp-0x50], ymm8

G_M000_IG02:                ;; offset=0x001D
       mov      rbx, rsi
       mov      r15d, edx
       shr      rdx, 32
       mov      r14d, edx
       test     r14d, r14d
       je       G_M000_IG06
       cmp      r14d, dword ptr [rdi+0x18]
       jg       G_M000_IG06
       mov      r13, bword ptr [rdi+0x08]
       cmp      byte  ptr [r13+0x25], 0
       jne      G_M000_IG07
       cmp      dword ptr [r13+0x34], 0
       jne      G_M000_IG07
       add      r13, 40
       lea      r12, bword ptr [r13+0x08]
       mov      dword ptr [r12], r15d
       mov      dword ptr [rbp-0x2C], r14d
       mov      rsi, rbx
       mov      rdi, 0xADDR
       call     [CORINFO_HELP_ISINSTANCEOFCLASS]
       test     rax, rax
       jne      G_M000_IG09
       xor      edi, edi
       mov      dword ptr [r12], edi
       test     rbx, rbx
       je       G_M000_IG12
       mov      rdi, qword ptr [rbx]
       test     dword ptr [rdi], 0xADDR
       je       G_M000_IG11
       mov      esi, r15d
       and      esi, 0xADDR
       mov      r12d, esi
       mov      edi, dword ptr [rbx+0x08]
       cmp      edi, r12d
       jb       G_M000_IG10
       sub      edi, r12d
       cmp      edi, r14d
       jb       SHORT G_M000_IG10
       mov      rsi, rbx

G_M000_IG03:                ;; offset=0x00C4
       mov      rdi, r13
       call     CORINFO_HELP_CHECKED_ASSIGN_REF
       mov      dword ptr [r13+0x08], r12d
       mov      dword ptr [r13+0x0C], r14d

G_M000_IG04:                ;; offset=0x00D4
       mov      eax, 1

G_M000_IG05:                ;; offset=0x00D9
       add      rsp, 40
       pop      rbx
       pop      r12
       pop      r13
       pop      r14
       pop      r15
       pop      rbp
       ret

G_M000_IG06:                ;; offset=0x00E8
       mov      rdi, 0xADDR
       call     CORINFO_HELP_NEWSFAST
       mov      rbx, rax
       mov      rdi, rbx
       mov      rsi, 0xADDR
       call     [System.ArgumentOutOfRangeException:.ctor(System.String):this]
       mov      rdi, rbx
       call     CORINFO_HELP_THROW
       int3

G_M000_IG07:                ;; offset=0x0116
       xor      eax, eax

G_M000_IG08:                ;; offset=0x0118
       add      rsp, 40
       pop      rbx
       pop      r12
       pop      r13
       pop      r14
       pop      r15
       pop      rbp
       ret

G_M000_IG09:                ;; offset=0x0127
       mov      rdi, r13
       mov      rsi, rax
       call     CORINFO_HELP_CHECKED_ASSIGN_REF
       mov      ebx, dword ptr [rbp-0x2C]
       mov      dword ptr [r13+0x0C], ebx
       jmp      SHORT G_M000_IG04

G_M000_IG10:                ;; offset=0x013B
       mov      rdi, rbx
       mov      esi, r12d
       mov      edx, r14d
       call     [System.ThrowHelper:ThrowArraySegmentCtorValidationFailedExceptions(System.Array,int,int)]
       int3

G_M000_IG11:                ;; offset=0x014B
       lea      rsi, [rbp-0x40]
       mov      rdi, rbx
       mov      rax, qword ptr [rbx]
       mov      rax, qword ptr [rax+0x48]
       call     [rax]System.Buffers.MemoryManager`1[byte]:TryGetArray(byref):bool:this
       test     eax, eax
       je       SHORT G_M000_IG12
       mov      rsi, gword ptr [rbp-0x40]
       vxorps   xmm0, xmm0, xmm0
       vmovdqu  xmmword ptr [rbp-0x50], xmm0
       mov      edx, r15d
       add      edx, dword ptr [rbp-0x38]
       lea      rdi, [rbp-0x50]
       mov      ecx, r14d
       call     [System.ArraySegment`1[byte]:.ctor(byte[],int,int):this]
       mov      rsi, gword ptr [rbp-0x50]
       mov      r12d, dword ptr [rbp-0x48]
       mov      r14d, dword ptr [rbp-0x44]
       jmp      G_M000_IG03

G_M000_IG12:                ;; offset=0x0190
       mov      rdi, 0xADDR
       call     CORINFO_HELP_NEWSFAST
       mov      r13, rax
       mov      rdi, r13
       mov      rsi, 0xADDR
       mov      rdx, 0xADDR
       call     [System.ArgumentException:.ctor(System.String,System.String):this]
       mov      rdi, r13
       call     CORINFO_HELP_THROW
       int3

; Total bytes of code 456
; Assembly listing for method Rill.PendingWrite:Set(System.ReadOnlyMemory`1[byte]):this (Tier1)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; Tier1 code
; optimized code
; optimized using Synthesized PGO
; rbp based frame
; partially interruptible
; with Synthesized PGO: fgCalledCount is 24912
; 3 inlinees with PGO data; 13 single block inlinees; 0 inlinees without PGO data

G_M000_IG01:                ;; offset=0x0000
       push     rbp
       push     r15
       push     r14
       push     r13
       push     r12
       push     rbx
       sub      rsp, 40
       lea      rbp, [rsp+0x50]
       vxorps   xmm8, xmm8, xmm8
       vmovdqu  ymmword ptr [rbp-0x50], ymm8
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
       call     [CORINFO_HELP_ISINSTANCEOFCLASS]
       test     rax, rax
       jne      SHORT G_M000_IG05
       xor      edi, edi
       mov      dword ptr [r12], edi
       test     r15, r15
       je       G_M000_IG08
       mov      rdi, qword ptr [r15]
       test     dword ptr [rdi], 0xADDR
       je       SHORT G_M000_IG07
       mov      esi, r14d
       and      esi, 0xADDR
       mov      r12d, esi
       mov      edi, dword ptr [r15+0x08]
       cmp      edi, r12d
       jb       SHORT G_M000_IG06
       sub      edi, r12d
       cmp      edi, r13d
       jb       SHORT G_M000_IG06
       mov      rsi, r15

G_M000_IG03:                ;; offset=0x008B
       mov      rdi, rbx
       call     CORINFO_HELP_CHECKED_ASSIGN_REF
       mov      dword ptr [rbx+0x08], r12d
       mov      dword ptr [rbx+0x0C], r13d

G_M000_IG04:                ;; offset=0x009B
       add      rsp, 40
       pop      rbx
       pop      r12
       pop      r13
       pop      r14
       pop      r15
       pop      rbp
       ret

G_M000_IG05:                ;; offset=0x00AA
       mov      rdi, rbx
       mov      rsi, rax
       call     CORINFO_HELP_CHECKED_ASSIGN_REF
       mov      r15d, dword ptr [rbp-0x2C]
       mov      dword ptr [rbx+0x0C], r15d
       jmp      SHORT G_M000_IG04

G_M000_IG06:                ;; offset=0x00BF
       mov      rdi, r15
       mov      esi, r12d
       mov      edx, r13d
       call     [System.ThrowHelper:ThrowArraySegmentCtorValidationFailedExceptions(System.Array,int,int)]
       int3

G_M000_IG07:                ;; offset=0x00CF
       lea      rsi, [rbp-0x40]
       mov      rdi, r15
       mov      rax, qword ptr [r15]
       mov      rax, qword ptr [rax+0x48]
       call     [rax]System.Buffers.MemoryManager`1[byte]:TryGetArray(byref):bool:this
       test     eax, eax
       je       SHORT G_M000_IG08
       mov      rsi, gword ptr [rbp-0x40]
       vxorps   xmm0, xmm0, xmm0
       vmovdqu  xmmword ptr [rbp-0x50], xmm0
       mov      edx, r14d
       add      edx, dword ptr [rbp-0x38]
       lea      rdi, [rbp-0x50]
       mov      ecx, r13d
       call     [System.ArraySegment`1[byte]:.ctor(byte[],int,int):this]
       mov      rsi, gword ptr [rbp-0x50]
       mov      r12d, dword ptr [rbp-0x48]
       mov      r13d, dword ptr [rbp-0x44]
       jmp      G_M000_IG03

G_M000_IG08:                ;; offset=0x0114
       test     r13d, r13d
       jne      SHORT G_M000_IG09
       mov      rdi, 0xADDR
       call     CORINFO_HELP_GET_GCSTATIC_BASE
       mov      rdi, 0xADDR
       mov      rdi, gword ptr [rdi]
       mov      rsi, gword ptr [rdi+0x08]
       mov      r12d, dword ptr [rdi+0x10]
       mov      r13d, dword ptr [rdi+0x14]
       jmp      G_M000_IG03

G_M000_IG09:                ;; offset=0x0146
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

; Total bytes of code 382
; Assembly listing for method System.Runtime.InteropServices.MemoryMarshal:TryGetMemoryManager[byte,System.__Canon](System.ReadOnlyMemory`1[byte],byref,byref,byref):bool (Tier1)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; Tier1 code
; optimized code
; optimized using Dynamic PGO
; rsp based frame
; partially interruptible
; with Dynamic PGO: fgCalledCount is 24748
; 0 inlinees with PGO data; 1 single block inlinees; 0 inlinees without PGO data

G_M000_IG01:                ;; offset=0x0000
       push     r15
       push     r14
       push     r13
       push     rbx
       push     rax
       mov      qword ptr [rsp], rdi
       mov      r14, rcx
       mov      rbx, r8
       mov      r15, r9

G_M000_IG02:                ;; offset=0x0015
       mov      eax, edx
       shr      rdx, 32
       mov      dword ptr [rbx], eax
       mov      dword ptr [r15], edx
       mov      rdi, qword ptr [rdi+0x18]
       mov      rdi, qword ptr [rdi+0x08]
       call     CORINFO_HELP_ISINSTANCEOFANY
       mov      r13, rax
       mov      rdi, r14
       mov      rsi, r13
       call     CORINFO_HELP_CHECKED_ASSIGN_REF
       test     r13, r13
       jne      SHORT G_M000_IG05
       xor      eax, eax
       mov      dword ptr [rbx], eax

G_M000_IG03:                ;; offset=0x0044
       mov      dword ptr [r15], eax

G_M000_IG04:                ;; offset=0x0047
       add      rsp, 8
       pop      rbx
       pop      r13
       pop      r14
       pop      r15
       ret

G_M000_IG05:                ;; offset=0x0053
       mov      eax, 1

G_M000_IG06:                ;; offset=0x0058
       add      rsp, 8
       pop      rbx
       pop      r13
       pop      r14
       pop      r15
       ret

; Total bytes of code 100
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
