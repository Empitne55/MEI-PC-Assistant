using LibreHardwareMonitor.Hardware;

namespace MeiGamingOptimizer.Infrastructure.Monitoring;

/// <summary>Обновляет значения всех датчиков при обходе дерева.</summary>
internal sealed class UpdateVisitor : IVisitor
{
    public void VisitComputer(IComputer computer) => computer.Traverse(this);

    public void VisitHardware(IHardware hardware)
    {
        hardware.Update();
        foreach (var sub in hardware.SubHardware)
            sub.Accept(this);
    }

    public void VisitSensor(ISensor sensor) { }
    public void VisitParameter(IParameter parameter) { }
}
