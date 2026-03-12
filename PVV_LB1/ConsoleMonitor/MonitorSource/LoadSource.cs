using PVV_LB1.ConsoleMonitor.MonitorSource.LoadAdapter;

namespace PVV_LB1.ConsoleMonitor.MonitorSource
{
    // Базовый класс для источника загрузки
    public class LoadSource(string name, ILoadAdapter adapter, int barWidth = 20) : ISource
    {
        public string Name { get; } = name ?? throw new ArgumentNullException(nameof(name));
        private readonly ILoadAdapter _adapter = adapter ?? throw new ArgumentNullException(nameof(adapter));
        private readonly int _barWidth = barWidth;

        public string GetDisplay(int availableWidth)
        {
            int current = _adapter.GetCurrent();
            int max = _adapter.GetMax();
            string loadInfo = max >= 0 ? $"{current}/{max}" : $"{current}/∞";

            double percentage = max > 0 ? (double)current / max : 0;
            int filled = (int)(percentage * _barWidth);
            string bar = new string('#', filled) + new string('-', _barWidth - filled);

            // Форматируем с фиксированной шириной, обрезаем если нужно
            string display = $"{Name}: [{bar}] {loadInfo} ({percentage:P0})";
            if (display.Length > availableWidth)
            {
                display = string.Concat(display.AsSpan(0, availableWidth - 3), "...");
            }
            else
            {
                display = display.PadRight(availableWidth);
            }
            return display;
        }
    }
}