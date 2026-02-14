using OpenCvSharp;
using PVV_LB1;
using System.Collections.Concurrent;

using (Profiler.Step("Main"))
{
    await ProcessVideoAsync("D:/Иллюзия обмана 3.mp4", "D:/out.avi", 10, 0.3);
}
foreach (var (Key, Value) in Profiler._profiles)
{
    Console.WriteLine($"\nStepName: {Key}");
    foreach (var t in Value)
    {
        Console.WriteLine(t);
    }
}

async Task ProcessVideoAsync(string inputPath, string outputPath, int n, double threshold)
{
    using var cts = new CancellationTokenSource();

    var rawQueue = new BlockingCollection<FrameData>(boundedCapacity: 30);
    var histQueue = new BlockingCollection<FrameData>(boundedCapacity: 30);

    using var cap = new VideoCapture(inputPath);
    var readerTask = Task.Run(() => ReadFrames(cap, rawQueue));

    int histStep = 256 / n;
    int totalPixels = cap.FrameWidth * cap.FrameHeight;

    var processorTasks = Enumerable.Range(0, 1)
        .Select(_ => Task.Run(() => ProcessFrames(rawQueue, histQueue, n, histStep, totalPixels, cts.Token)))
        .ToArray();

    var comparatorTask = Task.Run(() =>
        CompareAndAnnotate(histQueue, outputPath, threshold, cap.Fps, new(cap.FrameWidth, cap.FrameHeight), cts.Token));

    await readerTask;
    await Task.WhenAll(processorTasks);
    histQueue.CompleteAdding();
    await comparatorTask;

    Console.WriteLine("Обработка завершена!");
}

void ReadFrames(VideoCapture cap, BlockingCollection<FrameData> rawFrames)
{
    int frameIndex = 0;
    Mat frame = new();

    while (cap.Read(frame))
    {
        var frameData = new FrameData()
        {
            Index = frameIndex++,
            Image = frame.Clone()
        };
        rawFrames.Add(frameData);
    }

    rawFrames.CompleteAdding();
}

void ProcessFrames(
    BlockingCollection<FrameData> inputQueue,
    BlockingCollection<FrameData> outputQueue,
    int n,
    int histStep, 
    int totalPixels,
    CancellationToken token)
{
    foreach (var frameData in inputQueue.GetConsumingEnumerable(token))
    {
        var histogram = ComputeHistogram(frameData.Image, n);
        frameData.Histogram = histogram;
        outputQueue.Add(frameData, token);
    }

    unsafe double[] ComputeHistogram(Mat image, int n)
    {
        double[] histogram = new double[3 * n];

        byte* ptr = (byte*)image.Data;
        for (int i = 0; i < totalPixels; i++)
        {
            byte b = ptr[0];
            byte g = ptr[1];
            byte r = ptr[2];

            int rBin = r / histStep;
            int gBin = g / histStep;
            int bBin = b / histStep;

            if (rBin >= n) rBin = n - 1;
            if (gBin >= n) gBin = n - 1;
            if (bBin >= n) bBin = n - 1;

            histogram[rBin]++;
            histogram[n + gBin]++;
            histogram[2 * n + bBin]++;

            ptr += 3;
        }

        for (int i = 0; i < histogram.Length; i++)
        {
            histogram[i] /= totalPixels;
        }

        return histogram;
    }
}

void CompareAndAnnotate(
    BlockingCollection<FrameData> inputQueue,
    string outputPath,
    double threshold,
    double fps,
    Size frameSize,
    CancellationToken token)
{
    using var writer = new VideoWriter(outputPath, FourCC.MJPG, fps, frameSize);

    int currentScene = 1;
    FrameData previousFrame = inputQueue.Take(token);
    SaveImage(previousFrame, 0);

    foreach (var frame in inputQueue.GetConsumingEnumerable(token))
    {
        double distance = ComputeDistance(previousFrame.Histogram, frame.Histogram);
        if (distance > threshold)
            currentScene++;

        SaveImage(frame, distance);

        previousFrame = frame;
    }

    double ComputeDistance(double[] prev, double[] cur)
    {
        double res = 0;
        for (int i = 0; i<prev.Length; i++)
        {
            res += Math.Abs(prev[i] - cur[i]);
        }
        return res;
    }

    void SaveImage(FrameData frame, double distance)
    {
        Cv2.PutText(
            frame.Image,
            $"Scene: {currentScene}; Dis: {distance:F3}",
            new Point(50, 50),
            HersheyFonts.HersheySimplex,
            1.5,
            Scalar.White,
            2
        );

        writer.Write(frame.Image);

        frame.Image.Dispose();
    }
}

class FrameData
{
    public int Index { get; set; }
    public required Mat Image { get; set; }
    public double[] Histogram { get; set; }
}