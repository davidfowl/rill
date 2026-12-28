RillAot_Rill_Samples_RealtimeState__Read 142 bytes
baseline/artifacts/peers/aot/RillAot:     file format elf64-x86-64
Disassembly of section __managedcode:
00000000000fa050 <__managedcode+0xc5f0>:
   fa050:	push   %rbp
   fa051:	mov    %rsp,%rbp
   fa054:	cmpb   $0x1,0x24(%rdi)
   fa058:	jne    fa076 <__cxa_finalize@plt+0xf2646>
   fa05a:	cmpb   $0x0,0x25(%rdi)
   fa05e:	jne    fa076 <__cxa_finalize@plt+0xf2646>
   fa060:	cmp    $0x16,%edx
   fa063:	jl     fa076 <__cxa_finalize@plt+0xf2646>
   fa065:	movzwl (%rsi),%eax
   fa068:	ror    $0x8,%ax
   fa06c:	movzwl %ax,%eax
   fa06f:	cmp    $0x8290,%eax
   fa074:	je     fa07c <__cxa_finalize@plt+0xf264c>
   fa076:	pop    %rbp
   fa077:	jmp    fa0e0 <__cxa_finalize@plt+0xf26b0>  # RillAot_Rill_Samples_RealtimeState__ReadFrame
   fa07c:	lea    0x2(%rsi),%rcx
   fa080:	lea    -0x2(%rdx),%eax
   fa083:	cmp    $0x4,%eax
   fa086:	jl     fa0d3 <__cxa_finalize@plt+0xf26a3>
   fa088:	mov    (%rcx),%ecx
   fa08a:	bswap  %ecx
   fa08c:	mov    %rcx,%rax
   fa08f:	shl    $0x20,%rax
   fa093:	add    %rcx,%rax
   fa096:	mov    %rax,%rcx
   fa099:	lea    0x6(%rsi),%rax
   fa09d:	lea    -0x6(%rdx),%r8d
   fa0a1:	cmp    $0x8,%r8d
   fa0a5:	jl     fa0d3 <__cxa_finalize@plt+0xf26a3>
   fa0a7:	mov    (%rax),%rax
   fa0aa:	bswap  %rax
   fa0ad:	xor    %rcx,%rax
   fa0b0:	add    $0xe,%rsi
   fa0b4:	add    $0xfffffff2,%edx
   fa0b7:	cmp    $0x8,%edx
   fa0ba:	jl     fa0d3 <__cxa_finalize@plt+0xf26a3>
   fa0bc:	mov    (%rsi),%rdx
   fa0bf:	bswap  %rdx
   fa0c2:	xor    %rdx,%rcx
   fa0c5:	mov    %rax,%rdx
   fa0c8:	mov    $0x16,%esi
   fa0cd:	pop    %rbp
   fa0ce:	jmp    fa7e0 <__cxa_finalize@plt+0xf2db0>  # RillAot_Rill_Samples_RealtimeState__Update
   fa0d3:	mov    $0x28,%edi
   fa0d8:	call   1193c0 <__cxa_finalize@plt+0x111990>  # S_P_CoreLib_System_ThrowHelper__ThrowArgumentOutOfRangeException_0
   fa0dd:	int3
RillAot_Rill_Samples_RealtimeState__Update 181 bytes
baseline/artifacts/peers/aot/RillAot:     file format elf64-x86-64
Disassembly of section __managedcode:
00000000000fa7e0 <__managedcode+0xcd80>:
   fa7e0:	push   %rbp
   fa7e1:	push   %r15
   fa7e3:	push   %rbx
   fa7e4:	lea    0x10(%rsp),%rbp
   fa7e9:	mov    %rdi,%rbx
   fa7ec:	mov    %esi,%r15d
   fa7ef:	mov    %rcx,%rdi
   fa7f2:	add    0x18(%rbx),%rdi
   fa7f6:	movabs $0x7fffffffffffffff,%rsi
   fa800:	cmp    %rsi,0x10(%rbx)
   fa804:	je     fa87b <__cxa_finalize@plt+0xf2e4b>
   fa806:	mov    0x10(%rbx),%rsi
   fa80a:	inc    %rsi
   fa80d:	cmp    %rsi,%rdx
   fa810:	jne    fa87b <__cxa_finalize@plt+0xf2e4b>
   fa812:	mov    %rdi,%rsi
   fa815:	xor    0x18(%rbx),%rsi
   fa819:	xor    %rdi,%rcx
   fa81c:	and    %rcx,%rsi
   fa81f:	jl     fa87b <__cxa_finalize@plt+0xf2e4b>
   fa821:	mov    %rdx,0x10(%rbx)
   fa825:	mov    %rdi,0x18(%rbx)
   fa829:	mov    %rbx,%rdi
   fa82c:	mov    $0x81,%esi
   fa831:	call   f9d00 <__cxa_finalize@plt+0xf22d0>  # RillAot_Rill_Samples_RealtimeState__Output
   fa836:	test   %rax,%rax
   fa839:	je     fa88f <__cxa_finalize@plt+0xf2e5f>
   fa83b:	cmpl   $0x12,0x8(%rax)
   fa83f:	jl     fa88f <__cxa_finalize@plt+0xf2e5f>
   fa841:	add    $0x10,%rax
   fa845:	movw   $0x1082,(%rax)
   fa84a:	lea    0x2(%rax),%rcx
   fa84e:	mov    0x10(%rbx),%rdx
   fa852:	bswap  %rdx
   fa855:	mov    %rdx,(%rcx)
   fa858:	add    $0xa,%rax
   fa85c:	mov    0x18(%rbx),%rcx
   fa860:	bswap  %rcx
   fa863:	mov    %rcx,(%rax)
   fa866:	movabs $0x1200000000,%rax
   fa870:	mov    %r15d,%ecx
   fa873:	or     %rcx,%rax
   fa876:	pop    %rbx
   fa877:	pop    %r15
   fa879:	pop    %rbp
   fa87a:	ret
   fa87b:	mov    %rbx,%rdi
   fa87e:	mov    %r15d,%esi
   fa881:	mov    $0x3f0,%edx
   fa886:	pop    %rbx
   fa887:	pop    %r15
   fa889:	pop    %rbp
   fa88a:	jmp    fa2f0 <__cxa_finalize@plt+0xf28c0>  # RillAot_Rill_Samples_RealtimeState__Fail
   fa88f:	call   119110 <__cxa_finalize@plt+0x1116e0>  # S_P_CoreLib_System_ThrowHelper__ThrowArgumentOutOfRangeException
   fa894:	int3
