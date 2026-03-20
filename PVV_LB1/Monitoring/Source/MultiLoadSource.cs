using PVV_LB1.Monitoring.Source.Modules;
using PVV_LB1.Monitoring.Source.MultiAdapter;

namespace PVV_LB1.Monitoring.Source
{
    public class MultiLoadSource : IMetricSource, IDisposable
    {
        public string Name { get; }

        public IModuleProgress? ProgressModule => null;
        public IModuleLogger LoggerModule { get; }
        public IModuleTimeSeries TimeSeriesModule { get; }

        private readonly IMultiLoadAdapter _adapter;

        public MultiLoadSource(string name, IMultiLoadAdapter adapter)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            _adapter = adapter ?? throw new ArgumentNullException(nameof(adapter));

            TimeSeriesModule = new MultiLoadTimeSeriesModule(adapter);
            LoggerModule = new MultiLoadLoggerModule(this);
        }

        public void Dispose()
        {
            GC.SuppressFinalize(this);
            (_adapter as IDisposable)?.Dispose();
        }

        private class MultiLoadTimeSeriesModule(IMultiLoadAdapter adapter) : IModuleTimeSeries
        {
            private readonly IMultiLoadAdapter _adapter = adapter;
            private readonly List<(DateTime Time, int[] Values)> _history = [];

            public void CollectMetric()
            {
                int[] values = _adapter.GetCurrentValues();
                lock (_history)
                {
                    _history.Add((DateTime.UtcNow, values));
                }
            }

            public IEnumerable<string> GetCsvLines()
            {
                string[] names = _adapter.GetNames();
                yield return "Timestamp,Max," + string.Join(",", names);

                var max = _adapter.GetMaxValue();

                lock (_history)
                {
                    foreach (var (t, values) in _history)
                    {
                        var line = $"{t:yyyy-MM-dd HH:mm:ss.fff},{(max >= 0 ? max : "∞")}," +
                                   string.Join(",", values.Select(v => v.ToString()));
                        yield return line;
                    }
                }
            }

            public int[] GetLatest()
            {
                lock (_history)
                    return _history.Count > 0 ? _history[^1].Values : [];
            }
        }

        private class MultiLoadLoggerModule(MultiLoadSource parent) : IModuleLogger
        {
            private const int BarWidth = 20;
            private readonly MultiLoadSource _parent = parent;

            public IEnumerable<string> GetConsoleLines(int width)
            {
                var values = ((MultiLoadTimeSeriesModule)_parent.TimeSeriesModule).GetLatest();
                string sourceName = _parent.Name;
                string[] names = _parent._adapter.GetNames();
                int max = _parent._adapter.GetMaxValue();

                for (int i = 0; i < values.Length; i++)
                {
                    int val = values[i];
                    double pct = max > 0 ? (double)val / max : 0;

                    int filled = (int)(pct * BarWidth);
                    string bar = new string('#', filled).PadRight(BarWidth, '-');

                    string line = $"{sourceName}.{names[i]}: [{bar}] {val}/{max} ({pct:P0})";
                    yield return line.Length > width ? line[..(width - 3)] + "..." : line.PadRight(width);
                }
            }
        }
    }
}
