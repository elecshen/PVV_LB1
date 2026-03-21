using SkiaSharp;
using System.Drawing;

namespace PVV_LB1.Drawer
{
    internal class TextDrawer(Size frameSize, DrawerOptions options) : Drawer(frameSize, options)
    {
        static readonly SKPaint paint = new() { Color = SKColors.Red, IsAntialias = true };
        static readonly SKFont font = new() { Size = 40 };

        public void Draw(SKCanvas canvas, string text)
        {
            float startX = 0;
            float startY = 0;

            font.MeasureText(text, out var bounds);

            switch (anchor)
            {
                case DrawerAnchor.TopLeft:
                    startX = xMargin;
                    startY = yMargin;
                    break;
                case DrawerAnchor.TopRight:
                    startX = frameSize.Width - xMargin - bounds.Width;
                    startY = yMargin;
                    break;
                case DrawerAnchor.BottomLeft:
                    startX = xMargin;
                    startY = frameSize.Height - yMargin - bounds.Height;
                    break;
                case DrawerAnchor.BottomRight:
                    startX = frameSize.Width - xMargin - bounds.Width;
                    startY = frameSize.Height - yMargin - bounds.Height;
                    break;
            }

            canvas.DrawText(text, startX, startY, font, paint);
        }
    }

    internal class SceneTextDrawer(Size frameSize, DrawerOptions options) : TextDrawer(frameSize, options)
    {
        public void Draw(SKCanvas canvas, int sceneIdx, double dis)
        {
            base.Draw(canvas, $"Scene: {sceneIdx}, Dis: {dis:F3}");
        }
    }
}
