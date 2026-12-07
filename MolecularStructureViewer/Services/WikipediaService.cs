using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MolecularStructureViewer.Models;

namespace MolecularStructureViewer.Services
{
    public sealed partial class WikipediaService : IDisposable
    {
        private const string Wikipedia = "https://en.wikipedia.org";
        private const int JsonLimit = 1024 * 1024;
        private readonly HttpClient client;
        private readonly SemaphoreSlim requestGate = new(1);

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

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            try
            {
                return await SearchAsync(query, timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException exception)
                when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException("Délai d’attente Wikipédia dépassé.", exception);
            }
        }

        private async Task<Molecule> SearchAsync(string query, CancellationToken token)
        {
            string encodedTitle = Uri.EscapeDataString(query);
            using var summary = await ReadJsonAsync(new Uri($"{Wikipedia}/api/rest_v1/page/summary/{encodedTitle}"), token)
                .ConfigureAwait(false);
            if (Text(summary.RootElement, "type") == "disambiguation")
            {
                throw AmbiguousTitle();
            }

            using var articleQuery = await ReadJsonAsync(ActionUrl(
                $"action=query&titles={encodedTitle}&redirects=1&prop=pageimages%7Cpageprops&piprop=name%7Coriginal&ppprop=disambiguation"),
                token).ConfigureAwait(false);
            var article = Property(articleQuery.RootElement, "query");
            var page = Items(Property(article, "pages")).SingleOrDefault();
            string? title = Text(page, "title");
            if (Property(page, "ns") is not { ValueKind: JsonValueKind.Number } ns ||
                !ns.TryGetInt32(out int namespaceId) || namespaceId != 0 ||
                Property(page, "missing").ValueKind != JsonValueKind.Undefined || string.IsNullOrWhiteSpace(title))
            {
                throw new WikipediaSearchException("Article introuvable. Essayez le nom anglais de la molécule.");
            }

            if (Property(Property(page, "pageprops"), "disambiguation").ValueKind != JsonValueKind.Undefined ||
                Items(Property(article, "redirects")).Any(redirect => Text(redirect, "tofragment") is not null))
            {
                throw AmbiguousTitle();
            }

            using var leadQuery = await ReadJsonAsync(ActionUrl(
                $"action=parse&page={Uri.EscapeDataString(title)}&section=0&prop=wikitext%7Cimages"), token).ConfigureAwait(false);
            var lead = Property(leadQuery.RootElement, "parse");
            var articleImages = Items(Property(lead, "images")).Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => FileKey(item.GetString()!)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            string? original = Text(Property(summary.RootElement, "originalimage"), "source");
            string? originalFile = Uri.TryCreate(original, UriKind.Absolute, out var originalUrl) && IsOriginalSvg(originalUrl)
                ? Uri.UnescapeDataString(originalUrl!.Segments[^1]) : null;
            string? pageImage = Text(page, "pageimage");
            var candidates = InfoboxImages(Text(lead, "wikitext") ?? "")
                .Where(file => articleImages.Contains(FileKey(file)) && MatchesTitle(file, title))
                .DistinctBy(FileKey, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var highlighted = candidates.Where(file => SameFile(file, originalFile) || SameFile(file, pageImage)).ToArray();

            if (highlighted.Length != 1 && candidates.Length != 1)
            {
                throw new WikipediaSearchException(candidates.Length == 0
                    ? "Aucune formule topologique SVG confirmée pour cet article."
                    : "Plusieurs SVG possibles. La structure ne peut pas être confirmée.");
            }

            string fileName = highlighted.Length == 1 ? highlighted[0] : candidates[0];
            using var fileQuery = await ReadJsonAsync(ActionUrl(
                $"action=query&titles={Uri.EscapeDataString("File:" + fileName)}&redirects=1&prop=imageinfo" +
                "&iiprop=url%7Cmime%7Cextmetadata&iiextmetadatafilter=ImageDescription%7CArtist%7CCredit%7CAttribution%7CLicenseShortName%7CLicenseUrl%7CRestrictions"),
                token).ConfigureAwait(false);
            var filePage = Items(Property(Property(fileQuery.RootElement, "query"), "pages")).SingleOrDefault();
            var file = Items(Property(filePage, "imageinfo")).FirstOrDefault();
            var metadata = Property(file, "extmetadata");
            string? fileTitle = Text(filePage, "title");
            string? description = MetadataText(metadata, "ImageDescription");
            string? license = MetadataText(metadata, "LicenseShortName");
            if (fileTitle is null || !fileTitle.StartsWith("File:", StringComparison.OrdinalIgnoreCase) ||
                !SameFile(fileTitle, fileName) || Text(file, "mime") != "image/svg+xml" ||
                !TryOriginalSvg(Text(file, "url"), out var fileUrl) ||
                !TryFilePage(Text(file, "descriptionurl"), out var filePageUrl) ||
                !SameFile(fileTitle, Uri.UnescapeDataString(fileUrl!.Segments[^1])) ||
                !SameFile(fileTitle, Uri.UnescapeDataString(filePageUrl!.Segments[^1])) ||
                !IsStructureDescription(description, title, fileTitle))
            {
                throw new WikipediaSearchException("Wikimedia ne confirme pas un SVG 2D pour cette molécule.");
            }

            string? author = MetadataText(metadata, "Artist");
            string? attribution = MetadataText(metadata, "Attribution");
            string? licenseUrl = MetadataText(metadata, "LicenseUrl");
            if (!IsReusableLicense(license, author, attribution, licenseUrl) ||
                MetadataText(metadata, "Restrictions") is not null)
            {
                throw new WikipediaSearchException("Les conditions de réutilisation de ce SVG ne sont pas confirmées.");
            }

            byte[] data = await DownloadAsync(fileUrl!, SvgValidation.MaxBytes, image: true, token).ConfigureAwait(false);
            var svg = SvgValidation.Read(data);
            var source = new WikimediaSource(
                new Uri($"{Wikipedia}/wiki/{Uri.EscapeDataString(title.Replace(' ', '_'))}"), fileUrl!, filePageUrl!,
                fileTitle["File:".Length..], author, MetadataText(metadata, "Credit"), license!, licenseUrl, attribution);
            return new Molecule(null, query, null, 1)
            {
                WikipediaTitle = title,
                SvgContent = svg.Content,
                WikimediaSource = source,
                UsesColor = svg.UsesColor
            };
        }

        private async Task<JsonDocument> ReadJsonAsync(Uri uri, CancellationToken token)
        {
            // Un résumé peut manquer alors que l’API Action connaît le titre.
            byte[] data = await DownloadAsync(uri, JsonLimit, image: false, token).ConfigureAwait(false);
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

        private async Task<byte[]> DownloadAsync(Uri uri, int maximumBytes, bool image, CancellationToken token)
        {
            string requestedFile = image ? Uri.UnescapeDataString(uri.Segments[^1]) : "";
            await requestGate.WaitAsync(token).ConfigureAwait(false);
            try
            {
                for (int redirects = 0; redirects <= 3; redirects++)
                {
                    if (!(image ? IsOriginalSvg(uri) && SameFile(requestedFile, Uri.UnescapeDataString(uri.Segments[^1]))
                        : IsWikipediaApi(uri)))
                    {
                        throw new InvalidDataException("Wikimedia a proposé une adresse non autorisée.");
                    }

                    using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token)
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

                    if (!image && response.StatusCode == HttpStatusCode.NotFound &&
                        uri.AbsolutePath.StartsWith("/api/rest_v1/page/summary/", StringComparison.Ordinal))
                    {
                        return "{}"u8.ToArray();
                    }

                    response.EnsureSuccessStatusCode();
                    if (image && response.Content.Headers.ContentType?.MediaType != "image/svg+xml")
                    {
                        throw new InvalidDataException("Le fichier reçu n’est pas un SVG original.");
                    }

                    if (response.Content.Headers.ContentLength > maximumBytes)
                    {
                        throw new InvalidDataException("La réponse Wikimedia est trop volumineuse.");
                    }
                    await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
                    using var bytes = new MemoryStream();
                    byte[] buffer = new byte[8192];
                    int count;
                    while ((count = await stream.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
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
            finally
            {
                requestGate.Release();
            }
        }

        private static IEnumerable<string> InfoboxImages(string wikitext)
        {
            // Les fichiers de la section d’introduction doivent aussi figurer dans l’infobox chimique.
            var start = ChemicalInfobox().Match(wikitext);
            if (!start.Success)
            {
                yield break;
            }
            int depth = 0;
            foreach (string line in wikitext[start.Index..].Split('\n'))
            {
                if (depth == 1 && ImageParameter().Match(line) is { Success: true } match)
                {
                    yield return match.Groups["file"].Value.Trim();
                }
                foreach (Match delimiter in TemplateDelimiter().Matches(line))
                {
                    depth += delimiter.Value == "{{" ? 1 : -1;
                }
                if (depth <= 0)
                {
                    yield break;
                }
            }
        }

        private static bool MatchesTitle(string file, string title, bool requireStructuralSuffix = false)
        {
            string stem = RevisionSuffix().Replace(FileWords(Path.GetFileNameWithoutExtension(file)), "");
            string canonical = FileWords(title);
            return (!requireStructuralSuffix && string.Equals(stem, canonical, StringComparison.OrdinalIgnoreCase))
                || new[] { " structure", " fixedstructure", " fixed structure", " skeletal", " skeletal formula",
                        " structural formula", " 2d", " chemical structure" }
                    .Any(suffix => string.Equals(stem, canonical + suffix, StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsStructureDescription(string? description, string title, string file) =>
            description is not null &&
            (StructureDescription().IsMatch(description) &&
                Regex.IsMatch(description, $@"(?<![\p{{L}}\d]){Regex.Escape(title)}(?![\p{{L}}\d])",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) ||
                description.Equals(title, StringComparison.OrdinalIgnoreCase) &&
                MatchesTitle(file, title, requireStructuralSuffix: true));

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
        private static bool IsWikipediaApi(Uri uri) => IsHttpsHost(uri, "en.wikipedia.org") &&
            (uri.AbsolutePath == "/w/api.php" || uri.AbsolutePath.StartsWith("/api/rest_v1/page/summary/", StringComparison.Ordinal));
        private static bool IsOriginalSvg(Uri uri) => IsHttpsHost(uri, "upload.wikimedia.org") &&
            OriginalSvgPath().IsMatch(uri.AbsolutePath);
        private static bool TryOriginalSvg(string? text, out Uri? uri) =>
            Uri.TryCreate(text, UriKind.Absolute, out uri) && IsOriginalSvg(uri);
        private static bool TryFilePage(string? text, out Uri? uri) =>
            Uri.TryCreate(text, UriKind.Absolute, out uri) &&
            (IsHttpsHost(uri, "commons.wikimedia.org") || IsHttpsHost(uri, "en.wikipedia.org")) &&
            uri.AbsolutePath.StartsWith("/wiki/File:", StringComparison.OrdinalIgnoreCase);
        private static string FileKey(string file) =>
            Whitespace().Replace((file.StartsWith("File:", StringComparison.OrdinalIgnoreCase) ? file[5..] : file)
                .Replace('_', ' ').Normalize().Trim(), " ");
        private static string FileWords(string file) => Whitespace().Replace(FileKey(file).Replace('-', ' '), " ");
        private static bool SameFile(string file, string? other) =>
            other is not null && FileKey(file).Equals(FileKey(other), StringComparison.OrdinalIgnoreCase);
        private static JsonElement Property(JsonElement item, string key) =>
            item.ValueKind == JsonValueKind.Object && item.TryGetProperty(key, out var property) ? property : default;
        private static string? Text(JsonElement item, string key) =>
            Property(item, key) is { ValueKind: JsonValueKind.String } property ? property.GetString() : null;
        private static IEnumerable<JsonElement> Items(JsonElement array) =>
            array.ValueKind == JsonValueKind.Array ? array.EnumerateArray() : Enumerable.Empty<JsonElement>();
        private static WikipediaSearchException AmbiguousTitle() =>
            new("Titre ambigu. Précisez le nom anglais de la molécule.");

        [GeneratedRegex(@"\s+")] private static partial Regex Whitespace();
        [GeneratedRegex(@"<[^>]*>")] private static partial Regex HtmlTag();
        [GeneratedRegex(@"\A/wikipedia/(?:commons|en)/[0-9a-f]/[0-9a-f]{2}/[^/]+\.svg\z", RegexOptions.IgnoreCase)]
        private static partial Regex OriginalSvgPath();
        [GeneratedRegex(@"^[ \t]*\{\{[ \t]*(?:infobox[ _]+drug|drugbox|chembox|infobox[ _]+chemical)\b",
            RegexOptions.IgnoreCase | RegexOptions.Multiline)]
        private static partial Regex ChemicalInfobox();
        [GeneratedRegex(@"^[ \t]*\|[ \t]*(?:image(?:file)?(?:[0-9]+|[lr])?)[ \t]*=[ \t]*(?<file>[^\[\]{}|<>\r\n]+?\.svg)[ \t\r]*$",
            RegexOptions.IgnoreCase)]
        private static partial Regex ImageParameter();
        [GeneratedRegex(@"\{\{|\}\}")] private static partial Regex TemplateDelimiter();
        [GeneratedRegex(@" v(?:ersion)?[ .]*[0-9]+(?:\.[0-9]+)*\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex RevisionSuffix();
        [GeneratedRegex(@"\b(?:skeletal formula|structural formula|chemical structure|2d structure|structure of)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex StructureDescription();
    }

    internal sealed class WikipediaSearchException(string message) : Exception(message);
}
