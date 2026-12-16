namespace MolecularStructureViewer.Models
{
    /// <summary>
    /// Résultat d'une recherche de structure 2D.
    /// </summary>
    /// <param name="CID">Identifiant disponible pour un résultat PubChem.</param>
    /// <param name="Name">Nom utilisé pour la recherche, sans les espaces de début et de fin.</param>
    /// <param name="StructureImage">PNG du parcours historique PubChem ou du repli Wikimedia.</param>
    /// <param name="MatchCount">Nombre de correspondances pour ce nom.</param>
    public sealed record Molecule(int? CID, string Name, byte[]? StructureImage, int MatchCount)
    {
        public bool IsAmbiguous => MatchCount > 1;
        public string? WikipediaTitle { get; init; }
        public string? SvgContent { get; init; }
        public WikimediaSource? WikimediaSource { get; init; }
        public bool UsesColor { get; init; }
    }

    public sealed record WikimediaSource(
        Uri ArticleUrl, Uri FileUrl, Uri FilePageUrl, string FileName,
        string? Author, string? Credit, string License, string? LicenseUrl, string? Attribution);
}
