tokio_matched::connection::{{closure}} 0x3ead0 1766 bytes
  +0026  jmp      rax
  +0070  call     QWORD PTR [rip+0x8638a]  # memset@GLIBC_2.2.5
  +0076  call     QWORD PTR [rip+0x86054]  # __rustc::__rust_no_alloc_shim_is_unstable_v2
  +0084  call     QWORD PTR [rip+0x86036]  # __rustc::__rust_alloc_zeroed
  +0122  call     QWORD PTR [rip+0x862e0]  # core::panicking::panic_const::panic_const_async_fn_resumed
  +012f  call     QWORD PTR [rip+0x862db]  # core::panicking::panic_const::panic_const_async_fn_resumed_panic
  +0144  call     QWORD PTR [rip+0x8618e]  # alloc::raw_vec::handle_error
  +015d  call     488c0  # alloc::sync::Arc<T,A>::drop_slow
  +0169  call     4cbe0  # <tokio::io::poll_evented::PollEvented<E> as core::ops::drop::Drop>::drop
  +0176  call     QWORD PTR [rip+0x85fb4]  # close@GLIBC_2.2.5
  +017f  call     3dc70  # core::ptr::drop_in_place<tokio::runtime::io::registration::Registration>
  +018e  call     bd890
  +019b  call     QWORD PTR [rip+0x85f8f]  # close@GLIBC_2.2.5
  +01a4  call     3dc70  # core::ptr::drop_in_place<tokio::runtime::io::registration::Registration>
  +01a9  call     QWORD PTR [rip+0x85f71]  # core::panicking::panic_in_cleanup
  +01af  call     QWORD PTR [rip+0x85f6b]  # core::panicking::panic_in_cleanup
  +01b5  call     QWORD PTR [rip+0x85f65]  # core::panicking::panic_in_cleanup
  +01e6  call     QWORD PTR [rip+0x8622c]  # wire_step@Base
  +0247  call     QWORD PTR [rip+0x861d3]  # tokio::time::sleep::sleep
  +024d  call     QWORD PTR [rip+0x85e7d]  # __rustc::__rust_no_alloc_shim_is_unstable_v2
  +025d  call     QWORD PTR [rip+0x85e45]  # __rustc::__rust_alloc
  +02b4  call     QWORD PTR [rip+0x8616e]  # tokio::time::instant::Instant::now
  +02cf  call     QWORD PTR [rip+0x8615b]  # <tokio::time::instant::Instant as core::ops::arith::Add<core::time::Duration>>::add
  +02db  call     QWORD PTR [rip+0x86157]  # tokio::time::sleep::Sleep::reset
  +0365  call     QWORD PTR [rip+0x860d5]  # <tokio::time::sleep::Sleep as core::future::future::Future>::poll
  +03a1  call     QWORD PTR [rip+0x860a1]  # <tokio::net::tcp::stream::TcpStream as tokio::io::async_read::AsyncRead>::poll_read
  +040a  call     QWORD PTR [rip+0x86040]  # core::slice::index::slice_start_index_len_fail
  +047d  call     4c5a0  # <core::future::poll_fn::PollFn<F> as core::future::future::Future>::poll
  +04cc  call     QWORD PTR [rip+0x85d86]  # memmove@GLIBC_2.2.5
  +04fa  call     3da40  # core::ptr::drop_in_place<tokio::time::sleep::Sleep>
  +050c  call     QWORD PTR [rip+0x85b9e]  # __rustc::__rust_dealloc
  +052a  call     QWORD PTR [rip+0x85b80]  # __rustc::__rust_dealloc
  +053e  call     488c0  # alloc::sync::Arc<T,A>::drop_slow
  +054a  call     4cbe0  # <tokio::io::poll_evented::PollEvented<E> as core::ops::drop::Drop>::drop
  +0557  call     QWORD PTR [rip+0x85bd3]  # close@GLIBC_2.2.5
  +0560  call     3dc70  # core::ptr::drop_in_place<tokio::runtime::io::registration::Registration>
  +05a3  call     QWORD PTR [rip+0x85eaf]  # core::slice::index::slice_end_index_len_fail
  +05bb  call     QWORD PTR [rip+0x85e9f]  # core::slice::index::slice_index_order_fail
  +05d5  call     QWORD PTR [rip+0x85e7d]  # core::slice::index::slice_end_index_len_fail
  +05e7  call     QWORD PTR [rip+0x85e6b]  # core::slice::index::slice_end_index_len_fail
  +05fc  call     QWORD PTR [rip+0x85c86]  # alloc::alloc::handle_alloc_error
  +0630  call     bd890
  +0640  call     QWORD PTR [rip+0x85aea]  # close@GLIBC_2.2.5
  +0649  call     3dc70  # core::ptr::drop_in_place<tokio::runtime::io::registration::Registration>
  +0653  call     QWORD PTR [rip+0x85ac7]  # core::panicking::panic_in_cleanup
  +0669  call     3da40  # core::ptr::drop_in_place<tokio::time::sleep::Sleep>
  +0670  call     QWORD PTR [rip+0x85aaa]  # core::panicking::panic_in_cleanup
  +068e  call     3da40  # core::ptr::drop_in_place<tokio::time::sleep::Sleep>
  +06a0  call     QWORD PTR [rip+0x85a0a]  # __rustc::__rust_dealloc
  +06c2  call     QWORD PTR [rip+0x859e8]  # __rustc::__rust_dealloc
  +06da  call     QWORD PTR [rip+0x859d0]  # __rustc::__rust_dealloc
  +06e0  call     QWORD PTR [rip+0x85a3a]  # core::panicking::panic_in_cleanup

