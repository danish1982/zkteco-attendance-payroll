namespace ZkAttendance.Core.Device;

/// <summary>Byte-for-byte port of pyzk's `__decode_time`/`__encode_time`.
/// This is a mixed-radix packing (bases 60, 60, 24, 31, 12) the device uses
/// for the 4-byte timestamp field in attendance records - NOT a calendar
/// calculation, even though it uses a fixed 31-day month base. Encode/
/// decode are exact inverses of each other by construction.</summary>
public static class ZkTimeCodec
{
    public static DateTime Decode(uint value)
    {
        long t = value;
        var second = (int)(t % 60); t /= 60;
        var minute = (int)(t % 60); t /= 60;
        var hour = (int)(t % 24); t /= 24;
        var day = (int)(t % 31) + 1; t /= 31;
        var month = (int)(t % 12) + 1; t /= 12;
        var year = (int)(t + 2000);
        return new DateTime(year, month, day, hour, minute, second);
    }

    public static uint Encode(DateTime value)
    {
        var t = ((long)(value.Year % 100) * 12 * 31 + ((value.Month - 1) * 31) + value.Day - 1) * (24 * 60 * 60)
                + (value.Hour * 60 + value.Minute) * 60 + value.Second;
        return (uint)t;
    }
}
