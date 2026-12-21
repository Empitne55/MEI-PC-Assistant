using System.Reflection;
using System.Threading.Tasks;

// Минимальный раннер xunit-тестов без vstest: используется как запасной путь,
// когда `dotnet test` недоступен (например, в песочнице с ограничением доступа
// к дескрипторам процессов). Основной путь проверки — `dotnet test`.

if (args.Length == 0)
{
    Console.Error.WriteLine("Usage: TestRunner <test-assembly.dll>");
    return 2;
}

var asmPath = Path.GetFullPath(args[0]);
if (!File.Exists(asmPath))
{
    Console.Error.WriteLine("File not found: " + asmPath);
    return 2;
}

var asm = Assembly.LoadFrom(asmPath);
var passed = 0;
var failed = 0;
var skipped = 0;
var failures = new List<string>();
var skips = new List<string>();

foreach (var type in asm.GetTypes().Where(t => t.IsClass && !t.IsAbstract))
{
    foreach (var m in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
    {
        var isFact = m.GetCustomAttributes(false)
            .Any(a => a.GetType().FullName == "Xunit.FactAttribute");
        if (!isFact) continue;

        try
        {
            var instance = Activator.CreateInstance(type);
            await InvokeTestAsync(m, instance!);
            passed++;
        }
        catch (Exception ex)
        {
            var actual = Unwrap(ex);
            if (actual.GetType().FullName == "MeiPcAssistant.Core.Tests.TestSkippedException")
            {
                skipped++;
                skips.Add($"{type.Name}.{m.Name}: {actual.Message}");
            }
            else
            {
                failed++;
                failures.Add($"{type.Name}.{m.Name}: {actual}");
            }
        }
    }
}

Console.WriteLine($"PASSED: {passed}");
Console.WriteLine($"FAILED: {failed}");
Console.WriteLine($"SKIPPED: {skipped}");
foreach (var f in failures)
    Console.WriteLine("  FAIL  " + f.Replace("\n", "\n        "));
foreach (var s in skips)
    Console.WriteLine("  SKIP  " + s);

return failed == 0 ? 0 : 1;

static Exception Unwrap(Exception ex)
{
    while (ex is TargetInvocationException tie && tie.InnerException != null)
        ex = tie.InnerException;
    return ex;
}

static async Task InvokeTestAsync(MethodInfo method, object instance)
{
    var result = method.Invoke(instance, null);
    if (result is Task task)
    {
        await task.ConfigureAwait(false);
        return;
    }
    if (result is ValueTask valueTask)
    {
        await valueTask.ConfigureAwait(false);
        return;
    }
    if (result is not null && result.GetType().IsGenericType &&
        result.GetType().GetGenericTypeDefinition() == typeof(ValueTask<>))
    {
        if (result.GetType().GetMethod("AsTask")?.Invoke(result, null) is Task genericTask)
            await genericTask.ConfigureAwait(false);
    }
}
