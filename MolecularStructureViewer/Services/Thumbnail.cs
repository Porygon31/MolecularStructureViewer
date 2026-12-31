using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace MolecularStructureViewer.Services
{
    /// <summary>Réduit le dessin d’une molécule pour la liste de l’historique.</summary>
    internal static class Thumbnail
    {
        // Trois fois la taille affichée dans l’historique, pour rester nette jusqu’à une échelle Windows de 300 %.
        private const int Width = 192;
        private const int Height = 144;

        /// <returns>Un PNG sur fond blanc, ou <see langword="null"/> si l’image ne peut pas être réduite.</returns>
        internal static byte[]? TryCreate(Image image)
        {
            try
            {
                using var thumbnail = new Bitmap(Width, Height);
                using (var graphics = Graphics.FromImage(thumbnail))
                {
                    graphics.Clear(Color.White);
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    // Garde les proportions et centre le dessin.
                    float scale = Math.Min((float)Width / image.Width, (float)Height / image.Height);
                    var size = new SizeF(image.Width * scale, image.Height * scale);
                    graphics.DrawImage(image, (Width - size.Width) / 2, (Height - size.Height) / 2, size.Width, size.Height);
                }

                using var stream = new MemoryStream();
                thumbnail.Save(stream, ImageFormat.Png);
                return stream.ToArray();
            }
            catch (Exception exception) when (exception is ArgumentException or ExternalException or OutOfMemoryException)
            {
                // Une miniature manquante ne doit pas faire échouer la recherche.
                return null;
            }
        }
    }
}
