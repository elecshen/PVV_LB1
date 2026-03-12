using System.Collections.Concurrent;

namespace PVV_LB1
{
    internal class QueueMonitor<T> : IDisposable
    {
        private readonly Timer timer;
        private readonly BlockingCollection<T>[] queues;
        private readonly string[] names;
        private readonly SkBitmapPool pool;

        public QueueMonitor(SkBitmapPool pool, params (string Name, BlockingCollection<T> Queue)[] queues)
        {
            names = [.. queues.Select(q => q.Name)];
            this.queues = [.. queues.Select(q => q.Queue)];
            timer = new Timer(UpdateDisplay, null, 0, 200);
            this.pool = pool;
        }

        private void UpdateDisplay(object? state)
        {
            for (int i = 0; i < queues.Length; i++)
            {
                Console.SetCursorPosition(0, i);
                int count = queues[i].Count;
                int capacity = queues[i].BoundedCapacity;

                string percent = capacity > 0 ? $"{count * 100 / capacity}%" : "";

                Console.Write($"{names[i],15}: {count,3} {percent,4}");
            }
            Console.SetCursorPosition(0, queues.Length);
            Console.WriteLine($"{"Пул",15}: rented - {pool.RentedCount}, max - {pool.MaxSize}");
        }

        public void Dispose()
        {
            timer?.Dispose();
            Console.WriteLine();
        }
    }

}
