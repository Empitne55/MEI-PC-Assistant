namespace MeiPcAssistant.Core.Tests;

/// <summary>
/// Явный пропуск теста в средах, где тестовое действие запрещено (например,
/// запись в HKCU внутри песочницы). TestRunner отображает его как SKIPPED.
/// </summary>
internal sealed class TestSkippedException : Exception
{
    public TestSkippedException(string reason) : base(reason)
    {
    }
}
