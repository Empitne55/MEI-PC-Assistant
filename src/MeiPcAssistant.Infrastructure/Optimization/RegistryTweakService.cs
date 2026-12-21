using System.Security.Principal;
using Microsoft.Win32;
using Serilog;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Diagnostics;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Infrastructure.Optimization;

/// <summary>Применение/откат реестровых настроек с обязательным резервированием, проверкой и привилегированным модулем.</summary>
public sealed class RegistryTweakService : ITweakService
{
    private readonly IBackupService _backup;
    private readonly IElevationService _elevation;
    private readonly ILogger _logger;
    private readonly IReadOnlyList<TweakDefinition>? _catalog;
    private readonly Func<int> _windowsBuild;

    public RegistryTweakService(IBackupService backup, IElevationService elevation, ILogger logger)
        : this(backup, elevation, logger, catalog: null, windowsBuild: null)
    {
    }

    /// <summary>Для тестов: позволяет подставить каталог с тестовыми ключами реестра.</summary>
    public RegistryTweakService(
        IBackupService backup, IElevationService elevation, ILogger logger,
        IReadOnlyList<TweakDefinition>? catalog, Func<int>? windowsBuild = null)
    {
        _backup = backup;
        _elevation = elevation;
        _logger = logger;
        _catalog = catalog;
        _windowsBuild = windowsBuild ?? (() => Environment.OSVersion.Version.Build);
    }

    public IReadOnlyList<TweakDefinition> GetCatalog() => _catalog ?? RegistryTweakCatalog.All;

    public async Task<List<TweakState>> GetStatesAsync(CancellationToken ct = default)
    {
        var result = new List<TweakState>();
        foreach (var def in GetCatalog())
        {
            var (current, currentText) = ReadCurrent(def);
            var applied = await _backup.GetLatestForAsync("tweak:" + def.Id, ct).ConfigureAwait(false);
            result.Add(new TweakState
            {
                Definition = def,
                CurrentValue = current,
                CurrentValueText = currentText,
                IsRecommended = ValuesEqual(current, def.RecommendedValue),
                IsApplicable = IsApplicable(def),
                AppliedByMe = applied != null && !applied.Reverted,
                RequiresElevationUnmet = def.RequiresElevation && !IsElevated()
            });
        }
        return result;
    }

    public async Task<OperationResult> ApplyAsync(string tweakId, CancellationToken ct = default)
    {
        var def = GetCatalog().FirstOrDefault(t => t.Id == tweakId);
        if (def == null)
            return OperationResult.Fail(LocalizationManager.Instance.Format("Tweak_NotFound", tweakId));
        if (!IsApplicable(def))
            return OperationResult.Fail(LocalizationManager.Instance.Get("Opt_NotApplicableOnThisWindows"));
        return await ApplyCoreAsync(def, null, ct).ConfigureAwait(false);
    }

    public async Task<OperationResult> RevertAsync(string tweakId, CancellationToken ct = default)
    {
        var change = await _backup.GetLatestForAsync("tweak:" + tweakId, ct).ConfigureAwait(false);
        if (change == null) return OperationResult.Fail(LocalizationManager.Instance.Get("Tweak_NoBackup"));
        if (change.Reverted) return OperationResult.Fail(LocalizationManager.Instance.Get("Tweak_AlreadyReverted"));
        return await RevertCoreAsync(change, ct).ConfigureAwait(false);
    }

    public async Task<OperationResult> ApplyGroupAsync(IReadOnlyList<string> tweakIds, CancellationToken ct = default)
    {
        var groupId = Guid.NewGuid().ToString("N");
        var applied = 0;
        var skippedElevated = 0;
        var skippedNotApplicable = 0;
        foreach (var id in tweakIds)
        {
            var def = GetCatalog().FirstOrDefault(t => t.Id == id);
            if (def == null) continue;
            if (!IsApplicable(def))
            {
                skippedNotApplicable++;
                continue;
            }
            if (def.RequiresElevation && !IsElevated())
            {
                skippedElevated++;
                continue;
            }
            var r = await ApplyCoreAsync(def, groupId, ct).ConfigureAwait(false);
            if (r.Success) applied++;
        }
        var skippedTotal = skippedElevated + skippedNotApplicable;
        var message = skippedTotal > 0
            ? LocalizationManager.Instance.Format("Tweak_GroupAppliedWithSkippedTotal", applied, tweakIds.Count, skippedTotal)
            : LocalizationManager.Instance.Format("Tweak_GroupApplied", applied, tweakIds.Count);
        return OperationResult.Ok(message, verified: true);
    }

