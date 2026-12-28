; Assembly listing for method Rill.Samples.WebSocketFrame:Decode(System.ReadOnlySpan`1[byte],System.Span`1[byte],uint) (FullOpts)
; Emitting BLENDED_CODE for x64 + VEX on Unix
; FullOpts code
; optimized code
; rbp based frame
; fully interruptible
; No PGO data
; 1 inlinees with PGO data; 8 single block inlinees; 4 inlinees without PGO data
G_M000_IG01:                ;; offset=0x0000
       push     rbp
       mov      rbp, rsp
G_M000_IG02:                ;; offset=0x0004
       cmp      esi, ecx
       jg       G_M000_IG12
       mov      ecx, esi
       xor      eax, eax
       cmp      ecx, 32
       jl       SHORT G_M000_IG06
G_M000_IG03:                ;; offset=0x0015
       vmovd    xmm0, r8d
       vpbroadcastd ymm0, ymm0
       mov      eax, ecx
       shr      eax, 5
       xor      r9d, r9d
       align    [9 bytes for IG04]
G_M000_IG04:                ;; offset=0x0030
       mov      r10, r9
       shl      r10, 5
       vpxor    ymm1, ymm0, ymmword ptr [rdi+r10]
       vmovups  ymmword ptr [rdx+r10], ymm1
       inc      r9d
       cmp      r9d, eax
       jl       SHORT G_M000_IG04
G_M000_IG05:                ;; offset=0x004B
       shl      eax, 5
G_M000_IG06:                ;; offset=0x004E
       cmp      eax, ecx
       je       SHORT G_M000_IG11
G_M000_IG07:                ;; offset=0x0052
       mov      r9d, ecx
       shr      r9d, 2
       mov      r10d, r9d
       shr      eax, 2
       cmp      eax, r10d
       jge      SHORT G_M000_IG09
       align    [0 bytes for IG08]
G_M000_IG08:                ;; offset=0x0064
       mov      r10d, eax
       mov      r11d, r8d
       xor      r11d, dword ptr [rdi+4*r10]
       mov      dword ptr [rdx+4*r10], r11d
       inc      eax
       cmp      eax, r9d
       jl       SHORT G_M000_IG08
G_M000_IG09:                ;; offset=0x0079
       lea      eax, [4*r9]
       cmp      eax, ecx
       jge      SHORT G_M000_IG11
       align    [0 bytes for IG10]
G_M000_IG10:                ;; offset=0x0085
       mov      ecx, eax
       movzx    r9, byte  ptr [rdi+rcx]
       mov      r10d, eax
       and      r10d, 3
       shl      r10d, 3
       shrx     r10d, r8d, r10d
       xor      r9d, r10d
       mov      byte  ptr [rdx+rcx], r9b
       inc      eax
       cmp      eax, esi
       jl       SHORT G_M000_IG10
G_M000_IG11:                ;; offset=0x00A9
       vzeroupper
       pop      rbp
       ret
G_M000_IG12:                ;; offset=0x00AE
       call     [System.ThrowHelper:ThrowArgumentOutOfRangeException()]
       int3
; Total bytes of code 181
