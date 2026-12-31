using System.Drawing.Drawing2D;
using MolecularStructureViewer.Services;

namespace MolecularStructureViewer.Controls
{
    /// <summary>
    /// Dernières molécules affichées : miniature, titre et date. Un clic ou Entrée ouvre la ligne.
    /// </summary>
    internal sealed class HistoryList : ListBox
    {
        // Miniatures prêtes à dessiner, dans le même ordre que les lignes. null remplace une miniature illisible.
        private readonly List<Bitmap?> thumbnails = [];
        // Ligne sous la souris, ou -1.
        private int hoveredIndex = -1;
        private bool canOpen = true;

        /// <summary>Signale la ligne ouverte par l’utilisateur. La fenêtre principale relance alors la recherche.</summary>
        internal event Action<SearchHistoryEntry>? EntryChosen;

        internal HistoryList()
        {
            AccessibleName = "Historique";
            BorderStyle = BorderStyle.None;
            Cursor = Cursors.Hand;
            // Les lignes sont dessinées par OnDrawItem, et non par Windows.
            DrawMode = DrawMode.OwnerDrawFixed;
            // Sans ce réglage, OnFormat ne serait pas appelée.
            FormattingEnabled = true;
            IntegralHeight = false;
        }

        // Sans panneau libre, la liste reste lisible mais n’ouvre rien.
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal bool CanOpen
        {
            get => canOpen;
            set
            {
                if (canOpen != value)
                {
                    canOpen = value;
                    Invalidate();
                }
            }
        }

        /// <summary>Remplace toutes les lignes. La molécule choisie le reste si elle figure encore dans la liste.</summary>
        internal void Display(IReadOnlyList<SearchHistoryEntry> entries)
        {
            string? chosenTitle = (SelectedItem as SearchHistoryEntry)?.Title;
            BeginUpdate();
            Items.Clear();
            ReleaseThumbnails();
            hoveredIndex = -1;
            foreach (var entry in entries)
            {
                thumbnails.Add(DecodeThumbnail(entry));
                Items.Add(entry);
                if (entry.Title == chosenTitle)
                {
                    SelectedIndex = Items.Count - 1;
                }
            }
            EndUpdate();
        }

        private static Bitmap? DecodeThumbnail(SearchHistoryEntry entry)
        {
            try
            {
                return PngPreview.Decode(entry.Thumbnail);
            }
            catch (InvalidDataException)
            {
                // Sans miniature lisible, la ligne reste utilisable.
                return null;
            }
        }

        // Ce texte est celui des lecteurs d’écran.
        protected override void OnFormat(ListControlConvertEventArgs e)
        {
            if (e.ListItem is SearchHistoryEntry entry)
            {
                e.Value = $"{entry.Title}, {entry.DescribeDate(DateTime.Now)}";
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            // La hauteur des lignes suit l’échelle de l’écran et la taille du texte choisie dans Windows.
            ItemHeight = Math.Max(LogicalToDeviceUnits(66),
                Theme.BodyFont.Height + Theme.SmallFont.Height + LogicalToDeviceUnits(12));
            base.OnHandleCreated(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            // Au clavier, une ligne doit être choisie pour que la touche Entrée ait un effet.
            if (SelectedIndex < 0 && Items.Count > 0)
            {
                SelectedIndex = 0;
            }

            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            // Un double-clic n’appelle cette méthode qu’une fois : il n’ouvre donc pas un second panneau.
            if (e.Button == MouseButtons.Left)
            {
                Open(LineAt(e.Location));
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                Open(SelectedIndex);
            }
        }

        private void Open(int index)
        {
            if (canOpen && index >= 0)
            {
                EntryChosen?.Invoke((SearchHistoryEntry)Items[index]);
            }
        }

        /// <summary>Donne la ligne située à cet endroit, ou -1.</summary>
        // IndexFromPoint renvoie la dernière ligne pour un clic dans le vide au-dessous.
        private int LineAt(Point location)
        {
            int index = IndexFromPoint(location);
            return index >= 0 && index < Items.Count && GetItemRectangle(index).Contains(location) ? index : -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Hover(LineAt(e.Location));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            Hover(-1);
        }

        /// <summary>Change la ligne survolée et redessine seulement les deux lignes concernées.</summary>
        private void Hover(int index)
        {
            if (index == hoveredIndex)
            {
                return;
            }

            int previous = hoveredIndex;
            hoveredIndex = index;
            foreach (int line in new[] { previous, index })
            {
                if (line >= 0 && line < Items.Count)
                {
                    Invalidate(GetItemRectangle(line));
                }
            }
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count)
            {
                return;
            }

            var entry = (SearchHistoryEntry)Items[e.Index];
            var graphics = e.Graphics;
            bool current = Focused && e.Index == SelectedIndex;
            // Fond, plus clair pour la ligne choisie ou survolée.
            using (var background = new SolidBrush(current || e.Index == hoveredIndex && canOpen ? Theme.Strip : Theme.Rail))
            {
                graphics.FillRectangle(background, e.Bounds);
            }
            // Trait jaune à gauche de la ligne choisie.
            if (current)
            {
                using var marker = new SolidBrush(Theme.Accent);
                graphics.FillRectangle(marker, e.Bounds.X, e.Bounds.Y, LogicalToDeviceUnits(3), e.Bounds.Height);
            }

            // Miniature, sur une plaque blanche.
            var plate = new Rectangle(e.Bounds.X + LogicalToDeviceUnits(16), e.Bounds.Y + (e.Bounds.Height - LogicalToDeviceUnits(54)) / 2,
                LogicalToDeviceUnits(72), LogicalToDeviceUnits(54));
            graphics.FillRectangle(Brushes.White, plate);
            if (thumbnails[e.Index] is { } thumbnail)
            {
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(thumbnail, Rectangle.Inflate(plate, -LogicalToDeviceUnits(4), -LogicalToDeviceUnits(3)));
            }

            // Titre, puis date en dessous. Un texte trop long se termine par des points de suspension.
            const TextFormatFlags format = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                TextFormatFlags.VerticalCenter;
            int left = plate.Right + LogicalToDeviceUnits(12);
            int width = e.Bounds.Right - left;
            int titleHeight = Theme.BodyFont.Height, dateHeight = Theme.SmallFont.Height, gap = LogicalToDeviceUnits(3);
            int top = e.Bounds.Y + (e.Bounds.Height - titleHeight - gap - dateHeight) / 2;
            TextRenderer.DrawText(graphics, entry.Title, Theme.BodyFont,
                new Rectangle(left, top, width, titleHeight),
                canOpen ? Theme.Text : Theme.SoftText, format);
            TextRenderer.DrawText(graphics, entry.DescribeDate(DateTime.Now), Theme.SmallFont,
                new Rectangle(left, top + titleHeight + gap, width, dateHeight), Theme.SoftText, format);
        }

        private void ReleaseThumbnails()
        {
            foreach (var thumbnail in thumbnails)
            {
                thumbnail?.Dispose();
            }
            thumbnails.Clear();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ReleaseThumbnails();
            }

            base.Dispose(disposing);
        }
    }
}
