; binder Rill_Rill_Native__recv 256 bytes
d93b0: push %rbp
d93b1: push %r15
d93b3: push %r14
d93b5: push %r13
d93b7: push %r12
d93b9: push %rbx
d93ba: sub $0x58,%rsp
d93be: lea 0x80(%rsp),%rbp
d93c6: mov %rdi,%rbx
d93c9: mov %rsi,%r15
d93cc: mov %rdx,%r14
d93cf: mov %ecx,%r13d
d93d2: lea 0x15d2c7(%rip),%rax # 2366a0
d93d9: cmpq $0x0,-0x8(%rax)
d93de: jne d948d
d93e4: mov 0x138075(%rip),%r12 # 211460
d93eb: test %r12,%r12
d93ee: jne d93ff
d93f0: lea 0x138069(%rip),%rdi # 211460
d93f7: call 1322b0 <S_P_CoreLib_Internal_Runtime_CompilerHelpers_InteropHelpers__ResolvePInvokeSlow>
d93fc: mov %rax,%r12
d93ff: xor %edi,%edi
d9401: call 2a710 <SystemNative_SetErrNo>
d9406: mov %rbx,%rdi
d9409: mov %rdi,-0x64(%rbp)
d940d: mov %r15,%rsi
d9410: mov %rsi,-0x6c(%rbp)
d9414: mov %r14,%rdx
d9417: mov %rdx,-0x74(%rbp)
d941b: mov %r13d,%ecx
d941e: mov %ecx,-0x5c(%rbp)
d9421: lea -0x50(%rbp),%rdi
d9425: call 42a00 <RhpPInvoke>
d942a: mov -0x64(%rbp),%rdi
d942e: mov -0x6c(%rbp),%rsi
d9432: mov -0x74(%rbp),%rdx
d9436: mov -0x5c(%rbp),%ecx
d9439: call *%r12
d943c: mov %eax,%ebx
d943e: lea -0x50(%rbp),%rdi
d9442: call 42a40 <RhpPInvokeReturn>
d9447: mov %fs:0x0,%rax
d9450: lea -0x108(%rax),%rax
d9457: mov (%rax),%r15
d945a: test %r15,%r15
d945d: je d9497
d945f: mov %r15,-0x58(%rbp)
d9463: call 2a700 <SystemNative_GetErrNo>
d9468: mov -0x58(%rbp),%r15
d946c: mov %eax,0x80(%r15)
d9473: cmpl $0x0,0x140fae(%rip) # 21a428
d947a: jne d94a9
d947c: mov %ebx,%eax
d947e: add $0x58,%rsp
d9482: pop %rbx
d9483: pop %r12
d9485: pop %r13
d9487: pop %r14
d9489: pop %r15
d948b: pop %rbp
d948c: ret
d948d: call 298ec <__GetNonGCStaticBase_Rill_Rill_Native>
d9492: jmp d93e4
d9497: mov %rax,%rdi
d949a: lea 0x579df(%rip),%rax # 130e80 <S_P_CoreLib_Internal_Runtime_ThreadStatics__GetInlinedThreadStaticBaseSlow>
d94a1: call *%rax
d94a3: mov %rax,-0x58(%rbp)
d94a7: jmp d9463
d94a9: call 42980 <RhpGcPoll>
d94ae: jmp d947c
; binder Rill_Rill_Native__send 256 bytes
d94b0: push %rbp
d94b1: push %r15
d94b3: push %r14
d94b5: push %r13
d94b7: push %r12
d94b9: push %rbx
d94ba: sub $0x58,%rsp
d94be: lea 0x80(%rsp),%rbp
d94c6: mov %rdi,%rbx
d94c9: mov %rsi,%r15
d94cc: mov %rdx,%r14
d94cf: mov %ecx,%r13d
d94d2: lea 0x15d1c7(%rip),%rax # 2366a0
d94d9: cmpq $0x0,-0x8(%rax)
d94de: jne d958d
d94e4: mov 0x137fd5(%rip),%r12 # 2114c0
d94eb: test %r12,%r12
d94ee: jne d94ff
d94f0: lea 0x137fc9(%rip),%rdi # 2114c0
d94f7: call 1322b0 <S_P_CoreLib_Internal_Runtime_CompilerHelpers_InteropHelpers__ResolvePInvokeSlow>
d94fc: mov %rax,%r12
d94ff: xor %edi,%edi
d9501: call 2a710 <SystemNative_SetErrNo>
d9506: mov %rbx,%rdi
d9509: mov %rdi,-0x64(%rbp)
d950d: mov %r15,%rsi
d9510: mov %rsi,-0x6c(%rbp)
d9514: mov %r14,%rdx
d9517: mov %rdx,-0x74(%rbp)
d951b: mov %r13d,%ecx
d951e: mov %ecx,-0x5c(%rbp)
d9521: lea -0x50(%rbp),%rdi
d9525: call 42a00 <RhpPInvoke>
d952a: mov -0x64(%rbp),%rdi
d952e: mov -0x6c(%rbp),%rsi
d9532: mov -0x74(%rbp),%rdx
d9536: mov -0x5c(%rbp),%ecx
d9539: call *%r12
d953c: mov %eax,%ebx
d953e: lea -0x50(%rbp),%rdi
d9542: call 42a40 <RhpPInvokeReturn>
d9547: mov %fs:0x0,%rax
d9550: lea -0x108(%rax),%rax
d9557: mov (%rax),%r15
d955a: test %r15,%r15
d955d: je d9597
d955f: mov %r15,-0x58(%rbp)
d9563: call 2a700 <SystemNative_GetErrNo>
d9568: mov -0x58(%rbp),%r15
d956c: mov %eax,0x80(%r15)
d9573: cmpl $0x0,0x140eae(%rip) # 21a428
d957a: jne d95a9
d957c: mov %ebx,%eax
d957e: add $0x58,%rsp
d9582: pop %rbx
d9583: pop %r12
d9585: pop %r13
d9587: pop %r14
d9589: pop %r15
d958b: pop %rbp
d958c: ret
d958d: call 298ec <__GetNonGCStaticBase_Rill_Rill_Native>
d9592: jmp d94e4
d9597: mov %rax,%rdi
d959a: lea 0x578df(%rip),%rax # 130e80 <S_P_CoreLib_Internal_Runtime_ThreadStatics__GetInlinedThreadStaticBaseSlow>
d95a1: call *%rax
d95a3: mov %rax,-0x58(%rbp)
d95a7: jmp d9563
d95a9: call 42980 <RhpGcPoll>
d95ae: jmp d957c
; direct Rill_Rill_Native__recv 231 bytes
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
d93fe: jne d9494
d9404: xor %edi,%edi
d9406: call 2a730 <SystemNative_SetErrNo>
d940b: mov %rbx,%rdi
d940e: mov %rdi,-0x64(%rbp)
d9412: mov %r15,%rsi
d9415: mov %rsi,-0x6c(%rbp)
d9419: mov %r14,%rdx
d941c: mov %rdx,-0x74(%rbp)
d9420: mov %r13d,%ecx
d9423: mov %ecx,-0x5c(%rbp)
d9426: lea -0x50(%rbp),%rdi
d942a: call 42a20 <RhpPInvoke>
d942f: mov -0x64(%rbp),%rdi
d9433: mov -0x6c(%rbp),%rsi
d9437: mov -0x74(%rbp),%rdx
d943b: mov -0x5c(%rbp),%ecx
d943e: call 7150 <recv@plt>
d9443: mov %eax,%ebx
d9445: lea -0x50(%rbp),%rdi
d9449: call 42a60 <RhpPInvokeReturn>
d944e: mov %fs:0x0,%rax
d9457: lea -0x108(%rax),%rax
d945e: mov (%rax),%r15
d9461: test %r15,%r15
d9464: je d949e
d9466: mov %r15,-0x58(%rbp)
d946a: call 2a720 <SystemNative_GetErrNo>
d946f: mov -0x58(%rbp),%r15
d9473: mov %eax,0x80(%r15)
d947a: cmpl $0x0,0x140fa7(%rip) # 21a428
d9481: jne d94b0
d9483: mov %ebx,%eax
d9485: add $0x58,%rsp
d9489: pop %rbx
d948a: pop %r12
d948c: pop %r13
d948e: pop %r14
d9490: pop %r15
d9492: pop %rbp
d9493: ret
d9494: call 2990c <__GetNonGCStaticBase_Rill_Rill_Native>
d9499: jmp d9404
d949e: mov %rax,%rdi
d94a1: lea 0x579d8(%rip),%rax # 130e80 <S_P_CoreLib_Internal_Runtime_ThreadStatics__GetInlinedThreadStaticBaseSlow>
d94a8: call *%rax
d94aa: mov %rax,-0x58(%rbp)
d94ae: jmp d946a
d94b0: call 429a0 <RhpGcPoll>
d94b5: jmp d9483
; direct Rill_Rill_Native__send 231 bytes
d94c0: push %rbp
d94c1: push %r15
d94c3: push %r14
d94c5: push %r13
d94c7: push %r12
d94c9: push %rbx
d94ca: sub $0x58,%rsp
d94ce: lea 0x80(%rsp),%rbp
d94d6: mov %rdi,%rbx
d94d9: mov %rsi,%r15
d94dc: mov %rdx,%r14
d94df: mov %ecx,%r13d
d94e2: lea 0x15d1b7(%rip),%rax # 2366a0
d94e9: cmpq $0x0,-0x8(%rax)
d94ee: jne d9584
d94f4: xor %edi,%edi
d94f6: call 2a730 <SystemNative_SetErrNo>
d94fb: mov %rbx,%rdi
d94fe: mov %rdi,-0x64(%rbp)
d9502: mov %r15,%rsi
d9505: mov %rsi,-0x6c(%rbp)
d9509: mov %r14,%rdx
d950c: mov %rdx,-0x74(%rbp)
d9510: mov %r13d,%ecx
d9513: mov %ecx,-0x5c(%rbp)
d9516: lea -0x50(%rbp),%rdi
d951a: call 42a20 <RhpPInvoke>
d951f: mov -0x64(%rbp),%rdi
d9523: mov -0x6c(%rbp),%rsi
d9527: mov -0x74(%rbp),%rdx
d952b: mov -0x5c(%rbp),%ecx
d952e: call 7210 <send@plt>
d9533: mov %eax,%ebx
d9535: lea -0x50(%rbp),%rdi
d9539: call 42a60 <RhpPInvokeReturn>
d953e: mov %fs:0x0,%rax
d9547: lea -0x108(%rax),%rax
d954e: mov (%rax),%r15
d9551: test %r15,%r15
d9554: je d958e
d9556: mov %r15,-0x58(%rbp)
d955a: call 2a720 <SystemNative_GetErrNo>
d955f: mov -0x58(%rbp),%r15
d9563: mov %eax,0x80(%r15)
d956a: cmpl $0x0,0x140eb7(%rip) # 21a428
d9571: jne d95a0
d9573: mov %ebx,%eax
d9575: add $0x58,%rsp
d9579: pop %rbx
d957a: pop %r12
d957c: pop %r13
d957e: pop %r14
d9580: pop %r15
d9582: pop %rbp
d9583: ret
d9584: call 2990c <__GetNonGCStaticBase_Rill_Rill_Native>
d9589: jmp d94f4
d958e: mov %rax,%rdi
d9591: lea 0x578e8(%rip),%rax # 130e80 <S_P_CoreLib_Internal_Runtime_ThreadStatics__GetInlinedThreadStaticBaseSlow>
d9598: call *%rax
d959a: mov %rax,-0x58(%rbp)
d959e: jmp d955a
d95a0: call 429a0 <RhpGcPoll>
d95a5: jmp d9573
; bridge Rill_Rill_Native__rill_recv 136 bytes
d9410: push %rbp
d9411: push %r15
d9413: push %r14
d9415: push %r13
d9417: push %r12
d9419: push %rbx
d941a: sub $0x48,%rsp
d941e: lea 0x70(%rsp),%rbp
d9423: mov %rdi,%rbx
d9426: mov %rsi,%r15
d9429: mov %rdx,%r14
d942c: mov %ecx,%r13d
d942f: lea 0x15e26a(%rip),%rax # 2376a0
d9436: cmpq $0x0,-0x8(%rax)
d943b: jne d9491
d943d: mov %rbx,%rdi
d9440: mov %rdi,-0x5c(%rbp)
d9444: mov %r15,%rsi
d9447: mov %rsi,-0x64(%rbp)
d944b: mov %r14,%rdx
d944e: mov %rdx,-0x6c(%rbp)
d9452: mov %r13d,%ecx
d9455: mov %ecx,-0x54(%rbp)
d9458: lea -0x50(%rbp),%rdi
d945c: call 42a60 <RhpPInvoke>
d9461: mov -0x5c(%rbp),%rdi
d9465: mov -0x64(%rbp),%rsi
d9469: mov -0x6c(%rbp),%rdx
d946d: mov -0x54(%rbp),%ecx
d9470: call 2a3f0 <rill_recv>
d9475: mov %eax,%ebx
d9477: lea -0x50(%rbp),%rdi
d947b: call 42aa0 <RhpPInvokeReturn>
d9480: mov %ebx,%eax
d9482: add $0x48,%rsp
d9486: pop %rbx
d9487: pop %r12
d9489: pop %r13
d948b: pop %r14
d948d: pop %r15
d948f: pop %rbp
d9490: ret
d9491: call 2990c <__GetNonGCStaticBase_Rill_Rill_Native>
d9496: jmp d943d
; bridge rill_recv 32 bytes
2a3f0: sub $0x8,%rsp
2a3f4: call 7150 <recv@plt>
2a3f9: mov %eax,%edx
2a3fb: test %rax,%rax
2a3fe: jns 2a409
2a400: call 7040 <__errno_location@plt>
2a405: mov (%rax),%edx
2a407: neg %edx
2a409: mov %edx,%eax
2a40b: add $0x8,%rsp
2a40f: ret
; bridge Rill_Rill_Native__rill_send 136 bytes
d94a0: push %rbp
d94a1: push %r15
d94a3: push %r14
d94a5: push %r13
d94a7: push %r12
d94a9: push %rbx
d94aa: sub $0x48,%rsp
d94ae: lea 0x70(%rsp),%rbp
d94b3: mov %rdi,%rbx
d94b6: mov %rsi,%r15
d94b9: mov %rdx,%r14
d94bc: mov %ecx,%r13d
d94bf: lea 0x15e1da(%rip),%rax # 2376a0
d94c6: cmpq $0x0,-0x8(%rax)
d94cb: jne d9521
d94cd: mov %rbx,%rdi
d94d0: mov %rdi,-0x5c(%rbp)
d94d4: mov %r15,%rsi
d94d7: mov %rsi,-0x64(%rbp)
d94db: mov %r14,%rdx
d94de: mov %rdx,-0x6c(%rbp)
d94e2: mov %r13d,%ecx
d94e5: mov %ecx,-0x54(%rbp)
d94e8: lea -0x50(%rbp),%rdi
d94ec: call 42a60 <RhpPInvoke>
d94f1: mov -0x5c(%rbp),%rdi
d94f5: mov -0x64(%rbp),%rsi
d94f9: mov -0x6c(%rbp),%rdx
d94fd: mov -0x54(%rbp),%ecx
d9500: call 2a410 <rill_send>
d9505: mov %eax,%ebx
d9507: lea -0x50(%rbp),%rdi
d950b: call 42aa0 <RhpPInvokeReturn>
d9510: mov %ebx,%eax
d9512: add $0x48,%rsp
d9516: pop %rbx
d9517: pop %r12
d9519: pop %r13
d951b: pop %r14
d951d: pop %r15
d951f: pop %rbp
d9520: ret
d9521: call 2990c <__GetNonGCStaticBase_Rill_Rill_Native>
d9526: jmp d94cd
; bridge rill_send 32 bytes
2a410: sub $0x8,%rsp
2a414: call 7210 <send@plt>
2a419: mov %eax,%edx
2a41b: test %rax,%rax
2a41e: jns 2a429
2a420: call 7040 <__errno_location@plt>
2a425: mov (%rax),%edx
2a427: neg %edx
2a429: mov %edx,%eax
2a42b: add $0x8,%rsp
2a42f: ret
