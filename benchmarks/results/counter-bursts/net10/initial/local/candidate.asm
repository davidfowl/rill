RillAot_Rill_Samples_RealtimeState__Read 246 bytes
candidate/artifacts/peers/aot/RillAot:     file format elf64-x86-64
Disassembly of section __managedcode:
00000000000fa050 <__managedcode+0xc5f0>:
   fa050:	push   %rbp
   fa051:	push   %r15
   fa053:	push   %r14
   fa055:	push   %rbx
   fa056:	push   %rax
   fa057:	lea    0x20(%rsp),%rbp
   fa05c:	mov    %rdi,%rbx
   fa05f:	mov    %rsi,%r14
   fa062:	mov    %edx,%r15d
   fa065:	cmpb   $0x1,0x24(%rbx)
   fa069:	jne    fa08a <__cxa_finalize@plt+0xf265a>
   fa06b:	cmpb   $0x0,0x25(%rbx)
   fa06f:	jne    fa08a <__cxa_finalize@plt+0xf265a>
   fa071:	cmp    $0x16,%r15d
   fa075:	jl     fa08a <__cxa_finalize@plt+0xf265a>
   fa077:	movzwl (%r14),%esi
   fa07b:	ror    $0x8,%si
   fa07f:	movzwl %si,%esi
   fa082:	cmp    $0x8290,%esi
   fa088:	je     fa0a2 <__cxa_finalize@plt+0xf2672>
   fa08a:	mov    %r14,%rsi
   fa08d:	mov    %r15d,%edx
   fa090:	mov    %rbx,%rdi
   fa093:	add    $0x8,%rsp
   fa097:	pop    %rbx
   fa098:	pop    %r14
   fa09a:	pop    %r15
   fa09c:	pop    %rbp
   fa09d:	jmp    fa150 <__cxa_finalize@plt+0xf2720>  # RillAot_Rill_Samples_RealtimeState__ReadFrame
   fa0a2:	mov    %r14,%rsi
   fa0a5:	mov    %r15d,%edx
   fa0a8:	mov    %rbx,%rdi
   fa0ab:	call   fa8c0 <__cxa_finalize@plt+0xf2e90>  # RillAot_Rill_Samples_RealtimeState__ApplyFrame
   fa0b0:	test   %eax,%eax
   fa0b2:	je     fa124 <__cxa_finalize@plt+0xf26f4>
   fa0b4:	cmp    $0x2c,%r15d
   fa0b8:	jl     fa0d2 <__cxa_finalize@plt+0xf26a2>
   fa0ba:	mov    %r14,%rsi
   fa0bd:	mov    %r15d,%edx
   fa0c0:	mov    %rbx,%rdi
   fa0c3:	add    $0x8,%rsp
   fa0c7:	pop    %rbx
   fa0c8:	pop    %r14
   fa0ca:	pop    %r15
   fa0cc:	pop    %rbp
   fa0cd:	jmp    fa980 <__cxa_finalize@plt+0xf2f50>  # RillAot_Rill_Samples_RealtimeState__WriteBatch
   fa0d2:	mov    %rbx,%rdi
   fa0d5:	mov    $0x81,%esi
   fa0da:	call   f9d00 <__cxa_finalize@plt+0xf22d0>  # RillAot_Rill_Samples_RealtimeState__Output
   fa0df:	test   %rax,%rax
   fa0e2:	je     fa140 <__cxa_finalize@plt+0xf2710>
   fa0e4:	cmpl   $0x12,0x8(%rax)
   fa0e8:	jl     fa140 <__cxa_finalize@plt+0xf2710>
   fa0ea:	add    $0x10,%rax
   fa0ee:	movw   $0x1082,(%rax)
   fa0f3:	lea    0x2(%rax),%rcx
   fa0f7:	mov    0x10(%rbx),%rdx
   fa0fb:	bswap  %rdx
   fa0fe:	mov    %rdx,(%rcx)
   fa101:	add    $0xa,%rax
   fa105:	mov    0x18(%rbx),%rcx
   fa109:	bswap  %rcx
   fa10c:	mov    %rcx,(%rax)
   fa10f:	movabs $0x1200000016,%rax
   fa119:	add    $0x8,%rsp
   fa11d:	pop    %rbx
   fa11e:	pop    %r14
   fa120:	pop    %r15
   fa122:	pop    %rbp
   fa123:	ret
   fa124:	mov    %rbx,%rdi
   fa127:	mov    $0x16,%esi
   fa12c:	mov    $0x3f0,%edx
   fa131:	add    $0x8,%rsp
   fa135:	pop    %rbx
   fa136:	pop    %r14
   fa138:	pop    %r15
   fa13a:	pop    %rbp
   fa13b:	jmp    fa360 <__cxa_finalize@plt+0xf2930>  # RillAot_Rill_Samples_RealtimeState__Fail
   fa140:	call   1193d0 <__cxa_finalize@plt+0x1119a0>  # S_P_CoreLib_System_ThrowHelper__ThrowArgumentOutOfRangeException
   fa145:	int3
