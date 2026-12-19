using BC_RPS.Models;
using MySqlConnector;

namespace BC_RPS.Services;

public sealed class DatabaseService
{
    private const byte DefaultMachineId = 1;
    private readonly DatabaseSettings _settings;
    private readonly string _connectionString;

    public DatabaseService(DatabaseSettings settings)
    {
        _settings = settings;
        _connectionString = settings.BuildConnectionString();
    }

    public string EndpointSummary => $"{_settings.Server}:{_settings.Port} / {_settings.Database}";

    public async Task<(bool Success, string Message)> InitializeAsync(
        int defaultBaudRate = 115200,
        CancellationToken ct = default)
    {
        try
        {
            await using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync(ct).ConfigureAwait(false);
            await EnsureMachineStatusRowAsync(conn, defaultBaudRate, ct).ConfigureAwait(false);
            return (true, $"Connected to {_settings.Database} ({_settings.Server}:{_settings.Port})");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private static async Task EnsureMachineStatusRowAsync(
        MySqlConnection conn,
        int defaultBaudRate,
        CancellationToken ct)
    {
        const string seedStatusSql = """
            INSERT IGNORE INTO `machine_status`
                (`id`, `state`, `com_port`, `baud_rate`, `remote_control_enabled`, `last_command`, `last_sync_at`)
            VALUES
                (@id, 'DISCONNECTED', NULL, @baudRate, 1, NULL, NOW());
            """;

        await using var cmd = new MySqlCommand(seedStatusSql, conn);
        cmd.Parameters.AddWithValue("@id", DefaultMachineId);
        cmd.Parameters.AddWithValue("@baudRate", defaultBaudRate);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task UpdateMachineStatusAsync(
        string state,
        string? comPort,
        int baudRate,
        bool remoteControlEnabled = true,
        string? lastCommand = null,
        CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO `machine_status`
                (`id`, `state`, `com_port`, `baud_rate`, `remote_control_enabled`, `last_command`, `last_sync_at`)
            VALUES
                (@id, @state, @comPort, @baudRate, @remoteControlEnabled, @lastCommand, NOW())
            ON DUPLICATE KEY UPDATE
                `state` = VALUES(`state`),
                `com_port` = VALUES(`com_port`),
                `baud_rate` = VALUES(`baud_rate`),
                `remote_control_enabled` = VALUES(`remote_control_enabled`),
                `last_command` = COALESCE(VALUES(`last_command`), `last_command`),
                `last_sync_at` = NOW();
            """;

        await using var conn = new MySqlConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);
        await using var cmd = new MySqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@id", DefaultMachineId);
        cmd.Parameters.AddWithValue("@state", state);
        cmd.Parameters.AddWithValue("@comPort", (object?)comPort ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@baudRate", baudRate);
        cmd.Parameters.AddWithValue("@remoteControlEnabled", remoteControlEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@lastCommand", (object?)lastCommand ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task InsertLogAsync(SerialPacket packet, CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO `machine_logs`
                (`direction`, `event_type`, `severity`, `payload`, `message`, `is_acked`, `acked_at`, `created_at`)
            VALUES
                (@direction, @eventType, @severity, @payload, @message, @isAcked, @ackedAt, @createdAt);
            """;

        await using var conn = new MySqlConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);
        await using var cmd = new MySqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@direction", packet.Direction.ToString());
        cmd.Parameters.AddWithValue("@eventType", packet.EventType.ToString());
        cmd.Parameters.AddWithValue("@severity", packet.Severity.ToString());
        cmd.Parameters.AddWithValue("@payload", packet.RawLine);
        cmd.Parameters.AddWithValue("@message", packet.Message);
        cmd.Parameters.AddWithValue("@isAcked", 0);
        cmd.Parameters.AddWithValue("@ackedAt", DBNull.Value);
        cmd.Parameters.AddWithValue("@createdAt", packet.Timestamp);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task AcknowledgeUnackedErrorsAsync(CancellationToken ct = default)
    {
        const string sql = """
            UPDATE `machine_logs`
            SET `is_acked` = 1, `acked_at` = NOW()
            WHERE `event_type` = 'ERR' AND `is_acked` = 0;
            """;

        await using var conn = new MySqlConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);
        await using var cmd = new MySqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task<ParcelRecord?> FindParcelByBarcodeAsync(
        string barcodeData,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT `id`, `barcode_data`, `target_gate`, `region`, `created_at`
            FROM `parcels`
            WHERE `barcode_data` = @barcodeData
            ORDER BY `id` DESC
            LIMIT 1;
            """;

        await using var conn = new MySqlConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);
        await using var cmd = new MySqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@barcodeData", barcodeData);

        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        if (!await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            return null;
        }

        var id = Convert.ToInt64(reader["id"]);
        var barcode = reader["barcode_data"]?.ToString() ?? barcodeData;
        var rawGate = reader["target_gate"] == DBNull.Value ? null : reader["target_gate"];
        var gateText = rawGate?.ToString() ?? "-";
        var region = reader["region"] == DBNull.Value ? "-" : reader["region"].ToString() ?? "-";
        var createdAt = reader["created_at"] == DBNull.Value
            ? DateTime.Now
            : Convert.ToDateTime(reader["created_at"]);

        return new ParcelRecord(id, barcode, rawGate, gateText, region, createdAt);
    }

    public async Task InsertSortingLogAsync(
        long? parcelId,
        string barcodeData,
        object? gateAssigned,
        string status,
        DateTime createdAt,
        CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO `sorting_logs`
                (`parcel_id`, `barcode_data`, `gate_assigned`, `status`, `created_at`)
            VALUES
                (@parcelId, @barcodeData, @gateAssigned, @status, @createdAt);
            """;

        await using var conn = new MySqlConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);
        await using var cmd = new MySqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@parcelId", parcelId.HasValue ? parcelId.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("@barcodeData", barcodeData);
        cmd.Parameters.AddWithValue("@gateAssigned", gateAssigned ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@status", status);
        cmd.Parameters.AddWithValue("@createdAt", createdAt);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task<ScanSortingResult> ProcessScanAndRecordSortingAsync(
        string barcodeData,
        DateTime scannedAt,
        CancellationToken ct = default)
    {
        var parcel = await FindParcelByBarcodeAsync(barcodeData, ct).ConfigureAwait(false);
        var sortingStatus = parcel is not null ? "Sorted" : "Rejected";

        try
        {
            await InsertSortingLogAsync(
                parcelId: parcel?.Id,
                barcodeData: barcodeData,
                gateAssigned: parcel?.RawTargetGate,
                status: sortingStatus,
                createdAt: scannedAt,
                ct: ct).ConfigureAwait(false);

            return new ScanSortingResult(parcel is not null, parcel, sortingStatus, SortingLogSaved: true);
        }
        catch (Exception ex)
        {
            return new ScanSortingResult(parcel is not null, parcel, sortingStatus, SortingLogSaved: false, ex.Message);
        }
    }
}