<core::future::poll_fn::PollFn<F> as core::future::future::Future>::poll 0x4c1b0 505 bytes
  +0042  call     QWORD PTR [rip+0x78d50]  # std::sys::thread_local::destructors::linux_like::register
  +0087  call     QWORD PTR [rip+0x78d13]  # <tokio::task::coop::RestoreOnPending as core::ops::drop::Drop>::drop
  +00ae  call     45990  # tokio::sync::mpsc::list::Rx<T>::pop
  +00c8  call     QWORD PTR [rip+0x78f0a]  # <tokio::sync::mpsc::bounded::Semaphore as tokio::sync::mpsc::chan::Semaphore>::add_permit
  +00dd  call     QWORD PTR [rip+0x78f1d]  # tokio::sync::task::atomic_waker::AtomicWaker::register_by_ref
  +00e9  call     45990  # tokio::sync::mpsc::list::Rx<T>::pop
  +0103  call     QWORD PTR [rip+0x78ecf]  # <tokio::sync::mpsc::bounded::Semaphore as tokio::sync::mpsc::chan::Semaphore>::add_permit
  +0127  call     QWORD PTR [rip+0x78edb]  # <tokio::sync::mpsc::bounded::Semaphore as tokio::sync::mpsc::chan::Semaphore>::is_idle
  +013b  call     QWORD PTR [rip+0x78ec7]  # <tokio::sync::mpsc::bounded::Semaphore as tokio::sync::mpsc::chan::Semaphore>::is_idle
  +0158  call     QWORD PTR [rip+0x78c6a]  # tokio::task::coop::register_waker
  +016f  call     QWORD PTR [rip+0x78c2b]  # <tokio::task::coop::RestoreOnPending as core::ops::drop::Drop>::drop
  +017f  call     QWORD PTR [rip+0x78e83]  # <tokio::sync::mpsc::bounded::Semaphore as tokio::sync::mpsc::chan::Semaphore>::is_idle
  +019a  call     QWORD PTR [rip+0x78c00]  # <tokio::task::coop::RestoreOnPending as core::ops::drop::Drop>::drop
  +01c6  call     QWORD PTR [rip+0x789c4]  # core::panicking::panic
  +01d5  call     QWORD PTR [rip+0x78875]  # close@GLIBC_2.2.5
  +01e5  call     QWORD PTR [rip+0x78bb5]  # <tokio::task::coop::RestoreOnPending as core::ops::drop::Drop>::drop
  +01ee  call     bd890
  +01f3  call     QWORD PTR [rip+0x78847]  # core::panicking::panic_in_cleanup

<core::future::poll_fn::PollFn<F> as core::future::future::Future>::poll 0x4c3b0 496 bytes
  +0019  call     QWORD PTR [rip+0x78df1]  # <tokio::sync::notify::Notified as core::future::future::Future>::poll
  +0039  jmp      rax
  +0052  jmp      rax
  +0068  call     QWORD PTR [rip+0x78ac2]  # core::panicking::panic_const::panic_const_async_fn_resumed_panic
  +0075  call     QWORD PTR [rip+0x78aad]  # core::panicking::panic_const::panic_const_async_fn_resumed
  +0082  call     QWORD PTR [rip+0x78aa8]  # core::panicking::panic_const::panic_const_async_fn_resumed_panic
  +0091  call     QWORD PTR [rip+0x78a91]  # core::panicking::panic_const::panic_const_async_fn_resumed
  +00a1  call     bd890
  +00b3  call     4c1b0  # <core::future::poll_fn::PollFn<F> as core::future::future::Future>::poll
  +00e2  call     QWORD PTR [rip+0x78d30]  # tokio::net::tcp::stream::TcpStream::from_std
  +0160  call     47990  # tokio::task::spawn::spawn
  +016b  call     QWORD PTR [rip+0x78957]  # tokio::runtime::task::state::State::drop_join_handle_fast
  +0178  call     QWORD PTR [rip+0x78952]  # tokio::runtime::task::raw::RawTask::drop_join_handle_slow
  +01c0  call     bd890
  +01cd  call     bd890
  +01de  call     bd890
  +01eb  call     bd890

