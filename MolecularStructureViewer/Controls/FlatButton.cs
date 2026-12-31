using System.ComponentModel;

namespace MolecularStructureViewer.Controls
{
    /// <summary>
    /// Bouton plat qui garde les couleurs de <see cref="Theme"/>. En mode sombre, WinForms impose les siennes au bouton standard.
    /// </summary>
    internal sealed class FlatButton : Button
    {
        private bool isHovered;

        /// <summary>Caractère de la police d’icônes de Windows, ignoré par les lecteurs d’écran.</summary>
        [DefaultValue("")]
        public string Icon { get; set; } = "";

        // Windows appelle de lui-même les fonctions dont le nom commence par On, ici quand la souris arrive sur le bouton.
        // Invalidate lui demande de redessiner le bouton, pour changer la couleur de son fond.
        protected override void OnMouseEnter(EventArgs e)
        {
            isHovered = true;
            base.OnMouseEnter(e);
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            isHovered = false;
            base.OnMouseLeave(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using var background = new SolidBrush(isHovered ? FlatAppearance.MouseOverBackColor : BackColor);
            e.Graphics.FillRectangle(background, ClientRectangle);
            if (FlatAppearance.BorderSize > 0)
            {
                using var border = new Pen(FlatAppearance.BorderColor);
                e.Graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
            }

            var text = Rectangle.FromLTRB(Padding.Left, 0, Width - Padding.Right, Height);
            // L’icône se place à gauche. Le texte occupe la place restante.
            if (Icon.Length > 0)
            {
                const TextFormatFlags iconFormat = TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter;
                // Un pixel plus bas, l’icône s’aligne sur le milieu des lettres.
                text.Offset(LogicalToDeviceUnits(3), LogicalToDeviceUnits(1));
                TextRenderer.DrawText(e.Graphics, Icon, Theme.IconFont, text, ForeColor, iconFormat);
                text = Rectangle.FromLTRB(text.X + LogicalToDeviceUnits(6) +
                    TextRenderer.MeasureText(e.Graphics, Icon, Theme.IconFont, Size.Empty, iconFormat).Width, 0, text.Right, Height);
            }

            TextRenderer.DrawText(e.Graphics, Text, Font, text, ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                (TextAlign == ContentAlignment.MiddleLeft ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter));
            // Cadre intérieur, visible quand le bouton est atteint au clavier.
            if (Focused && ShowFocusCues)
            {
                int inside = LogicalToDeviceUnits(3);
                using var focus = new Pen(ForeColor);
                e.Graphics.DrawRectangle(focus, inside, inside, Width - 1 - 2 * inside, Height - 1 - 2 * inside);
            }
        }
    }
}
