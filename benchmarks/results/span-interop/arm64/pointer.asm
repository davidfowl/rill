Rill_Rill_Native__Write
   ca0a0:	stp	x29, x30, [sp, #-80]!
   ca0a4:	stp	x19, x20, [sp, #32]
   ca0a8:	stp	x21, x22, [sp, #48]
   ca0ac:	stp	x23, x24, [sp, #64]
   ca0b0:	mov	x29, sp
   ca0b4:	str	xzr, [x29, #24]
   ca0b8:	mov	x19, x0
   ca0bc:	mov	x21, x1
   ca0c0:	mov	w20, w2
   ca0c4:	adrp	x22, 245000 <DotNetRuntimeContractDescriptor@@V1.0+0x229c0>
   ca0c8:	add	x22, x22, #0xf08
   ca0cc:	sub	x0, x22, #0x8
   ca0d0:	ldar	x0, [x0]
   ca0d4:	cbnz	x0, ca160 <sscanf@plt+0xc20a0>
   ca0d8:	cmp	w20, #0x0
   ca0dc:	csel	x21, xzr, x21, eq	// eq = none
   ca0e0:	str	x21, [x29, #24]
   ca0e4:	mov	w20, w20
   ca0e8:	mov	x2, x20
   ca0ec:	ldrb	w0, [x22]
   ca0f0:	cbnz	w0, ca0fc <sscanf@plt+0xc203c>
   ca0f4:	ldrb	w0, [x22, #1]
   ca0f8:	cbz	w0, ca104 <sscanf@plt+0xc2044>
   ca0fc:	mov	w3, wzr
   ca100:	b	ca108 <sscanf@plt+0xc2048>
   ca104:	mov	w3, #0x4000                	// #16384
   ca108:	mov	x0, x19
   ca10c:	mov	x1, x21
   ca110:	bl	c9880 <sscanf@plt+0xc17c0>
   ca114:	mov	w23, w0
   ca118:	tbz	w23, #31, ca148 <sscanf@plt+0xc2088>
   ca11c:	mrs	x1, tpidr_el0
   ca120:	movz	x0, #0x0, lsl #16
   ca124:	movk	x0, #0x10
   ca128:	nop
   ca12c:	nop
   ca130:	add	x0, x1, x0
   ca134:	ldr	x24, [x0]
   ca138:	cbz	x24, ca168 <sscanf@plt+0xc20a8>
   ca13c:	ldr	w0, [x24, #128]
   ca140:	cmp	w0, #0x4
   ca144:	b.eq	ca0e8 <sscanf@plt+0xc2028>  // b.none
   ca148:	mov	w0, w23
   ca14c:	ldp	x23, x24, [sp, #64]
   ca150:	ldp	x21, x22, [sp, #48]
   ca154:	ldp	x19, x20, [sp, #32]
   ca158:	ldp	x29, x30, [sp], #80
   ca15c:	ret
   ca160:	bl	263d8 <sscanf@plt+0x1e318>
   ca164:	b	ca0d8 <sscanf@plt+0xc2018>
   ca168:	adrp	x1, 132000 <sscanf@plt+0x129f40>
   ca16c:	add	x1, x1, #0x940
   ca170:	blr	x1
   ca174:	mov	x24, x0
   ca178:	b	ca13c <sscanf@plt+0xc207c>
Rill_Rill_Native__recv
   c9740:	stp	x29, x30, [sp, #-176]!
   c9744:	stp	x19, x20, [sp, #96]
   c9748:	stp	x21, x22, [sp, #112]
   c974c:	stp	x23, x24, [sp, #128]
   c9750:	stp	x25, x26, [sp, #144]
   c9754:	stp	x27, x28, [sp, #160]
   c9758:	mov	x29, sp
   c975c:	mov	x19, x0
   c9760:	mov	x20, x1
   c9764:	mov	x21, x2
   c9768:	mov	w22, w3
   c976c:	adrp	x0, 245000 <DotNetRuntimeContractDescriptor@@V1.0+0x229c0>
   c9770:	add	x0, x0, #0xf08
   c9774:	sub	x0, x0, #0x8
   c9778:	ldar	x0, [x0]
   c977c:	cbnz	x0, c9858 <sscanf@plt+0xc1798>
   c9780:	adrp	x0, 220000 <sscanf@plt+0x217f40>
   c9784:	add	x0, x0, #0x420
   c9788:	ldr	x23, [x0]
   c978c:	cbnz	x23, c97a4 <sscanf@plt+0xc16e4>
   c9790:	adrp	x0, 220000 <sscanf@plt+0x217f40>
   c9794:	add	x0, x0, #0x420
   c9798:	bl	1340c0 <sscanf@plt+0x12c000>
   c979c:	mov	x24, x0
   c97a0:	b	c97a8 <sscanf@plt+0xc16e8>
   c97a4:	mov	x24, x23
   c97a8:	mov	w0, wzr
   c97ac:	bl	272e4 <sscanf@plt+0x1f224>
   c97b0:	mov	x0, x19
   c97b4:	stur	x0, [x29, #36]
   c97b8:	mov	x1, x20
   c97bc:	stur	x1, [x29, #28]
   c97c0:	mov	x2, x21
   c97c4:	stur	x2, [x29, #20]
   c97c8:	mov	w3, w22
   c97cc:	str	w3, [x29, #44]
   c97d0:	add	x0, x29, #0x38
   c97d4:	bl	3e8a4 <sscanf@plt+0x367e4>
   c97d8:	ldur	x0, [x29, #36]
   c97dc:	ldur	x1, [x29, #28]
   c97e0:	ldur	x2, [x29, #20]
   c97e4:	ldr	w3, [x29, #44]
   c97e8:	blr	x24
   c97ec:	mov	w19, w0
   c97f0:	add	x0, x29, #0x38
   c97f4:	bl	3e8e8 <sscanf@plt+0x36828>
   c97f8:	mrs	x1, tpidr_el0
   c97fc:	movz	x0, #0x0, lsl #16
   c9800:	movk	x0, #0x10
   c9804:	nop
   c9808:	nop
   c980c:	add	x0, x1, x0
   c9810:	ldr	x20, [x0]
   c9814:	cbz	x20, c9860 <sscanf@plt+0xc17a0>
   c9818:	str	x20, [x29, #48]
   c981c:	bl	272cc <sscanf@plt+0x1f20c>
   c9820:	ldr	x20, [x29, #48]
   c9824:	str	w0, [x20, #128]
   c9828:	adrp	x0, 229000 <DotNetRuntimeContractDescriptor@@V1.0+0x69c0>
   c982c:	add	x0, x0, #0x468
   c9830:	ldr	w0, [x0]
   c9834:	cbnz	w0, c9874 <sscanf@plt+0xc17b4>
   c9838:	mov	w0, w19
   c983c:	ldp	x27, x28, [sp, #160]
   c9840:	ldp	x25, x26, [sp, #144]
   c9844:	ldp	x23, x24, [sp, #128]
   c9848:	ldp	x21, x22, [sp, #112]
   c984c:	ldp	x19, x20, [sp, #96]
   c9850:	ldp	x29, x30, [sp], #176
   c9854:	ret
   c9858:	bl	263d8 <sscanf@plt+0x1e318>
   c985c:	b	c9780 <sscanf@plt+0xc16c0>
   c9860:	adrp	x1, 132000 <sscanf@plt+0x129f40>
   c9864:	add	x1, x1, #0x940
   c9868:	blr	x1
   c986c:	str	x0, [x29, #48]
   c9870:	b	c981c <sscanf@plt+0xc175c>
   c9874:	bl	3e7fc <sscanf@plt+0x3673c>
   c9878:	b	c9838 <sscanf@plt+0xc1778>
Rill_Rill_Native__send
   c9880:	stp	x29, x30, [sp, #-176]!
   c9884:	stp	x19, x20, [sp, #96]
   c9888:	stp	x21, x22, [sp, #112]
   c988c:	stp	x23, x24, [sp, #128]
   c9890:	stp	x25, x26, [sp, #144]
   c9894:	stp	x27, x28, [sp, #160]
   c9898:	mov	x29, sp
   c989c:	mov	x19, x0
   c98a0:	mov	x20, x1
   c98a4:	mov	x21, x2
   c98a8:	mov	w22, w3
   c98ac:	adrp	x0, 245000 <DotNetRuntimeContractDescriptor@@V1.0+0x229c0>
   c98b0:	add	x0, x0, #0xf08
   c98b4:	sub	x0, x0, #0x8
   c98b8:	ldar	x0, [x0]
   c98bc:	cbnz	x0, c9998 <sscanf@plt+0xc18d8>
   c98c0:	adrp	x0, 220000 <sscanf@plt+0x217f40>
   c98c4:	add	x0, x0, #0x480
   c98c8:	ldr	x23, [x0]
   c98cc:	cbnz	x23, c98e4 <sscanf@plt+0xc1824>
   c98d0:	adrp	x0, 220000 <sscanf@plt+0x217f40>
   c98d4:	add	x0, x0, #0x480
   c98d8:	bl	1340c0 <sscanf@plt+0x12c000>
   c98dc:	mov	x24, x0
   c98e0:	b	c98e8 <sscanf@plt+0xc1828>
   c98e4:	mov	x24, x23
   c98e8:	mov	w0, wzr
   c98ec:	bl	272e4 <sscanf@plt+0x1f224>
   c98f0:	mov	x0, x19
   c98f4:	stur	x0, [x29, #36]
   c98f8:	mov	x1, x20
   c98fc:	stur	x1, [x29, #28]
   c9900:	mov	x2, x21
   c9904:	stur	x2, [x29, #20]
   c9908:	mov	w3, w22
   c990c:	str	w3, [x29, #44]
   c9910:	add	x0, x29, #0x38
   c9914:	bl	3e8a4 <sscanf@plt+0x367e4>
   c9918:	ldur	x0, [x29, #36]
   c991c:	ldur	x1, [x29, #28]
   c9920:	ldur	x2, [x29, #20]
   c9924:	ldr	w3, [x29, #44]
   c9928:	blr	x24
   c992c:	mov	w19, w0
   c9930:	add	x0, x29, #0x38
   c9934:	bl	3e8e8 <sscanf@plt+0x36828>
   c9938:	mrs	x1, tpidr_el0
   c993c:	movz	x0, #0x0, lsl #16
   c9940:	movk	x0, #0x10
   c9944:	nop
   c9948:	nop
   c994c:	add	x0, x1, x0
   c9950:	ldr	x20, [x0]
   c9954:	cbz	x20, c99a0 <sscanf@plt+0xc18e0>
   c9958:	str	x20, [x29, #48]
   c995c:	bl	272cc <sscanf@plt+0x1f20c>
   c9960:	ldr	x20, [x29, #48]
   c9964:	str	w0, [x20, #128]
   c9968:	adrp	x0, 229000 <DotNetRuntimeContractDescriptor@@V1.0+0x69c0>
   c996c:	add	x0, x0, #0x468
   c9970:	ldr	w0, [x0]
   c9974:	cbnz	w0, c99b4 <sscanf@plt+0xc18f4>
   c9978:	mov	w0, w19
   c997c:	ldp	x27, x28, [sp, #160]
   c9980:	ldp	x25, x26, [sp, #144]
   c9984:	ldp	x23, x24, [sp, #128]
   c9988:	ldp	x21, x22, [sp, #112]
   c998c:	ldp	x19, x20, [sp, #96]
   c9990:	ldp	x29, x30, [sp], #176
   c9994:	ret
   c9998:	bl	263d8 <sscanf@plt+0x1e318>
   c999c:	b	c98c0 <sscanf@plt+0xc1800>
   c99a0:	adrp	x1, 132000 <sscanf@plt+0x129f40>
   c99a4:	add	x1, x1, #0x940
   c99a8:	blr	x1
   c99ac:	str	x0, [x29, #48]
   c99b0:	b	c995c <sscanf@plt+0xc189c>
   c99b4:	bl	3e7fc <sscanf@plt+0x3673c>
   c99b8:	b	c9978 <sscanf@plt+0xc18b8>
Rill_Rill_Poller_Epoll__Wait
   cdfe0:	sub	sp, sp, #0x60
   cdfe4:	stp	x19, x20, [sp, #16]
   cdfe8:	stp	x21, x22, [sp, #32]
   cdfec:	stp	x23, x24, [sp, #48]
   cdff0:	stp	x25, x26, [sp, #64]
   cdff4:	stp	x29, x30, [sp, #80]
   cdff8:	add	x29, sp, #0x50
   cdffc:	adrp	x4, 1d3000 <sscanf@plt+0x1caf40>
   ce000:	add	x4, x4, #0xe10
   ce004:	ldr	x4, [x4]
   ce008:	stur	x4, [x29, #-72]
   ce00c:	mov	x19, x0
   ce010:	mov	x20, x1
   ce014:	mov	w21, w2
   ce018:	lsl	w0, w21, #4
   ce01c:	mov	w0, w0
   ce020:	mov	x22, x0
   ce024:	tst	x22, x22
   ce028:	b.eq	ce064 <sscanf@plt+0xc5fa4>  // b.none
   ce02c:	mov	x1, x22
   ce030:	add	x1, x1, #0xf
   ce034:	and	x1, x1, #0xfffffffffffffff0
   ce038:	subs	x1, sp, x1
   ce03c:	b.vc	ce044 <sscanf@plt+0xc5f84>
   ce040:	mov	x1, xzr
   ce044:	ldr	wzr, [sp]
   ce048:	sub	x2, sp, #0x1, lsl #12
   ce04c:	cmp	x2, x1
   ce050:	b.cc	ce05c <sscanf@plt+0xc5f9c>  // b.lo, b.ul, b.last
   ce054:	mov	sp, x2
   ce058:	b	ce044 <sscanf@plt+0xc5f84>
   ce05c:	mov	sp, x1
   ce060:	mov	x22, sp
   ce064:	mov	x0, x19
   ce068:	mov	x1, x22
   ce06c:	mov	w2, w21
   ce070:	bl	cddb0 <sscanf@plt+0xc5cf0>
   ce074:	mov	w23, w0
   ce078:	mov	w24, wzr
   ce07c:	mov	w2, wzr
   ce080:	cmp	w23, #0x0
   ce084:	b.le	ce0e0 <sscanf@plt+0xc6020>
   ce088:	add	w25, w2, #0x1
   ce08c:	ldr	w0, [x19, #16]
   ce090:	mul	w0, w25, w0
   ce094:	add	x0, x22, w0, sxtw
   ce098:	ldur	x0, [x0, #-8]
   ce09c:	cmn	x0, #0x1
   ce0a0:	b.eq	ce0c0 <sscanf@plt+0xc6000>  // b.none
   ce0a4:	add	w1, w24, #0x1
   ce0a8:	mov	w26, w1
   ce0ac:	cmp	w24, w21
   ce0b0:	b.cs	ce120 <sscanf@plt+0xc6060>  // b.hs, b.nlast
   ce0b4:	str	x0, [x20, w24, uxtw #3]
   ce0b8:	mov	w24, w26
   ce0bc:	b	ce0d4 <sscanf@plt+0xc6014>
   ce0c0:	ldr	w0, [x19, #20]
   ce0c4:	mov	w1, wzr
   ce0c8:	bl	ca520 <sscanf@plt+0xc2460>
   ce0cc:	add	x0, x19, #0x8
   ce0d0:	stlr	wzr, [x0]
   ce0d4:	mov	w2, w25
   ce0d8:	cmp	w2, w23
   ce0dc:	b.lt	ce088 <sscanf@plt+0xc5fc8>  // b.tstop
   ce0e0:	mov	w0, w24
   ce0e4:	adrp	x16, 1d3000 <sscanf@plt+0x1caf40>
   ce0e8:	add	x16, x16, #0xe10
   ce0ec:	ldr	x16, [x16]
   ce0f0:	ldur	x17, [x29, #-72]
   ce0f4:	cmp	x16, x17
   ce0f8:	b.eq	ce100 <sscanf@plt+0xc6040>  // b.none
   ce0fc:	bl	3ee58 <sscanf@plt+0x36d98>
   ce100:	sub	sp, x29, #0x50
   ce104:	ldp	x29, x30, [sp, #80]
   ce108:	ldp	x25, x26, [sp, #64]
   ce10c:	ldp	x23, x24, [sp, #48]
   ce110:	ldp	x21, x22, [sp, #32]
   ce114:	ldp	x19, x20, [sp, #16]
   ce118:	add	sp, sp, #0x60
   ce11c:	ret
   ce120:	bl	1348a0 <sscanf@plt+0x12c7e0>
   ce124:	brk	#0xf000
Rill_Rill_Poller_Epoll__WaitNative
   cddb0:	stp	x29, x30, [sp, #-80]!
   cddb4:	stp	x19, x20, [sp, #64]
   cddb8:	mov	x29, sp
   cddbc:	stp	xzr, xzr, [x29, #40]
   cddc0:	adrp	x4, 1d3000 <sscanf@plt+0x1caf40>
   cddc4:	add	x4, x4, #0xe10
   cddc8:	ldr	x4, [x4]
   cddcc:	str	x4, [x29, #56]
   cddd0:	str	x0, [x29, #16]
   cddd4:	str	x1, [x29, #32]
   cddd8:	stp	w3, w2, [x29, #24]
   cdddc:	mov	w4, #0x4dd3                	// #19923
   cdde0:	movk	w4, #0x1062, lsl #16
   cdde4:	smull	x4, w4, w3
   cdde8:	asr	x4, x4, #32
   cddec:	asr	w5, w4, #6
   cddf0:	add	w4, w5, w4, lsr #31
   cddf4:	mov	w5, #0x3e8                 	// #1000
   cddf8:	msub	w4, w4, w5, w3
   cddfc:	cbz	w4, cdec8 <sscanf@plt+0xc5e08>
   cde00:	ldrb	w4, [x0, #24]
   cde04:	cbz	w4, cdec8 <sscanf@plt+0xc5e08>
   cde08:	str	xzr, [x29, #40]
   cde0c:	mov	w4, #0x3e8                 	// #1000
   cde10:	smull	x4, w3, w4
   cde14:	str	x4, [x29, #48]
   cde18:	ldr	w0, [x0, #12]
   cde1c:	add	x3, x29, #0x28
   cde20:	mov	x4, xzr
   cde24:	bl	cda90 <sscanf@plt+0xc59d0>
   cde28:	mov	w19, w0
   cde2c:	tbz	w19, #31, cde90 <sscanf@plt+0xc5dd0>
   cde30:	adrp	x0, 245000 <DotNetRuntimeContractDescriptor@@V1.0+0x229c0>
   cde34:	add	x0, x0, #0xf08
   cde38:	sub	x0, x0, #0x8
   cde3c:	ldar	x0, [x0]
   cde40:	cbnz	x0, cde9c <sscanf@plt+0xc5ddc>
   cde44:	mrs	x1, tpidr_el0
   cde48:	movz	x0, #0x0, lsl #16
   cde4c:	movk	x0, #0x10
   cde50:	nop
   cde54:	nop
   cde58:	add	x0, x1, x0
   cde5c:	ldr	x20, [x0]
   cde60:	cbz	x20, cdea4 <sscanf@plt+0xc5de4>
   cde64:	mov	x1, x20
   cde68:	ldr	w0, [x1, #128]
   cde6c:	mov	w2, #0x26                  	// #38
   cde70:	cmp	w0, #0x1
   cde74:	ccmp	w0, w2, #0x4, ne	// ne = any
   cde78:	b.eq	cdeb8 <sscanf@plt+0xc5df8>  // b.none
   cde7c:	ldr	w0, [x1, #128]
   cde80:	cmp	w0, #0x4
   cde84:	b.ne	cde90 <sscanf@plt+0xc5dd0>  // b.any
   cde88:	mov	w0, wzr
   cde8c:	b	cdf70 <sscanf@plt+0xc5eb0>
   cde90:	mov	w0, w19
   cde94:	bl	c9b20 <sscanf@plt+0xc1a60>
   cde98:	b	cdf70 <sscanf@plt+0xc5eb0>
   cde9c:	bl	263d8 <sscanf@plt+0x1e318>
   cdea0:	b	cde44 <sscanf@plt+0xc5d84>
   cdea4:	adrp	x1, 132000 <sscanf@plt+0x129f40>
   cdea8:	add	x1, x1, #0x940
   cdeac:	blr	x1
   cdeb0:	mov	x20, x0
   cdeb4:	b	cde64 <sscanf@plt+0xc5da4>
   cdeb8:	ldr	x0, [x29, #16]
   cdebc:	strb	wzr, [x0, #24]
   cdec0:	ldr	x1, [x29, #32]
   cdec4:	ldp	w3, w2, [x29, #24]
   cdec8:	add	w3, w3, #0x3e7
   cdecc:	mov	w4, #0x4dd3                	// #19923
   cded0:	movk	w4, #0x1062, lsl #16
   cded4:	smull	x3, w4, w3
   cded8:	asr	x3, x3, #32
   cdedc:	asr	w4, w3, #6
   cdee0:	add	w3, w4, w3, lsr #31
   cdee4:	ldr	w0, [x0, #12]
   cdee8:	bl	cd970 <sscanf@plt+0xc58b0>
   cdeec:	mov	w19, w0
   cdef0:	tbz	w19, #31, cdf40 <sscanf@plt+0xc5e80>
   cdef4:	adrp	x0, 245000 <DotNetRuntimeContractDescriptor@@V1.0+0x229c0>
   cdef8:	add	x0, x0, #0xf08
   cdefc:	sub	x0, x0, #0x8
   cdf00:	ldar	x0, [x0]
   cdf04:	cbnz	x0, cdf98 <sscanf@plt+0xc5ed8>
   cdf08:	mrs	x1, tpidr_el0
   cdf0c:	movz	x0, #0x0, lsl #16
   cdf10:	movk	x0, #0x10
   cdf14:	nop
   cdf18:	nop
   cdf1c:	add	x0, x1, x0
   cdf20:	ldr	x20, [x0]
   cdf24:	cbz	x20, cdfa0 <sscanf@plt+0xc5ee0>
   cdf28:	mov	x1, x20
   cdf2c:	ldr	w0, [x1, #128]
   cdf30:	cmp	w0, #0x4
   cdf34:	b.ne	cdf40 <sscanf@plt+0xc5e80>  // b.any
   cdf38:	mov	w0, wzr
   cdf3c:	b	cdf48 <sscanf@plt+0xc5e88>
   cdf40:	mov	w0, w19
   cdf44:	bl	c9b20 <sscanf@plt+0xc1a60>
   cdf48:	adrp	x16, 1d3000 <sscanf@plt+0x1caf40>
   cdf4c:	add	x16, x16, #0xe10
   cdf50:	ldr	x16, [x16]
   cdf54:	ldr	x17, [x29, #56]
   cdf58:	cmp	x16, x17
   cdf5c:	b.eq	cdf64 <sscanf@plt+0xc5ea4>  // b.none
   cdf60:	bl	3ee58 <sscanf@plt+0x36d98>
   cdf64:	ldp	x19, x20, [sp, #64]
   cdf68:	ldp	x29, x30, [sp], #80
   cdf6c:	ret
   cdf70:	adrp	x16, 1d3000 <sscanf@plt+0x1caf40>
   cdf74:	add	x16, x16, #0xe10
   cdf78:	ldr	x16, [x16]
   cdf7c:	ldr	x17, [x29, #56]
   cdf80:	cmp	x16, x17
   cdf84:	b.eq	cdf8c <sscanf@plt+0xc5ecc>  // b.none
   cdf88:	bl	3ee58 <sscanf@plt+0x36d98>
   cdf8c:	ldp	x19, x20, [sp, #64]
   cdf90:	ldp	x29, x30, [sp], #80
   cdf94:	ret
   cdf98:	bl	263d8 <sscanf@plt+0x1e318>
   cdf9c:	b	cdf08 <sscanf@plt+0xc5e48>
   cdfa0:	adrp	x1, 132000 <sscanf@plt+0x129f40>
   cdfa4:	add	x1, x1, #0x940
   cdfa8:	blr	x1
   cdfac:	mov	x20, x0
   cdfb0:	b	cdf28 <sscanf@plt+0xc5e68>
   cdfb4:	stp	x29, x30, [sp, #-32]!
   cdfb8:	stp	x19, x20, [sp, #16]
   cdfbc:	adr	x0, cdeb8 <sscanf@plt+0xc5df8>
   cdfc0:	ldp	x19, x20, [sp, #16]
   cdfc4:	ldp	x29, x30, [sp], #32
   cdfc8:	ret
