Rill_Rill_Native__Write
   d9da0:	push   %rbp
   d9da1:	push   %r15
   d9da3:	push   %r14
   d9da5:	push   %r13
   d9da7:	push   %r12
   d9da9:	push   %rbx
   d9daa:	push   %rax
   d9dab:	lea    0x30(%rsp),%rbp
   d9db0:	mov    %rdi,%rbx
   d9db3:	mov    %rsi,%r15
   d9db6:	mov    %edx,%r14d
   d9db9:	lea    0x166ca0(%rip),%r13        # 240a60 <DotNetRuntimeContractDescriptor@@V1.0+0x233d0>
   d9dc0:	cmpq   $0x0,-0x8(%r13)
   d9dc5:	jne    d9e27 <__cxa_finalize@plt+0xd23c7>
   d9dc7:	mov    %r14d,%edx
   d9dca:	cmpb   $0x0,0x0(%r13)
   d9dcf:	jne    d9dd8 <__cxa_finalize@plt+0xd2378>
   d9dd1:	cmpb   $0x0,0x1(%r13)
   d9dd6:	je     d9ddc <__cxa_finalize@plt+0xd237c>
   d9dd8:	xor    %ecx,%ecx
   d9dda:	jmp    d9de1 <__cxa_finalize@plt+0xd2381>
   d9ddc:	mov    $0x4000,%ecx
   d9de1:	mov    %rbx,%rdi
   d9de4:	mov    %r15,%rsi
   d9de7:	call   d96e0 <__cxa_finalize@plt+0xd1c80>
   d9dec:	mov    %eax,%r12d
   d9def:	test   %r12d,%r12d
   d9df2:	jge    d9e15 <__cxa_finalize@plt+0xd23b5>
   d9df4:	mov    %fs:0x0,%rax
   d9dfd:	lea    -0x108(%rax),%rax
   d9e04:	mov    (%rax),%rcx
   d9e07:	test   %rcx,%rcx
   d9e0a:	je     d9e2e <__cxa_finalize@plt+0xd23ce>
   d9e0c:	cmpl   $0x4,0x80(%rcx)
   d9e13:	je     d9dc7 <__cxa_finalize@plt+0xd2367>
   d9e15:	mov    %r12d,%eax
   d9e18:	add    $0x8,%rsp
   d9e1c:	pop    %rbx
   d9e1d:	pop    %r12
   d9e1f:	pop    %r13
   d9e21:	pop    %r14
   d9e23:	pop    %r15
   d9e25:	pop    %rbp
   d9e26:	ret
   d9e27:	call   2990c <__cxa_finalize@plt+0x21eac>
   d9e2c:	jmp    d9dc7 <__cxa_finalize@plt+0xd2367>
   d9e2e:	mov    %rax,%rdi
   d9e31:	lea    0x5d6c8(%rip),%rax        # 137500 <__cxa_finalize@plt+0x12faa0>
   d9e38:	call   *%rax
   d9e3a:	mov    %rax,%rcx
   d9e3d:	jmp    d9e0c <__cxa_finalize@plt+0xd23ac>