<core::future::poll_fn::PollFn<F> as core::future::future::Future>::poll 0x4c5a0 265 bytes
  +0022  call     QWORD PTR [rip+0x78948]  # <tokio::time::sleep::Sleep as core::future::future::Future>::poll
  +0061  call     r13
  +0103  call     QWORD PTR [rip+0x78597]  # core::panicking::panic_fmt

<core::future::poll_fn::PollFn<F> as core::future::future::Future>::poll 0x4c6b0 1058 bytes
  +0024  call     QWORD PTR [rip+0x78ae6]  # <tokio::sync::notify::Notified as core::future::future::Future>::poll
  +0044  jmp      rax
  +0053  call     QWORD PTR [rip+0x78a87]  # tokio::net::addr::<impl tokio::net::addr::sealed::ToSocketAddrsPriv for str>::to_socket_addrs
  +0086  call     QWORD PTR [rip+0x78a9c]  # <tokio::net::addr::sealed::MaybeReady as core::future::future::Future>::poll
  +00de  call     QWORD PTR [rip+0x786e4]  # tokio::runtime::task::state::State::drop_join_handle_fast
  +00eb  call     QWORD PTR [rip+0x786df]  # tokio::runtime::task::raw::RawTask::drop_join_handle_slow
  +0148  call     r13
  +015b  call     QWORD PTR [rip+0x789cf]  # <tokio::net::addr::sealed::OneOrMore as core::iter::traits::iterator::Iterator>::next
  +0197  call     QWORD PTR [rip+0x7899b]  # tokio::net::tcp::listener::TcpListener::bind_addr
  +01de  call     rax
  +01f7  call     r13
  +021e  call     QWORD PTR [rip+0x782ac]  # __rustc::__rust_dealloc
  +026f  call     QWORD PTR [rip+0x7825b]  # __rustc::__rust_dealloc
  +029c  call     rax
  +02ae  call     QWORD PTR [rip+0x7821c]  # __rustc::__rust_dealloc
  +02c1  call     QWORD PTR [rip+0x78209]  # __rustc::__rust_dealloc
  +02df  call     QWORD PTR [rip+0x7885b]  # std::io::error::Error::new
  +031c  call     QWORD PTR [rip+0x7850e]  # core::panicking::panic_const::panic_const_async_fn_resumed_panic
  +0329  call     QWORD PTR [rip+0x784f9]  # core::panicking::panic_const::panic_const_async_fn_resumed
  +0342  call     QWORD PTR [rip+0x78188]  # __rustc::__rust_dealloc
  +0355  call     QWORD PTR [rip+0x78175]  # __rustc::__rust_dealloc
  +0367  call     bd890
  +0381  call     QWORD PTR [rip+0x78149]  # __rustc::__rust_dealloc
  +0396  call     QWORD PTR [rip+0x78134]  # __rustc::__rust_dealloc
  +03b7  call     bd890
  +03d4  call     48ce0  # <tokio::runtime::task::join::JoinHandle<T> as core::ops::drop::Drop>::drop
  +03fd  call     QWORD PTR [rip+0x780cd]  # __rustc::__rust_dealloc
  +0406  call     4bb90  # core::ptr::drop_in_place<core::option::Option<std::io::error::Error>>
  +0417  call     bd890
  +041c  call     QWORD PTR [rip+0x7811e]  # core::panicking::panic_in_cleanup

