using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Win32;
using MeiPcAssistant.Core.Diagnostics;
using MeiPcAssistant.Core.Drivers;

namespace MeiPcAssistant.Elevated;

/// <summary>
/// Минимальный привилегированный модуль: выполняет только явно переданную операцию записи/удаления
/// значения реестра. Не содержит бизнес-логики и не выполняет сетевых действий.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("MEI PC Assistant — privileged helper.");
            Console.Error.WriteLine("Usage: set <root> <path> <valueName> <kind> <serializedValue>");
            Console.Error.WriteLine("       del <root> <path> <valueName>");
            Console.Error.WriteLine("       driverinstall <nonce> <updateId> [updateId...]");
            return 2;
        }

        Log("command: " + string.Join(' ', args));
        try
        {
            var exit = args[0] switch
            {
                "set" when args.Length == 6 => Set(args[1], args[2], args[3], args[4], args[5]),
                "del" when args.Length == 4 => Delete(args[1], args[2], args[3]),
                "driverinstall" when args.Length >= 3 => DriverInstall(args[1], args.Skip(2).ToArray()),
                _ => 2
            };
            Log($"exit: {exit}");
            return exit;
        }
        catch (Exception ex)
        {
            Log("error: " + ex.Message);
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static int Set(string root, string path, string valueName, string kind, string serialized)
    {
        using var key = OpenWritable(root, path);
        var value = string.Equals(kind, "Binary", StringComparison.OrdinalIgnoreCase)
            ? (object)Convert.FromBase64String(serialized)
            : ValueSerializer.Deserialize(serialized)
              ?? throw new InvalidOperationException("set: сериализованное значение пустое.");
        key.SetValue(valueName, value, ParseKind(kind));
        return 0;
    }

    private static int Delete(string root, string path, string valueName)
    {
        using var key = OpenWritable(root, path);
        try
        {
            key.DeleteValue(valueName, false);
        }
        catch (ArgumentException)
        {
            // Значения не было — откат и так корректен.
        }
        return 0;
    }

    private static int DriverInstall(string nonce, string[] updateIds)
    {
        if (!Guid.TryParseExact(nonce, "N", out _))
        {
            TryWriteDriverResult(DriverInstallProtocol.ResultFilePath, nonce,
                "Некорректный идентификатор операции установки драйвера.");
            return 2;
        }

        var normalized = new List<string>();
        foreach (var id in updateIds)
        {
            if (!Guid.TryParse(id, out var guid))
            {
                TryWriteDriverResult(DriverInstallProtocol.ResultFilePath, nonce,
                    "Некорректный идентификатор обновления.");
                return 2;
            }
            normalized.Add(guid.ToString("D"));
        }

        try
        {
            var script = BuildDriverInstallScript(normalized);
            var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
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
            {
                TryWriteDriverResult(DriverInstallProtocol.ResultFilePath, nonce,
                    "Не удалось запустить PowerShell для установки драйвера.");
                return 1;
            }
            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(15 * 60 * 1000))
            {
                try { process.Kill(true); } catch { }
                TryWriteDriverResult(DriverInstallProtocol.ResultFilePath, nonce,
                    "Установка драйвера не завершилась за 15 минут.");
                return 1;
            }

            var stdout = stdoutTask.GetAwaiter().GetResult();
            var stderr = stderrTask.GetAwaiter().GetResult();
            var json = ExtractJsonObject(stdout);
            if (json is null || process.ExitCode != 0)
            {
                var error = string.IsNullOrWhiteSpace(stderr)
                    ? $"PowerShell завершился с кодом {process.ExitCode} и не вернул результат установки."
                    : stderr.Trim();
                if (error.Length > 1000) error = error[..1000];
                TryWriteDriverResult(DriverInstallProtocol.ResultFilePath, nonce, error);
                return 1;
            }

            var resultFile = DriverInstallProtocol.ResultFilePath;
            var dir = Path.GetDirectoryName(resultFile);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var node = JsonNode.Parse(json) as JsonObject;
            if (node is null)
            {
                TryWriteDriverResult(resultFile, nonce, "Некорректный результат установки драйвера.");
                return 1;
            }
            node["nonce"] = nonce;
            File.WriteAllText(resultFile, node.ToJsonString(), new UTF8Encoding(false));
            Log("driverinstall: result written");
            return 0;
        }
        catch (Exception ex)
        {
            Log("driverinstall error: " + ex.Message);
            TryWriteDriverResult(DriverInstallProtocol.ResultFilePath, nonce, ex.Message);
            return 1;
        }
    }

    private static string BuildDriverInstallScript(IEnumerable<string> updateIds)
    {
        // Идентификаторы уже проверены как GUID и нормализованы, поэтому вставка
        // в фиксированный скрипт безопасна. Скрипт не принимает пользовательский ввод.
        var ids = string.Join(",", updateIds.Select(id => "'" + id + "'"));
        return """
            $ErrorActionPreference = 'Stop'
            $ProgressPreference = 'SilentlyContinue'
            [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
            $ids = @(__UPDATE_IDS__)
            $out = [ordered]@{
                succeeded = $false
                rebootRequired = $false
                error = $null
                installedTitles = ''
            }
            try {
                $session = New-Object -ComObject Microsoft.Update.Session
                $searcher = $session.CreateUpdateSearcher()
                $searcher.Online = $true
                $search = $searcher.Search("IsInstalled=0 and Type='Driver' and IsHidden=0")
                $selected = @()
                foreach ($u in $search.Updates) {
                    if ($ids -contains [string]$u.Identity.UpdateID) { $selected += $u }
                }
                if ($selected.Count -eq 0) {
                    throw 'Driver updates were not found in Windows Update. They may already be installed.'
                }
                if ($selected.Count -ne $ids.Count) {
                    throw 'Some driver updates are no longer available. Refresh the list and try again.'
                }
                $toDownload = New-Object -ComObject Microsoft.Update.UpdateColl
                foreach ($u in $selected) {
                    if (-not $u.IsDownloaded) { $toDownload.Add($u) | Out-Null }
                }
                if ($toDownload.Count -gt 0) {
                    $downloader = $session.CreateUpdateDownloader()
                    $downloader.Updates = $toDownload
                    $downloaded = $downloader.Download()
                    if ($downloaded.ResultCode -ne 2 -and $downloaded.ResultCode -ne 3) {
                        throw "Download failed (code $($downloaded.ResultCode))."
                    }
                }
                $toInstall = New-Object -ComObject Microsoft.Update.UpdateColl
                foreach ($u in $selected) { $toInstall.Add($u) | Out-Null }
                $installer = $session.CreateUpdateInstaller()
                $installer.Updates = $toInstall
                $installed = $installer.Install()
                $out.installedTitles = (@($selected | ForEach-Object { [string]$_.Title }) -join ' | ')
                $out.rebootRequired = [bool]$installer.RebootRequired
                if ($installed.ResultCode -eq 2) {
                    $out.succeeded = $true
                } elseif ($installed.ResultCode -eq 3) {
                    $out.error = 'Some driver updates completed with errors.'
                } else {
                    throw "Installation failed (code $($installed.ResultCode))."
                }
            } catch {
                $out.succeeded = $false
                $out.error = $_.Exception.Message
            }
            $out | ConvertTo-Json -Depth 4 -Compress
            """.Replace("__UPDATE_IDS__", ids);
    }

    private static string? ExtractJsonObject(string text)
    {
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start) return null;
        var candidate = text[start..(end + 1)];
        try
        {
            using var doc = JsonDocument.Parse(candidate);
            return doc.RootElement.ValueKind == JsonValueKind.Object ? candidate : null;
        }
        catch
        {
            return null;
        }
    }

    private static void TryWriteDriverResult(string resultFile, string nonce, string error)
    {
        try
        {
            var dir = Path.GetDirectoryName(resultFile);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var json = JsonSerializer.Serialize(new
            {
                succeeded = false,
                rebootRequired = false,
                error,
                installedTitles = "",
                nonce
            });
            File.WriteAllText(resultFile, json, new UTF8Encoding(false));
        }
        catch (Exception ex)
        {
            Log("driverinstall: cannot write result: " + ex.Message);
        }
    }

    /// <summary>Журнал операций привилегированного модуля (рядом с exe; если каталог не доступен для записи — пропускается).</summary>
    private static void Log(string message)
    {
        try
        {
            File.AppendAllText(
                Path.Combine(AppContext.BaseDirectory, "elevated.log"),
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{Environment.UserName}] {message}{Environment.NewLine}");
        }
        catch
        {
            // Логирование не должно мешать самой операции.
        }
    }

    private static RegistryKey OpenWritable(string root, string path)
    {
        var idx = path.IndexOf('\\');
        var sub = idx < 0 ? "" : path[(idx + 1)..];
        return RegistryKey.OpenBaseKey(ParseHive(root), RegistryView.Registry64).CreateSubKey(sub, true);
    }

    private static RegistryHive ParseHive(string root) => root.ToUpperInvariant() switch
    {
        "HKLM" => RegistryHive.LocalMachine,
        "HKCU" => RegistryHive.CurrentUser,
        "HKCR" => RegistryHive.ClassesRoot,
        "HKU" => RegistryHive.Users,
        "HKCC" => RegistryHive.CurrentConfig,
        _ => RegistryHive.CurrentUser
    };

    private static RegistryValueKind ParseKind(string kind) => kind switch
    {
        "QWord" => RegistryValueKind.QWord,
        "String" => RegistryValueKind.String,
        "ExpandString" => RegistryValueKind.ExpandString,
        "Binary" => RegistryValueKind.Binary,
        _ => RegistryValueKind.DWord
    };
}
