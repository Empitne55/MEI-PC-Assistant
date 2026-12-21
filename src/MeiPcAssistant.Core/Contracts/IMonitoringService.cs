namespace MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Models;

public interface IMonitoringService : IDisposable
{
    void Start();
    void Stop();
    IReadOnlyList<SensorReading> GetSnapshot();
}