Rill_Rill_Native__recv
   d95c0:	push   %rbp
   d95c1:	push   %r15
   d95c3:	push   %r14
   d95c5:	push   %r13
   d95c7:	push   %r12
   d95c9:	push   %rbx
   d95ca:	sub    $0x58,%rsp
   d95ce:	lea    0x80(%rsp),%rbp
   d95d6:	xor    %eax,%eax
   d95d8:	mov    %rax,-0x30(%rbp)
   d95dc:	mov    %rdi,%r15
   d95df:	mov    %rsi,%rbx
   d95e2:	mov    %rdx,%r14
   d95e5:	mov    %ecx,%r13d
   d95e8:	lea    0x167471(%rip),%rax        # 240a60 <DotNetRuntimeContractDescriptor@@V1.0+0x233d0>
   d95ef:	cmpq   $0x0,-0x8(%rax)
   d95f4:	jne    d96ae <__cxa_finalize@plt+0xd1c4e>
   d95fa:	cmpq   $0x0,0x141e5e(%rip)        # 21b460 <__cxa_finalize@plt+0x213a00>
   d9602:	jne    d9615 <__cxa_finalize@plt+0xd1bb5>
   d9604:	lea    0x141e55(%rip),%rdi        # 21b460 <__cxa_finalize@plt+0x213a00>
   d960b:	call   138930 <__cxa_finalize@plt+0x130ed0>
   d9610:	mov    %rax,%r12
   d9613:	jmp    d961c <__cxa_finalize@plt+0xd1bbc>
   d9615:	mov    0x141e44(%rip),%r12        # 21b460 <__cxa_finalize@plt+0x213a00>
   d961c:	mov    %rbx,-0x30(%rbp)
   d9620:	xor    %edi,%edi
   d9622:	call   2a730 <__cxa_finalize@plt+0x22cd0>
   d9627:	mov    %r15,%rdi
   d962a:	mov    %rdi,-0x6c(%rbp)
   d962e:	mov    %rbx,%rsi
   d9631:	mov    %rsi,-0x74(%rbp)
   d9635:	mov    %r14,%rdx
   d9638:	mov    %rdx,-0x7c(%rbp)
   d963c:	mov    %r13d,%ecx
   d963f:	mov    %ecx,-0x64(%rbp)
   d9642:	lea    -0x58(%rbp),%rdi
   d9646:	call   42bc0 <__cxa_finalize@plt+0x3b160>
   d964b:	mov    -0x6c(%rbp),%rdi
   d964f:	mov    -0x74(%rbp),%rsi
   d9653:	mov    -0x7c(%rbp),%rdx
   d9657:	mov    -0x64(%rbp),%ecx
   d965a:	call   *%r12
   d965d:	mov    %eax,%ebx
   d965f:	lea    -0x58(%rbp),%rdi
   d9663:	call   42c00 <__cxa_finalize@plt+0x3b1a0>
   d9668:	mov    %fs:0x0,%rax
   d9671:	lea    -0x108(%rax),%rax
   d9678:	mov    (%rax),%r15
   d967b:	test   %r15,%r15
   d967e:	je     d96b8 <__cxa_finalize@plt+0xd1c58>
   d9680:	mov    %r15,-0x60(%rbp)
   d9684:	call   2a720 <__cxa_finalize@plt+0x22cc0>
   d9689:	mov    -0x60(%rbp),%r15
   d968d:	mov    %eax,0x80(%r15)
   d9694:	cmpl   $0x0,0x14ae3d(%rip)        # 2244d8 <DotNetRuntimeContractDescriptor@@V1.0+0x6e48>
   d969b:	jne    d96ca <__cxa_finalize@plt+0xd1c6a>
   d969d:	mov    %ebx,%eax
   d969f:	add    $0x58,%rsp
   d96a3:	pop    %rbx
   d96a4:	pop    %r12
   d96a6:	pop    %r13
   d96a8:	pop    %r14
   d96aa:	pop    %r15
   d96ac:	pop    %rbp
   d96ad:	ret
   d96ae:	call   2990c <__cxa_finalize@plt+0x21eac>
   d96b3:	jmp    d95fa <__cxa_finalize@plt+0xd1b9a>
   d96b8:	mov    %rax,%rdi
   d96bb:	lea    0x5de3e(%rip),%rax        # 137500 <__cxa_finalize@plt+0x12faa0>
   d96c2:	call   *%rax
   d96c4:	mov    %rax,-0x60(%rbp)
   d96c8:	jmp    d9684 <__cxa_finalize@plt+0xd1c24>
   d96ca:	call   42b40 <__cxa_finalize@plt+0x3b0e0>
   d96cf:	jmp    d969d <__cxa_finalize@plt+0xd1c3d>