RillAot_Rill_Samples_RealtimeState__ApplyFrame 183 bytes
candidate/artifacts/peers/aot/RillAot:     file format elf64-x86-64
Disassembly of section __managedcode:
00000000000fa8c0 <__managedcode+0xce60>:
   fa8c0:	push   %rbp
   fa8c1:	mov    %rsp,%rbp
   fa8c4:	cmp    $0x2,%edx
   fa8c7:	jl     fa966 <__cxa_finalize@plt+0xf2f36>
   fa8cd:	lea    0x2(%rsi),%rax
   fa8d1:	lea    -0x2(%rdx),%ecx
   fa8d4:	cmp    $0x4,%ecx
   fa8d7:	jl     fa96c <__cxa_finalize@plt+0xf2f3c>
   fa8dd:	mov    (%rax),%eax
   fa8df:	bswap  %eax
   fa8e1:	mov    %rax,%rcx
   fa8e4:	shl    $0x20,%rcx
   fa8e8:	add    %rax,%rcx
   fa8eb:	cmp    $0x6,%edx
   fa8ee:	jl     fa966 <__cxa_finalize@plt+0xf2f36>
   fa8f0:	lea    0x6(%rsi),%rax
   fa8f4:	lea    -0x6(%rdx),%r8d
   fa8f8:	cmp    $0x8,%r8d
   fa8fc:	jl     fa96c <__cxa_finalize@plt+0xf2f3c>
   fa8fe:	mov    (%rax),%rax
   fa901:	bswap  %rax
   fa904:	xor    %rcx,%rax
   fa907:	cmp    $0xe,%edx
   fa90a:	jl     fa966 <__cxa_finalize@plt+0xf2f36>
   fa90c:	add    $0xe,%rsi
   fa910:	add    $0xfffffff2,%edx
   fa913:	cmp    $0x8,%edx
   fa916:	jl     fa96c <__cxa_finalize@plt+0xf2f3c>
   fa918:	mov    (%rsi),%rdx
   fa91b:	bswap  %rdx
   fa91e:	xor    %rdx,%rcx
   fa921:	mov    %rcx,%rdx
   fa924:	add    0x18(%rdi),%rdx
   fa928:	movabs $0x7fffffffffffffff,%rsi
   fa932:	cmp    %rsi,0x10(%rdi)
   fa936:	je     fa962 <__cxa_finalize@plt+0xf2f32>
   fa938:	mov    0x10(%rdi),%rsi
   fa93c:	inc    %rsi
   fa93f:	cmp    %rsi,%rax
   fa942:	jne    fa962 <__cxa_finalize@plt+0xf2f32>
   fa944:	mov    %rdx,%rsi
   fa947:	xor    0x18(%rdi),%rsi
   fa94b:	xor    %rdx,%rcx
   fa94e:	and    %rsi,%rcx
   fa951:	jl     fa962 <__cxa_finalize@plt+0xf2f32>
   fa953:	mov    %rax,0x10(%rdi)
   fa957:	mov    %rdx,0x18(%rdi)
   fa95b:	mov    $0x1,%eax
   fa960:	jmp    fa964 <__cxa_finalize@plt+0xf2f34>
   fa962:	xor    %eax,%eax
   fa964:	pop    %rbp
   fa965:	ret
   fa966:	call   1193d0 <__cxa_finalize@plt+0x1119a0>  # S_P_CoreLib_System_ThrowHelper__ThrowArgumentOutOfRangeException
   fa96b:	int3
   fa96c:	mov    $0x28,%edi
   fa971:	call   119680 <__cxa_finalize@plt+0x111c50>  # S_P_CoreLib_System_ThrowHelper__ThrowArgumentOutOfRangeException_0
   fa976:	int3
