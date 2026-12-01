namespace ZkAttendance.Core.Device;

/// <summary>Command codes from pyzk's const.py - the reverse-engineered,
/// de facto reference implementation of this unofficial protocol (ZKTeco
/// has never published a spec). Values confirmed directly from pyzk's
/// source, not guessed.</summary>
public static class ZkCommand
{
    public const ushort ConnectRequest = 1000;
    public const ushort ExitRequest = 1001;
    public const ushort AuthRequest = 1102;

    public const ushort AckOk = 2000;
    public const ushort AckError = 2001;
    public const ushort AckData = 2002;
    public const ushort AckUnauthorized = 2005;

    public const ushort PrepareData = 1500;
    public const ushort Data = 1501;
    public const ushort FreeData = 1502;
    public const ushort ReadBuffer = 1504;

    public const ushort AttendanceLogRequest = 13;

    /// <summary>"Obtain machine's condition, like user recording number
    /// and so on" (pyzk's own comment). Sent with an empty payload before
    /// every attendance-log read - per pyzk's get_attendance(), which
    /// always calls read_sizes() first; real-device testing confirmed
    /// skipping this makes the device ack PREPARE_DATA with zero bytes
    /// instead of the actual log data, so this isn't just informational.</summary>
    public const ushort GetFreeSizes = 50;

    /// <summary>The 4-byte "magic" TCP wrapper prefix (bytes 50 50 82 7D)
    /// that precedes every packet - two little-endian ushorts.</summary>
    public const ushort TcpMagic1 = 0x5050;
    public const ushort TcpMagic2 = 32130; // 0x7D82

    public static bool IsAck(ushort command) => command == AckOk || command == AckData;

    /// <summary>Human-readable name for a response code, for diagnostics -
    /// "2000 (unknown)" if it's not one we recognize, rather than silently
    /// guessing.</summary>
    public static string Describe(ushort command) => command switch
    {
        ConnectRequest => "CONNECT",
        ExitRequest => "EXIT",
        AuthRequest => "AUTH",
        AckOk => "ACK_OK",
        AckError => "ACK_ERROR",
        AckData => "ACK_DATA",
        AckUnauthorized => "ACK_UNAUTH",
        PrepareData => "PREPARE_DATA",
        Data => "DATA",
        FreeData => "FREE_DATA",
        ReadBuffer => "READ_BUFFER",
        GetFreeSizes => "GET_FREE_SIZES",
        _ => "unknown",
    } + $" ({command})";
}
