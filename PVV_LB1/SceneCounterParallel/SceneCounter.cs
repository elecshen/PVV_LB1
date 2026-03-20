using FFMediaToolkit.Decoding;
using PVV_LB1.Monitoring;
using PVV_LB1.Monitoring.Source;
using PVV_LB1.Monitoring.Source.Adapters;
using PVV_LB1.Monitoring.Source.MultiAdapter;
using PVV_LB1.SceneCounterParallel.Options;
using System.Drawing;
using System.Threading.Channels;

namespace PVV_LB1.SceneCounterParallel
{
    internal class SceneCounter(MetricMonitor monitor)
    {
        private readonly MetricMonitor monitor = monitor;
        private const int readQueueSize = 100;

        //public async Task Run(string name, SceneCounterOptions opt, CancellationToken ct)
        //{
        //    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        //    var monitorGroup = monitor.GetOrCreateGroup(name);

        //    monitorGroup.AddSource(new MultiLoadSource($"CPU", new CpuMultiLoadAdapter(opt.TNum)));

        //    var progress = new ProgressSource($"Progress");
        //    monitorGroup.AddSource(progress);
        //    progress.ProgressModule.StartTiming();

        //    try
        //    {
        //        var (frameCount, frameSize, fps) = GetVideoInfo(opt.InputPath);

        //        #region Read and process frames
        //        var readOpt = new ReadWorkerOptions(opt.StartOffset, opt.TimeRangeInSeconds, frameCount, frameSize, fps);
        //        progress.ProgressModule.SetTarget(readOpt.FramesToRead);

        //        var channel = Channel.CreateBounded<(int FrameIndex, byte[] Pixels)>(
        //            new BoundedChannelOptions(readQueueSize)
        //            {
        //                FullMode = BoundedChannelFullMode.Wait,
        //                SingleWriter = false,
        //                SingleReader = false
        //            });
        //        monitorGroup.AddSource(new LoadSource("Readed frames", new ChannelAdapter<(int FrameIndex, byte[] Pixels)>(channel, readQueueSize)));
        //        #endregion
        //    }
        //    catch (OperationCanceledException) { }
        //    finally
        //    {
        //        monitorGroup.CleanupTemporarySources();

        //        progress.ProgressModule.StopTiming();
        //    }
        //}

        public static (int, Size, int) GetVideoInfo(string path)
        {
            using var info = MediaFile.Open(path, new MediaOptions { StreamsToLoad = MediaMode.Video });
            var vi = info.Video.Info;
            int frameCount = vi.NumberOfFrames ?? throw new InvalidOperationException("Количество кадров неизвестно");
            Size frameSize = vi.FrameSize;
            int fps = (int)Math.Round(vi.AvgFrameRate);
            return (frameCount, frameSize, fps);
        }

        public async Task RunThreadedTest(string name, SceneCounterOptions opt, CancellationToken ct)
        {
            var monitorGroup = monitor.GetOrCreateGroup(name);
            var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

            monitorGroup.AddSource(new MultiLoadSource($"CPU", new CpuMultiLoadAdapter(opt.TNum)), true);

            var progress = new ProgressSource($"Progress opt");
            monitorGroup.AddSource(progress);
            progress.ProgressModule.StartTiming();

            try
            {
                var (frameCount, frameSize, fps) = GetVideoInfo(opt.InputPath);
                var readOpt = new ReadWorkerOptions(opt, frameCount, frameSize, fps);
                progress.ProgressModule.SetTarget(readOpt.FramesToRead);

                var frameChannel = Channel.CreateBounded<(int FrameIndex, byte[] Pixels)>(
                    new BoundedChannelOptions(readQueueSize)
                    {
                        FullMode = BoundedChannelFullMode.Wait,
                        SingleWriter = false,
                        SingleReader = false
                    });
                monitorGroup.AddSource(new LoadSource("Readed frames", new ChannelAdapter<(int FrameIndex, byte[] Pixels)>(frameChannel, readQueueSize)));


                var readerTasks = Enumerable.Range(0, opt.ReadThreadNum).Select(i =>
                {
                    var chROpt = new OneChunkReadWorkerOptions(readOpt, i);

                    var readProgress = new ProgressSource($"Reader {i}");
                    readProgress.ProgressModule.SetTarget(chROpt.ChunkEndFrame - chROpt.ChunkStartFrame);
                    monitorGroup.AddSource(readProgress, true);

                    return Utils.WrapTask(
                        () => SceneCounterParallelCore.ReaderWorker(frameChannel.Writer, chROpt, readProgress, cts.Token),
                        $"read {i}",
                        cts);
                }).ToArray();

                double[][] outHist = new double[readOpt.FramesToRead][];
                var procOpt = new ProcWorkerOptions(opt, frameSize);

                var processorTasks = Enumerable.Range(0, opt.ProcThreadNum).Select(i =>
                    Utils.WrapTask(
                        () => SceneCounterParallelCore.ProcessorWorker(frameChannel.Reader, outHist, procOpt, progress, cts.Token),
                        $"proc {i}",
                        cts)
                ).ToArray();

                await Task.WhenAll(readerTasks);

                frameChannel.Writer.Complete();

                await Task.WhenAll(processorTasks);
            }
            catch (OperationCanceledException) { }
            finally
            {
                monitorGroup.CleanupTemporarySources();

                progress.ProgressModule.StopTiming();
            }
        }