tokio::runtime::io::driver::Driver::turn 0x520d0 1201 bytes
  +012d  call     rbp
  +0181  call     rbp
  +0197  call     58940  # <alloc::vec::into_iter::IntoIter<T,A> as core::ops::drop::Drop>::drop
  +01eb  call     QWORD PTR [rip+0x73027]  # mio::poll::Poll::poll
  +0209  jmp      rcx
  +02df  call     59190  # tokio::runtime::io::scheduled_io::ScheduledIo::wake
  +0364  call     QWORD PTR [rip+0x72806]  # core::panicking::panic_fmt
  +038c  call     rax
  +03a0  call     QWORD PTR [rip+0x7270a]  # __rustc::__rust_dealloc
  +03b3  call     QWORD PTR [rip+0x726f7]  # __rustc::__rust_dealloc
  +03d8  call     QWORD PTR [rip+0x7283a]  # std::sys::sync::mutex::futex::Mutex::lock_contended
  +03e3  call     QWORD PTR [rip+0x72837]  # std::panicking::panic_count::is_zero_slow_path
  +03f7  call     QWORD PTR [rip+0x72833]  # std::sys::sync::mutex::futex::Mutex::wake
  +0402  call     QWORD PTR [rip+0x72818]  # std::panicking::panic_count::is_zero_slow_path
  +0430  call     QWORD PTR [rip+0x7267a]  # __rustc::__rust_dealloc
  +0443  call     QWORD PTR [rip+0x72667]  # __rustc::__rust_dealloc
  +044c  call     bd890
  +0457  call     51960  # core::ptr::drop_in_place<std::io::error::Error>
  +045e  call     QWORD PTR [rip+0x726bc]  # core::panicking::panic_in_cleanup
  +0479  call     QWORD PTR [rip+0x726c1]  # alloc::sync::Arc<T,A>::drop_slow
  +0489  call     58940  # <alloc::vec::into_iter::IntoIter<T,A> as core::ops::drop::Drop>::drop
  +0498  call     51810  # core::ptr::drop_in_place<std::sync::poison::mutex::MutexGuard<tokio::runtime::io::registration_set::Synced>>
  +04a0  call     bd890
  +04a5  call     QWORD PTR [rip+0x72675]  # core::panicking::panic_in_cleanup
  +04ab  call     QWORD PTR [rip+0x7266f]  # core::panicking::panic_in_cleanup

