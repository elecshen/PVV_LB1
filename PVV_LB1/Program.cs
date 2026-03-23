using FFMediaToolkit;
using FFMediaToolkit.Decoding;
using PVV_LB1;
using PVV_LB1.Drawer;
using PVV_LB1.Monitoring;
using PVV_LB1.SceneCounterParallel;
using PVV_LB1.SceneCounterParallel.Options;
using System.Runtime.InteropServices;

internal partial class Program
{
    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    static extern uint SetThreadExecutionState(uint esFlags);
    const uint ES_CONTINUOUS = 0x80000000;
    const uint ES_SYSTEM_REQUIRED = 0x00000001;

    private static async Task Main()
    {
        SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED);
        FFmpegLoader.FFmpegPath = @".\ffmpeg_dll";

        var settings = new TestRunSettings(
            "D:\\pvv_lb1_data\\input\\",
            "D:\\pvv_lb1_data\\output\\",
            10, // n
            0.3, // threshold
            [/*"2160p.webm", "1440p.webm", "1080p.mp4", "720p.mp4" *//*"2160p_8bit.mp4",*/ "1440p_8bit.mp4"/*, "1080p_8bit.mp4", "720p_8bit.mp4"*/],
            [..Enumerable.Sequence(16, 16, 8)],
            [(4, 8), (5, 7), (6, 6)],
            [30, 60, 120],
            1, // repeats
            TimeSpan.FromSeconds(10)
        );

        await TestSCParallelWithMonitoring(settings, async (s, scp, cts, saveMetrics) =>
        {
            var textDOpt = new DrawerOptions() { Anchor = DrawerAnchor.TopLeft };
            var histDOpt = new DrawerOptions() { Anchor = DrawerAnchor.TopRight, XMargin = 10f, YMargin = 10f };
            var linearDOpt = new DrawerOptions() { Anchor = DrawerAnchor.BottomLeft, XMargin = 10f };
            var scOpt = new MultiTreadSceneCounterOptions("", "", s.StartOffset, s.Durations[0], s.N, 0, s.Threshold)
            {
                TextDrawerOpt = textDOpt,
                HistDrawerOpt = histDOpt,
                LinearDrawerOpt = linearDOpt,
            };


            foreach (var filename in settings.FileNames)
            {
                string tInput = settings.InputPath + filename, name = Utils.ForChar(filename, '.'), tOutput = settings.OutPath + $"\\{name}\\out.mp4";

                foreach (var t in s.ThreadNums)
                {
                    AffinityHelper.SetActiveCores(t);
                    foreach (var d in s.Durations)
                    {
                        for (int i = 0; i < settings.TestRepeats; i++)
                        {
                            cts.Token.ThrowIfCancellationRequested();

                            await scp.RunMultiThread($"mthread_r{i}_d{d:D3}_t{t:D2}_{name}", scOpt with { InputPath = tInput, OutputPath = tOutput, TNum = t, TimeRangeInSeconds = d }, cts);
                            saveMetrics();
                        }
                    }
                }
            }
        });

        //await TestSCParallelWithMonitoring(settings, async (s, scp, token, saveMetrics) =>
        //{
        //    var textDOpt = new DrawerOptions() { Anchor = DrawerAnchor.TopLeft };
        //    var histDOpt = new DrawerOptions() { Anchor = DrawerAnchor.TopRight, XMargin = 10f, YMargin = 10f };
        //    var linearDOpt = new DrawerOptions() { Anchor = DrawerAnchor.BottomLeft, XMargin = 10f };
        //    var scOpt = new SceneCounterOptions("", "", s.StartOffset, s.Durations[0], s.N, 0, s.Threshold)
        //    {
        //        TextDrawerOpt = textDOpt,
        //        HistDrawerOpt = histDOpt,
        //        LinearDrawerOpt = linearDOpt,
        //    };


        //    foreach (var filename in settings.FileNames)
        //    {
        //        string tInput = settings.InputPath + filename, name = Utils.ForChar(filename, '.'), tOutput = settings.OutPath + $"\\{name}\\out.mp4";

        //        foreach (var t in s.ThreadNums)
        //        {
        //            AffinityHelper.SetActiveCores(t);
        //            foreach (var d in s.Durations)
        //            {
        //                for (int i = 0; i < settings.TestRepeats; i++)
        //                {
        //                    token.ThrowIfCancellationRequested();

        //                    await scp.Run($"chunked_r{i}_d{d:D3}_t{t:D2}_{name}", scOpt with { InputPath = tInput, OutputPath = tOutput, TNum = t, TimeRangeInSeconds = d }, token);
        //                    saveMetrics();
        //                }
        //            }
        //        }
        //    }
        //});
    }

    private static void PrintVideoInfo(TestRunSettings settings)
    {
        foreach (var filename in settings.FileNames)
        {
            Console.WriteLine(filename);

            using var file = MediaFile.Open(settings.InputPath + filename);

            Console.WriteLine($"Bitrate: {file.Info.Bitrate / 1000.0} kb/s");
            var info = file.Video.Info;
            Console.WriteLine($"Duration: {info.Duration}");
            Console.WriteLine($"Frames count: {(info.NumberOfFrames is null ? "N/A" : info.NumberOfFrames)}");
            var frameRateInfo = info.IsVariableFrameRate ? "average" : "constant";
            Console.WriteLine($"Frame rate: {info.AvgFrameRate} fps ({frameRateInfo})");
            Console.WriteLine($"Frame size: {info.FrameSize}");
            Console.WriteLine($"Pixel format: {info.PixelFormat}");
            Console.WriteLine($"Codec: {info.CodecName}");
            Console.WriteLine($"Is interlaced: {info.IsInterlaced}");
            Console.WriteLine();
        }
    }

    private static async Task TestSCParallelWithMonitoring(TestRunSettings settings, Func<TestRunSettings, SceneCounter, CancellationTokenSource, Action, Task> action)
    {
        var monitor = new MetricMonitor(TimeSpan.FromMilliseconds(200), true, maxGroupsToShow: 2, baseDirectory: $"D:\\pvv_lb1_data\\monitoring");

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (sender, e) =>
        {
            cts.Cancel();
            e.Cancel = true;
        };

        var scp = new SceneCounter(monitor);

        try
        {
            await action(settings, scp, cts, monitor.SaveAll);

            await Task.Delay(500);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            monitor.Dispose();
            Console.WriteLine(ex);
        }
        finally
        {
            monitor.SaveAll();
        }
    }
}

internal record class TestRunSettings(
    string InputPath,
    string OutPath,
    int N,
    double Threshold,
    string[] FileNames,
    int[] ThreadNums,
    (int, int)[] ThreadPairs,
    int[] Durations,
    int TestRepeats,
    TimeSpan StartOffset);