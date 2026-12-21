using System.Diagnostics;
using System.Text;
using System.Text.Json;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Models;
using Serilog;

namespace MeiPcAssistant.Infrastructure.Drivers;

/// <summary>
/// Поиск доступных обновлений драйверов через Windows Update Agent.
/// Используется фиксированный скрипт PowerShell 5.1 (без пользовательского ввода),
/// только чтение списка доступных обновлений; ничего не скачивается и не устанавливается.
/// </summary>
public sealed class WindowsUpdateDriverService : IDriverUpdateService
{
    private const string QueryScript = """
        $ErrorActionPreference = 'Stop'
        $ProgressPreference = 'SilentlyContinue'
        [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
        try {
            $session = New-Object -ComObject Microsoft.Update.Session
            $searcher = $session.CreateUpdateSearcher()
            $searcher.Online = $true
            $result = $searcher.Search("IsInstalled=0 and Type='Driver' and IsHidden=0")
            $updates = @()
            foreach ($u in $result.Updates) {
                $hw = ''
                try { $hw = [string]$u.DriverHardwareID } catch {}
                $ids = @()
                if ($hw) {
                    $ids = @($hw -split '[;,]' | ForEach-Object { $_.Trim() } | Where-Object { $_ })
                }
                $date = $null
                try {
                    if ($u.DriverVerDate) { $date = ([DateTime]$u.DriverVerDate).ToString('yyyy-MM-dd') }
                } catch {}
                $updates += [PSCustomObject]@{
                    title = [string]$u.Title
                    driverClass = [string]$u.DriverClass
                    manufacturer = [string]$u.DriverManufacturer
                    model = [string]$u.DriverModel
                    provider = [string]$u.DriverProvider
                    driverDate = $date
                    hardwareIds = @($ids)
                    sizeBytes = [int64]$u.MaxDownloadSize
                    updateId = [string]$u.Identity.UpdateID
                    isDownloaded = [bool]$u.IsDownloaded
                }
            }
            $out = [PSCustomObject]@{ succeeded = $true; error = $null; updates = @($updates) }
        } catch {
            $out = [PSCustomObject]@{ succeeded = $false; error = $_.Exception.Message; updates = @() }
        }
        $out | ConvertTo-Json -Depth 5 -Compress
        """;

    private readonly ILogger _logger;

    public WindowsUpdateDriverService(ILogger logger)
    {
        _logger = logger;
    }

    public async Task<DriverUpdateScanResult> CheckWindowsUpdateAsync(CancellationToken ct = default)
    {
        var result = new DriverUpdateScanResult();
        try
        {
            var output = await QueryDriverUpdatesAsync(ct).ConfigureAwait(false);
            result.Succeeded = output.Succeeded;
            result.Error = output.Error ?? "";
            result.Updates.AddRange(output.Updates);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            result.Succeeded = false;
            result.Error = ex.Message;
            _logger.Warning(ex, "Не удалось проверить обновления драйверов через Windows Update");
        }

        result.CheckedAt = DateTime.Now;
        return result;
    }

    private async Task<WuaOutput> QueryDriverUpdatesAsync(CancellationToken ct)
    {
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(QueryScript));
        var psi = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        psi.ArgumentList.Add("-NoProfile");
        psi.ArgumentList.Add("-NonInteractive");
        psi.ArgumentList.Add("-EncodedCommand");
        psi.ArgumentList.Add(encoded);

        using var process = new Process { StartInfo = psi };
        if (!process.Start())
            throw new InvalidOperationException("Не удалось запустить PowerShell для проверки Windows Update.");

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromMinutes(2));
        using var registration = timeoutCts.Token.Register(() =>
        {
            try
            {
                if (!process.HasExited) process.Kill(true);
            }
            catch
            {
                // Процесс уже завершился.
            }
        });

        try
        {
            await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException("Проверка Windows Update не завершилась за 2 минуты.");
        }

        var stdout = await stdoutTask.ConfigureAwait(false);
        var stderr = await stderrTask.ConfigureAwait(false);

        if (process.ExitCode != 0)
            throw new InvalidOperationException(
                $"PowerShell завершился с кодом {process.ExitCode}. {Truncate(stderr, 500)}");

        try
        {
            return ParseOutput(stdout);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"Не удалось разобрать ответ Windows Update: {ex.Message}. {Truncate(stdout, 500)}", ex);
        }
    }

    private static WuaOutput ParseOutput(string json)
    {
        var output = new WuaOutput();
        if (string.IsNullOrWhiteSpace(json))
            return output;

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            return output;

        if (root.TryGetProperty("succeeded", out var succeeded) && succeeded.ValueKind is JsonValueKind.True or JsonValueKind.False)
            output.Succeeded = succeeded.GetBoolean();
        if (root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.String)
            output.Error = error.GetString();

        if (!root.TryGetProperty("updates", out var updatesElement))
            return output;

        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        if (updatesElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var element in updatesElement.EnumerateArray())
            {
                var item = element.Deserialize<WuaUpdateDto>(options);
                if (item is not null) output.Updates.Add(ToModel(item));
            }
        }
        else if (updatesElement.ValueKind == JsonValueKind.Object)
        {
            // PowerShell 5.1 может сериализовать одноэлементный массив как объект.
            var item = updatesElement.Deserialize<WuaUpdateDto>(options);
            if (item is not null) output.Updates.Add(ToModel(item));
        }

        return output;
    }

    private static DriverUpdateInfo ToModel(WuaUpdateDto dto)
    {
        DateTime? date = null;
        if (!string.IsNullOrWhiteSpace(dto.DriverDate))
        {
            if (DateTime.TryParse(dto.DriverDate, out var parsedDate))
                date = parsedDate;
        }

        var info = new DriverUpdateInfo
        {
            Title = dto.Title?.Trim() ?? "",
            DriverClass = dto.DriverClass?.Trim() ?? "",
            Manufacturer = dto.Manufacturer?.Trim() ?? "",
            Model = dto.Model?.Trim() ?? "",
            Provider = dto.Provider?.Trim() ?? "",
            DriverDate = date,
            SizeBytes = dto.SizeBytes,
            UpdateId = dto.UpdateId?.Trim() ?? "",
            IsDownloaded = dto.IsDownloaded
        };

        if (dto.HardwareIds is not null)
        {
            info.HardwareIds.AddRange(dto.HardwareIds
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Select(id => id.Trim()));
        }

        return info;
    }

    private static string Truncate(string value, int max)
        => value.Length <= max ? value : value[..max];

    private sealed class WuaOutput
    {
        public bool Succeeded { get; set; }
        public string? Error { get; set; }
        public List<DriverUpdateInfo> Updates { get; } = new();
    }

    private sealed class WuaUpdateDto
    {
        public string? Title { get; set; }
        public string? DriverClass { get; set; }
        public string? Manufacturer { get; set; }
        public string? Model { get; set; }
        public string? Provider { get; set; }
        public string? DriverDate { get; set; }
        public List<string>? HardwareIds { get; set; }
        public long SizeBytes { get; set; }
        public string? UpdateId { get; set; }
        public bool IsDownloaded { get; set; }
    }
}
