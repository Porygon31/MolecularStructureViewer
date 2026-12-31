using System.Net;
using System.Net.Http;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using MolecularStructureViewer.Models;

namespace MolecularStructureViewer.Services
{
    public sealed partial class WikipediaService : IDisposable
    {
        private const string Wikipedia = "https://en.wikipedia.org";
        private const int JsonLimit = 1024 * 1024;
        private const string SvgMime = "image/svg+xml";
        private const string PngMime = "image/png";
        private readonly HttpClient client;
        // Wikimedia demande au plus deux téléchargements de fichiers simultanés par client.
        private readonly SemaphoreSlim requestGate = new(2);

        public WikipediaService() : this(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli
        })
        {
        }

        internal WikipediaService(HttpMessageHandler handler)
        {
            client = new HttpClient(handler);
            client.DefaultRequestHeaders.UserAgent.ParseAdd(
                "MolecularStructureViewer/0.1.7 (https://github.com/Porygon31/MolecularStructureViewer)");
        }

        public void Dispose()
        {
            client.Dispose();
        }

        public async Task<Molecule> SearchMoleculeAsync(string name, CancellationToken cancellationToken)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            string query = Whitespace().Replace(name.Trim(), " ");
            if (Encoding.UTF8.GetByteCount(query) > 255 || query.Contains('|') || query is "." or "..")
            {
                throw new WikipediaSearchException("Saisissez un seul titre d’article Wikipédia valide.");
            }

