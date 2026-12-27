// Benchmark adapter. The same shared object parses bytes for all three runtimes.
#[cfg(target_os = "linux")]
mod placement;

use std::future::{poll_fn, Future};
use std::task::Poll;
use std::{env, fs, io, sync::Arc};
use tokio::{
    io::{AsyncReadExt, AsyncWriteExt},
    net::{TcpListener, TcpStream},
    runtime::Builder,
    time::{sleep, Duration, Instant},
};

#[derive(Default)]
#[repr(C)]
struct State {
    sequence: u64,
    total: i64,
    upgraded: u32,
    consumed: u32,
    bytes: u32,
    flags: u32,
}
const _: () = assert!(size_of::<State>() == 32);

#[link(name = "rill_wire")]
extern "C" {
    fn wire_step(
        s: &mut State,
        work: u32,
        input: *const u8,
        len: u32,
        output: *mut u8,
        fixture: *const u8,
    );
}

async fn connection(mut stream: TcpStream, work: u32, data: Arc<[u8]>, ms: u64) -> io::Result<()> {
    let mut state = State::default();
    let mut input = [0u8; 512];
    let mut out = vec![0u8; if work == 1 { 1136 } else { 160 }];
    let mut used = 0;
    let timeout = Duration::from_millis(ms);
    let mut idle = None;
    loop {
        if used > 0 {
            // SAFETY: The fixture is checked at startup. The slice capacities above
            // match wire.h. All storage is live and exclusive for this call.
            unsafe {
                wire_step(
                    &mut state,
                    work,
                    input.as_ptr(),
                    used as u32,
                    out.as_mut_ptr(),
                    data.as_ptr(),
                );
            }
            if state.flags & 1 != 0 {
                return Ok(());
            }
            if state.consumed > 0 {
                if ms != 0 && state.flags & 4 != 0 {
                    idle.get_or_insert_with(|| Box::pin(sleep(timeout)))
                        .as_mut()
                        .reset(Instant::now() + timeout);
                }
                let source = if state.flags & 2 != 0 {
                    &data[..]
                } else {
                    &out[..]
                };
                let mut write = std::pin::pin!(stream.write_all(&source[..state.bytes as usize]));
                poll_fn(|cx| {
                    if idle
                        .as_mut()
                        .is_some_and(|t| t.as_mut().poll(cx).is_ready())
                    {
                        return Poll::Ready(Err(io::ErrorKind::TimedOut.into()));
                    }
                    write.as_mut().poll(cx)
                })
                .await?;
                if state.flags & 8 != 0 {
                    return Ok(());
                }
                input.copy_within(state.consumed as usize..used, 0);
                used -= state.consumed as usize;
                continue;
            }
        }
        let mut read = std::pin::pin!(stream.read(&mut input[used..]));
        let n = poll_fn(|cx| {
            if idle
                .as_mut()
                .is_some_and(|t| t.as_mut().poll(cx).is_ready())
            {
                return Poll::Ready(Ok(0));
            }
            read.as_mut().poll(cx)
        })
        .await?;
        if n == 0 {
            return Ok(());
        }
        used += n;
    }
}

fn main() -> io::Result<()> {
    let args: Vec<_> = env::args().collect();
    let (work, size) = match args[1].as_str() {
        "http" => (0, 1048660),
        "redis" => (1, 71000),
        "ws" => (2, 0),
        _ => panic!(),
    };
    let data: Arc<[u8]> = if size == 0 {
        Arc::from([])
    } else {
        fs::read(format!("{}/{}.bin", args[3], args[1]))?.into()
    };
    assert_eq!(data.len(), size);
    let ms = args[4].parse().unwrap();
    #[cfg(target_os = "linux")]
    if let Ok(cpus) = env::var(if work == 2 {
        "RILL_WS_WORKER_CPUS"
    } else {
        "RILL_NET_CPUS"
    }) {
        return placement::run(&cpus, args[2].parse().unwrap(), work, data, ms);
    }
    let rt = Builder::new_multi_thread()
        .worker_threads(args[2].parse().unwrap())
        .enable_io()
        .enable_time()
        .build()?;
    let listener = rt.block_on(TcpListener::bind("127.0.0.1:0"))?;
    println!("{}", listener.local_addr()?.port());
    rt.spawn(async move {
        while let Ok((s, _)) = listener.accept().await {
            s.set_nodelay(true).unwrap();
            tokio::spawn(connection(s, work, data.clone(), ms));
        }
    });
    io::stdin().read_line(&mut String::new())?;
    Ok(())
}
