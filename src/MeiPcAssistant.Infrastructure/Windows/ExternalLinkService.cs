using System.Diagnostics;
using MeiPcAssistant.Core.Contracts;
using Serilog;

namespace MeiPcAssistant.Infrastructure.Windows;

public sealed class ExternalLinkService : IExternalLinkService
{
    private readonly ILogger _logger;

    public ExternalLinkService(ILogger logger)
    {
        _logger = logger;
    }

    public bool Open(string target)
    {
        if (string.IsNullOrWhiteSpace(target))
            return false;

        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Не удалось открыть ссылку {Target}", target);
            return false;
        }
    }
}
