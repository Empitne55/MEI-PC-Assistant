using System.Reflection;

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
var failures = new List<string>();

foreach (var type in asm.GetTypes().Where(t => t.IsClass && !t.IsAbstract))
{
    foreach (var m in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
    {
        var isFact = m.GetCustomAttributes(false)
            .Any(a => a.GetType().FullName == "Xunit.FactAttribute");
        if (!isFact) continue;

        object? instance;
        try
        {
            instance = Activator.CreateInstance(type);
        }
        catch (Exception ex)
        {
            failed++;
            failures.Add($"{type.Name}.{m.Name} [ctor]: {ex.Message}");
            continue;
        }

        try
        {
            m.Invoke(instance, null);
            passed++;
        }
        catch (TargetInvocationException tie)
        {
            failed++;
            failures.Add($"{type.Name}.{m.Name}: {tie.InnerException?.Message ?? tie.Message}");
        }
        catch (Exception ex)
        {
            failed++;
            failures.Add($"{type.Name}.{m.Name}: {ex.Message}");
        }
    }
}

Console.WriteLine($"PASSED: {passed}");
Console.WriteLine($"FAILED: {failed}");
foreach (var f in failures)
    Console.WriteLine("  FAIL  " + f);

return failed == 0 ? 0 : 1;
