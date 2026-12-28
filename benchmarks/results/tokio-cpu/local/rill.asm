Rill_Rill_Native__recv 0xef750 256 bytes
  +0000  push     rbp
  +0001  push     r15
  +0003  push     r14
  +0005  push     r13
  +0007  push     r12
  +0009  push     rbx
  +000a  sub      rsp,0x58
  +000e  lea      rbp,[rsp+0x80]
  +0016  mov      rbx,rdi
  +0019  mov      r15,rsi
  +001c  mov      r14,rdx
  +001f  mov      r13d,ecx
  +0022  lea      rax,[rip+0x158ed7]
  +0029  cmp      QWORD PTR [rax-0x8],0x0
  +002e  jne      ef82d
  +0034  mov      r12,QWORD PTR [rip+0x132cd5]
  +003b  test     r12,r12
  +003e  jne      ef79f
  +0040  lea      rdi,[rip+0x132cc9]
  +0047  call     1469a0  # S_P_CoreLib_Internal_Runtime_CompilerHelpers_InteropHelpers__ResolvePInvokeSlow
  +004c  mov      r12,rax
  +004f  xor      edi,edi
  +0051  call     9050  # SystemNative_SetErrNo
  +0056  mov      rdi,rbx
  +0059  mov      QWORD PTR [rbp-0x64],rdi
  +005d  mov      rsi,r15
  +0060  mov      QWORD PTR [rbp-0x6c],rsi
  +0064  mov      rdx,r14
  +0067  mov      QWORD PTR [rbp-0x74],rdx
  +006b  mov      ecx,r13d
  +006e  mov      DWORD PTR [rbp-0x5c],ecx
  +0071  lea      rdi,[rbp-0x50]
  +0075  call     6f9b0  # RhpPInvoke
  +007a  mov      rdi,QWORD PTR [rbp-0x64]
  +007e  mov      rsi,QWORD PTR [rbp-0x6c]
  +0082  mov      rdx,QWORD PTR [rbp-0x74]
  +0086  mov      ecx,DWORD PTR [rbp-0x5c]
  +0089  call     r12
  +008c  mov      ebx,eax
  +008e  lea      rdi,[rbp-0x50]
  +0092  call     6f9f0  # RhpPInvokeReturn
  +0097  mov      rax,QWORD PTR fs:0x0
  +00a0  lea      rax,[rax-0x120]
  +00a7  mov      r15,QWORD PTR [rax]
  +00aa  test     r15,r15
  +00ad  je       ef837
  +00af  mov      QWORD PTR [rbp-0x58],r15
  +00b3  call     9040  # SystemNative_GetErrNo
  +00b8  mov      r15,QWORD PTR [rbp-0x58]
  +00bc  mov      DWORD PTR [r15+0x88],eax
  +00c3  cmp      DWORD PTR [rip+0x13ae26],0x0
  +00ca  jne      ef849
  +00cc  mov      eax,ebx
  +00ce  add      rsp,0x58
  +00d2  pop      rbx
  +00d3  pop      r12
  +00d5  pop      r13
  +00d7  pop      r14
  +00d9  pop      r15
  +00db  pop      rbp
  +00dc  ret
  +00dd  call     81ac  # __GetNonGCStaticBase_Rill_Rill_Native
  +00e2  jmp      ef784
  +00e7  mov      rdi,rax
  +00ea  lea      rax,[rip+0x55b4f]
  +00f1  call     rax
  +00f3  mov      QWORD PTR [rbp-0x58],rax
  +00f7  jmp      ef803
  +00f9  call     6f950  # RhpGcPoll
  +00fe  jmp      ef81c

