RillAot_Rill_Samples_RealtimeState__Read 289 bytes
candidate/artifacts/peers/aot/RillAot:     file format elf64-x86-64
Disassembly of section __managedcode:
00000000000fa050 <__managedcode+0xc5f0>:
   fa050:	push   %rbp
   fa051:	push   %rbx
   fa052:	push   %rax
   fa053:	lea    0x10(%rsp),%rbp
   fa058:	mov    %rdi,%rbx
   fa05b:	cmpb   $0x1,0x24(%rbx)
   fa05f:	jne    fa07e <__cxa_finalize@plt+0xf264e>
   fa061:	cmpb   $0x0,0x25(%rbx)
   fa065:	jne    fa07e <__cxa_finalize@plt+0xf264e>
   fa067:	cmp    $0x16,%edx
   fa06a:	jl     fa07e <__cxa_finalize@plt+0xf264e>
   fa06c:	movzwl (%rsi),%edi
   fa06f:	ror    $0x8,%di
   fa073:	movzwl %di,%edi
   fa076:	cmp    $0x8290,%edi
   fa07c:	je     fa08c <__cxa_finalize@plt+0xf265c>
   fa07e:	mov    %rbx,%rdi
   fa081:	add    $0x8,%rsp
   fa085:	pop    %rbx
   fa086:	pop    %rbp
   fa087:	jmp    fa180 <__cxa_finalize@plt+0xf2750>  # RillAot_Rill_Samples_RealtimeState__ReadFrame
   fa08c:	cmp    $0x2c,%edx
   fa08f:	jge    fa15d <__cxa_finalize@plt+0xf272d>
   fa095:	lea    0x2(%rsi),%rdi
   fa099:	mov    (%rdi),%edi
   fa09b:	bswap  %edi
   fa09d:	mov    %rdi,%rax
   fa0a0:	shl    $0x20,%rax
   fa0a4:	add    %rdi,%rax
   fa0a7:	lea    0x6(%rsi),%rdi
   fa0ab:	mov    (%rdi),%rdi
   fa0ae:	bswap  %rdi
   fa0b1:	xor    %rax,%rdi
   fa0b4:	add    $0xe,%rsi
   fa0b8:	mov    (%rsi),%rsi
   fa0bb:	bswap  %rsi
   fa0be:	xor    %rax,%rsi
   fa0c1:	mov    0x18(%rbx),%rax
   fa0c5:	lea    (%rax,%rsi,1),%rcx
   fa0c9:	mov    0x10(%rbx),%rdx
   fa0cd:	movabs $0x7fffffffffffffff,%r8
   fa0d7:	cmp    %r8,%rdx
   fa0da:	je     fa145 <__cxa_finalize@plt+0xf2715>
   fa0dc:	inc    %rdx
   fa0df:	cmp    %rdx,%rdi
   fa0e2:	jne    fa145 <__cxa_finalize@plt+0xf2715>
   fa0e4:	xor    %rcx,%rax
   fa0e7:	xor    %rcx,%rsi
   fa0ea:	and    %rax,%rsi
   fa0ed:	jl     fa145 <__cxa_finalize@plt+0xf2715>
   fa0ef:	mov    %rdi,0x10(%rbx)
   fa0f3:	mov    %rcx,0x18(%rbx)
   fa0f7:	mov    %rbx,%rdi
   fa0fa:	mov    $0x81,%esi
   fa0ff:	call   f9d00 <__cxa_finalize@plt+0xf22d0>  # RillAot_Rill_Samples_RealtimeState__Output
   fa104:	test   %rax,%rax
   fa107:	je     fa16b <__cxa_finalize@plt+0xf273b>
   fa109:	cmpl   $0x12,0x8(%rax)
   fa10d:	jl     fa16b <__cxa_finalize@plt+0xf273b>
   fa10f:	add    $0x10,%rax
   fa113:	movw   $0x1082,(%rax)
   fa118:	lea    0x2(%rax),%rcx
   fa11c:	mov    0x10(%rbx),%rdx
   fa120:	bswap  %rdx
   fa123:	mov    %rdx,(%rcx)
   fa126:	add    $0xa,%rax
   fa12a:	mov    0x18(%rbx),%rcx
   fa12e:	bswap  %rcx
   fa131:	mov    %rcx,(%rax)
   fa134:	movabs $0x1200000016,%rax
   fa13e:	add    $0x8,%rsp
   fa142:	pop    %rbx
   fa143:	pop    %rbp
   fa144:	ret
   fa145:	mov    %rbx,%rdi
   fa148:	mov    $0x16,%esi
   fa14d:	mov    $0x3f0,%edx
   fa152:	add    $0x8,%rsp
   fa156:	pop    %rbx
   fa157:	pop    %rbp
   fa158:	jmp    fa390 <__cxa_finalize@plt+0xf2960>  # RillAot_Rill_Samples_RealtimeState__Fail
   fa15d:	mov    %rbx,%rdi
   fa160:	add    $0x8,%rsp
   fa164:	pop    %rbx
   fa165:	pop    %rbp
   fa166:	jmp    fa900 <__cxa_finalize@plt+0xf2ed0>  # RillAot_Rill_Samples_RealtimeState__WriteBatch
   fa16b:	call   119310 <__cxa_finalize@plt+0x1118e0>  # S_P_CoreLib_System_ThrowHelper__ThrowArgumentOutOfRangeException
   fa170:	int3
