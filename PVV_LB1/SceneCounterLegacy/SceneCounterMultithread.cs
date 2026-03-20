using FFMediaToolkit.Decoding;
using FFMediaToolkit.Graphics;
using PVV_LB1.ConsoleMonitor;
using PVV_LB1.ConsoleMonitor.MonitorSource;
using PVV_LB1.ConsoleMonitor.MonitorSource.LoadAdapter;
using PVV_LB1.Drawer;
using SkiaSharp;
using System.Collections.Concurrent;

namespace PVV_LB1.SceneCounter
{
    internal class SceneCounterMultithread(LoadAndProgressMonitor monitor)
    {
        private readonly int boundedCapacity = 100;
        private readonly LoadAndProgressMonitor monitor = monitor;

        public async Task Run(string name, string inputPath, string outputPath, int n, double threshold, int start, int timeRange, CancellationTokenSource cts)
        {
            var monitorGroup = monitor.GetGroup(name);

            var progress = new ProgressSource("Progress");
            progress.Start();

            using var inputFile = MediaFile.Open(inputPath, new MediaOptions()
            {
                StreamsToLoad = MediaMode.Video,
                VideoPixelFormat = ImagePixelFormat.Bgra32
            });

            var frameSize = inputFile.Video.Info.FrameSize;
            int totalPixels = frameSize.Width * frameSize.Height;

            var framesToRead = timeRange * (int)Math.Round(inputFile.Video.Info.AvgFrameRate);
            progress.SetTarget(framesToRead);

            using var pool = new SkBitmapPool(100, () => new SKBitmap(frameSize.Width, frameSize.Height));

            using var readQueue = new BlockingCollection<SceneCounterCore.FrameData>(boundedCapacity: boundedCapacity);
            using var histQueue = new BlockingCollection<SceneCounterCore.FrameData>(boundedCapacity: boundedCapacity);
            using var compareQueue = new BlockingCollection<SceneCounterCore.FrameData>(boundedCapacity: boundedCapacity);
            using var drawQueue = new BlockingCollection<SceneCounterCore.FrameData>(boundedCapacity: boundedCapacity);

            ISource[] sources = [
                new LoadSource("Readed frames", new BlockingCollectionAdapter<SceneCounterCore.FrameData>(readQueue)),
                new LoadSource("Processed frames", new BlockingCollectionAdapter<SceneCounterCore.FrameData>(histQueue)),
                new LoadSource("Compared frames", new BlockingCollectionAdapter<SceneCounterCore.FrameData>(compareQueue)),
                new LoadSource("Drawed frames", new BlockingCollectionAdapter<SceneCounterCore.FrameData>(drawQueue)),
                new LoadSource("Bitmap pool", new BitmapPoolAdapter(pool))
            ];

            foreach (var src in sources)
            {
                monitorGroup.AddSource(src);
            }

            monitorGroup.AddSource(progress);

            try
            {

                var readStep = SceneCounterCore.WrapTask(() => SceneCounterCore.RunReadStep(inputFile.Video, readQueue, pool, start, framesToRead, cts.Token), "ReadStep", cts);

                var binMap = new SceneCounterCore.PixelToBinMap(n);
                var processorTasks = Enumerable.Range(0, 2).Select(_ => SceneCounterCore.WrapTask(() => SceneCounterCore.RunProcessStep(readQueue, histQueue, binMap, totalPixels, cts.Token), "ProcessStep", cts)).ToArray();
                //var processStep = SceneCounterCore.WrapTask(() => SceneCounterCore.RunProcessStep(readQueue, histQueue, binMap, totalPixels, cts.Token), "ProcessStep", cts);

                var compareStep = SceneCounterCore.WrapTask(() => SceneCounterCore.RunCompareStep(histQueue, compareQueue, threshold, cts.Token), "CompareStep", cts);

                SceneTextDrawer textDrawer = new(new() { FrameSize = frameSize });
                HistGraphDrawer? histDrawer = new(n, new() { Anchor = DrawerAnchor.TopRight, FrameSize = frameSize, XMargin = 10f, YMargin = 10f });
                LinearGraphDrawer? linearDrawer = new(framesToRead, (float)threshold, new() { Anchor = DrawerAnchor.BottomRight, FrameSize = frameSize, XMargin = 10f });
                var drawStep = SceneCounterCore.WrapTask(() => SceneCounterCore.RunDrawStep(compareQueue, drawQueue, textDrawer, histDrawer, linearDrawer, cts.Token), "DrawStep", cts);

                var saveStep = SceneCounterCore.WrapTask(() => SceneCounterCore.RunSaveStep(drawQueue, outputPath, (int)inputFile.Video.Info.AvgFrameRate, frameSize, pool, progress, cts.Token), "SaveStep", cts);

                await readStep;
                readQueue.CompleteAdding();
                await Task.WhenAll(processorTasks);
                //await processStep;
                histQueue.CompleteAdding();
                await compareStep;
                compareQueue.CompleteAdding();
                await drawStep;
                drawQueue.CompleteAdding();
                await saveStep;

            } catch (OperationCanceledException) { }
            finally
            {
                progress.Complete();

                foreach (var src in sources)
                {
                    monitorGroup.RemoveSource(src);
                }
            }

            cts.Token.ThrowIfCancellationRequested();
        }
    }
}
