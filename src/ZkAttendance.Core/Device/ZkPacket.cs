using System.Buffers.Binary;

namespace ZkAttendance.Core.Device;

/// <summary>Represents one parsed inner packet (after stripping the 8-byte
/// TCP wrapper): Command/SessionId/ReplyId from the header, plus whatever
/// payload followed.</summary>
public sealed record ZkPacket(ushort Command, ushort SessionId, ushort ReplyId, byte[] Payload);

/// <summary>Builds and parses ZKTeco TCP packets. Port of pyzk's
/// `__create_header`/`__create_tcp_top` (building) and
/// `__test_tcp_top`/header unpack (parsing) - see ZkChecksum's own docs for
/// why this is a literal port rather than a "cleaned up" rewrite.</summary>
public static class ZkPacketCodec
{
    private const int TcpWrapperLength = 8;
    private const int HeaderLength = 8;

    /// <summary>Builds one full TCP-wrapped request packet. Mirrors pyzt's
    /// own odd-looking but intentional order of operations: the checksum is
    /// computed against a header using the OLD reply id, then reply id is
    /// incremented, and the FINAL header carries the new reply id alongside
    /// that already-computed checksum. replyId is updated in place to the
    /// new value the caller should use for its next call.</summary>
    public static byte[] BuildCommand(ushort command, ushort sessionId, ref ushort replyId, ReadOnlySpan<byte> payload)
    {
        var inner = new byte[HeaderLength + payload.Length];
        WriteHeader(inner, command, checksum: 0, sessionId, replyId);
        payload.CopyTo(inner.AsSpan(HeaderLength));

        var checksum = ZkChecksum.Compute(inner);

        var newReplyId = replyId + 1;
        if (newReplyId >= ushort.MaxValue)
        {
            newReplyId -= ushort.MaxValue;
        }
        replyId = (ushort)newReplyId;

        WriteHeader(inner, command, checksum, sessionId, replyId);

        return WrapTcp(inner);
    }

    private static void WriteHeader(byte[] buffer, ushort command, ushort checksum, ushort sessionId, ushort replyId)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(0), command);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(2), checksum);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(4), sessionId);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(6), replyId);
    }

    private static byte[] WrapTcp(byte[] innerPacket)
    {
        var result = new byte[TcpWrapperLength + innerPacket.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(0), ZkCommand.TcpMagic1);
        BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(2), ZkCommand.TcpMagic2);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4), (uint)innerPacket.Length);
        innerPacket.CopyTo(result, TcpWrapperLength);
        return result;
    }

    /// <summary>Reads the 8-byte TCP wrapper and returns the inner packet's
    /// declared length, or null if the magic bytes don't match (not a valid
    /// ZKTeco packet).</summary>
    public static int? TryReadTcpWrapperLength(ReadOnlySpan<byte> wrapper)
    {
        if (wrapper.Length < TcpWrapperLength)
        {
            return null;
        }

        var magic1 = BinaryPrimitives.ReadUInt16LittleEndian(wrapper);
        var magic2 = BinaryPrimitives.ReadUInt16LittleEndian(wrapper[2..]);
        if (magic1 != ZkCommand.TcpMagic1 || magic2 != ZkCommand.TcpMagic2)
        {
            return null;
        }

        return (int)BinaryPrimitives.ReadUInt32LittleEndian(wrapper[4..]);
    }

    /// <summary>Parses an inner packet (header + payload, i.e. everything
    /// after the 8-byte TCP wrapper).</summary>
    public static ZkPacket ParseInner(ReadOnlySpan<byte> inner)
    {
        var command = BinaryPrimitives.ReadUInt16LittleEndian(inner);
        var sessionId = BinaryPrimitives.ReadUInt16LittleEndian(inner[4..]);
        var replyId = BinaryPrimitives.ReadUInt16LittleEndian(inner[6..]);
        return new ZkPacket(command, sessionId, replyId, inner[HeaderLength..].ToArray());
    }
}
