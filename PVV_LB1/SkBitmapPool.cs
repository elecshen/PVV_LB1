using SkiaSharp;
using System.Collections.Concurrent;

namespace PVV_LB1
{
    public sealed class SkBitmapPool(int maxSize, Func<SKBitmap> factory) : IDisposable
    {
        private readonly ConcurrentBag<SKBitmap> _available = [];
        private readonly SemaphoreSlim _semaphore = new(maxSize, maxSize);
        private readonly Func<SKBitmap> _factory = factory;
        private int _totalCreated;

        public int MaxSize { get; } = maxSize;
        public int AvailableCount => _semaphore.CurrentCount;
        public int RentedCount => MaxSize - _semaphore.CurrentCount;
        public int TotalCreated => _totalCreated;

        public SKBitmap Get()
        {
            _semaphore.Wait();

            if (_available.TryTake(out var bitmap))
                return bitmap;

            Interlocked.Increment(ref _totalCreated);
            return _factory();
        }

        public void Return(SKBitmap bitmap)
        {
            if (bitmap == null) return;

            _available.Add(bitmap);
            _semaphore.Release();
        }

        public void Dispose()
        {
            _semaphore.Dispose();
            while (_available.TryTake(out var bitmap))
                bitmap?.Dispose();
        }
    }
}