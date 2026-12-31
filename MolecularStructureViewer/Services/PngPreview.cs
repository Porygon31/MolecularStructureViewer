using System.Buffers.Binary;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace MolecularStructureViewer.Services
{
    /// <summary>Contrôle et ouvre une image PNG : image de secours de Wikipédia ou miniature de l’historique.</summary>
    internal static class PngPreview
    {
        internal const int MaxBytes = 4 * 1024 * 1024;
        // Un petit fichier peut annoncer une image immense, qui remplirait la mémoire une fois ouverte.
        private const int MaxDimension = 4096;

        /// <summary>Vérifie le début du fichier, sans ouvrir l’image.</summary>
        /// <returns>La largeur et la hauteur annoncées. Un fichier refusé est signalé par une exception.</returns>
        internal static (uint Width, uint Height) ValidateHeader(byte[]? data)
        {
            // Un PNG commence toujours par ces 8 octets, suivis d’un bloc IHDR de 13 octets qui donne ses dimensions.
            ReadOnlySpan<byte> signature = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];
            if (data is null || data.Length is < 33 or > MaxBytes || !data.AsSpan().StartsWith(signature) ||
                BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(8, 4)) != 13 || !data.AsSpan(12, 4).SequenceEqual("IHDR"u8))
            {
                throw new InvalidDataException("Le fichier reçu n’est pas un PNG valide.");
            }

            // L’en-tête IHDR permet de limiter les dimensions avant toute allocation par le décodeur.
            uint width = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(16, 4));
            uint height = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(20, 4));
            if (width is 0 or > MaxDimension || height is 0 or > MaxDimension)
            {
                throw new InvalidDataException("Les dimensions du PNG Wikimedia sont hors limites.");
            }

            return (width, height);
        }

        /// <summary>Ouvre l’image après contrôle. Un fichier illisible est signalé par InvalidDataException.</summary>
        internal static Bitmap Decode(byte[]? data)
        {
            var (width, height) = ValidateHeader(data);
            try
            {
                using var stream = new MemoryStream(data!, writable: false);
                using var image = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: true);
                if (image.RawFormat.Guid != ImageFormat.Png.Guid || image.Width != width || image.Height != height)
                {
                    throw new InvalidDataException("Le fichier reçu n’est pas un PNG valide.");
                }

                // La PictureBox possède une copie indépendante du flux de téléchargement.
                return new Bitmap(image);
            }
            catch (Exception exception) when (exception is ArgumentException or ExternalException or OutOfMemoryException)
            {
                throw new InvalidDataException("Le PNG Wikimedia n’a pas pu être décodé.", exception);
            }
        }
    }
}
