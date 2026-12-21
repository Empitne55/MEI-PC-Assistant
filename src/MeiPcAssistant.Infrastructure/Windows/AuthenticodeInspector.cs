using System.Diagnostics;

namespace MeiPcAssistant.Infrastructure.Windows;

/// <summary>Извлечение субъекта Authenticode-подписи после успешной проверки WinVerifyTrust.</summary>
public static class AuthenticodeInspector
{
    public static string? GetSignerSubject(string filePath)
    {
        if (!File.Exists(filePath)) return null;
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            psi.ArgumentList.Add("-NoProfile");
            psi.ArgumentList.Add("-NonInteractive");
            psi.ArgumentList.Add("-Command");
            psi.ArgumentList.Add(
                "$ErrorActionPreference='Stop'; $s = Get-AuthenticodeSignature -LiteralPath $env:MEI_SIGN_FILE; " +
                "if ($s.SignerCertificate) { $s.SignerCertificate.Subject }");
            psi.Environment["MEI_SIGN_FILE"] = filePath;
            using var process = Process.Start(psi);
            if (process is null) return null;
            var readTask = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit(10000))
            {
                try { process.Kill(true); } catch { }
                return null;
            }
            var output = readTask.GetAwaiter().GetResult().Trim();
            return string.IsNullOrWhiteSpace(output) ? null : output;
        }
        catch
        {
            return null;
        }
    }

    public static bool PublisherMatches(string? expectedPublisher, string? signerSubject, bool allowWhqlPublisher = false)
    {
        if (string.IsNullOrWhiteSpace(expectedPublisher) || string.IsNullOrWhiteSpace(signerSubject))
            return false;

        var signer = signerSubject.ToLowerInvariant();
        var expected = expectedPublisher.ToLowerInvariant();
        if (allowWhqlPublisher && signer.Contains("microsoft windows hardware compatibility publisher"))
            return true;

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

        if (aliases.TryGetValue(expected, out var tokens))
            return tokens.Any(signer.Contains);
        return signer.Contains(expected);
    }
}
