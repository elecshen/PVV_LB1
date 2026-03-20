namespace PVV_LB1.Monitoring.Source.MultiAdapter
{
    /// <summary>
    /// Адаптер для источников, возвращающих сразу несколько значений (массив)
    /// </summary>
    public interface IMultiLoadAdapter
    {
        /// <summary>Массив текущих значений</summary>
        int[] GetCurrentValues();

        /// <summary>Единое максимальное значение для всех элементов массива</summary>
        int GetMaxValue();

        /// <summary>Названия элементов (для вывода в консоль и заголовков CSV)</summary>
        string[] GetNames();
    }
}
