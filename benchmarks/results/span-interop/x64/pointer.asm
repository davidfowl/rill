Rill_Rill_Native__Write
   d9d20:	push   %rbp
   d9d21:	push   %r15
   d9d23:	push   %r14
   d9d25:	push   %r13
   d9d27:	push   %r12
   d9d29:	push   %rbx
   d9d2a:	push   %rax
   d9d2b:	lea    0x30(%rsp),%rbp
   d9d30:	xor    %eax,%eax
   d9d32:	mov    %rax,-0x30(%rbp)
   d9d36:	mov    %rdi,%rbx
   d9d39:	mov    %rsi,%r14
   d9d3c:	mov    %edx,%r15d
   d9d3f:	lea    0x166c7a(%rip),%r13        # 2409c0 <DotNetRuntimeContractDescriptor@@V1.0+0x23350>
   d9d46:	cmpq   $0x0,-0x8(%r13)
   d9d4b:	jne    d9dbb <__cxa_finalize@plt+0xd235b>
   d9d4d:	xor    %r12d,%r12d
   d9d50:	test   %r15d,%r15d
   d9d53:	cmovne %r14,%r12
   d9d57:	mov    %r12,-0x30(%rbp)
   d9d5b:	mov    %r15d,%edx
   d9d5e:	cmpb   $0x0,0x0(%r13)
   d9d63:	jne    d9d6c <__cxa_finalize@plt+0xd230c>
   d9d65:	cmpb   $0x0,0x1(%r13)
   d9d6a:	je     d9d70 <__cxa_finalize@plt+0xd2310>
   d9d6c:	xor    %ecx,%ecx
   d9d6e:	jmp    d9d75 <__cxa_finalize@plt+0xd2315>
   d9d70:	mov    $0x4000,%ecx
   d9d75:	mov    %rbx,%rdi
   d9d78:	mov    %r12,%rsi
   d9d7b:	call   d9690 <__cxa_finalize@plt+0xd1c30>
   d9d80:	mov    %eax,%r14d
   d9d83:	test   %r14d,%r14d
   d9d86:	jge    d9da9 <__cxa_finalize@plt+0xd2349>
   d9d88:	mov    %fs:0x0,%rax
   d9d91:	lea    -0x108(%rax),%rax
   d9d98:	mov    (%rax),%rcx
   d9d9b:	test   %rcx,%rcx
   d9d9e:	je     d9dc2 <__cxa_finalize@plt+0xd2362>
   d9da0:	cmpl   $0x4,0x80(%rcx)
   d9da7:	je     d9d5b <__cxa_finalize@plt+0xd22fb>
   d9da9:	mov    %r14d,%eax
   d9dac:	add    $0x8,%rsp
   d9db0:	pop    %rbx
   d9db1:	pop    %r12
   d9db3:	pop    %r13
   d9db5:	pop    %r14
   d9db7:	pop    %r15
   d9db9:	pop    %rbp
   d9dba:	ret
   d9dbb:	call   2990c <__cxa_finalize@plt+0x21eac>
   d9dc0:	jmp    d9d4d <__cxa_finalize@plt+0xd22ed>
   d9dc2:	mov    %rax,%rdi
   d9dc5:	lea    0x5d1b4(%rip),%rax        # 136f80 <__cxa_finalize@plt+0x12f520>
   d9dcc:	call   *%rax
   d9dce:	mov    %rax,%rcx
   d9dd1:	jmp    d9da0 <__cxa_finalize@plt+0xd2340>
