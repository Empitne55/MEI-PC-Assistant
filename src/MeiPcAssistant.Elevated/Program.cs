using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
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
            Console.Error.WriteLine("       installpackage <nonce> <exe|msi|zip|inf> <path> <hardwareIdsCsv> <expectedPublisher>");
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
                "installpackage" when args.Length == 6 => PackageInstall(args[1], args[2], args[3], args[4], args[5]),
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

    private static int PackageInstall(string nonce, string kind, string filePath, string hardwareIdsCsv, string expectedPublisher)
    {
        var outcome = new PackageOutcome();
        if (!Guid.TryParseExact(nonce, "N", out _))
        {
            Console.Error.WriteLine("Некорректный nonce установки пакета.");
            return 2;
        }
        try
        {
            var normalizedKind = kind.ToLowerInvariant();
            if (normalizedKind is not ("exe" or "msi" or "zip" or "inf"))
            {
                outcome.Error = "Неподдерживаемый тип пакета драйвера.";
                return WritePackageOutcome(nonce, outcome);
            }
            if (string.IsNullOrWhiteSpace(expectedPublisher))
            {
                outcome.Error = "Не указан ожидаемый издатель пакета.";
                return WritePackageOutcome(nonce, outcome);
            }
            var fullPath = Path.GetFullPath(filePath);
            if (!File.Exists(fullPath))
            {
                outcome.Error = "Файл пакета не найден.";
                return WritePackageOutcome(nonce, outcome);
            }
            var marker = Path.DirectorySeparatorChar + "driver-cache" + Path.DirectorySeparatorChar;
            if (!fullPath.Contains(marker, StringComparison.OrdinalIgnoreCase))
            {
                outcome.Error = "Пакет должен находиться в кэше загрузки приложения.";
                return WritePackageOutcome(nonce, outcome);
            }
            var ids = hardwareIdsCsv
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (ids.Count == 0 || ids.Count > 64 || ids.Any(id => !Regex.IsMatch(id, @"^[A-Za-z0-9_&\\\.\-]+$")))
            {
                outcome.Error = "Некорректный список идентификаторов оборудования.";
                return WritePackageOutcome(nonce, outcome);
            }

            if (normalizedKind == "exe")
            {
                VerifyPackagePublisher(fullPath, expectedPublisher);
                RunInteractiveInstaller(fullPath, Array.Empty<string>(), outcome);
            }
            else if (normalizedKind == "msi")
            {
                VerifyPackagePublisher(fullPath, expectedPublisher);
                var psi = new ProcessStartInfo
                {
                    FileName = "msiexec.exe",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                psi.ArgumentList.Add("/i");
                psi.ArgumentList.Add(fullPath);
                psi.ArgumentList.Add("/passive");
                psi.ArgumentList.Add("/norestart");
                RunInstallerProcess(psi, "MSI-установка", outcome);
            }
            else if (normalizedKind == "zip")
            {
                InstallZipPackage(fullPath, nonce, ids, expectedPublisher, outcome);
            }
            else
            {
                VerifyDirectoryCatalogs(Path.GetDirectoryName(fullPath)!, expectedPublisher);
                if (!File.ReadAllText(fullPath).ContainsAny(ids))
                {
                    outcome.Error = "INF-файл не содержит совместимых идентификаторов оборудования.";
                    return WritePackageOutcome(nonce, outcome);
                }
                InstallInf(fullPath, outcome);
            }
        }
        catch (Exception ex)
        {
            outcome.Succeeded = false;
            outcome.Error = ex.Message;
            Log("installpackage error: " + ex.Message);
        }
        return WritePackageOutcome(nonce, outcome);
    }

    private static void InstallZipPackage(
        string zipPath,
        string nonce,
        List<string> hardwareIds,
        string expectedPublisher,
        PackageOutcome outcome)
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "MeiPcAssistant-driver-" + nonce);
        try
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            Directory.CreateDirectory(tempDir);
            long total = 0;
            const long maxBytes = 2L * 1024 * 1024 * 1024;
            using (var archive = ZipFile.OpenRead(zipPath))
            {
                if (archive.Entries.Count > 5000)
                    throw new InvalidOperationException("Архив содержит слишком много файлов.");
                foreach (var entry in archive.Entries)
                {
                    if (string.IsNullOrWhiteSpace(entry.FullName) || entry.FullName.EndsWith('/')) continue;
                    var relative = entry.FullName.Replace('\\', '/');
                    if (relative.StartsWith('/') || Path.IsPathRooted(relative)
                        || relative.Split('/').Any(p => p == ".."))
                        throw new InvalidOperationException("Архив содержит недопустимые пути.");
                    var dest = Path.GetFullPath(Path.Combine(tempDir, relative));
                    var root = Path.GetFullPath(tempDir) + Path.DirectorySeparatorChar;
                    if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Архив содержит недопустимые пути.");
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    using var input = entry.Open();
                    using var output = File.Create(dest);
                    var buffer = new byte[81920];
                    int read;
                    while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        total += read;
                        if (total > maxBytes)
                            throw new InvalidOperationException("Распакованный пакет превышает 2 ГБ.");
                        output.Write(buffer, 0, read);
                    }
                }
            }

            var infFiles = Directory.GetFiles(tempDir, "*.inf", SearchOption.AllDirectories);
            var matchedInf = infFiles.Where(f => File.ReadAllText(f).ContainsAny(hardwareIds)).ToList();
            if (matchedInf.Count == 0)
            {
                if (TryInstallPackagedSilentInstaller(tempDir, expectedPublisher, outcome))
                {
                    outcome.Succeeded = true;
                    return;
                }
                throw new InvalidOperationException("INF-файлы не содержат совместимых идентификаторов оборудования.");
            }
            VerifyDirectoryCatalogs(tempDir, expectedPublisher, matchedInf);
            foreach (var inf in matchedInf)
            {
                InstallInf(inf, outcome);
                if (!outcome.Succeeded) return;
            }
            outcome.Succeeded = true;
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
        }
    }

    /// <summary>
    /// Некоторые официальные пакеты ASUS (например, AMD Chipset) поставляются ZIP-архивом
    /// с вложенным установщиком и silentinstall.cmd вместо готового INF для pnputil.
    /// Запускаем только проверенный по Authenticode установщик, указанный в silentinstall.cmd;
    /// сам CMD-файл не исполняется.
    /// </summary>
    private static bool TryInstallPackagedSilentInstaller(
        string tempDir,
        string expectedPublisher,
        PackageOutcome outcome)
    {
        var silentScripts = Directory.GetFiles(tempDir, "silentinstall.cmd", SearchOption.AllDirectories);
        foreach (var script in silentScripts)
        {
            var scriptDirectory = Path.GetDirectoryName(script)!;
            var text = File.ReadAllText(script);
            foreach (Match match in Regex.Matches(
                         text,
                         @"(?im)(?<![\w.-])(?<exe>[A-Za-z0-9_.\-]+\.exe)""?\s*(?<args>(?:/[A-Za-z]+(?:\s+|$))*)",
                         RegexOptions.CultureInvariant))
            {
                var executable = match.Groups["exe"].Value;
                var candidatePath = Path.GetFullPath(Path.Combine(scriptDirectory, executable));
                var root = Path.GetFullPath(tempDir) + Path.DirectorySeparatorChar;
                if (!candidatePath.StartsWith(root, StringComparison.OrdinalIgnoreCase)
                    || !File.Exists(candidatePath))
                    continue;

                var arguments = new List<string>();
                foreach (Match arg in Regex.Matches(
                             match.Groups["args"].Value,
                             @"/[A-Za-z]+",
                             RegexOptions.CultureInvariant))
                {
                    if (arg.Value is not ("/S" or "/s" or "/silent" or "/quiet" or "/qn" or "/norestart"))
                        throw new InvalidOperationException(
                            "Установщик из архива использует неподдерживаемый режим запуска: " + arg.Value);
                    arguments.Add(arg.Value);
                }

                VerifyPackagePublisher(candidatePath, expectedPublisher);
                RunInteractiveInstaller(candidatePath, arguments.ToArray(), outcome);
                if (outcome.Succeeded)
                {
                    outcome.InstalledTitles.Add(Path.GetFileName(candidatePath));
                    return true;
                }
            }
        }
        return false;
    }

    private static void VerifyDirectoryCatalogs(
        string directory,
        string expectedPublisher,
        IReadOnlyCollection<string>? matchedInfFiles = null)
    {
        var allCatalogs = Directory.GetFiles(directory, "*.cat", SearchOption.AllDirectories);
        var catalogs = allCatalogs;
        if (matchedInfFiles is { Count: > 0 })
        {
            var directories = matchedInfFiles
                .Select(Path.GetDirectoryName)
                .Where(d => !string.IsNullOrWhiteSpace(d))
                .Select(d => Path.GetFullPath(d!))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var nearby = allCatalogs
                .Where(c => directories.Contains(Path.GetFullPath(Path.GetDirectoryName(c)!)))
                .ToArray();
            if (nearby.Length > 0) catalogs = nearby;
        }
        if (catalogs.Length == 0)
            throw new InvalidOperationException("В пакете нет CAT-файлов для проверки подписи.");
        var signatures = GetAuthenticodeMany(catalogs);
        var anyPublisher = false;
        foreach (var catalog in catalogs)
        {
            if (!signatures.TryGetValue(catalog, out var signature))
                throw new InvalidOperationException("Не удалось проверить подпись CAT-файла: " + Path.GetFileName(catalog));
            var (valid, subject) = signature;
            if (!valid)
                throw new InvalidOperationException("Подпись CAT-файла недействительна: " + Path.GetFileName(catalog));
            if (PublisherMatches(expectedPublisher, subject, allowWhqlPublisher: true)) anyPublisher = true;
        }
        if (!anyPublisher)
            throw new InvalidOperationException("Подпись пакета не принадлежит ожидаемому издателю.");
    }

    private static void VerifyPackagePublisher(string filePath, string expectedPublisher)
    {
        var (valid, subject) = GetAuthenticode(filePath);
        if (!valid)
            throw new InvalidOperationException("Authenticode-подпись файла недействительна.");
        if (!PublisherMatches(expectedPublisher, subject))
            throw new InvalidOperationException(
                "Подпись файла не принадлежит ожидаемому издателю: " + expectedPublisher + ".");
    }

    private static (bool Valid, string? Subject) GetAuthenticode(string filePath)
    {
        var script =
            "$ErrorActionPreference='Stop'; " +
            "$s = Get-AuthenticodeSignature -LiteralPath $env:MEI_SIGN_FILE; " +
            "$subject = if ($s.SignerCertificate) { $s.SignerCertificate.Subject } else { '' }; " +
            "[pscustomobject]@{ status = [string]$s.Status; subject = $subject } | ConvertTo-Json -Compress";
        var psi = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        psi.ArgumentList.Add("-NoProfile");
        psi.ArgumentList.Add("-NonInteractive");
        psi.ArgumentList.Add("-EncodedCommand");
        psi.ArgumentList.Add(Convert.ToBase64String(Encoding.Unicode.GetBytes(script)));
        psi.Environment["MEI_SIGN_FILE"] = filePath;
        using var process = Process.Start(psi) ?? throw new InvalidOperationException("Не удалось проверить подпись.");
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(120000))
        {
            try { process.Kill(true); } catch { }
            throw new InvalidOperationException("Проверка подписи не завершилась за 120 секунд.");
        }
        var stdout = stdoutTask.GetAwaiter().GetResult();
        var stderr = stderrTask.GetAwaiter().GetResult();
        if (process.ExitCode != 0)
            throw new InvalidOperationException("Ошибка проверки подписи: " + stderr.Trim());
        using var doc = JsonDocument.Parse(stdout);
        var valid = doc.RootElement.TryGetProperty("status", out var status)
                    && string.Equals(status.GetString(), "Valid", StringComparison.OrdinalIgnoreCase);
        var subject = doc.RootElement.TryGetProperty("subject", out var s) ? s.GetString() : null;
        return (valid, subject);
    }

    /// <summary>
    /// Проверяет набор CAT-файлов одним запуском PowerShell: на чистой Windows 10 в QEMU
    /// запуск powershell.exe заметно дороже самой проверки, поэтому пакетная проверка
    /// экономит минуты. Возвращает словарь путь → (валидна ли подпись, субъект сертификата).
    /// </summary>
    private static Dictionary<string, (bool Valid, string? Subject)> GetAuthenticodeMany(
        IReadOnlyCollection<string> files)
    {
        var script =
            "$ErrorActionPreference='Stop'; " +
            "$files = [Environment]::GetEnvironmentVariable('MEI_SIGN_FILES').Split([char]10) | Where-Object { $_ }; " +
            "$out = @(); foreach ($f in $files) { " +
            "$s = Get-AuthenticodeSignature -LiteralPath $f; " +
            "$subject = if ($s.SignerCertificate) { $s.SignerCertificate.Subject } else { '' }; " +
            "$out += [pscustomobject]@{ file = $f; status = [string]$s.Status; subject = $subject } }; " +
            "ConvertTo-Json -InputObject @($out) -Compress";
        var psi = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        psi.ArgumentList.Add("-NoProfile");
        psi.ArgumentList.Add("-NonInteractive");
        psi.ArgumentList.Add("-EncodedCommand");
        psi.ArgumentList.Add(Convert.ToBase64String(Encoding.Unicode.GetBytes(script)));
        psi.Environment["MEI_SIGN_FILES"] = string.Join("\n", files);

        using var process = Process.Start(psi) ?? throw new InvalidOperationException("Не удалось проверить подписи.");
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(300000))
        {
            try { process.Kill(true); } catch { }
            throw new InvalidOperationException("Проверка подписей не завершилась за 300 секунд.");
        }
        var stdout = stdoutTask.GetAwaiter().GetResult();
        var stderr = stderrTask.GetAwaiter().GetResult();
        if (process.ExitCode != 0)
            throw new InvalidOperationException("Ошибка проверки подписей: " + stderr.Trim());

        var result = new Dictionary<string, (bool Valid, string? Subject)>(StringComparer.OrdinalIgnoreCase);
        using var doc = JsonDocument.Parse(stdout);
        if (doc.RootElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                var file = item.TryGetProperty("file", out var fileElement) ? fileElement.GetString() : null;
                if (string.IsNullOrWhiteSpace(file)) continue;
                var valid = item.TryGetProperty("status", out var statusElement)
                            && string.Equals(statusElement.GetString(), "Valid", StringComparison.OrdinalIgnoreCase);
                var subject = item.TryGetProperty("subject", out var subjectElement)
                    ? subjectElement.GetString()
                    : null;
                result[file] = (valid, subject);
            }
        }
        return result;
    }

    private static bool PublisherMatches(string? expectedPublisher, string? signerSubject, bool allowWhqlPublisher = false)
    {
        if (string.IsNullOrWhiteSpace(expectedPublisher) || string.IsNullOrWhiteSpace(signerSubject)) return false;
        var signer = signerSubject.ToLowerInvariant();
        var expected = expectedPublisher.ToLowerInvariant();
        if (allowWhqlPublisher && signer.Contains("microsoft windows hardware compatibility publisher")) return true;
        var aliases = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["nvidia"] = new[] { "nvidia" },
            ["amd"] = new[] { "advanced micro devices", "amd" },
            ["advanced micro devices"] = new[] { "advanced micro devices", "amd" },
            ["asus"] = new[] { "asustek", "asus" },
            ["asustek"] = new[] { "asustek", "asus" },
            ["realtek"] = new[] { "realtek" },
            ["intel"] = new[] { "intel" },
            ["mediatek"] = new[] { "mediatek" },
            ["microsoft"] = new[] { "microsoft" }
        };
        if (aliases.TryGetValue(expected, out var tokens)) return tokens.Any(signer.Contains);
        return signer.Contains(expected);
    }

    private static void RunInteractiveInstaller(string filePath, string[] arguments, PackageOutcome outcome)
    {
        var psi = new ProcessStartInfo
        {
            FileName = filePath,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(filePath) ?? Environment.CurrentDirectory
        };
        foreach (var argument in arguments) psi.ArgumentList.Add(argument);
        RunInstallerProcess(psi, "Установщик", outcome);
    }

    private static void RunInstallerProcess(ProcessStartInfo psi, string title, PackageOutcome outcome)
    {
        using var process = Process.Start(psi) ?? throw new InvalidOperationException(title + " не запущен.");
        if (!process.WaitForExit(30 * 60 * 1000))
        {
            try { process.Kill(true); } catch { }
            throw new InvalidOperationException(title + " не завершился за 30 минут.");
        }
        var code = process.ExitCode;
        if (code is 0 or 3010)
        {
            outcome.Succeeded = true;
            if (code == 3010) outcome.RebootRequired = true;
            return;
        }
        if (code == 1641)
        {
            outcome.Succeeded = true;
            outcome.RebootRequired = true;
            return;
        }
        if (code == 1602)
            throw new InvalidOperationException("Установка отменена пользователем.");
        throw new InvalidOperationException(title + " завершился с кодом " + code + ".");
    }

    private static void InstallInf(string infPath, PackageOutcome outcome)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "pnputil.exe",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        psi.ArgumentList.Add("/add-driver");
        psi.ArgumentList.Add(infPath);
        psi.ArgumentList.Add("/install");
        using var process = Process.Start(psi) ?? throw new InvalidOperationException("pnputil не запущен.");
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(15 * 60 * 1000))
        {
            try { process.Kill(true); } catch { }
            throw new InvalidOperationException("pnputil не завершился за 15 минут.");
        }
        var code = process.ExitCode;
        var error = (stderrTask.GetAwaiter().GetResult() + " " + stdoutTask.GetAwaiter().GetResult()).Trim();
        // pnputil возвращает 259, если пакет уже установлен и обновлять нечего.
        // Это не ошибка: драйвер устройства уже соответствует INF из пакета.
        var upToDate = code == 259 &&
                       (error.Contains("up-to-date", StringComparison.OrdinalIgnoreCase) ||
                        error.Contains("Added driver packages:  0", StringComparison.OrdinalIgnoreCase) ||
                        error.Contains("Added driver packages: 0", StringComparison.OrdinalIgnoreCase));
        if (code is not (0 or 3010) && !upToDate)
            throw new InvalidOperationException($"pnputil завершился с кодом {code}: {(error.Length > 500 ? error[..500] : error)}");
        if (code == 3010) outcome.RebootRequired = true;
        outcome.Succeeded = true;
        outcome.InstalledTitles.Add(Path.GetFileName(infPath));
    }

    private static int WritePackageOutcome(string nonce, PackageOutcome outcome)
    {
        var json = JsonSerializer.Serialize(new
        {
            succeeded = outcome.Succeeded,
            rebootRequired = outcome.RebootRequired,
            error = outcome.Error,
            installedTitles = outcome.InstalledTitles,
            nonce
        });
        try
        {
            var dir = Path.GetDirectoryName(DriverInstallProtocol.ResultFilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(DriverInstallProtocol.ResultFilePath, json, new UTF8Encoding(false));
        }
        catch (Exception ex)
        {
            Log("installpackage: cannot write result: " + ex.Message);
            return 1;
        }
        return outcome.Succeeded ? 0 : 1;
    }

    private sealed class PackageOutcome
    {
        public bool Succeeded { get; set; }
        public bool RebootRequired { get; set; }
        public string Error { get; set; } = "";
        public List<string> InstalledTitles { get; } = new();
    }

    private static bool ContainsAny(this string text, IEnumerable<string> values)
        => values.Any(value => !string.IsNullOrWhiteSpace(value)
                               && text.Contains(value, StringComparison.OrdinalIgnoreCase));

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
