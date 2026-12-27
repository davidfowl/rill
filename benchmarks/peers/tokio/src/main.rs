// Only implements the benchmark wire formats on a loopback listener.
use base64::{engine::general_purpose::STANDARD, Engine};
use sha1::{Digest, Sha1};
use std::io::Write;
use std::os::fd::{AsRawFd, FromRawFd};
use std::{env, fs, io, sync::Arc};
use tokio::{
    io::{AsyncReadExt, AsyncWriteExt},
    net::{TcpListener, TcpStream},
    runtime::Builder,
};

// Same Linux memfd/sendfile primitive as Rill's optional shared payload.
// The descriptor is owned by File and offsets are private to each write.
fn snapshot(data: &[u8]) -> io::Result<fs::File> {
    let fd = unsafe { libc::memfd_create(c"tokio-payload".as_ptr(), libc::MFD_CLOEXEC) };
    if fd < 0 {
        return Err(io::Error::last_os_error());
    }
    let mut f = unsafe { fs::File::from_raw_fd(fd) };
    f.write_all(data)?;
    Ok(f)
}

async fn send_pages(stream: &TcpStream, file: &fs::File, size: usize) -> io::Result<()> {
    let mut offset: libc::off_t = 0;
    while (offset as usize) < size {
        stream.writable().await?;
        let result = stream.try_io(tokio::io::Interest::WRITABLE, || {
            let count = size - offset as usize;
            let n =
                unsafe { libc::sendfile(stream.as_raw_fd(), file.as_raw_fd(), &mut offset, count) };
            if n < 0 {
                Err(io::Error::last_os_error())
            } else {
                Ok(n)
            }
        });
        match result {
            Ok(0) => return Err(io::ErrorKind::WriteZero.into()),
            Ok(_) => (),
            Err(e)
                if matches!(
                    e.kind(),
                    io::ErrorKind::WouldBlock | io::ErrorKind::Interrupted
                ) =>
            {
                continue
            }
            Err(e) => return Err(e),
        }
    }
    Ok(())
}

async fn requests(
    mut stream: TcpStream,
    data: Arc<[u8]>,
    http: bool,
    file: Option<Arc<fs::File>>,
) -> io::Result<()> {
    let mut buf = [0; 2048];
    let mut used = 0;
    let mut output = [0; 16 * 71];
    loop {
        let n = stream.read(&mut buf[used..]).await?;
        if n == 0 {
            return Ok(());
        }
        used += n;
        let mut pos = 0;
        if http {
            while let Some(end) = buf[pos..used].windows(4).position(|s| s == b"\r\n\r\n") {
                if buf[pos..used].starts_with(b"GET /object HTTP/1.1\r\n") {
                    if let Some(ref f) = file {
                        send_pages(&stream, f, data.len()).await?;
                    } else {
                        stream.write_all(&data).await?;
                    }
                } else if buf[pos..used].starts_with(b"GET /probe HTTP/1.1\r\n") {
                    stream
                        .write_all(b"HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok")
                        .await?;
                } else {
                    return Ok(());
                }
                pos += end + 4;
            }
        } else {
            while used - pos >= 22 {
                let mut written = 0;
                while used - pos >= 22 && written < output.len() {
                    let line = &buf[pos..pos + 22];
                    if !line.starts_with(b"*2\r\n$3\r\nGET\r\n$3\r\n") || &line[20..] != b"\r\n" {
                        return Ok(());
                    }
                    let mut index = 0;
                    for &v in &line[17..20] {
                        if !v.is_ascii_digit() {
                            return Ok(());
                        }
                        index = index * 10 + (v - b'0') as usize;
                    }
                    let offset = index * 71;
                    output[written..written + 71].copy_from_slice(&data[offset..offset + 71]);
                    pos += 22;
                    written += 71;
                }
                stream.write_all(&output[..written]).await?;
            }
        }
        if pos != 0 {
            buf.copy_within(pos..used, 0);
            used -= pos;
        }
    }
}

