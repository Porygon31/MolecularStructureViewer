using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace MolecularStructureViewer.Services
{
    internal static partial class SvgValidation
    {
        internal const int MaxBytes = 512 * 1024;
        private const string SvgNamespace = "http://www.w3.org/2000/svg";
        private const string XlinkNamespace = "http://www.w3.org/1999/xlink";
        private static readonly HashSet<string> Shapes =
            ["path", "line", "rect", "circle", "ellipse", "polyline", "polygon"];
        private static readonly HashSet<string> Containers =
            ["svg", "g", "defs", "text", "tspan", "use", "title", "desc", "metadata", "style"];
        private static readonly HashSet<string> LocalStyleProperties = new(StringComparer.OrdinalIgnoreCase)
        {
            "fill", "fill-rule", "fill-opacity", "stroke", "stroke-width", "stroke-linecap", "stroke-linejoin",
            "stroke-miterlimit", "stroke-dasharray", "stroke-dashoffset", "stroke-opacity", "clip-rule", "opacity", "color"
        };
        private static readonly HashSet<string> MetadataNamespaces =
            ["http://www.w3.org/1999/02/22-rdf-syntax-ns#", "http://creativecommons.org/ns#",
                "http://purl.org/dc/elements/1.1/", "http://purl.org/dc/terms/"];

        internal static XmlReaderSettings CreateReaderSettings() => new()
        {
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null,
            MaxCharactersInDocument = MaxBytes
        };

        internal static (string Content, bool UsesColor) Read(byte[] data)
        {
            if (data.Length > MaxBytes)
            {
                throw new InvalidDataException("Le fichier SVG est trop volumineux.");
            }

            using var stream = new MemoryStream(data, writable: false);
            using (var reader = XmlReader.Create(stream, CreateReaderSettings()))
            {
                int elements = 0;
                while (reader.Read())
                {
                    if (reader.NodeType == XmlNodeType.ProcessingInstruction || reader.Depth > 40
                        || (reader.NodeType == XmlNodeType.Element && ++elements > 2500))
                    {
                        throw new InvalidDataException("Le SVG contient des instructions ou une structure non autorisées.");
                    }
                }
            }

            stream.Position = 0;
            XDocument document;
            using (var reader = XmlReader.Create(stream, CreateReaderSettings()))
            {
                document = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
            }

            if (document.Root?.Name != XName.Get("svg", SvgNamespace))
            {
                throw new InvalidDataException("Le fichier ne contient pas de document SVG.");
            }

            bool usesColor = ValidateDrawing(document.Root);
            var encoding = Encoding.GetEncoding(document.Declaration?.Encoding ?? "utf-8",
                EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
            stream.Position = 0;
            using var textReader = new StreamReader(stream, encoding, detectEncodingFromByteOrderMarks: true);
            string content = textReader.ReadToEnd();
            if (content.Contains("<!DOCTYPE", StringComparison.Ordinal))
            {
                // L’export reprend le document lu sans DTD pour qu’un autre lecteur ne la charge pas.
                using var output = new MemoryStream();
                using (var writer = XmlWriter.Create(output, new XmlWriterSettings
                {
                    Encoding = new UTF8Encoding(false),
                    NewLineHandling = NewLineHandling.None,
                    OmitXmlDeclaration = document.Declaration is null
                }))
                {
                    document.Save(writer);
                }
                return (Encoding.UTF8.GetString(output.ToArray()), usesColor);
            }

            if (encoding.CodePage != Encoding.UTF8.CodePage)
            {
                content = XmlEncoding().Replace(content, "${prefix}UTF-8", 1);
            }
            return (content, usesColor);
        }

        private static bool ValidateDrawing(XElement root)
        {
            var ids = new Dictionary<string, XElement>(StringComparer.Ordinal);
            var references = new List<string>();
            bool usesColor = false;
            bool hasShape = false;
            foreach (var element in root.DescendantsAndSelf())
            {
                string kind = element.Name.LocalName;
                bool isMetadata = MetadataNamespaces.Contains(element.Name.NamespaceName) &&
                    element.Ancestors().Any(ancestor => ancestor.Name == XName.Get("metadata", SvgNamespace));
                if (!isMetadata && (element.Name.NamespaceName != SvgNamespace ||
                    (!Containers.Contains(kind) && !Shapes.Contains(kind))))
                {
                    throw new InvalidDataException("Le SVG contient un élément non pris en charge.");
                }

                hasShape |= !isMetadata && Shapes.Contains(kind);
                if (!isMetadata && kind == "style")
                {
                    usesColor |= ValidateStyleSheet(element);
                }

                foreach (var attribute in element.Attributes().Where(attribute => !attribute.IsNamespaceDeclaration))
                {
                    string name = attribute.Name.LocalName;
                    string value = attribute.Value.Trim();
                    if (name.StartsWith("on", StringComparison.OrdinalIgnoreCase) || name is "base" or "src" ||
                        UrlFunction().IsMatch(value) || !isMetadata && (value.Contains('\\') || value.Contains('@')))
                    {
                        throw new InvalidDataException("Le SVG contient une référence ou une action non autorisée.");
                    }

                    if (name == "href")
                    {
                        if (isMetadata || kind != "use" ||
                            (attribute.Name.NamespaceName != "" && attribute.Name.NamespaceName != XlinkNamespace) ||
                            !Fragment().IsMatch(value))
                        {
                            throw new InvalidDataException("Les références SVG doivent pointer vers un tracé du même fichier.");
                        }
                        references.Add(value[1..]);
                    }
                    else if (!isMetadata && name == "id" && !ids.TryAdd(value, element))
                    {
                        throw new InvalidDataException("Le SVG contient des identifiants en double.");
                    }
                    else if (!isMetadata && name == "style")
                    {
                        if (value.Contains("/*", StringComparison.Ordinal))
                        {
                            throw new InvalidDataException("Le SVG contient un style non autorisé.");
                        }

                        foreach (string declaration in value.Split(';', StringSplitOptions.RemoveEmptyEntries))
                        {
                            var parts = declaration.Split(':', 2, StringSplitOptions.TrimEntries);
                            if (parts.Length == 2 && parts[0] is "fill" or "stroke" or "color")
                            {
                                usesColor |= IsColored(parts[1]);
                            }
                        }
                    }
                    else if (!isMetadata && name is "fill" or "stroke" or "color")
                    {
                        usesColor |= IsColored(value);
                    }
                }
            }

            // Les références vers un groupe ou une autre instance pourraient former une boucle de rendu.
            if (!hasShape || references.Any(id => !ids.TryGetValue(id, out var target) ||
                !Shapes.Contains(target.Name.LocalName) || target.HasElements))
            {
                throw new InvalidDataException("Le SVG ne contient pas de tracé exploitable ou ses références sont invalides.");
            }

            return usesColor;
        }

        private static bool ValidateStyleSheet(XElement element)
        {
            string css = element.Value.Trim();
            if (element.HasElements || (string?)element.Attribute("type") is not (null or "text/css"))
            {
                throw new InvalidDataException("Le SVG contient une feuille de style non autorisée.");
            }
            if (css.Length == 0)
            {
                return false;
            }
            if (!css.EndsWith('}'))
            {
                throw new InvalidDataException("Le SVG contient une feuille de style invalide.");
            }

            // Accepte uniquement les classes locales et les propriétés de tracé sans ressources.
            bool usesColor = false;
            foreach (string rule in css[..^1].Split('}', StringSplitOptions.TrimEntries))
            {
                var sections = rule.Split('{', 2, StringSplitOptions.TrimEntries);
                if (sections.Length != 2 || !ClassSelectors().IsMatch(sections[0]))
                {
                    throw new InvalidDataException("Le SVG contient une règle de style non autorisée.");
                }

                foreach (string declaration in sections[1].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    var parts = declaration.Split(':', 2, StringSplitOptions.TrimEntries);
                    if (parts.Length != 2 || !LocalStyleProperties.Contains(parts[0]) || !LocalStyleValue().IsMatch(parts[1]))
                    {
                        throw new InvalidDataException("Le SVG contient une propriété de style non autorisée.");
                    }
                    if (parts[0].ToLowerInvariant() is "fill" or "stroke" or "color")
                    {
                        usesColor |= IsColored(parts[1]);
                    }
                }
            }
            return usesColor;
        }

        private static bool IsColored(string value)
        {
            if (value.Equals("none", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("inherit", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("currentColor", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("transparent", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            try
            {
                var color = ColorTranslator.FromHtml(value);
                return color.IsEmpty || color.R != color.G || color.G != color.B;
            }
            catch (Exception exception) when (exception is ArgumentException or FormatException)
            {
                return true;
            }
        }

        [GeneratedRegex(@"^(?<prefix><\?xml\s+[^?]*?\bencoding\s*=\s*['""])[^'""]+", RegexOptions.IgnoreCase)]
        private static partial Regex XmlEncoding();

        [GeneratedRegex(@"url\s*\(", RegexOptions.IgnoreCase)]
        private static partial Regex UrlFunction();

        [GeneratedRegex(@"\A#[\w.:-]+\z", RegexOptions.CultureInvariant)]
        private static partial Regex Fragment();

        [GeneratedRegex(@"\A\.[a-z_][a-z0-9_-]*(?:\s*,\s*\.[a-z_][a-z0-9_-]*)*\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
        private static partial Regex ClassSelectors();

        [GeneratedRegex(@"\A(?:[a-z0-9#%+.,\s-]+|rgba?\([0-9%+.,\s-]+\))\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
        private static partial Regex LocalStyleValue();
    }
}