tokio::net::tcp::stream::TcpStream::poll_read_priv 0x6f3d0 782 bytes
  +0000  push     rbp
  +0001  push     r15
  +0003  push     r14
  +0005  push     r13
  +0007  push     r12
  +0009  push     rbx
  +000a  sub      rsp,0x58
  +000e  mov      QWORD PTR [rsp],rdx
  +0012  mov      rdx,rsi
  +0015  mov      rsi,rdi
  +0018  mov      ebx,DWORD PTR [rdi+0x18]
  +001b  lea      rdi,[rsp+0x28]
  +0020  mov      QWORD PTR [rsp+0x8],rsi
  +0025  mov      QWORD PTR [rsp+0x18],rdx
  +002a  xor      ecx,ecx
  +002c  call     QWORD PTR [rip+0x5616e]  # tokio::runtime::io::registration::Registration::poll_ready
  +0032  movzx    ecx,BYTE PTR [rsp+0x31]
  +0037  cmp      ebx,0xffffffff
  +003a  je       6f5ef
  +0040  mov      eax,0x1
  +0045  cmp      cl,0x3
  +0048  jne      6f41f
  +004a  jmp      6f5dd
  +004f  mov      rax,QWORD PTR [rsp+0x8]
  +0054  lea      rdx,[rax+0x18]
  +0058  mov      QWORD PTR [rsp+0x10],rdx
  +005d  mov      rbx,QWORD PTR [rax+0x10]
  +0061  jmp      6f475
  +0063  data16   data16 data16 cs nop WORD PTR [rax+rax*1+0x0]
  +0070  mov      esi,0x18
  +0075  mov      edx,0x8
  +007a  mov      rdi,r14
  +007d  call     r12
  +0080  lea      rdi,[rsp+0x28]
  +0085  mov      rsi,QWORD PTR [rsp+0x8]
  +008a  mov      rdx,QWORD PTR [rsp+0x18]
  +008f  xor      ecx,ecx
  +0091  call     QWORD PTR [rip+0x56109]  # tokio::runtime::io::registration::Registration::poll_ready
  +0097  movzx    ecx,BYTE PTR [rsp+0x31]
  +009c  cmp      cl,0x3
  +009f  je       6f5d8
  +00a5  mov      rbp,QWORD PTR [rsp+0x28]
  +00aa  cmp      cl,0x2
  +00ad  je       6f555
  +00b3  mov      rax,QWORD PTR [rsp]
  +00b7  mov      rsi,QWORD PTR [rax+0x8]
  +00bb  mov      r13,QWORD PTR [rax+0x10]
  +00bf  mov      r15,rsi
  +00c2  sub      r15,r13
  +00c5  jb       6f67c
  +00cb  movzx    r12d,BYTE PTR [rsp+0x30]
  +00d1  mov      rsi,QWORD PTR [rax]
  +00d4  add      rsi,r13
  +00d7  mov      rax,QWORD PTR [rsp+0x10]
  +00dc  mov      QWORD PTR [rsp+0x20],rax
  +00e1  lea      rdi,[rsp+0x20]
  +00e6  mov      rdx,r15
  +00e9  call     QWORD PTR [rip+0x55ed1]  # <&mio::net::tcp::stream::TcpStream as std::io::Read>::read
  +00ef  mov      r14,rdx
  +00f2  test     al,0x1
  +00f4  je       6f55c
  +00fa  mov      rdi,r14
  +00fd  call     6ef00  # std::io::error::Error::kind
  +0102  cmp      al,0xd
  +0104  mov      rdx,r14
  +0107  jne      6f5d1
  +010d  mov      rax,QWORD PTR [rbx+0x90]
  +0114  and      ebp,0x33
  +0117  xor      rbp,0xff003f
  +011e  xchg     ax,ax
  +0120  mov      ecx,eax
  +0122  shr      ecx,0x10
  +0125  cmp      r12b,cl
  +0128  jne      6f509
  +012a  mov      ecx,eax
  +012c  and      ecx,ebp
  +012e  lock     cmpxchg QWORD PTR [rbx+0x90],rcx
  +0137  jne      6f4f0
  +0139  mov      eax,edx
  +013b  and      eax,0x3
  +013e  cmp      eax,0x1
  +0141  mov      r12,QWORD PTR [rip+0x55668]  # __rustc::__rust_dealloc
  +0148  jne      6f450
  +014e  mov      r14,rdx
  +0151  dec      r14
  +0154  mov      r13,QWORD PTR [rdx-0x1]
  +0158  mov      r15,QWORD PTR [rdx+0x7]
  +015c  mov      rax,QWORD PTR [r15]
  +015f  test     rax,rax
  +0162  je       6f539
  +0164  mov      rdi,r13
  +0167  call     rax
  +0169  mov      rsi,QWORD PTR [r15+0x8]
  +016d  test     rsi,rsi
  +0170  je       6f440
  +0176  mov      rdx,QWORD PTR [r15+0x10]
  +017a  mov      rdi,r13
  +017d  call     r12
  +0180  jmp      6f440
  +0185  xor      eax,eax
  +0187  jmp      6f5dd
  +018c  mov      rsi,r13
  +018f  mov      r13,rax
  +0192  test     r14,r14
  +0195  setne    al
  +0198  cmp      r15,r14
  +019b  seta     cl
  +019e  test     al,cl
  +01a0  je       6f5a9
  +01a2  mov      rax,QWORD PTR [rsp+0x8]
  +01a7  mov      rcx,QWORD PTR [rax+0x10]
  +01ab  mov      rax,QWORD PTR [rcx+0x90]
  +01b2  and      ebp,0x33
  +01b5  xor      rbp,0xff003f
  +01bc  nop      DWORD PTR [rax+0x0]
  +01c0  mov      edx,eax
  +01c2  shr      edx,0x10
  +01c5  cmp      r12b,dl
  +01c8  jne      6f5a9
  +01ca  mov      edx,eax
  +01cc  and      edx,ebp
  +01ce  lock     cmpxchg QWORD PTR [rcx+0x90],rdx
  +01d7  jne      6f590
  +01d9  lea      rax,[rsi+r14*1]
  +01dd  mov      rdx,QWORD PTR [rsp]
  +01e1  mov      rcx,QWORD PTR [rdx+0x18]
  +01e5  cmp      rax,rcx
  +01e8  jbe      6f5c1
  +01ea  mov      QWORD PTR [rdx+0x18],rax
  +01ee  mov      rcx,rax
  +01f1  add      rsi,r14
  +01f4  jb       6f609
  +01f6  cmp      rax,rcx
  +01f9  ja       6f624
  +01fb  mov      QWORD PTR [rdx+0x10],rax
  +01ff  xor      edx,edx
  +0201  xor      eax,eax
  +0203  mov      rbp,rdx
  +0206  jmp      6f5dd
  +0208  mov      eax,0x1
  +020d  mov      rdx,rbp
  +0210  add      rsp,0x58
  +0214  pop      rbx
  +0215  pop      r12
  +0217  pop      r13
  +0219  pop      r14
  +021b  pop      r15
  +021d  pop      rbp
  +021e  ret
  +021f  cmp      cl,0x3
  +0222  jne      6f5fb
  +0224  mov      eax,0x1
  +0229  jmp      6f5dd
  +022b  cmp      cl,0x2
  +022e  jne      6f65e
  +0230  mov      rbp,QWORD PTR [rsp+0x28]
  +0235  xor      eax,eax
  +0237  jmp      6f5dd
  +0239  lea      rdi,[rip+0xfffffffffffac446]
  +0240  lea      rdx,[rip+0x52069]  # *ABS*+0x0000000000017703
  +0247  mov      esi,0xf
  +024c  call     QWORD PTR [rip+0x559ae]  # core::option::expect_failed
  +0252  jmp      6f65c
  +0254  lea      rax,[rip+0x52015]  # *ABS*+0x000000000001ba28
  +025b  mov      QWORD PTR [rsp+0x28],rax
  +0260  mov      QWORD PTR [rsp+0x30],0x1
  +0269  mov      QWORD PTR [rsp+0x38],0x8
  +0272  xorps    xmm0,xmm0
  +0275  movups   XMMWORD PTR [rsp+0x40],xmm0
  +027a  lea      rsi,[rip+0x5202f]  # *ABS*+0x0000000000017703
  +0281  lea      rdi,[rsp+0x28]
  +0286  call     QWORD PTR [rip+0x555e4]  # core::panicking::panic_fmt
  +028c  ud2
  +028e  mov      rax,QWORD PTR [rsp]
  +0292  mov      rsi,QWORD PTR [rax+0x8]
  +0296  mov      r13,QWORD PTR [rax+0x10]
  +029a  cmp      r13,rsi
  +029d  ja       6f67c
  +029f  lea      rdi,[rip+0x51ff2]  # *ABS*+0x0000000000017703
  +02a6  call     QWORD PTR [rip+0x556cc]  # core::option::unwrap_failed
  +02ac  lea      rdx,[rip+0x51fcd]  # *ABS*+0x0000000000017a6a
  +02b3  mov      rdi,r13
  +02b6  call     QWORD PTR [rip+0x55894]  # core::slice::index::slice_start_index_len_fail
  +02bc  mov      rbx,rax
  +02bf  mov      rsi,QWORD PTR [r15+0x8]
  +02c3  test     rsi,rsi
  +02c6  je       6f6a5
  +02c8  mov      rdx,QWORD PTR [r15+0x10]
  +02cc  mov      rdi,r13
  +02cf  call     QWORD PTR [rip+0x554db]  # __rustc::__rust_dealloc
  +02d5  mov      esi,0x18
  +02da  mov      edx,0x8
  +02df  mov      rdi,r14
  +02e2  call     QWORD PTR [rip+0x554c8]  # __rustc::__rust_dealloc
  +02e8  mov      rdi,rbx
  +02eb  call     bd890
  +02f0  mov      rbx,rax
  +02f3  test     r13,r13
  +02f6  je       6f6d0
  +02f8  mov      rdi,r14
  +02fb  call     6efc0  # core::ptr::drop_in_place<std::io::error::Error>
  +0300  mov      rdi,rbx
  +0303  call     bd890
  +0308  call     QWORD PTR [rip+0x55512]  # core::panicking::panic_in_cleanup

