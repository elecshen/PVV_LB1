using PVV_LB1.SceneCounterParallel;
using SkiaSharp;
using System.Drawing;

namespace PVV_LB1.Drawer
{
    internal sealed class LinearGraphDrawer(Size frameSize, int totalFrames, float threshold, DrawerOptions options) : GraphDrawer(frameSize, ComputeDataWidth(totalFrames), options)
    {
        private const int pointsToShow = 500;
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

        public void Draw(SKCanvas canvas, FrameMetaData[] values, int lastIdx)
        {
            DrawBackground(canvas);
            DrawAxis(canvas);
            DrawThreshold(canvas);
            lastIdx = Math.Min(lastIdx, values.Length - 1);
            var firstIdx = Math.Max(0, lastIdx - pointsToShow + 1);
            DrawGraph(canvas, values, firstIdx, lastIdx);
        }

        private void DrawThreshold(SKCanvas canvas)
        {
            float y = dataStartY + dataHeight * (1f - threshold);

            canvas.DrawLine(dataStartX, y, dataStartX + dataWidth, y, thresholdPaint);
        }

        private void DrawGraph(SKCanvas canvas, FrameMetaData[]values, int fIdx, int lIdx)
        {
            using var path = new SKPath();
            float x = dataStartX;
            float y = dataStartY + dataHeight * (1f - (float)values[fIdx].Distance);

            path.MoveTo(x, y);

            for (int i = fIdx + 1, shift = 1; i <= lIdx; i++, shift++)
            {
                x = dataStartX + shift * pointSpacing;
                y = dataStartY + dataHeight * (1f - (float)values[i].Distance);

                path.LineTo(x, y);
            }

            canvas.DrawPath(path, linePaint);
        }
    }

}
