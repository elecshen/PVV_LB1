using PVV_LB1.ConsoleMonitor.MonitorSource;

namespace PVV_LB1.ConsoleMonitor
{
    // Класс группы источников
    public class SourceGroup(string name)
    {
        public string Name { get; } = name ?? throw new ArgumentNullException(nameof(name)); 
        private readonly List<ISource> _sources = [];
        private readonly Lock _lock = new();

        public void AddSource(ISource source)
        {
            ArgumentNullException.ThrowIfNull(source);
            lock (_lock) _sources.Add(source);
        }
        public bool RemoveSource(ISource source)
        {
            if (source == null) return false;
            lock (_lock)
            {
                bool removed = _sources.Remove(source);
                return removed;
            }
        }

        public IReadOnlyList<ISource> GetSources()
        {
            lock (_lock) return _sources.AsReadOnly();
        }
    }
}