using FFMediaToolkit.Decoding;
using FFMediaToolkit.Encoding;
using PVV_LB1.Monitoring;
using PVV_LB1.Monitoring.Source;
using PVV_LB1.Monitoring.Source.Adapters;
using PVV_LB1.Monitoring.Source.MultiAdapter;
using PVV_LB1.SceneCounterParallel.Options;
using SkiaSharp;
using System.Buffers;
using System.Drawing;
using System.Threading.Channels;

namespace PVV_LB1.SceneCounterParallel
{
    internal class SceneCounter(MetricMonitor monitor, int readQueueSize = 100, bool saveCpuLoad = true, bool saveRBuffer = true)
    {
        private readonly MetricMonitor monitor = monitor;
        private readonly bool isTempCpuLoad = !saveCpuLoad;
        private readonly bool isTempRBuffer = !saveRBuffer;

        public async Task Run(string name, SceneCounterOptions opt, CancellationTokenSource cts)
        {
            var monitorGroup = monitor.GetOrCreateGroup(name);

            monitorGroup.AddSource(new MultiLoadSource($"CPU", new CpuMultiLoadAdapter(opt.TNum)), isTempCpuLoad);

            var progress = new ProgressSource($"Progress");
            monitorGroup.AddSource(progress);
            progress.ProgressModule.StartTiming();

            var chunkFolder = Path.ChangeExtension(opt.OutputPath, null);

            try
            {
                var (frameCount, frameSize, fps) = GetVideoInfo(opt.InputPath);

                #region Read and process frames
                var readOpt = new ReadWorkerOptions(opt, frameCount, frameSize, fps);
                progress.ProgressModule.SetTarget(readOpt.FramesToRead * 3);

                var frameChannel = Channel.CreateBounded<(int FrameIndex, byte[] Pixels)>(
                    new BoundedChannelOptions(readQueueSize)
                    {
                        FullMode = BoundedChannelFullMode.Wait,
                        SingleWriter = false,
                        SingleReader = false
                    });
                monitorGroup.AddSource(new LoadSource("Readed frames buffer", new ChannelAdapter<(int FrameIndex, byte[] Pixels)>(frameChannel, readQueueSize)), isTempRBuffer);

                var scanReadProgress = new ProgressSource($"Scan(Read) progress");
                scanReadProgress.ProgressModule.SetTarget(readOpt.FramesToRead);
                monitorGroup.AddSource(scanReadProgress);
                scanReadProgress.ProgressModule.StartTiming();

                var readerTasks = Enumerable.Range(0, opt.ReadThreadNum).Select(i =>
                {
                    var chROpt = new OneChunkReadWorkerOptions(readOpt, i);

                    var readProgress = new ProgressSource($"Reader {i}");
                    readProgress.ProgressModule.SetTarget(chROpt.ChunkEndFrame - chROpt.ChunkStartFrame);
                    var progressControls = new ProgressControls
                    {
                        Start = readProgress.ProgressModule.StartTiming,
                        Increment = () =>
                        {
                            readProgress.ProgressModule.Increment();
                            scanReadProgress.ProgressModule.Increment();
                            progress.ProgressModule.Increment();
                        },
                        Stop = readProgress.ProgressModule.StopTiming
                    };
                    monitorGroup.AddSource(readProgress, true);

                    return Utils.WrapTask(
                        () => SceneCounterParallelCore.ReaderWorker(frameChannel.Writer, chROpt, progressControls, cts.Token),
                        $"read {i}",
                        cts);
                }).ToArray();

                var frameVecs = new FrameMetaData[readOpt.FramesToRead];
                var procOpt = new ProcWorkerOptions(opt, frameSize);

                var scanProcProgress = new ProgressSource($"Scan(Proc) progress");
                scanProcProgress.ProgressModule.SetTarget(readOpt.FramesToRead);
                monitorGroup.AddSource(scanProcProgress);
                scanProcProgress.ProgressModule.StartTiming();

                var procProgressControls = new ProgressControls
                {
                    Increment = () =>
                    {
                        scanProcProgress.ProgressModule.Increment();
                        progress.ProgressModule.Increment();
                    },
                };
                var processorTasks = Enumerable.Range(0, opt.ProcThreadNum).Select(i =>
                    Utils.WrapTask(
                        () => SceneCounterParallelCore.ProcessorWorker(frameChannel.Reader, frameVecs, procOpt, procProgressControls, cts.Token),
                        $"proc {i}",
                        cts)
                ).ToArray();

                await Task.WhenAll(readerTasks);
                scanReadProgress.ProgressModule.StopTiming();

                frameChannel.Writer.Complete();

                await Task.WhenAll(processorTasks);
                scanProcProgress.ProgressModule.StopTiming();

                monitorGroup.CleanupTemporarySources();
                #endregion

                SceneCounterParallelCore.CompareFrames(frameVecs, opt.Threshold);

                #region Rewrite video
                if (Directory.Exists(chunkFolder))
                    Directory.Delete(chunkFolder, true);
                Directory.CreateDirectory(chunkFolder);

                var rewriteProgress = new ProgressSource($"Rewrite progress");
                rewriteProgress.ProgressModule.SetTarget(readOpt.FramesToRead);
                monitorGroup.AddSource(rewriteProgress);
                rewriteProgress.ProgressModule.StartTiming();

                await Task.WhenAll([.. Enumerable.Range(0, /*opt.TNum*/ 1).Select(i =>
                {
                    var rewOpt = new RewriteWorketOptions(readOpt, chunkFolder, i);

                    var rwProgress = new ProgressSource($"Rewriter {i}");
                    rwProgress.ProgressModule.SetTarget(rewOpt.ChunkEndFrame - rewOpt.ChunkStartFrame);
                    monitorGroup.AddSource(rwProgress, true);

                    var progressControls = new ProgressControls
                    {
                        Start = rwProgress.ProgressModule.StartTiming,
                        Increment = () =>
                        {
                            rwProgress.ProgressModule.Increment();
                            rewriteProgress.ProgressModule.Increment();
                            progress.ProgressModule.Increment();
                        },
                        Stop = rwProgress.ProgressModule.StopTiming
                    };

                    return Utils.WrapTask(
                        () => SceneCounterParallelCore.RewriteWorker(frameVecs, rewOpt, progressControls, cts.Token),
                        $"rewrite {i}",
                        cts);
                })]);

                rewriteProgress.ProgressModule.StopTiming();
                #endregion

                await SceneCounterParallelCore.ConcatChunks(chunkFolder, opt.OutputPath);
            }
            catch (OperationCanceledException) { }
            finally
            {
                monitorGroup.CleanupTemporarySources();
                if (Directory.Exists(chunkFolder))
                    Directory.Delete(chunkFolder, true);

                progress.ProgressModule.StopTiming();
            }
        }

