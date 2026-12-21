using System.ComponentModel;
using System.Diagnostics;
using MeiGamingOptimizer.Core.Contracts;

namespace MeiGamingOptimizer.Infrastructure.Windows;

/// <summary>Запускает Elevated-модуль (UAC) для привилегированных операций.</summary>
public sealed class ElevationService : IElevationService
{
    public async Task<bool> RunElevatedAsync(string[] arguments, CancellationToken ct = default)
    {
        var exe = Path.Combine(AppContext.BaseDirectory, "MeiGamingOptimizer.Elevated.exe");
        if (!File.Exists(exe)) return false;

        var psi = new ProcessStartInfo(exe)
        {
            UseShellExecute = true,
            Verb = "runas"
        };
        foreach (var a in arguments)
            psi.ArgumentList.Add(a);

        try
        {
            using var process = Process.Start(psi);
            if (process == null) return false;
            await process.WaitForExitAsync(ct).ConfigureAwait(false);
            return process.ExitCode == 0;
        }
        catch (Win32Exception)
        {
            // Запрос UAC отклонён пользователем или модуль не может быть запущен.
            return false;
        }
    }
}
