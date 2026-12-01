namespace ZkAttendance.Core.Device;

/// <summary>Byte-for-byte port of pyzk's `make_commkey` - computes the
/// CMD_AUTH payload from the device's configured communication key and the
/// session id CMD_CONNECT just returned. Needed only when CMD_CONNECT's
/// reply is CMD_ACK_UNAUTH (the device has a non-zero comm key set).</summary>
public static class ZkCommKey
{
    public static byte[] Make(int commKey, int sessionId, byte ticks = 50)
    {
        uint k = 0;
        for (var i = 0; i < 32; i++)
        {
            k = (commKey & (1 << i)) != 0 ? (k << 1) | 1 : k << 1;
        }
        k += unchecked((uint)sessionId);

        var bytes = new byte[4];
        bytes[0] = (byte)(k & 0xFF);
        bytes[1] = (byte)((k >> 8) & 0xFF);
        bytes[2] = (byte)((k >> 16) & 0xFF);
        bytes[3] = (byte)((k >> 24) & 0xFF);

        bytes[0] ^= (byte)'Z';
        bytes[1] ^= (byte)'K';
        bytes[2] ^= (byte)'S';
        bytes[3] ^= (byte)'O';

        // Swap the two 16-bit halves (pyzk: unpack('HH', k) then pack('HH', k[1], k[0])).
        (bytes[0], bytes[2]) = (bytes[2], bytes[0]);
        (bytes[1], bytes[3]) = (bytes[3], bytes[1]);

        var result = new byte[4];
        result[0] = (byte)(bytes[0] ^ ticks);
        result[1] = (byte)(bytes[1] ^ ticks);
        result[2] = ticks;
        result[3] = (byte)(bytes[3] ^ ticks);
        return result;
    }
}