        public static (int, Size, int) GetVideoInfo(string path)
        {
            using var info = MediaFile.Open(path, new MediaOptions { StreamsToLoad = MediaMode.Video });
            var vi = info.Video.Info;
            int frameCount = vi.NumberOfFrames ?? throw new InvalidOperationException("Количество кадров неизвестно");
            Size frameSize = vi.FrameSize;
            int fps = (int)Math.Round(vi.AvgFrameRate);
            return (frameCount, frameSize, fps);
        }

        public async Task RunMultiThread(string name, MultiTreadSceneCounterOptions opt, CancellationTokenSource cts)
        {
            var monitorGroup = monitor.GetOrCreateGroup(name);

            monitorGroup.AddSource(new MultiLoadSource($"CPU", new CpuMultiLoadAdapter(opt.TNum)), isTempCpuLoad);

            var progress = new ProgressSource($"Progress");
            monitorGroup.AddSource(progress);
            progress.ProgressModule.StartTiming();

            try
            {
                using var file = MediaFile.Open(opt.InputPath, new MediaOptions
                {
                    StreamsToLoad = MediaMode.Video,
                    VideoPixelFormat = opt.PixelFormat,
                    DecoderThreads = opt.ReadTreadNum,
                });

                var fileOpt = new FileMultiThreadSceneCounterOptions(opt, file.Video.Info);
                progress.ProgressModule.SetTarget(fileOpt.FramesToRead);

                var readChannel = Channel.CreateBounded<(int, byte[])>(
                    new BoundedChannelOptions(readQueueSize)
                    {
                        FullMode = BoundedChannelFullMode.Wait,
                        SingleWriter = true,
                        SingleReader = false
                    });
                monitorGroup.AddSource(new LoadSource("Readed frames buffer", new ChannelAdapter<(int, byte[])>(readChannel, readQueueSize)), isTempRBuffer);

                var readProgress = new ProgressSource($"Read progress");
                readProgress.ProgressModule.SetTarget(fileOpt.FramesToRead);
                monitorGroup.AddSource(readProgress);

                var readTask = Utils.WrapTask(
                        () => SceneCounterParallelCore.Reader(file, readChannel, fileOpt, new ProgressControls
                        {
                            Start = readProgress.ProgressModule.StartTiming,
                            Increment = readProgress.ProgressModule.Increment,
                            Stop = readProgress.ProgressModule.StopTiming
                        }, cts.Token),
                        $"reader",
                        cts);

                var writeChannel = Channel.CreateBounded<(int, byte[])>(
                    new BoundedChannelOptions(readQueueSize)
                    {
                        FullMode = BoundedChannelFullMode.Wait,
                        SingleWriter = false,
                        SingleReader = true
                    });
                monitorGroup.AddSource(new LoadSource("Processed frames buffer", new ChannelAdapter<(int, byte[])>(readChannel, readQueueSize)), isTempRBuffer);

                double[][] frameVectors = new double[fileOpt.FramesToRead + 1][];
                frameVectors[0] = new double[fileOpt.N * 3]; // для операции сравнения нужен вектор предыдущего кадра, но для первого кадра его нет, поэтому заглушка

                var procProgress = new ProgressSource($"Proc progress");
                procProgress.ProgressModule.SetTarget(fileOpt.FramesToRead);
                monitorGroup.AddSource(procProgress);
                procProgress.ProgressModule.StartTiming();

                var procTasks = Enumerable.Range(0, opt.ProcessTreadNum).Select(i =>
                    Utils.WrapTask(
                        () => SceneCounterParallelCore.Processor(readChannel.Reader, writeChannel.Writer, frameVectors, fileOpt, new ProgressControls 
                        { 
                            Increment = procProgress.ProgressModule.Increment 
                        }, cts.Token),
                        $"processor {i}",
                        cts)
                ).ToArray();

                var writeTask = Utils.WrapTask(
                    () => SceneCounterParallelCore.Writer(writeChannel.Reader, frameVectors, fileOpt, new ProgressControls
                    {
                        Increment = progress.ProgressModule.Increment,
                    }, cts.Token),
                    $"writer",
                    cts);

                await readTask;
                readChannel.Writer.Complete();
                await Task.WhenAll(procTasks);
                writeChannel.Writer.Complete();
                await writeTask;
            }
            finally
            {
                monitorGroup.CleanupTemporarySources();

                progress.ProgressModule.StopTiming();
            }
        }
    }
}
