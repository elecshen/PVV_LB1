using FFMediaToolkit.Decoding;
using FFMediaToolkit.Encoding;
using PVV_LB1.Monitoring;
using PVV_LB1.SceneCounterParallel.Options;
using SkiaSharp;
using System.Buffers;
using System.Diagnostics;
using System.Threading.Channels;
namespace PVV_LB1.SceneCounterParallel
{
    internal class SceneCounterParallelCore
    {
        public static async Task Reader(
            MediaFile file,
            ChannelWriter<(int, byte[])> writer,
            FileMultiThreadSceneCounterOptions opt,
            ProgressControls progress,
            CancellationToken ct)
        {
            progress.Start();

            var bufferSize = opt.BufferSize;
            byte[] buffer = ArrayPool<byte>.Shared.Rent(bufferSize);
            try
            {
                if (!file.Video.TryGetFrame(opt.StartOffset, buffer.AsSpan(0, bufferSize))) return;

                int currentFrame = 1;
                int endFrame = opt.FramesToRead + 1;
                do
                {
                    if (ct.IsCancellationRequested) return;

                    await writer.WriteAsync((currentFrame, buffer), ct);
                    buffer = ArrayPool<byte>.Shared.Rent(bufferSize);

                    currentFrame++;
                    progress.Increment();
                } while (currentFrame < endFrame && file.Video.TryGetNextFrame(buffer.AsSpan(0, bufferSize)));
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
                progress.Stop();
            }
        }

        public static async Task ReaderWorker(
            ChannelWriter<(int, byte[])> writer,
            OneChunkReadWorkerOptions opt,
            ProgressControls progress,
            CancellationToken ct)
        {
            progress.Start();

            using var file = MediaFile.Open(opt.InputPath, new MediaOptions
            {
                StreamsToLoad = MediaMode.Video,
                VideoPixelFormat = opt.PixelFormat,
                DecoderThreads = 8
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
                    progress.Increment();
                } while (currentFrame < endFrame && file.Video.TryGetNextFrame(buffer.AsSpan(0, bufferSize)));
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
                progress.Stop();
            }
        }

        public static async Task Processor(
            ChannelReader<(int FrameIndex, byte[] Pixels)> reader,
            ChannelWriter<(int, byte[])> writer,
            double[][] frameVectors,
            FileMultiThreadSceneCounterOptions opt,
            ProgressControls progress,
            CancellationToken ct)
        {
            progress.Start();

            var bufferSize = opt.BufferSize;
            var (R, G, B) = PixelToBinMap.CreateMapArrays(opt.N);
            var pixelsTotal = opt.PixelsTotal;
            int vecSize = opt.N * 3;

            try
            {
                while (await reader.WaitToReadAsync(ct))
                {
                    while (reader.TryRead(out var item))
                    {
                        var (frameIndex, pixels) = item;

                        int[] vector = new int[vecSize];

                        unsafe
                        {
                            fixed (byte* p = pixels)
                            {
                                for (int i = 0; i < bufferSize; i += 4)
                                {
                                    byte b = p[i];
                                    byte g = p[i + 1];
                                    byte r = p[i + 2];

                                    vector[R[r]]++;
                                    vector[G[g]]++;
                                    vector[B[b]]++;
                                }
                            }
                        }

                        frameVectors[frameIndex] = [.. vector.Select(h => (double)h / pixelsTotal)];
                        await writer.WriteAsync(item, ct);

                        progress.Increment();
                    }
                }
            }
            finally
            {
                progress.Stop();
            }
        }

