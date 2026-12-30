using System.Text.Unicode;
using Rill;
using Rill.Samples;

namespace Lab;

// callback -> WebSocket. Unmask each message straight into the output, answer everything in
// a read with one write, and run the application between the two. Nothing else is stored.
internal struct CallbackEchoState
{
    internal FrameBuffer Output, Fragments;
    internal Opcode Type; // Of the message being assembled.
    internal bool Open, Fragmented;
}

internal readonly struct CallbackEcho : IProtocol<CallbackEchoState>
{
    public static void OnRead(ref ConnectionContext c, ref CallbackEchoState s, ReadOnlySpan<byte> input)
    {
        if (!s.Open)
        {
            int used = WebSocketModels.Upgrade(input, out var reply, out s.Open);
            if (used == 0) return;
            c.Consume(used);
            c.Write(reply!, 0, reply!.Length);
            if (!s.Open) c.Close();
            return;
        }
        int at = 0, error = 0;
        bool close = false;
        while (s.Output.Length < WebSocketModels.Window)
        {
            var rest = input[at..];
            error = WebSocketFrame.Read(rest, false, out var frame);
            int end = frame.Header + frame.Length;
            if (error != 0 || frame.Header == 0 || rest.Length < end) break;
            var payload = rest[frame.Header..end];
            at += end;
            if (frame.Code is Opcode.Text or Opcode.Binary && frame.Final && !s.Fragmented)
            {
                AppWork.Run();
                s.Output.AppendFrame(frame.Code, payload, frame.Mask);
                if (frame.Code == Opcode.Text && !Utf8.IsValid(s.Output.Data[^payload.Length..])) { error = 1007; break; }
            }
            else if ((error = Rare(ref s, frame, payload, ref close)) != 0 || close) break;
        }
        if (error != 0)
        {
            if (error == 1007) s.Output.Release();
            s.Output.AppendClose(error);
            close = true;
            at = input.Length;
        }
        if (at == 0) return;
        c.Consume(at);
        if (s.Output.Length != 0) c.Write(s.Output.Array!, s.Output.Start, s.Output.Length);
        if (close) c.Close();
    }

    static int Rare(ref CallbackEchoState s, in WebSocketFrame frame, ReadOnlySpan<byte> payload, ref bool close)
    {
        if (frame.Code == Opcode.Ping) s.Output.AppendFrame(Opcode.Pong, payload, frame.Mask);
        if (frame.Code == Opcode.Close) { s.Output.AppendFrame(Opcode.Close, payload, frame.Mask); close = true; }
        if (frame.Code >= Opcode.Close) return 0;
        if ((frame.Code == Opcode.Continue) != s.Fragmented) return 1002;
        if (!s.Fragmented) s.Type = frame.Code;
        if (s.Fragments.Length + payload.Length > WebSocketModels.MaxMessage) return 1009;
        WebSocketFrame.Decode(payload, s.Fragments.Append(payload.Length), frame.Mask);
        s.Fragmented = !frame.Final;
        if (s.Fragmented) return 0;
        if (s.Type == Opcode.Text && !Utf8.IsValid(s.Fragments.Data)) return 1007;
        AppWork.Run();
        s.Output.AppendFrame(s.Type, s.Fragments.Data);
        s.Fragments.Release();
        return 0;
    }

    public static void OnWritable(ref ConnectionContext c, ref CallbackEchoState s) => s.Output.Release();
    public static void OnClose(ref ConnectionContext c, ref CallbackEchoState s)
    {
        s.Output.Release();
        s.Fragments.Release();
    }
}