            return await SearchAsync(query, cancellationToken).ConfigureAwait(false);
        }

        private async Task<Molecule> SearchAsync(string query, CancellationToken token)
        {
            var (title, pageImage) = await ReadArticleAsync(query, token).ConfigureAwait(false)
                ?? await ReadArticleWithExactCaseAsync(query, token).ConfigureAwait(false)
                ?? throw new WikipediaNoResultException("Article introuvable. Essayez le nom anglais de la molécule.");

            using var leadQuery = await ReadJsonAsync(ActionUrl(
                $"action=parse&page={Uri.EscapeDataString(title)}&section=0&prop=wikitext%7Cimages"), token).ConfigureAwait(false);
            var lead = Property(leadQuery.RootElement, "parse");
            var articleImages = Items(Property(lead, "images")).Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => FileKey(item.GetString()!)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            // Le rôle dans l’infobox chimique prime sur l’illustration de l’article, qui peut être une photo.
            var illustrations = InfoboxImages(Text(lead, "wikitext") ?? "")
                .Where(image => articleImages.Contains(FileKey(image.FileName)))
                .OrderBy(image => image.Role)
                .ThenByDescending(image => SameFile(image.FileName, pageImage))
                .DistinctBy(image => FileKey(image.FileName), StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (illustrations.Length == 0)
            {
                throw new WikipediaNoResultException("L’infobox chimique ne référence aucun fichier SVG ou PNG exploitable.", title);
            }

            var candidates = illustrations.Where(image => image.IsSvg).ToList();
            string alternative = title + ".svg";
            if (!candidates.Any(image => SameFile(image.FileName, alternative)))
            {
                // Ce repli conserve les originaux vectoriels absents de l’infobox, après confirmation de leur identité.
                candidates.Add(new Illustration(alternative, ImageRole.Alternative));
            }
            candidates.AddRange(illustrations.Where(image => !image.IsSvg));

            Exception? firstRejection = null;
            Molecule? embeddedPng = null;
            foreach (var image in candidates)
            {
                try
                {
                    var molecule = await ReadStructureAsync(image, title, query, token).ConfigureAwait(false);
                    if (image.IsSvg && molecule.SvgContent is null)
                    {
                        embeddedPng ??= molecule;
                        continue;
                    }
                    return molecule;
                }
                catch (Exception exception) when (IsRejectedImage(exception))
                {
                    if (image.Role != ImageRole.Alternative)
                    {
                        firstRejection ??= exception;
                    }
                }
            }

            // Le PNG extrait est un dernier recours, après les originaux vectoriels et les PNG de l’infobox.
            if (embeddedPng is not null)
            {
                return embeddedPng;
            }

            if (firstRejection is SvgImageElementException)
            {
                throw new WikipediaNoResultException("Le SVG de l’article contient une image intégrée et aucune formule de remplacement n’a été confirmée.", title);
            }
            if (firstRejection is not null)
            {
                ExceptionDispatchInfo.Throw(firstRejection);
            }

            throw new WikipediaNoResultException("Aucune formule topologique SVG ou PNG confirmée pour cet article.", title);
        }

        private async Task<(string Title, string? PageImage)?> ReadArticleAsync(string title, CancellationToken token)
        {
            using var response = await ReadJsonAsync(ActionUrl(
                $"action=query&titles={Uri.EscapeDataString(title)}&redirects=1&prop=pageimages%7Cpageprops&piprop=name&ppprop=disambiguation"),
                token).ConfigureAwait(false);
            var article = Property(response.RootElement, "query");
            var page = Items(Property(article, "pages")).SingleOrDefault();
            string? resolvedTitle = Text(page, "title");
            if (Integer(page, "ns") != 0 ||
                Property(page, "missing").ValueKind != JsonValueKind.Undefined || string.IsNullOrWhiteSpace(resolvedTitle))
            {
                return null;
            }

            if (Property(Property(page, "pageprops"), "disambiguation").ValueKind != JsonValueKind.Undefined ||
                Items(Property(article, "redirects")).Any(redirect => Text(redirect, "tofragment") is not null))
            {
                throw AmbiguousTitle(resolvedTitle);
            }

            return (resolvedTitle, Text(page, "pageimage"));
        }

        private async Task<(string Title, string? PageImage)?> ReadArticleWithExactCaseAsync(string query, CancellationToken token)
        {
            using var response = await ReadJsonAsync(ActionUrl(
                $"action=opensearch&search={Uri.EscapeDataString(query)}&limit=10&namespace=0&redirects=return"),
                token).ConfigureAwait(false);
            string normalizedQuery = query.Replace('_', ' ').Normalize();
            // Seule une différence de casse autorise une relance sans choix de l’utilisateur.
            var matches = Items(Items(response.RootElement).Skip(1).FirstOrDefault())
                .Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString()!)
                .Where(title => title.Normalize().Equals(normalizedQuery, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.Ordinal)
                .Take(2)
                .ToArray();
            if (matches.Length > 1)
            {
                throw AmbiguousTitle();
            }
            return matches.Length == 1
                ? await ReadArticleAsync(matches[0], token).ConfigureAwait(false)
                : null;
        }

        internal async Task<IReadOnlyList<WikipediaSuggestion>> GetSuggestionsAsync(
            string name, string? failedTitle, CancellationToken token)
        {
            string query = Whitespace().Replace(name.Replace('_', ' ').Trim(), " ").Normalize();
            // Une seule requête classe les titres, résout les alias et vérifie les infobox.
            const string templates = "Template:Drugbox|Template:Infobox drug|Template:Chembox|Template:Infobox chemical";
            using var response = await ReadJsonAsync(ActionUrl(
                $"action=query&generator=prefixsearch&gpssearch={Uri.EscapeDataString(query)}&gpslimit=50&gpsnamespace=0" +
                "&redirects=1&prop=templates%7Cpageprops&ppprop=disambiguation&tllimit=max" +
                $"&tltemplates={Uri.EscapeDataString(templates)}"), token).ConfigureAwait(false);
            var results = Property(response.RootElement, "query");
            var redirects = Items(Property(results, "redirects")).ToLookup(item => Text(item, "to"));
            var suggestions = new List<WikipediaSuggestion>(5);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { query };
            if (failedTitle is not null)
            {
                seen.Add(failedTitle);
            }

            // Les pages arrivent par identifiant de page. L’index restitue l’ordre de pertinence.
            foreach (var page in Items(Property(results, "pages")).OrderBy(page => Integer(page, "index")))
            {
                string? title = Text(page, "title");
                if (string.IsNullOrWhiteSpace(title) || Integer(page, "ns") != 0 || Integer(page, "index") is not int rank ||
                    Property(page, "missing").ValueKind != JsonValueKind.Undefined ||
                    Property(Property(page, "pageprops"), "disambiguation").ValueKind != JsonValueKind.Undefined ||
                    !Items(Property(page, "templates")).Any())
                {
                    continue;
                }

                // Plusieurs alias peuvent mener à la même page, parfois à une section seulement.
                var redirect = redirects[title].FirstOrDefault(item => Integer(item, "index") == rank);
                if (Text(redirect, "tofragment") is not null || !seen.Add(title))
                {
                    continue;
                }

                suggestions.Add(new WikipediaSuggestion(title, Text(redirect, "from")));
                if (suggestions.Count == 5)
                {
                    break;
                }
            }
            return suggestions;
        }

        private static bool IsRejectedImage(Exception exception) => exception is
            WikipediaSearchException or SvgImageElementException or InvalidDataException or XmlException or
            HttpRequestException { StatusCode: HttpStatusCode.NotFound };

        private async Task<Molecule> ReadStructureAsync(Illustration image, string title, string query, CancellationToken token)
        {
            using var fileQuery = await ReadJsonAsync(ActionUrl(
                $"action=query&titles={Uri.EscapeDataString("File:" + image.FileName)}&redirects=1&prop=imageinfo" +
                "&iiprop=url%7Cmime%7Cextmetadata&iiextmetadatafilter=ImageDescription%7CArtist%7CCredit%7CAttribution%7CLicenseShortName%7CLicenseUrl%7CRestrictions"),
                token).ConfigureAwait(false);
            var filePage = Items(Property(Property(fileQuery.RootElement, "query"), "pages")).SingleOrDefault();
            var file = Items(Property(filePage, "imageinfo")).FirstOrDefault();
            var metadata = Property(file, "extmetadata");
            string? fileTitle = Text(filePage, "title");
            string? description = MetadataText(metadata, "ImageDescription");
            string? license = MetadataText(metadata, "LicenseShortName");
            bool isSvg = image.IsSvg;
            string mime = isSvg ? SvgMime : PngMime;
            string format = isSvg ? "SVG" : "PNG";
            if (fileTitle is null || !fileTitle.StartsWith("File:", StringComparison.OrdinalIgnoreCase) ||
                !SameFile(fileTitle, image.FileName) || Text(file, "mime") != mime ||
                !Uri.TryCreate(Text(file, "url"), UriKind.Absolute, out var fileUrl) || !IsOriginalFile(fileUrl, mime) ||
                !TryFilePage(Text(file, "descriptionurl"), out var filePageUrl) ||
                !SameFile(fileTitle, Uri.UnescapeDataString(fileUrl.Segments[^1])) ||
                !SameFile(fileTitle, Uri.UnescapeDataString(filePageUrl!.Segments[^1])) ||
                !IsStructureImage(description, title, image))
            {
                throw new WikipediaNoResultException($"Wikimedia ne confirme pas une formule 2D au format {format} pour cette molécule.", title);
            }

            string? author = MetadataText(metadata, "Artist");
            string? attribution = MetadataText(metadata, "Attribution");
            string? licenseUrl = MetadataText(metadata, "LicenseUrl");
            if (!IsReusableLicense(license, author, attribution, licenseUrl) ||
                MetadataText(metadata, "Restrictions") is not null)
            {
                throw new WikipediaSearchException($"Les conditions de réutilisation de ce {format} ne sont pas confirmées.");
            }

            byte[] data = await DownloadAsync(fileUrl, isSvg ? SvgValidation.MaxBytes : PngPreview.MaxBytes, mime, token)
                .ConfigureAwait(false);
            (string? content, bool usesColor, byte[]? png) = isSvg ? SvgValidation.Read(data) : (null, false, data);
            var source = new WikimediaSource(
                new Uri($"{Wikipedia}/wiki/{Uri.EscapeDataString(title.Replace(' ', '_'))}"), fileUrl, filePageUrl!,
                fileTitle["File:".Length..], author, MetadataText(metadata, "Credit"), license!, licenseUrl, attribution);
            return new Molecule(null, query, png, 1)
            {
                WikipediaTitle = title,
                SvgContent = content,
                WikimediaSource = source,
                UsesColor = usesColor
            };
        }

        private async Task<JsonDocument> ReadJsonAsync(Uri uri, CancellationToken token)
        {
            byte[] data = await DownloadAsync(uri, JsonLimit, mime: null, token).ConfigureAwait(false);
            var document = JsonDocument.Parse(data);
            if (Property(document.RootElement, "error") is { ValueKind: JsonValueKind.Object } error)
            {
                string? code = Text(error, "code");
                document.Dispose();
                if (code is "maxlag" or "ratelimited")
                {
                    throw new HttpRequestException("Limite de l’API Wikimedia.", null, HttpStatusCode.ServiceUnavailable);
                }
                throw new WikipediaSearchException("Wikipédia n’a pas pu lire cet article ou ce fichier.");
            }

            return document;
        }

        private async Task<byte[]> DownloadAsync(Uri uri, int maximumBytes, string? mime, CancellationToken token)
        {
            string requestedFile = mime is not null ? Uri.UnescapeDataString(uri.Segments[^1]) : "";
            await requestGate.WaitAsync(token).ConfigureAwait(false);
            try
            {
                // Le délai commence après l’attente. Un panneau bloqué retarde les autres sans les faire échouer.
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromSeconds(20));
                for (int redirects = 0; redirects <= 3; redirects++)
                {
                    if (!(mime is null ? IsWikipediaApi(uri) :
                        IsOriginalFile(uri, mime) && SameFile(requestedFile, Uri.UnescapeDataString(uri.Segments[^1]))))
                    {
                        throw new InvalidDataException("Wikimedia a proposé une adresse non autorisée.");
                    }

                    using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                        .ConfigureAwait(false);
                    if (response.StatusCode is HttpStatusCode.MovedPermanently or HttpStatusCode.Found or
                        HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
                    {
                        if (response.Headers.Location is not { } location || !Uri.TryCreate(uri, location, out var target))
                        {
                            throw new InvalidDataException("Redirection Wikipédia invalide.");
                        }
                        uri = target;
                        continue;
                    }

                    response.EnsureSuccessStatusCode();
                    if (mime is not null && !string.Equals(response.Content.Headers.ContentType?.MediaType, mime,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidDataException("Le format du fichier reçu ne correspond pas à l’original Wikimedia.");
                    }

                    if (response.Content.Headers.ContentLength > maximumBytes)
                    {
                        throw new InvalidDataException("La réponse Wikimedia est trop volumineuse.");
                    }
                    await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
                    using var bytes = new MemoryStream();
                    byte[] buffer = new byte[8192];
                    int count;
                    while ((count = await stream.ReadAsync(buffer, timeout.Token).ConfigureAwait(false)) > 0)
                    {
                        if (bytes.Length + count > maximumBytes)
                        {
                            throw new InvalidDataException("La réponse Wikimedia est trop volumineuse.");
                        }
                        bytes.Write(buffer, 0, count);
                    }
                    return bytes.ToArray();
                }

                throw new InvalidDataException("Trop de redirections Wikimedia.");
            }
            catch (OperationCanceledException exception) when (!token.IsCancellationRequested)
            {
                throw new TimeoutException("Délai d’attente Wikipédia dépassé.", exception);
            }
            finally
            {
                requestGate.Release();
            }
        }

        private static IEnumerable<Illustration> InfoboxImages(string wikitext)
        {
            // Les fichiers de la section d’introduction doivent aussi figurer dans l’infobox chimique.
            wikitext = InactiveWikitext().Replace(wikitext, "");
            var start = ChemicalInfobox().Match(wikitext);
            if (!start.Success)
            {
                yield break;
            }
            foreach (string parameter in InfoboxParameters(wikitext, start.Index + start.Length))
            {
                var match = ImageParameter().Match(parameter);
                if (!match.Success)
                {
                    continue;
                }

                var file = ImageValue().Match(match.Groups["value"].Value.Trim());
                if (file.Success)
                {
                    ImageRole role = match.Groups["slot"].Value is "" or "1" ? ImageRole.Primary : ImageRole.Secondary;
                    yield return new Illustration(file.Groups["file"].Value.Trim(), role);
                }
            }
        }

        private static IEnumerable<string> InfoboxParameters(string wikitext, int offset)
        {
            int templateDepth = 1;
            int linkDepth = 0;
            int parameterStart = -1;
            for (var token = TemplateToken().Match(wikitext, offset); token.Success; token = token.NextMatch())
            {
                // Les séparateurs des modèles imbriqués et des liens ne délimitent pas les champs de l’infobox.
                if (templateDepth == 1 && linkDepth == 0 && token.Value is "|" or "}}")
                {
                    if (parameterStart >= 0)
                    {
                        yield return wikitext[parameterStart..token.Index];
                    }
                    parameterStart = token.Index + token.Length;
                    if (token.Value == "}}")
                    {
                        yield break;
                    }
                }

                switch (token.Value)
                {
                    case "{{": templateDepth++; break;
                    case "}}": templateDepth--; break;
                    case "[[": linkDepth++; break;
                    case "]]": linkDepth = Math.Max(0, linkDepth - 1); break;
                }
            }
        }

        private static bool IsStructureImage(string? description, string title, Illustration image)
        {
            var planar = PlanarDescription().Match(description ?? "");
            var otherMedia = NonSkeletalMedia().Match(description ?? "");
            // Une mention secondaire d’un modèle 3D ne change pas le type de la formule décrite.
            if (otherMedia.Success && (!planar.Success || otherMedia.Index < planar.Index))
            {
                return false;
            }

            // Le dessin vectoriel principal est désigné par l’article, même si sa fiche n’a pas de description.
            if (image.IsSvg && image.Role == ImageRole.Primary)
            {
                return true;
            }

            return description is not null && (planar.Success || StructureDescription().IsMatch(description)) &&
                (image.Role != ImageRole.Alternative || Regex.IsMatch(description,
                    $@"(?<![\p{{L}}\d]){Regex.Escape(title)}(?![\p{{L}}\d])",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
        }

        private static bool IsReusableLicense(string? license, string? author, string? attribution, string? licenseUrl) =>
            license is "Public domain" or "CC0" or "CC0 1.0" ||
            (license is not null && (license.StartsWith("CC BY ", StringComparison.Ordinal) ||
                license.StartsWith("CC BY-SA ", StringComparison.Ordinal)) &&
                (author is not null || attribution is not null) &&
                Uri.TryCreate(licenseUrl, UriKind.Absolute, out var link) &&
                (link.Scheme == Uri.UriSchemeHttps || link.Scheme == Uri.UriSchemeHttp) &&
                link.Host == "creativecommons.org");

        private static string? MetadataText(JsonElement metadata, string key)
        {
            string? value = Text(Property(metadata, key), "value");
            if (value is null)
            {
                return null;
            }
            string plain = Whitespace().Replace(WebUtility.HtmlDecode(HtmlTag().Replace(value, "")).Trim(), " ");
            return plain.Length == 0 ? null : plain;
        }

        private static Uri ActionUrl(string query) => new($"{Wikipedia}/w/api.php?{query}&format=json&formatversion=2&maxlag=5");
        private static bool IsHttpsHost(Uri uri, string host) =>
            uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo.Length == 0 &&
            uri.Fragment.Length == 0 && uri.Host.Equals(host, StringComparison.OrdinalIgnoreCase);
        private static bool IsWikipediaApi(Uri uri) => IsHttpsHost(uri, "en.wikipedia.org") && uri.AbsolutePath == "/w/api.php";
        private static bool IsOriginalFile(Uri uri, string mime) => IsHttpsHost(uri, "upload.wikimedia.org") &&
            OriginalFilePath().IsMatch(uri.AbsolutePath) &&
            uri.AbsolutePath.EndsWith(mime == SvgMime ? ".svg" : ".png", StringComparison.OrdinalIgnoreCase);
        private static bool TryFilePage(string? text, out Uri? uri) =>
            Uri.TryCreate(text, UriKind.Absolute, out uri) &&
            (IsHttpsHost(uri, "commons.wikimedia.org") || IsHttpsHost(uri, "en.wikipedia.org")) &&
            uri.AbsolutePath.StartsWith("/wiki/File:", StringComparison.OrdinalIgnoreCase);
        private static string FileKey(string file) =>
            Whitespace().Replace((file.StartsWith("File:", StringComparison.OrdinalIgnoreCase) ? file[5..] : file)
                .Replace('_', ' ').Normalize().Trim(), " ");
        private static bool SameFile(string file, string? other) =>
            other is not null && FileKey(file).Equals(FileKey(other), StringComparison.OrdinalIgnoreCase);
        private static JsonElement Property(JsonElement item, string key) =>
            item.ValueKind == JsonValueKind.Object && item.TryGetProperty(key, out var property) ? property : default;
        private static string? Text(JsonElement item, string key) =>
            Property(item, key) is { ValueKind: JsonValueKind.String } property ? property.GetString() : null;
        private static int? Integer(JsonElement item, string key) =>
            Property(item, key) is { ValueKind: JsonValueKind.Number } property && property.TryGetInt32(out int value) ? value : null;
        private static IEnumerable<JsonElement> Items(JsonElement array) =>
            array.ValueKind == JsonValueKind.Array ? array.EnumerateArray() : Enumerable.Empty<JsonElement>();
        private static WikipediaNoResultException AmbiguousTitle(string? title = null) =>
            new("Titre ambigu. Précisez le nom anglais de la molécule.", title);

        [GeneratedRegex(@"\s+")] private static partial Regex Whitespace();
        [GeneratedRegex(@"<[^>]*>")] private static partial Regex HtmlTag();
        [GeneratedRegex(@"\A/wikipedia/(?:commons|en)/[0-9a-f]/[0-9a-f]{2}/[^/]+\.(?:svg|png)\z", RegexOptions.IgnoreCase)]
        private static partial Regex OriginalFilePath();
        [GeneratedRegex(@"<!--[\s\S]*?-->|<nowiki\b[^>]*>[\s\S]*?</nowiki\s*>",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
        private static partial Regex InactiveWikitext();
        [GeneratedRegex(@"\{\{\s*(?:infobox[ _]+drug|drugbox|chembox|infobox[ _]+chemical)(?=\s*[|}])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex ChemicalInfobox();
        [GeneratedRegex(@"\A\s*image(?:file)?(?<slot>[lr][0-9]*|[0-9]+[lr]?)?\s*=\s*(?<value>[\s\S]*)\z",
            RegexOptions.IgnoreCase)]
        private static partial Regex ImageParameter();
        [GeneratedRegex(@"\A(?:\[\[[ \t]*)?(?:(?:file|image):[ \t]*)?(?<file>[^\[\]{}|<>\r\n]+?\.(?:svg|png))[ \t]*(?=\||\]\]|<!--|\z)",
            RegexOptions.IgnoreCase)]
        private static partial Regex ImageValue();
        [GeneratedRegex(@"\{\{|\}\}|\[\[|\]\]|\|")] private static partial Regex TemplateToken();
        [GeneratedRegex(@"\b(?:skeletal|structural|chemical|2[ -]?d) (?:formula(?:e|s)?|structures?|diagrams?)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex PlanarDescription();
        [GeneratedRegex(@"\bstructures? of\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex StructureDescription();
        [GeneratedRegex(@"\b(?:3[ -]?d|ball[ -]and[ -]stick|space[ -]?fill(?:ing)?|crystal structures?|photographs?)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex NonSkeletalMedia();

        private enum ImageRole { Primary, Secondary, Alternative }

        private readonly record struct Illustration(string FileName, ImageRole Role)
        {
            public bool IsSvg => FileName.EndsWith(".svg", StringComparison.OrdinalIgnoreCase);
        }
    }

    internal sealed record WikipediaSuggestion(string Title, string? RedirectedFrom);

    internal class WikipediaSearchException(string message) : Exception(message);

    internal sealed class WikipediaNoResultException(string message, string? articleTitle = null) : WikipediaSearchException(message)
    {
        internal string? ArticleTitle { get; } = articleTitle;
    }
}
