namespace ZkAttendance.Core.Device;

/// <summary>Thrown when the device's response doesn't make sense at the
/// protocol level (wrong magic bytes, an error ack, connection dropped
/// mid-read, etc.) - distinct from a plain socket/IO exception so callers
/// can tell "network problem" apart from "device said no".</summary>
public sealed class ZkProtocolException(string message) : Exception(message);
