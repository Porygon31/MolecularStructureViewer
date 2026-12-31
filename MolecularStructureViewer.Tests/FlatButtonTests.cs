using MolecularStructureViewer.Controls;

namespace MolecularStructureViewer.Tests
{
    /// <summary>Vérifie que le texte d’un bouton est dessiné après son icône, sans la recouvrir.</summary>
    [TestClass]
    public class FlatButtonTests
    {
        [STATestMethod]
        [DataRow("\uE710")]
        [DataRow("\uE9CE")]
        public void Icon_IsDrawnBeforeText(string icon)
        {
            var iconAlone = Draw(icon, "");
            var iconAndText = Draw(icon, "Aide");
            int iconEnd = Array.FindLastIndex(iconAlone, isDrawn => isDrawn);

            Assert.IsGreaterThan(0, iconEnd);
            Assert.AreSequenceEqual(iconAlone[..(iconEnd + 4)], iconAndText[..(iconEnd + 4)]);
            Assert.IsTrue(iconAndText[(iconEnd + 4)..].Any(isDrawn => isDrawn));
        }

        // Pour chaque colonne de pixels, indique si quelque chose y est dessiné.
        private static bool[] Draw(string icon, string text)
        {
            using var button = new FlatButton
            {
                Icon = icon,
                Text = text,
                Size = new Size(200, 38),
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Color.Black,
                ForeColor = Color.White
            };
            button.FlatAppearance.BorderSize = 0;
            using var drawing = new Bitmap(button.Width, button.Height);
            button.DrawToBitmap(drawing, button.ClientRectangle);
            return [.. from x in Enumerable.Range(0, drawing.Width)
                       select Enumerable.Range(0, drawing.Height).Any(y => drawing.GetPixel(x, y).ToArgb() != Color.Black.ToArgb())];
        }
    }
}
