using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Svg;

namespace MolecularStructureViewer.Services
{
    internal static partial class SvgValidation
    {
        internal const int MaxBytes = 512 * 1024;
        private const int MaxReferenceDepth = 24;
        private const int MaxExpandedElements = 40_000;
        private const string SvgNamespace = "http://www.w3.org/2000/svg";
        private const string XlinkNamespace = "http://www.w3.org/1999/xlink";
        private const string SodipodiNamespace = "http://sodipodi.sourceforge.net/DTD/sodipodi-0.dtd";
        private const string InkscapeNamespace = "http://www.inkscape.org/namespaces/inkscape";
        private static readonly XName Defs = XName.Get("defs", SvgNamespace);
        private static readonly XName ClipPath = XName.Get("clipPath", SvgNamespace);
        private static readonly XName Pattern = XName.Get("pattern", SvgNamespace);
        private static readonly XName Marker = XName.Get("marker", SvgNamespace);
        private static readonly XName Symbol = XName.Get("symbol", SvgNamespace);
        private static readonly XName EditorView = XName.Get("namedview", SodipodiNamespace);
        private static readonly XName EditorGuide = XName.Get("guide", SodipodiNamespace);
        // Chemins notés par les éditeurs, sans effet sur le dessin. SVG.NET ignore l’espace de noms des attributs :
        // inkscape:style agit comme style et doit rester contrôlé.
        private static readonly HashSet<XName> EditorFilePaths =
            [XName.Get("docbase", SodipodiNamespace), XName.Get("docname", SodipodiNamespace),
                XName.Get("export-filename", InkscapeNamespace)];
        private static readonly XName ChemicalEditorDocument = XName.Get("cdml", "http://www.freesoftware.fsf.org/bkchem/cdml");
        private static readonly XName Image = XName.Get("image", SvgNamespace);
        private static readonly XName ImageLink = XName.Get("href", XlinkNamespace);
        private static readonly HashSet<string> Shapes =
            ["path", "line", "rect", "circle", "ellipse", "polyline", "polygon"];
        private static readonly HashSet<string> Containers =
            ["svg", "g", "defs", "text", "tspan", "use", "title", "desc", "metadata", "style",
                "clipPath", "marker", "pattern", "symbol"];
        private static readonly HashSet<string> LocalStyleProperties = new(StringComparer.OrdinalIgnoreCase)
        {
            "fill", "fill-rule", "fill-opacity", "stroke", "stroke-width", "stroke-linecap", "stroke-linejoin",
            "stroke-miterlimit", "stroke-dasharray", "stroke-dashoffset", "stroke-opacity", "clip-rule", "opacity", "color",
            "font-family", "font-size", "font-style", "font-weight", "font-variant", "line-height", "text-anchor"
        };
        private static readonly HashSet<string> MetadataNamespaces =
            ["http://www.w3.org/1999/02/22-rdf-syntax-ns#", "http://creativecommons.org/ns#",
                "http://purl.org/dc/elements/1.1/", "http://purl.org/dc/terms/", "http://web.resource.org/cc/",
                "http://ns.adobe.com/SaveForWeb/1.0/"];

        internal static XmlReaderSettings CreateReaderSettings() => new()
        {
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null,
            MaxCharactersInDocument = MaxBytes
        };

        internal static (string? Content, bool UsesColor, byte[]? EmbeddedPng) Read(byte[] data)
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

            if (TryExtractPng(document.Root) is { } png)
            {
                return (null, false, png);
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
                return (Encoding.UTF8.GetString(output.ToArray()), usesColor, null);
            }

            if (encoding.CodePage != Encoding.UTF8.CodePage)
            {
                content = XmlEncoding().Replace(content, "${prefix}UTF-8", 1);
            }
            return (content, usesColor, null);
        }

