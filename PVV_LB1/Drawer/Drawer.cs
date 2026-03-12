using System.Drawing;

namespace PVV_LB1.Drawer
{
    enum DrawerAnchor
    {
        TopLeft, TopRight, BottomLeft, BottomRight
    }

    internal record DrawerOptions
    {
        public DrawerAnchor Anchor { get; init; } = DrawerAnchor.TopLeft;
        public int Size
        {
            get; init
            {
                if (value < 1) value = 1;

                field = value;
            }
        } = 1;
        public float XMargin { get; init; } = 50f;
        public float YMargin { get; init; } = 50f;
        public required Size FrameSize { get; set; }
    }

    internal abstract class Drawer(DrawerOptions options)
    {
        protected readonly DrawerAnchor anchor = options.Anchor;
        protected readonly int size = options.Size;
        protected readonly float xMargin = options.XMargin;
        protected readonly float yMargin = options.YMargin;
        protected readonly Size frameSize = options.FrameSize;
    }
}