using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Svg;

namespace MolecularStructureViewer.Services
{
    /// <summary>
    /// Contrôle un dessin SVG téléchargé avant de l’afficher ou de l’exporter.
    /// </summary>
    /// <remarks>
    /// Un SVG est un texte en XML : des éléments, écrits avec des balises et emboîtés les uns dans les autres, comme une
    /// page web. Il peut donc contenir autre chose qu’un dessin : un programme, un lien vers un autre site, ou des
    /// répétitions qui occuperaient toute la mémoire. Tout ce qui n’est pas reconnu est refusé, en particulier :
    /// - un fichier trop gros, trop emboîté ou trop complexe ;
    /// - un élément inconnu, ou un dessin sans aucun tracé ;
    /// - une action, ou un lien vers autre chose que le dessin lui-même ;
    /// - une référence qui ne mène nulle part ou qui tourne en boucle ;
    /// - une feuille de style inattendue.
    ///
    /// Read enchaîne les contrôles. ValidateDrawing examine chaque élément, et ValidateReferences les liens entre eux.
    /// Un SVG qui ne fait qu’emballer une image PNG suit un autre chemin : TryExtractPng en sort l’image.
    /// </remarks>
    internal static partial class SvgValidation
    {
        // Limites : taille du fichier, niveaux de références emboîtées, et nombre d’éléments à dessiner une fois chaque
        // référence remplacée par son contenu.
        internal const int MaxBytes = 512 * 1024;
        private const int MaxReferenceDepth = 24;
        private const int MaxExpandedElements = 40_000;
        // Espaces de noms : en XML, une adresse sert de nom à chaque vocabulaire. Rien n’y est téléchargé.
        // Ici, le SVG, ses liens, puis les ajouts de deux éditeurs de dessin, Sodipodi et son successeur Inkscape.
        private const string SvgNamespace = "http://www.w3.org/2000/svg";
        private const string XlinkNamespace = "http://www.w3.org/1999/xlink";
        private const string SodipodiNamespace = "http://sodipodi.sourceforge.net/DTD/sodipodi-0.dtd";
        private const string InkscapeNamespace = "http://www.inkscape.org/namespaces/inkscape";
        // Éléments qui rangent un contenu à réutiliser : définitions, découpe, motif, marqueur (pointe de flèche), symbole.
        private static readonly XName Defs = XName.Get("defs", SvgNamespace);
        private static readonly XName ClipPath = XName.Get("clipPath", SvgNamespace);
        private static readonly XName Pattern = XName.Get("pattern", SvgNamespace);
        private static readonly XName Marker = XName.Get("marker", SvgNamespace);
        private static readonly XName Symbol = XName.Get("symbol", SvgNamespace);
        // Réglages enregistrés par l’éditeur de dessin, sans effet à l’affichage.
        private static readonly XName EditorView = XName.Get("namedview", SodipodiNamespace);
        private static readonly XName EditorGuide = XName.Get("guide", SodipodiNamespace);
        // Chemins notés par les éditeurs, sans effet sur le dessin. SVG.NET ignore l’espace de noms des attributs :
        // inkscape:style agit comme style et doit rester contrôlé.
        private static readonly HashSet<XName> EditorFilePaths =
            [XName.Get("docbase", SodipodiNamespace), XName.Get("docname", SodipodiNamespace),
                XName.Get("export-filename", InkscapeNamespace)];
        // Données de l’éditeur de molécules BKChem, jointes à certains dessins.
        private static readonly XName ChemicalEditorDocument = XName.Get("cdml", "http://www.freesoftware.fsf.org/bkchem/cdml");
        // Image en pixels placée dans un SVG, et le lien qui donne son contenu.
        private static readonly XName Image = XName.Get("image", SvgNamespace);
        private static readonly XName ImageLink = XName.Get("href", XlinkNamespace);
        // Formes visibles. Un dessin doit en contenir au moins une.
        private static readonly HashSet<string> Shapes =
            ["path", "line", "rect", "circle", "ellipse", "polyline", "polygon"];
        // Autres éléments permis : groupes, textes, copies, définitions, styles et descriptions.
        private static readonly HashSet<string> Containers =
            ["svg", "g", "defs", "text", "tspan", "use", "title", "desc", "metadata", "style",
                "clipPath", "marker", "pattern", "symbol"];
        // Réglages permis dans une feuille de style. Ils ne concernent que le tracé, les couleurs et le texte.
        private static readonly HashSet<string> LocalStyleProperties = new(StringComparer.OrdinalIgnoreCase)
        {
            "fill", "fill-rule", "fill-opacity", "stroke", "stroke-width", "stroke-linecap", "stroke-linejoin",
            "stroke-miterlimit", "stroke-dasharray", "stroke-dashoffset", "stroke-opacity", "clip-rule", "opacity", "color",
            "font-family", "font-size", "font-style", "font-weight", "font-variant", "line-height", "text-anchor"
        };
        // Vocabulaires de description, pour l’auteur ou la licence. Ils ne sont permis que dans l’élément metadata.
        private static readonly HashSet<string> MetadataNamespaces =
            ["http://www.w3.org/1999/02/22-rdf-syntax-ns#", "http://creativecommons.org/ns#",
                "http://purl.org/dc/elements/1.1/", "http://purl.org/dc/terms/", "http://web.resource.org/cc/",
                "http://ns.adobe.com/SaveForWeb/1.0/"];