Rill_Rill_Native__send
   d96e0:	push   %rbp
   d96e1:	push   %r15
   d96e3:	push   %r14
   d96e5:	push   %r13
   d96e7:	push   %r12
   d96e9:	push   %rbx
   d96ea:	sub    $0x58,%rsp
   d96ee:	lea    0x80(%rsp),%rbp
   d96f6:	xor    %eax,%eax
   d96f8:	mov    %rax,-0x30(%rbp)
   d96fc:	mov    %rdi,%r15
   d96ff:	mov    %rsi,%rbx
   d9702:	mov    %rdx,%r14
   d9705:	mov    %ecx,%r13d
   d9708:	lea    0x167351(%rip),%rax        # 240a60 <DotNetRuntimeContractDescriptor@@V1.0+0x233d0>
   d970f:	cmpq   $0x0,-0x8(%rax)
   d9714:	jne    d97ce <__cxa_finalize@plt+0xd1d6e>
   d971a:	cmpq   $0x0,0x141d9e(%rip)        # 21b4c0 <__cxa_finalize@plt+0x213a60>
   d9722:	jne    d9735 <__cxa_finalize@plt+0xd1cd5>
   d9724:	lea    0x141d95(%rip),%rdi        # 21b4c0 <__cxa_finalize@plt+0x213a60>
   d972b:	call   138930 <__cxa_finalize@plt+0x130ed0>
   d9730:	mov    %rax,%r12
   d9733:	jmp    d973c <__cxa_finalize@plt+0xd1cdc>
   d9735:	mov    0x141d84(%rip),%r12        # 21b4c0 <__cxa_finalize@plt+0x213a60>
   d973c:	mov    %rbx,-0x30(%rbp)
   d9740:	xor    %edi,%edi
   d9742:	call   2a730 <__cxa_finalize@plt+0x22cd0>
   d9747:	mov    %r15,%rdi
   d974a:	mov    %rdi,-0x6c(%rbp)
   d974e:	mov    %rbx,%rsi
   d9751:	mov    %rsi,-0x74(%rbp)
   d9755:	mov    %r14,%rdx
   d9758:	mov    %rdx,-0x7c(%rbp)
   d975c:	mov    %r13d,%ecx
   d975f:	mov    %ecx,-0x64(%rbp)
   d9762:	lea    -0x58(%rbp),%rdi
   d9766:	call   42bc0 <__cxa_finalize@plt+0x3b160>
   d976b:	mov    -0x6c(%rbp),%rdi
   d976f:	mov    -0x74(%rbp),%rsi
   d9773:	mov    -0x7c(%rbp),%rdx
   d9777:	mov    -0x64(%rbp),%ecx
   d977a:	call   *%r12
   d977d:	mov    %eax,%ebx
   d977f:	lea    -0x58(%rbp),%rdi
   d9783:	call   42c00 <__cxa_finalize@plt+0x3b1a0>
   d9788:	mov    %fs:0x0,%rax
   d9791:	lea    -0x108(%rax),%rax
   d9798:	mov    (%rax),%r15
   d979b:	test   %r15,%r15
   d979e:	je     d97d8 <__cxa_finalize@plt+0xd1d78>
   d97a0:	mov    %r15,-0x60(%rbp)
   d97a4:	call   2a720 <__cxa_finalize@plt+0x22cc0>
   d97a9:	mov    -0x60(%rbp),%r15
   d97ad:	mov    %eax,0x80(%r15)
   d97b4:	cmpl   $0x0,0x14ad1d(%rip)        # 2244d8 <DotNetRuntimeContractDescriptor@@V1.0+0x6e48>
   d97bb:	jne    d97ea <__cxa_finalize@plt+0xd1d8a>
   d97bd:	mov    %ebx,%eax
   d97bf:	add    $0x58,%rsp
   d97c3:	pop    %rbx
   d97c4:	pop    %r12
   d97c6:	pop    %r13
   d97c8:	pop    %r14
   d97ca:	pop    %r15
   d97cc:	pop    %rbp
   d97cd:	ret
   d97ce:	call   2990c <__cxa_finalize@plt+0x21eac>
   d97d3:	jmp    d971a <__cxa_finalize@plt+0xd1cba>
   d97d8:	mov    %rax,%rdi
   d97db:	lea    0x5dd1e(%rip),%rax        # 137500 <__cxa_finalize@plt+0x12faa0>
   d97e2:	call   *%rax
   d97e4:	mov    %rax,-0x60(%rbp)
   d97e8:	jmp    d97a4 <__cxa_finalize@plt+0xd1d44>
   d97ea:	call   42b40 <__cxa_finalize@plt+0x3b0e0>
   d97ef:	jmp    d97bd <__cxa_finalize@plt+0xd1d5d>
