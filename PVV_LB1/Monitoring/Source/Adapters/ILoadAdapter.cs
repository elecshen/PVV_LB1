namespace PVV_LB1.Monitoring.Source.Adapters
{
    /// <summary>
    /// Адаптер, который умеет сообщать текущее состояние нагрузки / заполненности
    /// и (опционально) максимальную ёмкость
    /// </summary>
    public interface ILoadAdapter
    {
        /// <summary>Текущее значение (кол-во элементов, % загрузки и т.п.)</summary>
        int GetCurrent();

        /// <summary>Максимальное значение, если известно. Если неизвестно → возвращать -1</summary>
        int GetMax();
    }
}
