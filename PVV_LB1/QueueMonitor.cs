using System.Collections.Concurrent;

namespace PVV_LB1
{
    internal class QueueMonitor<T> : IDisposable
    {
        private readonly Timer _timer;
        private readonly BlockingCollection<T>[] _queues;
        private readonly string[] _names;
        private readonly SkBitmapPool _pool;

        public QueueMonitor(SkBitmapPool pool, params (string Name, BlockingCollection<T> Queue)[] queues)
        {
            _names = [.. queues.Select(q => q.Name)];
            _queues = [.. queues.Select(q => q.Queue)];
            _timer = new Timer(UpdateDisplay, null, 0, 200);
            _pool = pool;
        }

        private void UpdateDisplay(object? state)
        {
            for (int i = 0; i < _queues.Length; i++)
            {
                Console.SetCursorPosition(0, i);
                int count = _queues[i].Count;
                int capacity = _queues[i].BoundedCapacity;

                string percent = capacity > 0 ? $"{count * 100 / capacity}%" : "";

                Console.Write($"{_names[i],15}: {count,3} {percent,4}");
            }
            Console.SetCursorPosition(0, _queues.Length);
            Console.WriteLine($"{"Пул",15}: rented - {_pool.RentedCount}, max - {_pool.MaxSize}");
        }

        public void Dispose()
        {
            _timer?.Dispose();
            Console.WriteLine();
        }
    }

}
