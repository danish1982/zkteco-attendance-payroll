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

    /// <summary>pyzk's own comment: "(UNDOCUMENTED) initialize buffer for
    /// partial reads!" - genuinely a different command from PrepareData
    /// (1500), confirmed from pyzk's literal const.py. Real-device testing
    /// against Danish's TX628 found this out the hard way: sending 1500
    /// here (a reasonable-looking but wrong guess, since read_with_buffer
    /// and "prepare to transmit data" sound like the same thing) got back
    /// an ACK_OK with a completely empty payload instead of attendance
    /// data - the device silently no-ops instead of erroring on the wrong
    /// command. This is the command read_with_buffer actually sends to
    /// start a chunked/buffered download (e.g. the attendance log).</summary>
    public const ushort PrepareBuffer = 1503;
    public const ushort ReadBuffer = 1504;

    public const ushort AttendanceLogRequest = 13;

    /// <summary>pyzk's get_users() request command - "Read some
    /// fingerprint template or some kind of data entirely" (pyzk's own
    /// comment, despite the name - this is the enrolled-user list, not
    /// fingerprint templates, when paired with fct=FctUser).</summary>
    public const ushort UserTempRequest = 9;

    /// <summary>The "function type" pyzk passes as read_with_buffer's
    /// `fct` parameter when requesting the user list specifically.</summary>
    public const ushort FctUser = 5;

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
        PrepareBuffer => "PREPARE_BUFFER",
        ReadBuffer => "READ_BUFFER",
        GetFreeSizes => "GET_FREE_SIZES",
        UserTempRequest => "USERTEMP_RRQ",
        _ => "unknown",
    } + $" ({command})";
}
