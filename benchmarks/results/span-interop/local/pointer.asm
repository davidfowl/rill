; Assembly listing for method Rill.Native:Write(nint,System.ReadOnlySpan`1[byte]):int (FullOpts)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; FullOpts code
; optimized code
; rbp based frame
; partially interruptible
; No PGO data
; 1 inlinees with PGO data; 1 single block inlinees; 0 inlinees without PGO data
G_M000_IG01:                ;; offset=0x0000
       push     rbp
       push     r15
       push     r14
       push     r13
       push     rbx
       sub      rsp, 16
       vzeroupper
       lea      rbp, [rsp+0x30]
       xor      eax, eax
       mov      qword ptr [rbp-0x28], rax
       mov      rbx, rdi
G_M000_IG02:                ;; offset=0x001D
       xor      r15, r15
       test     edx, edx
       cmovne   r15, rsi
       mov      bword ptr [rbp-0x28], r15
       mov      r14d, edx
       mov      rdx, r14
       mov      rdi, rbx
       mov      rsi, r15
       mov      ecx, 0x4000
       call     Rill.Native:send(nint,ptr,nuint,int):int
       mov      r13d, eax
       test     r13d, r13d
       jge      SHORT G_M000_IG04
G_M000_IG03:                ;; offset=0x0048
       call     System.Runtime.InteropServices.Marshal:GetLastPInvokeError():int
       cmp      eax, 4
       jne      SHORT G_M000_IG04
       mov      rdx, r14
       mov      rdi, rbx
       mov      rsi, r15
       mov      ecx, 0x4000
       call     Rill.Native:send(nint,ptr,nuint,int):int
       mov      r13d, eax
       test     r13d, r13d
       jl       SHORT G_M000_IG03
G_M000_IG04:                ;; offset=0x006D
       mov      eax, r13d
G_M000_IG05:                ;; offset=0x0070
       add      rsp, 16
       pop      rbx
       pop      r13
       pop      r14
       pop      r15
       pop      rbp
       ret
; Total bytes of code 125
