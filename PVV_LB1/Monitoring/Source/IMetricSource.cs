using PVV_LB1.Monitoring.Source.Modules;

namespace PVV_LB1.Monitoring.Source
{
    /// <summary>Базовый интерфейс любого источника метрик</summary>
    public interface IMetricSource
    {
        string Name { get; }

        IModuleProgress? ProgressModule { get; }
        IModuleLogger? LoggerModule { get; }
        IModuleTimeSeries? TimeSeriesModule { get; }
    }
}
