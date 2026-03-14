using PVV_LB1.ConsoleMonitor.MonitorSource;
using System.Text;

namespace PVV_LB1.ConsoleMonitor
{
    public class LoadAndProgressMonitor : IDisposable
    {
        private readonly List<SourceGroup> _groups = [];
        private readonly TimeSpan _updateInterval;
        private readonly CancellationTokenSource _cts = new();
        private Task? _updateTask;
        private int _lastLineCount = 0;

        public LoadAndProgressMonitor(TimeSpan updateInterval = default, bool showInConsole = true)
        {
            _updateInterval = updateInterval == default ? TimeSpan.FromSeconds(200) : updateInterval;
            if (showInConsole)
                StartUpdateLoop();
        }

        public SourceGroup GetGroup(string name)
        {
            var group = _groups.Find(x => x.Name == name);
            if (group == null)
            {
                group = new(name);
                _groups.Add(group);
            }
            return group;
        }

        private void StartUpdateLoop()
        {
            _updateTask = Task.Run(async () =>
            {
                try
                {
                    while (!_cts.IsCancellationRequested)
                    {
                        try
                        {
                            Draw();
                        }
                        finally
                        {
                            await Task.Delay(_updateInterval, _cts.Token);
                        }
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                }
            });
        }

        private void Draw()
        {
            StringBuilder sb = new(4096);

            int width = Math.Max(40, Console.WindowWidth - 4);
            int lineCount = 0;

            foreach (var group in _groups.TakeLast(4))
            {
                sb.AppendLine($"== {group.Name} ==".PadRight(width, '='));
                lineCount++;

                foreach (var src in group.GetSources())
                {
                    string line = src.GetDisplay(width);
                    sb.AppendLine(line);
                    lineCount++;
                }

                sb.AppendLine(new string(' ', width));
                lineCount++;
            }

            string newFrame = sb.ToString();

            Console.SetCursorPosition(0, 0);
            Console.Out.Write(newFrame);

            // Дописываем пустые строки, если стало меньше
            int toClear = _lastLineCount - lineCount;
            if (toClear > 0)
            {
                string blank = new string(' ', width) + "\n";
                for (int i = 0; i < toClear; i++)
                    Console.Out.Write(blank);
            }

            _lastLineCount = lineCount;
        }

        public void SaveProgressTimes(string filePath)
        {
            using var writer = new StreamWriter(filePath);
            foreach (var group in _groups)
            {
                foreach (var source in group.GetSources())
                {
                    if (source is ProgressSource ps)
                    {
                        var elapsed = ps.GetElapsedTime();
                        writer.WriteLine($"{group.Name};{ps.Name}:{elapsed.TotalSeconds:F3};Speed:{ps.GetSpeed():F2}");
                    }
                }
            }
        }

        public void Dispose()
        {
            _cts.Cancel();
            _updateTask?.Wait();
            _cts.Dispose();
        }
    }
}