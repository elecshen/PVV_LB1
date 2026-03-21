using FFMediaToolkit.Decoding;
using FFMediaToolkit.Encoding;
using PVV_LB1.Monitoring.Source;
using PVV_LB1.SceneCounterParallel.Options;
using SkiaSharp;
using System.Buffers;
using System.Threading.Channels;
namespace PVV_LB1.SceneCounterParallel
{
    internal class SceneCounterParallelCore
    {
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
            FrameMetaData[] frameVecs,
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

                    int[] vector = new int[256];

                    unsafe
                    {
                        fixed (byte* p = pixels)
                        {
                            for (int i = 0; i < bufferSize; i += 3)
                            {
                                byte b = p[i];
                                byte g = p[i + 1];
                                byte r = p[i + 2];

                                vector[binMap.R[r]]++;
                                vector[binMap.G[g]]++;
                                vector[binMap.B[b]]++;
                            }
                        }
                    }

                    frameVecs[frameIndex] = new([.. vector.Select(h => (double)h / pixelTotal)]);

                    progress.ProgressModule.Increment();

                    ArrayPool<byte>.Shared.Return(pixels);
                }
            }
        }

        public static void CompareFrames(FrameMetaData[] frameVecs, double threshold, ProgressSource progress)
        {
            progress.ProgressModule.StartTiming();

            try
            {
                int currentScene = 1;
                frameVecs[0].SceneIndex = currentScene;
                for (int i = 1; i < frameVecs.Length; i++)
                {
                    double distance = ComputeDistance(frameVecs[i - 1].Vector, frameVecs[i].Vector);
                    if (distance > threshold)
                        currentScene++;
                    frameVecs[i].SceneIndex = currentScene;
                    frameVecs[i].Distance = distance;

                    progress.ProgressModule.Increment();
                }
            }
            finally
            {
                progress.ProgressModule.StopTiming();
            }

            static double ComputeDistance(double[] prev, double[] cur)
            {
                double res = 0;
                for (int i = 0; i < prev.Length; i++)
                {
                    res += Math.Abs(prev[i] - cur[i]);
                }
                return res;
            }
        }

        public static void RewriteWorker(
            FrameMetaData[] frameVecs,
            RewriteWorketOptions opt,
            ProgressSource progress,
            CancellationToken ct)
        {
            progress.ProgressModule.StartTiming();

            using var file = MediaFile.Open(opt.InputPath, new MediaOptions
            {
                StreamsToLoad = MediaMode.Video,
                VideoPixelFormat = opt.PixelFormat
            });

            using var outputFile = MediaBuilder
                .CreateContainer(opt.OutputPath)
                .WithVideo(opt.EncoderSettings)
                .Create();

            using var bitmap = new SKBitmap(opt.FrameSize.Width, opt.FrameSize.Height);
            using var canvas = new SKCanvas(bitmap);
            try
            {
                if (!file.Video.TryGetFrame(opt.ChunkStartTS, bitmap.GetPixelSpan())) return;

                int currentFrame = opt.ChunkStartFrame;
                int endFrame = opt.ChunkEndFrame;
                do
                {
                    if (ct.IsCancellationRequested) return;

                    opt.TextDrawer.Draw(canvas, frameVecs[currentFrame].SceneIndex, frameVecs[currentFrame].Distance);
                    opt.HistDrawer?.Draw(canvas, frameVecs[currentFrame].Vector);

                    outputFile.Video.AddFrame(new(bitmap.GetPixelSpan(), opt.PixelFormat, opt.FrameSize));

                    currentFrame++;
                    progress.ProgressModule.Increment();
                } while (currentFrame < endFrame && file.Video.TryGetNextFrame(bitmap.GetPixelSpan()));
            }
            finally
            {
                progress.ProgressModule.StopTiming();
            }
        }
    }
}
