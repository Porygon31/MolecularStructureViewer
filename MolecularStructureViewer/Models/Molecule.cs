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
        /// <summary>Plusieurs molécules correspondent à ce nom. Ce cas n’existe qu’avec PubChem.</summary>
        public bool IsAmbiguous => MatchCount > 1;
        /// <summary>Titre de l’article trouvé. Le panneau l’affiche en haut.</summary>
        public string? WikipediaTitle { get; init; }
        /// <summary>Texte du dessin SVG, ou null si seul un PNG est disponible.</summary>
        public string? SvgContent { get; init; }
        /// <summary>Provenance du dessin, pour le lien affiché et la notice de l’export.</summary>
        public WikimediaSource? WikimediaSource { get; init; }
        /// <summary>Le SVG contient autre chose que du noir, du gris et du blanc.</summary>
        public bool UsesColor { get; init; }
    }

    /// <summary>
    /// Provenance d’un dessin, telle que Wikimedia l’indique. FileUrl mène au fichier original et FilePageUrl à sa fiche,
    /// qui donne l’auteur et la licence.
    /// </summary>
    public sealed record WikimediaSource(
        Uri ArticleUrl, Uri FileUrl, Uri FilePageUrl, string FileName,
        string? Author, string? Credit, string License, string? LicenseUrl, string? Attribution);
}
