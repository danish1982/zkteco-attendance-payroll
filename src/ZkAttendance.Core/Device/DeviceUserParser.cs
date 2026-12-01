using System.Buffers.Binary;
using System.Text;

namespace ZkAttendance.Core.Device;

/// <summary>Real ZKTeco devices (per pyzk's get_users()) report enrolled
/// users in one of three fixed-size record formats - mirrors
/// AttendanceRecordParser's own shape and reasoning. ZkTecoClient auto-
/// detects which one from the device's own reported user count, the same
/// way it already does for attendance records.</summary>
public enum UserRecordFormat
{
    TwentyEightByte = 28,
    SeventyTwoByte = 72,
    OneHundredTwentyByte = 120,
}

public static class DeviceUserParser
{
    public static IReadOnlyList<DeviceUser> ParseAll(ReadOnlySpan<byte> data, UserRecordFormat format)
    {
        var recordSize = (int)format;
        var users = new List<DeviceUser>();

        var offset = 0;
        while (offset + recordSize <= data.Length)
        {
            users.Add(ParseOne(data.Slice(offset, recordSize), format));
            offset += recordSize;
        }

        return users;
    }

    private static DeviceUser ParseOne(ReadOnlySpan<byte> r, UserRecordFormat format) => format switch
    {
        UserRecordFormat.TwentyEightByte => ParseTwentyEightByte(r),
        UserRecordFormat.SeventyTwoByte => ParseSeventyTwoByte(r),
        UserRecordFormat.OneHundredTwentyByte => ParseOneHundredTwentyByte(r),
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };

    /// <summary>pyzk struct format '&lt;HB5s8sIxBhI': uid(u16), privilege(u8),
    /// password(5s, unused), name(8s), card(u32, unused), pad(x),
    /// group_id(u8, unused), timezone(i16, unused), user_id(u32 - numeric
    /// in this format, unlike the other two) - 28 bytes total.</summary>
    private static DeviceUser ParseTwentyEightByte(ReadOnlySpan<byte> r)
    {
        var uid = BinaryPrimitives.ReadUInt16LittleEndian(r[..2]);
        var name = TrimAsciiAtNul(r[8..16]);
        var userId = BinaryPrimitives.ReadUInt32LittleEndian(r[24..28]).ToString();
        return new DeviceUser(uid, userId, name);
    }

    /// <summary>pyzk struct format '&lt;HB8s24sIx7sx24s': uid(u16),
    /// privilege(u8), password(8s, unused), name(24s), card(u32, unused),
    /// pad(x), group_id(7s, unused), pad(x), user_id(24s string) - 72
    /// bytes total. This is the default/most common format.</summary>
    private static DeviceUser ParseSeventyTwoByte(ReadOnlySpan<byte> r)
    {
        var uid = BinaryPrimitives.ReadUInt16LittleEndian(r[..2]);
        var name = TrimAsciiAtNul(r[11..35]);
        var userId = TrimAsciiAtNul(r[48..72]);
        return new DeviceUser(uid, string.IsNullOrEmpty(userId) ? null : userId, name);
    }

    /// <summary>NGTeco devices' extended 120-byte record (pyzk issue
    /// #240) - stores first/last name separately instead of one 24-byte
    /// name field; offsets per pyzk's literal slicing, not a single
    /// struct format string.</summary>
    private static DeviceUser ParseOneHundredTwentyByte(ReadOnlySpan<byte> r)
    {
        var uid = BinaryPrimitives.ReadUInt16LittleEndian(r[..2]);
        var firstName = TrimAsciiAtNul(r[35..59]);
        var lastName = TrimAsciiAtNul(r[59..83]);
        var userId = TrimAsciiAtNul(r[96..120]);
        var name = $"{firstName} {lastName}".Trim();
        return new DeviceUser(uid, string.IsNullOrEmpty(userId) ? null : userId, name);
    }

    private static string TrimAsciiAtNul(ReadOnlySpan<byte> bytes)
    {
        var nulIndex = bytes.IndexOf((byte)0);
        return Encoding.ASCII.GetString(nulIndex >= 0 ? bytes[..nulIndex] : bytes);
    }
}
