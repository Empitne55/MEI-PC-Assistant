using System.Management;

namespace MeiGamingOptimizer.Infrastructure.Wmi;

internal static class WmiHelper
{
    public static List<ManagementBaseObject> Query(string query, string scope = @"root\cimv2")
    {
        var result = new List<ManagementBaseObject>();
        try
        {
            using var searcher = new ManagementObjectSearcher(scope, query);
            foreach (ManagementBaseObject obj in searcher.Get())
                result.Add(obj);
        }
        catch
        {
            // WMI может быть временно недоступен — возвращаем пустой список.
        }
        return result;
    }

    public static string? Str(ManagementBaseObject? obj, string name)
    {
        var v = obj?[name];
        return v?.ToString();
    }

    public static ulong? U64(ManagementBaseObject? obj, string name)
    {
        var v = obj?[name];
        if (v == null) return null;
        try { return Convert.ToUInt64(v); } catch { return null; }
    }

    public static uint? U32(ManagementBaseObject? obj, string name)
    {
        var v = obj?[name];
        if (v == null) return null;
        try { return Convert.ToUInt32(v); } catch { return null; }
    }

    public static bool? Bool(ManagementBaseObject? obj, string name)
    {
        var v = obj?[name];
        if (v == null) return null;
        try { return Convert.ToBoolean(v); } catch { return null; }
    }
}
