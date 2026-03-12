namespace PVV_LB1.ConsoleMonitor.MonitorSource.LoadAdapter
{
    // Интерфейс для адаптера источника загрузки
    public interface ILoadAdapter
    {
        int GetCurrent(); // Текущее количество элементов
        int GetMax();     // Максимальная ёмкость (-1 если unbounded)
    }
}