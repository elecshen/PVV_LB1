namespace PVV_LB1.Monitoring.Source
{
    public class SourceGroup(string name)
    {
        public string Name { get; } = name ?? throw new ArgumentNullException(nameof(name));

        private readonly List<(IMetricSource Source, bool IsTemporary)> _sources = new();
        private readonly Lock _lock = new();

        /// <summary>Добавляет источник с указанием, временный он или постоянный</summary>
        public void AddSource(IMetricSource source, bool isTemporary = false)
        {
            ArgumentNullException.ThrowIfNull(source);
            lock (_lock)
                _sources.Add((source, isTemporary));
        }

        /// <summary>Возвращает все источники для чтения</summary>
        public IReadOnlyList<IMetricSource> GetSources()
        {
            lock (_lock)
                return [.. _sources.Select(x => x.Source)];
        }

        /// <summary>Удаляет все временные источники</summary>
        public void CleanupTemporarySources()
        {
            lock (_lock)
            {
                for (int i = _sources.Count - 1; i >= 0; i--)
                {
                    var entry = _sources[i];
                    if (entry.IsTemporary)
                    {
                        if (entry.Source is IDisposable disposable)
                        {
                            disposable.Dispose();
                        }
                        _sources.RemoveAt(i);
                    }
                }
            }
        }

        /// <summary>Возвращает только постоянные источники (для сохранения)</summary>
        public IReadOnlyList<IMetricSource> GetPermanentSources()
        {
            lock (_lock)
                return [.. _sources.Where(x => !x.IsTemporary).Select(x => x.Source)];
        }

        public bool RemoveSource(IMetricSource source)
        {
            lock (_lock)
            {
                int removedCount = _sources.RemoveAll(x => ReferenceEquals(x.Source, source));
                return removedCount > 0;
            }
        }
    }
}
