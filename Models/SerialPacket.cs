namespace BC_RPS.Models;

public enum PacketDirection
{
    TX,
    RX,
    SYS
}

public enum EventType
{
    CMD,
    SCAN,
    LOG,
    ERR
}

public enum LogSeverity
{
    INFO,
    WARNING,
    CRITICAL
}

public sealed record SerialPacket(
    DateTime Timestamp,
    PacketDirection Direction,
    EventType EventType,
    LogSeverity Severity,
    string Payload,
    string Message,
    string RawLine)
{
    public static SerialPacket ParseIncoming(string rawLine)
    {
        var trimmed = rawLine.Trim();
        var now = DateTime.Now;

        if (trimmed.StartsWith("SCAN:", StringComparison.OrdinalIgnoreCase))
        {
            var barcode = trimmed[5..].Trim();
            return new SerialPacket(
                now,
                PacketDirection.RX,
                EventType.SCAN,
                LogSeverity.INFO,
                barcode,
                $"Scanned barcode: {barcode}",
                trimmed);
        }

        if (trimmed.StartsWith("LOG:", StringComparison.OrdinalIgnoreCase))
        {
            var msg = trimmed[4..].Trim();
            return new SerialPacket(
                now,
                PacketDirection.RX,
                EventType.LOG,
                LogSeverity.INFO,
                trimmed,
                msg,
                trimmed);
        }

        if (trimmed.StartsWith("ERR:", StringComparison.OrdinalIgnoreCase))
        {
            var msg = trimmed[4..].Trim();
            return new SerialPacket(
                now,
                PacketDirection.RX,
                EventType.ERR,
                LogSeverity.CRITICAL,
                trimmed,
                msg,
                trimmed);
        }

        return new SerialPacket(
            now,
            PacketDirection.RX,
            EventType.LOG,
            LogSeverity.INFO,
            trimmed,
            trimmed,
            trimmed);
    }

    public static SerialPacket CreateOutgoingCommand(string commandLine)
    {
        var trimmed = commandLine.Trim();
        var severity = trimmed.Equals("CMD:ESTOP", StringComparison.OrdinalIgnoreCase)
            ? LogSeverity.CRITICAL
            : trimmed.Equals("CMD:STOP", StringComparison.OrdinalIgnoreCase)
                ? LogSeverity.WARNING
                : LogSeverity.INFO;

        return new SerialPacket(
            DateTime.Now,
            PacketDirection.TX,
            EventType.CMD,
            severity,
            trimmed,
            $"Sent command {trimmed}",
            trimmed);
    }

    public static SerialPacket CreateSystemEvent(
        EventType eventType,
        LogSeverity severity,
        string message,
        string? payload = null)
    {
        return new SerialPacket(
            DateTime.Now,
            PacketDirection.SYS,
            eventType,
            severity,
            payload ?? message,
            message,
            message);
    }
}

public sealed record ParcelRecord(
    long Id,
    string BarcodeData,
    object? RawTargetGate,
    string TargetGateText,
    string Region,
    DateTime CreatedAt);

public sealed record ScanSortingResult(
    bool ParcelFound,
    ParcelRecord? Parcel,
    string SortingStatus,
    bool SortingLogSaved,
    string? SortingLogError = null);
