using System.Buffers.Binary;
using System.Net.Sockets;

namespace ZkAttendance.Core.Device;

/// <summary>TCP client for a ZKTeco attendance terminal (built against the
/// TX628 Danish owns), implementing the reverse-engineered protocol that
/// pyzk documents (ZKTeco has never published an official spec). This is
/// explicitly the single highest-uncertainty part of the whole app - the
/// checksum/framing/time-codec/comm-key pieces it builds on
/// (ZkChecksum/ZkPacketCodec/ZkTimeCodec/ZkCommKey) were cross-checked
/// byte-for-byte against pyzk's own reference implementation and are
/// trustworthy; this class's higher-level PREPARE_DATA/READ_BUFFER/
/// FREE_DATA sequencing is a faithful best-effort port (tested against a
/// local mock TCP server, not a real device) and <see cref="RecordFormat"/>
/// is a configurable guess (defaulting to the most common modern format)
/// rather than something the protocol lets us detect automatically without
/// a command this port doesn't yet implement. Needs real-device
/// verification before being trusted for payroll.</summary>
public sealed class ZkTecoClient : IDisposable
{
    private const int MaxChunkBytes = 0xFFC0; // pyzk's TCP MAX_CHUNK

    private const int MaxLogLines = 200; // bounded - a 75k-record device can mean ~19 chunk round trips

    private readonly Stream _stream;
    private ushort _sessionId;
    private ushort _replyId = ushort.MaxValue - 1; // pyzk starts here
    private readonly List<string> _log = [];

    /// <summary>A short, bounded trace of every exchange (command sent,
    /// response command/length, chunk loop progress) - exists because the
    /// real-device debugging on this protocol has repeatedly needed exact
    /// bytes to diagnose, not just "it failed." Callers (e.g.
    /// DeviceSyncViewModel) should persist this somewhere readable on
    /// both success and failure, since a failure's own exception message
    /// only carries the last few lines.</summary>
    public IReadOnlyList<string> DiagnosticLog => _log;

    private void Log(string line)
    {
        _log.Add(line);
        if (_log.Count > MaxLogLines)
        {
            _log.RemoveAt(0);
        }
    }

    /// <summary>Fallback only - <see cref="GetAttendanceLogsAsync"/> auto-
    /// detects the real record size from GET_FREE_SIZES' own reported
    /// record count (see DetermineRecordFormat) whenever that's
    /// available, since that's exactly what pyzk itself relies on and
    /// it's been confirmed correct against Danish's real device. This is
    /// only used if that device-reported count is missing or doesn't
    /// land on one of the three known formats.</summary>
    public AttendanceRecordFormat RecordFormat { get; set; } = AttendanceRecordFormat.SixteenByte;

    private ZkTecoClient(Stream stream) => _stream = stream;

