using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Web;

namespace MolecularStructureViewer.Tests
{
    /// <summary>
    /// Répond comme Wikipédia et Wikimedia, avec le même dessin SVG pour chaque molécule demandée.
    /// Les tests n’ont ainsi pas besoin d’Internet.
    /// </summary>
    internal sealed class FakeWikipedia : HttpMessageHandler
    {
        internal bool Offline { get; set; }

        /// <summary>Cette molécule ne répond jamais.</summary>
        internal string? HeldTitle { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            // Comme sur le réseau, aucune réponse n’arrive avant le retour de l’appel.
            await Task.Delay(1, token).ConfigureAwait(false);
            var uri = request.RequestUri!;
            var query = HttpUtility.ParseQueryString(uri.Query);
            bool isFile = uri.Host == "upload.wikimedia.org";
            string source = isFile ? Uri.UnescapeDataString(uri.Segments[^1]) : query["titles"] ?? query["page"]!;
            string title = source.Replace("File:", "").Replace(".svg", "");
            if (Offline)
            {
                throw new HttpRequestException("hors ligne");
            }
            if (title == HeldTitle)
            {
                await Task.Delay(Timeout.Infinite, token);
            }

            string path = Uri.EscapeDataString(title + ".svg");
            object? fileDetails = query["prop"] != "imageinfo" ? null : new[]
            {
                new
                {
                    mime = "image/svg+xml",
                    url = "https://upload.wikimedia.org/wikipedia/commons/a/ab/" + path,
                    descriptionurl = "https://commons.wikimedia.org/wiki/File:" + path,
                    extmetadata = new { LicenseShortName = new { value = "CC0" } }
                }
            };
            object answer = query["action"] == "parse"
                ? new { parse = new { wikitext = $"{{{{Infobox drug| image = {title}.svg}}}}", images = new[] { title + ".svg" } } }
                : new { query = new { pages = new[] { new { title = query["titles"], ns = 0, imageinfo = fileDetails } } } };
            string body = isFile
                ? """<svg xmlns="http://www.w3.org/2000/svg" width="60" height="40"><path d="M5 5L55 35" stroke="#000"/></svg>"""
                : JsonSerializer.Serialize(answer);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, isFile ? "image/svg+xml" : "application/json")
            };
        }
    }
}
