using System.Buffers.Binary;
using System.Text;

namespace ZkAttendance.Core.Device;

/// <summary>One raw attendance record as read off the device, before it's
/// matched up to an Employee by DeviceEnrollId. DeviceUserId is whatever
/// identifier the device itself stores for that punch (a plain number for
/// the 8/16-byte formats, or the configured user-id string for the
/// 40-byte format) - the caller cross-references it against
/// Employee.DeviceEnrollId.</summary>
public sealed record RawAttendanceRecord(string DeviceUserId, DateTime Timestamp, byte Status, byte PunchType);

/// <summary>Real ZKTeco devices (per pyzk, the de facto reference
/// implementation) report attendance logs in one of three fixed-size
/// record formats. <see cref="ZkTecoClient"/> auto-detects which one from
/// the device's own reported record count (GET_FREE_SIZES) rather than
/// guessing - confirmed against Danish's real TX628, which turned out to
/// use FortyByte, not the SixteenByte default this started with.</summary>
public enum AttendanceRecordFormat
{
    EightByte = 8,
    SixteenByte = 16,
    FortyByte = 40,
}

public static class AttendanceRecordParser
{
    public static IReadOnlyList<RawAttendanceRecord> ParseAll(ReadOnlySpan<byte> data, AttendanceRecordFormat format)
    {
        var recordSize = (int)format;
        var records = new List<RawAttendanceRecord>();

        var offset = 0;
        while (offset + recordSize <= data.Length)
        {
            records.Add(ParseOne(data.Slice(offset, recordSize), format));
            offset += recordSize;
        }

        return records;
    }

    private static RawAttendanceRecord ParseOne(ReadOnlySpan<byte> record, AttendanceRecordFormat format) => format switch
    {
        AttendanceRecordFormat.EightByte => ParseEightByte(record),
        AttendanceRecordFormat.SixteenByte => ParseSixteenByte(record),
        AttendanceRecordFormat.FortyByte => ParseFortyByte(record),
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };

    /// <summary>pyzk struct format 'HB4sB': uid(u16), status(u8), raw
    /// timestamp(4 bytes), punch(u8) - no padding, confirmed 8 bytes total.</summary>
    private static RawAttendanceRecord ParseEightByte(ReadOnlySpan<byte> r)
    {
        var uid = BinaryPrimitives.ReadUInt16LittleEndian(r);
        var status = r[2];
        var timestamp = BinaryPrimitives.ReadUInt32LittleEndian(r[3..7]);
        var punch = r[7];
        return new RawAttendanceRecord(uid.ToString(), ZkTimeCodec.Decode(timestamp), status, punch);
    }

    /// <summary>pyzk struct format '&lt;I4sBB2sI': user_id(u32), raw
    /// timestamp(4 bytes), status(u8), punch(u8), reserved(2, unused),
    /// workcode(u32, unused) - 16 bytes total.</summary>
    private static RawAttendanceRecord ParseSixteenByte(ReadOnlySpan<byte> r)
    {
        var userId = BinaryPrimitives.ReadUInt32LittleEndian(r[..4]);
        var timestamp = BinaryPrimitives.ReadUInt32LittleEndian(r[4..8]);
        var status = r[8];
        var punch = r[9];
        return new RawAttendanceRecord(userId.ToString(), ZkTimeCodec.Decode(timestamp), status, punch);
    }

    /// <summary>pyzk struct format '&lt;H24sB4sB8s': uid(u16), raw
    /// user_id(24 bytes, NUL-terminated ASCII), status(u8), raw
    /// timestamp(4 bytes), punch(u8), space(8, unused) - 40 bytes total.
    /// pyzk itself always prefers the 24-byte user_id string when
    /// present, but real-device testing against Danish's TX628 (whose
    /// employees are enrolled with plain numeric ids, e.g. "101") found
    /// that string entirely empty on every record - the device only
    /// populates the 2-byte numeric uid field. Falls back to that when
    /// the string is blank, rather than returning an empty id that can
    /// never match an employee.</summary>
    private static RawAttendanceRecord ParseFortyByte(ReadOnlySpan<byte> r)
    {
        var uid = BinaryPrimitives.ReadUInt16LittleEndian(r[..2]);
        var userIdBytes = r[2..26];
        var nulIndex = userIdBytes.IndexOf((byte)0);
        var userId = Encoding.ASCII.GetString(nulIndex >= 0 ? userIdBytes[..nulIndex] : userIdBytes);
        if (string.IsNullOrEmpty(userId))
        {
            userId = uid.ToString();
        }
        var status = r[26];
        var timestamp = BinaryPrimitives.ReadUInt32LittleEndian(r[27..31]);
        var punch = r[31];
        return new RawAttendanceRecord(userId, ZkTimeCodec.Decode(timestamp), status, punch);
    }
}
