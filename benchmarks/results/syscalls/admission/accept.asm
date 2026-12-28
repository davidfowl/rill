
artifacts/peers/aot-speed/RillAot:     file format elf64-x86-64


Disassembly of section __managedcode:

00000000000efe20 <__managedcode+0x23c0>:
   efe20:	55                   	push   rbp
   efe21:	41 57                	push   r15
   efe23:	53                   	push   rbx
   efe24:	48 8d 6c 24 10       	lea    rbp,[rsp+0x10]
   efe29:	48 8b df             	mov    rbx,rdi
   efe2c:	48 8d 05 1d 78 15 00 	lea    rax,[rip+0x15781d]        # 247650 <DotNetRuntimeDebugHeader@@V1.0+0x239d8>
   efe33:	48 83 78 f8 00       	cmp    QWORD PTR [rax-0x8],0x0
   efe38:	75 55                	jne    efe8f
   efe3a:	8b fb                	mov    edi,ebx
   efe3c:	33 f6                	xor    esi,esi
   efe3e:	33 d2                	xor    edx,edx
   efe40:	b9 00 08 08 00       	mov    ecx,0x80800
   efe45:	e8 d6 f5 ff ff       	call   ef420
   efe4a:	48 98                	cdqe
   efe4c:	48 83 f8 ff          	cmp    rax,0xffffffffffffffff
   efe50:	74 05                	je     efe57
   efe52:	5b                   	pop    rbx
   efe53:	41 5f                	pop    r15
   efe55:	5d                   	pop    rbp
   efe56:	c3                   	ret
00000000000efe20 t Rill_Rill_Native__Accept
00000000000ef420 t Rill_Rill_Native__accept4
