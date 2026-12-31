using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using MolecularStructureViewer.Models;

namespace MolecularStructureViewer.Services
{
    /// <summary>
    /// Cherche une molécule dans PubChem, une base de données chimique publique. Le programme ne s’en sert pas aujourd’hui :
    /// cette ancienne recherche est gardée pour la V0.2, décrite dans DEVELOPMENT_PLAN.md.
    /// </summary>
    /// <remarks>Un CID est le numéro d’une molécule dans PubChem.</remarks>
    public sealed class PubChemService
    {
        private const string CompoundEndpoint = "https://pubchem.ncbi.nlm.nih.gov/rest/pug/compound";
        private readonly HttpClient httpClient;

        public PubChemService(HttpClient httpClient)
        {
            ArgumentNullException.ThrowIfNull(httpClient);
            this.httpClient = httpClient;
        }

        /// <summary>
        /// Renvoie les CID dans l'ordre fourni par PubChem, ou une liste vide si le nom est introuvable.
        /// </summary>
        public async Task<int[]> GetCompoundIdsAsync(string name, CancellationToken cancellationToken)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            string encodedName = Uri.EscapeDataString(name.Trim());
            string url = $"{CompoundEndpoint}/name/{encodedName}/cids/JSON";

            using HttpResponseMessage response = await httpClient.GetAsync(url, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return [];
            }

            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync<CompoundIdsResponse>(cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            return result?.IdentifierList?.CID ?? [];
        }

        /// <summary>Télécharge l’image PNG d’une molécule.</summary>
        public Task<byte[]> GetStructureImageAsync(int cid, CancellationToken cancellationToken)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cid);
            string identifier = cid.ToString(CultureInfo.InvariantCulture);
            return httpClient.GetByteArrayAsync($"{CompoundEndpoint}/cid/{identifier}/PNG", cancellationToken);
        }

        /// <summary>
        /// Télécharge l'image du premier CID renvoyé et signale les correspondances multiples.
        /// </summary>
        /// <returns>La molécule trouvée, ou null si le nom ne correspond à aucun CID.</returns>
        public async Task<Molecule?> SearchMoleculeAsync(string name, CancellationToken cancellationToken)
        {
            int[] compoundIds = await GetCompoundIdsAsync(name, cancellationToken).ConfigureAwait(false);
            if (compoundIds.Length == 0)
            {
                return null;
            }

            int cid = compoundIds[0];
            byte[] image = await GetStructureImageAsync(cid, cancellationToken).ConfigureAwait(false);
            return new Molecule(cid, name.Trim(), image, compoundIds.Length);
        }

        private sealed record CompoundIdsResponse(IdentifierList? IdentifierList);
        private sealed record IdentifierList(int[]? CID);
    }
}