tokio::net::tcp::stream::TcpStream::poll_write_priv 0x6f6e0 604 bytes
  +0000  push     rbp
  +0001  push     r15
  +0003  push     r14
  +0005  push     r13
  +0007  push     r12
  +0009  push     rbx
  +000a  sub      rsp,0x38
  +000e  mov      QWORD PTR [rsp+0x18],rcx
  +0013  mov      QWORD PTR [rsp+0x30],rdx
  +0018  mov      rdx,rsi
  +001b  mov      rsi,rdi
  +001e  mov      ebx,DWORD PTR [rdi+0x18]
  +0021  lea      rdi,[rsp+0x8]
  +0026  mov      QWORD PTR [rsp],rsi
  +002a  mov      QWORD PTR [rsp+0x28],rdx
  +002f  mov      ecx,0x1
  +0034  call     QWORD PTR [rip+0x55e56]  # tokio::runtime::io::registration::Registration::poll_ready
  +003a  movzx    ecx,BYTE PTR [rsp+0x11]
  +003f  cmp      ebx,0xffffffff
  +0042  je       6f8de
  +0048  mov      eax,0x2
  +004d  cmp      cl,0x3
  +0050  jne      6f737
  +0052  jmp      6f8cc
  +0057  mov      rdx,QWORD PTR [rsp]
  +005b  lea      rax,[rdx+0x18]
  +005f  mov      QWORD PTR [rsp+0x20],rax
  +0064  mov      r15,QWORD PTR [rdx+0x10]
  +0068  lea      rbx,[rsp+0x8]
  +006d  mov      r14,QWORD PTR [rip+0x5542c]  # __rustc::__rust_dealloc
  +0074  jmp      6f798
  +0076  cs       nop WORD PTR [rax+rax*1+0x0]
  +0080  mov      esi,0x18
  +0085  mov      edx,0x8
  +008a  mov      rdi,rbp
  +008d  call     r12
  +0090  mov      rbx,r13
  +0093  mov      rdi,r13
  +0096  mov      rsi,QWORD PTR [rsp]
  +009a  mov      rdx,QWORD PTR [rsp+0x28]
  +009f  mov      ecx,0x1
  +00a4  call     QWORD PTR [rip+0x55de6]  # tokio::runtime::io::registration::Registration::poll_ready
  +00aa  movzx    ecx,BYTE PTR [rsp+0x11]
  +00af  cmp      cl,0x3
  +00b2  je       6f8c7
  +00b8  mov      rbp,QWORD PTR [rsp+0x8]
  +00bd  cmp      cl,0x2
  +00c0  je       6f861
  +00c6  movzx    r12d,BYTE PTR [rsp+0x10]
  +00cc  mov      rax,QWORD PTR [rsp+0x20]
  +00d1  mov      QWORD PTR [rsp+0x8],rax
  +00d6  mov      r13,rbx
  +00d9  mov      rdi,rbx
  +00dc  mov      rsi,QWORD PTR [rsp+0x30]
  +00e1  mov      rdx,QWORD PTR [rsp+0x18]
  +00e6  call     QWORD PTR [rip+0x55bcc]  # <&mio::net::tcp::stream::TcpStream as std::io::Write>::write
  +00ec  mov      rbx,rdx
  +00ef  test     al,0x1
  +00f1  je       6f868
  +00f7  mov      rdi,rbx
  +00fa  call     6ef00  # std::io::error::Error::kind
  +00ff  cmp      al,0xd
  +0101  jne      6f8bd
  +0107  mov      rax,QWORD PTR [r15+0x90]
  +010e  and      ebp,0x33
  +0111  xor      rbp,0xff003f
  +0118  nop      DWORD PTR [rax+rax*1+0x0]
  +0120  mov      ecx,eax
  +0122  shr      ecx,0x10
  +0125  cmp      r12b,cl
  +0128  jne      6f819
  +012a  mov      ecx,eax
  +012c  and      ecx,ebp
  +012e  lock     cmpxchg QWORD PTR [r15+0x90],rcx
  +0137  jne      6f800
  +0139  mov      eax,ebx
  +013b  and      eax,0x3
  +013e  cmp      eax,0x1
  +0141  jne      6f770
  +0147  mov      rbp,rbx
  +014a  dec      rbp
  +014d  mov      r12,QWORD PTR [rbx-0x1]
  +0151  mov      rbx,QWORD PTR [rbx+0x7]
  +0155  mov      rax,QWORD PTR [rbx]
  +0158  test     rax,rax
  +015b  je       6f842
  +015d  mov      rdi,r12
  +0160  call     rax
  +0162  mov      rdi,r12
  +0165  mov      rsi,QWORD PTR [rbx+0x8]
  +0169  test     rsi,rsi
  +016c  mov      r12,r14
  +016f  je       6f760
  +0175  mov      rdx,QWORD PTR [rbx+0x10]
  +0179  call     r12
  +017c  jmp      6f760
  +0181  mov      eax,0x1
  +0186  jmp      6f8cc
  +0188  test     rbx,rbx
  +018b  setne    al
  +018e  cmp      QWORD PTR [rsp+0x18],rbx
  +0193  seta     cl
  +0196  test     al,cl
  +0198  je       6f8b9
  +019a  mov      rax,QWORD PTR [rsp]
  +019e  mov      rcx,QWORD PTR [rax+0x10]
  +01a2  mov      rax,QWORD PTR [rcx+0x90]
  +01a9  and      ebp,0x33
  +01ac  xor      rbp,0xff003f
  +01b3  data16   data16 data16 cs nop WORD PTR [rax+rax*1+0x0]
  +01c0  mov      edx,eax
  +01c2  shr      edx,0x10
  +01c5  cmp      r12b,dl
  +01c8  jne      6f8b9
  +01ca  mov      edx,eax
  +01cc  and      edx,ebp
  +01ce  lock     cmpxchg QWORD PTR [rcx+0x90],rdx
  +01d7  jne      6f8a0
  +01d9  xor      eax,eax
  +01db  jmp      6f8c2
  +01dd  mov      eax,0x1
  +01e2  mov      rbp,rbx
  +01e5  jmp      6f8cc
  +01e7  mov      eax,0x2
  +01ec  mov      rdx,rbp
  +01ef  add      rsp,0x38
  +01f3  pop      rbx
  +01f4  pop      r12
  +01f6  pop      r13
  +01f8  pop      r14
  +01fa  pop      r15
  +01fc  pop      rbp
  +01fd  ret
  +01fe  cmp      cl,0x3
  +0201  jne      6f8ea
  +0203  mov      eax,0x2
  +0208  jmp      6f8cc
  +020a  cmp      cl,0x2
  +020d  jne      6f8fb
  +020f  mov      rbp,QWORD PTR [rsp+0x8]
  +0214  mov      eax,0x1
  +0219  jmp      6f8cc
  +021b  lea      rdi,[rip+0x51d96]  # *ABS*+0x0000000000017703
  +0222  call     QWORD PTR [rip+0x55440]  # core::option::unwrap_failed
  +0228  mov      r14,rax
  +022b  mov      rsi,QWORD PTR [rbx+0x8]
  +022f  test     rsi,rsi
  +0232  je       6f921
  +0234  mov      rdx,QWORD PTR [rbx+0x10]
  +0238  mov      rdi,r12
  +023b  call     QWORD PTR [rip+0x5525f]  # __rustc::__rust_dealloc
  +0241  mov      esi,0x18
  +0246  mov      edx,0x8
  +024b  mov      rdi,rbp
  +024e  call     QWORD PTR [rip+0x5524c]  # __rustc::__rust_dealloc
  +0254  mov      rdi,r14
  +0257  call     bd890