Rill_Rill_Native__recv
   d9590:	push   %rbp
   d9591:	push   %r15
   d9593:	push   %r14
   d9595:	push   %r13
   d9597:	push   %r12
   d9599:	push   %rbx
   d959a:	sub    $0x58,%rsp
   d959e:	lea    0x80(%rsp),%rbp
   d95a6:	mov    %rdi,%rbx
   d95a9:	mov    %rsi,%r15
   d95ac:	mov    %rdx,%r14
   d95af:	mov    %ecx,%r13d
   d95b2:	lea    0x167407(%rip),%rax        # 2409c0 <DotNetRuntimeContractDescriptor@@V1.0+0x23350>
   d95b9:	cmpq   $0x0,-0x8(%rax)
   d95be:	jne    d966d <__cxa_finalize@plt+0xd1c0d>
   d95c4:	mov    0x141e95(%rip),%r12        # 21b460 <__cxa_finalize@plt+0x213a00>
   d95cb:	test   %r12,%r12
   d95ce:	jne    d95df <__cxa_finalize@plt+0xd1b7f>
   d95d0:	lea    0x141e89(%rip),%rdi        # 21b460 <__cxa_finalize@plt+0x213a00>
   d95d7:	call   1383b0 <__cxa_finalize@plt+0x130950>
   d95dc:	mov    %rax,%r12
   d95df:	xor    %edi,%edi
   d95e1:	call   2a730 <__cxa_finalize@plt+0x22cd0>
   d95e6:	mov    %rbx,%rdi
   d95e9:	mov    %rdi,-0x64(%rbp)
   d95ed:	mov    %r15,%rsi
   d95f0:	mov    %rsi,-0x6c(%rbp)
   d95f4:	mov    %r14,%rdx
   d95f7:	mov    %rdx,-0x74(%rbp)
   d95fb:	mov    %r13d,%ecx
   d95fe:	mov    %ecx,-0x5c(%rbp)
   d9601:	lea    -0x50(%rbp),%rdi
   d9605:	call   42bc0 <__cxa_finalize@plt+0x3b160>
   d960a:	mov    -0x64(%rbp),%rdi
   d960e:	mov    -0x6c(%rbp),%rsi
   d9612:	mov    -0x74(%rbp),%rdx
   d9616:	mov    -0x5c(%rbp),%ecx
   d9619:	call   *%r12
   d961c:	mov    %eax,%ebx
   d961e:	lea    -0x50(%rbp),%rdi
   d9622:	call   42c00 <__cxa_finalize@plt+0x3b1a0>
   d9627:	mov    %fs:0x0,%rax
   d9630:	lea    -0x108(%rax),%rax
   d9637:	mov    (%rax),%r15
   d963a:	test   %r15,%r15
   d963d:	je     d9677 <__cxa_finalize@plt+0xd1c17>
   d963f:	mov    %r15,-0x58(%rbp)
   d9643:	call   2a720 <__cxa_finalize@plt+0x22cc0>
   d9648:	mov    -0x58(%rbp),%r15
   d964c:	mov    %eax,0x80(%r15)
   d9653:	cmpl   $0x0,0x14ae7e(%rip)        # 2244d8 <DotNetRuntimeContractDescriptor@@V1.0+0x6e68>
   d965a:	jne    d9689 <__cxa_finalize@plt+0xd1c29>
   d965c:	mov    %ebx,%eax
   d965e:	add    $0x58,%rsp
   d9662:	pop    %rbx
   d9663:	pop    %r12
   d9665:	pop    %r13
   d9667:	pop    %r14
   d9669:	pop    %r15
   d966b:	pop    %rbp
   d966c:	ret
   d966d:	call   2990c <__cxa_finalize@plt+0x21eac>
   d9672:	jmp    d95c4 <__cxa_finalize@plt+0xd1b64>
   d9677:	mov    %rax,%rdi
   d967a:	lea    0x5d8ff(%rip),%rax        # 136f80 <__cxa_finalize@plt+0x12f520>
   d9681:	call   *%rax
   d9683:	mov    %rax,-0x58(%rbp)
   d9687:	jmp    d9643 <__cxa_finalize@plt+0xd1be3>
   d9689:	call   42b40 <__cxa_finalize@plt+0x3b0e0>
   d968e:	jmp    d965c <__cxa_finalize@plt+0xd1bfc>
