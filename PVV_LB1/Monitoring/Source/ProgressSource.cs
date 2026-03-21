using PVV_LB1.Monitoring.Source.Modules;

namespace PVV_LB1.Monitoring.Source
{
    public class ProgressSource : IMetricSource
    {
        public string Name { get; }

        public IModuleProgress ProgressModule { get; }
        public IModuleLogger LoggerModule { get; }
        public IModuleTimeSeries? TimeSeriesModule => null;

        private readonly int _barWidth;

        public ProgressSource(string name, int barWidth = 10)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            _barWidth = barWidth;

            ProgressModule = new ProgressModuleImpl();
            LoggerModule = new ProgressLoggerModule(this);
        }

        private class ProgressModuleImpl : IModuleProgress
        {
            private int _current;
            private int _target;
            private DateTime? _start;
            private DateTime? _end;
            private readonly Lock _lock = new();

            public void SetTarget(int target)
            {
                ArgumentOutOfRangeException.ThrowIfNegative(target);
                _target = target;
            }

            public void Increment()
            {
                Increment(1);
            }

            public void Increment(int delta = 1)
            {
                Interlocked.Add(ref _current, delta);
            }

            public void StartTiming()
            {
                lock (_lock)
                {
                    if (!_start.HasValue)
                        _start = DateTime.UtcNow;
                    _end = null;
                }
            }

            public void StopTiming()
            {
                lock (_lock)
                {
                    if (_start.HasValue && !_end.HasValue)
                        _end = DateTime.UtcNow;
                }
            }

            public double GetSpeed()
            {
                lock (_lock)
                {
                    if (!_start.HasValue) return 0;
                    var elapsed = (_end ?? DateTime.UtcNow) - _start.Value;
                    if (elapsed.TotalSeconds < 0.01) return 0;
                    return _current / elapsed.TotalSeconds;
                }
            }

            public TimeSpan GetEstimatedTimeLeft()
            {
                lock (_lock)
                {
                    if (_target <= _current) return TimeSpan.Zero;
                    var speed = GetSpeed();
                    if (speed <= 0) return TimeSpan.MaxValue;
                    return TimeSpan.FromSeconds((_target - _current) / speed);
                }
            }

            public string GetFileLogLine()
            {
                lock (_lock)
                {
                    var elapsed = (_end ?? DateTime.UtcNow) - (_start ?? DateTime.UtcNow);
                    return $"current={_current}, target={_target}, elapsed={elapsed.TotalSeconds:F2}s, speed={GetSpeed():F2}/s";
                }
            }

            public (long Current, long Target, TimeSpan Elapsed) GetState()
            {
                lock (_lock)
                {
                    var elapsed = (_end ?? DateTime.UtcNow) - (_start ?? DateTime.UtcNow);
                    return (_current, _target, elapsed);
                }
            }
        }

        private class ProgressLoggerModule(ProgressSource parent) : IModuleLogger
        {
            private readonly ProgressSource _parent = parent;

            public IEnumerable<string> GetConsoleLines(int width)
            {
                var (current, target, elapsed) = ((ProgressModuleImpl)_parent.ProgressModule).GetState();

                string info = target > 0
                    ? $"{current:N0}/{target:N0}"
                    : $"{current:N0}/?";

                double pct = target > 0 ? (double)current / target : 0;
                int filled = (int)(pct * _parent._barWidth);
                string bar = new string('#', filled).PadRight(_parent._barWidth, '-');

                string basePart = $"{_parent.Name}: [{bar}] {info} ({pct:P0})";

                var eta = _parent.ProgressModule.GetEstimatedTimeLeft();
                string extra = $" Elapsed {elapsed:mm\\:ss}" + (eta == TimeSpan.MaxValue ? " (нет данных)" : $"  ETA {eta:mm\\:ss}  {_parent.ProgressModule.GetSpeed():F1}/с");

                string full = basePart + extra;
                yield return full.Length > width ? full[..(width - 3)] + "..." : full.PadRight(width);
            }
        }
    }
}
