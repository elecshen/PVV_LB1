using System.Diagnostics;
using System.Runtime.Versioning;

namespace PVV_LB1.Monitoring.Source.Adapters
{
    [SupportedOSPlatform("windows")]
    public class CpuLoadAdapter : ILoadAdapter, IDisposable
    {
        private readonly PerformanceCounter _counter;
        private bool _disposed;

        public CpuLoadAdapter(int core)
        {
            var coreCount = Environment.ProcessorCount;

            if (core < 1 && core > coreCount) throw new ArgumentException("The core number is out of range", nameof(core));

            _counter = new PerformanceCounter(
                    "Processor",
                    "% Processor Time",
                    core.ToString(),
                    true);
            _counter.NextValue(); // прогрев
        }

        /// <summary>
        /// Возвращает среднюю загрузку по всем ядрам в процентах (0–100)
        /// </summary>
        public int GetCurrent()
        {
            if (_disposed) return 0;

            try
            {
                return (int)_counter.NextValue();
            }
            catch
            {
                // иногда может бросить исключение при высокой нагрузке
                return 100;
            }
        }

        public int GetMax() => 100;

        public void Dispose()
        {
            if (!_disposed)
            {
                GC.SuppressFinalize(this);
                _counter?.Dispose();
                _disposed = true;
            }
        }
    }
}
