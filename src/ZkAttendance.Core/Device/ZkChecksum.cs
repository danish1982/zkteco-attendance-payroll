namespace ZkAttendance.Core.Device;

/// <summary>Byte-for-byte port of pyzk's `__create_checksum` (the de facto
/// reference implementation of the reverse-engineered ZKTeco protocol - no
/// official spec exists). Deliberately NOT simplified to a closed-form
/// expression even though one exists for this fold - the literal
/// subtract-65535 loop is kept exactly as pyzk has it, since real devices
/// were only ever tested against that exact behavior and this is the one
/// place where "looks equivalent" isn't good enough without a real device
/// to verify against.</summary>
public static class ZkChecksum
{
    private const int UShortMax = 65535;

    public static ushort Compute(ReadOnlySpan<byte> packet)
    {
        var length = packet.Length;
        var offset = 0;
        var checksum = 0;

        while (length > 1)
        {
            checksum += packet[offset] | (packet[offset + 1] << 8);
            offset += 2;
            if (checksum > UShortMax)
            {
                checksum -= UShortMax;
            }
            length -= 2;
        }

        if (length == 1)
        {
            checksum += packet[offset];
        }

        while (checksum > UShortMax)
        {
            checksum -= UShortMax;
        }

        checksum = ~checksum;
        while (checksum < 0)
        {
            checksum += UShortMax;
        }

        return (ushort)checksum;
    }
}
