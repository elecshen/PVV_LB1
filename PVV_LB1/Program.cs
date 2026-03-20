using FFMediaToolkit;
using FFMediaToolkit.Decoding;
using PVV_LB1;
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
            [/*"2160p.webm", "1440p.webm", "1080p.mp4", "720p.mp4" *//*"2160p_8bit.mp4",*/ "1440p_8bit.mp4", "1080p_8bit.mp4", "720p_8bit.mp4"],
            [..Enumerable.Sequence(2, 16, 1)],
            [(4, 8), (5, 7), (6, 6)],
            [/*30, */60/*, 120*/],
            1, // repeats
            TimeSpan.FromSeconds(10)
        );

        await TestSCParallelWithMonitoring(settings, async (s, scp, token, saveMetrics) =>
        {
            foreach (var filename in settings.FileNames)
            {
                string tInput = settings.InputPath + filename, name = Utils.ForChar(filename, '.');

                foreach (var t in s.ThreadNums)
                {
                    AffinityHelper.SetActiveCores(t);
                    for (int i = 0; i < settings.TestRepeats; i++)
                    {
                        token.ThrowIfCancellationRequested();

                        await scp.RunDChunckedTest($"opt_t{t}_{name}", new SceneCounterOptions(tInput, "", s.StartOffset, s.Durations[0], s.N, t), token);
                    }
                    saveMetrics();
                }
            }
        });

        //await TestSCParallelWithMonitoring(settings, async (s, scp, token, saveMetrics) =>
        //{
        //    foreach (var filename in settings.FileNames)
        //    {
        //        string tInput = settings.InputPath + filename, name = Utils.ForChar(filename, '.');

        //        foreach (var t in s.ThreadNums)
        //        {
        //            int tr = SetThreadDistribution(t, 0), tp = SetThreadDistribution(t, 1);

        //            AffinityHelper.SetActiveCores(tr + tp);
        //            for (int i = 0; i < settings.TestRepeats; i++)
        //            {
        //                token.ThrowIfCancellationRequested();

        //                await scp.RunThreadedTest($"tr{tr}_tp{tp}_{name}", tInput, s.StartOffset, s.Durations[0], s.N, tr, tp, token);
        //            }
        //            saveMetrics();
        //        }
        //    }
        //});

        //await TestSCParallelWithMonitoring(settings, async (s, scp, token, saveMetrics) =>
        //{
        //    foreach (var filename in settings.FileNames)
        //    {
        //        string tInput = settings.InputPath + filename, name = Utils.ForChar(filename, '.');

        //        for (int t = 2; t <= 16; t++)
        //        {
        //            foreach (var (tr, tp) in Utils.FindPairs(t, 0.5, 2))
        //            {
        //                AffinityHelper.SetActiveCores(tr + tp);
        //                for (int i = 0; i < settings.TestRepeats; i++)
        //                {
        //                    token.ThrowIfCancellationRequested();

        //                    await scp.RunThreadedTest($"tr{tr}_tp{tp}_{name}", tInput, s.StartOffset, 60, s.N, tr, tp, token);
        //                }
        //                saveMetrics();
        //            }
        //        }
        //    }
        //});
    }
    private static int SetThreadDistribution(int tNum, int type)
    {
        return type switch
        {
            0 => (int)Math.Ceiling(tNum / 2.0),
            1 => tNum - (int)Math.Ceiling(tNum / 2.0),
            _ => throw new NotImplementedException(),
        };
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

    private static async Task TestSCParallelWithMonitoring(TestRunSettings settings, Func<TestRunSettings, SceneCounter, CancellationToken, Action, Task> action)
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
            await action(settings, scp, cts.Token, monitor.SaveAll);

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