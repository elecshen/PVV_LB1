using FFMediaToolkit.Decoding;
using FFMediaToolkit.Graphics;
using PVV_LB1.Monitoring.Source;
using PVV_LB1.SceneCounterParallel.Options;
using System.Buffers;
using System.Threading.Channels;
namespace PVV_LB1.SceneCounterParallel
{
    internal class SceneCounterParallelCore
    {
        public static async Task DChunkedReaderWorker(
            ChannelReader<(TimeSpan startTS, int startFrame, int endFrame)> reader,
            ChannelWriter<(int, byte[])> writer,
            ReadWorkerOptions opt,
            ProgressSource progress,
            CancellationToken ct)
        {
            progress.ProgressModule.StartTiming();

            using var file = MediaFile.Open(opt.InputPath, new MediaOptions
            {
                StreamsToLoad = MediaMode.Video,
                VideoPixelFormat = opt.PixelFormat
            });

            var bufferSize = opt.BufferSize;
            byte[] buffer = ArrayPool<byte>.Shared.Rent(bufferSize);
            try
            {
                while (await reader.WaitToReadAsync(ct))
                {
                    while (reader.TryRead(out var item))
                    {
                        var (startTS, currentFrame, endFrame) = item;

                        if (!file.Video.TryGetFrame(startTS, buffer.AsSpan(0, bufferSize))) return;

                        do
                        {
                            if (ct.IsCancellationRequested) return;

                            await writer.WriteAsync((currentFrame, buffer), ct);
                            buffer = ArrayPool<byte>.Shared.Rent(bufferSize);

                            currentFrame++;
                            progress.ProgressModule.Increment();
                        } while (currentFrame < endFrame && file.Video.TryGetNextFrame(buffer.AsSpan(0, bufferSize)));
                    }
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
                progress.ProgressModule.StopTiming();
            }
        }

        public static async Task ReaderWorker(
            ChannelWriter<(int, byte[])> writer,
            OneChunkReadWorkerOptions opt,
            ProgressSource progress,
            CancellationToken ct)
        {
            progress.ProgressModule.StartTiming();

            using var file = MediaFile.Open(opt.InputPath, new MediaOptions
            {
                StreamsToLoad = MediaMode.Video,
                VideoPixelFormat = opt.PixelFormat
            });

            var bufferSize = opt.BufferSize;
            byte[] buffer = ArrayPool<byte>.Shared.Rent(bufferSize);
            try
            {
                if (!file.Video.TryGetFrame(opt.ChunkStartTS, buffer.AsSpan(0, bufferSize))) return;

                int currentFrame = opt.ChunkStartFrame;
                int endFrame = opt.ChunkEndFrame;
                do
                {
                    if (ct.IsCancellationRequested) return;

                    await writer.WriteAsync((currentFrame, buffer), ct);
                    buffer = ArrayPool<byte>.Shared.Rent(bufferSize);

                    currentFrame++;
                    progress.ProgressModule.Increment();
                } while (currentFrame < endFrame && file.Video.TryGetNextFrame(buffer.AsSpan(0, bufferSize)));
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
                progress.ProgressModule.StopTiming();
            }
        }

        public static async Task ProcessorWorker(
            ChannelReader<(int FrameIndex, byte[] Pixels)> reader,
            double[][] outHist,
            ProcWorkerOptions opt,
            ProgressSource progress,
            CancellationToken ct)
        {
            var bufferSize = opt.BufferSize;
            var binMap = opt.BinMap;
            var pixelTotal = opt.PixelTotal;

            while (await reader.WaitToReadAsync(ct))
            {
                while (reader.TryRead(out var item))
                {
                    var (frameIndex, pixels) = item;

                    int[] histogram = new int[256];

                    unsafe
                    {
                        fixed (byte* p = pixels)
                        {
                            for (int i = 0; i < bufferSize; i += 3)
                            {
                                byte b = p[i];
                                byte g = p[i + 1];
                                byte r = p[i + 2];

                                histogram[binMap.R[r]]++;
                                histogram[binMap.G[g]]++;
                                histogram[binMap.B[b]]++;
                            }
                        }
                    }

                    outHist[frameIndex] = [.. histogram.Select(h => (double)h / pixelTotal)];

                    progress.ProgressModule.Increment();

                    ArrayPool<byte>.Shared.Return(pixels);
                }
            }
        }
    }
}
