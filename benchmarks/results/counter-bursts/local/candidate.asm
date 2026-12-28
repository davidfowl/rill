RillAot_Rill_Samples_RealtimeState__Read 289 bytes
candidate/artifacts/peers/aot/RillAot:     file format elf64-x86-64
Disassembly of section __managedcode:
00000000000e3d30 <__managedcode+0xc5d0>:
   e3d30:	push   %rbp
   e3d31:	push   %rbx
   e3d32:	push   %rax
   e3d33:	lea    0x10(%rsp),%rbp
   e3d38:	mov    %rdi,%rbx
   e3d3b:	cmpb   $0x1,0x24(%rbx)
   e3d3f:	jne    e3d5e <__cxa_finalize@plt+0xdc31e>
   e3d41:	cmpb   $0x0,0x25(%rbx)
   e3d45:	jne    e3d5e <__cxa_finalize@plt+0xdc31e>
   e3d47:	cmp    $0x16,%edx
   e3d4a:	jl     e3d5e <__cxa_finalize@plt+0xdc31e>
   e3d4c:	movzwl (%rsi),%edi
   e3d4f:	ror    $0x8,%di
   e3d53:	movzwl %di,%edi
   e3d56:	cmp    $0x8290,%edi
   e3d5c:	je     e3d6c <__cxa_finalize@plt+0xdc32c>
   e3d5e:	mov    %rbx,%rdi
   e3d61:	add    $0x8,%rsp
   e3d65:	pop    %rbx
   e3d66:	pop    %rbp
   e3d67:	jmp    e3e60 <__cxa_finalize@plt+0xdc420>  # RillAot_Rill_Samples_RealtimeState__ReadFrame
   e3d6c:	cmp    $0x2c,%edx
   e3d6f:	jge    e3e3d <__cxa_finalize@plt+0xdc3fd>
   e3d75:	lea    0x2(%rsi),%rdi
   e3d79:	mov    (%rdi),%edi
   e3d7b:	bswap  %edi
   e3d7d:	mov    %rdi,%rax
   e3d80:	shl    $0x20,%rax
   e3d84:	add    %rdi,%rax
   e3d87:	lea    0x6(%rsi),%rdi
   e3d8b:	mov    (%rdi),%rdi
   e3d8e:	bswap  %rdi
   e3d91:	xor    %rax,%rdi
   e3d94:	add    $0xe,%rsi
   e3d98:	mov    (%rsi),%rsi
   e3d9b:	bswap  %rsi
   e3d9e:	xor    %rax,%rsi
   e3da1:	mov    0x18(%rbx),%rax
   e3da5:	lea    (%rax,%rsi,1),%rcx
   e3da9:	mov    0x10(%rbx),%rdx
   e3dad:	movabs $0x7fffffffffffffff,%r8
   e3db7:	cmp    %r8,%rdx
   e3dba:	je     e3e25 <__cxa_finalize@plt+0xdc3e5>
   e3dbc:	inc    %rdx
   e3dbf:	cmp    %rdx,%rdi
   e3dc2:	jne    e3e25 <__cxa_finalize@plt+0xdc3e5>
   e3dc4:	xor    %rcx,%rax
   e3dc7:	xor    %rcx,%rsi
   e3dca:	and    %rax,%rsi
   e3dcd:	jl     e3e25 <__cxa_finalize@plt+0xdc3e5>
   e3dcf:	mov    %rdi,0x10(%rbx)
   e3dd3:	mov    %rcx,0x18(%rbx)
   e3dd7:	mov    %rbx,%rdi
   e3dda:	mov    $0x81,%esi
   e3ddf:	call   e39f0 <__cxa_finalize@plt+0xdbfb0>  # RillAot_Rill_Samples_RealtimeState__Output
   e3de4:	test   %rax,%rax
   e3de7:	je     e3e4b <__cxa_finalize@plt+0xdc40b>
   e3de9:	cmpl   $0x12,0x8(%rax)
   e3ded:	jl     e3e4b <__cxa_finalize@plt+0xdc40b>
   e3def:	add    $0x10,%rax
   e3df3:	movw   $0x1082,(%rax)
   e3df8:	lea    0x2(%rax),%rcx
   e3dfc:	mov    0x10(%rbx),%rdx
   e3e00:	bswap  %rdx
   e3e03:	mov    %rdx,(%rcx)
   e3e06:	add    $0xa,%rax
   e3e0a:	mov    0x18(%rbx),%rcx
   e3e0e:	bswap  %rcx
   e3e11:	mov    %rcx,(%rax)
   e3e14:	movabs $0x1200000016,%rax
   e3e1e:	add    $0x8,%rsp
   e3e22:	pop    %rbx
   e3e23:	pop    %rbp
   e3e24:	ret
   e3e25:	mov    %rbx,%rdi
   e3e28:	mov    $0x16,%esi
   e3e2d:	mov    $0x3f0,%edx
   e3e32:	add    $0x8,%rsp
   e3e36:	pop    %rbx
   e3e37:	pop    %rbp
   e3e38:	jmp    e4070 <__cxa_finalize@plt+0xdc630>  # RillAot_Rill_Samples_RealtimeState__Fail
   e3e3d:	mov    %rbx,%rdi
   e3e40:	add    $0x8,%rsp
   e3e44:	pop    %rbx
   e3e45:	pop    %rbp
   e3e46:	jmp    e45e0 <__cxa_finalize@plt+0xdcba0>  # RillAot_Rill_Samples_RealtimeState__WriteBatch
   e3e4b:	call   103fd0 <__cxa_finalize@plt+0xfc590>  # S_P_CoreLib_System_ThrowHelper__ThrowArgumentOutOfRangeException
   e3e50:	int3