    public static async Task<ZkTecoClient> ConnectAsync(string host, int port, int commKey = 0, CancellationToken ct = default)
    {
        var tcpClient = new TcpClient();
        await tcpClient.ConnectAsync(host, port, ct);
        var client = new ZkTecoClient(tcpClient.GetStream());
        try
        {
            await client.HandshakeAsync(commKey, ct);
            return client;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private async Task HandshakeAsync(int commKey, CancellationToken ct)
    {
        var connectReply = await SendCommandAsync(ZkCommand.ConnectRequest, ReadOnlyMemory<byte>.Empty, ct);
        _sessionId = connectReply.SessionId;

        if (connectReply.Command == ZkCommand.AckUnauthorized)
        {
            var commKeyBytes = ZkCommKey.Make(commKey, _sessionId);
            connectReply = await SendCommandAsync(ZkCommand.AuthRequest, commKeyBytes, ct);
        }

        if (!ZkCommand.IsAck(connectReply.Command))
        {
            throw new ZkProtocolException(
                $"Device rejected connection (response code {ZkCommand.Describe(connectReply.Command)}, payload: {ToHex(connectReply.Payload)}).");
        }
    }

    public Task DisconnectAsync(CancellationToken ct = default) =>
        SendCommandAsync(ZkCommand.ExitRequest, ReadOnlyMemory<byte>.Empty, ct);

    /// <summary>The device's own reported record/user/finger counts from
    /// the most recent GetAttendanceLogsAsync call - null if that hasn't
    /// been called yet, or if the device's reply was too short to parse.
    /// Mainly useful to cross-check against how many records actually got
    /// parsed (see <see cref="RecordFormat"/>'s own docs).</summary>
    public DeviceSizes? LastDeviceSizes { get; private set; }

    public async Task<IReadOnlyList<RawAttendanceRecord>> GetAttendanceLogsAsync(CancellationToken ct = default)
    {
        // Real-device testing found that skipping this makes the device
        // ack the attendance-log request with zero bytes instead of
        // actual data - pyzk's own get_attendance() always calls this
        // first too, so this isn't just informational bookkeeping.
        LastDeviceSizes = await ReadSizesAsync(ct);

        var blob = await ReadWithBufferAsync(ZkCommand.AttendanceLogRequest, ct);

        // The assembled blob always starts with a 4-byte total-size header
        // (per pyzk's get_attendance) before the fixed-size records begin.
        if (blob.Length < 4)
        {
            return Array.Empty<RawAttendanceRecord>();
        }

        var effectiveFormat = DetermineRecordFormat(blob.Length - 4);
        return AttendanceRecordParser.ParseAll(blob.AsSpan(4), effectiveFormat);
    }

    /// <summary>Real-device testing found the 16-byte default guess wrong
    /// for Danish's TX628 (timestamps decoded to un-representable
    /// DateTimes) - same thing pyzk avoids entirely by computing
    /// `record_size = total_size // self.records` from GET_FREE_SIZES'
    /// own reported count, which we already have as LastDeviceSizes.
    /// Confirmed against a real total size (3,021,804 bytes, 4-byte
    /// header + 75,545 records): (3,021,804 - 4) / 75,545 = 40.0 exactly.
    /// Falls back to the configured <see cref="RecordFormat"/> only when
    /// GET_FREE_SIZES didn't return a usable record count, or the
    /// division doesn't land on one of the three known formats.</summary>
    private AttendanceRecordFormat DetermineRecordFormat(int recordsByteLength)
    {
        if (LastDeviceSizes is { Records: > 0 } sizes && recordsByteLength % sizes.Records == 0)
        {
            var size = recordsByteLength / sizes.Records;
            if (size is 8 or 16 or 40)
            {
                Log($"  record format auto-detected: {size} bytes/record ({recordsByteLength} data byte(s) / {sizes.Records} reported record(s))");
                return (AttendanceRecordFormat)size;
            }
            Log($"  record format auto-detect: {recordsByteLength}/{sizes.Records} = {size} bytes/record, not a known format - using configured RecordFormat ({RecordFormat})");
        }
        else
        {
            Log($"  record format auto-detect: no usable device-reported record count - using configured RecordFormat ({RecordFormat})");
        }

        return RecordFormat;
    }

    /// <summary>Fallback only, same spirit as <see cref="RecordFormat"/> -
    /// used if GET_FREE_SIZES doesn't return a usable user count or the
    /// division doesn't land on one of the three known formats.</summary>
    public UserRecordFormat UserFormat { get; set; } = UserRecordFormat.SeventyTwoByte;

    /// <summary>Port of pyzk's get_users(): depends on read_sizes() the
    /// same way get_attendance() does (populates LastDeviceSizes.Users),
    /// short-circuits to an empty list if the device reports zero users
    /// (matches pyzk's own behavior - it doesn't even attempt the buffered
    /// read in that case), and auto-detects the record format from the
    /// device's own reported user count the same way attendance records
    /// do, rather than guessing.</summary>
    public async Task<IReadOnlyList<DeviceUser>> GetUsersAsync(CancellationToken ct = default)
    {
        LastDeviceSizes = await ReadSizesAsync(ct);

        if (LastDeviceSizes is not { Users: > 0 })
        {
            return Array.Empty<DeviceUser>();
        }

        var blob = await ReadWithBufferAsync(ZkCommand.UserTempRequest, ct, fct: ZkCommand.FctUser);

        if (blob.Length < 4)
        {
            return Array.Empty<DeviceUser>();
        }

        var effectiveFormat = DetermineUserFormat(blob.Length - 4);
        return DeviceUserParser.ParseAll(blob.AsSpan(4), effectiveFormat);
    }

    private UserRecordFormat DetermineUserFormat(int usersByteLength)
    {
        if (LastDeviceSizes is { Users: > 0 } sizes && usersByteLength % sizes.Users == 0)
        {
            var size = usersByteLength / sizes.Users;
            if (size is 28 or 72 or 120)
            {
                Log($"  user format auto-detected: {size} bytes/user ({usersByteLength} data byte(s) / {sizes.Users} reported user(s))");
                return (UserRecordFormat)size;
            }
            Log($"  user format auto-detect: {usersByteLength}/{sizes.Users} = {size} bytes/user, not a known format - using configured UserFormat ({UserFormat})");
        }
        else
        {
            Log("  user format auto-detect: no usable device-reported user count - using configured UserFormat " + UserFormat);
        }

        return UserFormat;
    }

    /// <summary>Port of pyzk's read_sizes(): CMD_GET_FREE_SIZES, empty
    /// payload, reply parsed as 20 native (little-endian in practice) 4-
    /// byte ints - see DeviceSizes for which indices map to which field.
    /// Returns null rather than throwing on a short/non-ack reply, since
    /// this is a nice-to-have diagnostic, not something worth failing the
    /// whole sync over on its own.</summary>
    private async Task<DeviceSizes?> ReadSizesAsync(CancellationToken ct)
    {
        var reply = await SendCommandAsync(ZkCommand.GetFreeSizes, ReadOnlyMemory<byte>.Empty, ct);
        if (!ZkCommand.IsAck(reply.Command) || reply.Payload.Length < 80)
        {
            return null;
        }

        int ReadInt(int fieldIndex) => BinaryPrimitives.ReadInt32LittleEndian(reply.Payload.AsSpan(fieldIndex * 4, 4));

        return new DeviceSizes(
            Users: ReadInt(4),
            Fingers: ReadInt(6),
            Records: ReadInt(8),
            Cards: ReadInt(12),
            FingersCapacity: ReadInt(14),
            UsersCapacity: ReadInt(15),
            RecordsCapacity: ReadInt(16),
            FingersAvailable: ReadInt(17),
            UsersAvailable: ReadInt(18),
            RecordsAvailable: ReadInt(19));
    }

    /// <summary>Port of pyzk's read_with_buffer: asks the device to prepare
    /// a (possibly large) reply for `command` (with an optional `fct`
    /// "function type" - e.g. ZkCommand.FctUser for the user list, 0 for
    /// everything else so far), then either takes it directly (small
    /// replies arrive as one CMD_DATA packet) or pulls it in
    /// MaxChunkBytes-sized pieces via CMD_READ_BUFFER, releasing the
    /// device's buffer with CMD_FREE_DATA once done.</summary>
    private async Task<byte[]> ReadWithBufferAsync(ushort command, CancellationToken ct, ushort fct = 0)
    {
        var requestPayload = new byte[11]; // pack('<bhii', 1, command, fct, ext=0)
        requestPayload[0] = 1;
        BinaryPrimitives.WriteInt16LittleEndian(requestPayload.AsSpan(1, 2), (short)command);
        BinaryPrimitives.WriteInt32LittleEndian(requestPayload.AsSpan(3, 4), fct);
        BinaryPrimitives.WriteInt32LittleEndian(requestPayload.AsSpan(7, 4), 0);

        var prepareReply = await SendCommandAsync(ZkCommand.PrepareBuffer, requestPayload, ct);

        if (prepareReply.Command == ZkCommand.Data)
        {
            return prepareReply.Payload; // whole blob fit in one packet - no chunked read needed
        }

        if (!ZkCommand.IsAck(prepareReply.Command))
        {
            throw new ZkProtocolException(
                $"Device rejected PREPARE_BUFFER for command {command} " +
                $"(response code {ZkCommand.Describe(prepareReply.Command)}, payload: {ToHex(prepareReply.Payload)}). " +
                $"{DescribeLastDeviceSizes()}");
        }

        if (prepareReply.Payload.Length < 5)
        {
            throw new ZkProtocolException(
                $"PREPARE_BUFFER reply too short to contain a buffer size " +
                $"(response code {ZkCommand.Describe(prepareReply.Command)}, payload: {ToHex(prepareReply.Payload)} - " +
                $"{prepareReply.Payload.Length} byte(s), need at least 5). " +
                $"Request payload sent was: {ToHex(requestPayload)}. {DescribeLastDeviceSizes()}");
        }

        var totalSize = BinaryPrimitives.ReadInt32LittleEndian(prepareReply.Payload.AsSpan(1, 4));
        var blob = await ReadBufferedChunksAsync(totalSize, ct);

        await SendCommandAsync(ZkCommand.FreeData, ReadOnlyMemory<byte>.Empty, ct);

        return blob;
    }

    private async Task<byte[]> ReadBufferedChunksAsync(int totalSize, CancellationToken ct)
    {
        var result = new byte[totalSize];
        var start = 0;

        while (start < totalSize)
        {
            var chunkSize = Math.Min(MaxChunkBytes, totalSize - start);
            Log($"chunk: start={start} size={chunkSize} of totalSize={totalSize}");
            var requestPayload = new byte[8]; // pack('<ii', start, size)
            BinaryPrimitives.WriteInt32LittleEndian(requestPayload.AsSpan(0, 4), start);
            BinaryPrimitives.WriteInt32LittleEndian(requestPayload.AsSpan(4, 4), chunkSize);

            var reply = await SendCommandAsync(ZkCommand.ReadBuffer, requestPayload, ct);
            if (!ZkCommand.IsAck(reply.Command))
            {
                throw new ZkProtocolException(
                    $"Device rejected READ_BUFFER chunk at offset {start} " +
                    $"(response code {ZkCommand.Describe(reply.Command)}, payload: {ToHex(reply.Payload)}). " +
                    $"Recent trace:\n{string.Join('\n', _log.TakeLast(15))}");
            }

            var copyLength = Math.Min(chunkSize, reply.Payload.Length);
            if (reply.Payload.Length != chunkSize)
            {
                // Flagged, not (yet) treated as fatal: if the device ever
                // returns fewer bytes than requested, advancing by the
                // REQUESTED chunkSize rather than the ACTUAL payload
                // length would leave a gap in the reassembled buffer -
                // worth knowing about even though it wouldn't by itself
                // explain a stream-framing desync.
                Log($"  WARNING: requested {chunkSize} byte(s) but got {reply.Payload.Length}");
            }
            reply.Payload.AsSpan(0, copyLength).CopyTo(result.AsSpan(start));
            start += chunkSize;
        }

        return result;
    }

    private async Task<ZkPacket> SendCommandAsync(ushort command, ReadOnlyMemory<byte> payload, CancellationToken ct)
    {
        Log($"SEND {ZkCommand.Describe(command)} len={payload.Length}" + (payload.Length <= 32 ? $" payload={ToHex(payload.ToArray())}" : ""));

        var packet = ZkPacketCodec.BuildCommand(command, _sessionId, ref _replyId, payload.Span);
        await _stream.WriteAsync(packet, ct);
        var reply = await ReadPacketAsync(ct);

        Log($"RECV {ZkCommand.Describe(reply.Command)} len={reply.Payload.Length}" + (reply.Payload.Length <= 32 ? $" payload={ToHex(reply.Payload)}" : ""));

        // pyzk re-syncs its reply id from whatever the device just echoed
        // back, then increments from THAT for the next send - not a pure
        // client-side counter.
        _replyId = reply.ReplyId;
        return reply;
    }

    private async Task<ZkPacket> ReadPacketAsync(CancellationToken ct)
    {
        var packet = await ReadOnePacketAsync(ct);

        if (packet.Command != ZkCommand.PrepareData || packet.Payload.Length < 4)
        {
            return packet;
        }

        // The device is signalling a multi-part reply (pyzk's
        // CMD_PREPARE_DATA response branch): this packet's payload is
        // just a 4-byte size prefix. First real-device attempt at this
        // assumed the real payload followed as that many RAW bytes with
        // no wrapper of their own - WRONG, confirmed by a second
        // real-device trace: that produced "Invalid TCP wrapper (bad
        // magic bytes) - got 0000000000000000" exactly 16 bytes before
        // the true end of the real data (consistent with treating a
        // wrapped packet's own 16-byte header as if it were payload). The
        // real structure is pyzk's own `__recieve_tcp_data`: the data
        // arrives as a perfectly normal SECOND TCP-wrapped packet (command
        // CMD_DATA), THEN a trailing 16-byte ACK_OK confirming the
        // transfer completed - just reuse ReadOnePacketAsync for it, same
        // as every other packet; its own wrapper already says exactly how
        // many bytes to read, no need to trust the signal's size prefix
        // for framing (only as a cross-check).
        var expectedSize = BinaryPrimitives.ReadInt32LittleEndian(packet.Payload.AsSpan(0, 4));
        Log($"  multi-part signal: expecting a DATA packet carrying {expectedSize} byte(s)");

        var dataPacket = await ReadOnePacketAsync(ct);
        Log($"  multi-part data packet: {ZkCommand.Describe(dataPacket.Command)} len={dataPacket.Payload.Length}" +
            (dataPacket.Payload.Length != expectedSize ? $" (expected {expectedSize}!)" : ""));
        if (dataPacket.Command != ZkCommand.Data)
        {
            throw new ZkProtocolException(
                $"Expected a DATA packet after the multi-part signal, got {ZkCommand.Describe(dataPacket.Command)}. " +
                $"Recent trace:\n{string.Join('\n', _log.TakeLast(15))}");
        }

        var trailer = await ReadOnePacketAsync(ct);
        Log($"  multi-part trailer: {ZkCommand.Describe(trailer.Command)} len={trailer.Payload.Length}");
        if (trailer.Command != ZkCommand.AckOk)
        {
            throw new ZkProtocolException(
                $"Multi-part transfer did not end with ACK_OK (got {ZkCommand.Describe(trailer.Command)}). " +
                $"Recent trace:\n{string.Join('\n', _log.TakeLast(15))}");
        }

        // The transfer as a whole succeeded - report it as an ack with
        // the real data packet's payload, so callers' IsAck() checks see
        // this as the success it actually is rather than a raw 1500.
        return packet with { Command = ZkCommand.AckOk, Payload = dataPacket.Payload };
    }

    private async Task<ZkPacket> ReadOnePacketAsync(CancellationToken ct)
    {
        var wrapper = await ReadExactlyAsync(8, ct);
        var length = ZkPacketCodec.TryReadTcpWrapperLength(wrapper);
        if (length is null)
        {
            throw new ZkProtocolException(
                $"Invalid TCP wrapper (bad magic bytes) - got {ToHex(wrapper)}. " +
                $"Recent trace:\n{string.Join('\n', _log.TakeLast(15))}");
        }
        var inner = await ReadExactlyAsync(length.Value, ct);
        return ZkPacketCodec.ParseInner(inner);
    }

    private async Task<byte[]> ReadExactlyAsync(int count, CancellationToken ct)
    {
        var buffer = new byte[count];
        var read = 0;
        while (read < count)
        {
            var n = await _stream.ReadAsync(buffer.AsMemory(read, count - read), ct);
            if (n == 0)
            {
                throw new ZkProtocolException(
                    $"Device closed the connection unexpectedly (wanted {count} byte(s), got {read}). " +
                    $"Recent trace:\n{string.Join('\n', _log.TakeLast(15))}");
            }
            read += n;
        }
        return buffer;
    }

    private static string ToHex(byte[] bytes) => bytes.Length == 0 ? "(empty)" : Convert.ToHexString(bytes);

    private string DescribeLastDeviceSizes() => LastDeviceSizes is { } sizes
        ? $"GET_FREE_SIZES reported {sizes.Records} record(s), {sizes.Users} user(s)."
        : "GET_FREE_SIZES did not return usable data either.";

    public void Dispose() => _stream.Dispose();
}