Rill_Rill_Native__send 0xef850 256 bytes
  +0000  push     rbp
  +0001  push     r15
  +0003  push     r14
  +0005  push     r13
  +0007  push     r12
  +0009  push     rbx
  +000a  sub      rsp,0x58
  +000e  lea      rbp,[rsp+0x80]
  +0016  mov      rbx,rdi
  +0019  mov      r15,rsi
  +001c  mov      r14,rdx
  +001f  mov      r13d,ecx
  +0022  lea      rax,[rip+0x158dd7]
  +0029  cmp      QWORD PTR [rax-0x8],0x0
  +002e  jne      ef92d
  +0034  mov      r12,QWORD PTR [rip+0x132c35]
  +003b  test     r12,r12
  +003e  jne      ef89f
  +0040  lea      rdi,[rip+0x132c29]
  +0047  call     1469a0  # S_P_CoreLib_Internal_Runtime_CompilerHelpers_InteropHelpers__ResolvePInvokeSlow
  +004c  mov      r12,rax
  +004f  xor      edi,edi
  +0051  call     9050  # SystemNative_SetErrNo
  +0056  mov      rdi,rbx
  +0059  mov      QWORD PTR [rbp-0x64],rdi
  +005d  mov      rsi,r15
  +0060  mov      QWORD PTR [rbp-0x6c],rsi
  +0064  mov      rdx,r14
  +0067  mov      QWORD PTR [rbp-0x74],rdx
  +006b  mov      ecx,r13d
  +006e  mov      DWORD PTR [rbp-0x5c],ecx
  +0071  lea      rdi,[rbp-0x50]
  +0075  call     6f9b0  # RhpPInvoke
  +007a  mov      rdi,QWORD PTR [rbp-0x64]
  +007e  mov      rsi,QWORD PTR [rbp-0x6c]
  +0082  mov      rdx,QWORD PTR [rbp-0x74]
  +0086  mov      ecx,DWORD PTR [rbp-0x5c]
  +0089  call     r12
  +008c  mov      ebx,eax
  +008e  lea      rdi,[rbp-0x50]
  +0092  call     6f9f0  # RhpPInvokeReturn
  +0097  mov      rax,QWORD PTR fs:0x0
  +00a0  lea      rax,[rax-0x120]
  +00a7  mov      r15,QWORD PTR [rax]
  +00aa  test     r15,r15
  +00ad  je       ef937
  +00af  mov      QWORD PTR [rbp-0x58],r15
  +00b3  call     9040  # SystemNative_GetErrNo
  +00b8  mov      r15,QWORD PTR [rbp-0x58]
  +00bc  mov      DWORD PTR [r15+0x88],eax
  +00c3  cmp      DWORD PTR [rip+0x13ad26],0x0
  +00ca  jne      ef949
  +00cc  mov      eax,ebx
  +00ce  add      rsp,0x58
  +00d2  pop      rbx
  +00d3  pop      r12
  +00d5  pop      r13
  +00d7  pop      r14
  +00d9  pop      r15
  +00db  pop      rbp
  +00dc  ret
  +00dd  call     81ac  # __GetNonGCStaticBase_Rill_Rill_Native
  +00e2  jmp      ef884
  +00e7  mov      rdi,rax
  +00ea  lea      rax,[rip+0x55a4f]
  +00f1  call     rax
  +00f3  mov      QWORD PTR [rbp-0x58],rax
  +00f7  jmp      ef903
  +00f9  call     6f950  # RhpGcPoll
  +00fe  jmp      ef91c

Rill_Rill_Native__Write 0xefee0 181 bytes
  +005d  call     ef850  # Rill_Rill_Native__send
  +009d  call     81ac  # __GetNonGCStaticBase_Rill_Rill_Native
  +00ae  call     rax

Rill_Rill_PendingWrite__Send 0xf1ec0 173 bytes
  +001f  call     13a9c0  # S_P_CoreLib_System_Runtime_TypeCast__IsInstanceOfAny
  +0050  jmp      f1ce0  # Rill_Rill_SharedPayload__Send
  +0058  call     f1e40  # Rill_Rill_PendingWrite__get_Span
  +0075  jmp      efee0  # Rill_Rill_Native__Write
  +00a2  jmp      efee0  # Rill_Rill_Native__Write
  +00a7  call     119130  # S_P_CoreLib_System_ThrowHelper__ThrowArgumentOutOfRangeException

