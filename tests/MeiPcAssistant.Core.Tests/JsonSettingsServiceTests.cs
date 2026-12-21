using MeiPcAssistant.Core;
using MeiPcAssistant.Core.Models;
using MeiPcAssistant.Infrastructure.Settings;
using Serilog;
using Xunit;

namespace MeiPcAssistant.Core.Tests;

public class JsonSettingsServiceTests
{
    [Fact]
    public void Save_and_load_roundtrip_language()
    {
        var temp = Path.Combine(AppContext.BaseDirectory, "mei-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        AppPaths.SetDataDirectory(temp);
        try
        {
            var svc = new JsonSettingsService(new LoggerConfiguration().CreateLogger());
            svc.Save(new AppSettings { Language = "ru" });

            var loaded = svc.Load();
            Assert.Equal("ru", loaded.Language);
            Assert.True(File.Exists(Path.Combine(temp, "settings.json")));
        }
        finally
        {
            AppPaths.SetDataDirectory(null!);
            try { Directory.Delete(temp, recursive: true); } catch { }
        }
    }

    [Fact]
    public void Load_returns_defaults_for_missing_or_corrupted_file()
    {
        var temp = Path.Combine(AppContext.BaseDirectory, "mei-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        AppPaths.SetDataDirectory(temp);
        try
        {
            var svc = new JsonSettingsService(new LoggerConfiguration().CreateLogger());
            Assert.Equal("", svc.Load().Language);

            File.WriteAllText(Path.Combine(temp, "settings.json"), "{ not valid json");
            Assert.Equal("", svc.Load().Language);
        }
        finally
        {
            AppPaths.SetDataDirectory(null!);
            try { Directory.Delete(temp, recursive: true); } catch { }
        }
    }
}
