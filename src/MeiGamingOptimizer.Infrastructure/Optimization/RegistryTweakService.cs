using System.Security.Principal;
using Microsoft.Win32;
using Serilog;
using MeiGamingOptimizer.Core.Contracts;
using MeiGamingOptimizer.Core.Diagnostics;
using MeiGamingOptimizer.Core.Models;

namespace MeiGamingOptimizer.Infrastructure.Optimization;

/// <summary>Применение/откат реестровых настроек с обязательным резервированием, проверкой и привилегированным модулем.</summary>
public sealed class RegistryTweakService : ITweakService
{
    private readonly IBackupService _backup;
    private readonly IElevationService _elevation;
    private readonly ILogger _logger;
    private readonly IReadOnlyList<TweakDefinition> _catalog;

    public RegistryTweakService(IBackupService backup, IElevationService elevation, ILogger logger)
        : this(backup, elevation, logger, RegistryTweakCatalog.All)
    {
    }

    /// <summary>Для тестов: позволяет подставить каталог с тестовыми ключами реестра.</summary>
    public RegistryTweakService(
        IBackupService backup, IElevationService elevation, ILogger logger, IReadOnlyList<TweakDefinition> catalog)
    {
        _backup = backup;
        _elevation = elevation;
        _logger = logger;
        _catalog = catalog;
    }

    public IReadOnlyList<TweakDefinition> GetCatalog() => _catalog;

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
                AppliedByMe = applied != null && !applied.Reverted,
                RequiresElevationUnmet = def.RequiresElevation && !IsElevated()
            });
        }
        return result;
    }

    public async Task<OperationResult> ApplyAsync(string tweakId, CancellationToken ct = default)
    {
        var def = GetCatalog().FirstOrDefault(t => t.Id == tweakId);
        if (def == null) return OperationResult.Fail($"Настройка '{tweakId}' не найдена.");
        return await ApplyCoreAsync(def, null, ct).ConfigureAwait(false);
    }

    public async Task<OperationResult> RevertAsync(string tweakId, CancellationToken ct = default)
    {
        var change = await _backup.GetLatestForAsync("tweak:" + tweakId, ct).ConfigureAwait(false);
        if (change == null) return OperationResult.Fail("Нет сохранённой резервной копии для этой настройки.");
        if (change.Reverted) return OperationResult.Fail("Настройка уже откачена.");
        return await RevertCoreAsync(change, ct).ConfigureAwait(false);
    }

    public async Task<OperationResult> ApplyGroupAsync(IReadOnlyList<string> tweakIds, CancellationToken ct = default)
    {
        var groupId = Guid.NewGuid().ToString("N");
        var applied = 0;
        var skippedElevated = 0;
        foreach (var id in tweakIds)
        {
            var def = GetCatalog().FirstOrDefault(t => t.Id == id);
            if (def == null) continue;
            if (def.RequiresElevation && !IsElevated())
            {
                skippedElevated++;
                continue;
            }
            var r = await ApplyCoreAsync(def, groupId, ct).ConfigureAwait(false);
            if (r.Success) applied++;
        }
        var note = skippedElevated > 0
            ? $"; {skippedElevated} требующих прав пропущено (примените их отдельно)"
            : "";
        return OperationResult.Ok($"Применено настроек: {applied} из {tweakIds.Count}{note}.", verified: true);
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
        return OperationResult.Ok($"Откачено настроек: {reverted} из {tweakIds.Count}.", verified: true);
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
            return OperationResult.Fail("Изменение не выполнено — не удалось сохранить резервную копию: " + record.Message);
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
            return OperationResult.Ok("Значение записано, но проверка не подтвердила изменение.", verified: false);
        return OperationResult.Ok("Применено и проверено.", verified: true);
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
            return OperationResult.Fail("Откат записан, но проверка не подтвердила восстановление исходного значения.");
        }

        await _backup.MarkRevertedAsync(change.Id, ct).ConfigureAwait(false);
        _logger.Information("Rollback {Key}: done", change.ChangeKey);
        return OperationResult.Ok("Откачено.", verified: true);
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
                : (false, "Привилегированная операция не выполнена (запрос UAC отклонён или модуль недоступен).");
        }
        return TryWriteRaw(root, path, name, kind, ValueSerializer.Deserialize(serialized), out var error)
            ? (true, "")
            : (false, error);
    }

    private static (object? value, string text) ReadCurrent(TweakDefinition def)
    {
        var v = ReadValue(def.RegistryRoot, def.RegistryPath, def.ValueName);
        return (v, v?.ToString() ?? "<не задано>");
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
            error = "Нет прав на запись в реестр (нужен привилегированный модуль).";
            return false;
        }
        catch (Exception ex)
        {
            error = "Ошибка записи: " + ex.Message;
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

    private static bool IsElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }
}
