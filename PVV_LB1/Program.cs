using FFMediaToolkit;
using PVV_LB1;
using PVV_LB1.ConsoleMonitor;
using PVV_LB1.SceneCounterParallel;
using System.Runtime.InteropServices;

internal class Program
{
    public static string ForChar(string str, char charToFind)
    {
        int i = str.IndexOf(charToFind);
        return i >= 0 ? str[..i] : str;
    }

    static List<(int a, int b)> FindPairs(int t)
    {
        var result = new List<(int, int)>();

        int minA = (int)Math.Ceiling(t / 3.0);
        int maxA = (int)Math.Floor(t / 2.0);

        if (minA > maxA) return result;

        for (int a = minA; a <= maxA; a++)
        {
            int b = t - a;
            result.Add((a, b));
        }

        return result;
    }

    static List<(int a, int b)> MakePairs(int t)
    {
        var result = new List<(int, int)>();

        for (int a = 1; a < t; a++)
        {
            int b = t - a;
            result.Add((a, b));
        }

        return result;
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
            fileNames = new string[] {/* "2160p.webm", */"1440p.webm", "1080p.mp4", "720p.mp4" },
            threadNums = new int[] { 1, 2, 4, 8, 16 },
            threadPairs = new (int, int)[] { (4, 8), (5, 7), (6, 6) },
            durations = new int[] { 30/*, 60, 120 */},
            testRepeats = 1,
            startOffset = TimeSpan.FromSeconds(10)
        };

        using var monitor = new LoadAndProgressMonitor(TimeSpan.FromMilliseconds(200), true);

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

                for (int t = 2; t <= 16; t++)
                {
                    AffinityHelper.SetActiveCores(t);
                    foreach (var (tr, tp) in MakePairs(t))
                    {
                        for (int i = 0; i < settings.testRepeats; i++)
                        {
                            cts.Token.ThrowIfCancellationRequested();
                            //scp.ReadTest($"t{t:D2}_{name}", tInput, TimeSpan.FromSeconds(settings.startOffsetInSeconds), 30, settings.n, t, cts);
                            await scp.RunThreadedTest($"tr{tr}_tp{tp}_{name}", tInput, settings.startOffset, 60, settings.n, tr, tp, cts);
                        }
                    }
                }
            }

            await Task.Delay(500);

            monitor.SaveProgressTimes($"D:\\pvv_lb1_data\\monitoring\\{DateTime.Now:yyyy-MM-dd HH.mm.ss}.txt");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Console.WriteLine(ex);
        }
    }
}