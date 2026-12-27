import io.netty.bootstrap.ServerBootstrap;
import io.netty.buffer.ByteBuf;
import io.netty.buffer.Unpooled;
import io.netty.channel.Channel;
import io.netty.channel.ChannelFutureListener;
import io.netty.channel.ChannelHandlerContext;
import io.netty.channel.ChannelInitializer;
import io.netty.channel.ChannelOption;
import io.netty.channel.epoll.Epoll;
import io.netty.channel.epoll.EpollEventLoopGroup;
import io.netty.channel.epoll.EpollServerSocketChannel;
import io.netty.handler.codec.ByteToMessageDecoder;
import java.net.InetSocketAddress;
import java.nio.file.Files;
import java.nio.file.Path;
import java.security.MessageDigest;
import java.util.Base64;
import java.util.List;
import java.util.concurrent.TimeUnit;
import static java.nio.charset.StandardCharsets.US_ASCII;

// A fresh decoder per connection. Only accepts the benchmark client formats.
public final class NettyPeer extends ByteToMessageDecoder {
    static final byte[] PREFIX = "*2\r\n$3\r\nGET\r\n$3\r\n".getBytes(US_ASCII);
    static final byte[] REQUEST = "GET /object HTTP/1.1\r\n".getBytes(US_ASCII);
    static String work;
    static ByteBuf object;
    static byte[] records;
    boolean upgraded;
    long sequence, total;

    static boolean startsWith(ByteBuf in, int offset, byte[] bytes) {
        for (int i = 0; i < bytes.length; i++)
            if (in.getByte(offset + i) != bytes[i]) return false;
        return true;
    }

    static int headerLength(ByteBuf in) {
        int start = in.readerIndex();
        for (int p = start; p <= in.writerIndex() - 4; p++)
            if (in.getInt(p) == 0x0d0a0d0a) return p + 4 - start;
        if (in.readableBytes() > 4096) throw new IllegalArgumentException();
        return 0;
    }

    void handshake(ChannelHandlerContext ctx, ByteBuf in) throws Exception {
        int n = headerLength(in);
        if (n == 0) return;
        String headers = in.readCharSequence(n, US_ASCII).toString();
        String label = "Sec-WebSocket-Key: ";
        int p = headers.indexOf(label);
        if (p < 0) throw new IllegalArgumentException();
        String key = headers.substring(p + label.length(), p + label.length() + 24);
        byte[] bytes = (key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11").getBytes(US_ASCII);
        String hash = Base64.getEncoder().encodeToString(MessageDigest.getInstance("SHA-1").digest(bytes));
        String response = "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + hash + "\r\n\r\n";
        upgraded = true;
        ctx.writeAndFlush(Unpooled.copiedBuffer(response, US_ASCII));
    }

    void update(ChannelHandlerContext ctx, ByteBuf in) {
        if (in.readableBytes() < 6) return;
        int code = in.getUnsignedShort(in.readerIndex());
        if (code == 0x8880) {
            in.skipBytes(6);
            ctx.writeAndFlush(ctx.alloc().ioBuffer(2).writeShort(0x8800)).addListener(ChannelFutureListener.CLOSE);
            return;
        }
        if (code != 0x8290) throw new IllegalArgumentException();
        if (in.readableBytes() < 22) return;
        in.skipBytes(2);
        long mask = in.readUnsignedInt();
        mask |= mask << 32;
        if ((in.readLong() ^ mask) != ++sequence) throw new IllegalArgumentException();
        total += in.readLong() ^ mask;
        ctx.writeAndFlush(ctx.alloc().ioBuffer(18).writeShort(0x8210).writeLong(sequence).writeLong(total));
    }

    static void cache(ChannelHandlerContext ctx, ByteBuf in) {
        int count = Math.min(16, in.readableBytes() / 22);
        if (count == 0) return;
        ByteBuf out = ctx.alloc().ioBuffer(71 * count);
        try {
            for (int i = 0; i < count; i++) {
                int pos = in.readerIndex();
                if (!startsWith(in, pos, PREFIX) || in.getShort(pos + 20) != 0x0d0a)
                    throw new IllegalArgumentException();
                int index = 0;
                for (int k = 17; k < 20; k++) {
                    int digit = in.getUnsignedByte(pos + k) - '0';
                    if (digit < 0 || digit > 9) throw new IllegalArgumentException();
                    index = index * 10 + digit;
                }
                out.writeBytes(records, 71 * index, 71);
                in.skipBytes(22);
            }
        } catch (RuntimeException e) { out.release(); throw e; }
        ctx.writeAndFlush(out);
    }

    @Override protected void decode(ChannelHandlerContext ctx, ByteBuf in, List<Object> out) throws Exception {
        switch (work) {
            case "http" -> {
                int n = headerLength(in);
                if (n == 0) return;
                if (n < REQUEST.length || !startsWith(in, in.readerIndex(), REQUEST)) throw new IllegalArgumentException();
                in.skipBytes(n);
                ctx.writeAndFlush(object.duplicate());
            }
            case "redis" -> cache(ctx, in);
            case "ws" -> {
                if (upgraded) update(ctx, in);
                else handshake(ctx, in);
            }
            default -> throw new IllegalArgumentException();
        }
    }

    @Override public void exceptionCaught(ChannelHandlerContext ctx, Throwable error) {
        error.printStackTrace();
        ctx.close();
    }

    public static void main(String[] args) throws Exception {
        Epoll.ensureAvailability();
        work = args[0];
        if (work.equals("http")) {
            byte[] bytes = Files.readAllBytes(Path.of(args[2], "http.bin"));
            object = Unpooled.unreleasableBuffer(Unpooled.directBuffer(bytes.length).writeBytes(bytes));
        }
        if (work.equals("redis")) records = Files.readAllBytes(Path.of(args[2], "redis.bin"));
        var accept = new EpollEventLoopGroup(1);
        var loops = new EpollEventLoopGroup(Integer.parseInt(args[1]));
        try {
            Channel server = new ServerBootstrap().group(accept, loops).channel(EpollServerSocketChannel.class)
                .childOption(ChannelOption.TCP_NODELAY, true)
                .childHandler(new ChannelInitializer<Channel>() {
                    @Override protected void initChannel(Channel channel) {
                        channel.pipeline().addLast(new NettyPeer());
                    }
                }).bind("127.0.0.1", 0).sync().channel();
            System.out.println(((InetSocketAddress) server.localAddress()).getPort());
            System.in.read();
            server.close().sync();
        } finally {
            accept.shutdownGracefully(0, 2, TimeUnit.SECONDS).sync();
            loops.shutdownGracefully(0, 2, TimeUnit.SECONDS).sync();
        }
    }
}
