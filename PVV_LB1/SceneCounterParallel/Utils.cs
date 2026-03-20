namespace PVV_LB1.SceneCounterParallel
{
    internal static class Utils
    {
        public static async Task WrapTask(Action taskFunc, string name, CancellationTokenSource cts)
        {
            await Task.Run(() =>
            {
                try
                {
                    taskFunc();
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    Console.WriteLine($"Error in {name}");
                    Console.WriteLine(ex);
                    cts.Cancel();
                    throw;
                }
            });
        }

        public static async Task WrapTask(Func<Task> taskFunc, string name, CancellationTokenSource cts)
        {
            await Task.Run(() =>
            {
                try
                {
                    taskFunc().Wait();
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    Console.WriteLine($"Error in {name}");
                    Console.WriteLine(ex);
                    cts.Cancel();
                    throw;
                }
            });
        }

        public static string ForChar(string str, char charToFind)
        {
            int i = str.IndexOf(charToFind);
            return i >= 0 ? str[..i] : str;
        }

        public static List<(int a, int b)> FindPairs(int t, double minOffset, double maxOffset)
        {
            var result = new List<(int, int)>();

            for (int a = 1; a < t; a++)
            {
                int b = t - a;
                if ((double)a / b >= minOffset && (double)a / b <= maxOffset)
                    result.Add((a, b));
            }

            return result;
        }

        public static List<(int a, int b)> MakePairs(int t)
        {
            var result = new List<(int, int)>();

            for (int a = 1; a < t; a++)
            {
                int b = t - a;
                result.Add((a, b));
            }

            return result;
        }
    }
}
