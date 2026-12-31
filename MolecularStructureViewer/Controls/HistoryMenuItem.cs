using System.Drawing.Drawing2D;
using MolecularStructureViewer.Services;

namespace MolecularStructureViewer.Controls
{
    /// <summary>
    /// Ligne illustrée du menu Historique : miniature, titre et date.
    /// </summary>
    internal sealed class HistoryMenuItem : ToolStripMenuItem
    {
        internal const int LogicalWidth = 320;
        // Les lignes ont une hauteur fixe : une police de menu agrandie par Windows y serait coupée.
        private readonly Font titleFont = new("Segoe UI", 10F, FontStyle.Bold);
        private readonly Font dateFont = new("Segoe UI", 9F);
        private readonly string date;
        private readonly Bitmap? thumbnail;

        internal HistoryMenuItem(SearchHistoryEntry entry, DateTime now) : base(entry.Title)
        {
            date = entry.DescribeDate(now);
            AccessibleName = $"{entry.Title}, {date}";
            try
            {
                thumbnail = PngPreview.Decode(entry.Thumbnail);
            }
            catch (InvalidDataException)
            {
                // Sans miniature lisible, la ligne reste utilisable.
            }
        }

        public override Size GetPreferredSize(Size constrainingSize) => new(Scale(LogicalWidth), Scale(60));

        protected override void OnPaint(PaintEventArgs e)
        {
            var graphics = e.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.FillRectangle(SystemBrushes.Window, new Rectangle(Point.Empty, Size));

            bool highlighted = Selected && Enabled;
            bool highContrast = SystemInformation.HighContrast;
            if (highlighted)
            {
                using var background = new SolidBrush(highContrast ? SystemColors.Highlight : Color.FromArgb(0xE5, 0xF1, 0xFB));
                using var outline = RoundedRectangle(
                    new Rectangle(Scale(4), Scale(2), Width - Scale(8), Height - Scale(4)), Scale(6));
                graphics.FillPath(background, outline);
            }

            var frame = new Rectangle(Scale(12), Scale(6), Scale(64), Scale(48));
            using (var outline = RoundedRectangle(frame, Scale(5)))
            using (var border = new Pen(Color.FromArgb(0xD6, 0xDB, 0xE1)))
            {
                graphics.FillPath(Brushes.White, outline);
                if (thumbnail is not null)
                {
                    graphics.DrawImage(thumbnail, Rectangle.Inflate(frame, -Scale(3), -Scale(3)));
                }
                graphics.DrawPath(border, outline);
            }

            Color titleColor = !Enabled ? SystemColors.GrayText
                : highlighted && highContrast ? SystemColors.HighlightText : SystemColors.WindowText;
            Color dateColor = highlighted && highContrast ? SystemColors.HighlightText : SystemColors.GrayText;
            const TextFormatFlags format = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter;
            int left = frame.Right + Scale(12);
            int width = Width - left - Scale(12);
            TextRenderer.DrawText(graphics, Text, titleFont, new Rectangle(left, Scale(9), width, Scale(22)), titleColor, format);
            TextRenderer.DrawText(graphics, date, dateFont, new Rectangle(left, Scale(31), width, Scale(18)), dateColor, format);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                titleFont.Dispose();
                dateFont.Dispose();
                thumbnail?.Dispose();
            }

            base.Dispose(disposing);
        }

        private int Scale(int value) => value * (Owner?.DeviceDpi ?? 96) / 96;

        private static GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            path.AddRoundedRectangle(bounds, new Size(2 * radius, 2 * radius));
            return path;
        }
    }
}