    public async Task<OperationResult> RevertGroupAsync(IReadOnlyList<string> tweakIds, CancellationToken ct = default)
    {
        var reverted = 0;
        foreach (var id in tweakIds)
        {
            var change = await _backup.GetLatestForAsync("tweak:" + id, ct).ConfigureAwait(false);
            if (change == null || change.Reverted) continue;
            var r = await RevertCoreAsync(change, ct).ConfigureAwait(false);
            if (r.Success) reverted++;
        }
        return OperationResult.Ok(
            LocalizationManager.Instance.Format("Tweak_GroupReverted", reverted, tweakIds.Count), verified: true);
    }

    private async Task<OperationResult> ApplyCoreAsync(TweakDefinition def, string? groupId, CancellationToken ct)
    {
        var (original, _) = ReadCurrent(def);

        // 1. Резервная копия ДО изменения: без неё изменение не выполняется.
        var change = new AppliedChange
        {
            ChangeKey = "tweak:" + def.Id,
            Description = def.Title,
            TargetKind = "Registry",
            TargetKey = def.RegistryRoot + "\\" + def.RegistryPath,
            ValueName = def.ValueName,
            ValueKind = def.ValueKind,
            OriginalValue = ValueSerializer.Serialize(original),
            NewValue = ValueSerializer.Serialize(def.RecommendedValue),
            GroupId = groupId,
            RequiresElevation = def.RequiresElevation,
            AppliedAt = DateTime.Now
        };
        var record = await _backup.RecordAsync(change, ct).ConfigureAwait(false);
        if (!record.Success)
        {
            _logger.Error("Tweak {Id}: резервная копия не сохранена, изменение не выполнено: {Error}", def.Id, record.Message);
            return OperationResult.Fail(
                LocalizationManager.Instance.Format("Tweak_BackupRequiredFailed", record.Message));
        }

        // 2. Запись значения.
        var (writeOk, error) = await WriteValueAsync(
            def.RegistryRoot, def.RegistryPath, def.ValueName, def.ValueKind,
            ValueSerializer.Serialize(def.RecommendedValue), def.RequiresElevation, ct).ConfigureAwait(false);

        if (!writeOk)
        {
            // Запись не удалась — резервная копия фиктивна, помечаем её откаченной.
            await CleanupPhantomBackupAsync(def.Id, ct).ConfigureAwait(false);
            _logger.Warning("Tweak {Id}: запись не удалась: {Error}", def.Id, error);
            return OperationResult.Fail(error);
        }

        // 3. Проверка результата.
        var (after, _) = ReadCurrent(def);
        var verified = ValuesEqual(after, def.RecommendedValue);

        _logger.Information("Tweak {Id}: applied, verified={Verified}", def.Id, verified);
        if (!verified)
            return OperationResult.Ok(LocalizationManager.Instance.Get("Tweak_VerifiedFalse"), verified: false);
        return OperationResult.Ok(LocalizationManager.Instance.Get("Tweak_AppliedVerified"), verified: true);
    }

    private async Task<OperationResult> RevertCoreAsync(AppliedChange change, CancellationToken ct)
    {
        var idx = change.TargetKey.IndexOf('\\');
        var root = idx < 0 ? change.TargetKey : change.TargetKey[..idx];
        var path = idx < 0 ? "" : change.TargetKey[(idx + 1)..];

        var (writeOk, error) = await WriteValueAsync(
            root, path, change.ValueName, change.ValueKind,
            change.OriginalValue, change.RequiresElevation, ct).ConfigureAwait(false);

        if (!writeOk)
        {
            _logger.Warning("Rollback {Key}: {Error}", change.ChangeKey, error);
            return OperationResult.Fail(error);
        }

        // Проверка восстановления исходного значения.
        var expected = ValueSerializer.Deserialize(change.OriginalValue);
        var actual = ReadValue(root, path, change.ValueName);
        if (!ValuesEqual(actual, expected))
        {
            _logger.Warning("Rollback {Key}: проверка не подтвердила восстановление", change.ChangeKey);
            return OperationResult.Fail(LocalizationManager.Instance.Get("Tweak_RevertVerifyFailed"));
        }

        await _backup.MarkRevertedAsync(change.Id, ct).ConfigureAwait(false);
        _logger.Information("Rollback {Key}: done", change.ChangeKey);
        return OperationResult.Ok(LocalizationManager.Instance.Get("Tweak_Reverted"), verified: true);
    }

