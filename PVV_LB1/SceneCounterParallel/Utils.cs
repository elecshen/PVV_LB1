namespace PVV_LB1.SceneCounterParallel
{
    internal static class Utils
    {
        public static async Task WrapTask(Action taskFunc, string name, CancellationTokenSource cts)
        {
            await Task.Run(async () =>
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
            await Task.Run(async () =>
            {
                try
                {
                    taskFunc().GetAwaiter().GetResult();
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
    }
}
