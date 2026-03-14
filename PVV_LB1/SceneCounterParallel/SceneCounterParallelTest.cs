using FFMediaToolkit.Decoding;
using FFMediaToolkit.Graphics;
using PVV_LB1.ConsoleMonitor;
using PVV_LB1.ConsoleMonitor.MonitorSource;
using PVV_LB1.ConsoleMonitor.MonitorSource.LoadAdapter;
using SkiaSharp;
using System.Buffers;
using System.Drawing;
using System.Threading.Channels;

namespace PVV_LB1.SceneCounterParallel
{
    internal class SceneCounterParallelTest(LoadAndProgressMonitor monitor)
    {
        private readonly LoadAndProgressMonitor monitor = monitor;

        public void ReadTest(string name, string inputPath, TimeSpan start, int timeRange, int n, int tNum, CancellationTokenSource cts)
        {
            var monitorGroup = monitor.GetGroup(name);

            var progress = new ProgressSource("Read test progress");
            progress.Start();

            using var inputFile = MediaFile.Open(inputPath, new MediaOptions()
            {
                StreamsToLoad = MediaMode.Video,
                VideoPixelFormat = ImagePixelFormat.Bgr24
            });

            var frameSize = inputFile.Video.Info.FrameSize;
            int totalPixels = frameSize.Width * frameSize.Height;

            var framesToRead = timeRange * (int)Math.Round(inputFile.Video.Info.AvgFrameRate);
            progress.SetTarget(framesToRead);
            monitorGroup.AddSource(progress);

            using var pool = new SkBitmapPool(100, () => new SKBitmap(frameSize.Width, frameSize.Height));

            var binMap = new PixelToBinMap(n);

            try
            {
                SceneCounterParallelCore.ReadProcStep(inputFile.Video, new double[framesToRead][], pool, start, 0, framesToRead, tNum, binMap, progress, cts.Token);
            }
            catch (OperationCanceledException) { }
            finally
            {
                progress.Complete();
            }
        }

        public async Task RunThreadedTest(
            string name,
            string inputPath,
            TimeSpan start,
            int timeRange,
            int n,
            int numReaders,
            int numProcessors,
            CancellationTokenSource cts)
        {
            var monitorGroup = monitor.GetGroup(name);

            var progress = new ProgressSource($"Threaded to {numReaders}r, {numProcessors}p");
            progress.Start();
            LoadSource? readSrc = null;
            ISource[] readerSrcs = new ISource[numReaders];

            try
            {
                int frameCount;
                Size frameSize;
                int fps;
                using (var info = MediaFile.Open(inputPath, new MediaOptions { StreamsToLoad = MediaMode.Video }))
                {
                    var vi = info.Video.Info;
                    frameCount = vi.NumberOfFrames ?? throw new InvalidOperationException("Количество кадров неизвестно");
                    frameSize = vi.FrameSize;
                    fps = (int)Math.Round(vi.AvgFrameRate);
                }

                var channel = Channel.CreateBounded<(int FrameIndex, byte[] Pixels)>(
                    new BoundedChannelOptions(100)
                    {
                        FullMode = BoundedChannelFullMode.Wait,
                        SingleWriter = false,
                        SingleReader = false
                    });
                readSrc = new("Readed frames", new ChannelAdapter<(int FrameIndex, byte[] Pixels)>(channel, 100));
                monitorGroup.AddSource(readSrc);

                int bufferSize = frameSize.Width * frameSize.Height * 3;

                var readerTasks = new Task[numReaders];

                int framesToRead = Math.Min(timeRange * fps, frameCount);
                int chunkSize = (framesToRead + numReaders - 1) / numReaders;

                progress.SetTarget(framesToRead);
                monitorGroup.AddSource(progress);

                for (int i = 0; i < numReaders; i++)
                {
                    int startFrame = i * chunkSize;
                    int endFrame = Math.Min(startFrame + chunkSize, framesToRead);

                    var readProgress = new ProgressSource($"Reader {i}");
                    readProgress.SetTarget(endFrame - startFrame);
                    readProgress.Start();
                    readerSrcs[i] = readProgress;

                    var startTS = TimeSpan.FromSeconds(i * chunkSize / fps);

                    readerTasks[i] = Utils.WrapTask(
                        () => SceneCounterParallelCore.ReaderWorker(inputPath, startTS, startFrame, endFrame, channel.Writer, bufferSize, readProgress, cts.Token),
                        $"read {i}", 
                        cts);
                }

                foreach (var src in readerSrcs)
                {
                    monitorGroup.AddSource(src);
                }

                var processorTasks = new Task[numProcessors];

                var binMap = new PixelToBinMap(n);
                int pixelTotal = frameSize.Width * frameSize.Height;
                double[][] outHist = new double[framesToRead][];

                for (int i = 0; i < numProcessors; i++)
                {
                    processorTasks[i] = Utils.WrapTask(
                        () => SceneCounterParallelCore.ProcessorWorker(channel.Reader, outHist, bufferSize, binMap, pixelTotal, progress, cts.Token), 
                        $"proc {i}", 
                        cts);
                }

                await Task.WhenAll(readerTasks);

                channel.Writer.Complete();

                await Task.WhenAll(processorTasks);
            }
            catch (OperationCanceledException) { }
            finally
            {
                if (readSrc is not null) monitorGroup.RemoveSource(readSrc);
                foreach (var src in readerSrcs)
                {
                    if (src is not null) monitorGroup.RemoveSource(src);
                }
                progress.Complete();
            }
        }
    }
}
