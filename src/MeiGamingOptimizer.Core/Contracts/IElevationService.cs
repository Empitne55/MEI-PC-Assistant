namespace MeiGamingOptimizer.Core.Contracts;

/// <summary>Запуск контролируемого привилегированного модуля (UAC) для отдельных системных операций.</summary>
public interface IElevationService
{
    /// <summary>Запускает elevated-процесс с аргументами и ждёт завершения; true — код возврата 0.</summary>
    Task<bool> RunElevatedAsync(string[] arguments, CancellationToken ct = default);
}
