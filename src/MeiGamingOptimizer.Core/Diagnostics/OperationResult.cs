namespace MeiGamingOptimizer.Core.Diagnostics;

/// <summary>Результат операции изменения/отката. Нельзя показывать «успешно» без подтверждения.</summary>
public sealed class OperationResult
{
    public bool Success { get; init; }

    /// <summary>True, если результат был фактически проверен (read-back/verify).</summary>
    public bool Verified { get; init; }

    public string? Message { get; init; }

    public static OperationResult Ok(string? message = null, bool verified = false) =>
        new() { Success = true, Verified = verified, Message = message };

    public static OperationResult Fail(string message) =>
        new() { Success = false, Verified = false, Message = message };

    public override string ToString() => Message ?? (Success ? "OK" : "FAIL");
}
