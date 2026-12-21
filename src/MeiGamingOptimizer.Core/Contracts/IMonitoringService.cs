namespace MeiGamingOptimizer.Core.Contracts;
using MeiGamingOptimizer.Core.Models;

public interface IMonitoringService : IDisposable
{
    void Start();
    void Stop();
    IReadOnlyList<SensorReading> GetSnapshot();
}