Rill_Rill_Native__send
   d9690:	push   %rbp
   d9691:	push   %r15
   d9693:	push   %r14
   d9695:	push   %r13
   d9697:	push   %r12
   d9699:	push   %rbx
   d969a:	sub    $0x58,%rsp
   d969e:	lea    0x80(%rsp),%rbp
   d96a6:	mov    %rdi,%rbx
   d96a9:	mov    %rsi,%r15
   d96ac:	mov    %rdx,%r14
   d96af:	mov    %ecx,%r13d
   d96b2:	lea    0x167307(%rip),%rax        # 2409c0 <DotNetRuntimeContractDescriptor@@V1.0+0x23350>
   d96b9:	cmpq   $0x0,-0x8(%rax)
   d96be:	jne    d976d <__cxa_finalize@plt+0xd1d0d>
   d96c4:	mov    0x141df5(%rip),%r12        # 21b4c0 <__cxa_finalize@plt+0x213a60>
   d96cb:	test   %r12,%r12
   d96ce:	jne    d96df <__cxa_finalize@plt+0xd1c7f>
   d96d0:	lea    0x141de9(%rip),%rdi        # 21b4c0 <__cxa_finalize@plt+0x213a60>
   d96d7:	call   1383b0 <__cxa_finalize@plt+0x130950>
   d96dc:	mov    %rax,%r12
   d96df:	xor    %edi,%edi
   d96e1:	call   2a730 <__cxa_finalize@plt+0x22cd0>
   d96e6:	mov    %rbx,%rdi
   d96e9:	mov    %rdi,-0x64(%rbp)
   d96ed:	mov    %r15,%rsi
   d96f0:	mov    %rsi,-0x6c(%rbp)
   d96f4:	mov    %r14,%rdx
   d96f7:	mov    %rdx,-0x74(%rbp)
   d96fb:	mov    %r13d,%ecx
   d96fe:	mov    %ecx,-0x5c(%rbp)
   d9701:	lea    -0x50(%rbp),%rdi
   d9705:	call   42bc0 <__cxa_finalize@plt+0x3b160>
   d970a:	mov    -0x64(%rbp),%rdi
   d970e:	mov    -0x6c(%rbp),%rsi
   d9712:	mov    -0x74(%rbp),%rdx
   d9716:	mov    -0x5c(%rbp),%ecx
   d9719:	call   *%r12
   d971c:	mov    %eax,%ebx
   d971e:	lea    -0x50(%rbp),%rdi
   d9722:	call   42c00 <__cxa_finalize@plt+0x3b1a0>
   d9727:	mov    %fs:0x0,%rax
   d9730:	lea    -0x108(%rax),%rax
   d9737:	mov    (%rax),%r15
   d973a:	test   %r15,%r15
   d973d:	je     d9777 <__cxa_finalize@plt+0xd1d17>
   d973f:	mov    %r15,-0x58(%rbp)
   d9743:	call   2a720 <__cxa_finalize@plt+0x22cc0>
   d9748:	mov    -0x58(%rbp),%r15
   d974c:	mov    %eax,0x80(%r15)
   d9753:	cmpl   $0x0,0x14ad7e(%rip)        # 2244d8 <DotNetRuntimeContractDescriptor@@V1.0+0x6e68>
   d975a:	jne    d9789 <__cxa_finalize@plt+0xd1d29>
   d975c:	mov    %ebx,%eax
   d975e:	add    $0x58,%rsp
   d9762:	pop    %rbx
   d9763:	pop    %r12
   d9765:	pop    %r13
   d9767:	pop    %r14
   d9769:	pop    %r15
   d976b:	pop    %rbp
   d976c:	ret
   d976d:	call   2990c <__cxa_finalize@plt+0x21eac>
   d9772:	jmp    d96c4 <__cxa_finalize@plt+0xd1c64>
   d9777:	mov    %rax,%rdi
   d977a:	lea    0x5d7ff(%rip),%rax        # 136f80 <__cxa_finalize@plt+0x12f520>
   d9781:	call   *%rax
   d9783:	mov    %rax,-0x58(%rbp)
   d9787:	jmp    d9743 <__cxa_finalize@plt+0xd1ce3>
   d9789:	call   42b40 <__cxa_finalize@plt+0x3b0e0>
   d978e:	jmp    d975c <__cxa_finalize@plt+0xd1cfc>