        private static byte[]? TryExtractPng(XElement root)
        {
            // Un conteneur raster simple ne passe pas au moteur SVG. Seuls les octets du PNG sont lus.
            var content = root.Elements().Where(element => element.Name.NamespaceName != SvgNamespace ||
                element.Name.LocalName is not ("title" or "desc" or "metadata")).Take(2).ToArray();
            if (content is not [var image] || image.Name != Image || image.HasElements ||
                root.Attributes().Any(attribute => !attribute.IsNamespaceDeclaration &&
                    attribute.Name.ToString() is not ("id" or "data-name" or "width" or "height" or "viewBox" or
                        "preserveAspectRatio" or "version")) ||
                image.Attributes().Any(attribute => !attribute.IsNamespaceDeclaration && attribute.Name != ImageLink &&
                    attribute.Name.ToString() is not ("href" or "id" or "width" or "height" or "x" or "y" or
                        "preserveAspectRatio" or "transform")) ||
                !IsUniformScale((string?)image.Attribute("transform")))
            {
                return null;
            }

            var links = image.Attributes().Where(attribute => attribute.Name == "href" || attribute.Name == ImageLink)
                .ToArray();
            const string prefix = "data:image/png;base64,";
            if (links is not [var link] || !link.Value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            byte[] png;
            try
            {
                png = Convert.FromBase64String(link.Value[prefix.Length..]);
            }
            catch (FormatException exception)
            {
                throw new InvalidDataException("Le PNG intégré au SVG est invalide.", exception);
            }

            PngPreview.ValidateHeader(png);
            return png;
        }

        private static bool IsUniformScale(string? transform)
        {
            if (transform is null)
            {
                return true;
            }
            if (!transform.StartsWith("scale(", StringComparison.Ordinal) || !transform.EndsWith(')'))
            {
                return false;
            }

            var factors = transform[6..^1].Split([',', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
            return factors.Length is 1 or 2 &&
                double.TryParse(factors[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double first) &&
                double.IsFinite(first) && first > 0 &&
                (factors.Length == 1 ||
                    double.TryParse(factors[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double second) && second == first);
        }

        private static bool ValidateDrawing(XElement root)
        {
            var ids = new Dictionary<string, XElement>(StringComparer.Ordinal);
            var references = new List<DrawingReference>();
            bool usesColor = false;
            bool hasShape = false;
            foreach (var element in root.DescendantsAndSelf())
            {
                string kind = element.Name.LocalName;
                bool isMetadata = IsEditorMetadata(element, root) ||
                    (MetadataNamespaces.Contains(element.Name.NamespaceName) &&
                        element.Ancestors().Any(ancestor => ancestor.Name == XName.Get("metadata", SvgNamespace)));
                if (element.Name == Image)
                {
                    throw new SvgImageElementException();
                }

                if (!isMetadata && (element.Name.NamespaceName != SvgNamespace ||
                    (!Containers.Contains(kind) && !Shapes.Contains(kind))))
                {
                    throw new InvalidDataException("Le SVG contient un élément non pris en charge.");
                }

                // Une découpe ne peut contenir que des formes simples, sans références vers d’autres éléments.
                if (element.Name == ClipPath && element.Elements().Any(child =>
                    child.Name.NamespaceName != SvgNamespace || !Shapes.Contains(child.Name.LocalName) || child.HasElements))
                {
                    throw new InvalidDataException("Le SVG contient une définition de découpe non prise en charge.");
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
                        !isMetadata && (value.Contains('@') || value.Contains('\\')) &&
                            !EditorFilePaths.Contains(attribute.Name))
                    {
                        throw new InvalidDataException("Le SVG contient une référence ou une action non autorisée.");
                    }

                    if (!isMetadata && attribute.Name == "style")
                    {
                        usesColor |= ValidateInlineStyle(element, value, references);
                        continue;
                    }

                    if (AddLocalUrl(element, isMetadata ? "" : attribute.Name.ToString(), value, references))
                    {
                        continue;
                    }

                    if (name == "href")
                    {
                        if (isMetadata || kind is not ("use" or "pattern") ||
                            (attribute.Name.NamespaceName != "" && attribute.Name.NamespaceName != XlinkNamespace) ||
                            !Fragment().IsMatch(value))
                        {
                            throw new InvalidDataException("Les références SVG doivent pointer vers un tracé du même fichier.");
                        }
                        references.Add(new DrawingReference(element, value[1..],
                            kind == "use" ? ReferenceKind.Use : ReferenceKind.Pattern));
                    }
                    else if (!isMetadata && name == "id" && !ids.TryAdd(value, element))
                    {
                        throw new InvalidDataException("Le SVG contient des identifiants en double.");
                    }
                    else if (!isMetadata && name is "fill" or "stroke" or "color")
                    {
                        usesColor |= IsColored(value);
                    }
                }
            }

            if (!hasShape)
            {
                throw new InvalidDataException("Le SVG ne contient pas de tracé exploitable.");
            }

            ValidateReferences(root, ids, references);
            return usesColor;
        }

        private static bool IsEditorMetadata(XElement element, XElement root) =>
            (element.Name == EditorView && element.Parent == root) ||
            (element.Name == EditorGuide && element.Parent?.Name == EditorView &&
                element.Parent.Parent == root && !element.HasElements) ||
            (element.Name.NamespaceName == InkscapeNamespace && element.Name.LocalName is "perspective" or "path-effect" &&
                element.Parent?.Name == Defs && !element.HasElements) ||
            (element.Name.Namespace == ChemicalEditorDocument.Namespace &&
                element.AncestorsAndSelf().Any(node => node.Name == ChemicalEditorDocument && node.Parent == root));

        private static bool ValidateInlineStyle(XElement element, string style, List<DrawingReference> references)
        {
            if (style.Contains("/*", StringComparison.Ordinal))
            {
                throw new InvalidDataException("Le SVG contient un style non autorisé.");
            }

            bool usesColor = false;
            foreach (string declaration in style.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = declaration.Split(':', 2, StringSplitOptions.TrimEntries);
                string property = parts.Length == 2 ? parts[0].ToLowerInvariant() : "";
                string value = parts[^1];
                if (!AddLocalUrl(element, property, value, references) && property is "fill" or "stroke" or "color")
                {
                    usesColor |= IsColored(value);
                }
            }

            return usesColor;
        }

        private static bool AddLocalUrl(XElement element, string property, string value, List<DrawingReference> references)
        {
            var kind = property switch
            {
                "clip-path" => ReferenceKind.Clip,
                "fill" or "stroke" => ReferenceKind.Pattern,
                "marker" or "marker-start" or "marker-mid" or "marker-end" => ReferenceKind.Marker,
                _ => ReferenceKind.None
            };
            if (!UrlFunction().IsMatch(value) &&
                (!(kind is ReferenceKind.Clip or ReferenceKind.Marker) || value is "none" or "inherit"))
            {
                return false;
            }

            var match = LocalUrl().Match(value);
            if (kind == ReferenceKind.None || !match.Success)
            {
                throw new InvalidDataException("Le SVG contient une référence ou une action non autorisée.");
            }
            references.Add(new DrawingReference(element, match.Groups["id"].Value, kind));
            return true;
        }

        private static void ValidateReferences(XElement root, Dictionary<string, XElement> ids,
            List<DrawingReference> references)
        {
            var links = new Dictionary<XElement, List<XElement>>();
            foreach (var reference in references)
            {
                if (!ids.TryGetValue(reference.Id, out var target) || !IsReferenceTarget(target, reference.Kind))
                {
                    throw new InvalidDataException("Le SVG contient une référence locale invalide.");
                }
                if (!links.TryGetValue(reference.Source, out var targets))
                {
                    targets = [];
                    links.Add(reference.Source, targets);
                }
                targets.Add(target);
            }

            // Les motifs, marqueurs et symboles peuvent se référencer. Borner le graphe avant le rendu.
            var active = new HashSet<XElement>();
            var expanded = new Dictionary<XElement, (int Count, int Depth)>();
            Measure(root, 0);

            (int Count, int Depth) Measure(XElement element, int level)
            {
                if (level > MaxReferenceDepth)
                {
                    throw new InvalidDataException("Les références SVG sont trop imbriquées.");
                }
                if (expanded.TryGetValue(element, out var known))
                {
                    return known;
                }
                if (!active.Add(element))
                {
                    throw new InvalidDataException("Le SVG contient une boucle de références.");
                }

                int count = 0;
                int depth = 0;
                foreach (var node in element.DescendantsAndSelf())
                {
                    count++;
                    if (!links.TryGetValue(node, out var targets))
                    {
                        continue;
                    }
                    foreach (var target in targets)
                    {
                        var child = Measure(target, level + 1);
                        count += child.Count;
                        depth = Math.Max(depth, child.Depth + 1);
                        if (count > MaxExpandedElements || depth > MaxReferenceDepth)
                        {
                            throw new InvalidDataException("Le dessin SVG est trop complexe après résolution des références.");
                        }
                    }
                }
                active.Remove(element);
                return expanded[element] = (count, depth);
            }
        }

        private static bool IsReferenceTarget(XElement element, ReferenceKind kind) => kind switch
        {
            ReferenceKind.Clip => element.Name == ClipPath,
            ReferenceKind.Marker => element.Name == Marker,
            ReferenceKind.Pattern => element.Name == Pattern,
            ReferenceKind.Use => Shapes.Contains(element.Name.LocalName) && !element.HasElements ||
                element.Name == XName.Get("text", SvgNamespace) &&
                    element.Descendants().All(child => child.Name == XName.Get("tspan", SvgNamespace)) ||
                element.Name == Symbol && element.Descendants().All(child => child.Name.NamespaceName == SvgNamespace &&
                    (Shapes.Contains(child.Name.LocalName) || child.Name.LocalName is "g" or "text" or "tspan")),
            _ => false
        };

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

            // Accepte les classes et types d’éléments simples avec des propriétés de tracé ou de texte.
            bool usesColor = false;
            foreach (string rule in css[..^1].Split('}', StringSplitOptions.TrimEntries))
            {
                var sections = rule.Split('{', 2, StringSplitOptions.TrimEntries);
                if (sections.Length != 2 || !sections[0].Split(',', StringSplitOptions.TrimEntries)
                    .All(selector => ClassSelector().IsMatch(selector) || Shapes.Contains(selector) ||
                        selector is "svg" or "g" or "text" or "tspan"))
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
                // Le convertisseur de SVG.NET comprend rgb(), mais seulement en minuscules.
                return new SvgColourConverter().ConvertFromInvariantString(value.ToLowerInvariant()) is Color color &&
                    (color.R != color.G || color.G != color.B);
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

        [GeneratedRegex(@"\Aurl\(\s*#(?<id>[\w.:-]+)\s*\)\z", RegexOptions.CultureInvariant)]
        private static partial Regex LocalUrl();

        [GeneratedRegex(@"\A\.[a-z_][a-z0-9_-]*\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
        private static partial Regex ClassSelector();

        [GeneratedRegex(@"\A(?:[a-z0-9#%+.,\x22\x27\s-]+|rgba?\([0-9%+.,\s-]+\))\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
        private static partial Regex LocalStyleValue();

        private enum ReferenceKind { None, Use, Clip, Marker, Pattern }

        private readonly record struct DrawingReference(XElement Source, string Id, ReferenceKind Kind);
    }

    internal sealed class SvgImageElementException() : Exception("Le SVG utilise un élément image.");
}
