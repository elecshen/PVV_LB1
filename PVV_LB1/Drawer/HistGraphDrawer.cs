using SkiaSharp;
using System.Drawing;

namespace PVV_LB1.Drawer
{
    internal sealed class HistGraphDrawer(Size frameSize, int n, DrawerOptions options) : GraphDrawer(frameSize, ComputeDataWidth(n), options)
    {
        private const float barWidth = 20f;
        private const float barSpacing = 4f;

        private static readonly SKColor[] channelColors = [new SKColor(255, 0, 0), new SKColor(0, 255, 0), new SKColor(0, 0, 255)];
        private static readonly SKPaint barPaint = new() { Style = SKPaintStyle.Fill, IsAntialias = true };

        private static float ComputeDataWidth(int n)
        {
            return (barWidth + barSpacing) * (3 * n) - barSpacing;
        }

        public void Draw(SKCanvas canvas, double[] histogram)
        {
            DrawBackground(canvas);
            DrawAxis(canvas);
            DrawBars(canvas, histogram);
        }

        public void DrawBars(SKCanvas canvas, double[] histogram)
        {
            for (int c = 0; c < 3; c++)
            {
                barPaint.Color = channelColors[c];

                for (int i = 0; i < n; i++)
                {
                    float x = dataStartX + (barWidth + barSpacing) * (c * n + i);
                    float barHeight = (float)(histogram[c * n + i] * dataHeight);
                    canvas.DrawRect(x, dataStartY + dataHeight - barHeight, barWidth, barHeight, barPaint);
                }
            }
        }
    }
}
