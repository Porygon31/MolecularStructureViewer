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
    /// <summary>
    /// Cherche une molécule sur Wikipédia en anglais et rapporte son dessin.
    /// </summary>
    /// <remarks>
    /// Trajet complet d’une recherche, du nom saisi au dessin affiché :
    /// 1. SearchMoleculeAsync reçoit le nom saisi dans un panneau et le vérifie.
    /// 2. ReadArticleAsync trouve l’article. S’il n’existe pas sous ce nom exact, ReadArticleWithExactCaseAsync cherche le
    ///    même titre avec d’autres majuscules.
    /// 3. SearchAsync lit le début de l’article. InfoboxImages y relève les images de l’infobox, le tableau récapitulatif
    ///    placé à droite de l’article.
    /// 4. ReadStructureAsync examine ces images l’une après l’autre : la fiche d’abord, le fichier ensuite. La première
    ///    valable est retenue.
    /// 5. Le panneau, MoleculeViewer, dessine le résultat. Si l’article ou son dessin est introuvable, il ouvre plutôt une
    ///    fenêtre avec les titres de GetSuggestionsAsync.
    ///
    /// Deux formats sont acceptés. Un SVG est un dessin fait de tracés, net à toutes les tailles. Un PNG est une image en
    /// pixels, utilisée seulement si aucun SVG ne convient.
    /// </remarks>
    public sealed partial class WikipediaService : IDisposable
    {
        private const string Wikipedia = "https://en.wikipedia.org";
        // Réponse la plus longue acceptée de l’API, l’accès de Wikipédia prévu pour les programmes : 1 Mo.
        private const int JsonLimit = 1024 * 1024;
        // Nom que les serveurs donnent à chaque format de fichier, ou type MIME.
        private const string SvgMime = "image/svg+xml";
        private const string PngMime = "image/png";
        private readonly HttpClient client;
        // Wikimedia demande au plus deux téléchargements de fichiers simultanés par client.
        private readonly SemaphoreSlim requestGate = new(2);

        // Les redirections ne sont pas suivies d’office : DownloadAsync contrôle chaque nouvelle adresse avant d’y aller.
        public WikipediaService() : this(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli
        })
        {
        }

        /// <summary>Permet aux tests de remplacer Internet par un faux Wikipédia.</summary>
        internal WikipediaService(HttpMessageHandler handler)
        {
            client = new HttpClient(handler);
            // Wikimedia demande à chaque programme de se présenter et de donner une adresse où joindre ses auteurs.
            client.DefaultRequestHeaders.UserAgent.ParseAdd(
                "MolecularStructureViewer/0.1.7 (https://github.com/Porygon31/MolecularStructureViewer)");
        }

        public void Dispose()
        {
            client.Dispose();
        }

        /// <summary>Cherche le dessin d’une molécule d’après le nom saisi par l’utilisateur.</summary>
        /// <returns>
        /// La molécule et son dessin. Un échec est signalé par une exception, que le panneau traduit en message.
        /// </returns>
        public async Task<Molecule> SearchMoleculeAsync(string name, CancellationToken cancellationToken)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            // Retire les espaces en trop : « acetic   acid » devient « acetic acid ».
            string query = Whitespace().Replace(name.Trim(), " ");
            // Refuse ce qui ne peut pas être un seul titre : plus de 255 octets, « . », « .. », ou un texte avec « | », le
            // signe qui sépare plusieurs titres dans une demande à l’API.
            if (Encoding.UTF8.GetByteCount(query) > 255 || query.Contains('|') || query is "." or "..")
            {
                throw new WikipediaSearchException("Saisissez un seul titre d’article Wikipédia valide.");
            }

            // ConfigureAwait(false), présent dans tout ce fichier, laisse la suite du travail se faire en arrière-plan : la
            // fenêtre reste ainsi fluide.
            return await SearchAsync(query, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>Enchaîne les étapes 2 à 4 : trouver l’article, relever ses images, garder la première valable.</summary>
        private async Task<Molecule> SearchAsync(string query, CancellationToken token)
        {
            // Cherche l’article sous le nom exact, puis avec d’autres majuscules.
            var (title, pageImage) = await ReadArticleAsync(query, token).ConfigureAwait(false)
                ?? await ReadArticleWithExactCaseAsync(query, token).ConfigureAwait(false)
                ?? throw new WikipediaNoResultException("Article introuvable. Essayez le nom anglais de la molécule.");

            // Lit seulement le début de l’article (section 0), où se trouve l’infobox : son texte brut, tel que ses auteurs
            // l’écrivent, et la liste de ses images.
            using var leadQuery = await ReadJsonAsync(ActionUrl(
                $"action=parse&page={Uri.EscapeDataString(title)}&section=0&prop=wikitext%7Cimages"), token).ConfigureAwait(false);
            var lead = Property(leadQuery.RootElement, "parse");
            var articleImages = Items(Property(lead, "images")).Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => FileKey(item.GetString()!)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            // Garde les images de l’infobox que l’article utilise vraiment, sans doublon. Les dessins principaux passent
            // d’abord puis, à rôle égal, l’illustration de l’article.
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

            // Ordre d’essai : les SVG de l’infobox, puis un SVG nommé comme l’article, puis les PNG de l’infobox.
            var candidates = illustrations.Where(image => image.IsSvg).ToList();
            string alternative = title + ".svg";
            if (!candidates.Any(image => SameFile(image.FileName, alternative)))
            {
                // Ce repli conserve les originaux vectoriels absents de l’infobox, après confirmation de leur identité.
                candidates.Add(new Illustration(alternative, ImageRole.Alternative));
            }
            candidates.AddRange(illustrations.Where(image => !image.IsSvg));

            // Essaie chaque image dans cet ordre. La première valable termine la recherche.
            Exception? firstRejection = null;
            Molecule? embeddedPng = null;
            foreach (var image in candidates)
            {
                try
                {
                    var molecule = await ReadStructureAsync(image, title, query, token).ConfigureAwait(false);
                    // Ce SVG n’emballait qu’un PNG. Il est mis de côté, car un vrai dessin peut encore suivre.
                    if (image.IsSvg && molecule.SvgContent is null)
                    {
                        embeddedPng ??= molecule;
                        continue;
                    }
                    return molecule;
                }
                catch (Exception exception) when (IsRejectedImage(exception))
                {
                    // Le SVG nommé comme l’article n’était qu’une supposition : son absence n’explique pas l’échec.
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

            // Aucune image valable : la raison donnée est celle de la première image refusée dans l’infobox.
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

        /// <summary>
        /// Demande à Wikipédia l’article qui porte ce titre. Une redirection est suivie : c’est un autre nom qui mène à
        /// l’article, comme « Acetylsalicylic acid » pour « Aspirin ».
        /// </summary>
        /// <returns>Le titre définitif et l’illustration de l’article, ou null si l’article n’existe pas.</returns>
        private async Task<(string Title, string? PageImage)?> ReadArticleAsync(string title, CancellationToken token)
        {
            using var response = await ReadJsonAsync(ActionUrl(
                $"action=query&titles={Uri.EscapeDataString(title)}&redirects=1&prop=pageimages%7Cpageprops&piprop=name&ppprop=disambiguation"),
                token).ConfigureAwait(false);
            var article = Property(response.RootElement, "query");
            var page = Items(Property(article, "pages")).SingleOrDefault();
            string? resolvedTitle = Text(page, "title");
            // « ns » vaut 0 pour un article, et une autre valeur pour une page d’aide, de discussion ou de fichier.
            if (Integer(page, "ns") != 0 ||
                Property(page, "missing").ValueKind != JsonValueKind.Undefined || string.IsNullOrWhiteSpace(resolvedTitle))
            {
                return null;
            }

            // Page d’homonymie, qui liste plusieurs sens, ou redirection vers un simple paragraphe : le nom ne désigne pas
            // une molécule précise.
            if (Property(Property(page, "pageprops"), "disambiguation").ValueKind != JsonValueKind.Undefined ||
                Items(Property(article, "redirects")).Any(redirect => Text(redirect, "tofragment") is not null))
            {
                throw AmbiguousTitle(resolvedTitle);
            }

            return (resolvedTitle, Text(page, "pageimage"));
        }

        /// <summary>Cherche un titre qui ne diffère du nom saisi que par ses majuscules.</summary>
        /// <returns>L’article trouvé, ou null si aucun titre ne correspond.</returns>
        private async Task<(string Title, string? PageImage)?> ReadArticleWithExactCaseAsync(string query, CancellationToken token)
        {
            // Demande les 10 premiers titres proches, comme le champ de recherche de Wikipédia.
            using var response = await ReadJsonAsync(ActionUrl(
                $"action=opensearch&search={Uri.EscapeDataString(query)}&limit=10&namespace=0&redirects=return"),
                token).ConfigureAwait(false);
            string normalizedQuery = query.Replace('_', ' ').Normalize();
            // La réponse contient d’abord le nom cherché, puis la liste des titres : Skip(1) passe à cette liste.
            // Seule une différence de casse autorise une relance sans choix de l’utilisateur.
            var matches = Items(Items(response.RootElement).Skip(1).FirstOrDefault())
                .Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString()!)
                .Where(title => title.Normalize().Equals(normalizedQuery, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.Ordinal)
                .Take(2)
                .ToArray();
            // Deux titres ne diffèrent que par leurs majuscules : seul l’utilisateur peut choisir.
            if (matches.Length > 1)
            {
                throw AmbiguousTitle();
            }
            return matches.Length == 1
                ? await ReadArticleAsync(matches[0], token).ConfigureAwait(false)
                : null;
        }

        /// <summary>
        /// Propose jusqu’à cinq articles de chimie dont le titre, ou un autre nom, est proche du nom cherché.
        /// Le nom cherché et failedTitle, l’article déjà essayé sans succès, ne sont pas proposés.
        /// </summary>
        internal async Task<IReadOnlyList<WikipediaSuggestion>> GetSuggestionsAsync(
            string name, string? failedTitle, CancellationToken token)
        {
            string query = Whitespace().Replace(name.Replace('_', ' ').Trim(), " ").Normalize();
            // Une seule requête classe les titres, résout les alias et vérifie les infobox.
            // Elle ne s’intéresse qu’à ces quatre infobox, celles de la chimie.
            const string templates = "Template:Drugbox|Template:Infobox drug|Template:Chembox|Template:Infobox chemical";
            using var response = await ReadJsonAsync(ActionUrl(
                $"action=query&generator=prefixsearch&gpssearch={Uri.EscapeDataString(query)}&gpslimit=50&gpsnamespace=0" +
                "&redirects=1&prop=templates%7Cpageprops&ppprop=disambiguation&tllimit=max" +
                $"&tltemplates={Uri.EscapeDataString(templates)}"), token).ConfigureAwait(false);
            var results = Property(response.RootElement, "query");
            // Un alias est un autre nom qui mène à un article. Les alias sont rangés ici par titre d’arrivée.
            var redirects = Items(Property(results, "redirects")).ToLookup(item => Text(item, "to"));
            var suggestions = new List<WikipediaSuggestion>(5);
            // Titres à ne pas proposer : le nom cherché, l’article déjà essayé, puis chaque titre ajouté à la liste.
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { query };
            if (failedTitle is not null)
            {
                seen.Add(failedTitle);
            }

            // Les pages arrivent par identifiant de page. L’index restitue l’ordre de pertinence.
            foreach (var page in Items(Property(results, "pages")).OrderBy(page => Integer(page, "index")))
            {
                string? title = Text(page, "title");
                // Ignore les pages inexistantes, les pages d’homonymie et celles qui n’ont pas d’infobox de chimie.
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

        // Ces erreurs ne concernent qu’une image : la recherche essaie la suivante. Les autres, comme une panne de réseau,
        // arrêtent toute la recherche.
        private static bool IsRejectedImage(Exception exception) => exception is
            WikipediaSearchException or SvgImageElementException or InvalidDataException or XmlException or
            HttpRequestException { StatusCode: HttpStatusCode.NotFound };

        /// <summary>Vérifie la fiche Wikimedia d’une image, puis télécharge le fichier et le contrôle.</summary>
        /// <returns>La molécule prête à dessiner. Une image refusée est signalée par une exception.</returns>
        private async Task<Molecule> ReadStructureAsync(Illustration image, string title, string query, CancellationToken token)
        {
            // Demande la fiche du fichier : adresse, format, description, auteur et licence.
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
            // Le nom, le format et les deux adresses doivent concorder, et l’image être une formule dessinée à plat.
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
            // Un dessin dont la réutilisation n’est pas clairement permise est refusé.
            if (!IsReusableLicense(license, author, attribution, licenseUrl) ||
                MetadataText(metadata, "Restrictions") is not null)
            {
                throw new WikipediaSearchException($"Les conditions de réutilisation de ce {format} ne sont pas confirmées.");
            }

            // Télécharge le fichier. Le contenu d’un SVG est contrôlé aussitôt, celui d’un PNG au moment de l’afficher.
            byte[] data = await DownloadAsync(fileUrl, isSvg ? SvgValidation.MaxBytes : PngPreview.MaxBytes, mime, token)
                .ConfigureAwait(false);
            (string? content, bool usesColor, byte[]? png) = isSvg ? SvgValidation.Read(data) : (null, false, data);
            // Provenance du dessin. Elle sert au lien affiché sous l’image et à la notice de l’export.
            var source = new WikimediaSource(
                new Uri($"{Wikipedia}/wiki/{Uri.EscapeDataString(title.Replace(' ', '_'))}"), fileUrl, filePageUrl!,
                fileTitle["File:".Length..], author, MetadataText(metadata, "Credit"), license!, licenseUrl, attribution);
            // Pas de numéro PubChem (null), et une seule correspondance (1).
            return new Molecule(null, query, png, 1)
            {
                WikipediaTitle = title,
                SvgContent = content,
                WikimediaSource = source,
                UsesColor = usesColor
            };
        }

        /// <summary>Interroge l’API et lit sa réponse en JSON, un texte organisé en champs nommés.</summary>
        private async Task<JsonDocument> ReadJsonAsync(Uri uri, CancellationToken token)
        {
            byte[] data = await DownloadAsync(uri, JsonLimit, mime: null, token).ConfigureAwait(false);
            var document = JsonDocument.Parse(data);
            // L’API peut répondre avec succès tout en signalant une erreur dans ce champ.
            if (Property(document.RootElement, "error") is { ValueKind: JsonValueKind.Object } error)
            {
                string? code = Text(error, "code");
                document.Dispose();
                // Serveurs surchargés ou trop de demandes : même message que pour un service indisponible.
                if (code is "maxlag" or "ratelimited")
                {
                    throw new HttpRequestException("Limite de l’API Wikimedia.", null, HttpStatusCode.ServiceUnavailable);
                }
                throw new WikipediaSearchException("Wikipédia n’a pas pu lire cet article ou ce fichier.");
            }

            return document;
        }

        /// <summary>
        /// Télécharge un fichier du format mime, ou une réponse de l’API si mime vaut null.
        /// L’adresse et la taille sont toujours contrôlées.
        /// </summary>
        private async Task<byte[]> DownloadAsync(Uri uri, int maximumBytes, string? mime, CancellationToken token)
        {
            string requestedFile = mime is not null ? Uri.UnescapeDataString(uri.Segments[^1]) : "";
            // Attend son tour : jamais plus de deux demandes en même temps.
            await requestGate.WaitAsync(token).ConfigureAwait(false);
            try
            {
                // Le délai commence après l’attente. Un panneau bloqué retarde les autres sans les faire échouer.
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromSeconds(20));
                // Suit au plus trois redirections. Chaque adresse est contrôlée avant d’être appelée.
                for (int redirects = 0; redirects <= 3; redirects++)
                {
                    // Seules adresses permises : l’API de Wikipédia, ou le fichier demandé sur le serveur d’images.
                    if (!(mime is null ? IsWikipediaApi(uri) :
                        IsOriginalFile(uri, mime) && SameFile(requestedFile, Uri.UnescapeDataString(uri.Segments[^1]))))
                    {
                        throw new InvalidDataException("Wikimedia a proposé une adresse non autorisée.");
                    }

                    // Lit d’abord l’en-tête seul, pour refuser une mauvaise réponse sans la télécharger en entier.
                    using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                        .ConfigureAwait(false);
                    // Le serveur renvoie vers une autre adresse : recommencer avec elle.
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

                    // Contrôle la taille annoncée par le serveur.
                    if (response.Content.Headers.ContentLength > maximumBytes)
                    {
                        throw new InvalidDataException("La réponse Wikimedia est trop volumineuse.");
                    }
                    await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
                    using var bytes = new MemoryStream();
                    // Contrôle aussi la taille reçue, morceau par morceau, car l’annonce peut manquer ou être fausse.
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
                // Personne n’a annulé la recherche : c’est donc le délai de 20 secondes qui est dépassé.
                throw new TimeoutException("Délai d’attente Wikipédia dépassé.", exception);
            }
            finally
            {
                // Laisse la place à la demande suivante, même après un échec.
                requestGate.Release();
            }
        }

        /// <summary>Relève les images citées dans l’infobox de chimie et distingue le dessin principal des autres.</summary>
        private static IEnumerable<Illustration> InfoboxImages(string wikitext)
        {
            // Les fichiers de la section d’introduction doivent aussi figurer dans l’infobox chimique.
            // Retire d’abord les commentaires et les passages que Wikipédia n’interprète pas.
            wikitext = InactiveWikitext().Replace(wikitext, "");
            var start = ChemicalInfobox().Match(wikitext);
            if (!start.Success)
            {
                yield break;
            }
            // Un champ d’image a la forme « image = Caffeine.svg ». Les autres champs sont ignorés.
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
                    // « image » et « image1 » désignent le dessin principal, « image2 » ou « imageL » une autre vue.
                    ImageRole role = match.Groups["slot"].Value is "" or "1" ? ImageRole.Primary : ImageRole.Secondary;
                    yield return new Illustration(file.Groups["file"].Value.Trim(), role);
                }
            }
        }

        /// <summary>
        /// Découpe l’infobox en champs, séparés par « | ». La lecture commence à offset, juste après le nom de l’infobox.
        /// </summary>
        private static IEnumerable<string> InfoboxParameters(string wikitext, int offset)
        {
            // Dans le texte brut, « {{…}} » insère un modèle, comme l’infobox elle-même, et « [[…]] » un lien. Ces compteurs
            // disent combien sont ouverts. Au départ, il y a un modèle ouvert : l’infobox.
            int templateDepth = 1;
            int linkDepth = 0;
            // Début du champ en cours, ou -1 avant le premier « | ».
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
                    // Fin de l’infobox.
                    if (token.Value == "}}")
                    {
                        yield break;
                    }
                }

                // Met les compteurs à jour pour le signe suivant.
                switch (token.Value)
                {
                    case "{{": templateDepth++; break;
                    case "}}": templateDepth--; break;
                    case "[[": linkDepth++; break;
                    case "]]": linkDepth = Math.Max(0, linkDepth - 1); break;
                }
            }
        }

        /// <summary>Indique si l’image est une formule dessinée à plat, d’après son rôle et sa description.</summary>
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

            // Toute autre image doit être décrite comme une formule. La description du SVG nommé comme l’article doit aussi
            // citer ce nom.
            return description is not null && (planar.Success || StructureDescription().IsMatch(description)) &&
                (image.Role != ImageRole.Alternative || Regex.IsMatch(description,
                    $@"(?<![\p{{L}}\d]){Regex.Escape(title)}(?![\p{{L}}\d])",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
        }

        /// <summary>
        /// Accepte le domaine public, CC0, CC BY et CC BY-SA. Ces deux dernières licences obligent à citer l’auteur et la
        /// licence : l’un et l’autre doivent donc être connus.
        /// </summary>
        private static bool IsReusableLicense(string? license, string? author, string? attribution, string? licenseUrl) =>
            license is "Public domain" or "CC0" or "CC0 1.0" ||
            (license is not null && (license.StartsWith("CC BY ", StringComparison.Ordinal) ||
                license.StartsWith("CC BY-SA ", StringComparison.Ordinal)) &&
                (author is not null || attribution is not null) &&
                Uri.TryCreate(licenseUrl, UriKind.Absolute, out var link) &&
                (link.Scheme == Uri.UriSchemeHttps || link.Scheme == Uri.UriSchemeHttp) &&
                link.Host == "creativecommons.org");

        /// <summary>Lit un champ de la fiche sans sa mise en forme HTML. Renvoie null s’il est absent ou vide.</summary>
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

        // Adresse d’une demande à l’API. Avec maxlag=5, l’API refuse si ses serveurs ont plus de 5 secondes de retard.
        private static Uri ActionUrl(string query) => new($"{Wikipedia}/w/api.php?{query}&format=json&formatversion=2&maxlag=5");

        // Contrôle commun aux trois suivants : connexion chiffrée, serveur attendu, et rien d’ajouté à l’adresse.
        private static bool IsHttpsHost(Uri uri, string host) =>
            uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo.Length == 0 &&
            uri.Fragment.Length == 0 && uri.Host.Equals(host, StringComparison.OrdinalIgnoreCase);
        private static bool IsWikipediaApi(Uri uri) => IsHttpsHost(uri, "en.wikipedia.org") && uri.AbsolutePath == "/w/api.php";
        // Fichier original, et non une de ses miniatures.
        private static bool IsOriginalFile(Uri uri, string mime) => IsHttpsHost(uri, "upload.wikimedia.org") &&
            OriginalFilePath().IsMatch(uri.AbsolutePath) &&
            uri.AbsolutePath.EndsWith(mime == SvgMime ? ".svg" : ".png", StringComparison.OrdinalIgnoreCase);
        // Fiche d’un fichier, sur Wikimedia Commons (la médiathèque commune) ou sur Wikipédia.
        private static bool TryFilePage(string? text, out Uri? uri) =>
            Uri.TryCreate(text, UriKind.Absolute, out uri) &&
            (IsHttpsHost(uri, "commons.wikimedia.org") || IsHttpsHost(uri, "en.wikipedia.org")) &&
            uri.AbsolutePath.StartsWith("/wiki/File:", StringComparison.OrdinalIgnoreCase);

        // Écrit un nom de fichier toujours de la même façon : « File:Acetic_acid.svg » devient « Acetic acid.svg ».
        private static string FileKey(string file) =>
            Whitespace().Replace((file.StartsWith("File:", StringComparison.OrdinalIgnoreCase) ? file[5..] : file)
                .Replace('_', ' ').Normalize().Trim(), " ");
        private static bool SameFile(string file, string? other) =>
            other is not null && FileKey(file).Equals(FileKey(other), StringComparison.OrdinalIgnoreCase);

        // Lecture prudente du JSON : un champ absent ou d’un autre type donne une valeur vide, jamais une erreur.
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

        // Les motifs qui suivent sont des expressions régulières : chacun reconnaît les textes d’une certaine forme.
        // Le commentaire dit laquelle, avec un exemple.

        // Espaces à la suite, comme dans « acetic   acid ».
        [GeneratedRegex(@"\s+")] private static partial Regex Whitespace();
        // Balise de mise en forme HTML, comme « <b> ».
        [GeneratedRegex(@"<[^>]*>")] private static partial Regex HtmlTag();
        // Chemin d’un fichier original, comme « /wikipedia/commons/8/8c/Caffeine_structure.svg », mais pas de sa miniature
        // « /wikipedia/commons/thumb/8/8c/Caffeine_structure.svg/330px-Caffeine_structure.svg.png ».
        [GeneratedRegex(@"\A/wikipedia/(?:commons|en)/[0-9a-f]/[0-9a-f]{2}/[^/]+\.(?:svg|png)\z", RegexOptions.IgnoreCase)]
        private static partial Regex OriginalFilePath();
        // Passage que Wikipédia n’interprète pas, comme « <!-- à revoir --> » ou « <nowiki>[[exemple]]</nowiki> ».
        [GeneratedRegex(@"<!--[\s\S]*?-->|<nowiki\b[^>]*>[\s\S]*?</nowiki\s*>",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
        private static partial Regex InactiveWikitext();
        // Début d’une infobox de chimie, comme « {{Drugbox | ».
        [GeneratedRegex(@"\{\{\s*(?:infobox[ _]+drug|drugbox|chembox|infobox[ _]+chemical)(?=\s*[|}])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex ChemicalInfobox();
        // Champ d’image de l’infobox, comme « image2 = Caffeine.svg ». Le groupe slot retient le numéro ou le côté, ici 2.
        [GeneratedRegex(@"\A\s*image(?:file)?(?<slot>[lr][0-9]*|[0-9]+[lr]?)?\s*=\s*(?<value>[\s\S]*)\z",
            RegexOptions.IgnoreCase)]
        private static partial Regex ImageParameter();
        // Nom de fichier au début de ce champ, comme « Caffeine.svg » ou « [[File:Caffeine.svg|thumb]] ».
        [GeneratedRegex(@"\A(?:\[\[[ \t]*)?(?:(?:file|image):[ \t]*)?(?<file>[^\[\]{}|<>\r\n]+?\.(?:svg|png))[ \t]*(?=\||\]\]|<!--|\z)",
            RegexOptions.IgnoreCase)]
        private static partial Regex ImageValue();
        // Signes qui structurent le texte brut : « {{ », « }} », « [[ », « ]] » et « | ».
        [GeneratedRegex(@"\{\{|\}\}|\[\[|\]\]|\|")] private static partial Regex TemplateToken();
        // Description d’une formule dessinée à plat, comme « Skeletal formula of caffeine » ou « 2D structure ».
        [GeneratedRegex(@"\b(?:skeletal|structural|chemical|2[ -]?d) (?:formula(?:e|s)?|structures?|diagrams?)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex PlanarDescription();
        // Description plus vague, comme « Structure of caffeine ».
        [GeneratedRegex(@"\bstructures? of\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex StructureDescription();
        // Description d’un modèle en 3D, d’un cristal ou d’une photo, comme « Ball-and-stick model of caffeine ».
        [GeneratedRegex(@"\b(?:3[ -]?d|ball[ -]and[ -]stick|space[ -]?fill(?:ing)?|crystal structures?|photographs?)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex NonSkeletalMedia();

        // Du plus sûr au moins sûr, car les images sont triées dans cet ordre : dessin principal de l’infobox, autre image
        // de l’infobox, SVG nommé comme l’article.
        private enum ImageRole { Primary, Secondary, Alternative }

        // Image à essayer : son nom de fichier et son rôle.
        private readonly record struct Illustration(string FileName, ImageRole Role)
        {
            public bool IsSvg => FileName.EndsWith(".svg", StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>Titre proposé à l’utilisateur et, s’il y en a un, l’autre nom qui y mène.</summary>
    internal sealed record WikipediaSuggestion(string Title, string? RedirectedFrom);

    /// <summary>Échec de la recherche. Son message est écrit pour l’utilisateur et s’affiche tel quel.</summary>
    internal class WikipediaSearchException(string message) : Exception(message);

    /// <summary>Article ou dessin introuvable, ou titre ambigu. Le panneau propose alors des titres proches.</summary>
    internal sealed class WikipediaNoResultException(string message, string? articleTitle = null) : WikipediaSearchException(message)
    {
        /// <summary>Page déjà essayée, à ne pas proposer de nouveau, ou null s’il n’y en a pas.</summary>
        internal string? ArticleTitle { get; } = articleTitle;
    }
}
