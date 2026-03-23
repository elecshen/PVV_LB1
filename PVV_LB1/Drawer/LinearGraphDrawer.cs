using SkiaSharp;
using System.Drawing;

namespace PVV_LB1.Drawer
{
    internal abstract class LinearGraphDrawerBase(Size frameSize, int totalFrames, float threshold, DrawerOptions options) : GraphDrawer(frameSize, ComputeDataWidth(totalFrames), options)
    {
        protected const int pointsToShow = 500;
        protected readonly float threshold = threshold;

        protected const float pointSpacing = 1f;
        protected const float dataLineThickness = 2f;
        protected const float thresholdThickness = 2f;

        protected readonly SKPaint linePaint = new()
        {
            Color = SKColors.Cyan,
            StrokeWidth = dataLineThickness,
            Style = SKPaintStyle.Stroke
        };
        protected readonly SKPaint thresholdPaint = new()
        {
            Color = new SKColor(255, 165, 0, 200), // оранжевый полупрозрачный
            StrokeWidth = thresholdThickness,
            Style = SKPaintStyle.Stroke
        };

        protected static float ComputeDataWidth(int totalFrames)
        {
            return Math.Min(totalFrames, pointsToShow) * pointSpacing;
        }

        protected void DrawThreshold(SKCanvas canvas)
        {
            float y = dataStartY + dataHeight * (1f - threshold);

            canvas.DrawLine(dataStartX, y, dataStartX + dataWidth, y, thresholdPaint);
        }

        protected void DrawGraph(SKCanvas canvas, Span<double> values)
        {
            if (values.Length == 0) return;
            using var path = new SKPath();
            float x = dataStartX;
            float y = dataStartY + dataHeight * (1f - (float)values[0]);

            path.MoveTo(x, y);

            for (int i = 1, shift = 1; i < values.Length; i++, shift++)
            {
                x = dataStartX + shift * pointSpacing;
                y = dataStartY + dataHeight * (1f - (float)values[i]);

                path.LineTo(x, y);
            }

            canvas.DrawPath(path, linePaint);
        }
    }

    internal sealed class LinearGraphDrawer(Size frameSize, int totalFrames, float threshold, DrawerOptions options) : LinearGraphDrawerBase(frameSize, totalFrames, threshold, options)
    {
        public void Draw(SKCanvas canvas, double[] values, int currentIdx)
        {
            DrawBackground(canvas);
            DrawAxis(canvas);
            DrawThreshold(canvas);
            var startIndex = Math.Max(0, currentIdx - pointsToShow + 1);
            DrawGraph(canvas, values.AsSpan(startIndex, currentIdx - startIndex));
        }
    }

    internal sealed class MemoLinearGraphDrawer(Size frameSize, int totalFrames, float threshold, DrawerOptions options) : LinearGraphDrawerBase(frameSize, totalFrames, threshold, options)
    {
        private readonly double[] values = new double[totalFrames];

        public int LastSettedValueIndex { get; private set; } = 0;

        public void SetValue(int frameIndex, double value)
        {
            values[frameIndex] = Math.Min(1, value);
            LastSettedValueIndex = frameIndex;
        }

        public void Draw(SKCanvas canvas)
        {
            DrawBackground(canvas);
            DrawAxis(canvas);
            DrawThreshold(canvas);
            int startIndex = Math.Max(0, LastSettedValueIndex - pointsToShow + 1);
            DrawGraph(canvas, values.AsSpan(startIndex, LastSettedValueIndex - startIndex));
        }
    }
}
