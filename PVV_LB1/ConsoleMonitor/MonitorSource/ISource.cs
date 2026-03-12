namespace PVV_LB1.ConsoleMonitor.MonitorSource
{
    // Интерфейс для источника данных
    public interface ISource
    {
        string Name { get; }
        string GetDisplay(int availableWidth);
    }
}