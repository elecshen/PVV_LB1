using SkiaSharp;
using System.Drawing;

namespace PVV_LB1.Drawer
{
    internal sealed class LinearGraphDrawer(Size frameSize, int totalFrames, float threshold, DrawerOptions options) : GraphDrawer(frameSize, ComputeDataWidth(totalFrames), options)
    {
        private const int pointsToShow = 500;
        private readonly double[] values = new double[totalFrames];
        private readonly float threshold = threshold;

        private const float pointSpacing = 1f;
        private const float dataLineThickness = 2f;
        private const float thresholdThickness = 2f;

        private readonly SKPaint linePaint = new()
        {
            Color = SKColors.Cyan,
            StrokeWidth = dataLineThickness,
            Style = SKPaintStyle.Stroke
        };
        private readonly SKPaint thresholdPaint = new()
        {
            Color = new SKColor(255, 165, 0, 200), // оранжевый полупрозрачный
            StrokeWidth = thresholdThickness,
            Style = SKPaintStyle.Stroke
        };

        public int LastSettedValueIndex { get; private set; } = -1;

        private static float ComputeDataWidth(int totalFrames)
        {
            if (totalFrames > pointsToShow)
            {
                return pointsToShow * pointSpacing;
            }
            else
            {
                return totalFrames * pointSpacing;
            }
        }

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
            DrawGraph(canvas);
        }

        private void DrawThreshold(SKCanvas canvas)
        {
            float y = dataStartY + dataHeight * (1f - threshold);

            canvas.DrawLine(dataStartX, y, dataStartX + dataWidth, y, thresholdPaint);
        }

        private void DrawGraph(SKCanvas canvas)
        {
            int startIndex = Math.Max(0, LastSettedValueIndex - pointsToShow + 1);

            using var path = new SKPath();
            float x = dataStartX;
            float y = dataStartY + dataHeight * (1f - (float)values[startIndex]);

            path.MoveTo(x, y);

            for (int i = startIndex + 1, shift = 1; i < LastSettedValueIndex; i++, shift++)
            {
                x = dataStartX + shift * pointSpacing;
                y = dataStartY + dataHeight * (1f - (float)values[i]);

                path.LineTo(x, y);
            }

            canvas.DrawPath(path, linePaint);
        }
    }

}