Rill_Rill_Poller_Epoll__WaitNative 0xf36f0 480 bytes
  +0086  call     f3430  # Rill_Rill_Poller_Epoll__epoll_pwait2
  +00e1  call     efa50  # Rill_Rill_Native__Check
  +00eb  call     81ac  # __GetNonGCStaticBase_Rill_Rill_Native
  +00fc  call     rax
  +0135  call     f3350  # Rill_Rill_Poller_Epoll__epoll_wait
  +0178  call     efa50  # Rill_Rill_Native__Check
  +018d  call     16c60  # RhpFallbackFailFast
  +01ac  call     16c60  # RhpFallbackFailFast
  +01bb  call     81ac  # __GetNonGCStaticBase_Rill_Rill_Native
  +01cc  call     rax

RillAot_MatchedProtocol__Step 0xf4a60 212 bytes
  +0000  push     rbp
  +0001  push     r15
  +0003  push     r14
  +0005  push     r13
  +0007  push     r12
  +0009  push     rbx
  +000a  sub      rsp,0x68
  +000e  lea      rbp,[rsp+0x90]
  +0016  xor      eax,eax
  +0018  mov      QWORD PTR [rbp-0x38],rax
  +001c  mov      QWORD PTR [rbp-0x30],r9
  +0020  mov      rbx,rdi
  +0023  mov      r15d,esi
  +0026  mov      r14,rdx
  +0029  mov      r13d,ecx
  +002c  mov      r12,r8
  +002f  cmp      QWORD PTR [rip+0x12dac9],0x0
  +0037  jne      f4aaf
  +0039  lea      rdi,[rip+0x12dac0]
  +0040  call     1469a0  # S_P_CoreLib_Internal_Runtime_CompilerHelpers_InteropHelpers__ResolvePInvokeSlow
  +0045  mov      QWORD PTR [rbp-0x40],rax
  +0049  mov      rax,QWORD PTR [rbp-0x30]
  +004d  jmp      f4abe
  +004f  mov      rax,QWORD PTR [rbp-0x30]
  +0053  mov      rdi,QWORD PTR [rip+0x12daa6]
  +005a  mov      QWORD PTR [rbp-0x40],rdi
  +005e  mov      QWORD PTR [rbp-0x38],rbx
  +0062  mov      rdi,rbx
  +0065  mov      QWORD PTR [rbp-0x78],rdi
  +0069  mov      esi,r15d
  +006c  mov      DWORD PTR [rbp-0x6c],esi
  +006f  mov      rdx,r14
  +0072  mov      QWORD PTR [rbp-0x80],rdx
  +0076  mov      ecx,r13d
  +0079  mov      DWORD PTR [rbp-0x70],ecx
  +007c  mov      r8,r12
  +007f  mov      QWORD PTR [rbp-0x88],r8
  +0086  mov      r9,rax
  +0089  mov      QWORD PTR [rbp-0x90],r9
  +0090  lea      rdi,[rbp-0x68]
  +0094  call     6f9b0  # RhpPInvoke
  +0099  mov      rdi,QWORD PTR [rbp-0x78]
  +009d  mov      esi,DWORD PTR [rbp-0x6c]
  +00a0  mov      rdx,QWORD PTR [rbp-0x80]
  +00a4  mov      ecx,DWORD PTR [rbp-0x70]
  +00a7  mov      r8,QWORD PTR [rbp-0x88]
  +00ae  mov      r9,QWORD PTR [rbp-0x90]
  +00b5  mov      rbx,QWORD PTR [rbp-0x40]
  +00b9  call     rbx
  +00bb  lea      rdi,[rbp-0x68]
  +00bf  call     6f9f0  # RhpPInvokeReturn
  +00c4  nop
  +00c5  add      rsp,0x68
  +00c9  pop      rbx
  +00ca  pop      r12
  +00cc  pop      r13
  +00ce  pop      r14
  +00d0  pop      r15
  +00d2  pop      rbp
  +00d3  ret

