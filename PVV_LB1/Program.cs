using FFMediaToolkit;
using FFMediaToolkit.Decoding;
using PVV_LB1;
using PVV_LB1.ConsoleMonitor;
using PVV_LB1.SceneCounter;
using PVV_LB1.SceneCounterParallel;
using System.Runtime.InteropServices;

internal class Program
{
    public static string ForChar(string str, char charToFind)
    {
        int i = str.IndexOf(charToFind);
        return i >= 0 ? str[..i] : str;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    static extern uint SetThreadExecutionState(uint esFlags);
    const uint ES_CONTINUOUS = 0x80000000;
    const uint ES_SYSTEM_REQUIRED = 0x00000001;

    private static async Task Main(string[] args)
    {

        SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED);
        FFmpegLoader.FFmpegPath = @".\ffmpeg_dll";

        var settings = new
        {
            inputPath = "D:\\pvv_lb1_data\\input\\",
            outPath = "D:\\pvv_lb1_data\\output\\",
            n = 10,
            threshold = 0.3,
            fileNames = new string[] { "1440p_60fps.mp4", "1080p_60fps.mp4", "720p_60fps.mp4"/*, "2160p_60fps.mp4"*/ },
            threadNums = new int[] { 1, 2, 4, 8, 16 },
            durations = new int[] { 30/*, 60, 120 */},
            testRepeats = 5,
            startOffsetInSeconds = 10
        };

        //foreach (var filename in new string[] { "720p.mp4", "1080p.mp4", "1440p.webm", "2160p.webm", "720p_60fps.mp4", "1080p_60fps.mp4", "1440p_60fps.mp4", "2160p_60fps.mp4" })
        //{
        //    Console.WriteLine(filename);

        //    using var file = MediaFile.Open(settings.inputPath + filename);

        //    // Print information about the video stream
        //    Console.WriteLine($"Bitrate: {file.Info.Bitrate / 1000.0} kb/s");
        //    var info = file.Video.Info;
        //    Console.WriteLine($"Duration: {info.Duration}");
        //    Console.WriteLine($"Frames count: {(info.NumberOfFrames is null ? "N/A" : info.NumberOfFrames)}");
        //    var frameRateInfo = info.IsVariableFrameRate ? "average" : "constant";
        //    Console.WriteLine($"Frame rate: {info.AvgFrameRate} fps ({frameRateInfo})");
        //    Console.WriteLine($"Frame size: {info.FrameSize}");
        //    Console.WriteLine($"Pixel format: {info.PixelFormat}");
        //    Console.WriteLine($"Codec: {info.CodecName}");
        //    Console.WriteLine($"Is interlaced: {info.IsInterlaced}");
        //    Console.WriteLine();
        //}

        //return;

        using var monitor = new LoadAndProgressMonitor(TimeSpan.FromMilliseconds(200));

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (sender, e) =>
        {
            cts.Cancel();
            e.Cancel = true;
        };

        var scp = new SceneCounterParallelTest(monitor);

        try
        {
            foreach (var filename in settings.fileNames)
            {
                string tInput = settings.inputPath + filename, name = ForChar(filename, '.');

                foreach (var t in settings.threadNums)
                {
                    for (int i = 0; i < settings.testRepeats; i++)
                    {
                        cts.Token.ThrowIfCancellationRequested();
                        //scp.ReadTest($"t{t:D2}_{name}", tInput, TimeSpan.FromSeconds(settings.startOffsetInSeconds), 30, settings.n, t, cts);
                        await scp.RunThreadedTest($"t{t}_{name}", tInput, TimeSpan.FromSeconds(settings.startOffsetInSeconds), 60, settings.n, t, cts);
                    }
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Console.WriteLine(ex.ToString());
        }


        //var scm = new SceneCounterMultithread(monitor);

        //try
        //{
        //    foreach (var filename in settings.fileNames)
        //    {
        //        string tInput = settings.inputPath + filename, name = ForChar(filename, '.'), tOutput = $"{settings.outPath + name}";
        //        Directory.CreateDirectory(tOutput);

        //        foreach (var t in settings.threadNums)
        //        {
        //            foreach (var d in settings.durations)
        //            {
        //                for (int i = 0; i < settings.testRepeats; i++)
        //                {
        //                    await Task.Run(async () =>
        //                    {
        //                        AffinityHelper.SetActiveCores(t);
        //                        await Task.Yield();
        //                        await scm.Run($"d{d:D3}_t{t:D2}_{name}", tInput, tOutput + "\\out.mp4", settings.n, settings.threshold, settings.startOffsetInSeconds, d, cts);
        //                    }, cts.Token);
        //                }
        //            }
        //        }
        //    }
        //}
        //catch (OperationCanceledException) { }
        //catch (Exception ex)
        //{
        //    Console.WriteLine(ex.ToString());
        //}

        await Task.Delay(500);

        monitor.SaveProgressTimes($"D:\\pvv_lb1_data\\monitoring\\{DateTime.Now:yyyy-MM-dd HH.mm.ss}.txt");
    }
}