Rill_Rill_Poller_Epoll__Wait
   dd800:	push   %rbp
   dd801:	push   %r15
   dd803:	push   %r14
   dd805:	push   %r13
   dd807:	push   %r12
   dd809:	push   %rbx
   dd80a:	sub    $0x18,%rsp
   dd80e:	lea    0x40(%rsp),%rbp
   dd813:	mov    0xf6b26(%rip),%rax        # 1d4340 <__cxa_finalize@plt+0x1cc8e0>
   dd81a:	mov    %rax,-0x30(%rbp)
   dd81e:	mov    %rdi,%rbx
   dd821:	mov    %rsi,%r15
   dd824:	mov    %edx,%r14d
   dd827:	mov    %r14d,%edi
   dd82a:	shl    $0x4,%edi
   dd82d:	mov    %rdi,%r13
   dd830:	test   %r13,%r13
   dd833:	je     dd860 <__cxa_finalize@plt+0xd5e00>
   dd835:	mov    %r13,%rsi
   dd838:	add    $0xf,%rsi
   dd83c:	and    $0xfffffffffffffff0,%rsi
   dd840:	neg    %rsi
   dd843:	add    %rsp,%rsi
   dd846:	jb     dd84a <__cxa_finalize@plt+0xd5dea>
   dd848:	xor    %esi,%esi
   dd84a:	test   %esp,(%rsp)
   dd84d:	sub    $0x1000,%rsp
   dd854:	cmp    %rsi,%rsp
   dd857:	jae    dd84a <__cxa_finalize@plt+0xd5dea>
   dd859:	mov    %rsi,%rsp
   dd85c:	lea    (%rsp),%r13
   dd860:	mov    %rbx,%rdi
   dd863:	mov    %r13,%rsi
   dd866:	mov    %r14d,%edx
   dd869:	call   dd610 <__cxa_finalize@plt+0xd5bb0>
   dd86e:	mov    %eax,%r12d
   dd871:	xor    %edi,%edi
   dd873:	xor    %eax,%eax
   dd875:	test   %r12d,%r12d
   dd878:	jg     dd8c2 <__cxa_finalize@plt+0xd5e62>
   dd87a:	mov    %edi,-0x34(%rbp)
   dd87d:	mov    -0x34(%rbp),%eax
   dd880:	lea    0xf6ab9(%rip),%r9        # 1d4340 <__cxa_finalize@plt+0x1cc8e0>
   dd887:	mov    (%r9),%r9
   dd88a:	cmp    %r9,-0x30(%rbp)
   dd88e:	je     dd895 <__cxa_finalize@plt+0xd5e35>
   dd890:	call   43140 <__cxa_finalize@plt+0x3b6e0>
   dd895:	nop
   dd896:	lea    -0x28(%rbp),%rsp
   dd89a:	pop    %rbx
   dd89b:	pop    %r12
   dd89d:	pop    %r13
   dd89f:	pop    %r14
   dd8a1:	pop    %r15
   dd8a3:	pop    %rbp
   dd8a4:	ret
   dd8a5:	mov    %edi,-0x34(%rbp)
   dd8a8:	mov    0x14(%rbx),%edi
   dd8ab:	xor    %esi,%esi
   dd8ad:	call   da0c0 <__cxa_finalize@plt+0xd2660>
   dd8b2:	xor    %eax,%eax
   dd8b4:	mov    %eax,0x8(%rbx)
   dd8b7:	mov    -0x38(%rbp),%eax
   dd8ba:	cmp    %r12d,%eax
   dd8bd:	jge    dd87d <__cxa_finalize@plt+0xd5e1d>
   dd8bf:	mov    -0x34(%rbp),%edi
   dd8c2:	inc    %eax
   dd8c4:	mov    %eax,-0x38(%rbp)
   dd8c7:	mov    %eax,%esi
   dd8c9:	imul   0x10(%rbx),%esi
   dd8cd:	movslq %esi,%rsi
   dd8d0:	mov    -0x8(%rsi,%r13,1),%rsi
   dd8d5:	cmp    $0xffffffffffffffff,%rsi
   dd8d9:	je     dd8a5 <__cxa_finalize@plt+0xd5e45>
   dd8db:	lea    0x1(%rdi),%ecx
   dd8de:	mov    %ecx,-0x34(%rbp)
   dd8e1:	cmp    %r14d,%edi
   dd8e4:	jae    dd8ee <__cxa_finalize@plt+0xd5e8e>
   dd8e6:	mov    %edi,%edi
   dd8e8:	mov    %rsi,(%r15,%rdi,8)
   dd8ec:	jmp    dd8b7 <__cxa_finalize@plt+0xd5e57>
   dd8ee:	call   138b20 <__cxa_finalize@plt+0x1310c0>
   dd8f3:	int3
