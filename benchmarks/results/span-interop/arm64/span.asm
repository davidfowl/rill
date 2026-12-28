Rill_Rill_Native__Write
   cc0e0:	stp	x29, x30, [sp, #-64]!
   cc0e4:	stp	x19, x20, [sp, #16]
   cc0e8:	stp	x21, x22, [sp, #32]
   cc0ec:	stp	x23, x24, [sp, #48]
   cc0f0:	mov	x29, sp
   cc0f4:	mov	x19, x0
   cc0f8:	mov	x20, x1
   cc0fc:	mov	w21, w2
   cc100:	adrp	x22, 255000 <DotNetRuntimeContractDescriptor@@V1.0+0x229b0>
   cc104:	add	x22, x22, #0xfe8
   cc108:	sub	x0, x22, #0x8
   cc10c:	ldar	x0, [x0]
   cc110:	cbnz	x0, cc190 <sscanf@plt+0xc40c0>
   cc114:	mov	w21, w21
   cc118:	mov	x2, x21
   cc11c:	ldrb	w0, [x22]
   cc120:	cbnz	w0, cc12c <sscanf@plt+0xc405c>
   cc124:	ldrb	w0, [x22, #1]
   cc128:	cbz	w0, cc134 <sscanf@plt+0xc4064>
   cc12c:	mov	w3, wzr
   cc130:	b	cc138 <sscanf@plt+0xc4068>
   cc134:	mov	w3, #0x4000                	// #16384
   cc138:	mov	x0, x19
   cc13c:	mov	x1, x20
   cc140:	bl	cb8b0 <sscanf@plt+0xc37e0>
   cc144:	mov	w23, w0
   cc148:	tbz	w23, #31, cc178 <sscanf@plt+0xc40a8>
   cc14c:	mrs	x1, tpidr_el0
   cc150:	movz	x0, #0x0, lsl #16
   cc154:	movk	x0, #0x10
   cc158:	nop
   cc15c:	nop
   cc160:	add	x0, x1, x0
   cc164:	ldr	x24, [x0]
   cc168:	cbz	x24, cc198 <sscanf@plt+0xc40c8>
   cc16c:	ldr	w0, [x24, #128]
   cc170:	cmp	w0, #0x4
   cc174:	b.eq	cc118 <sscanf@plt+0xc4048>  // b.none
   cc178:	mov	w0, w23
   cc17c:	ldp	x23, x24, [sp, #48]
   cc180:	ldp	x21, x22, [sp, #32]
   cc184:	ldp	x19, x20, [sp, #16]
   cc188:	ldp	x29, x30, [sp], #64
   cc18c:	ret
   cc190:	bl	263d8 <sscanf@plt+0x1e308>
   cc194:	b	cc114 <sscanf@plt+0xc4044>
   cc198:	adrp	x1, 134000 <sscanf@plt+0x12bf30>
   cc19c:	add	x1, x1, #0xe40
   cc1a0:	blr	x1
   cc1a4:	mov	x24, x0
   cc1a8:	b	cc16c <sscanf@plt+0xc409c>
Rill_Rill_Native__recv
   cb760:	stp	x29, x30, [sp, #-192]!
   cb764:	stp	x19, x20, [sp, #112]
   cb768:	stp	x21, x22, [sp, #128]
   cb76c:	stp	x23, x24, [sp, #144]
   cb770:	stp	x25, x26, [sp, #160]
   cb774:	stp	x27, x28, [sp, #176]
   cb778:	mov	x29, sp
   cb77c:	str	xzr, [x29, #104]
   cb780:	mov	x20, x0
   cb784:	mov	x19, x1
   cb788:	mov	x21, x2
   cb78c:	mov	w22, w3
   cb790:	adrp	x0, 255000 <DotNetRuntimeContractDescriptor@@V1.0+0x229b0>
   cb794:	add	x0, x0, #0xfe8
   cb798:	sub	x0, x0, #0x8
   cb79c:	ldar	x0, [x0]
   cb7a0:	cbnz	x0, cb880 <sscanf@plt+0xc37b0>
   cb7a4:	adrp	x0, 230000 <sscanf@plt+0x227f30>
   cb7a8:	add	x0, x0, #0x420
   cb7ac:	ldr	x23, [x0]
   cb7b0:	cbnz	x23, cb7c8 <sscanf@plt+0xc36f8>
   cb7b4:	adrp	x0, 230000 <sscanf@plt+0x227f30>
   cb7b8:	add	x0, x0, #0x420
   cb7bc:	bl	1365c0 <sscanf@plt+0x12e4f0>
   cb7c0:	mov	x24, x0
   cb7c4:	b	cb7cc <sscanf@plt+0xc36fc>
   cb7c8:	mov	x24, x23
   cb7cc:	str	x19, [x29, #104]
   cb7d0:	mov	w0, wzr
   cb7d4:	bl	272f0 <sscanf@plt+0x1f220>
   cb7d8:	mov	x0, x20
   cb7dc:	stur	x0, [x29, #44]
   cb7e0:	mov	x1, x19
   cb7e4:	stur	x1, [x29, #36]
   cb7e8:	mov	x2, x21
   cb7ec:	stur	x2, [x29, #28]
   cb7f0:	mov	w3, w22
   cb7f4:	str	w3, [x29, #52]
   cb7f8:	add	x0, x29, #0x40
   cb7fc:	bl	3e8b0 <sscanf@plt+0x367e0>
   cb800:	ldur	x0, [x29, #44]
   cb804:	ldur	x1, [x29, #36]
   cb808:	ldur	x2, [x29, #28]
   cb80c:	ldr	w3, [x29, #52]
   cb810:	blr	x24
   cb814:	mov	w19, w0
   cb818:	add	x0, x29, #0x40
   cb81c:	bl	3e8f4 <sscanf@plt+0x36824>
   cb820:	mrs	x1, tpidr_el0
   cb824:	movz	x0, #0x0, lsl #16
   cb828:	movk	x0, #0x10
   cb82c:	nop
   cb830:	nop
   cb834:	add	x0, x1, x0
   cb838:	ldr	x20, [x0]
   cb83c:	cbz	x20, cb888 <sscanf@plt+0xc37b8>
   cb840:	str	x20, [x29, #56]
   cb844:	bl	272d8 <sscanf@plt+0x1f208>
   cb848:	ldr	x20, [x29, #56]
   cb84c:	str	w0, [x20, #128]
   cb850:	adrp	x0, 239000 <DotNetRuntimeContractDescriptor@@V1.0+0x69b0>
   cb854:	add	x0, x0, #0x4e8
   cb858:	ldr	w0, [x0]
   cb85c:	cbnz	w0, cb89c <sscanf@plt+0xc37cc>
   cb860:	mov	w0, w19
   cb864:	ldp	x27, x28, [sp, #176]
   cb868:	ldp	x25, x26, [sp, #160]
   cb86c:	ldp	x23, x24, [sp, #144]
   cb870:	ldp	x21, x22, [sp, #128]
   cb874:	ldp	x19, x20, [sp, #112]
   cb878:	ldp	x29, x30, [sp], #192
   cb87c:	ret
   cb880:	bl	263d8 <sscanf@plt+0x1e308>
   cb884:	b	cb7a4 <sscanf@plt+0xc36d4>
   cb888:	adrp	x1, 134000 <sscanf@plt+0x12bf30>
   cb88c:	add	x1, x1, #0xe40
   cb890:	blr	x1
   cb894:	str	x0, [x29, #56]
   cb898:	b	cb844 <sscanf@plt+0xc3774>
   cb89c:	bl	3e808 <sscanf@plt+0x36738>
   cb8a0:	b	cb860 <sscanf@plt+0xc3790>
Rill_Rill_Native__send
   cb8b0:	stp	x29, x30, [sp, #-192]!
   cb8b4:	stp	x19, x20, [sp, #112]
   cb8b8:	stp	x21, x22, [sp, #128]
   cb8bc:	stp	x23, x24, [sp, #144]
   cb8c0:	stp	x25, x26, [sp, #160]
   cb8c4:	stp	x27, x28, [sp, #176]
   cb8c8:	mov	x29, sp
   cb8cc:	str	xzr, [x29, #104]
   cb8d0:	mov	x20, x0
   cb8d4:	mov	x19, x1
   cb8d8:	mov	x21, x2
   cb8dc:	mov	w22, w3
   cb8e0:	adrp	x0, 255000 <DotNetRuntimeContractDescriptor@@V1.0+0x229b0>
   cb8e4:	add	x0, x0, #0xfe8
   cb8e8:	sub	x0, x0, #0x8
   cb8ec:	ldar	x0, [x0]
   cb8f0:	cbnz	x0, cb9d0 <sscanf@plt+0xc3900>
   cb8f4:	adrp	x0, 230000 <sscanf@plt+0x227f30>
   cb8f8:	add	x0, x0, #0x480
   cb8fc:	ldr	x23, [x0]
   cb900:	cbnz	x23, cb918 <sscanf@plt+0xc3848>
   cb904:	adrp	x0, 230000 <sscanf@plt+0x227f30>
   cb908:	add	x0, x0, #0x480
   cb90c:	bl	1365c0 <sscanf@plt+0x12e4f0>
   cb910:	mov	x24, x0
   cb914:	b	cb91c <sscanf@plt+0xc384c>
   cb918:	mov	x24, x23
   cb91c:	str	x19, [x29, #104]
   cb920:	mov	w0, wzr
   cb924:	bl	272f0 <sscanf@plt+0x1f220>
   cb928:	mov	x0, x20
   cb92c:	stur	x0, [x29, #44]
   cb930:	mov	x1, x19
   cb934:	stur	x1, [x29, #36]
   cb938:	mov	x2, x21
   cb93c:	stur	x2, [x29, #28]
   cb940:	mov	w3, w22
   cb944:	str	w3, [x29, #52]
   cb948:	add	x0, x29, #0x40
   cb94c:	bl	3e8b0 <sscanf@plt+0x367e0>
   cb950:	ldur	x0, [x29, #44]
   cb954:	ldur	x1, [x29, #36]
   cb958:	ldur	x2, [x29, #28]
   cb95c:	ldr	w3, [x29, #52]
   cb960:	blr	x24
   cb964:	mov	w19, w0
   cb968:	add	x0, x29, #0x40
   cb96c:	bl	3e8f4 <sscanf@plt+0x36824>
   cb970:	mrs	x1, tpidr_el0
   cb974:	movz	x0, #0x0, lsl #16
   cb978:	movk	x0, #0x10
   cb97c:	nop
   cb980:	nop
   cb984:	add	x0, x1, x0
   cb988:	ldr	x20, [x0]
   cb98c:	cbz	x20, cb9d8 <sscanf@plt+0xc3908>
   cb990:	str	x20, [x29, #56]
   cb994:	bl	272d8 <sscanf@plt+0x1f208>
   cb998:	ldr	x20, [x29, #56]
   cb99c:	str	w0, [x20, #128]
   cb9a0:	adrp	x0, 239000 <DotNetRuntimeContractDescriptor@@V1.0+0x69b0>
   cb9a4:	add	x0, x0, #0x4e8
   cb9a8:	ldr	w0, [x0]
   cb9ac:	cbnz	w0, cb9ec <sscanf@plt+0xc391c>
   cb9b0:	mov	w0, w19
   cb9b4:	ldp	x27, x28, [sp, #176]
   cb9b8:	ldp	x25, x26, [sp, #160]
   cb9bc:	ldp	x23, x24, [sp, #144]
   cb9c0:	ldp	x21, x22, [sp, #128]
   cb9c4:	ldp	x19, x20, [sp, #112]
   cb9c8:	ldp	x29, x30, [sp], #192
   cb9cc:	ret
   cb9d0:	bl	263d8 <sscanf@plt+0x1e308>
   cb9d4:	b	cb8f4 <sscanf@plt+0xc3824>
   cb9d8:	adrp	x1, 134000 <sscanf@plt+0x12bf30>
   cb9dc:	add	x1, x1, #0xe40
   cb9e0:	blr	x1
   cb9e4:	str	x0, [x29, #56]
   cb9e8:	b	cb994 <sscanf@plt+0xc38c4>
   cb9ec:	bl	3e808 <sscanf@plt+0x36738>
   cb9f0:	b	cb9b0 <sscanf@plt+0xc38e0>
Rill_Rill_Poller_Epoll__Wait
   d0300:	sub	sp, sp, #0x60
   d0304:	stp	x19, x20, [sp, #8]
   d0308:	stp	x21, x22, [sp, #24]
   d030c:	stp	x23, x24, [sp, #40]
   d0310:	stp	x25, x26, [sp, #56]
   d0314:	str	x27, [sp, #72]
   d0318:	stp	x29, x30, [sp, #80]
   d031c:	add	x29, sp, #0x50
   d0320:	adrp	x4, 1d6000 <sscanf@plt+0x1cdf30>
   d0324:	add	x4, x4, #0x2e0
   d0328:	ldr	x4, [x4]
   d032c:	stur	x4, [x29, #-80]
   d0330:	mov	x19, x0
   d0334:	mov	w4, w3
   d0338:	mov	x20, x1
   d033c:	mov	w21, w2
   d0340:	mov	w1, #0x10                  	// #16
   d0344:	smull	x22, w21, w1
   d0348:	lsr	x2, x22, #32
   d034c:	cmp	w2, w22, asr #31
   d0350:	b.ne	d0494 <sscanf@plt+0xc83c4>  // b.any
   d0354:	tbnz	w22, #31, d0480 <sscanf@plt+0xc83b0>
   d0358:	mov	w1, w22
   d035c:	mov	x23, x1
   d0360:	tst	x23, x23
   d0364:	b.eq	d03a0 <sscanf@plt+0xc82d0>  // b.none
   d0368:	mov	x0, x23
   d036c:	add	x0, x0, #0xf
   d0370:	and	x0, x0, #0xfffffffffffffff0
   d0374:	subs	x0, sp, x0
   d0378:	b.vc	d0380 <sscanf@plt+0xc82b0>
   d037c:	mov	x0, xzr
   d0380:	ldr	wzr, [sp]
   d0384:	sub	x2, sp, #0x1, lsl #12
   d0388:	cmp	x2, x0
   d038c:	b.cc	d0398 <sscanf@plt+0xc82c8>  // b.lo, b.ul, b.last
   d0390:	mov	sp, x2
   d0394:	b	d0380 <sscanf@plt+0xc82b0>
   d0398:	mov	sp, x0
   d039c:	mov	x23, sp
   d03a0:	mov	x1, x23
   d03a4:	mov	w2, w22
   d03a8:	mov	x0, x19
   d03ac:	mov	w3, w21
   d03b0:	bl	d0110 <sscanf@plt+0xc8040>
   d03b4:	mov	w24, w0
   d03b8:	mov	w25, wzr
   d03bc:	mov	w2, wzr
   d03c0:	cmp	w24, #0x0
   d03c4:	b.le	d043c <sscanf@plt+0xc836c>
   d03c8:	add	w26, w2, #0x1
   d03cc:	ldr	w0, [x19, #16]
   d03d0:	mul	w0, w26, w0
   d03d4:	sub	w0, w0, #0x8
   d03d8:	cmp	w0, w22
   d03dc:	b.hi	d0480 <sscanf@plt+0xc83b0>  // b.pmore
   d03e0:	mov	w1, w0
   d03e4:	add	x1, x23, x1
   d03e8:	sub	w0, w22, w0
   d03ec:	cmp	w0, #0x8
   d03f0:	b.lt	d0488 <sscanf@plt+0xc83b8>  // b.tstop
   d03f4:	ldr	x0, [x1]
   d03f8:	cmn	x0, #0x1
   d03fc:	b.eq	d041c <sscanf@plt+0xc834c>  // b.none
   d0400:	add	w1, w25, #0x1
   d0404:	mov	w27, w1
   d0408:	cmp	w25, w21
   d040c:	b.cs	d049c <sscanf@plt+0xc83cc>  // b.hs, b.nlast
   d0410:	str	x0, [x20, w25, uxtw #3]
   d0414:	mov	w25, w27
   d0418:	b	d0430 <sscanf@plt+0xc8360>
   d041c:	ldr	w0, [x19, #20]
   d0420:	mov	w1, wzr
   d0424:	bl	cc540 <sscanf@plt+0xc4470>
   d0428:	add	x0, x19, #0x8
   d042c:	stlr	wzr, [x0]
   d0430:	mov	w2, w26
   d0434:	cmp	w2, w24
   d0438:	b.lt	d03c8 <sscanf@plt+0xc82f8>  // b.tstop
   d043c:	mov	w0, w25
   d0440:	adrp	x16, 1d6000 <sscanf@plt+0x1cdf30>
   d0444:	add	x16, x16, #0x2e0
   d0448:	ldr	x16, [x16]
   d044c:	ldur	x17, [x29, #-80]
   d0450:	cmp	x16, x17
   d0454:	b.eq	d045c <sscanf@plt+0xc838c>  // b.none
   d0458:	bl	3ee64 <sscanf@plt+0x36d94>
   d045c:	sub	sp, x29, #0x50
   d0460:	ldp	x29, x30, [sp, #80]
   d0464:	ldr	x27, [sp, #72]
   d0468:	ldp	x25, x26, [sp, #56]
   d046c:	ldp	x23, x24, [sp, #40]
   d0470:	ldp	x21, x22, [sp, #24]
   d0474:	ldp	x19, x20, [sp, #8]
   d0478:	add	sp, sp, #0x60
   d047c:	ret
   d0480:	bl	fbf10 <sscanf@plt+0xf3e40>
   d0484:	brk	#0xf000
   d0488:	mov	w0, #0x28                  	// #40
   d048c:	bl	fc250 <sscanf@plt+0xf4180>
   d0490:	brk	#0xf000
   d0494:	bl	136dd0 <sscanf@plt+0x12ed00>
   d0498:	brk	#0xf000
   d049c:	bl	136da0 <sscanf@plt+0x12ecd0>
   d04a0:	brk	#0xf000
Rill_Rill_Poller_Epoll__WaitNative
   d0110:	stp	x29, x30, [sp, #-80]!
   d0114:	stp	x19, x20, [sp, #64]
   d0118:	mov	x29, sp
   d011c:	stp	xzr, xzr, [x29, #40]
   d0120:	stp	x1, x0, [x29, #24]
   d0124:	stp	w4, w3, [x29, #56]
   d0128:	mov	w5, w3
   d012c:	mov	w3, #0x4dd3                	// #19923
   d0130:	movk	w3, #0x1062, lsl #16
   d0134:	smull	x3, w3, w4
   d0138:	asr	x3, x3, #32
   d013c:	asr	w2, w3, #6
   d0140:	add	w3, w2, w3, lsr #31
   d0144:	mov	w2, #0x3e8                 	// #1000
   d0148:	msub	w3, w3, w2, w4
   d014c:	cbz	w3, d021c <sscanf@plt+0xc814c>
   d0150:	ldrb	w3, [x0, #24]
   d0154:	cbz	w3, d021c <sscanf@plt+0xc814c>
   d0158:	mov	w3, #0x3e8                 	// #1000
   d015c:	smull	x3, w4, w3
   d0160:	stp	xzr, x3, [x29, #40]
   d0164:	ldr	w2, [x0, #12]
   d0168:	add	x3, x29, #0x28
   d016c:	mov	w0, w2
   d0170:	mov	w2, w5
   d0174:	mov	x4, xzr
   d0178:	bl	cfdb0 <sscanf@plt+0xc7ce0>
   d017c:	mov	w19, w0
   d0180:	tbz	w19, #31, d01e4 <sscanf@plt+0xc8114>
   d0184:	adrp	x0, 255000 <DotNetRuntimeContractDescriptor@@V1.0+0x229b0>
   d0188:	add	x0, x0, #0xfe8
   d018c:	sub	x0, x0, #0x8
   d0190:	ldar	x0, [x0]
   d0194:	cbnz	x0, d01f0 <sscanf@plt+0xc8120>
   d0198:	mrs	x1, tpidr_el0
   d019c:	movz	x0, #0x0, lsl #16
   d01a0:	movk	x0, #0x10
   d01a4:	nop
   d01a8:	nop
   d01ac:	add	x0, x1, x0
   d01b0:	ldr	x20, [x0]
   d01b4:	cbz	x20, d01f8 <sscanf@plt+0xc8128>
   d01b8:	mov	x1, x20
   d01bc:	ldr	w0, [x1, #128]
   d01c0:	mov	w2, #0x26                  	// #38
   d01c4:	cmp	w0, #0x1
   d01c8:	ccmp	w0, w2, #0x4, ne	// ne = any
   d01cc:	b.eq	d020c <sscanf@plt+0xc813c>  // b.none
   d01d0:	ldr	w0, [x1, #128]
   d01d4:	cmp	w0, #0x4
   d01d8:	b.ne	d01e4 <sscanf@plt+0xc8114>  // b.any
   d01dc:	mov	w0, wzr
   d01e0:	b	d02ac <sscanf@plt+0xc81dc>
   d01e4:	mov	w0, w19
   d01e8:	bl	cbb60 <sscanf@plt+0xc3a90>
   d01ec:	b	d02ac <sscanf@plt+0xc81dc>
   d01f0:	bl	263d8 <sscanf@plt+0x1e308>
   d01f4:	b	d0198 <sscanf@plt+0xc80c8>
   d01f8:	adrp	x1, 134000 <sscanf@plt+0x12bf30>
   d01fc:	add	x1, x1, #0xe40
   d0200:	blr	x1
   d0204:	mov	x20, x0
   d0208:	b	d01b8 <sscanf@plt+0xc80e8>
   d020c:	ldr	x0, [x29, #32]
   d0210:	strb	wzr, [x0, #24]
   d0214:	ldr	x1, [x29, #24]
   d0218:	ldp	w4, w5, [x29, #56]
   d021c:	ldr	w0, [x0, #12]
   d0220:	add	w3, w4, #0x3e7
   d0224:	mov	w2, #0x4dd3                	// #19923
   d0228:	movk	w2, #0x1062, lsl #16
   d022c:	smull	x3, w2, w3
   d0230:	asr	x3, x3, #32
   d0234:	asr	w2, w3, #6
   d0238:	add	w3, w2, w3, lsr #31
   d023c:	mov	w2, w5
   d0240:	bl	cfc80 <sscanf@plt+0xc7bb0>
   d0244:	mov	w19, w0
   d0248:	tbz	w19, #31, d0298 <sscanf@plt+0xc81c8>
   d024c:	adrp	x0, 255000 <DotNetRuntimeContractDescriptor@@V1.0+0x229b0>
   d0250:	add	x0, x0, #0xfe8
   d0254:	sub	x0, x0, #0x8
   d0258:	ldar	x0, [x0]
   d025c:	cbnz	x0, d02b8 <sscanf@plt+0xc81e8>
   d0260:	mrs	x1, tpidr_el0
   d0264:	movz	x0, #0x0, lsl #16
   d0268:	movk	x0, #0x10
   d026c:	nop
   d0270:	nop
   d0274:	add	x0, x1, x0
   d0278:	ldr	x20, [x0]
   d027c:	cbz	x20, d02c0 <sscanf@plt+0xc81f0>
   d0280:	mov	x1, x20
   d0284:	ldr	w0, [x1, #128]
   d0288:	cmp	w0, #0x4
   d028c:	b.ne	d0298 <sscanf@plt+0xc81c8>  // b.any
   d0290:	mov	w0, wzr
   d0294:	b	d02a0 <sscanf@plt+0xc81d0>
   d0298:	mov	w0, w19
   d029c:	bl	cbb60 <sscanf@plt+0xc3a90>
   d02a0:	ldp	x19, x20, [sp, #64]
   d02a4:	ldp	x29, x30, [sp], #80
   d02a8:	ret
   d02ac:	ldp	x19, x20, [sp, #64]
   d02b0:	ldp	x29, x30, [sp], #80
   d02b4:	ret
   d02b8:	bl	263d8 <sscanf@plt+0x1e308>
   d02bc:	b	d0260 <sscanf@plt+0xc8190>
   d02c0:	adrp	x1, 134000 <sscanf@plt+0x12bf30>
   d02c4:	add	x1, x1, #0xe40
   d02c8:	blr	x1
   d02cc:	mov	x20, x0
   d02d0:	b	d0280 <sscanf@plt+0xc81b0>
   d02d4:	stp	x29, x30, [sp, #-32]!
   d02d8:	stp	x19, x20, [sp, #16]
   d02dc:	adr	x0, d020c <sscanf@plt+0xc813c>
   d02e0:	ldp	x19, x20, [sp, #16]
   d02e4:	ldp	x29, x30, [sp], #32
   d02e8:	ret
