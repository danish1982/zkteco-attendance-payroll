using System.Net;
using System.Net.Sockets;
using ZkAttendance.Core.Device;

namespace ZkAttendance.Core.Tests.Device;

/// <summary>A tiny scripted TCP server standing in for a real ZKTeco
/// device, so ZkTecoClient's handshake/read-with-buffer sequencing can be
/// tested against real socket I/O (partial reads included) without
/// needing actual hardware. `handler` receives each parsed request and
/// returns the response command/payload to send back - callers script
/// device behavior per test rather than this class guessing at it.</summary>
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
        _serverTask = RunAsync(handler, sessionId, _cts.Token);
    }

    private async Task RunAsync(Func<ZkPacket, (ushort, byte[])> handler, ushort sessionId, CancellationToken ct)
    {
        try
        {
            using var client = await _listener.AcceptTcpClientAsync(ct);
            using var stream = client.GetStream();
            ushort replyId = 0;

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

                var (responseCommand, responsePayload) = handler(request);
                var responsePacket = ZkPacketCodec.BuildCommand(responseCommand, sessionId, ref replyId, responsePayload);
                await stream.WriteAsync(responsePacket, ct);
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
