using System.Text;

static partial class Load
{
    public static (byte[], ReadOnlyMemory<byte>) Request(string work, int id)
    {
        if (work == "http") return ("GET /object HTTP/1.1\r\nHost: localhost\r\n\r\n"u8.ToArray(), Objects.Response);
        if (work is "ping" or "hop" or "hop-source" or "task" or "delay")
        {
            var echo = new byte[Lab.PingProtocol.Bytes];
            new Random(id).NextBytes(echo);
            return (echo, echo);
        }
        if (work != "redis") throw new ArgumentException(work);
        var req = new StringBuilder();
        var result = new MemoryStream();
        for (int i = 0; i < Cache.Batch; i++)
        {
            int key = (id * 57 + i * 13) % Cache.KeyCount;
            req.Append($"*2\r\n$3\r\nGET\r\n$3\r\n{key:D3}\r\n");
            result.Write("$64\r\n"u8);
            byte[] bytes = new byte[Cache.ValueSize];
            new Random(key + 1).NextBytes(bytes);
            result.Write(bytes);
            result.Write("\r\n"u8);
        }
        return (Encoding.ASCII.GetBytes(req.ToString()), result.ToArray());
    }
}
