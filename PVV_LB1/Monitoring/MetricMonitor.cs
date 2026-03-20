using PVV_LB1.Monitoring.Source;
using System.Text;

namespace PVV_LB1.Monitoring
{
    public class MetricMonitor : IDisposable
    {
        private readonly List<SourceGroup> _groups = []; // порядок добавления важен
        private readonly TimeSpan _tickInterval;
        private readonly bool _enableConsole;
        private readonly int _consoleUpdateEveryTicks;
        private readonly int _maxGroupsToShow;
        private readonly string _metricDirectory;

        private readonly CancellationTokenSource _cts = new();
        private readonly Task _mainLoop;
        private int _tickCounter;

        private readonly Lock _drawLock = new();
        private int _lastLineCount;

        public MetricMonitor(
            TimeSpan tickInterval,
            bool enableConsole = true,
            int consoleUpdateEveryTicks = 1,
            int maxGroupsToShow = 9999,
            string baseDirectory = "metrics")
        {
            _tickInterval = tickInterval > TimeSpan.Zero ? tickInterval : TimeSpan.FromMilliseconds(100);
            _enableConsole = enableConsole;
            _consoleUpdateEveryTicks = Math.Max(1, consoleUpdateEveryTicks);
            _maxGroupsToShow = Math.Max(1, maxGroupsToShow);
            var folderName = $"metrics_{DateTime.Now:yyyyMMdd_HHmmss}";
            var fullPath = Path.Combine(baseDirectory, folderName);
            _metricDirectory = fullPath;

            _mainLoop = Task.Run(MainLoopAsync);
        }

        /// <summary>Получить существующую группу или создать новую</summary>
        public SourceGroup GetOrCreateGroup(string groupName)
        {
            lock (_drawLock)
            {
                var group = _groups.FirstOrDefault(g => g.Name == groupName);
                if (group != null) return group;

                group = new SourceGroup(groupName);
                _groups.Add(group);
                return group;
            }
        }

        private async Task MainLoopAsync()
        {
            while (!_cts.IsCancellationRequested)
            {
                try
                {
                    Tick();
                }
                catch { /* не падаем */ }

                await Task.Delay(_tickInterval, _cts.Token).ConfigureAwait(false);
            }
        }

        private void Tick()
        {
            _tickCounter++;

            foreach (var group in _groups)
            {
                foreach (var source in group.GetSources())
                {
                    source.TimeSeriesModule?.CollectMetric();
                }
            }

            if (_enableConsole && (_tickCounter % _consoleUpdateEveryTicks == 0))
            {
                DrawConsole();
            }
        }

        private void DrawConsole()
        {
            var sb = new StringBuilder(8192);
            int width = Math.Max(80, Console.WindowWidth - 4);
            int lines = 0;

            var groupsToShow = _groups.TakeLast(_maxGroupsToShow);

            foreach (var group in groupsToShow)
            {
                sb.AppendLine($"═══ {group.Name} ═══".PadRight(width, '═'));
                lines++;

                foreach (var source in group.GetSources())
                {
                    if (source.LoggerModule != null)
                    {
                        foreach (var line in source.LoggerModule.GetConsoleLines(width))
                        {
                            sb.AppendLine(line);
                            lines++;
                        }
                    }
                }

                sb.AppendLine(new string(' ', width));
                lines++;
            }

            string output = sb.ToString();

            lock (_drawLock)
            {
                Console.SetCursorPosition(0, 0);
                Console.Out.Write(output);

                // Очистка старых строк
                int toClear = _lastLineCount - lines;
                if (toClear > 0)
                {
                    string blank = new string(' ', width) + "\n";
                    for (int i = 0; i < toClear; i++)
                        Console.Out.Write(blank);
                }

                _lastLineCount = lines;
            }
        }

        /// <summary>Сохранить все постоянные метрики</summary>
        public void SaveAll()
        {
            if (!Directory.Exists(_metricDirectory))
                Directory.CreateDirectory(_metricDirectory);

            var logPath = Path.Combine(_metricDirectory, "log.txt");

            using var logWriter = new StreamWriter(logPath, false, Encoding.UTF8);
            var sourcesToRemove = new List<(SourceGroup Group, IMetricSource Source)>();

            foreach (var group in _groups)
            {
                foreach (var source in group.GetPermanentSources())
                {
                    // Прогресс → log.txt
                    if (source.ProgressModule != null)
                    {
                        string line = source.ProgressModule.GetFileLogLine();
                        logWriter.WriteLine($"{group.Name} | {source.Name} | {line}");
                    }

                    // Временной ряд → отдельный CSV
                    if (source.TimeSeriesModule != null)
                    {
                        var csvPath = Path.Combine(_metricDirectory, $"{SanitizeFileName($"{group.Name}__{source.Name}")}.csv");
                        using var csvWriter = new StreamWriter(csvPath, false, Encoding.UTF8);
                        foreach (var csvLine in source.TimeSeriesModule.GetCsvLines())
                            csvWriter.WriteLine(csvLine);

                        sourcesToRemove.Add((group, source));
                    }
                }
            }

            foreach (var (group, source) in sourcesToRemove)
            {
                group.RemoveSource(source);

                if (source is IDisposable disp)
                    disp.Dispose();
            }
        }

        private static string SanitizeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name;
        }

        public void Dispose()
        {
            _cts.Cancel();
            try { _mainLoop.Wait(500); } catch { }
            if (Directory.Exists(_metricDirectory) && !Directory.EnumerateFileSystemEntries(_metricDirectory).Any())
            {
                Directory.Delete(_metricDirectory, false);
            }
            _cts.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