        public static async Task ProcessorWorker(
            ChannelReader<(int FrameIndex, byte[] Pixels)> reader,
            FrameMetaData[] frameVecs,
            ProcWorkerOptions opt,
            ProgressControls progress,
            CancellationToken ct)
        {
            progress.Start();

            var bufferSize = opt.BufferSize;
            var binMap = opt.BinMap;
            var pixelTotal = opt.PixelTotal;

            try
            {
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
                                for (int i = 0; i < bufferSize; i += 4)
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

                        progress.Increment();

                        ArrayPool<byte>.Shared.Return(pixels);
                    }
                }
            }
            finally
            {
                progress.Stop();
            }
        }

        private static double ComputeDistance(double[] prev, double[] cur)
        {
            double res = 0;
            for (int i = 0; i < prev.Length; i++)
            {
                res += Math.Abs(prev[i] - cur[i]);
            }
            return res;
        }

        public static void CompareFrames(FrameMetaData[] frameVecs, double threshold)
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
            }
        }

        public static async Task Writer(
            ChannelReader<(int FrameIndex, byte[] Pixels)> reader,
            double[][] frameVectors,
            FileMultiThreadSceneCounterOptions opt,
            ProgressControls progress,
            CancellationToken ct)
        {
            progress.Start();

            try
            {
                using var outputFile = MediaBuilder
                    .CreateContainer(opt.OutputPath)
                    .WithVideo(opt.EncoderSettings)
                    .Create();

                var bitmapInfo = new SKImageInfo(opt.FrameSize.Width, opt.FrameSize.Height, SKColorType.Bgra8888, SKAlphaType.Opaque);
                using var bitmap = new SKBitmap();
                int currentFrame = 1;
                int currentScene = 0;
                double distance;
                var threshold = opt.Threshold;

                var pending = new SortedDictionary<int, byte[]>();
                byte[]? pixels;

                while (await reader.WaitToReadAsync(ct))
                {
                    while (reader.TryRead(out var item))
                    {
                        var (frameIndex, buffer) = item;
                        if (frameIndex == currentFrame)
                        {
                            pixels = buffer;
                            do
                            {
                                distance = ComputeDistance(frameVectors[currentFrame - 1], frameVectors[currentFrame]);
                                if (distance > threshold)
                                    currentScene++;
                                unsafe
                                {
                                    fixed (byte* p = pixels)
                                    {
                                        bitmap.InstallPixels(bitmapInfo, (IntPtr)p);

                                        using var canvas = new SKCanvas(bitmap);
                                        opt.TextDrawer.Draw(canvas, currentScene, distance);
                                        opt.HistDrawer?.Draw(canvas, frameVectors[currentFrame]);
                                        opt.LinearDrawer?.SetValue(currentFrame, distance);
                                        opt.LinearDrawer?.Draw(canvas);
                                    }
                                }

                                outputFile.Video.AddFrame(new(pixels, opt.PixelFormat, opt.FrameSize));
                                ArrayPool<byte>.Shared.Return(pixels);
                                currentFrame++;
                                progress.Increment();
                            } while (pending.TryGetValue(currentFrame, out pixels));
                        }
                        else
                        {
                            pending[frameIndex] = buffer;
                        }
                    }
                }
            }
            finally
            {
                progress.Stop();
            }
        }

        public static void RewriteWorker(
            FrameMetaData[] frameVecs,
            RewriteWorketOptions opt,
            ProgressControls progress,
            CancellationToken ct)
        {
            progress.Start();

            try
            {
                using var file = MediaFile.Open(opt.InputPath, new MediaOptions
                {
                    StreamsToLoad = MediaMode.Video,
                    VideoPixelFormat = opt.PixelFormat,
                    DecoderThreads = 16
                });

                using var outputFile = MediaBuilder
                    .CreateContainer(opt.OutputPath)
                    .WithVideo(opt.EncoderSettings)
                    .Create();

                using var bitmap = new SKBitmap(opt.FrameSize.Width, opt.FrameSize.Height, SKColorType.Bgra8888, SKAlphaType.Opaque);

                if (!file.Video.TryGetFrame(opt.ChunkStartTS, bitmap.GetPixelSpan())) return;

                int currentFrame = opt.ChunkStartFrame;
                int endFrame = opt.ChunkEndFrame;
                do
                {
                    if (ct.IsCancellationRequested) return;

                    using var canvas = new SKCanvas(bitmap);
                    opt.TextDrawer.Draw(canvas, frameVecs[currentFrame].SceneIndex, frameVecs[currentFrame].Distance);
                    opt.HistDrawer?.Draw(canvas, frameVecs[currentFrame].Vector);
                    //opt.LinearDrawer?.Draw(canvas, frameVecs, currentFrame);

                    outputFile.Video.AddFrame(new(bitmap.GetPixelSpan(), opt.PixelFormat, opt.FrameSize));

                    currentFrame++;
                    progress.Increment();
                } while (currentFrame < endFrame && file.Video.TryGetNextFrame(bitmap.GetPixelSpan()));
            }
            finally
            {
                progress.Stop();
            }
        }

        public static async Task ConcatChunks(string folder, string outPath)
        {
            if (!Directory.Exists(folder))
                throw new DirectoryNotFoundException($"Папка не найдена: {folder}");

            var chunkFiles = Directory
                .GetFiles(folder)
                .OrderBy(f => f, StringComparer.Ordinal)
                .ToList();

            if (chunkFiles.Count == 0)
                throw new FileNotFoundException("Пустая директория c чанками");

            string concatListPath = Path.Combine(folder, "concat_list.txt");

            try
            {
                using (var writer = new StreamWriter(concatListPath))
                {
                    foreach (var file in chunkFiles)
                    {
                        string safePath = file.Replace("\\", "/").Replace("'", "'\\''");
                        writer.WriteLine($"file '{safePath}'");
                    }
                }

                string arguments = $"-f concat -safe 0 -i \"{concatListPath}\" -c copy -y \"{outPath}\"";

                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "ffmpeg",
                        Arguments = arguments,
                        UseShellExecute = false,
                        RedirectStandardError = true,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    }
                };

                process.Start();

                var output = process.StandardOutput.ReadToEndAsync();
                var errors = process.StandardError.ReadToEndAsync();

                process.WaitForExit();

                if (process.ExitCode != 0)
                {
                    string errorMsg = await errors;
                    string outputMsg = await output;
                    throw new Exception($"Ошибка ffmpeg:\n\n{errorMsg}\n\n{(!string.IsNullOrWhiteSpace(outputMsg) ? "Вывод:\n" + outputMsg : "")}");
                }
            }
            finally
            {
                if (File.Exists(concatListPath))
                    try { File.Delete(concatListPath); } catch { }
            }
        }
    }
}
