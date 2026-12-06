namespace MolecularStructureViewer.Models
{
    /// <summary>
    /// Résultat d'une recherche de structure 2D dans PubChem.
    /// </summary>
    /// <param name="CID">Identifiant PubChem retenu.</param>
    /// <param name="Name">Nom utilisé pour la recherche, sans les espaces de début et de fin.</param>
    /// <param name="StructureImage">Octets de la représentation 2D au format PNG.</param>
    /// <param name="MatchCount">Nombre de CID renvoyés pour ce nom.</param>
    public sealed record Molecule(int CID, string Name, byte[] StructureImage, int MatchCount)
    {
        public bool IsAmbiguous => MatchCount > 1;
    }
}
