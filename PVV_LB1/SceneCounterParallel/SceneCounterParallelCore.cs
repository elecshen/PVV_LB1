using FFMediaToolkit.Decoding;
using FFMediaToolkit.Graphics;
using PVV_LB1.ConsoleMonitor.MonitorSource;
using System.Buffers;
using System.Threading.Channels;
namespace PVV_LB1.SceneCounterParallel
{
    internal partial class SceneCounterParallelCore
    {
        public static (int, int) SpreadThreads(int threadNum) => threadNum switch
        {
            2 => (1, 1),
            3 => (1, 2),
            4 => (2, 2),
            5 => (2, 3),
            6 => (3, 3),
            7 => (3, 4),
            8 => (4, 4),
            9 => (4, 5),
            10 => (5, 5),
            11 => (5, 6),
            12 => (5, 8),
            13 => (6, 7),
            14 => (7, 7),
            15 => (7, 8),
            16 => (7, 9),
            _ => throw new ArgumentOutOfRangeException(nameof(threadNum), threadNum, "Поддерживаются значения начиная с 2 по 16"),
        };

        public static unsafe void ReadProcStep(
            VideoStream stream,
            double[][] frameVec,
            SkBitmapPool pool,
            TimeSpan start,
            int frameIdx,
            int lastFrameIdx,
            int tNum,
            PixelToBinMap binMap,
            ProgressSource progress,
            CancellationToken token)
        {
            var bitmap = pool.Get();
            try
            {
                if (!stream.TryGetFrame(start, bitmap.GetPixelSpan())) return;

                int histSize = 3 * binMap.BinCount;
                int bytesPerPixel = 3;
                int width = stream.Info.FrameSize.Width, height = stream.Info.FrameSize.Height, pixelTotal = height * width;
                int rowBytes = width * bytesPerPixel;

                do
                {
                    if (token.IsCancellationRequested) return;

                    IntPtr imagePtr = bitmap.GetPixels();
                    byte* image = (byte*)imagePtr.ToPointer();


                    var hist = new int[histSize];

                    Parallel.For(0, height, new() { MaxDegreeOfParallelism = tNum }, y =>
                    {
                        var localHist = new int[histSize];
                        int offset = y * rowBytes;
                        byte b, g, r;
                        for (int x = 0; x < width; x++)
                        {
                            b = image[offset];
                            g = image[offset + 1];
                            r = image[offset + 2];

                            localHist[binMap.R[r]]++;
                            localHist[binMap.G[g]]++;
                            localHist[binMap.B[b]]++;

                            offset += bytesPerPixel;
                        }

                        lock (hist)
                        {
                            for (int i = 0; i < histSize; i++)
                            {
                                hist[i] += localHist[i];
                            }
                        }
                    });

                    frameVec[frameIdx] = [.. hist.Select(h => (double)h / pixelTotal)];
                    progress.SetCurrent(frameIdx + 1);

                    frameIdx++;
                } while (frameIdx < lastFrameIdx && stream.TryGetNextFrame(bitmap.GetPixelSpan()));
            }
            catch (Exception)
            {
                throw;
            }
            finally
            {
                pool.Return(bitmap);
            }
        }

        public static unsafe void ReadProc1Step(
            VideoStream stream,
            double[][] frameVec,
            SkBitmapPool pool,
            TimeSpan start,
            int frameIdx,
            int lastFrameIdx,
            int tNum,
            PixelToBinMap binMap,
            ProgressSource progress,
            CancellationToken token)
        {
            var bitmap = pool.Get();
            try
            {
                if (!stream.TryGetFrame(start, bitmap.GetPixelSpan())) return;

                int histSize = 3 * binMap.BinCount;
                int bytesPerPixel = 3;
                int width = stream.Info.FrameSize.Width, height = stream.Info.FrameSize.Height, pixelTotal = height * width;
                int rowBytes = width * bytesPerPixel;

                do
                {
                    if (token.IsCancellationRequested) return;

                    IntPtr imagePtr = bitmap.GetPixels();
                    byte* image = (byte*)imagePtr.ToPointer();


                    var hist = new int[histSize];

                    Parallel.ForAsync(0, height, async (y, t) =>
                    {
                        var localHist = new int[histSize];
                        int offset = y * rowBytes;
                        byte b, g, r;
                        for (int x = 0; x < width; x++)
                        {
                            b = image[offset];
                            g = image[offset + 1];
                            r = image[offset + 2];

                            localHist[binMap.R[r]]++;
                            localHist[binMap.G[g]]++;
                            localHist[binMap.B[b]]++;

                            offset += bytesPerPixel;
                        }

                        lock (hist)
                        {
                            for (int i = 0; i < histSize; i++)
                            {
                                hist[i] += localHist[i];
                            }
                        }
                    });

                    frameVec[frameIdx] = [.. hist.Select(h => (double)h / pixelTotal)];
                    progress.SetCurrent(frameIdx + 1);

                    frameIdx++;
                } while (frameIdx < lastFrameIdx && stream.TryGetNextFrame(bitmap.GetPixelSpan()));
            }
            catch (Exception)
            {
                throw;
            }
            finally
            {
                pool.Return(bitmap);
            }
        }

        public static async Task ReaderWorker(
            string videoPath,
            TimeSpan startTS,
            int startFrame,
            int endFrame,
            ChannelWriter<(int, byte[])> writer,
            int bufferSize,
            ProgressSource progress,
            CancellationToken ct)
        {
            using var file = MediaFile.Open(videoPath, new MediaOptions
            {
                StreamsToLoad = MediaMode.Video,
                VideoPixelFormat = ImagePixelFormat.Bgr24
            });

            byte[] buffer = ArrayPool<byte>.Shared.Rent(bufferSize);
            try
            {
                if (!file.Video.TryGetFrame(startTS, buffer.AsSpan(0, bufferSize))) return;

                int currentFrame = startFrame;
                do
                {
                    if (ct.IsCancellationRequested) return;

                    await writer.WriteAsync((currentFrame, buffer), ct);

                    currentFrame++;
                    progress.SetCurrent(currentFrame - startFrame + 1);
                } while (currentFrame < endFrame && file.Video.TryGetNextFrame(buffer.AsSpan(0, bufferSize)));
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
                progress.Complete();
            }
        }

        public static async Task ProcessorWorker(
            ChannelReader<(int FrameIndex, byte[] Pixels)> reader,
            double[][] outHist,
            int bufferSize,
            PixelToBinMap binMap,
            int pixelTotal,
            ProgressSource progress,
            CancellationToken ct)
        {
            while (await reader.WaitToReadAsync(ct))
            {
                while (reader.TryRead(out var item))
                {
                    var (frameIndex, pixels) = item;

                    int[] histogram = new int[256];

                    unsafe
                    {
                        fixed (byte* p = pixels)
                        {
                            for (int i = 0; i < bufferSize; i += 3)
                            {
                                byte b = p[i];
                                byte g = p[i + 1];
                                byte r = p[i + 2];

                                histogram[binMap.R[r]]++;
                                histogram[binMap.G[g]]++;
                                histogram[binMap.B[b]]++;
                            }
                        }
                    }

                    outHist[frameIndex] = [.. histogram.Select(h => (double)h / pixelTotal)];

                    progress.Increment();

                    ArrayPool<byte>.Shared.Return(pixels);
                }
            }
        }
    }
}