mio::poll::Poll::poll 0x717a0 188 bytes
  +008c  call     QWORD PTR [rip+0x53e06]  # epoll_wait@GLIBC_2.3.2
  +00a0  call     QWORD PTR [rip+0x53a2a]  # __errno_location@GLIBC_2.2.5

<&mio::net::tcp::stream::TcpStream as std::io::Read>::read 0x71ef0 19 bytes
  +0000  push     rax
  +0001  mov      rax,QWORD PTR [rdi]
  +0004  mov      QWORD PTR [rsp],rax
  +0008  mov      rdi,rsp
  +000b  call     QWORD PTR [rip+0x53777]  # <&std::net::tcp::TcpStream as std::io::Read>::read
  +0011  pop      rcx
  +0012  ret

<&mio::net::tcp::stream::TcpStream as std::io::Write>::write 0x71f10 19 bytes
  +0000  push     rax
  +0001  mov      rax,QWORD PTR [rdi]
  +0004  mov      QWORD PTR [rsp],rax
  +0008  mov      rdi,rsp
  +000b  call     QWORD PTR [rip+0x5375f]  # <&std::net::tcp::TcpStream as std::io::Write>::write
  +0011  pop      rcx
  +0012  ret

<&std::net::tcp::TcpStream as std::io::Read>::read 0x966e0 53 bytes
  +0000  push     rbp
  +0001  mov      rbp,rsp
  +0004  mov      rax,QWORD PTR [rdi]
  +0007  mov      edi,DWORD PTR [rax]
  +0009  xor      ecx,ecx
  +000b  call     QWORD PTR [rip+0x2ef27]  # recv@GLIBC_2.2.5
  +0011  cmp      rax,0xffffffffffffffff
  +0015  je       966fe
  +0017  mov      rdx,rax
  +001a  xor      eax,eax
  +001c  pop      rbp
  +001d  ret
  +001e  call     QWORD PTR [rip+0x2eb6c]  # __errno_location@GLIBC_2.2.5
  +0024  mov      edx,DWORD PTR [rax]
  +0026  shl      rdx,0x20
  +002a  or       rdx,0x2
  +002e  mov      eax,0x1
  +0033  pop      rbp
  +0034  ret

<&std::net::tcp::TcpStream as std::io::Write>::write 0x96720 68 bytes
  +0000  push     rbp
  +0001  mov      rbp,rsp
  +0004  push     rbx
  +0005  push     rax
  +0006  mov      rax,QWORD PTR [rdi]
  +0009  mov      edi,DWORD PTR [rax]
  +000b  mov      ecx,0x4000
  +0010  call     QWORD PTR [rip+0x2eeea]  # send@GLIBC_2.2.5
  +0016  mov      rbx,rax
  +0019  cmp      rax,0xffffffffffffffff
  +001d  je       96744
  +001f  mov      rdx,rbx
  +0022  jmp      96754
  +0024  call     QWORD PTR [rip+0x2eb26]  # __errno_location@GLIBC_2.2.5
  +002a  mov      edx,DWORD PTR [rax]
  +002c  shl      rdx,0x20
  +0030  or       rdx,0x2
  +0034  xor      eax,eax
  +0036  cmp      rbx,0xffffffffffffffff
  +003a  sete     al
  +003d  add      rsp,0x8
  +0041  pop      rbx
  +0042  pop      rbp
  +0043  ret
