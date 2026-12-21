namespace MeiGamingOptimizer.Core.Contracts;
using MeiGamingOptimizer.Core.Models;

public interface IReportService
{
    string BuildMarkdown(ScanResult result);
    string BuildHtml(ScanResult result);
    Task<string> SaveAsync(string content, string? fileName = null, CancellationToken ct = default);
}