        /// <summary>
        /// Réglages de lecture du XML, repris par SvgPreview. Aucun autre fichier n’est chargé. La DTD, une liste de
        /// définitions parfois placée en tête, est ignorée : elle pourrait gonfler le texte ou appeler une adresse.
        /// </summary>
        internal static XmlReaderSettings CreateReaderSettings() => new()
        {
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null,
            MaxCharactersInDocument = MaxBytes
        };

        /// <summary>Contrôle le fichier reçu et en tire ce qui sera affiché.</summary>
        /// <returns>
        /// Soit le texte du SVG et la présence de couleurs, soit le PNG qu’il emballait. Une exception signale un refus.
        /// </returns>
        internal static (string? Content, bool UsesColor, byte[]? EmbeddedPng) Read(byte[] data)
        {
            if (data.Length > MaxBytes)
            {
                throw new InvalidDataException("Le fichier SVG est trop volumineux.");
            }

            // Première lecture, sans rien garder : elle écarte les fichiers démesurés avant de les charger.
            using var stream = new MemoryStream(data, writable: false);
            using (var reader = XmlReader.Create(stream, CreateReaderSettings()))
            {
                int elements = 0;
                while (reader.Read())
                {
                    // Refuse un emboîtement trop profond, trop d’éléments, ou une instruction de traitement. Celle-ci, comme
                    // « <?xml-stylesheet … ?> », pourrait appeler un autre fichier.
                    if (reader.NodeType == XmlNodeType.ProcessingInstruction || reader.Depth > 40
                        || (reader.NodeType == XmlNodeType.Element && ++elements > 2500))
                    {
                        throw new InvalidDataException("Le SVG contient des instructions ou une structure non autorisées.");
                    }
                }
            }

            // Seconde lecture : charge le document entier.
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

            // Ce SVG ne fait qu’emballer un PNG : il n’y a pas de tracé à contrôler.
            if (TryExtractPng(document.Root) is { } png)
            {
                return (null, false, png);
            }

            // Contrôle tout le dessin. La suite n’est atteinte que s’il est accepté.
            bool usesColor = ValidateDrawing(document.Root);
            // Relit le texte d’origine selon l’encodage annoncé par le fichier, sa façon d’écrire les lettres en octets.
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

            // L’export est toujours écrit en UTF-8 : la première ligne du fichier doit annoncer cet encodage.
            if (encoding.CodePage != Encoding.UTF8.CodePage)
            {
                content = XmlEncoding().Replace(content, "${prefix}UTF-8", 1);
            }
            return (content, usesColor, null);
        }

