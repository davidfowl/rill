RillAot_Rill_Samples_WebSocketFrame__Decode 178 bytes
RillAot:     file format elf64-x86-64
Disassembly of section __managedcode:
00000000000e3460 <__managedcode+0xbb20>:
   e3460:	push   %rbp
   e3461:	mov    %rsp,%rbp
   e3464:	cmp    %ecx,%esi
   e3466:	jg     e350c <__cxa_finalize@plt+0xdbaac>
   e346c:	mov    %esi,%ecx
   e346e:	xor    %eax,%eax
   e3470:	cmp    $0x10,%ecx
   e3473:	jl     e34b0 <__cxa_finalize@plt+0xdba50>
   e3475:	movd   %r8d,%xmm0
   e347a:	pshufd $0x0,%xmm0,%xmm0
   e347f:	mov    %ecx,%eax
   e3481:	shr    $0x4,%eax
   e3484:	xor    %r9d,%r9d
   e3487:	nopw   0x0(%rax,%rax,1)
   e3490:	mov    %r9,%r10
   e3493:	shl    $0x4,%r10
   e3497:	movups (%rdi,%r10,1),%xmm1
   e349c:	pxor   %xmm0,%xmm1
   e34a0:	movups %xmm1,(%rdx,%r10,1)
   e34a5:	inc    %r9d
   e34a8:	cmp    %eax,%r9d
   e34ab:	jl     e3490 <__cxa_finalize@plt+0xdba30>
   e34ad:	shl    $0x4,%eax
   e34b0:	cmp    %ecx,%eax
   e34b2:	je     e350a <__cxa_finalize@plt+0xdbaaa>
   e34b4:	mov    %ecx,%r9d
   e34b7:	shr    $0x2,%r9d
   e34bb:	mov    %r9d,%r10d
   e34be:	shr    $0x2,%eax
   e34c1:	cmp    %r10d,%eax
   e34c4:	jge    e34db <__cxa_finalize@plt+0xdba7b>
   e34c6:	mov    %eax,%r10d
   e34c9:	mov    %r8d,%r11d
   e34cc:	xor    (%rdi,%r10,4),%r11d
   e34d0:	mov    %r11d,(%rdx,%r10,4)
   e34d4:	inc    %eax
   e34d6:	cmp    %r9d,%eax
   e34d9:	jl     e34c6 <__cxa_finalize@plt+0xdba66>
   e34db:	lea    0x0(,%r9,4),%eax
   e34e3:	cmp    %ecx,%eax
   e34e5:	jge    e350a <__cxa_finalize@plt+0xdbaaa>
   e34e7:	mov    %eax,%r9d
   e34ea:	movzbl (%rdi,%r9,1),%r10d
   e34ef:	mov    %eax,%ecx
   e34f1:	and    $0x3,%ecx
   e34f4:	shl    $0x3,%ecx
   e34f7:	mov    %r8d,%r11d
   e34fa:	shr    %cl,%r11d
   e34fd:	xor    %r11d,%r10d
   e3500:	mov    %r10b,(%rdx,%r9,1)
   e3504:	inc    %eax
   e3506:	cmp    %esi,%eax
   e3508:	jl     e34e7 <__cxa_finalize@plt+0xdba87>
   e350a:	pop    %rbp
   e350b:	ret
   e350c:	call   104ef0 <__cxa_finalize@plt+0xfd490>  # S_P_CoreLib_System_ThrowHelper__ThrowArgumentOutOfRangeException
   e3511:	int3