RillAot_Rill_Samples_RealtimeState__WriteBatch 469 bytes
candidate/artifacts/peers/aot/RillAot:     file format elf64-x86-64
Disassembly of section __managedcode:
00000000000fa980 <__managedcode+0xcf20>:
   fa980:	push   %rbp
   fa981:	push   %r15
   fa983:	push   %r14
   fa985:	push   %rbx
   fa986:	push   %rax
   fa987:	lea    0x20(%rsp),%rbp
   fa98c:	mov    %rdi,%rbx
   fa98f:	mov    %rsi,%r14
   fa992:	mov    %edx,%r15d
   fa995:	mov    %rbx,%rdi
   fa998:	mov    $0x81,%esi
   fa99d:	call   f9d00 <__cxa_finalize@plt+0xf22d0>  # RillAot_Rill_Samples_RealtimeState__Output
   fa9a2:	test   %rax,%rax
   fa9a5:	je     fab3e <__cxa_finalize@plt+0xf310e>
   fa9ab:	cmpl   $0x81,0x8(%rax)
   fa9b2:	jl     fab3e <__cxa_finalize@plt+0xf310e>
   fa9b8:	add    $0x10,%rax
   fa9bc:	movw   $0x1082,(%rax)
   fa9c1:	lea    0x2(%rax),%rdi
   fa9c5:	mov    0x10(%rbx),%rcx
   fa9c9:	bswap  %rcx
   fa9cc:	mov    %rcx,(%rdi)
   fa9cf:	lea    0xa(%rax),%rdi
   fa9d3:	mov    0x18(%rbx),%rcx
   fa9d7:	bswap  %rcx
   fa9da:	mov    %rcx,(%rdi)
   fa9dd:	mov    $0x16,%edi
   fa9e2:	mov    $0x12,%ecx
   fa9e7:	jmp    fab11 <__cxa_finalize@plt+0xf30e1>
   fa9ec:	mov    %r15d,%edx
   fa9ef:	sub    %edi,%edx
   fa9f1:	cmp    $0x16,%edx
   fa9f4:	jl     fab20 <__cxa_finalize@plt+0xf30f0>
   fa9fa:	cmp    %r15d,%edi
   fa9fd:	ja     fab3e <__cxa_finalize@plt+0xf310e>
   faa03:	mov    %edi,%esi
   faa05:	add    %r14,%rsi
   faa08:	movzwl (%rsi),%r8d
   faa0c:	ror    $0x8,%r8w
   faa11:	movzwl %r8w,%r8d
   faa15:	cmp    $0x8290,%r8d
   faa1c:	jne    fab20 <__cxa_finalize@plt+0xf30f0>
   faa22:	lea    0x2(%rsi),%r8
   faa26:	lea    -0x2(%rdx),%r9d
   faa2a:	cmp    $0x4,%r9d
   faa2e:	jl     fab44 <__cxa_finalize@plt+0xf3114>
   faa34:	mov    (%r8),%r8d
   faa37:	bswap  %r8d
   faa3a:	mov    %r8,%r9
   faa3d:	shl    $0x20,%r9
   faa41:	add    %r8,%r9
   faa44:	lea    0x6(%rsi),%r8
   faa48:	lea    -0x6(%rdx),%r10d
   faa4c:	cmp    $0x8,%r10d
   faa50:	jl     fab44 <__cxa_finalize@plt+0xf3114>
   faa56:	mov    (%r8),%r8
   faa59:	bswap  %r8
   faa5c:	xor    %r9,%r8
   faa5f:	add    $0xe,%rsi
   faa63:	add    $0xfffffff2,%edx
   faa66:	cmp    $0x8,%edx
   faa69:	jl     fab44 <__cxa_finalize@plt+0xf3114>
   faa6f:	mov    (%rsi),%rdx
   faa72:	bswap  %rdx
   faa75:	xor    %r9,%rdx
   faa78:	mov    0x18(%rbx),%rsi
   faa7c:	lea    (%rsi,%rdx,1),%r9
   faa80:	mov    0x10(%rbx),%r10
   faa84:	movabs $0x7fffffffffffffff,%r11
   faa8e:	cmp    %r11,%r10
   faa91:	je     fab20 <__cxa_finalize@plt+0xf30f0>
   faa97:	inc    %r10
   faa9a:	cmp    %r10,%r8
   faa9d:	jne    fab20 <__cxa_finalize@plt+0xf30f0>
   faaa3:	xor    %r9,%rsi
   faaa6:	xor    %r9,%rdx
   faaa9:	and    %rsi,%rdx
   faaac:	jl     fab20 <__cxa_finalize@plt+0xf30f0>
   faaae:	mov    %r8,0x10(%rbx)
   faab2:	mov    %r9,0x18(%rbx)
   faab6:	cmp    $0x81,%ecx
   faabc:	ja     fab3e <__cxa_finalize@plt+0xf310e>
   faac2:	mov    %ecx,%edx
   faac4:	add    %rax,%rdx
   faac7:	mov    $0x81,%esi
   faacc:	sub    %ecx,%esi
   faace:	cmp    $0x2,%esi
   faad1:	jb     fab44 <__cxa_finalize@plt+0xf3114>
   faad3:	movw   $0x1082,(%rdx)
   faad8:	lea    0x2(%rdx),%r8
   faadc:	lea    -0x2(%rsi),%r9d
   faae0:	mov    0x10(%rbx),%r10
   faae4:	bswap  %r10
   faae7:	cmp    $0x8,%r9d
   faaeb:	jb     fab44 <__cxa_finalize@plt+0xf3114>
   faaed:	mov    %r10,(%r8)
   faaf0:	cmp    $0xa,%esi
   faaf3:	jb     fab3e <__cxa_finalize@plt+0xf310e>
   faaf5:	add    $0xa,%rdx
   faaf9:	add    $0xfffffff6,%esi
   faafc:	mov    0x18(%rbx),%r8
   fab00:	bswap  %r8
   fab03:	cmp    $0x8,%esi
   fab06:	jb     fab44 <__cxa_finalize@plt+0xf3114>
   fab08:	mov    %r8,(%rdx)
   fab0b:	add    $0x16,%edi
   fab0e:	add    $0x12,%ecx
   fab11:	lea    0x12(%rcx),%edx
   fab14:	cmp    $0x81,%edx
   fab1a:	jle    fa9ec <__cxa_finalize@plt+0xf2fbc>
   fab20:	cmp    $0xffff,%ecx
   fab26:	ja     fab4f <__cxa_finalize@plt+0xf311f>
   fab28:	mov    %ecx,%eax
   fab2a:	shl    $0x20,%rax
   fab2e:	mov    %edi,%ecx
   fab30:	or     %rcx,%rax
   fab33:	add    $0x8,%rsp
   fab37:	pop    %rbx
   fab38:	pop    %r14
   fab3a:	pop    %r15
   fab3c:	pop    %rbp
   fab3d:	ret
   fab3e:	call   1193d0 <__cxa_finalize@plt+0x1119a0>  # S_P_CoreLib_System_ThrowHelper__ThrowArgumentOutOfRangeException
   fab43:	int3
   fab44:	mov    $0x28,%edi
   fab49:	call   119680 <__cxa_finalize@plt+0x111c50>  # S_P_CoreLib_System_ThrowHelper__ThrowArgumentOutOfRangeException_0
   fab4e:	int3
   fab4f:	call   147730 <__cxa_finalize@plt+0x13fd00>  # S_P_CoreLib_Internal_Runtime_CompilerHelpers_ThrowHelpers__ThrowOverflowException
   fab54:	int3