async fn upgrade(stream: &mut TcpStream) -> io::Result<()> {
    let mut buf = [0; 512];
    let mut used = 0;
    while !buf[..used].ends_with(b"\r\n\r\n") {
        let n = stream.read(&mut buf[used..]).await?;
        if n == 0 {
            return Err(io::ErrorKind::UnexpectedEof.into());
        }
        used += n;
    }
    let key = std::str::from_utf8(&buf[..used])
        .ok()
        .and_then(|s| {
            s.lines()
                .find_map(|l| l.strip_prefix("Sec-WebSocket-Key: "))
        })
        .filter(|s| s.len() == 24)
        .ok_or(io::ErrorKind::InvalidData)?;
    let accept = STANDARD.encode(
        Sha1::new()
            .chain_update(key)
            .chain_update("258EAFA5-E914-47DA-95CA-C5AB0DC85B11")
            .finalize(),
    );
    let response = format!("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {accept}\r\n\r\n");
    stream.write_all(response.as_bytes()).await
}

// Poll the same pinned Sleep on each idle wait. Reset keeps the timer
// registered and lets Tokio defer moving it when its deadline increases.
async fn state(mut stream: TcpStream, timeout_ms: u64) -> io::Result<()> {
    use std::future::{poll_fn, Future};
    use std::task::Poll;
    use tokio::time::{sleep, Duration, Instant};
    upgrade(&mut stream).await?;
    let (mut seq, mut total) = (0i64, 0i64);
    let mut frame = [0u8; 22];
    let timeout = Duration::from_millis(timeout_ms);
    let mut idle = (timeout_ms != 0).then(|| Box::pin(sleep(timeout)));
    loop {
        let n = if let Some(timer) = idle.as_mut() {
            let mut read = std::pin::pin!(stream.read(&mut frame));
            poll_fn(|cx| {
                if timer.as_mut().poll(cx).is_ready() {
                    Poll::Ready(Ok(0))
                } else {
                    read.as_mut().poll(cx)
                }
            })
            .await?
        } else {
            stream.read(&mut frame).await?
        };
        if n == 0 {
            return Ok(());
        }
        if n < 6 {
            stream.read_exact(&mut frame[n..6]).await?;
        }
        if frame[..2] == [0x88, 0x80] {
            return stream.write_all(&[0x88, 0]).await;
        }
        if frame[..2] != [0x82, 0x90] {
            return Ok(());
        }
        if n < 22 {
            stream.read_exact(&mut frame[n.max(6)..]).await?;
        }
        for i in 0..16 {
            frame[6 + i] ^= frame[2 + (i & 3)];
        }
        seq += 1;
        if frame[6..14] != seq.to_be_bytes() {
            return Ok(());
        }
        total += i64::from_be_bytes(frame[14..22].try_into().unwrap());
        frame[4..6].copy_from_slice(&[0x82, 16]);
        frame[14..].copy_from_slice(&total.to_be_bytes());
        if let Some(timer) = idle.as_mut() {
            timer.as_mut().reset(Instant::now() + timeout);
        }
        stream.write_all(&frame[4..]).await?;
    }
}

fn main() -> io::Result<()> {
    let args: Vec<_> = env::args().collect();
    let work = &args[1];
    let timeout_ms = args.get(4).and_then(|s| s.parse().ok()).unwrap_or(0);
    let runtime = Builder::new_multi_thread()
        .enable_time()
        .worker_threads(args[2].parse().unwrap())
        .enable_io()
        .build()?;
    let (http, ws) = (work == "http", work == "ws");
    let data: Arc<[u8]> = if ws {
        Arc::from([])
    } else {
        fs::read(format!("{}/{}.bin", args[3], work))?.into()
    };
    let file = if args.get(4).map(String::as_str) == Some("shared") {
        Some(Arc::new(snapshot(&data)?))
    } else {
        None
    };
    let listener = runtime.block_on(TcpListener::bind("127.0.0.1:0"))?;
    println!("{}", listener.local_addr()?.port());
    runtime.spawn(async move {
        while let Ok((stream, _)) = listener.accept().await {
            stream.set_nodelay(true).unwrap();
            if ws {
                tokio::spawn(state(stream, timeout_ms));
            } else {
                tokio::spawn(requests(stream, data.clone(), http, file.clone()));
            }
        }
    });
    io::stdin().read_line(&mut String::new())?;
    Ok(())
}
