using FFMediaToolkit;
using FFMediaToolkit.Decoding;
using FFMediaToolkit.Encoding;
using FFMediaToolkit.Graphics;
using PVV_LB1;
using SkiaSharp;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;

internal class Program
{
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetProcessAffinityMask(IntPtr hProcess, IntPtr dwProcessAffinityMask);

    static private void SetActiveCores(int coresNum)
    {
        Process currentProcess = Process.GetCurrentProcess();
        int affinityMask = (1 << coresNum) - 1;
        IntPtr affinityMaskPtr = new(affinityMask);
        if (!SetProcessAffinityMask(currentProcess.Handle, affinityMaskPtr))
        {
            throw new Exception("Не удалось установить маску процессора. Ошибка: " + Marshal.GetLastWin32Error());
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    static extern uint SetThreadExecutionState(uint esFlags);
    const uint ES_CONTINUOUS = 0x80000000;
    const uint ES_SYSTEM_REQUIRED = 0x00000001;

    private static async Task Main(string[] args)
    {
        SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED);
        FFmpegLoader.FFmpegPath = @"D:\source\repos\PVV_LB1\PVV_LB1\ffmpeg_dll";

        var settings = new
        {
            inputPath = "D:\\pvv_lb1_data\\input\\",
            outPath = "D:\\pvv_lb1_data\\output\\testres\\",
            n = 10,
            threshold = 0.3
        };

        string[] fileNames = [/*"1440p_60fps.mp4", "1080p_60fps.mp4", "720p_60fps.mp4", */"2160p_60fps.mp4"]; 
        foreach (var name in fileNames)
        {
            string tInput = settings.inputPath + name, tOutput = settings.outPath + name;
            for (int i = 1; i <= 16; i <<= 1)
            {
                await RunTest($"t{i:D2}_{name}", i, tInput, tOutput, settings.n, settings.threshold);
            }
        }

        foreach (var (Key, Value) in Profiler._profiles)
        {
            Console.WriteLine($"\nStepName: {Key}");
            foreach (var t in Value)
            {
                Console.WriteLine(t);
            }
        }

        async Task RunTest(string name, int threadsCount, string inputPath, string outputPath, int n, double threshold)
        {
            SetActiveCores(threadsCount);

            outputPath += $"\\{name}";
            Directory.CreateDirectory(outputPath);
            

            for (int i = 0; i < 5; i++)
            {
                using (Profiler.Step(name))
                {
                    await Task.WhenAll(
                        ProcessVideoAsync(inputPath, outputPath + "\\out1.mp4", 10, 0.3, 25, 30),
                        ProcessVideoAsync(inputPath, outputPath + "\\out2.mp4", 10, 0.3, 42, 60),
                        ProcessVideoAsync(inputPath, outputPath + "\\out3.mp4", 10, 0.3, 0, 120));
                }
            }
            Console.WriteLine($"Файл {name} протестирован на {threadsCount} потоках");
        }

        async Task ProcessVideoAsync(string inputPath, string outputPath, int n, double threshold, int start, int timeRange)
        {
            using var cts = new CancellationTokenSource();

            async Task WrapTask(Action taskFunc, string name)
            {
                await Task.Run(async () =>
                {
                    try
                    {
                        taskFunc();
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        Console.WriteLine($"Error in {name}: {ex.Message}");
                        cts.Cancel();
                        throw;
                    }
                });
            }

            var readQueue = new BlockingCollection<FrameData>(boundedCapacity: 100);
            var histQueue = new BlockingCollection<FrameData>(boundedCapacity: 100);
            var compareQueue = new BlockingCollection<FrameData>(boundedCapacity: 100);
            var annotateQueue = new BlockingCollection<FrameData>(boundedCapacity: 100);

            using var inputFile = MediaFile.Open(inputPath, new MediaOptions()
            {
                StreamsToLoad = MediaMode.Video,
                VideoPixelFormat = ImagePixelFormat.Bgra32
            });

            int histStep = 256 / n;
            var frameSize = inputFile.Video.Info.FrameSize;
            int totalPixels = frameSize.Width * frameSize.Height;

            using var pool = new SkBitmapPool(100, () => new SKBitmap(frameSize.Width, frameSize.Height));

            var readTask = WrapTask(() => ReadFrames(inputFile.Video, readQueue, pool, start, timeRange, cts.Token), "readTask");

            var processorTasks = Enumerable.Range(0, 2)
                .Select(_ => WrapTask(() => ProcessFrames(readQueue, histQueue, n, histStep, totalPixels, cts.Token), "processorTasks"))
                .ToArray();

            var comparatorTask = WrapTask(() =>
                CompareFramesAndCalcScene(histQueue, compareQueue, threshold, cts.Token), "comparatorTask");

            var annotateTasks = Enumerable.Range(0, 1)
                .Select(_ => WrapTask(() => AnnotateFrame(compareQueue, annotateQueue, cts.Token), "annotateTasks"))
                .ToArray();

            var saverTask = WrapTask(() =>
                SaveFrames(annotateQueue, outputPath, (int)inputFile.Video.Info.AvgFrameRate, frameSize, pool, cts.Token), "saverTask");

            await readTask;
            readQueue.CompleteAdding();
            await Task.WhenAll(processorTasks);
            histQueue.CompleteAdding();
            await comparatorTask;
            compareQueue.CompleteAdding();
            await Task.WhenAll(annotateTasks);
            annotateQueue.CompleteAdding();
            await saverTask;

            cts.Token.ThrowIfCancellationRequested();

            Console.WriteLine("Обработка завершена!");
        }

        void ReadFrames(
            VideoStream stream, 
            BlockingCollection<FrameData> outputQueue, 
            SkBitmapPool pool, 
            int start, 
            int timeRange,
            CancellationToken token)
        {
            var framesToRead = timeRange * (int)stream.Info.AvgFrameRate;

            int frameIndex = 0;
            var bitmap = pool.Get();

            if (!stream.TryGetFrame(new(0, 0, start), out _)) return;
            while (frameIndex < framesToRead && stream.TryGetNextFrame(bitmap.GetPixelSpan()))
            {
                if (token.IsCancellationRequested) return;

                var frameData = new FrameData()
                {
                    Index = frameIndex++,
                    Image = bitmap
                };
                outputQueue.Add(frameData, token);
                bitmap = pool.Get();
            }
            pool.Return(bitmap);
        }

        void ProcessFrames(
            BlockingCollection<FrameData> inputQueue,
            BlockingCollection<FrameData> outputQueue,
            int n,
            int histStep,
            int totalPixels,
            CancellationToken token)
        {
            int[] rBins = new int[256];
            int[] gBins = new int[256];
            int[] bBins = new int[256];
            for (int i = 0; i < 256; i++)
            {
                int bin = i / histStep;
                if (bin >= n) bin = n - 1;
                rBins[i] = bin;
                gBins[i] = n + bin;
                bBins[i] = 2 * n + bin;
            }

            foreach (var frameData in inputQueue.GetConsumingEnumerable(token))
            {
                frameData.histogram = ComputeHistogram(frameData.Image.GetPixelSpan());
                outputQueue.Add(frameData, token);
            }

            double[] ComputeHistogram(Span<byte> image)
            {
                double[] histogram = new double[3 * n];
                int offset = 0;
                for (int i = 0; i < totalPixels; i++)
                {
                    byte b = image[offset];
                    byte g = image[offset + 1];
                    byte r = image[offset + 2];

                    histogram[rBins[r]]++;
                    histogram[gBins[g]]++;
                    histogram[bBins[b]]++;

                    offset += 4;
                }

                for (int i = 0; i < histogram.Length; i++)
                {
                    histogram[i] /= totalPixels;
                }

                return histogram;
            }
        }

        void CompareFramesAndCalcScene(
            BlockingCollection<FrameData> inputQueue,
            BlockingCollection<FrameData> outputQueue,
            double threshold,
            CancellationToken token)
        {
            int currentScene = 1;
            FrameData previousFrame = inputQueue.Take(token);
            previousFrame.SceneIndex = currentScene;
            outputQueue.Add(previousFrame, token);

            foreach (var frameData in inputQueue.GetConsumingEnumerable(token))
            {
                double distance = ComputeDistance(previousFrame.histogram, frameData.histogram);
                if (distance > threshold)
                    currentScene++;
                frameData.SceneIndex = currentScene;
                frameData.Dis = distance;
                outputQueue.Add(frameData, token);
                previousFrame = frameData;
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

        void AnnotateFrame(
            BlockingCollection<FrameData> inputQueue,
            BlockingCollection<FrameData> outputQueue,
            CancellationToken token)
        {
            var paint = new SKPaint
            {
                Color = SKColors.Red,
                IsAntialias = true
            };
            var font = new SKFont
            {
                Size = 40
            };

            foreach (var frameData in inputQueue.GetConsumingEnumerable(token))
            {
                using var canvas = new SKCanvas(frameData.Image);
                canvas.DrawText($"Scene: {frameData.SceneIndex}, Dis: {frameData.Dis:F3}", 40, 60, font, paint);
                

                outputQueue.Add(frameData, token);
            }
        }

        void SaveFrames(
            BlockingCollection<FrameData> inputQueue,
            string outputPath,
            int fps,
            Size frameSize,
            SkBitmapPool pool,
            CancellationToken token)
        {
            var settings = new VideoEncoderSettings(
                frameSize.Width,
                frameSize.Height,
                fps,
                VideoCodec.H264);
            using var outputFile = MediaBuilder
                .CreateContainer(outputPath)
                .WithVideo(settings)
                .Create();

            foreach (var frame in inputQueue.GetConsumingEnumerable(token))
            {
                var modifiedImage = new ImageData(
                    frame.Image.GetPixelSpan(),
                    ImagePixelFormat.Bgra32,
                    frame.Image.Width,
                    frame.Image.Height);

                outputFile.Video.AddFrame(modifiedImage);
                pool.Return(frame.Image);
            }
        }
    }
}

class FrameData
{
    public int Index { get; set; }
    public required SKBitmap Image { get; set; }
    public double[] histogram;
    public int SceneIndex { get; set; }
    public double Dis { get; set; }
}