    /// <summary>Помечает только что созданную резервную копию откаченной, если фактическое изменение не удалось.</summary>
    private async Task CleanupPhantomBackupAsync(string tweakId, CancellationToken ct)
    {
        var latest = await _backup.GetLatestForAsync("tweak:" + tweakId, ct).ConfigureAwait(false);
        if (latest != null)
            await _backup.MarkRevertedAsync(latest.Id, ct).ConfigureAwait(false);
    }

    /// <summary>Записывает значение напрямую или через привилегированный модуль (UAC).</summary>
    private async Task<(bool ok, string error)> WriteValueAsync(
        string root, string path, string name, string kind, string? serialized, bool requiresElevation, CancellationToken ct)
    {
        if (requiresElevation && !IsElevated())
        {
            var args = serialized == null
                ? new[] { "del", root, path, name }
                : new[] { "set", root, path, name, kind, serialized };
            var ok = await _elevation.RunElevatedAsync(args, ct).ConfigureAwait(false);
            return ok
                ? (true, "")
                : (false, LocalizationManager.Instance.Get("Tweak_ElevationFailed"));
        }
        return TryWriteRaw(root, path, name, kind, ValueSerializer.Deserialize(serialized), out var error)
            ? (true, "")
            : (false, error);
    }

    private static (object? value, string text) ReadCurrent(TweakDefinition def)
    {
        var v = ReadValue(def.RegistryRoot, def.RegistryPath, def.ValueName);
        return (v, v?.ToString() ?? LocalizationManager.Instance.Get("Tweak_NotSet"));
    }

    private static object? ReadValue(string root, string path, string name)
    {
        try
        {
            return Registry.GetValue(root + "\\" + path, name, null);
        }
        catch
        {
            return null;
        }
    }

    private static bool TryWriteRaw(string root, string path, string name, string kind, object? value, out string error)
    {
        error = "";
        try
        {
            using var key = RegistryKey.OpenBaseKey(GetHive(root), RegistryView.Registry64).CreateSubKey(path, true);
            if (value == null)
            {
                try { key.DeleteValue(name, false); }
                catch (ArgumentException) { /* значения не было */ }
            }
            else
            {
                key.SetValue(name, value, GetKind(kind));
            }
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            error = LocalizationManager.Instance.Get("Tweak_NoRegistryRights");
            return false;
        }
        catch (Exception ex)
        {
            error = LocalizationManager.Instance.Format("Tweak_WriteError", ex.Message);
            return false;
        }
    }

    private static RegistryHive GetHive(string root) => root.ToUpperInvariant() switch
    {
        "HKLM" => RegistryHive.LocalMachine,
        "HKCU" => RegistryHive.CurrentUser,
        "HKCR" => RegistryHive.ClassesRoot,
        "HKU" => RegistryHive.Users,
        "HKCC" => RegistryHive.CurrentConfig,
        _ => RegistryHive.CurrentUser
    };

    private static RegistryValueKind GetKind(string kind) => kind switch
    {
        "QWord" => RegistryValueKind.QWord,
        "String" => RegistryValueKind.String,
        "ExpandString" => RegistryValueKind.ExpandString,
        _ => RegistryValueKind.DWord
    };

    private static bool ValuesEqual(object? a, object? b)
    {
        if (a == null && b == null) return true;
        if (a == null || b == null) return false;
        try { return Convert.ToUInt64(a) == Convert.ToUInt64(b); }
        catch { return string.Equals(a.ToString(), b.ToString(), StringComparison.OrdinalIgnoreCase); }
    }

    private bool IsApplicable(TweakDefinition def)
        => !def.Windows11Only || _windowsBuild() >= 22000;

    private static bool IsElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }
}
