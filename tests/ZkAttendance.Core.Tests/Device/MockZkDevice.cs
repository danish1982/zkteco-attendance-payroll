using System.Net;
using System.Net.Sockets;
using ZkAttendance.Core.Device;

namespace ZkAttendance.Core.Tests.Device;

/// <summary>A tiny scripted TCP server standing in for a real ZKTeco
/// device, so ZkTecoClient's handshake/read-with-buffer sequencing can be
/// tested against real socket I/O (partial reads included) without
/// needing actual hardware. The tuple-returning constructor covers most
/// tests (one wrapped packet in, one wrapped packet out); the raw-bytes
/// constructor exists for scripting ZkTecoClient's multi-part
/// continuation handling, where a single logical reply spans a wrapped
/// packet, then raw unwrapped bytes, then another wrapped packet - more
/// than the tuple form can express.</summary>
internal sealed class MockZkDevice : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _serverTask;

    public int Port { get; }

    public MockZkDevice(Func<ZkPacket, (ushort ResponseCommand, byte[] ResponsePayload)> handler, ushort sessionId = 1)
    {
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _serverTask = RunAsync(request =>
        {
            var replyId = _nextReplyId;
            var (responseCommand, responsePayload) = handler(request);
            var responsePacket = ZkPacketCodec.BuildCommand(responseCommand, sessionId, ref replyId, responsePayload);
            _nextReplyId = replyId;
            return responsePacket;
        }, _cts.Token);
    }

    public MockZkDevice(Func<ZkPacket, byte[]> rawHandler, ushort sessionId = 1)
    {
        _ = sessionId; // raw handler builds its own packets, so it owns session/reply ids itself
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _serverTask = RunAsync(rawHandler, _cts.Token);
    }

    private ushort _nextReplyId;

    private async Task RunAsync(Func<ZkPacket, byte[]> rawHandler, CancellationToken ct)
    {
        try
        {
            using var client = await _listener.AcceptTcpClientAsync(ct);
            using var stream = client.GetStream();

            while (!ct.IsCancellationRequested)
            {
                byte[] wrapper;
                try
                {
                    wrapper = await ReadExactlyAsync(stream, 8, ct);
                }
                catch (Exception)
                {
                    return; // client disconnected
                }

                var length = ZkPacketCodec.TryReadTcpWrapperLength(wrapper);
                if (length is null)
                {
                    return;
                }

                var inner = await ReadExactlyAsync(stream, length.Value, ct);
                var request = ZkPacketCodec.ParseInner(inner);

                var responseBytes = rawHandler(request);
                await stream.WriteAsync(responseBytes, ct);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
    }

    private static async Task<byte[]> ReadExactlyAsync(Stream stream, int count, CancellationToken ct)
    {
        var buffer = new byte[count];
        var read = 0;
        while (read < count)
        {
            var n = await stream.ReadAsync(buffer.AsMemory(read, count - read), ct);
            if (n == 0)
            {
                throw new IOException("Mock device connection closed mid-read.");
            }
            read += n;
        }
        return buffer;
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        _listener.Stop();
        try
        {
            await _serverTask;
        }
        catch
        {
            // Best-effort shutdown - nothing to do if the server task already faulted.
        }
    }
}
