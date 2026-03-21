using SkiaSharp;
using System.Drawing;

namespace PVV_LB1.Drawer
{
    internal abstract class GraphDrawer : Drawer
    {
        protected readonly struct Tick(string label, float value, float textWidth)
        {
            public string Label { get; } = label;
            public float Value { get; } = value;
            public float TextWidth { get; } = textWidth;
        }

        protected const float leftMargin = 50f;
        protected const float rightMargin = 20f;
        protected const float topMargin = 20f;
        protected const float bottomMargin = 40f;

        protected const float maxYMarker = 1f;
        protected const float minYMarker = 0f;
        protected const float yMarkerRightMargin = 5f;
        protected static readonly Tick[] yTicks;
        protected const float yTickStep = 0.1f;
        protected const float yTickSpacing = 20f;

        protected static readonly SKPaint tickLinePaint = new() { Color = new(128, 128, 128, 64), StrokeWidth = 1, Style = SKPaintStyle.Stroke };
        protected static readonly SKPaint axisLinePaint = new() { Color = SKColors.White, StrokeWidth = 2, Style = SKPaintStyle.Stroke };
        protected static readonly SKPaint markerTextPaint = new() { Color = SKColors.White, IsAntialias = true };
        protected static readonly SKPaint bgPaint = new() { Color = new(0, 0, 0, 128), Style = SKPaintStyle.Fill };
        protected static readonly SKFont markerFont = new() { Size = 12 };

        protected static readonly float dataHeight;
        protected static readonly float yMarkerWidth;

        protected readonly float yTickStartX;
        protected readonly float yTickStartY;

        protected readonly float dataStartX;
        protected readonly float dataStartY;
        protected readonly float dataWidth;

        protected readonly float plotWidth;
        protected readonly float plotHeight;
        protected readonly float startX;
        protected readonly float startY;

        static GraphDrawer()
        {
            dataHeight = yTickSpacing * Enumerable.Sequence(minYMarker, maxYMarker, yTickStep).Count();

            yTicks = [.. Enumerable.Sequence(minYMarker, maxYMarker + 0.5f * yTickStep, yTickStep).Select((v) =>
            {
                var label = v.ToString("0.0");
                float textWidth = markerFont.MeasureText(label);
                return new Tick(label, v, textWidth);
            })];

            yMarkerWidth = yTicks.Max((v) => v.TextWidth) + yMarkerRightMargin;
        }

        protected GraphDrawer(Size frameSize, float dataWidth, DrawerOptions options) : base(frameSize, options)
        {
            this.dataWidth = dataWidth;
            plotWidth = dataWidth + yMarkerWidth + leftMargin + rightMargin;
            plotHeight = dataHeight + topMargin + bottomMargin;

            switch (anchor)
            {
                case DrawerAnchor.TopLeft:
                    startX = xMargin;
                    startY = yMargin;
                    break;
                case DrawerAnchor.TopRight:
                    startX = frameSize.Width - xMargin - plotWidth;
                    startY = yMargin;
                    break;
                case DrawerAnchor.BottomLeft:
                    startX = xMargin;
                    startY = frameSize.Height - yMargin - plotHeight;
                    break;
                case DrawerAnchor.BottomRight:
                    startX = frameSize.Width - xMargin - plotWidth;
                    startY = frameSize.Height - yMargin - plotHeight;
                    break;
            }

            yTickStartX = startX + leftMargin;
            yTickStartY = startY + topMargin;

            dataStartX = yTickStartX + yMarkerWidth;
            dataStartY = yTickStartY;
        }

        protected void DrawBackground(SKCanvas canvas)
        {
            canvas.DrawRect(startX, startY, plotWidth, plotHeight, bgPaint);
        }

        protected void DrawAxis(SKCanvas canvas)
        {
            foreach (var tick in yTicks)
            {
                float y = yTickStartY + dataHeight * (1 - tick.Value / maxYMarker);
                canvas.DrawLine(dataStartX, y, dataStartX + dataWidth, y, tickLinePaint);

                canvas.DrawText(tick.Label, yTickStartX + yMarkerWidth - tick.TextWidth - yMarkerRightMargin, y, markerFont, markerTextPaint);

            }

            canvas.DrawLine(dataStartX, dataStartY, dataStartX, dataStartY + dataHeight, axisLinePaint); // Y-axis
            canvas.DrawLine(dataStartX, dataStartY + dataHeight, dataStartX + dataWidth, dataStartY + dataHeight, axisLinePaint); // X-axis
        }
    }
}
