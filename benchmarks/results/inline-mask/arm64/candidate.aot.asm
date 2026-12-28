RillAot_Rill_Samples_WebSocketFrame__Decode 540 bytes
RillAot:     file format elf64-littleaarch64
Disassembly of section __managedcode:
00000000000d61c0 <__managedcode+0xcfc0>:
   d61c0:	stp	x29, x30, [sp, #-16]!
   d61c4:	mov	x29, sp
   d61c8:	cmp	w1, w3
   d61cc:	b.gt	d63cc <sscanf@plt+0xce2fc>
   d61d0:	mov	w3, w1
   d61d4:	mov	w5, wzr
   d61d8:	cmp	w3, #0x10
   d61dc:	b.lt	d62c4 <sscanf@plt+0xce1f4>  // b.tstop
   d61e0:	dup	v16.4s, w4
   d61e4:	cmp	w3, #0x40
   d61e8:	b.lt	d6288 <sscanf@plt+0xce1b8>  // b.tstop
   d61ec:	lsr	w1, w3, #6
   d61f0:	mov	w5, wzr
   d61f4:	ubfiz	x6, x5, #6, #32
   d61f8:	add	x7, x0, x6
   d61fc:	add	x6, x2, x6
   d6200:	ldrsb	wzr, [x6]
   d6204:	ldrsb	wzr, [x7]
   d6208:	ldr	q17, [x7]
   d620c:	eor	v17.16b, v17.16b, v16.16b
   d6210:	str	q17, [x6]
   d6214:	add	x8, x6, #0x10
   d6218:	ldr	q17, [x7, #16]
   d621c:	eor	v17.16b, v17.16b, v16.16b
   d6220:	str	q17, [x8]
   d6224:	add	x8, x6, #0x20
   d6228:	ldr	q17, [x7, #32]
   d622c:	eor	v17.16b, v17.16b, v16.16b
   d6230:	str	q17, [x8]
   d6234:	add	x6, x6, #0x30
   d6238:	ldr	q17, [x7, #48]
   d623c:	eor	v17.16b, v17.16b, v16.16b
   d6240:	str	q17, [x6]
   d6244:	add	w5, w5, #0x1
   d6248:	cmp	w5, w1
   d624c:	b.lt	d61f4 <sscanf@plt+0xce124>  // b.tstop
   d6250:	lsl	w1, w1, #6
   d6254:	cmp	w1, w3
   d6258:	b.eq	d6340 <sscanf@plt+0xce270>  // b.none
   d625c:	cmp	w1, w3
   d6260:	b.hi	d63cc <sscanf@plt+0xce2fc>  // b.pmore
   d6264:	mov	w5, w1
   d6268:	add	x0, x0, x5
   d626c:	sub	w3, w3, w1
   d6270:	mov	w1, w1
   d6274:	add	x2, x2, x1
   d6278:	mov	w1, w3
   d627c:	mov	w5, w1
   d6280:	mov	w1, w3
   d6284:	mov	w3, w5
   d6288:	lsr	w5, w1, #4
   d628c:	lsr	w6, w3, #4
   d6290:	mov	w7, wzr
   d6294:	cbz	w5, d62c0 <sscanf@plt+0xce1f0>
   d6298:	cmp	w5, w6
   d629c:	b.gt	d6348 <sscanf@plt+0xce278>
   d62a0:	mov	x6, xzr
   d62a4:	mov	w7, w5
   d62a8:	ldr	q17, [x0, x6]
   d62ac:	eor	v17.16b, v17.16b, v16.16b
   d62b0:	str	q17, [x2, x6]
   d62b4:	add	x6, x6, #0x10
   d62b8:	sub	w7, w7, #0x1
   d62bc:	cbnz	w7, d62a8 <sscanf@plt+0xce1d8>
   d62c0:	lsl	w5, w5, #4
   d62c4:	cmp	w5, w1
   d62c8:	b.eq	d6340 <sscanf@plt+0xce270>  // b.none
   d62cc:	lsr	w6, w1, #2
   d62d0:	lsr	w7, w3, #2
   d62d4:	lsr	w5, w5, #2
   d62d8:	cmp	w5, w6
   d62dc:	b.ge	d6304 <sscanf@plt+0xce234>  // b.tcont
   d62e0:	cmp	w6, w7
   d62e4:	b.gt	d6370 <sscanf@plt+0xce2a0>
   d62e8:	mov	w7, w5
   d62ec:	ldr	w8, [x0, x7, lsl #2]
   d62f0:	eor	w8, w8, w4
   d62f4:	str	w8, [x2, x7, lsl #2]
   d62f8:	add	w5, w5, #0x1
   d62fc:	cmp	w5, w6
   d6300:	b.lt	d62e8 <sscanf@plt+0xce218>  // b.tstop
   d6304:	lsl	w5, w6, #2
   d6308:	cmp	w5, w1
   d630c:	b.ge	d6340 <sscanf@plt+0xce270>  // b.tcont
   d6310:	cmp	w1, w3
   d6314:	b.gt	d6394 <sscanf@plt+0xce2c4>
   d6318:	mov	w3, w5
   d631c:	ldrb	w6, [x0, x3, lsl #0]
   d6320:	and	w7, w5, #0x3
   d6324:	lsl	w7, w7, #3
   d6328:	lsr	w7, w4, w7
   d632c:	eor	w6, w6, w7
   d6330:	strb	w6, [x2, x3, lsl #0]
   d6334:	add	w5, w5, #0x1
   d6338:	cmp	w5, w1
   d633c:	b.lt	d6318 <sscanf@plt+0xce248>  // b.tstop
   d6340:	ldp	x29, x30, [sp], #16
   d6344:	ret
   d6348:	cmp	w7, w6
   d634c:	b.cs	d63d4 <sscanf@plt+0xce304>  // b.hs, b.nlast
   d6350:	ubfiz	x8, x7, #4, #32
   d6354:	ldr	q17, [x0, x8]
   d6358:	eor	v17.16b, v17.16b, v16.16b
   d635c:	str	q17, [x2, x8]
   d6360:	add	w7, w7, #0x1
   d6364:	cmp	w7, w5
   d6368:	b.lt	d6348 <sscanf@plt+0xce278>  // b.tstop
   d636c:	b	d62c0 <sscanf@plt+0xce1f0>
   d6370:	cmp	w5, w7
   d6374:	b.cs	d63d4 <sscanf@plt+0xce304>  // b.hs, b.nlast
   d6378:	ldr	w8, [x0, w5, uxtw #2]
   d637c:	eor	w8, w8, w4
   d6380:	str	w8, [x2, w5, uxtw #2]
   d6384:	add	w5, w5, #0x1
   d6388:	cmp	w5, w6
   d638c:	b.lt	d6370 <sscanf@plt+0xce2a0>  // b.tstop
   d6390:	b	d6304 <sscanf@plt+0xce234>
   d6394:	cmp	w5, w3
   d6398:	b.cs	d63d4 <sscanf@plt+0xce304>  // b.hs, b.nlast
   d639c:	cmp	w5, w1
   d63a0:	b.cs	d63d4 <sscanf@plt+0xce304>  // b.hs, b.nlast
   d63a4:	ldrb	w6, [x0, w5, uxtw #0]
   d63a8:	and	w7, w5, #0x3
   d63ac:	lsl	w7, w7, #3
   d63b0:	lsr	w7, w4, w7
   d63b4:	eor	w6, w6, w7
   d63b8:	strb	w6, [x2, w5, uxtw #0]
   d63bc:	add	w5, w5, #0x1
   d63c0:	cmp	w5, w1
   d63c4:	b.lt	d6394 <sscanf@plt+0xce2c4>  // b.tstop
   d63c8:	b	d6340 <sscanf@plt+0xce270>
   d63cc:	bl	fbe90 <sscanf@plt+0xf3dc0>  # S_P_CoreLib_System_ThrowHelper__ThrowArgumentOutOfRangeException
   d63d0:	brk	#0xf000
   d63d4:	bl	136d20 <sscanf@plt+0x12ec50>  # S_P_CoreLib_Internal_Runtime_CompilerHelpers_ThrowHelpers__ThrowIndexOutOfRangeException
   d63d8:	brk	#0xf000
