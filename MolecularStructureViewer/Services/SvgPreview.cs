using System.Xml;
using Svg;

namespace MolecularStructureViewer.Services
{
    /// <summary>
    /// Dessine un SVG déjà contrôlé par SvgValidation, grâce à la bibliothèque SVG.NET. Le panneau garde cet objet pour
    /// redessiner la molécule quand sa taille change.
    /// </summary>
    internal sealed class SvgPreview
    {
        private readonly SvgDocument document;

        // Par précaution, interdit à SVG.NET de charger quoi que ce soit hors du dessin.
        // Ce constructeur statique ne s’exécute qu’une fois, avant le premier usage.
        static SvgPreview()
        {
            SvgDocument.ResolveExternalElements = ExternalType.None;
            SvgDocument.ResolveExternalImages = ExternalType.None;
            SvgDocument.ResolveExternalXmlEntites = ExternalType.None;
        }

        public SvgPreview(string content)
        {
            try
            {
                using var text = new StringReader(content);
                using var reader = XmlReader.Create(text, SvgValidation.CreateReaderSettings());
                document = SvgDocument.Open<SvgDocument>(reader);
            }
            catch (Exception exception)
            {
                throw RenderingFailure(exception);
            }
        }

        /// <summary>Crée la plus grande image qui tient dans la zone, sans déformer le dessin.</summary>
        public Bitmap Draw(Size area)
        {
            try
            {
                SizeF natural = document.GetDimensions();
                if (!float.IsFinite(natural.Width) || !float.IsFinite(natural.Height) || natural.Width <= 0 ||
                    natural.Height <= 0 || area.Width <= 0 || area.Height <= 0)
                {
                    throw new InvalidDataException("Dimensions du SVG invalides.");
                }

                // Limite la taille de l’image, et donc la mémoire utilisée.
                var bounded = new Size(Math.Min(area.Width, 4096), Math.Min(area.Height, 4096));
                // Une seule dimension imposée à SVG.NET conserve le rapport d’origine.
                Bitmap? bitmap = bounded.Width / natural.Width <= bounded.Height / natural.Height
                    ? document.Draw(bounded.Width, 0)
                    : document.Draw(0, bounded.Height);
                return bitmap ?? throw new InvalidDataException("Le SVG ne produit pas d’image.");
            }
            catch (Exception exception) when (exception is not InvalidDataException)
            {
                throw RenderingFailure(exception);
            }
        }

        // SVG.NET peut lever tout type d’exception, même NullReferenceException, sur un fichier pourtant validé.
        private static InvalidDataException RenderingFailure(Exception exception) =>
            new("Le SVG n’a pas pu être affiché.", exception);
    }
}
