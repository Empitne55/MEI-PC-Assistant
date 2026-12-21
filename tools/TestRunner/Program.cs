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
        var attributes = m.GetCustomAttributes(false);
        var isFact = attributes.Any(a => a.GetType().FullName == "Xunit.FactAttribute");
        var isTheory = attributes.Any(a => a.GetType().FullName == "Xunit.TheoryAttribute");
        if (!isFact && !isTheory) continue;

        var rows = isTheory ? GetTheoryRows(m).ToList() : new List<object?[]> { Array.Empty<object?>() };
        foreach (var rowArgs in rows)
        {
            try
            {
                var instance = Activator.CreateInstance(type);
                await InvokeTestAsync(m, instance!, rowArgs);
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
                    var suffix = isTheory ? " [" + string.Join(", ", rowArgs.Select(a => a?.ToString() ?? "null")) + "]" : "";
                    failures.Add($"{type.Name}.{m.Name}{suffix}: {actual}");
                }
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

static IEnumerable<object?[]> GetTheoryRows(MethodInfo method)
{
    foreach (var attribute in method.GetCustomAttributes(false)
                 .Where(a => a.GetType().FullName == "Xunit.InlineDataAttribute"))
    {
        var getData = attribute.GetType().GetMethod("GetData");
        if (getData?.Invoke(attribute, new object[] { method }) is IEnumerable<object?[]> rows)
        {
            foreach (var row in rows)
                yield return row;
            continue;
        }
        var field = attribute.GetType().GetField("_data", BindingFlags.Instance | BindingFlags.NonPublic);
        if (field?.GetValue(attribute) is object?[] data)
            yield return data;
    }
}

static async Task InvokeTestAsync(MethodInfo method, object instance, object?[] args)
{
    var parameters = method.GetParameters();
    var normalized = new object?[args.Length];
    for (var i = 0; i < args.Length; i++)
    {
        var value = args[i];
        var targetType = parameters[i].ParameterType;
        var underlying = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (value is not null && !underlying.IsInstanceOfType(value))
        {
            if (underlying.IsEnum)
                value = Enum.ToObject(underlying, value);
            else
                value = Convert.ChangeType(value, underlying, System.Globalization.CultureInfo.InvariantCulture);
        }
        normalized[i] = value;
    }

    var result = method.Invoke(instance, normalized);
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
