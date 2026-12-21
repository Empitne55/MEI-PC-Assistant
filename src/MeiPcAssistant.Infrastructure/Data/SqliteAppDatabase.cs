using MeiPcAssistant.Core;
using System.Globalization;
using Microsoft.Data.Sqlite;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Infrastructure.Data;

/// <summary>Локальная SQLite-база: история сканирований и журнал изменений.</summary>
public sealed class SqliteAppDatabase : IAppDatabase
{
    private const string ChangeColumns =
        "Id, ChangeKey, Description, TargetKind, TargetKey, ValueName, ValueKind, OriginalValue, NewValue, GroupId, RequiresElevation, AppliedAt, Reverted, RevertedAt";

    private readonly string _connectionString;

    public SqliteAppDatabase(string? dataDir = null)
    {
        var dir = dataDir ?? AppPaths.DataDirectory;
        Directory.CreateDirectory(dir);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(dir, "mei.db")
        }.ToString();
    }

    public void Initialize()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS history (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                ScannedAt TEXT NOT NULL,
                FindingsCount INTEGER NOT NULL,
                CriticalCount INTEGER NOT NULL,
                ImportantCount INTEGER NOT NULL,
                HardwareSummary TEXT NOT NULL,
                WindowsSummary TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS applied_changes (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                ChangeKey TEXT NOT NULL,
                Description TEXT NOT NULL,
                TargetKind TEXT NOT NULL,
                TargetKey TEXT NOT NULL,
                ValueName TEXT NOT NULL,
                ValueKind TEXT NOT NULL,
                OriginalValue TEXT NULL,
                NewValue TEXT NULL,
                GroupId TEXT NULL,
                RequiresElevation INTEGER NOT NULL,
                AppliedAt TEXT NOT NULL,
                Reverted INTEGER NOT NULL DEFAULT 0,
                RevertedAt TEXT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_changes_key ON applied_changes(ChangeKey, AppliedAt);
            CREATE INDEX IF NOT EXISTS idx_history_time ON history(ScannedAt);
            CREATE TABLE IF NOT EXISTS driver_operations (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Timestamp TEXT NOT NULL,
                DeviceName TEXT NOT NULL,
                DeviceInstanceId TEXT NOT NULL,
                Manufacturer TEXT NOT NULL,
                OldVersion TEXT NOT NULL,
                NewVersion TEXT NOT NULL,
                SourceId TEXT NOT NULL,
                PackageTitle TEXT NOT NULL,
                SourceUrl TEXT NOT NULL,
                PackageSha256 TEXT NOT NULL,
                SignatureStatus TEXT NOT NULL,
                SignerPublisher TEXT NOT NULL,
                CompatibilityResult TEXT NOT NULL,
                DownloadResult TEXT NOT NULL,
                InstallResult TEXT NOT NULL,
                ExitCode INTEGER NOT NULL DEFAULT 0,
                RebootRequired INTEGER NOT NULL DEFAULT 0,
                Error TEXT NOT NULL DEFAULT '',
                ReportPath TEXT NOT NULL DEFAULT ''
            );
            CREATE INDEX IF NOT EXISTS idx_driver_operations_time ON driver_operations(Timestamp);
            """;
        cmd.ExecuteNonQuery();
    }

    public async Task<long> AddHistoryAsync(ScanResult result, CancellationToken ct = default)
    {
        await using var conn = Open();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO history (ScannedAt, FindingsCount, CriticalCount, ImportantCount, HardwareSummary, WindowsSummary)
            VALUES ($t, $f, $c, $i, $h, $w);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$t", result.ScannedAt.ToString("o"));
        cmd.Parameters.AddWithValue("$f", result.Findings.Count);
        cmd.Parameters.AddWithValue("$c", result.Findings.Count(x => x.Severity == Severity.Critical));
        cmd.Parameters.AddWithValue("$i", result.Findings.Count(x => x.Severity == Severity.Important));
        cmd.Parameters.AddWithValue("$h", BuildHardwareSummary(result));
        cmd.Parameters.AddWithValue("$w", BuildWindowsSummary(result));
        var id = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
        return Convert.ToInt64(id);
    }

    public async Task<List<HistoryRecord>> GetHistoryAsync(int limit = 100, CancellationToken ct = default)
    {
        limit = Math.Clamp(limit, 1, 10000);
        var list = new List<HistoryRecord>();
        await using var conn = Open();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, ScannedAt, FindingsCount, CriticalCount, ImportantCount, HardwareSummary, WindowsSummary FROM history ORDER BY Id DESC LIMIT $n;";
        cmd.Parameters.AddWithValue("$n", limit);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new HistoryRecord
            {
                Id = reader.GetInt64(0),
                ScannedAt = ParseStoredDate(reader.GetString(1)),
                FindingsCount = reader.GetInt32(2),
                CriticalCount = reader.GetInt32(3),
                ImportantCount = reader.GetInt32(4),
                HardwareSummary = reader.GetString(5),
                WindowsSummary = reader.GetString(6)
            });
        }
        return list;
    }

    public async Task<long> AddAppliedChangeAsync(AppliedChange change, CancellationToken ct = default)
    {
        await using var conn = Open();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO applied_changes
            (ChangeKey, Description, TargetKind, TargetKey, ValueName, ValueKind, OriginalValue, NewValue, GroupId, RequiresElevation, AppliedAt, Reverted)
            VALUES ($ck, $d, $tk, $t, $vn, $vk, $ov, $nv, $g, $re, $at, 0);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$ck", change.ChangeKey);
        cmd.Parameters.AddWithValue("$d", change.Description);
        cmd.Parameters.AddWithValue("$tk", change.TargetKind);
        cmd.Parameters.AddWithValue("$t", change.TargetKey);
        cmd.Parameters.AddWithValue("$vn", change.ValueName);
        cmd.Parameters.AddWithValue("$vk", change.ValueKind);
        cmd.Parameters.AddWithValue("$ov", (object?)change.OriginalValue ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$nv", (object?)change.NewValue ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$g", (object?)change.GroupId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$re", change.RequiresElevation ? 1 : 0);
        cmd.Parameters.AddWithValue("$at", change.AppliedAt.ToString("o"));
        var id = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
        return Convert.ToInt64(id);
    }

    public async Task MarkAppliedChangeRevertedAsync(long id, CancellationToken ct = default)
    {
        await using var conn = Open();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE applied_changes SET Reverted = 1, RevertedAt = $rt WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$rt", DateTime.Now.ToString("o"));
        cmd.Parameters.AddWithValue("$id", id);
        var affected = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        if (affected == 0)
            throw new InvalidOperationException(
                LocalizationManager.Instance.Format("Backup_ChangeNotFound", id));
    }

    public async Task<List<AppliedChange>> GetAppliedChangesAsync(CancellationToken ct = default)
    {
        var list = new List<AppliedChange>();
        await using var conn = Open();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT " + ChangeColumns + " FROM applied_changes ORDER BY Id DESC;";
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
            list.Add(ReadChange(reader));
        return list;
    }

    public async Task<AppliedChange?> GetLatestAppliedChangeAsync(string changeKey, CancellationToken ct = default)
    {
        await using var conn = Open();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT " + ChangeColumns + " FROM applied_changes WHERE ChangeKey = $ck ORDER BY Id DESC LIMIT 1;";
        cmd.Parameters.AddWithValue("$ck", changeKey);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        return await reader.ReadAsync(ct).ConfigureAwait(false) ? ReadChange(reader) : null;
    }

    public async Task<long> AddDriverOperationAsync(DriverOperationRecord record, CancellationToken ct = default)
    {
        await using var conn = Open();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO driver_operations
            (Timestamp, DeviceName, DeviceInstanceId, Manufacturer, OldVersion, NewVersion, SourceId,
             PackageTitle, SourceUrl, PackageSha256, SignatureStatus, SignerPublisher, CompatibilityResult,
             DownloadResult, InstallResult, ExitCode, RebootRequired, Error, ReportPath)
            VALUES ($ts, $dn, $di, $m, $ov, $nv, $sid, $pt, $su, $sha, $sig, $sp, $cr, $dr, $ir, $ec, $rr, $err, $rp);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$ts", record.Timestamp.ToString("o"));
        cmd.Parameters.AddWithValue("$dn", record.DeviceName);
        cmd.Parameters.AddWithValue("$di", record.DeviceInstanceId);
        cmd.Parameters.AddWithValue("$m", record.Manufacturer);
        cmd.Parameters.AddWithValue("$ov", record.OldVersion);
        cmd.Parameters.AddWithValue("$nv", record.NewVersion);
        cmd.Parameters.AddWithValue("$sid", record.SourceId);
        cmd.Parameters.AddWithValue("$pt", record.PackageTitle);
        cmd.Parameters.AddWithValue("$su", record.SourceUrl);
        cmd.Parameters.AddWithValue("$sha", record.PackageSha256);
        cmd.Parameters.AddWithValue("$sig", record.SignatureStatus);
        cmd.Parameters.AddWithValue("$sp", record.SignerPublisher);
        cmd.Parameters.AddWithValue("$cr", record.CompatibilityResult);
        cmd.Parameters.AddWithValue("$dr", record.DownloadResult);
        cmd.Parameters.AddWithValue("$ir", record.InstallResult);
        cmd.Parameters.AddWithValue("$ec", record.ExitCode);
        cmd.Parameters.AddWithValue("$rr", record.RebootRequired ? 1 : 0);
        cmd.Parameters.AddWithValue("$err", record.Error);
        cmd.Parameters.AddWithValue("$rp", record.ReportPath);
        var id = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
        return Convert.ToInt64(id);
    }

    public async Task<List<DriverOperationRecord>> GetDriverOperationsAsync(int limit = 200, CancellationToken ct = default)
    {
        limit = Math.Clamp(limit, 1, 10000);
        var list = new List<DriverOperationRecord>();
        await using var conn = Open();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, Timestamp, DeviceName, DeviceInstanceId, Manufacturer, OldVersion, NewVersion, SourceId,
                   PackageTitle, SourceUrl, PackageSha256, SignatureStatus, SignerPublisher, CompatibilityResult,
                   DownloadResult, InstallResult, ExitCode, RebootRequired, Error, ReportPath
            FROM driver_operations ORDER BY Id DESC LIMIT $n;
            """;
        cmd.Parameters.AddWithValue("$n", limit);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new DriverOperationRecord
            {
                Id = reader.GetInt64(0),
                Timestamp = DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                DeviceName = reader.GetString(2),
                DeviceInstanceId = reader.GetString(3),
                Manufacturer = reader.GetString(4),
                OldVersion = reader.GetString(5),
                NewVersion = reader.GetString(6),
                SourceId = reader.GetString(7),
                PackageTitle = reader.GetString(8),
                SourceUrl = reader.GetString(9),
                PackageSha256 = reader.GetString(10),
                SignatureStatus = reader.GetString(11),
                SignerPublisher = reader.GetString(12),
                CompatibilityResult = reader.GetString(13),
                DownloadResult = reader.GetString(14),
                InstallResult = reader.GetString(15),
                ExitCode = reader.GetInt32(16),
                RebootRequired = reader.GetInt32(17) != 0,
                Error = reader.GetString(18),
                ReportPath = reader.GetString(19)
            });
        }
        return list;
    }

    public void Dispose()
    {
        // Соединения открываются по требованию и закрываются через using; держать их не нужно.
    }

    private static AppliedChange ReadChange(SqliteDataReader reader) => new()
    {
        Id = reader.GetInt64(0),
        ChangeKey = reader.GetString(1),
        Description = reader.GetString(2),
        TargetKind = reader.GetString(3),
        TargetKey = reader.GetString(4),
        ValueName = reader.GetString(5),
        ValueKind = reader.GetString(6),
        OriginalValue = reader.IsDBNull(7) ? null : reader.GetString(7),
        NewValue = reader.IsDBNull(8) ? null : reader.GetString(8),
        GroupId = reader.IsDBNull(9) ? null : reader.GetString(9),
        RequiresElevation = reader.GetInt32(10) != 0,
        AppliedAt = ParseStoredDate(reader.GetString(11)),
        Reverted = reader.GetInt32(12) != 0,
        RevertedAt = reader.IsDBNull(13) ? null : DateTime.Parse(
            reader.GetString(13), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
    };

    private static DateTime ParseStoredDate(string value)
        => DateTime.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    private SqliteConnection Open()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        return conn;
    }

    private static string BuildHardwareSummary(ScanResult r)
    {
        var cpu = r.Hardware.Cpu?.Name ?? "?";
        var gpu = r.Hardware.PrimaryGpu?.Name ?? "?";
        var ram = r.Hardware.Memory?.TotalBytes is > 0
            ? (r.Hardware.Memory.TotalBytes / 1073741824.0).ToString("F1") + " " +
              LocalizationManager.Instance.Get("Unit_GB")
            : "?";
        return $"CPU: {cpu}; GPU: {gpu}; RAM: {ram}";
    }

    private static string BuildWindowsSummary(ScanResult r)
        => $"{r.Windows.Caption} {r.Windows.Version} build {r.Windows.BuildNumber}";
}