RillAot_Rill_Samples_RealtimeState__WriteBatch 419 bytes
candidate/artifacts/peers/aot/RillAot:     file format elf64-x86-64
Disassembly of section __managedcode:
00000000000e45e0 <__managedcode+0xce80>:
   e45e0:	push   %rbp
   e45e1:	push   %r15
   e45e3:	push   %r14
   e45e5:	push   %r13
   e45e7:	push   %r12
   e45e9:	push   %rbx
   e45ea:	push   %rax
   e45eb:	lea    0x30(%rsp),%rbp
   e45f0:	mov    %rdi,%rbx
   e45f3:	mov    %rsi,%r15
   e45f6:	mov    %edx,%r14d
   e45f9:	mov    %rbx,%rdi
   e45fc:	mov    $0x81,%esi
   e4601:	call   e39f0 <__cxa_finalize@plt+0xdbfb0>  # RillAot_Rill_Samples_RealtimeState__Output
   e4606:	test   %rax,%rax
   e4609:	je     e4777 <__cxa_finalize@plt+0xdcd37>
   e460f:	cmpl   $0x81,0x8(%rax)
   e4616:	jl     e4777 <__cxa_finalize@plt+0xdcd37>
   e461c:	add    $0x10,%rax
   e4620:	xor    %r13d,%r13d
   e4623:	xor    %r12d,%r12d
   e4626:	mov    %r14d,%edi
   e4629:	mov    %r13d,%esi
   e462c:	add    $0x16,%rsi
   e4630:	cmp    %rdi,%rsi
   e4633:	ja     e4777 <__cxa_finalize@plt+0xdcd37>
   e4639:	mov    %r13d,%esi
   e463c:	add    %r15,%rsi
   e463f:	lea    0x2(%rsi),%rdx
   e4643:	mov    (%rdx),%edx
   e4645:	bswap  %edx
   e4647:	mov    %rdx,%rcx
   e464a:	shl    $0x20,%rcx
   e464e:	add    %rdx,%rcx
   e4651:	lea    0x6(%rsi),%rdx
   e4655:	mov    (%rdx),%rdx
   e4658:	bswap  %rdx
   e465b:	xor    %rcx,%rdx
   e465e:	add    $0xe,%rsi
   e4662:	mov    (%rsi),%rsi
   e4665:	bswap  %rsi
   e4668:	xor    %rcx,%rsi
   e466b:	mov    %rsi,%rcx
   e466e:	add    0x18(%rbx),%rcx
   e4672:	movabs $0x7fffffffffffffff,%r8
   e467c:	cmp    %r8,0x10(%rbx)
   e4680:	je     e472d <__cxa_finalize@plt+0xdcced>
   e4686:	mov    0x10(%rbx),%r8
   e468a:	inc    %r8
   e468d:	cmp    %r8,%rdx
   e4690:	jne    e472d <__cxa_finalize@plt+0xdcced>
   e4696:	mov    %rcx,%r8
   e4699:	xor    0x18(%rbx),%r8
   e469d:	xor    %rcx,%rsi
   e46a0:	and    %r8,%rsi
   e46a3:	jl     e472d <__cxa_finalize@plt+0xdcced>
   e46a9:	mov    %rdx,0x10(%rbx)
   e46ad:	mov    %rcx,0x18(%rbx)
   e46b1:	mov    %r12d,%esi
   e46b4:	add    $0x12,%rsi
   e46b8:	cmp    $0x81,%rsi
   e46bf:	ja     e4777 <__cxa_finalize@plt+0xdcd37>
   e46c5:	mov    %r12d,%esi
   e46c8:	add    %rax,%rsi
   e46cb:	movw   $0x1082,(%rsi)
   e46d0:	lea    0x2(%rsi),%rdx
   e46d4:	mov    0x10(%rbx),%rcx
   e46d8:	bswap  %rcx
   e46db:	mov    %rcx,(%rdx)
   e46de:	add    $0xa,%rsi
   e46e2:	mov    0x18(%rbx),%rdx
   e46e6:	bswap  %rdx
   e46e9:	mov    %rdx,(%rsi)
   e46ec:	add    $0x16,%r13d
   e46f0:	add    $0x12,%r12d
   e46f4:	lea    0x12(%r12),%esi
   e46f9:	cmp    $0x81,%esi
   e46ff:	jg     e472d <__cxa_finalize@plt+0xdcced>
   e4701:	mov    %r14d,%esi
   e4704:	sub    %r13d,%esi
   e4707:	cmp    $0x16,%esi
   e470a:	jl     e472d <__cxa_finalize@plt+0xdcced>
   e470c:	cmp    %r14d,%r13d
   e470f:	ja     e4777 <__cxa_finalize@plt+0xdcd37>
   e4711:	mov    %r13d,%esi
   e4714:	add    %r15,%rsi
   e4717:	movzwl (%rsi),%esi
   e471a:	ror    $0x8,%si
   e471e:	movzwl %si,%esi
   e4721:	cmp    $0x8290,%esi
   e4727:	je     e4629 <__cxa_finalize@plt+0xdcbe9>
   e472d:	test   %r13d,%r13d
   e4730:	jne    e4752 <__cxa_finalize@plt+0xdcd12>
   e4732:	mov    %rbx,%rdi
   e4735:	mov    $0x16,%esi
   e473a:	mov    $0x3f0,%edx
   e473f:	add    $0x8,%rsp
   e4743:	pop    %rbx
   e4744:	pop    %r12
   e4746:	pop    %r13
   e4748:	pop    %r14
   e474a:	pop    %r15
   e474c:	pop    %rbp
   e474d:	jmp    e4070 <__cxa_finalize@plt+0xdc630>  # RillAot_Rill_Samples_RealtimeState__Fail
   e4752:	cmp    $0xffff,%r12d
   e4759:	ja     e477d <__cxa_finalize@plt+0xdcd3d>
   e475b:	mov    %r12d,%eax
   e475e:	shl    $0x20,%rax
   e4762:	mov    %r13d,%ecx
   e4765:	or     %rcx,%rax
   e4768:	add    $0x8,%rsp
   e476c:	pop    %rbx
   e476d:	pop    %r12
   e476f:	pop    %r13
   e4771:	pop    %r14
   e4773:	pop    %r15
   e4775:	pop    %rbp
   e4776:	ret
   e4777:	call   103fd0 <__cxa_finalize@plt+0xfc590>  # S_P_CoreLib_System_ThrowHelper__ThrowArgumentOutOfRangeException
   e477c:	int3
   e477d:	call   132970 <__cxa_finalize@plt+0x12af30>  # S_P_CoreLib_Internal_Runtime_CompilerHelpers_ThrowHelpers__ThrowOverflowException
   e4782:	int3