Rill_Rill_Poller_Epoll__WaitNative
   dd610:	push   %rbp
   dd611:	push   %r15
   dd613:	push   %rbx
   dd614:	sub    $0x30,%rsp
   dd618:	lea    0x40(%rsp),%rbp
   dd61d:	xor    %eax,%eax
   dd61f:	mov    %rax,-0x28(%rbp)
   dd623:	mov    %rax,-0x20(%rbp)
   dd627:	mov    0xf6d12(%rip),%rax        # 1d4340 <__cxa_finalize@plt+0x1cc8e0>
   dd62e:	mov    %rax,-0x18(%rbp)
   dd632:	mov    %rdi,-0x40(%rbp)
   dd636:	mov    %rsi,-0x30(%rbp)
   dd63a:	mov    %edx,-0x34(%rbp)
   dd63d:	mov    %ecx,-0x38(%rbp)
   dd640:	mov    %edx,%r9d
   dd643:	mov    $0x10624dd3,%edx
   dd648:	mov    %edx,%eax
   dd64a:	imul   %ecx
   dd64c:	mov    %edx,%r8d
   dd64f:	shr    $0x1f,%r8d
   dd653:	sar    $0x6,%edx
   dd656:	add    %r8d,%edx
   dd659:	imul   $0x3e8,%edx,%edx
   dd65f:	mov    %ecx,%r8d
   dd662:	sub    %edx,%r8d
   dd665:	je     dd721 <__cxa_finalize@plt+0xd5cc1>
   dd66b:	cmpb   $0x0,0x18(%rdi)
   dd66f:	je     dd721 <__cxa_finalize@plt+0xd5cc1>
   dd675:	xor    %edx,%edx
   dd677:	mov    %rdx,-0x28(%rbp)
   dd67b:	movslq %ecx,%rdx
   dd67e:	imul   $0x3e8,%rdx,%rdx
   dd685:	mov    %rdx,-0x20(%rbp)
   dd689:	mov    0xc(%rdi),%edi
   dd68c:	lea    -0x28(%rbp),%rcx
   dd690:	mov    %r9d,%edx
   dd693:	xor    %r8d,%r8d
   dd696:	call   dd350 <__cxa_finalize@plt+0xd58f0>
   dd69b:	mov    %eax,%ebx
   dd69d:	test   %ebx,%ebx
   dd69f:	jge    dd6ea <__cxa_finalize@plt+0xd5c8a>
   dd6a1:	lea    0x163318(%rip),%rax        # 2409c0 <DotNetRuntimeContractDescriptor@@V1.0+0x23350>
   dd6a8:	cmpq   $0x0,-0x8(%rax)
   dd6ad:	jne    dd6f6 <__cxa_finalize@plt+0xd5c96>
   dd6af:	mov    %fs:0x0,%rax
   dd6b8:	lea    -0x108(%rax),%rax
   dd6bf:	mov    (%rax),%r15
   dd6c2:	test   %r15,%r15
   dd6c5:	je     dd6fd <__cxa_finalize@plt+0xd5c9d>
   dd6c7:	mov    %r15,%rax
   dd6ca:	mov    0x80(%rax),%edi
   dd6d0:	cmp    $0x1,%edi
   dd6d3:	je     dd70e <__cxa_finalize@plt+0xd5cae>
   dd6d5:	cmp    $0x26,%edi
   dd6d8:	je     dd70e <__cxa_finalize@plt+0xd5cae>
   dd6da:	cmpl   $0x4,0x80(%rax)
   dd6e1:	jne    dd6ea <__cxa_finalize@plt+0xd5c8a>
   dd6e3:	xor    %eax,%eax
   dd6e5:	jmp    dd7a7 <__cxa_finalize@plt+0xd5d47>
   dd6ea:	mov    %ebx,%edi
   dd6ec:	call   d9890 <__cxa_finalize@plt+0xd1e30>
   dd6f1:	jmp    dd7a7 <__cxa_finalize@plt+0xd5d47>
   dd6f6:	call   2990c <__cxa_finalize@plt+0x21eac>
   dd6fb:	jmp    dd6af <__cxa_finalize@plt+0xd5c4f>
   dd6fd:	mov    %rax,%rdi
   dd700:	lea    0x59879(%rip),%rax        # 136f80 <__cxa_finalize@plt+0x12f520>
   dd707:	call   *%rax
   dd709:	mov    %rax,%r15
   dd70c:	jmp    dd6c7 <__cxa_finalize@plt+0xd5c67>
   dd70e:	mov    -0x40(%rbp),%rdi
   dd712:	movb   $0x0,0x18(%rdi)
   dd716:	mov    -0x38(%rbp),%ecx
   dd719:	mov    -0x30(%rbp),%rsi
   dd71d:	mov    -0x34(%rbp),%r9d
   dd721:	lea    0x3e7(%rcx),%edx
   dd727:	mov    $0x10624dd3,%ecx
   dd72c:	mov    %ecx,%eax
   dd72e:	imul   %edx
   dd730:	mov    %edx,%ecx
   dd732:	shr    $0x1f,%ecx
   dd735:	sar    $0x6,%edx
   dd738:	add    %edx,%ecx
   dd73a:	mov    0xc(%rdi),%edi
   dd73d:	mov    %r9d,%edx
   dd740:	call   dd270 <__cxa_finalize@plt+0xd5810>
   dd745:	mov    %eax,%ebx
   dd747:	test   %ebx,%ebx
   dd749:	jge    dd781 <__cxa_finalize@plt+0xd5d21>
   dd74b:	lea    0x16326e(%rip),%rax        # 2409c0 <DotNetRuntimeContractDescriptor@@V1.0+0x23350>
   dd752:	cmpq   $0x0,-0x8(%rax)
   dd757:	jne    dd7c6 <__cxa_finalize@plt+0xd5d66>
   dd759:	mov    %fs:0x0,%rax
   dd762:	lea    -0x108(%rax),%rax
   dd769:	mov    (%rax),%r15
   dd76c:	test   %r15,%r15
   dd76f:	je     dd7cd <__cxa_finalize@plt+0xd5d6d>
   dd771:	mov    %r15,%rax
   dd774:	cmpl   $0x4,0x80(%rax)
   dd77b:	jne    dd781 <__cxa_finalize@plt+0xd5d21>
   dd77d:	xor    %eax,%eax
   dd77f:	jmp    dd788 <__cxa_finalize@plt+0xd5d28>
   dd781:	mov    %ebx,%edi
   dd783:	call   d9890 <__cxa_finalize@plt+0xd1e30>
   dd788:	lea    0xf6bb1(%rip),%r9        # 1d4340 <__cxa_finalize@plt+0x1cc8e0>
   dd78f:	mov    (%r9),%r9
   dd792:	cmp    %r9,-0x18(%rbp)
   dd796:	je     dd79d <__cxa_finalize@plt+0xd5d3d>
   dd798:	call   43140 <__cxa_finalize@plt+0x3b6e0>
   dd79d:	nop
   dd79e:	add    $0x30,%rsp
   dd7a2:	pop    %rbx
   dd7a3:	pop    %r15
   dd7a5:	pop    %rbp
   dd7a6:	ret
   dd7a7:	lea    0xf6b92(%rip),%r9        # 1d4340 <__cxa_finalize@plt+0x1cc8e0>
   dd7ae:	mov    (%r9),%r9
   dd7b1:	cmp    %r9,-0x18(%rbp)
   dd7b5:	je     dd7bc <__cxa_finalize@plt+0xd5d5c>
   dd7b7:	call   43140 <__cxa_finalize@plt+0x3b6e0>
   dd7bc:	nop
   dd7bd:	add    $0x30,%rsp
   dd7c1:	pop    %rbx
   dd7c2:	pop    %r15
   dd7c4:	pop    %rbp
   dd7c5:	ret
   dd7c6:	call   2990c <__cxa_finalize@plt+0x21eac>
   dd7cb:	jmp    dd759 <__cxa_finalize@plt+0xd5cf9>
   dd7cd:	mov    %rax,%rdi
   dd7d0:	lea    0x597a9(%rip),%rax        # 136f80 <__cxa_finalize@plt+0x12f520>
   dd7d7:	call   *%rax
   dd7d9:	mov    %rax,%r15
   dd7dc:	jmp    dd771 <__cxa_finalize@plt+0xd5d11>
   dd7de:	push   %rax
   dd7df:	lea    -0xd8(%rip),%rax        # dd70e <__cxa_finalize@plt+0xd5cae>
   dd7e6:	add    $0x8,%rsp
   dd7ea:	ret
