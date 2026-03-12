using FFMediaToolkit.Decoding;
using FFMediaToolkit.Encoding;
using FFMediaToolkit.Graphics;
using PVV_LB1.ConsoleMonitor.MonitorSource;
using PVV_LB1.Drawer;
using SkiaSharp;
using System.Collections.Concurrent;
using System.Drawing;

namespace PVV_LB1.SceneCounter
{
    internal class SceneCounterCore
    {
        public class FrameData
        {
            public int Index { get; set; }
            public required SKBitmap Image { get; set; }
            public double[] histogram { get; set; }
            public int SceneIndex { get; set; }
            public double Dis { get; set; }
        }

        public class PixelToBinMap
        {
            public readonly int[] R = new int[256];
            public readonly int[] G = new int[256];
            public readonly int[] B = new int[256];
            public readonly int BinCount;

            public PixelToBinMap(int n)
            {
                BinCount = n;
                int binSize = 256 / n;
                for (int i = 0; i < 256; i++)
                {
                    int bin = i / binSize;
                    if (bin >= n) bin = n - 1;
                    R[i] = bin;
                    G[i] = n + bin;
                    B[i] = 2 * n + bin;
                }
            }
        }

        static public async Task WrapTask(Action taskFunc, string name, CancellationTokenSource cts)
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

        static public void RunReadStep(
            VideoStream stream,
            BlockingCollection<FrameData> outputQueue,
            SkBitmapPool pool,
            int start,
            int framesToRead,
            CancellationToken token)
        {
            int frameIndex = 0;
            var bitmap = pool.Get();

            if (!stream.TryGetFrame(new(0, 0, start), bitmap.GetPixelSpan())) return;
            do
            {
                if (token.IsCancellationRequested) return;

                var frameData = new FrameData()
                {
                    Index = frameIndex++,
                    Image = bitmap
                };
                outputQueue.Add(frameData, token);
                bitmap = pool.Get();
            } while (frameIndex < framesToRead && stream.TryGetNextFrame(bitmap.GetPixelSpan()));
            pool.Return(bitmap);
        }

        static public void RunProcessStep(
            BlockingCollection<FrameData> inputQueue,
            BlockingCollection<FrameData> outputQueue,
            PixelToBinMap binMap,
            int totalPixels,
            CancellationToken token)
        {
            int histSize = 3 * binMap.BinCount;

            foreach (var frameData in inputQueue.GetConsumingEnumerable(token))
            {
                var histogram = new double[histSize];
                var image = frameData.Image.GetPixelSpan();
                int offset = 0;

                for (int i = 0; i < totalPixels; i++)
                {
                    byte b = image[offset];
                    byte g = image[offset + 1];
                    byte r = image[offset + 2];

                    histogram[binMap.R[r]]++;
                    histogram[binMap.G[g]]++;
                    histogram[binMap.B[b]]++;

                    offset += 4;
                }

                for (int i = 0; i < histogram.Length; i++)
                {
                    histogram[i] /= totalPixels;
                }

                frameData.histogram = histogram;
                outputQueue.Add(frameData, token);
            }
        }

        static public void RunCompareStep(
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

        static public void RunDrawStep(
            BlockingCollection<FrameData> inputQueue,
            BlockingCollection<FrameData> outputQueue,
            SceneTextDrawer textDrawer,
            HistGraphDrawer? histDrawer,
            LinearGraphDrawer? linearDrawer,
            CancellationToken token)
        {
            foreach (var frameData in inputQueue.GetConsumingEnumerable(token))
            {
                using var canvas = new SKCanvas(frameData.Image);
                textDrawer.Draw(canvas, frameData.SceneIndex, frameData.Dis);
                histDrawer?.Draw(canvas, frameData.histogram);
                linearDrawer?.SetValue(frameData.Index, frameData.Dis);
                linearDrawer?.Draw(canvas);

                outputQueue.Add(frameData, token);
            }
        }

        static public void RunSaveStep(
            BlockingCollection<FrameData> inputQueue,
            string outputPath,
            int fps,
            Size frameSize,
            SkBitmapPool pool,
            ProgressSource progress,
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

                progress.SetCurrent(frame.Index + 1);
            }
        }
    }
}