RillAot_MatchedProtocol__OnRead 0xf4d40 827 bytes
  +00a4  call     6f3f0  # RhpNewArrayFast
  +00af  call     704c0  # RhpCheckedAssignRef
  +016c  call     f4a60  # RillAot_MatchedProtocol__Step
  +019f  call     eec90  # Rill_Rill_ConnectionContext__Consume
  +01d0  call     eee40  # Rill_Rill_ConnectionContext__DelayTicks
  +01d8  call     9bb0  # SystemNative_GetTimestamp
  +021e  call     f2390  # Rill_Rill_Timers__Schedule
  +025a  call     eed90  # Rill_Rill_ConnectionContext__CheckRange
  +026d  call     704c0  # RhpCheckedAssignRef
  +02ab  call     82ac  # __GetGCStaticBase_RillAot_MatchedProtocol
  +02bf  call     rax
  +02c9  call     81cc  # __GetNonGCStaticBase_RillAot_MatchedProtocol
  +02d7  call     82ac  # __GetGCStaticBase_RillAot_MatchedProtocol
  +02e9  call     81cc  # __GetNonGCStaticBase_RillAot_MatchedProtocol
  +02f7  call     6f950  # RhpGcPoll
  +0308  call     6f2c0  # RhpNewFast
  +031a  call     114790  # S_P_CoreLib_System_InvalidOperationException___ctor_0
  +0322  call     6f5c0  # RhpThrowEx
  +032f  call     1129a0  # S_P_CoreLib_System_ArgumentNullException__Throw
  +0335  call     147490  # S_P_CoreLib_Internal_Runtime_CompilerHelpers_ThrowHelpers__ThrowOverflowException

