RillAot_Rill_Samples_RealtimeState__Read 102 bytes
baseline/artifacts/peers/aot/RillAot:     file format elf64-x86-64
Disassembly of section __managedcode:
00000000000e3d30 <__managedcode+0xc5d0>:
   e3d30:	push   %rbp
   e3d31:	mov    %rsp,%rbp
   e3d34:	cmpb   $0x1,0x24(%rdi)
   e3d38:	jne    e3d56 <__cxa_finalize@plt+0xdc316>
   e3d3a:	cmpb   $0x0,0x25(%rdi)
   e3d3e:	jne    e3d56 <__cxa_finalize@plt+0xdc316>
   e3d40:	cmp    $0x16,%edx
   e3d43:	jl     e3d56 <__cxa_finalize@plt+0xdc316>
   e3d45:	movzwl (%rsi),%eax
   e3d48:	ror    $0x8,%ax
   e3d4c:	movzwl %ax,%eax
   e3d4f:	cmp    $0x8290,%eax
   e3d54:	je     e3d5c <__cxa_finalize@plt+0xdc31c>
   e3d56:	pop    %rbp
   e3d57:	jmp    e3da0 <__cxa_finalize@plt+0xdc360>  # RillAot_Rill_Samples_RealtimeState__ReadFrame
   e3d5c:	lea    0x2(%rsi),%rcx
   e3d60:	mov    (%rcx),%ecx
   e3d62:	bswap  %ecx
   e3d64:	mov    %rcx,%rdx
   e3d67:	shl    $0x20,%rdx
   e3d6b:	add    %rcx,%rdx
   e3d6e:	mov    %rdx,%rcx
   e3d71:	lea    0x6(%rsi),%rdx
   e3d75:	mov    (%rdx),%rdx
   e3d78:	bswap  %rdx
   e3d7b:	xor    %rcx,%rdx
   e3d7e:	add    $0xe,%rsi
   e3d82:	mov    (%rsi),%rsi
   e3d85:	bswap  %rsi
   e3d88:	xor    %rsi,%rcx
   e3d8b:	mov    $0x16,%esi
   e3d90:	pop    %rbp
   e3d91:	jmp    e44a0 <__cxa_finalize@plt+0xdca60>  # RillAot_Rill_Samples_RealtimeState__Update
RillAot_Rill_Samples_RealtimeState__Update 181 bytes
baseline/artifacts/peers/aot/RillAot:     file format elf64-x86-64
Disassembly of section __managedcode:
00000000000e44a0 <__managedcode+0xcd40>:
   e44a0:	push   %rbp
   e44a1:	push   %r15
   e44a3:	push   %rbx
   e44a4:	lea    0x10(%rsp),%rbp
   e44a9:	mov    %rdi,%rbx
   e44ac:	mov    %esi,%r15d
   e44af:	mov    %rcx,%rdi
   e44b2:	add    0x18(%rbx),%rdi
   e44b6:	movabs $0x7fffffffffffffff,%rsi
   e44c0:	cmp    %rsi,0x10(%rbx)
   e44c4:	je     e453b <__cxa_finalize@plt+0xdcafb>
   e44c6:	mov    0x10(%rbx),%rsi
   e44ca:	inc    %rsi
   e44cd:	cmp    %rsi,%rdx
   e44d0:	jne    e453b <__cxa_finalize@plt+0xdcafb>
   e44d2:	mov    %rdi,%rsi
   e44d5:	xor    0x18(%rbx),%rsi
   e44d9:	xor    %rdi,%rcx
   e44dc:	and    %rcx,%rsi
   e44df:	jl     e453b <__cxa_finalize@plt+0xdcafb>
   e44e1:	mov    %rdx,0x10(%rbx)
   e44e5:	mov    %rdi,0x18(%rbx)
   e44e9:	mov    %rbx,%rdi
   e44ec:	mov    $0x81,%esi
   e44f1:	call   e39f0 <__cxa_finalize@plt+0xdbfb0>  # RillAot_Rill_Samples_RealtimeState__Output
   e44f6:	test   %rax,%rax
   e44f9:	je     e454f <__cxa_finalize@plt+0xdcb0f>
   e44fb:	cmpl   $0x12,0x8(%rax)
   e44ff:	jl     e454f <__cxa_finalize@plt+0xdcb0f>
   e4501:	add    $0x10,%rax
   e4505:	movw   $0x1082,(%rax)
   e450a:	lea    0x2(%rax),%rcx
   e450e:	mov    0x10(%rbx),%rdx
   e4512:	bswap  %rdx
   e4515:	mov    %rdx,(%rcx)
   e4518:	add    $0xa,%rax
   e451c:	mov    0x18(%rbx),%rcx
   e4520:	bswap  %rcx
   e4523:	mov    %rcx,(%rax)
   e4526:	movabs $0x1200000000,%rax
   e4530:	mov    %r15d,%ecx
   e4533:	or     %rcx,%rax
   e4536:	pop    %rbx
   e4537:	pop    %r15
   e4539:	pop    %rbp
   e453a:	ret
   e453b:	mov    %rbx,%rdi
   e453e:	mov    %r15d,%esi
   e4541:	mov    $0x3f0,%edx
   e4546:	pop    %rbx
   e4547:	pop    %r15
   e4549:	pop    %rbp
   e454a:	jmp    e3fb0 <__cxa_finalize@plt+0xdc570>  # RillAot_Rill_Samples_RealtimeState__Fail
   e454f:	call   103db0 <__cxa_finalize@plt+0xfc370>  # S_P_CoreLib_System_ThrowHelper__ThrowArgumentOutOfRangeException
   e4554:	int3
