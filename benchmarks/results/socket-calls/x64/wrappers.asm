; binder Rill_Rill_Native__recv 256 bytes
d93d0: push %rbp
d93d1: push %r15
d93d3: push %r14
d93d5: push %r13
d93d7: push %r12
d93d9: push %rbx
d93da: sub $0x58,%rsp
d93de: lea 0x80(%rsp),%rbp
d93e6: mov %rdi,%rbx
d93e9: mov %rsi,%r15
d93ec: mov %rdx,%r14
d93ef: mov %ecx,%r13d
d93f2: lea 0x15d2a7(%rip),%rax # 2366a0
d93f9: cmpq $0x0,-0x8(%rax)
d93fe: jne d94ad
d9404: mov 0x138055(%rip),%r12 # 211460
d940b: test %r12,%r12
d940e: jne d941f
d9410: lea 0x138049(%rip),%rdi # 211460
d9417: call 1322d0 <S_P_CoreLib_Internal_Runtime_CompilerHelpers_InteropHelpers__ResolvePInvokeSlow>
d941c: mov %rax,%r12
d941f: xor %edi,%edi
d9421: call 2a710 <SystemNative_SetErrNo>
d9426: mov %rbx,%rdi
d9429: mov %rdi,-0x64(%rbp)
d942d: mov %r15,%rsi
d9430: mov %rsi,-0x6c(%rbp)
d9434: mov %r14,%rdx
d9437: mov %rdx,-0x74(%rbp)
d943b: mov %r13d,%ecx
d943e: mov %ecx,-0x5c(%rbp)
d9441: lea -0x50(%rbp),%rdi
d9445: call 42a00 <RhpPInvoke>
d944a: mov -0x64(%rbp),%rdi
d944e: mov -0x6c(%rbp),%rsi
d9452: mov -0x74(%rbp),%rdx
d9456: mov -0x5c(%rbp),%ecx
d9459: call *%r12
d945c: mov %eax,%ebx
d945e: lea -0x50(%rbp),%rdi
d9462: call 42a40 <RhpPInvokeReturn>
d9467: mov %fs:0x0,%rax
d9470: lea -0x108(%rax),%rax
d9477: mov (%rax),%r15
d947a: test %r15,%r15
d947d: je d94b7
d947f: mov %r15,-0x58(%rbp)
d9483: call 2a700 <SystemNative_GetErrNo>
d9488: mov -0x58(%rbp),%r15
d948c: mov %eax,0x80(%r15)
d9493: cmpl $0x0,0x140f8e(%rip) # 21a428
d949a: jne d94c9
d949c: mov %ebx,%eax
d949e: add $0x58,%rsp
d94a2: pop %rbx
d94a3: pop %r12
d94a5: pop %r13
d94a7: pop %r14
d94a9: pop %r15
d94ab: pop %rbp
d94ac: ret
d94ad: call 298ec <__GetNonGCStaticBase_Rill_Rill_Native>
d94b2: jmp d9404
d94b7: mov %rax,%rdi
d94ba: lea 0x579df(%rip),%rax # 130ea0 <S_P_CoreLib_Internal_Runtime_ThreadStatics__GetInlinedThreadStaticBaseSlow>
d94c1: call *%rax
d94c3: mov %rax,-0x58(%rbp)
d94c7: jmp d9483
d94c9: call 42980 <RhpGcPoll>
d94ce: jmp d949c
; binder Rill_Rill_Native__send 256 bytes
d94d0: push %rbp
d94d1: push %r15
d94d3: push %r14
d94d5: push %r13
d94d7: push %r12
d94d9: push %rbx
d94da: sub $0x58,%rsp
d94de: lea 0x80(%rsp),%rbp
d94e6: mov %rdi,%rbx
d94e9: mov %rsi,%r15
d94ec: mov %rdx,%r14
d94ef: mov %ecx,%r13d
d94f2: lea 0x15d1a7(%rip),%rax # 2366a0
d94f9: cmpq $0x0,-0x8(%rax)
d94fe: jne d95ad
d9504: mov 0x137fb5(%rip),%r12 # 2114c0
d950b: test %r12,%r12
d950e: jne d951f
d9510: lea 0x137fa9(%rip),%rdi # 2114c0
d9517: call 1322d0 <S_P_CoreLib_Internal_Runtime_CompilerHelpers_InteropHelpers__ResolvePInvokeSlow>
d951c: mov %rax,%r12
d951f: xor %edi,%edi
d9521: call 2a710 <SystemNative_SetErrNo>
d9526: mov %rbx,%rdi
d9529: mov %rdi,-0x64(%rbp)
d952d: mov %r15,%rsi
d9530: mov %rsi,-0x6c(%rbp)
d9534: mov %r14,%rdx
d9537: mov %rdx,-0x74(%rbp)
d953b: mov %r13d,%ecx
d953e: mov %ecx,-0x5c(%rbp)
d9541: lea -0x50(%rbp),%rdi
d9545: call 42a00 <RhpPInvoke>
d954a: mov -0x64(%rbp),%rdi
d954e: mov -0x6c(%rbp),%rsi
d9552: mov -0x74(%rbp),%rdx
d9556: mov -0x5c(%rbp),%ecx
d9559: call *%r12
d955c: mov %eax,%ebx
d955e: lea -0x50(%rbp),%rdi
d9562: call 42a40 <RhpPInvokeReturn>
d9567: mov %fs:0x0,%rax
d9570: lea -0x108(%rax),%rax
d9577: mov (%rax),%r15
d957a: test %r15,%r15
d957d: je d95b7
d957f: mov %r15,-0x58(%rbp)
d9583: call 2a700 <SystemNative_GetErrNo>
d9588: mov -0x58(%rbp),%r15
d958c: mov %eax,0x80(%r15)
d9593: cmpl $0x0,0x140e8e(%rip) # 21a428
d959a: jne d95c9
d959c: mov %ebx,%eax
d959e: add $0x58,%rsp
d95a2: pop %rbx
d95a3: pop %r12
d95a5: pop %r13
d95a7: pop %r14
d95a9: pop %r15
d95ab: pop %rbp
d95ac: ret
d95ad: call 298ec <__GetNonGCStaticBase_Rill_Rill_Native>
d95b2: jmp d9504
d95b7: mov %rax,%rdi
d95ba: lea 0x578df(%rip),%rax # 130ea0 <S_P_CoreLib_Internal_Runtime_ThreadStatics__GetInlinedThreadStaticBaseSlow>
d95c1: call *%rax
d95c3: mov %rax,-0x58(%rbp)
d95c7: jmp d9583
d95c9: call 42980 <RhpGcPoll>
d95ce: jmp d959c
; direct Rill_Rill_Native__recv 231 bytes
d93f0: push %rbp
d93f1: push %r15
d93f3: push %r14
d93f5: push %r13
d93f7: push %r12
d93f9: push %rbx
d93fa: sub $0x58,%rsp
d93fe: lea 0x80(%rsp),%rbp
d9406: mov %rdi,%rbx
d9409: mov %rsi,%r15
d940c: mov %rdx,%r14
d940f: mov %ecx,%r13d
d9412: lea 0x15d287(%rip),%rax # 2366a0
d9419: cmpq $0x0,-0x8(%rax)
d941e: jne d94b4
d9424: xor %edi,%edi
d9426: call 2a730 <SystemNative_SetErrNo>
d942b: mov %rbx,%rdi
d942e: mov %rdi,-0x64(%rbp)
d9432: mov %r15,%rsi
d9435: mov %rsi,-0x6c(%rbp)
d9439: mov %r14,%rdx
d943c: mov %rdx,-0x74(%rbp)
d9440: mov %r13d,%ecx
d9443: mov %ecx,-0x5c(%rbp)
d9446: lea -0x50(%rbp),%rdi
d944a: call 42a20 <RhpPInvoke>
d944f: mov -0x64(%rbp),%rdi
d9453: mov -0x6c(%rbp),%rsi
d9457: mov -0x74(%rbp),%rdx
d945b: mov -0x5c(%rbp),%ecx
d945e: call 7150 <recv@plt>
d9463: mov %eax,%ebx
d9465: lea -0x50(%rbp),%rdi
d9469: call 42a60 <RhpPInvokeReturn>
d946e: mov %fs:0x0,%rax
d9477: lea -0x108(%rax),%rax
d947e: mov (%rax),%r15
d9481: test %r15,%r15
d9484: je d94be
d9486: mov %r15,-0x58(%rbp)
d948a: call 2a720 <SystemNative_GetErrNo>
d948f: mov -0x58(%rbp),%r15
d9493: mov %eax,0x80(%r15)
d949a: cmpl $0x0,0x140f87(%rip) # 21a428
d94a1: jne d94d0
d94a3: mov %ebx,%eax
d94a5: add $0x58,%rsp
d94a9: pop %rbx
d94aa: pop %r12
d94ac: pop %r13
d94ae: pop %r14
d94b0: pop %r15
d94b2: pop %rbp
d94b3: ret
d94b4: call 2990c <__GetNonGCStaticBase_Rill_Rill_Native>
d94b9: jmp d9424
d94be: mov %rax,%rdi
d94c1: lea 0x579d8(%rip),%rax # 130ea0 <S_P_CoreLib_Internal_Runtime_ThreadStatics__GetInlinedThreadStaticBaseSlow>
d94c8: call *%rax
d94ca: mov %rax,-0x58(%rbp)
d94ce: jmp d948a
d94d0: call 429a0 <RhpGcPoll>
d94d5: jmp d94a3
; direct Rill_Rill_Native__send 231 bytes
d94e0: push %rbp
d94e1: push %r15
d94e3: push %r14
d94e5: push %r13
d94e7: push %r12
d94e9: push %rbx
d94ea: sub $0x58,%rsp
d94ee: lea 0x80(%rsp),%rbp
d94f6: mov %rdi,%rbx
d94f9: mov %rsi,%r15
d94fc: mov %rdx,%r14
d94ff: mov %ecx,%r13d
d9502: lea 0x15d197(%rip),%rax # 2366a0
d9509: cmpq $0x0,-0x8(%rax)
d950e: jne d95a4
d9514: xor %edi,%edi
d9516: call 2a730 <SystemNative_SetErrNo>
d951b: mov %rbx,%rdi
d951e: mov %rdi,-0x64(%rbp)
d9522: mov %r15,%rsi
d9525: mov %rsi,-0x6c(%rbp)
d9529: mov %r14,%rdx
d952c: mov %rdx,-0x74(%rbp)
d9530: mov %r13d,%ecx
d9533: mov %ecx,-0x5c(%rbp)
d9536: lea -0x50(%rbp),%rdi
d953a: call 42a20 <RhpPInvoke>
d953f: mov -0x64(%rbp),%rdi
d9543: mov -0x6c(%rbp),%rsi
d9547: mov -0x74(%rbp),%rdx
d954b: mov -0x5c(%rbp),%ecx
d954e: call 7210 <send@plt>
d9553: mov %eax,%ebx
d9555: lea -0x50(%rbp),%rdi
d9559: call 42a60 <RhpPInvokeReturn>
d955e: mov %fs:0x0,%rax
d9567: lea -0x108(%rax),%rax
d956e: mov (%rax),%r15
d9571: test %r15,%r15
d9574: je d95ae
d9576: mov %r15,-0x58(%rbp)
d957a: call 2a720 <SystemNative_GetErrNo>
d957f: mov -0x58(%rbp),%r15
d9583: mov %eax,0x80(%r15)
d958a: cmpl $0x0,0x140e97(%rip) # 21a428
d9591: jne d95c0
d9593: mov %ebx,%eax
d9595: add $0x58,%rsp
d9599: pop %rbx
d959a: pop %r12
d959c: pop %r13
d959e: pop %r14
d95a0: pop %r15
d95a2: pop %rbp
d95a3: ret
d95a4: call 2990c <__GetNonGCStaticBase_Rill_Rill_Native>
d95a9: jmp d9514
d95ae: mov %rax,%rdi
d95b1: lea 0x578e8(%rip),%rax # 130ea0 <S_P_CoreLib_Internal_Runtime_ThreadStatics__GetInlinedThreadStaticBaseSlow>
d95b8: call *%rax
d95ba: mov %rax,-0x58(%rbp)
d95be: jmp d957a
d95c0: call 429a0 <RhpGcPoll>
d95c5: jmp d9593
; bridge Rill_Rill_Native__rill_recv 136 bytes
d9430: push %rbp
d9431: push %r15
d9433: push %r14
d9435: push %r13
d9437: push %r12
d9439: push %rbx
d943a: sub $0x48,%rsp
d943e: lea 0x70(%rsp),%rbp
d9443: mov %rdi,%rbx
d9446: mov %rsi,%r15
d9449: mov %rdx,%r14
d944c: mov %ecx,%r13d
d944f: lea 0x15e24a(%rip),%rax # 2376a0
d9456: cmpq $0x0,-0x8(%rax)
d945b: jne d94b1
d945d: mov %rbx,%rdi
d9460: mov %rdi,-0x5c(%rbp)
d9464: mov %r15,%rsi
d9467: mov %rsi,-0x64(%rbp)
d946b: mov %r14,%rdx
d946e: mov %rdx,-0x6c(%rbp)
d9472: mov %r13d,%ecx
d9475: mov %ecx,-0x54(%rbp)
d9478: lea -0x50(%rbp),%rdi
d947c: call 42a60 <RhpPInvoke>
d9481: mov -0x5c(%rbp),%rdi
d9485: mov -0x64(%rbp),%rsi
d9489: mov -0x6c(%rbp),%rdx
d948d: mov -0x54(%rbp),%ecx
d9490: call 2a3f0 <rill_recv>
d9495: mov %eax,%ebx
d9497: lea -0x50(%rbp),%rdi
d949b: call 42aa0 <RhpPInvokeReturn>
d94a0: mov %ebx,%eax
d94a2: add $0x48,%rsp
d94a6: pop %rbx
d94a7: pop %r12
d94a9: pop %r13
d94ab: pop %r14
d94ad: pop %r15
d94af: pop %rbp
d94b0: ret
d94b1: call 2990c <__GetNonGCStaticBase_Rill_Rill_Native>
d94b6: jmp d945d
; bridge rill_recv 32 bytes
2a3f0: endbr64
2a3f4: sub $0x8,%rsp
2a3f8: call 7150 <recv@plt>
2a3fd: test %rax,%rax
2a400: jns 2a40b
2a402: call 7040 <__errno_location@plt>
2a407: mov (%rax),%eax
2a409: neg %eax
2a40b: add $0x8,%rsp
2a40f: ret
; bridge Rill_Rill_Native__rill_send 136 bytes
d94c0: push %rbp
d94c1: push %r15
d94c3: push %r14
d94c5: push %r13
d94c7: push %r12
d94c9: push %rbx
d94ca: sub $0x48,%rsp
d94ce: lea 0x70(%rsp),%rbp
d94d3: mov %rdi,%rbx
d94d6: mov %rsi,%r15
d94d9: mov %rdx,%r14
d94dc: mov %ecx,%r13d
d94df: lea 0x15e1ba(%rip),%rax # 2376a0
d94e6: cmpq $0x0,-0x8(%rax)
d94eb: jne d9541
d94ed: mov %rbx,%rdi
d94f0: mov %rdi,-0x5c(%rbp)
d94f4: mov %r15,%rsi
d94f7: mov %rsi,-0x64(%rbp)
d94fb: mov %r14,%rdx
d94fe: mov %rdx,-0x6c(%rbp)
d9502: mov %r13d,%ecx
d9505: mov %ecx,-0x54(%rbp)
d9508: lea -0x50(%rbp),%rdi
d950c: call 42a60 <RhpPInvoke>
d9511: mov -0x5c(%rbp),%rdi
d9515: mov -0x64(%rbp),%rsi
d9519: mov -0x6c(%rbp),%rdx
d951d: mov -0x54(%rbp),%ecx
d9520: call 2a410 <rill_send>
d9525: mov %eax,%ebx
d9527: lea -0x50(%rbp),%rdi
d952b: call 42aa0 <RhpPInvokeReturn>
d9530: mov %ebx,%eax
d9532: add $0x48,%rsp
d9536: pop %rbx
d9537: pop %r12
d9539: pop %r13
d953b: pop %r14
d953d: pop %r15
d953f: pop %rbp
d9540: ret
d9541: call 2990c <__GetNonGCStaticBase_Rill_Rill_Native>
d9546: jmp d94ed
; bridge rill_send 32 bytes
2a410: endbr64
2a414: sub $0x8,%rsp
2a418: call 7210 <send@plt>
2a41d: test %rax,%rax
2a420: jns 2a42b
2a422: call 7040 <__errno_location@plt>
2a427: mov (%rax),%eax
2a429: neg %eax
2a42b: add $0x8,%rsp
2a42f: ret