RillAot_Rill_Samples_RealtimeState__WriteBatch 419 bytes
candidate/artifacts/peers/aot/RillAot:     file format elf64-x86-64
Disassembly of section __managedcode:
00000000000fa900 <__managedcode+0xcea0>:
   fa900:	push   %rbp
   fa901:	push   %r15
   fa903:	push   %r14
   fa905:	push   %r13
   fa907:	push   %r12
   fa909:	push   %rbx
   fa90a:	push   %rax
   fa90b:	lea    0x30(%rsp),%rbp
   fa910:	mov    %rdi,%rbx
   fa913:	mov    %rsi,%r15
   fa916:	mov    %edx,%r14d
   fa919:	mov    %rbx,%rdi
   fa91c:	mov    $0x81,%esi
   fa921:	call   f9d00 <__cxa_finalize@plt+0xf22d0>  # RillAot_Rill_Samples_RealtimeState__Output
   fa926:	test   %rax,%rax
   fa929:	je     faa97 <__cxa_finalize@plt+0xf3067>
   fa92f:	cmpl   $0x81,0x8(%rax)
   fa936:	jl     faa97 <__cxa_finalize@plt+0xf3067>
   fa93c:	add    $0x10,%rax
   fa940:	xor    %r13d,%r13d
   fa943:	xor    %r12d,%r12d
   fa946:	mov    %r14d,%edi
   fa949:	mov    %r13d,%esi
   fa94c:	add    $0x16,%rsi
   fa950:	cmp    %rdi,%rsi
   fa953:	ja     faa97 <__cxa_finalize@plt+0xf3067>
   fa959:	mov    %r13d,%esi
   fa95c:	add    %r15,%rsi
   fa95f:	lea    0x2(%rsi),%rdx
   fa963:	mov    (%rdx),%edx
   fa965:	bswap  %edx
   fa967:	mov    %rdx,%rcx
   fa96a:	shl    $0x20,%rcx
   fa96e:	add    %rdx,%rcx
   fa971:	lea    0x6(%rsi),%rdx
   fa975:	mov    (%rdx),%rdx
   fa978:	bswap  %rdx
   fa97b:	xor    %rcx,%rdx
   fa97e:	add    $0xe,%rsi
   fa982:	mov    (%rsi),%rsi
   fa985:	bswap  %rsi
   fa988:	xor    %rcx,%rsi
   fa98b:	mov    %rsi,%rcx
   fa98e:	add    0x18(%rbx),%rcx
   fa992:	movabs $0x7fffffffffffffff,%r8
   fa99c:	cmp    %r8,0x10(%rbx)
   fa9a0:	je     faa4d <__cxa_finalize@plt+0xf301d>
   fa9a6:	mov    0x10(%rbx),%r8
   fa9aa:	inc    %r8
   fa9ad:	cmp    %r8,%rdx
   fa9b0:	jne    faa4d <__cxa_finalize@plt+0xf301d>
   fa9b6:	mov    %rcx,%r8
   fa9b9:	xor    0x18(%rbx),%r8
   fa9bd:	xor    %rcx,%rsi
   fa9c0:	and    %r8,%rsi
   fa9c3:	jl     faa4d <__cxa_finalize@plt+0xf301d>
   fa9c9:	mov    %rdx,0x10(%rbx)
   fa9cd:	mov    %rcx,0x18(%rbx)
   fa9d1:	mov    %r12d,%esi
   fa9d4:	add    $0x12,%rsi
   fa9d8:	cmp    $0x81,%rsi
   fa9df:	ja     faa97 <__cxa_finalize@plt+0xf3067>
   fa9e5:	mov    %r12d,%esi
   fa9e8:	add    %rax,%rsi
   fa9eb:	movw   $0x1082,(%rsi)
   fa9f0:	lea    0x2(%rsi),%rdx
   fa9f4:	mov    0x10(%rbx),%rcx
   fa9f8:	bswap  %rcx
   fa9fb:	mov    %rcx,(%rdx)
   fa9fe:	add    $0xa,%rsi
   faa02:	mov    0x18(%rbx),%rdx
   faa06:	bswap  %rdx
   faa09:	mov    %rdx,(%rsi)
   faa0c:	add    $0x16,%r13d
   faa10:	add    $0x12,%r12d
   faa14:	lea    0x12(%r12),%esi
   faa19:	cmp    $0x81,%esi
   faa1f:	jg     faa4d <__cxa_finalize@plt+0xf301d>
   faa21:	mov    %r14d,%esi
   faa24:	sub    %r13d,%esi
   faa27:	cmp    $0x16,%esi
   faa2a:	jl     faa4d <__cxa_finalize@plt+0xf301d>
   faa2c:	cmp    %r14d,%r13d
   faa2f:	ja     faa97 <__cxa_finalize@plt+0xf3067>
   faa31:	mov    %r13d,%esi
   faa34:	add    %r15,%rsi
   faa37:	movzwl (%rsi),%esi
   faa3a:	ror    $0x8,%si
   faa3e:	movzwl %si,%esi
   faa41:	cmp    $0x8290,%esi
   faa47:	je     fa949 <__cxa_finalize@plt+0xf2f19>
   faa4d:	test   %r13d,%r13d
   faa50:	jne    faa72 <__cxa_finalize@plt+0xf3042>
   faa52:	mov    %rbx,%rdi
   faa55:	mov    $0x16,%esi
   faa5a:	mov    $0x3f0,%edx
   faa5f:	add    $0x8,%rsp
   faa63:	pop    %rbx
   faa64:	pop    %r12
   faa66:	pop    %r13
   faa68:	pop    %r14
   faa6a:	pop    %r15
   faa6c:	pop    %rbp
   faa6d:	jmp    fa390 <__cxa_finalize@plt+0xf2960>  # RillAot_Rill_Samples_RealtimeState__Fail
   faa72:	cmp    $0xffff,%r12d
   faa79:	ja     faa9d <__cxa_finalize@plt+0xf306d>
   faa7b:	mov    %r12d,%eax
   faa7e:	shl    $0x20,%rax
   faa82:	mov    %r13d,%ecx
   faa85:	or     %rcx,%rax
   faa88:	add    $0x8,%rsp
   faa8c:	pop    %rbx
   faa8d:	pop    %r12
   faa8f:	pop    %r13
   faa91:	pop    %r14
   faa93:	pop    %r15
   faa95:	pop    %rbp
   faa96:	ret
   faa97:	call   119310 <__cxa_finalize@plt+0x1118e0>  # S_P_CoreLib_System_ThrowHelper__ThrowArgumentOutOfRangeException
   faa9c:	int3
   faa9d:	call   147670 <__cxa_finalize@plt+0x13fc40>  # S_P_CoreLib_Internal_Runtime_CompilerHelpers_ThrowHelpers__ThrowOverflowException
   faaa2:	int3
