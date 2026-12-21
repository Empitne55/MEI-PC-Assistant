using MeiGamingOptimizer.Core;
using Serilog;

namespace MeiGamingOptimizer.Infrastructure.Logging;

public static class LogConfig
{
    public static ILogger CreateLogger()
    {
        var dir = Path.Combine(AppPaths.DataDirectory, "logs");
        Directory.CreateDirectory(dir);
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                Path.Combine(dir, "mei-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 7)
            .CreateLogger();
        return Log.Logger;
    }
}