        public async Task RunDChunckedTest(string name, SceneCounterOptions opt, CancellationToken ct)
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            var monitorGroup = monitor.GetOrCreateGroup(name);

            monitorGroup.AddSource(new MultiLoadSource($"CPU", new CpuMultiLoadAdapter(opt.TNum)), true);

            var progress = new ProgressSource($"Progress DChunked");
            monitorGroup.AddSource(progress);
            progress.ProgressModule.StartTiming();

            try
            {
                var (frameCount, frameSize, fps) = GetVideoInfo(opt.InputPath);
                var readOpt = new ReadWorkerOptions(opt, frameCount, frameSize, fps);
                progress.ProgressModule.SetTarget(readOpt.FramesToRead);

                var chunkChannel = Channel.CreateUnbounded<(TimeSpan, int, int)>(new UnboundedChannelOptions()
                {
                    SingleWriter = true,
                    SingleReader = false
                });
                var chunkSize = 250;
                for (var i = 0; i < readOpt.FramesToRead; i += chunkSize)
                {
                    var startFrame = i;
                    var endFrame = Math.Min(startFrame + chunkSize, readOpt.FramesToRead);
                    await chunkChannel.Writer.WriteAsync((TimeSpan.FromSeconds((readOpt.StartFrameOffset + startFrame) / fps), startFrame, endFrame), cts.Token);
                }
                chunkChannel.Writer.Complete();

                var frameChannel = Channel.CreateBounded<(int FrameIndex, byte[] Pixels)>(
                    new BoundedChannelOptions(100)
                    {
                        FullMode = BoundedChannelFullMode.Wait,
                        SingleWriter = false,
                        SingleReader = false
                    });

                var readerTasks = Enumerable.Range(0, opt.ReadThreadNum).Select(i =>
                {
                    var readProgress = new ProgressSource($"Reader {i}");
                    monitorGroup.AddSource(readProgress, true);

                    return Utils.WrapTask(
                        () => SceneCounterParallelCore.DChunkedReaderWorker(chunkChannel.Reader, frameChannel.Writer, readOpt, readProgress, cts.Token),
                        $"read {i}",
                        cts);
                }).ToArray();

                double[][] outHist = new double[readOpt.FramesToRead][];
                var procOpt = new ProcWorkerOptions(opt, frameSize);

                var processorTasks = Enumerable.Range(0, opt.ProcThreadNum).Select(i =>
                    Utils.WrapTask(
                        () => SceneCounterParallelCore.ProcessorWorker(frameChannel.Reader, outHist, procOpt, progress, cts.Token),
                        $"proc {i}",
                        cts)
                ).ToArray();

                await Task.WhenAll(readerTasks);

                frameChannel.Writer.Complete();

                await Task.WhenAll(processorTasks);
            }
            catch (OperationCanceledException) { }
            finally
            {
                monitorGroup.CleanupTemporarySources();
                progress.ProgressModule.StopTiming();
            }
        }
    }
}
