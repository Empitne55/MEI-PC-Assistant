using Xunit;

// Локализация — глобальное состояние процесса; тесты не должны менять язык параллельно.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
