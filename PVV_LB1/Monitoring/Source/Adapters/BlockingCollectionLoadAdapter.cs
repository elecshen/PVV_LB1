using System.Collections.Concurrent;

namespace PVV_LB1.Monitoring.Source.Adapters
{
    public class BlockingCollectionLoadAdapter<T>(BlockingCollection<T> collection) : ILoadAdapter
    {
        private readonly BlockingCollection<T> _collection = collection ?? throw new ArgumentNullException(nameof(collection));

        public int GetCurrent() => _collection.Count;

        public int GetMax() => _collection.BoundedCapacity;
    }
}