Rill_Rill_Poller_Epoll__Wait
   ddc00:	push   %rbp
   ddc01:	push   %r15
   ddc03:	push   %r14
   ddc05:	push   %r13
   ddc07:	push   %r12
   ddc09:	push   %rbx
   ddc0a:	sub    $0x18,%rsp
   ddc0e:	lea    0x40(%rsp),%rbp
   ddc13:	mov    0xf69f6(%rip),%rax        # 1d4610 <__cxa_finalize@plt+0x1ccbb0>
   ddc1a:	mov    %rax,-0x30(%rbp)
   ddc1e:	mov    %rdi,%rbx
   ddc21:	mov    %ecx,%r8d
   ddc24:	mov    %rsi,%r15
   ddc27:	mov    %edx,%r14d
   ddc2a:	imul   $0x10,%r14d,%r13d
   ddc2e:	jo     ddd2a <__cxa_finalize@plt+0xd62ca>
   ddc34:	test   %r13d,%r13d
   ddc37:	jl     ddd19 <__cxa_finalize@plt+0xd62b9>
   ddc3d:	mov    %r13d,%esi
   ddc40:	mov    %rsi,%r12
   ddc43:	test   %r12,%r12
   ddc46:	je     ddc73 <__cxa_finalize@plt+0xd6213>
   ddc48:	mov    %r12,%rdx
   ddc4b:	add    $0xf,%rdx
   ddc4f:	and    $0xfffffffffffffff0,%rdx
   ddc53:	neg    %rdx
   ddc56:	add    %rsp,%rdx
   ddc59:	jb     ddc5d <__cxa_finalize@plt+0xd61fd>
   ddc5b:	xor    %edx,%edx
   ddc5d:	test   %esp,(%rsp)
   ddc60:	sub    $0x1000,%rsp
   ddc67:	cmp    %rdx,%rsp
   ddc6a:	jae    ddc5d <__cxa_finalize@plt+0xd61fd>
   ddc6c:	mov    %rdx,%rsp
   ddc6f:	lea    (%rsp),%r12
   ddc73:	mov    %r12,%rsi
   ddc76:	mov    %r13d,%edx
   ddc79:	mov    %rbx,%rdi
   ddc7c:	mov    %r14d,%ecx
   ddc7f:	call   dda50 <__cxa_finalize@plt+0xd5ff0>
   ddc84:	mov    %eax,-0x34(%rbp)
   ddc87:	xor    %edi,%edi
   ddc89:	xor    %ecx,%ecx
   ddc8b:	test   %eax,%eax
   ddc8d:	jg     ddcd9 <__cxa_finalize@plt+0xd6279>
   ddc8f:	mov    %edi,-0x38(%rbp)
   ddc92:	mov    -0x38(%rbp),%eax
   ddc95:	lea    0xf6974(%rip),%r9        # 1d4610 <__cxa_finalize@plt+0x1ccbb0>
   ddc9c:	mov    (%r9),%r9
   ddc9f:	cmp    %r9,-0x30(%rbp)
   ddca3:	je     ddcaa <__cxa_finalize@plt+0xd624a>
   ddca5:	call   43140 <__cxa_finalize@plt+0x3b6e0>
   ddcaa:	nop
   ddcab:	lea    -0x28(%rbp),%rsp
   ddcaf:	pop    %rbx
   ddcb0:	pop    %r12
   ddcb2:	pop    %r13
   ddcb4:	pop    %r14
   ddcb6:	pop    %r15
   ddcb8:	pop    %rbp
   ddcb9:	ret
   ddcba:	mov    %edi,-0x38(%rbp)
   ddcbd:	mov    0x14(%rbx),%edi
   ddcc0:	xor    %esi,%esi
   ddcc2:	call   da120 <__cxa_finalize@plt+0xd26c0>
   ddcc7:	xor    %eax,%eax
   ddcc9:	mov    %eax,0x8(%rbx)
   ddccc:	mov    -0x3c(%rbp),%ecx
   ddccf:	mov    -0x34(%rbp),%eax
   ddcd2:	cmp    %eax,%ecx
   ddcd4:	jge    ddc92 <__cxa_finalize@plt+0xd6232>
   ddcd6:	mov    -0x38(%rbp),%edi
   ddcd9:	inc    %ecx
   ddcdb:	mov    %ecx,-0x3c(%rbp)
   ddcde:	mov    %ecx,%esi
   ddce0:	imul   0x10(%rbx),%esi
   ddce4:	add    $0xfffffff8,%esi
   ddce7:	cmp    %r13d,%esi
   ddcea:	ja     ddd19 <__cxa_finalize@plt+0xd62b9>
   ddcec:	mov    %esi,%edx
   ddcee:	add    %r12,%rdx
   ddcf1:	mov    %r13d,%r8d
   ddcf4:	sub    %esi,%r8d
   ddcf7:	cmp    $0x8,%r8d
   ddcfb:	jl     ddd1f <__cxa_finalize@plt+0xd62bf>
   ddcfd:	mov    (%rdx),%rsi
   ddd00:	cmp    $0xffffffffffffffff,%rsi
   ddd04:	je     ddcba <__cxa_finalize@plt+0xd625a>
   ddd06:	lea    0x1(%rdi),%edx
   ddd09:	mov    %edx,-0x38(%rbp)
   ddd0c:	cmp    %r14d,%edi
   ddd0f:	jae    ddd30 <__cxa_finalize@plt+0xd62d0>
   ddd11:	mov    %edi,%edi
   ddd13:	mov    %rsi,(%r15,%rdi,8)
   ddd17:	jmp    ddccc <__cxa_finalize@plt+0xd626c>
   ddd19:	call   104f30 <__cxa_finalize@plt+0xfd4d0>
   ddd1e:	int3
   ddd1f:	mov    $0x28,%edi
   ddd24:	call   105200 <__cxa_finalize@plt+0xfd7a0>
   ddd29:	int3
   ddd2a:	call   1390d0 <__cxa_finalize@plt+0x131670>
   ddd2f:	int3
   ddd30:	call   1390a0 <__cxa_finalize@plt+0x131640>
   ddd35:	int3
