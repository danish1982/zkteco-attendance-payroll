using System.Buffers.Binary;
using ZkAttendance.Core.Device;

namespace ZkAttendance.Core.Tests.Device;

/// <summary>Exercises ZkTecoClient against MockZkDevice (a scripted local
/// TCP server) - confirms the handshake/auth/read-with-buffer sequencing
/// is wired correctly. This is NOT a substitute for testing against a real
/// TX628 - see ZkTecoClient's own docs on what still needs that.</summary>
public class ZkTecoClientTests
{
    private const ushort SessionId = 1;

    /// <summary>Builds a realistic CMD_GET_FREE_SIZES reply payload (80
    /// bytes, 20 little-endian ints) with just Users (field index 4)
    /// and/or Records (field index 8) set - matches the field layout
    /// read_sizes() confirmed from pyzk.</summary>
    private static byte[] BuildFreeSizesPayload(int? users = null, int? records = null)
    {
        var payload = new byte[80];
        if (users is { } u)
        {
            BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(4 * 4, 4), u);
        }
        if (records is { } r)
        {
            BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(8 * 4, 4), r);
        }
        return payload;
    }

    [Fact]
    public async Task ConnectAsync_DeviceAcksDirectly_Succeeds_NoAuthAttempted()
    {
        await using var device = new MockZkDevice(request => request.Command switch
        {
            ZkCommand.ConnectRequest => (ZkCommand.AckOk, Array.Empty<byte>()),
            _ => throw new InvalidOperationException($"Unexpected command {request.Command} - auth should not have been attempted."),
        }, SessionId);

        using var client = await ZkTecoClient.ConnectAsync("127.0.0.1", device.Port);

        Assert.NotNull(client);
    }

    [Fact]
    public async Task ConnectAsync_DeviceRequiresAuth_SendsCorrectCommKey_Succeeds()
    {
        const int commKey = 12345;
        var expectedKey = ZkCommKey.Make(commKey, SessionId);

        await using var device = new MockZkDevice(request => request.Command switch
        {
            ZkCommand.ConnectRequest => (ZkCommand.AckUnauthorized, Array.Empty<byte>()),
            ZkCommand.AuthRequest when request.Payload.AsSpan().SequenceEqual(expectedKey) => (ZkCommand.AckOk, Array.Empty<byte>()),
            ZkCommand.AuthRequest => (ZkCommand.AckError, Array.Empty<byte>()),
            _ => throw new InvalidOperationException($"Unexpected command {request.Command}"),
        }, SessionId);

        using var client = await ZkTecoClient.ConnectAsync("127.0.0.1", device.Port, commKey);

        Assert.NotNull(client);
    }

    [Fact]
    public async Task ConnectAsync_DeviceRejectsAuth_ThrowsZkProtocolException()
    {
        await using var device = new MockZkDevice(request => request.Command switch
        {
            ZkCommand.ConnectRequest => (ZkCommand.AckUnauthorized, Array.Empty<byte>()),
            ZkCommand.AuthRequest => (ZkCommand.AckError, Array.Empty<byte>()),
            _ => throw new InvalidOperationException($"Unexpected command {request.Command}"),
        }, SessionId);

        await Assert.ThrowsAsync<ZkProtocolException>(() => ZkTecoClient.ConnectAsync("127.0.0.1", device.Port, commKey: 999));
    }

    [Fact]
    public async Task GetAttendanceLogsAsync_SmallBlobReturnedDirectly_ParsesTheRecord()
    {
        var blob = Convert.FromHexString("10000000" + "07000000d534e2310100000063000000"); // 4-byte header + one 16-byte record

        await using var device = new MockZkDevice(request => request.Command switch
        {
            ZkCommand.ConnectRequest => (ZkCommand.AckOk, Array.Empty<byte>()),
            ZkCommand.GetFreeSizes => (ZkCommand.AckOk, BuildFreeSizesPayload(records: 1)),
            ZkCommand.PrepareBuffer => (ZkCommand.Data, blob), // fits in one packet - no chunked read needed
            _ => throw new InvalidOperationException($"Unexpected command {request.Command}"),
        }, SessionId);

        using var client = await ZkTecoClient.ConnectAsync("127.0.0.1", device.Port);
        var records = await client.GetAttendanceLogsAsync();

        Assert.Single(records);
        Assert.Equal("7", records[0].DeviceUserId);
        Assert.Equal(new DateTime(2026, 1, 15, 10, 30, 45), records[0].Timestamp);
        Assert.Equal(1, client.LastDeviceSizes?.Records);
    }

    [Fact]
    public async Task GetAttendanceLogsAsync_AlwaysSendsGetFreeSizesBeforePrepareBuffer()
    {
        // Real-device testing found that skipping GET_FREE_SIZES makes the
        // device ack PREPARE_DATA with zero bytes instead of real data -
        // this test locks in the priming call actually happens, in order.
        var blob = Convert.FromHexString("10000000" + "07000000d534e2310100000063000000");
        var callOrder = new List<string>();

        await using var device = new MockZkDevice(request => request.Command switch
        {
            ZkCommand.ConnectRequest => (ZkCommand.AckOk, Array.Empty<byte>()),
            ZkCommand.GetFreeSizes => Record(callOrder, "GetFreeSizes", (ZkCommand.AckOk, BuildFreeSizesPayload(records: 1))),
            ZkCommand.PrepareBuffer => Record(callOrder, "PrepareBuffer", (ZkCommand.Data, blob)),
            _ => throw new InvalidOperationException($"Unexpected command {request.Command}"),
        }, SessionId);

        using var client = await ZkTecoClient.ConnectAsync("127.0.0.1", device.Port);
        await client.GetAttendanceLogsAsync();

        Assert.Equal(["GetFreeSizes", "PrepareBuffer"], callOrder);
    }

    private static (ushort, byte[]) Record(List<string> callOrder, string name, (ushort Command, byte[] Payload) response)
    {
        callOrder.Add(name);
        return response;
    }

    [Fact]
    public async Task GetAttendanceLogsAsync_ChunkedViaPrepareReadBufferFreeData_ParsesTheRecord()
    {
        var blob = Convert.FromHexString("10000000" + "07000000d534e2310100000063000000"); // 20 bytes total
        var prepareReplyPayload = new byte[5];
        prepareReplyPayload[0] = 1;
        BitConverter.TryWriteBytes(prepareReplyPayload.AsSpan(1), blob.Length);

        var freeDataSent = false;
        (ushort, byte[]) HandleFreeData()
        {
            freeDataSent = true;
            return (ZkCommand.AckOk, Array.Empty<byte>());
        }

        await using var device = new MockZkDevice(request => request.Command switch
        {
            ZkCommand.ConnectRequest => (ZkCommand.AckOk, Array.Empty<byte>()),
            ZkCommand.GetFreeSizes => (ZkCommand.AckOk, BuildFreeSizesPayload(records: 1)),
            ZkCommand.PrepareBuffer => (ZkCommand.AckOk, prepareReplyPayload),
            ZkCommand.ReadBuffer => (ZkCommand.AckData, blob),
            ZkCommand.FreeData => HandleFreeData(),
            _ => throw new InvalidOperationException($"Unexpected command {request.Command}"),
        }, SessionId);

        using var client = await ZkTecoClient.ConnectAsync("127.0.0.1", device.Port);
        var records = await client.GetAttendanceLogsAsync();

        Assert.Single(records);
        Assert.Equal("7", records[0].DeviceUserId);
        Assert.True(freeDataSent);
    }

    [Fact]
    public async Task GetAttendanceLogsAsync_ReadBufferMultiPartContinuation_ParsesTheRecord()
    {
        // Reproduces exactly what Danish's real TX628 sent back for a
        // READ_BUFFER chunk request, confirmed over TWO real-device
        // attempts: a packet whose command is literally PREPARE_DATA
        // (reused as a "more data follows" signal, not an error) carrying
        // a 4-byte size prefix, then the real data as a perfectly normal
        // SECOND wrapped packet (command DATA), then a trailing ACK_OK
        // packet confirming the transfer completed. (A first attempt at
        // this assumed raw unwrapped bytes instead of a second wrapped
        // packet - wrong, and a real trace caught it exactly 16 bytes
        // short of the true end.)
        var recordBytes = Convert.FromHexString("10000000" + "07000000d534e2310100000063000000"); // 20 bytes
        var prepareReplyPayload = new byte[5];
        prepareReplyPayload[0] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(prepareReplyPayload.AsSpan(1, 4), recordBytes.Length);

        ushort serverReplyId = 0;

        await using var device = new MockZkDevice(request =>
        {
            switch (request.Command)
            {
                case ZkCommand.ConnectRequest:
                    return ZkPacketCodec.BuildCommand(ZkCommand.AckOk, SessionId, ref serverReplyId, Array.Empty<byte>());
                case ZkCommand.GetFreeSizes:
                    return ZkPacketCodec.BuildCommand(ZkCommand.AckOk, SessionId, ref serverReplyId, BuildFreeSizesPayload(records: 1));
                case ZkCommand.PrepareBuffer:
                    return ZkPacketCodec.BuildCommand(ZkCommand.AckOk, SessionId, ref serverReplyId, prepareReplyPayload);
                case ZkCommand.ReadBuffer:
                    return BuildMultiPartReply(recordBytes, ref serverReplyId);
                case ZkCommand.FreeData:
                    return ZkPacketCodec.BuildCommand(ZkCommand.AckOk, SessionId, ref serverReplyId, Array.Empty<byte>());
                default:
                    throw new InvalidOperationException($"Unexpected command {request.Command}");
            }
        });

        using var client = await ZkTecoClient.ConnectAsync("127.0.0.1", device.Port);
        var records = await client.GetAttendanceLogsAsync();

        Assert.Single(records);
        Assert.Equal("7", records[0].DeviceUserId);
    }

    /// <summary>Builds the three-packet multi-part reply sequence a real
    /// READ_BUFFER request gets: a size-prefix signal packet (command
    /// PREPARE_DATA), the real data as a normal wrapped packet (command
    /// DATA), and a trailing ACK_OK - all concatenated as the raw bytes
    /// to write back for one request.</summary>
    private static byte[] BuildMultiPartReply(byte[] data, ref ushort serverReplyId)
    {
        var sizePrefix = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(sizePrefix, data.Length);
        var signalPacket = ZkPacketCodec.BuildCommand(ZkCommand.PrepareData, SessionId, ref serverReplyId, sizePrefix);
        var dataPacket = ZkPacketCodec.BuildCommand(ZkCommand.Data, SessionId, ref serverReplyId, data);
        var trailerPacket = ZkPacketCodec.BuildCommand(ZkCommand.AckOk, SessionId, ref serverReplyId, Array.Empty<byte>());
        return signalPacket.Concat(dataPacket).Concat(trailerPacket).ToArray();
    }

    /// <summary>pyzk's <c>MAX_CHUNK</c> for TCP is 0xFFC0 (65,472) bytes -
    /// Danish's real device, with 75,545 records at the 16-byte format,
    /// needs roughly 19 chunks to transfer its full attendance log. The
    /// single-chunk test above only ever exercised one iteration of
    /// ReadBufferedChunksAsync's loop; this one forces exactly 3 by using
    /// a deliberately oversized blob, so a cumulative offset/byte-count
    /// mistake that only shows up after the first chunk has somewhere to
    /// surface.</summary>
    [Fact]
    public async Task GetAttendanceLogsAsync_ThreeChunkTransfer_ReassemblesEveryRecordInOrder()
    {
        const int recordCount = 9375; // 9375 * 16 = 150,000 bytes of records
        const int recordSize = 16;
        var records = new byte[recordCount * recordSize];
        for (var i = 0; i < recordCount; i++)
        {
            BuildSixteenByteRecord(i).CopyTo(records.AsSpan(i * recordSize, recordSize));
        }

        var header = new byte[4]; // the leading total-size header GetAttendanceLogsAsync strips - value unused
        var fullBlob = header.Concat(records).ToArray(); // 150,004 bytes -> chunks of 65472, 65472, 19060

        var prepareReplyPayload = new byte[5];
        prepareReplyPayload[0] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(prepareReplyPayload.AsSpan(1, 4), fullBlob.Length);

        ushort serverReplyId = 0;

        await using var device = new MockZkDevice(request =>
        {
            switch (request.Command)
            {
                case ZkCommand.ConnectRequest:
                    return ZkPacketCodec.BuildCommand(ZkCommand.AckOk, SessionId, ref serverReplyId, Array.Empty<byte>());
                case ZkCommand.GetFreeSizes:
                    return ZkPacketCodec.BuildCommand(ZkCommand.AckOk, SessionId, ref serverReplyId, BuildFreeSizesPayload(records: recordCount));
                case ZkCommand.PrepareBuffer:
                    return ZkPacketCodec.BuildCommand(ZkCommand.AckOk, SessionId, ref serverReplyId, prepareReplyPayload);
                case ZkCommand.ReadBuffer:
                    var start = BinaryPrimitives.ReadInt32LittleEndian(request.Payload.AsSpan(0, 4));
                    var size = BinaryPrimitives.ReadInt32LittleEndian(request.Payload.AsSpan(4, 4));
                    var chunk = fullBlob.AsSpan(start, size).ToArray();
                    return BuildMultiPartReply(chunk, ref serverReplyId);
                case ZkCommand.FreeData:
                    return ZkPacketCodec.BuildCommand(ZkCommand.AckOk, SessionId, ref serverReplyId, Array.Empty<byte>());
                default:
                    throw new InvalidOperationException($"Unexpected command {request.Command}");
            }
        });

        using var client = await ZkTecoClient.ConnectAsync("127.0.0.1", device.Port);
        var parsed = await client.GetAttendanceLogsAsync();

        Assert.Equal(recordCount, parsed.Count);
        Assert.Equal("0", parsed[0].DeviceUserId); // first record, first chunk
        Assert.Equal((65472 / recordSize - 1).ToString(), parsed[65472 / recordSize - 1].DeviceUserId); // last record of chunk 1
        Assert.Equal((65472 / recordSize).ToString(), parsed[65472 / recordSize].DeviceUserId); // first record of chunk 2
        Assert.Equal((recordCount - 1).ToString(), parsed[^1].DeviceUserId); // last record, last chunk
    }

    private static byte[] BuildSixteenByteRecord(int userId)
    {
        var record = new byte[16];
        BinaryPrimitives.WriteInt32LittleEndian(record.AsSpan(0, 4), userId);
        Convert.FromHexString("d534e231").CopyTo(record.AsSpan(4, 4)); // raw timestamp, same fixture as other tests
        record[8] = 1; // status
        record[9] = 0; // punch
        // bytes 10-11 reserved, 12-15 workcode - left zero, unused by the parser
        return record;
    }

    /// <summary>Confirmed against Danish's real device: GET_FREE_SIZES
    /// reported 75,545 records, and the attendance blob was 3,021,804
    /// bytes (a 4-byte header + the records) - (3,021,804 - 4) / 75,545 =
    /// 40.0 exactly, not the 16-byte default RecordFormat was guessing.
    /// This test uses the same two numbers scaled down (2 records, 40
    /// bytes each) so GetAttendanceLogsAsync picks the 40-byte format on
    /// its own rather than needing RecordFormat set explicitly.</summary>
    [Fact]
    public async Task GetAttendanceLogsAsync_AutoDetectsRecordFormat_FromDeviceReportedRecordCount()
    {
        var oneRecord = Convert.FromHexString("2a0037000000000000000000000000000000000000000000000001d534e231000000000000000000"); // 40 bytes, DeviceUserId "7"
        var records = oneRecord.Concat(oneRecord).ToArray(); // 80 bytes, 2 records
        var header = new byte[4];
        var fullBlob = header.Concat(records).ToArray(); // 84 bytes total

        var prepareReplyPayload = new byte[5];
        prepareReplyPayload[0] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(prepareReplyPayload.AsSpan(1, 4), fullBlob.Length);

        ushort serverReplyId = 0;

        await using var device = new MockZkDevice(request => request.Command switch
        {
            ZkCommand.ConnectRequest => ZkPacketCodec.BuildCommand(ZkCommand.AckOk, SessionId, ref serverReplyId, Array.Empty<byte>()),
            ZkCommand.GetFreeSizes => ZkPacketCodec.BuildCommand(ZkCommand.AckOk, SessionId, ref serverReplyId, BuildFreeSizesPayload(records: 2)),
            ZkCommand.PrepareBuffer => ZkPacketCodec.BuildCommand(ZkCommand.AckOk, SessionId, ref serverReplyId, prepareReplyPayload),
            ZkCommand.ReadBuffer => BuildMultiPartReply(fullBlob, ref serverReplyId),
            ZkCommand.FreeData => ZkPacketCodec.BuildCommand(ZkCommand.AckOk, SessionId, ref serverReplyId, Array.Empty<byte>()),
            _ => throw new InvalidOperationException($"Unexpected command {request.Command}"),
        });

        using var client = await ZkTecoClient.ConnectAsync("127.0.0.1", device.Port);
        // RecordFormat deliberately left at its SixteenByte default - if
        // auto-detection didn't kick in, parsing 80 bytes as 16-byte
        // records would give 5 garbage records instead of 2 real ones.
        var parsed = await client.GetAttendanceLogsAsync();

        Assert.Equal(2, parsed.Count);
        Assert.Equal("7", parsed[0].DeviceUserId);
        Assert.Equal("7", parsed[1].DeviceUserId);
    }

    [Fact]
    public async Task GetUsersAsync_NoUsersReported_ReturnsEmpty_NoBufferedReadAttempted()
    {
        // Matches pyzk's own get_users() short-circuit: it doesn't even
        // attempt the buffered read when the device reports zero users.
        await using var device = new MockZkDevice(request => request.Command switch
        {
            ZkCommand.ConnectRequest => (ZkCommand.AckOk, Array.Empty<byte>()),
            ZkCommand.GetFreeSizes => (ZkCommand.AckOk, BuildFreeSizesPayload(users: 0)),
            _ => throw new InvalidOperationException($"Unexpected command {request.Command} - should have short-circuited."),
        }, SessionId);

        using var client = await ZkTecoClient.ConnectAsync("127.0.0.1", device.Port);
        var users = await client.GetUsersAsync();

        Assert.Empty(users);
    }

    [Fact]
    public async Task GetUsersAsync_SmallBlobReturnedDirectly_AutoDetectsFormat_ParsesTheUser()
    {
        var oneUser = Convert.FromHexString(
            "07000000000000000000004661697a616e00000000000000000000000000000000000000000000000000000000000000313031000000000000000000000000000000000000000000"); // 72 bytes, DeviceUser uid=7 "Faizan" user_id="101"
        var header = new byte[4];
        var blob = header.Concat(oneUser).ToArray(); // 76 bytes total

        await using var device = new MockZkDevice(request => request.Command switch
        {
            ZkCommand.ConnectRequest => (ZkCommand.AckOk, Array.Empty<byte>()),
            ZkCommand.GetFreeSizes => (ZkCommand.AckOk, BuildFreeSizesPayload(users: 1)),
            ZkCommand.PrepareBuffer => (ZkCommand.Data, blob), // fits in one packet - no chunked read needed
            _ => throw new InvalidOperationException($"Unexpected command {request.Command}"),
        }, SessionId);

        using var client = await ZkTecoClient.ConnectAsync("127.0.0.1", device.Port);
        // UserFormat deliberately left at its SeventyTwoByte default here
        // to confirm the "happy path" still works when auto-detect and
        // the configured fallback agree - the next test confirms
        // auto-detect actually overrides a WRONG configured default.
        var users = await client.GetUsersAsync();

        Assert.Single(users);
        Assert.Equal(7, users[0].Uid);
        Assert.Equal("Faizan", users[0].Name);
        Assert.Equal("101", users[0].EffectiveId);
    }

    [Fact]
    public async Task GetUsersAsync_ChunkedViaMultiPartReply_AutoDetectsFormatOverridingWrongDefault()
    {
        var oneUser = Convert.FromHexString(
            "65000000000000004a6f686e20446f65000000000001000065000000"); // 28 bytes, uid=101, "John Doe", user_id=101
        var header = new byte[4];
        var blob = header.Concat(oneUser).ToArray(); // 32 bytes total

        var prepareReplyPayload = new byte[5];
        prepareReplyPayload[0] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(prepareReplyPayload.AsSpan(1, 4), blob.Length);

        ushort serverReplyId = 0;

        await using var device = new MockZkDevice(request => request.Command switch
        {
            ZkCommand.ConnectRequest => ZkPacketCodec.BuildCommand(ZkCommand.AckOk, SessionId, ref serverReplyId, Array.Empty<byte>()),
            ZkCommand.GetFreeSizes => ZkPacketCodec.BuildCommand(ZkCommand.AckOk, SessionId, ref serverReplyId, BuildFreeSizesPayload(users: 1)),
            ZkCommand.PrepareBuffer => ZkPacketCodec.BuildCommand(ZkCommand.AckOk, SessionId, ref serverReplyId, prepareReplyPayload),
            ZkCommand.ReadBuffer => BuildMultiPartReply(blob, ref serverReplyId),
            ZkCommand.FreeData => ZkPacketCodec.BuildCommand(ZkCommand.AckOk, SessionId, ref serverReplyId, Array.Empty<byte>()),
            _ => throw new InvalidOperationException($"Unexpected command {request.Command}"),
        });

        using var client = await ZkTecoClient.ConnectAsync("127.0.0.1", device.Port);
        // UserFormat left at its (wrong, for this data) SeventyTwoByte
        // default - if auto-detection didn't override it, 32 bytes
        // wouldn't even divide evenly into 72-byte records.
        var users = await client.GetUsersAsync();

        Assert.Single(users);
        Assert.Equal(101, users[0].Uid);
        Assert.Equal("John Doe", users[0].Name);
    }
}
