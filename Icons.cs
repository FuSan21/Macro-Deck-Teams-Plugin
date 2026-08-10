using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace FuSan21.MacroDeck.Teams
{
    /// <summary>
    /// The status glyphs are drawn at runtime rather than shipped as image resources,
    /// which keeps the plugin free of Microsoft brand assets and avoids a .resx.
    /// </summary>
    internal static class Icons
    {
        private static readonly Color ConnectedColor = Color.FromArgb(0x62, 0x64, 0xA7);
        private static readonly Color DisconnectedColor = Color.FromArgb(0x6E, 0x6E, 0x6E);

        private static Bitmap _connected;
        private static Bitmap _disconnected;

        public static Bitmap Connected => _connected ??= Render(ConnectedColor);

        public static Bitmap Disconnected => _disconnected ??= Render(DisconnectedColor);

        private static Bitmap Render(Color color)
        {
            const int size = 64;
            var bitmap = new Bitmap(size, size);

            using var graphics = Graphics.FromImage(bitmap);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            graphics.Clear(Color.Transparent);

            using (var brush = new SolidBrush(color))
            using (var path = RoundedRect(new Rectangle(6, 6, size - 12, size - 12), 10))
            {
                graphics.FillPath(brush, path);
            }

            using (var font = new Font("Segoe UI", 30f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var format = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            })
            {
                graphics.DrawString("T", font, Brushes.White, new RectangleF(6, 6, size - 12, size - 12), format);
            }

            return bitmap;
        }

        private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            var diameter = radius * 2;
            var path = new GraphicsPath();

            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();

            return path;
        }
    }
}
