namespace PVV_LB1.Monitoring.Source.Modules
{
    /// <summary>Модуль временного ряда (сбор метрик каждый тик)</summary>
    public interface IModuleTimeSeries
    {
        void CollectMetric();                 // вызывается монитором каждый тик
        IEnumerable<string> GetCsvLines();    // для сохранения в .csv
    }
}
