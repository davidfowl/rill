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
import io.netty.channel.FixedRecvByteBufAllocator;
import java.net.InetSocketAddress;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.List;
import java.util.concurrent.ScheduledFuture;
import java.util.concurrent.TimeUnit;

// One decoder per stream. The first 32 bytes hold wire_state. The native
// call borrows this direct storage and the current inbound slice.
public final class MatchedPeer extends ByteToMessageDecoder {
    static final int INVALID = 1, FILE = 2, RESET = 4, CLOSE = 8;
    static int kind;
    static long timeout;
    static ByteBuffer fixture;
    static ByteBuf object;
    final ByteBuffer state = ByteBuffer.allocateDirect(32 + (kind == 1 ? 1136 : 160)).order(ByteOrder.nativeOrder());
    ByteBuffer scratch;
    long due;
    ScheduledFuture<?> timer;
    boolean closing;

    private static native boolean step(int kind, ByteBuffer state, ByteBuffer input, int offset,
                                       int length, ByteBuffer fixture);

    void expire(ChannelHandlerContext ctx) {
        if (closing || !ctx.channel().isActive()) return;
        long left = due - System.nanoTime();
        if (left <= 0) {
            closing = true;
            ctx.close();
        } else timer = ctx.executor().schedule(() -> expire(ctx), left, TimeUnit.NANOSECONDS);
    }

    @Override public void channelInactive(ChannelHandlerContext ctx) throws Exception {
        closing = true;
        if (timer != null) timer.cancel(false);
        super.channelInactive(ctx);
    }

    @Override protected void decode(ChannelHandlerContext ctx, ByteBuf in, List<Object> out) {
        if (closing) { in.skipBytes(in.readableBytes()); return; }
        int n = Math.min(512, in.readableBytes());
        if (n == 0) return;
        ByteBuffer input;
        if (in.isDirect() && in.nioBufferCount() == 1) {
            input = in.internalNioBuffer(in.readerIndex(), n);
        } else {
            if (scratch == null) scratch = ByteBuffer.allocateDirect(512);
            scratch.clear().limit(n);
            in.getBytes(in.readerIndex(), scratch);
            input = scratch.flip();
        }
        if (!step(kind, state, input, input.position(), n, fixture))
            throw new IllegalStateException("Invalid native wire buffer");
        int used = state.getInt(20), bytes = state.getInt(24), flags = state.getInt(28);
        if ((flags & INVALID) != 0 || (used == 0 && n == 512)) {
            closing = true;
            in.skipBytes(in.readableBytes());
            ctx.close();
            return;
        }
        if (used == 0) return;
        in.skipBytes(used);
        if (timeout != 0 && (flags & RESET) != 0) {
            due = System.nanoTime() + timeout;
            if (timer == null)
                timer = ctx.executor().schedule(() -> expire(ctx), timeout, TimeUnit.NANOSECONDS);
        }
        ByteBuf reply;
        if ((flags & FILE) != 0) reply = object.duplicate();
        else {
            // A queued write can outlive this decode. Copy mutable bytes
            // into Netty's pool and give the channel ownership of the copy.
            state.clear().position(32).limit(32 + bytes);
            reply = ctx.alloc().ioBuffer(bytes, bytes).writeBytes(state);
        }
        var sent = ctx.writeAndFlush(reply);
        if ((flags & CLOSE) != 0) {
            closing = true;
            sent.addListener(ChannelFutureListener.CLOSE);
        } else sent.addListener(ChannelFutureListener.CLOSE_ON_FAILURE);
    }

    @Override public void channelWritabilityChanged(ChannelHandlerContext ctx) {
        ctx.channel().config().setAutoRead(ctx.channel().isWritable());
        ctx.fireChannelWritabilityChanged();
    }

    @Override public void exceptionCaught(ChannelHandlerContext ctx, Throwable error) {
        error.printStackTrace();
        ctx.close();
    }

    public static void main(String[] args) throws Exception {
        Epoll.ensureAvailability();
        Path assets = Path.of(args[2]).toAbsolutePath();
        System.load(assets.resolve("libnetty_wire.so").toString());
        kind = switch (args[0]) {
            case "http" -> 0;
            case "redis" -> 1;
            case "ws" -> 2;
            default -> throw new IllegalArgumentException();
        };
        if (kind == 2) timeout = TimeUnit.MILLISECONDS.toNanos(Integer.parseInt(args[3]));
        else {
            byte[] data = Files.readAllBytes(assets.resolve(args[0] + ".bin"));
            if (data.length != (kind == 0 ? 1048660 : 71000)) throw new IllegalArgumentException();
            fixture = ByteBuffer.allocateDirect(data.length).put(data).flip();
            if (kind == 0) object = Unpooled.unreleasableBuffer(Unpooled.wrappedBuffer(fixture));
        }
        var accept = new EpollEventLoopGroup(1);
        var loops = new EpollEventLoopGroup(Integer.parseInt(args[1]));
        try {
            Channel server = new ServerBootstrap().group(accept, loops).channel(EpollServerSocketChannel.class)
                .childOption(ChannelOption.TCP_NODELAY, true)
                .childOption(ChannelOption.RCVBUF_ALLOCATOR, new FixedRecvByteBufAllocator(512))
                .childHandler(new ChannelInitializer<Channel>() {
                    @Override protected void initChannel(Channel channel) {
                        channel.pipeline().addLast(new MatchedPeer());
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