        /// <summary>Sort l’image PNG d’un SVG qui ne contient rien d’autre, hormis un titre ou une description.</summary>
        /// <returns>Le contenu du fichier PNG, ou null si ce SVG contient autre chose.</returns>
        private static byte[]? TryExtractPng(XElement root)
        {
            // Un conteneur raster simple ne passe pas au moteur SVG. Seuls les octets du PNG sont lus.
            var content = root.Elements().Where(element => element.Name.NamespaceName != SvgNamespace ||
                element.Name.LocalName is not ("title" or "desc" or "metadata")).Take(2).ToArray();
            // Il faut une seule image, et des attributs limités à l’identité, la taille et la position. Un attribut est un
            // réglage écrit dans une balise.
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

            // L’image doit être écrite dans le SVG lui-même, en base64 : des octets notés avec des lettres et des chiffres.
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

        /// <summary>
        /// Accepte l’absence de transformation, ou une échelle égale dans les deux sens comme « scale(0.5) ».
        /// </summary>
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

        /// <summary>Contrôle chaque élément du dessin. Le premier contenu inattendu est signalé par une exception.</summary>
        /// <returns>true si le dessin contient des couleurs.</returns>
        private static bool ValidateDrawing(XElement root)
        {
            // Les références sont vérifiées à la fin, car l’élément visé peut venir plus loin dans le fichier.
            var ids = new Dictionary<string, XElement>(StringComparer.Ordinal);
            var references = new List<DrawingReference>();
            bool usesColor = false;
            bool hasShape = false;
            foreach (var element in root.DescendantsAndSelf())
            {
                string kind = element.Name.LocalName;
                // Les données d’éditeur et les descriptions ne sont pas dessinées : elles ont des règles à part.
                bool isMetadata = IsEditorMetadata(element, root) ||
                    (MetadataNamespaces.Contains(element.Name.NamespaceName) &&
                        element.Ancestors().Any(ancestor => ancestor.Name == XName.Get("metadata", SvgNamespace)));
                // Une image en pixels mêlée à un dessin est refusée. TryExtractPng a déjà traité le cas où elle est seule.
                if (element.Name == Image)
                {
                    throw new SvgImageElementException();
                }

                // Seuls les éléments prévus plus haut, dans Containers et Shapes, peuvent être dessinés.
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

                // Contrôle chaque attribut de l’élément.
                foreach (var attribute in element.Attributes().Where(attribute => !attribute.IsNamespaceDeclaration))
                {
                    string name = attribute.Name.LocalName;
                    string value = attribute.Value.Trim();
                    // Refuse les actions (onclick…), les adresses (src, base) et les signes « @ » et « \ ». Dans un style,
                    // « @ » peut charger un fichier et « \ » masquer un mot interdit.
                    if (name.StartsWith("on", StringComparison.OrdinalIgnoreCase) || name is "base" or "src" ||
                        !isMetadata && (value.Contains('@') || value.Contains('\\')) &&
                            !EditorFilePaths.Contains(attribute.Name))
                    {
                        throw new InvalidDataException("Le SVG contient une référence ou une action non autorisée.");
                    }

                    // L’attribut style regroupe plusieurs réglages : il est découpé à part.
                    if (!isMetadata && attribute.Name == "style")
                    {
                        usesColor |= ValidateInlineStyle(element, value, references);
                        continue;
                    }

                    // Une référence « url(#id) » est notée ici, puis vérifiée à la fin.
                    if (AddLocalUrl(element, isMetadata ? "" : attribute.Name.ToString(), value, references))
                    {
                        continue;
                    }

                    // Lien vers un autre élément, comme « #atome1 ». Seuls use (copie) et pattern (motif) y ont droit.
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
                        // Couleur de remplissage, de trait, ou couleur par défaut.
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

        /// <summary>Reconnaît les données laissées par un éditeur, seulement à l’endroit où il les range.</summary>
        private static bool IsEditorMetadata(XElement element, XElement root) =>
            // Fenêtre de travail et lignes de repère.
            (element.Name == EditorView && element.Parent == root) ||
            (element.Name == EditorGuide && element.Parent?.Name == EditorView &&
                element.Parent.Parent == root && !element.HasElements) ||
            // Perspectives et effets de tracé d’Inkscape.
            (element.Name.NamespaceName == InkscapeNamespace && element.Name.LocalName is "perspective" or "path-effect" &&
                element.Parent?.Name == Defs && !element.HasElements) ||
            // Document de BKChem.
            (element.Name.Namespace == ChemicalEditorDocument.Namespace &&
                element.AncestorsAndSelf().Any(node => node.Name == ChemicalEditorDocument && node.Parent == root));

        /// <summary>Contrôle un attribut style, comme « fill:red;stroke:black ».</summary>
        /// <returns>true s’il contient une couleur.</returns>
        private static bool ValidateInlineStyle(XElement element, string style, List<DrawingReference> references)
        {
            // Un commentaire glissé dans un style pourrait couper en deux un mot interdit.
            if (style.Contains("/*", StringComparison.Ordinal))
            {
                throw new InvalidDataException("Le SVG contient un style non autorisé.");
            }

            bool usesColor = false;
            foreach (string declaration in style.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                // Chaque réglage a la forme « propriété:valeur ».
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

        /// <summary>Repère une référence « url(#id) » et la note pour la vérification finale.</summary>
        /// <returns>
        /// false si la valeur n’est pas une référence. Une référence interdite est signalée par une exception.
        /// </returns>
        private static bool AddLocalUrl(XElement element, string property, string value, List<DrawingReference> references)
        {
            // Selon la propriété, la référence doit mener à une découpe, un motif ou un marqueur.
            var kind = property switch
            {
                "clip-path" => ReferenceKind.Clip,
                "fill" or "stroke" => ReferenceKind.Pattern,
                "marker" or "marker-start" or "marker-mid" or "marker-end" => ReferenceKind.Marker,
                _ => ReferenceKind.None
            };
            // Sans « url( », c’est une valeur ordinaire. Une découpe ou un marqueur n’accepte alors que none ou inherit.
            if (!UrlFunction().IsMatch(value) &&
                (!(kind is ReferenceKind.Clip or ReferenceKind.Marker) || value is "none" or "inherit"))
            {
                return false;
            }

            // C’est une référence : elle doit rester dans le fichier et convenir à la propriété.
            var match = LocalUrl().Match(value);
            if (kind == ReferenceKind.None || !match.Success)
            {
                throw new InvalidDataException("Le SVG contient une référence ou une action non autorisée.");
            }
            references.Add(new DrawingReference(element, match.Groups["id"].Value, kind));
            return true;
        }

        /// <summary>
        /// Vérifie que chaque référence mène à un élément du bon type, sans boucle ni répétition démesurée.
        /// </summary>
        private static void ValidateReferences(XElement root, Dictionary<string, XElement> ids,
            List<DrawingReference> references)
        {
            // Retient, pour chaque élément, ceux qu’il utilise.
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
            // Un petit fichier peut sinon demander un dessin immense : un motif fait de tracés remplis par un autre motif,
            // et ainsi de suite.
            // active : éléments en cours de calcul, pour repérer une boucle. expanded : résultats déjà connus.
            var active = new HashSet<XElement>();
            var expanded = new Dictionary<XElement, (int Count, int Depth)>();
            Measure(root, 0);

            // Compte les éléments à dessiner à partir de celui-ci, références comprises, et les niveaux de références.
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
                // Un élément déjà en cours de calcul se contient lui-même.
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
                    // Ajoute le contenu de chaque élément utilisé.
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

        /// <summary>
        /// Indique si l’élément visé convient. Une copie (use) ne peut viser qu’une forme, un texte ou un symbole simples.
        /// </summary>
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

        /// <summary>Contrôle une feuille de style, comme « .atome { fill: red } ».</summary>
        /// <returns>true si elle contient une couleur.</returns>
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
            // Chaque règle se termine par « } ».
            foreach (string rule in css[..^1].Split('}', StringSplitOptions.TrimEntries))
            {
                // Avant « { » se trouve ce que la règle vise, et après, ses réglages.
                var sections = rule.Split('{', 2, StringSplitOptions.TrimEntries);
                if (sections.Length != 2 || !sections[0].Split(',', StringSplitOptions.TrimEntries)
                    .All(selector => ClassSelector().IsMatch(selector) || Shapes.Contains(selector) ||
                        selector is "svg" or "g" or "text" or "tspan"))
                {
                    throw new InvalidDataException("Le SVG contient une règle de style non autorisée.");
                }

                // Chaque réglage doit avoir un nom connu et une valeur simple.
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

        /// <summary>Indique si une valeur est une vraie couleur. Le noir, le gris et le blanc ne comptent pas.</summary>
        private static bool IsColored(string value)
        {
            // Ces mots ne désignent pas une couleur précise.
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
                // Un gris, du noir au blanc, contient autant de rouge que de vert et de bleu.
                return new SvgColourConverter().ConvertFromInvariantString(value.ToLowerInvariant()) is Color color &&
                    (color.R != color.G || color.G != color.B);
            }
            catch (Exception exception) when (exception is ArgumentException or FormatException)
            {
                // Valeur incomprise : mieux vaut annoncer une couleur à tort que d’en oublier une.
                return true;
            }
        }

        // Les motifs qui suivent sont des expressions régulières : chacun reconnaît les textes d’une certaine forme.
        // Le commentaire dit laquelle, avec un exemple.

        // Encodage annoncé en tête du fichier, comme « <?xml version="1.0" encoding="iso-8859-1" ».
        [GeneratedRegex(@"^(?<prefix><\?xml\s+[^?]*?\bencoding\s*=\s*['""])[^'""]+", RegexOptions.IgnoreCase)]
        private static partial Regex XmlEncoding();

        // Début d’une référence, même mal écrite, comme « url (#motif1) ».
        [GeneratedRegex(@"url\s*\(", RegexOptions.IgnoreCase)]
        private static partial Regex UrlFunction();

        // Lien vers un élément du même fichier, comme « #atome1 », mais pas « dessin.svg#atome1 ».
        [GeneratedRegex(@"\A#[\w.:-]+\z", RegexOptions.CultureInvariant)]
        private static partial Regex Fragment();

        // Référence vers un élément du même fichier, comme « url(#motif1) », mais pas « url(https://example.org) ».
        [GeneratedRegex(@"\Aurl\(\s*#(?<id>[\w.:-]+)\s*\)\z", RegexOptions.CultureInvariant)]
        private static partial Regex LocalUrl();

        // Classe visée par une règle de style, comme « .atome », mais pas « .atome:hover ».
        [GeneratedRegex(@"\A\.[a-z_][a-z0-9_-]*\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
        private static partial Regex ClassSelector();

        // Valeur simple d’un réglage, comme « #ff0000 », « 1.5px » ou « rgb(255, 0, 0) », mais pas « url(#motif1) ».
        [GeneratedRegex(@"\A(?:[a-z0-9#%+.,\x22\x27\s-]+|rgba?\([0-9%+.,\s-]+\))\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
        private static partial Regex LocalStyleValue();

        // Façon dont un élément en utilise un autre : copie (use), découpe, marqueur ou motif.
        private enum ReferenceKind { None, Use, Clip, Marker, Pattern }

        // Référence à vérifier : l’élément qui la contient, l’identifiant visé et le type attendu.
        private readonly record struct DrawingReference(XElement Source, string Id, ReferenceKind Kind);
    }

    /// <summary>Le dessin contient une image en pixels. La recherche essaie alors le fichier suivant.</summary>
    internal sealed class SvgImageElementException() : Exception("Le SVG utilise un élément image.");
}
