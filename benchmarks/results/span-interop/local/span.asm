; Assembly listing for method Rill.Native:Write(nint,System.ReadOnlySpan`1[byte]):int (FullOpts)
; Emitting BLENDED_CODE for x64 + VEX + EVEX on Unix
; FullOpts code
; optimized code
; rbp based frame
; partially interruptible
; No PGO data
; 0 inlinees with PGO data; 2 single block inlinees; 0 inlinees without PGO data
G_M000_IG01:                ;; offset=0x0000
       push     rbp
       push     r15
       push     r14
       push     r13
       push     rbx
       vzeroupper
       lea      rbp, [rsp+0x20]
       mov      rbx, rdi
       mov      r15, rsi
       mov      r14d, edx
G_M000_IG02:                ;; offset=0x0019
       mov      edx, r14d
       mov      rdi, rbx
       mov      rsi, r15
       mov      ecx, 0x4000
       call     Rill.Native:send(nint,byref,nuint,int):int
       mov      r13d, eax
       test     r13d, r13d
       jge      SHORT G_M000_IG04
G_M000_IG03:                ;; offset=0x0034
       call     System.Runtime.InteropServices.Marshal:GetLastPInvokeError():int
       cmp      eax, 4
       je       SHORT G_M000_IG02
G_M000_IG04:                ;; offset=0x003E
       mov      eax, r13d
G_M000_IG05:                ;; offset=0x0041
       pop      rbx
       pop      r13
       pop      r14
       pop      r15
       pop      rbp
       ret
; Total bytes of code 74
