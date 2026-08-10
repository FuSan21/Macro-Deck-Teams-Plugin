using System.Drawing;
using System.Drawing.Drawing2D;

namespace FuSan21.MacroDeck.Teams
{
    /// <summary>
    /// The toolbar status glyph, drawn at runtime rather than shipped as an image
    /// resource so it stays in step with ExtensionIcon.png and needs no .resx.
    ///
    /// Same mark as the extension icon: layered rounded figures with a dark front tile
    /// carrying a white T. It sits in the Microsoft Teams visual family without copying
    /// the mark — two flat figures rather than Microsoft's gradient stack.
    ///
    /// Rendered in colour while the integration is enabled and in grey when it is off, so
    /// the toolbar shows at a glance whether the plugin is doing anything at all. Call
    /// state is reported in the tooltip rather than the icon, since "switched off" is the
    /// more important thing to be able to see.
    /// </summary>
    internal static class Icons
    {
        private static readonly Color HeadHi = Color.FromArgb(0x9C, 0x9F, 0xFF);
        private static readonly Color HeadLo = Color.FromArgb(0x7B, 0x7B, 0xF5);
        private static readonly Color BodyHi = Color.FromArgb(0x92, 0x9C, 0xFF);
        private static readonly Color BodyLo = Color.FromArgb(0x7A, 0x68, 0xF2);
        private static readonly Color TileHi = Color.FromArgb(0x4A, 0x50, 0xCC);
        private static readonly Color TileLo = Color.FromArgb(0x2B, 0x1D, 0xA0);
        private static readonly Color BgHi = Color.FromArgb(0x6E, 0x74, 0xD8);
        private static readonly Color BgLo = Color.FromArgb(0x3B, 0x3F, 0x9B);

        private static Bitmap _enabled;
        private static Bitmap _disabled;

        public static Bitmap Enabled => _enabled ??= Render(64, colour: true);

        public static Bitmap Disabled => _disabled ??= Render(64, colour: false);

        private static Bitmap Render(int size, bool colour)
        {
            var bitmap = new Bitmap(size, size);
            using var g = Graphics.FromImage(bitmap);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            var u = size / 100f;

            var pad = 5 * u;
            using (var tile = Rounded(new RectangleF(pad, pad, size - pad * 2, size - pad * 2), 23.5f * u))
            {
                Fill(g, tile, Shade(BgHi, colour), Shade(BgLo, colour));
            }

            Ellipse(g, new RectangleF(37 * u, 16 * u, 21 * u, 21 * u), Shade(HeadHi, colour), Shade(HeadLo, colour));
            Ellipse(g, new RectangleF(58 * u, 24 * u, 16 * u, 16 * u), Shade(HeadHi, colour), Shade(HeadLo, colour));

            using (var body = Rounded(new RectangleF(30 * u, 40 * u, 48 * u, 34 * u), 10 * u))
            {
                Fill(g, body, Shade(BodyHi, colour), Shade(BodyLo, colour));
            }

            TTile(g, new RectangleF(17 * u, 42 * u, 34 * u, 34 * u), colour);

            return bitmap;
        }

        private static void TTile(Graphics g, RectangleF r, bool colour)
        {
            using (var path = Rounded(r, r.Width * 0.2f))
            {
                Fill(g, path, Shade(TileHi, colour), Shade(TileLo, colour));
            }

            using var white = new SolidBrush(Color.White);
            var barWidth = r.Width * 0.60f;
            var barHeight = r.Height * 0.135f;
            var barY = r.Y + r.Height * 0.24f;
            g.FillRectangle(white, r.X + (r.Width - barWidth) / 2f, barY, barWidth, barHeight);

            var stemWidth = r.Width * 0.155f;
            g.FillRectangle(white, r.X + (r.Width - stemWidth) / 2f, barY, stemWidth, r.Height * 0.52f);
        }

        /// <summary>
        /// Desaturates to grey for the disconnected state, keeping the original
        /// brightness so the mark stays readable rather than turning into a flat blob.
        /// </summary>
        private static Color Shade(Color c, bool colour)
        {
            if (colour)
            {
                return c;
            }

            var luma = (int)(c.R * 0.299 + c.G * 0.587 + c.B * 0.114);
            return Color.FromArgb(c.A, luma, luma, luma);
        }

        private static void Fill(Graphics g, GraphicsPath path, Color from, Color to)
        {
            var bounds = path.GetBounds();
            bounds.Inflate(1, 1);
            using var brush = new LinearGradientBrush(bounds, from, to, LinearGradientMode.Vertical);
            g.FillPath(brush, path);
        }

        private static void Ellipse(Graphics g, RectangleF r, Color from, Color to)
        {
            using var path = new GraphicsPath();
            path.AddEllipse(r);
            Fill(g, path, from, to);
        }

        private static GraphicsPath Rounded(RectangleF bounds, float radius)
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
