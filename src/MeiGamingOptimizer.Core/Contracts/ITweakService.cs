namespace MeiGamingOptimizer.Core.Contracts;
using MeiGamingOptimizer.Core.Diagnostics;
using MeiGamingOptimizer.Core.Models;

public interface ITweakService
{
    IReadOnlyList<TweakDefinition> GetCatalog();
    Task<List<TweakState>> GetStatesAsync(CancellationToken ct = default);
    Task<OperationResult> ApplyAsync(string tweakId, CancellationToken ct = default);
    Task<OperationResult> RevertAsync(string tweakId, CancellationToken ct = default);
    Task<OperationResult> ApplyGroupAsync(IReadOnlyList<string> tweakIds, CancellationToken ct = default);
    Task<OperationResult> RevertGroupAsync(IReadOnlyList<string> tweakIds, CancellationToken ct = default);
}
