namespace PVV_LB1.ConsoleMonitor.MonitorSource
{
    // Класс для источника прогресса
    public class ProgressSource(string name, int barWidth = 20) : ISource
    {
        public string Name { get; } = name ?? throw new ArgumentNullException(nameof(name));
        private long _current = 0;
        private long _target = 0;
        private DateTime? _startTime;
        private DateTime? _endTime;
        private readonly int _barWidth = barWidth;

        public void Increment() => Interlocked.Increment(ref _current);

        public void SetCurrent(long value)
        {
            _current = value;
        }

        public void SetTarget(long value)
        {
            if (value <= 0) throw new ArgumentOutOfRangeException(nameof(value), "Target must be positive.");
            _target = value;
        }

        public void Start()
        {
            if (!_startTime.HasValue)
            {
                _startTime = DateTime.Now;
                _endTime = null;
            }
        }

        public void Complete()
        {
            if (_startTime.HasValue && !_endTime.HasValue)
            {
                _endTime = DateTime.Now;
            }
        }

        public TimeSpan GetElapsedTime()
        {
            if (!_startTime.HasValue) return TimeSpan.Zero;
            var end = _endTime ?? DateTime.Now;
            return end - _startTime.Value;
        }

        public double GetSpeed()
        {
            var elapsed = GetElapsedTime().TotalSeconds;
            long current = _current;
            return elapsed > 0 ? current / elapsed : 0;
        }

        private string GetETA()
        {
            long current = _current, target = _target;

            if (target <= 0) return "N/A";
            if (target <= current) return "00:00";
            var speed = GetSpeed();
            if (speed <= 0) return "N/A";
            var remainingSeconds = (target - current) / speed;
            return TimeSpan.FromSeconds(remainingSeconds).ToString(@"mm\:ss");
        }

        public string GetDisplay(int availableWidth)
        {
            long current = _current, target = _target;

            string progressInfo = target > 0 ? $"{current}/{target}" : $"{current}/?";

            double percentage = target > 0 ? (double)current / target : 0;
            int filled = (int)Math.Min(percentage * _barWidth, _barWidth);
            string bar = new string('#', filled) + new string('-', _barWidth - filled);

            string baseDisplay = $"{Name}: [{bar}] {progressInfo} ({percentage:P0})";

            string extraInfo = "";
            if (_startTime.HasValue)
            {
                var elapsed = GetElapsedTime();
                var speed = GetSpeed();
                var eta = GetETA();
                extraInfo = $" Elapsed: {elapsed:mm\\:ss\\.fff}, Speed: {speed:F2}/s, ETA: {eta}";
            }

            string fullDisplay = baseDisplay + extraInfo;

            if (fullDisplay.Length > availableWidth)
            {
                fullDisplay = string.Concat(fullDisplay.AsSpan(0, availableWidth - 3), "...");
            }
            else
            {
                fullDisplay = fullDisplay.PadRight(availableWidth);
            }
            return fullDisplay;
        }
    }
}