Rill_Rill_Poller_Epoll__WaitNative
   dda50:	push   %rbp
   dda51:	push   %r15
   dda53:	push   %rbx
   dda54:	sub    $0x30,%rsp
   dda58:	lea    0x40(%rsp),%rbp
   dda5d:	xor    %eax,%eax
   dda5f:	mov    %rax,-0x28(%rbp)
   dda63:	mov    %rax,-0x20(%rbp)
   dda67:	mov    %rdi,-0x30(%rbp)
   dda6b:	mov    %rsi,-0x38(%rbp)
   dda6f:	mov    %ecx,-0x14(%rbp)
   dda72:	mov    %r8d,-0x18(%rbp)
   dda76:	mov    %ecx,%r9d
   dda79:	mov    $0x10624dd3,%edx
   dda7e:	mov    %edx,%eax
   dda80:	imul   %r8d
   dda83:	mov    %edx,%ecx
   dda85:	shr    $0x1f,%ecx
   dda88:	sar    $0x6,%edx
   dda8b:	add    %edx,%ecx
   dda8d:	imul   $0x3e8,%ecx,%ecx
   dda93:	mov    %r8d,%edx
   dda96:	sub    %ecx,%edx
   dda98:	je     ddb57 <__cxa_finalize@plt+0xd60f7>
   dda9e:	cmpb   $0x0,0x18(%rdi)
   ddaa2:	je     ddb57 <__cxa_finalize@plt+0xd60f7>
   ddaa8:	movslq %r8d,%rcx
   ddaab:	imul   $0x3e8,%rcx,%rcx
   ddab2:	xor    %edx,%edx
   ddab4:	mov    %rdx,-0x28(%rbp)
   ddab8:	mov    %rcx,-0x20(%rbp)
   ddabc:	mov    0xc(%rdi),%edx
   ddabf:	lea    -0x28(%rbp),%rcx
   ddac3:	mov    %edx,%edi
   ddac5:	mov    %r9d,%edx
   ddac8:	xor    %r8d,%r8d
   ddacb:	call   dd750 <__cxa_finalize@plt+0xd5cf0>
   ddad0:	mov    %eax,%ebx
   ddad2:	test   %ebx,%ebx
   ddad4:	jge    ddb1f <__cxa_finalize@plt+0xd60bf>
   ddad6:	lea    0x162f83(%rip),%rax        # 240a60 <DotNetRuntimeContractDescriptor@@V1.0+0x233d0>
   ddadd:	cmpq   $0x0,-0x8(%rax)
   ddae2:	jne    ddb2b <__cxa_finalize@plt+0xd60cb>
   ddae4:	mov    %fs:0x0,%rax
   ddaed:	lea    -0x108(%rax),%rax
   ddaf4:	mov    (%rax),%r15
   ddaf7:	test   %r15,%r15
   ddafa:	je     ddb32 <__cxa_finalize@plt+0xd60d2>
   ddafc:	mov    %r15,%rax
   ddaff:	mov    0x80(%rax),%edi
   ddb05:	cmp    $0x1,%edi
   ddb08:	je     ddb43 <__cxa_finalize@plt+0xd60e3>
   ddb0a:	cmp    $0x26,%edi
   ddb0d:	je     ddb43 <__cxa_finalize@plt+0xd60e3>
   ddb0f:	cmpl   $0x4,0x80(%rax)
   ddb16:	jne    ddb1f <__cxa_finalize@plt+0xd60bf>
   ddb18:	xor    %eax,%eax
   ddb1a:	jmp    ddbc9 <__cxa_finalize@plt+0xd6169>
   ddb1f:	mov    %ebx,%edi
   ddb21:	call   d9900 <__cxa_finalize@plt+0xd1ea0>
   ddb26:	jmp    ddbc9 <__cxa_finalize@plt+0xd6169>
   ddb2b:	call   2990c <__cxa_finalize@plt+0x21eac>
   ddb30:	jmp    ddae4 <__cxa_finalize@plt+0xd6084>
   ddb32:	mov    %rax,%rdi
   ddb35:	lea    0x599c4(%rip),%rax        # 137500 <__cxa_finalize@plt+0x12faa0>
   ddb3c:	call   *%rax
   ddb3e:	mov    %rax,%r15
   ddb41:	jmp    ddafc <__cxa_finalize@plt+0xd609c>
   ddb43:	mov    -0x30(%rbp),%rdi
   ddb47:	movb   $0x0,0x18(%rdi)
   ddb4b:	mov    -0x38(%rbp),%rsi
   ddb4f:	mov    -0x18(%rbp),%r8d
   ddb53:	mov    -0x14(%rbp),%r9d
   ddb57:	mov    0xc(%rdi),%edi
   ddb5a:	lea    0x3e7(%r8),%edx
   ddb61:	mov    $0x10624dd3,%ecx
   ddb66:	mov    %ecx,%eax
   ddb68:	imul   %edx
   ddb6a:	mov    %edx,%ecx
   ddb6c:	shr    $0x1f,%ecx
   ddb6f:	sar    $0x6,%edx
   ddb72:	add    %edx,%ecx
   ddb74:	mov    %r9d,%edx
   ddb77:	call   dd650 <__cxa_finalize@plt+0xd5bf0>
   ddb7c:	mov    %eax,%ebx
   ddb7e:	test   %ebx,%ebx
   ddb80:	jge    ddbb8 <__cxa_finalize@plt+0xd6158>
   ddb82:	lea    0x162ed7(%rip),%rax        # 240a60 <DotNetRuntimeContractDescriptor@@V1.0+0x233d0>
   ddb89:	cmpq   $0x0,-0x8(%rax)
   ddb8e:	jne    ddbd2 <__cxa_finalize@plt+0xd6172>
   ddb90:	mov    %fs:0x0,%rax
   ddb99:	lea    -0x108(%rax),%rax
   ddba0:	mov    (%rax),%r15
   ddba3:	test   %r15,%r15
   ddba6:	je     ddbd9 <__cxa_finalize@plt+0xd6179>
   ddba8:	mov    %r15,%rax
   ddbab:	cmpl   $0x4,0x80(%rax)
   ddbb2:	jne    ddbb8 <__cxa_finalize@plt+0xd6158>
   ddbb4:	xor    %eax,%eax
   ddbb6:	jmp    ddbbf <__cxa_finalize@plt+0xd615f>
   ddbb8:	mov    %ebx,%edi
   ddbba:	call   d9900 <__cxa_finalize@plt+0xd1ea0>
   ddbbf:	nop
   ddbc0:	add    $0x30,%rsp
   ddbc4:	pop    %rbx
   ddbc5:	pop    %r15
   ddbc7:	pop    %rbp
   ddbc8:	ret
   ddbc9:	add    $0x30,%rsp
   ddbcd:	pop    %rbx
   ddbce:	pop    %r15
   ddbd0:	pop    %rbp
   ddbd1:	ret
   ddbd2:	call   2990c <__cxa_finalize@plt+0x21eac>
   ddbd7:	jmp    ddb90 <__cxa_finalize@plt+0xd6130>
   ddbd9:	mov    %rax,%rdi
   ddbdc:	lea    0x5991d(%rip),%rax        # 137500 <__cxa_finalize@plt+0x12faa0>
   ddbe3:	call   *%rax
   ddbe5:	mov    %rax,%r15
   ddbe8:	jmp    ddba8 <__cxa_finalize@plt+0xd6148>
   ddbea:	push   %rax
   ddbeb:	lea    -0xaf(%rip),%rax        # ddb43 <__cxa_finalize@plt+0xd60e3>
   ddbf2:	add    $0x8,%rsp
   ddbf6:	ret