Rill_Rill_Server_2_Shard<RillAot_MatchedProtocol__RillAot_MatchedState>__Loop 0x1591e0 1650 bytes
  +00cf  call     157140  # Rill_Rill_Server_2<RillAot_MatchedProtocol__RillAot_MatchedState>__get_IdleWaitUs
  +0100  call     1674c0  # S_P_CoreLib_System_Collections_Concurrent_ConcurrentQueueSegment_1<Int32>__TryPeek
  +012c  call     1674c0  # S_P_CoreLib_System_Collections_Concurrent_ConcurrentQueueSegment_1<Int32>__TryPeek
  +014f  call     1673c0  # S_P_CoreLib_System_Collections_Concurrent_ConcurrentQueueSegment_1<Int32>__TryDequeue
  +0166  call     167240  # S_P_CoreLib_System_Collections_Concurrent_ConcurrentQueue_1<Int32>__TryDequeueSlow
  +0176  call     158f10  # Rill_Rill_Server_2_Shard<RillAot_MatchedProtocol__RillAot_MatchedState>__Push
  +01c7  call     9bb0  # SystemNative_GetTimestamp
  +01d5  call     159100  # Rill_Rill_Server_2_Shard<RillAot_MatchedProtocol__RillAot_MatchedState>__RunTimers
  +0212  call     f2dd0  # Rill_Rill_Timers__Timeout
  +0237  call     f38e0  # Rill_Rill_Poller_Epoll__Wait
  +024d  call     f09a0  # Rill_Rill_PollRing__Wait
  +02dc  call     158b30  # Rill_Rill_Server_2_Shard<RillAot_MatchedProtocol__RillAot_MatchedState>__Notify
  +0318  call     158b30  # Rill_Rill_Server_2_Shard<RillAot_MatchedProtocol__RillAot_MatchedState>__Notify
  +0328  call     159020  # Rill_Rill_Server_2_Shard<RillAot_MatchedProtocol__RillAot_MatchedState>__PopShared
  +038f  call     159020  # Rill_Rill_Server_2_Shard<RillAot_MatchedProtocol__RillAot_MatchedState>__PopShared
  +03c7  call     158430  # Rill_Rill_Server_2_Slots<RillAot_MatchedProtocol__RillAot_MatchedState>__Entry
  +046e  call     159940  # Rill_Rill_Server_2_Shard<RillAot_MatchedProtocol__RillAot_MatchedState>__Service
  +04bf  call     70450  # RhpAssignRef
  +0502  call     163ec0  # S_P_CoreLib_System_Buffers_SharedArrayPool_1<UInt8>__Return
  +0532  call     158d40  # Rill_Rill_Server_2_Shard<RillAot_MatchedProtocol__RillAot_MatchedState>__Publish
  +0549  call     157f40  # Rill_Rill_Server_2<RillAot_MatchedProtocol__RillAot_MatchedState>__Drop
  +0553  call     6f950  # RhpGcPoll
  +055d  call     870e  # __GetGCStaticBase_S_P_CoreLib_System_Buffers_ArrayPool_1<UInt8>
  +0564  call     119190  # S_P_CoreLib_System_ThrowHelper__ThrowArgumentOutOfRange_IndexMustBeLessException
  +056a  call     147460  # S_P_CoreLib_Internal_Runtime_CompilerHelpers_ThrowHelpers__ThrowIndexOutOfRangeException
  +05a4  call     163ec0  # S_P_CoreLib_System_Buffers_SharedArrayPool_1<UInt8>__Return
  +05bf  call     16c60  # RhpFallbackFailFast
  +05d0  call     119130  # S_P_CoreLib_System_ThrowHelper__ThrowArgumentOutOfRangeException
  +05d6  call     870e  # __GetGCStaticBase_S_P_CoreLib_System_Buffers_ArrayPool_1<UInt8>
  +05dd  call     147490  # S_P_CoreLib_Internal_Runtime_CompilerHelpers_ThrowHelpers__ThrowOverflowException
  +05f2  call     121e20  # S_P_CoreLib_System_Threading_Interlocked__Increment_0
  +0618  call     157a40  # Rill_Rill_Server_2<RillAot_MatchedProtocol__RillAot_MatchedState>__Fail
  +0643  call     870e  # __GetGCStaticBase_S_P_CoreLib_System_Buffers_ArrayPool_1<UInt8>
  +0662  call     163ec0  # S_P_CoreLib_System_Buffers_SharedArrayPool_1<UInt8>__Return

Rill_Rill_Server_2_Shard<RillAot_MatchedProtocol__RillAot_MatchedState>__Service 0x159940 1913 bytes
  +006d  call     159860  # Rill_Rill_Server_2_Shard<RillAot_MatchedProtocol__RillAot_MatchedState>__StartTurn
  +0222  call     9bb0  # SystemNative_GetTimestamp
  +0383  call     f4d40  # RillAot_MatchedProtocol__OnRead
  +03df  call     eea90  # Rill_Rill_Connection__Tail
  +046e  call     ef750  # Rill_Rill_Native__recv
  +049b  call     ef750  # Rill_Rill_Native__recv
  +04c1  call     efb10  # Rill_Rill_Native__Again
  +058b  call     f1ec0  # Rill_Rill_PendingWrite__Send
  +05b6  call     efb10  # Rill_Rill_Native__Again
  +0669  call     70450  # RhpAssignRef
  +06e3  call     rax
  +06ed  call     6f950  # RhpGcPoll
  +0705  call     81ac  # __GetNonGCStaticBase_Rill_Rill_Native
  +070f  call     82ac  # __GetGCStaticBase_RillAot_MatchedProtocol
  +0723  call     rax
  +0734  call     81ac  # __GetNonGCStaticBase_Rill_Rill_Native
  +0753  call     6f2c0  # RhpNewFast
  +0765  call     114790  # S_P_CoreLib_System_InvalidOperationException___ctor_0
  +076d  call     6f5c0  # RhpThrowEx
  +0773  call     119130  # S_P_CoreLib_System_ThrowHelper__ThrowArgumentOutOfRangeException
