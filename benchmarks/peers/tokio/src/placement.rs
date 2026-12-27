// Linux diagnostic. One listener distributes accepted sockets round-robin.
// The normal benchmark uses Tokio's multi-thread runtime and work stealing.
use super::connection;
use std::{io, net, os::fd::AsRawFd, sync::Arc, thread};
use tokio::{net::TcpStream, runtime::Builder, sync::mpsc};

fn pin(cpu: usize) -> io::Result<()> {
    // SAFETY: cpu is bounded and the masks point to full, initialized cpu_set_t values.
    unsafe {
        let size = size_of::<libc::cpu_set_t>();
        let mut mask = std::mem::zeroed();
        if libc::sched_getaffinity(0, size, &mut mask) != 0 {
            return Err(io::Error::last_os_error());
        }
        if cpu >= libc::CPU_SETSIZE as usize || !libc::CPU_ISSET(cpu, &mask) {
            return Err(io::Error::other("CPU outside allowed mask"));
        }
        libc::CPU_ZERO(&mut mask);
        libc::CPU_SET(cpu, &mut mask);
        if libc::sched_setaffinity(0, size, &mask) != 0
            || libc::sched_getaffinity(0, size, &mut mask) != 0
        {
            return Err(io::Error::last_os_error());
        }
        if libc::CPU_COUNT(&mask) != 1 || !libc::CPU_ISSET(cpu, &mask) {
            return Err(io::Error::other("Unexpected CPU assignment"));
        }
    }
    Ok(())
}

pub fn run(list: &str, workers: usize, work: u32, data: Arc<[u8]>, ms: u64) -> io::Result<()> {
    let cpus: Vec<usize> = list.split(',').map(|s| s.parse().unwrap()).collect();
    assert!(workers > 0 && cpus.len() == workers);
    let listener = net::TcpListener::bind("127.0.0.1:0")?;
    listener.set_nonblocking(true)?;
    let mut senders = Vec::new();
    let mut threads = Vec::new();
    for (i, &cpu) in cpus.iter().enumerate() {
        assert!(!cpus[..i].contains(&cpu));
        let (tx, mut rx) = mpsc::channel::<net::TcpStream>(64);
        senders.push(tx);
        let fixture = data.clone();
        let (ready, wait) = std::sync::mpsc::sync_channel(0);
        threads.push(thread::spawn(move || -> io::Result<()> {
            pin(cpu)?;
            let rt = Builder::new_current_thread()
                .enable_io()
                .enable_time()
                .build()?;
            ready.send(()).unwrap();
            rt.block_on(async {
                while let Some(stream) = rx.recv().await {
                    let s = TcpStream::from_std(stream)?;
                    tokio::spawn(connection(s, work, fixture.clone(), ms));
                }
                Ok(())
            })
        }));
        wait.recv().expect("worker initialization failed");
    }
    println!("{}", listener.local_addr()?.port());
    let mut next = 0;
    let mut fds = [0, listener.as_raw_fd()].map(|fd| libc::pollfd {
        fd,
        events: libc::POLLIN,
        revents: 0,
    });
    loop {
        // SAFETY: fds lives for the duration of poll. Stdin signals shutdown.
        if unsafe { libc::poll(fds.as_mut_ptr(), fds.len() as _, -1) } < 0 {
            let e = io::Error::last_os_error();
            if e.kind() == io::ErrorKind::Interrupted {
                continue;
            }
            return Err(e);
        }
        if fds[0].revents != 0 {
            break;
        }
        let stream = match listener.accept() {
            Ok((s, _)) => s,
            Err(e)
                if matches!(
                    e.kind(),
                    io::ErrorKind::WouldBlock | io::ErrorKind::Interrupted
                ) =>
            {
                continue
            }
            Err(e) => return Err(e),
        };
        stream.set_nodelay(true)?;
        stream.set_nonblocking(true)?;
        senders[next].blocking_send(stream).expect("worker exited");
        next = (next + 1) % workers;
    }
    drop(senders);
    for t in threads {
        t.join().unwrap()?;
    }
    Ok(())
}
