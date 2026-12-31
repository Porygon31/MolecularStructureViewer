using System.Globalization;
using System.Text.Json;

namespace MolecularStructureViewer.Services
{
    /// <summary>Une molécule de l’historique : titre de l’article, date d’affichage et miniature PNG.</summary>
    internal sealed record SearchHistoryEntry(string Title, DateTime ShownAt, byte[]? Thumbnail)
    {
        private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

        /// <summary>
        /// Écrit la date pour la liste, par exemple « Hier, 14:32 » ou « 12 décembre, 09:10 ». L’année n’est ajoutée que si
        /// ce n’est pas l’année en cours.
        /// </summary>
        internal string DescribeDate(DateTime now)
        {
            string day = (now.Date - ShownAt.Date).Days switch
            {
                0 => "Aujourd’hui",
                1 => "Hier",
                _ => ShownAt.ToString(ShownAt.Year == now.Year ? "d MMMM" : "d MMMM yyyy", French)
            };
            return $"{day}, {ShownAt.ToString("HH:mm", French)}";
        }
    }

    /// <summary>
    /// Dernières molécules affichées, conservées dans un fichier d’une session à l’autre.
    /// </summary>
    internal sealed class SearchHistory
    {
        internal const int Capacity = 10;
        private readonly string filePath;

        /// <summary>Emplacement habituel du fichier, dans le dossier %LOCALAPPDATA% de l’utilisateur.</summary>
        internal static string DefaultPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MolecularStructureViewer", "history.json");

        /// <summary>Les molécules, la plus récente en premier.</summary>
        internal IReadOnlyList<SearchHistoryEntry> Entries { get; private set; }

        internal SearchHistory(string filePath)
        {
            this.filePath = filePath;
            Entries = Clean(Load(filePath));
        }

        /// <summary>Ajoute une molécule en tête de l’historique et enregistre le fichier.</summary>
        /// <returns>false si le fichier n’a pas pu être écrit. La molécule figure quand même dans la liste.</returns>
        // shortcut: deux fenêtres du programme ne partagent pas leur liste, relire le fichier ici si le besoin apparaît.
        internal bool Add(SearchHistoryEntry entry)
        {
            Entries = Clean([entry, .. Entries]);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
                // Le remplacement final évite qu’une coupure pendant l’écriture n’abîme l’historique existant.
                string temporaryPath = filePath + ".tmp";
                File.WriteAllBytes(temporaryPath, JsonSerializer.SerializeToUtf8Bytes(Entries));
                File.Move(temporaryPath, filePath, overwrite: true);
                return true;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>Lit le fichier. Renvoie une liste vide s’il est absent ou illisible.</summary>
        private static SearchHistoryEntry?[] Load(string filePath)
        {
            try
            {
                var items = JsonSerializer.Deserialize<JsonElement[]>(File.ReadAllText(filePath)) ?? [];
                return [.. items.Select(ReadEntry)];
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
            {
                return [];
            }
        }

        /// <summary>Lit une molécule du fichier. Renvoie null si son titre ou sa date est inutilisable.</summary>
        // Une lecture valeur par valeur évite qu’une seule ligne abîmée ne fasse perdre toutes les autres.
        private static SearchHistoryEntry? ReadEntry(JsonElement item)
        {
            if (Text(nameof(SearchHistoryEntry.Title)) is not { } title ||
                Text(nameof(SearchHistoryEntry.ShownAt)) is not { } date ||
                !DateTime.TryParse(date.GetString(), CultureInfo.InvariantCulture, out var shownAt))
            {
                return null;
            }

            byte[]? thumbnail = null;
            Text(nameof(SearchHistoryEntry.Thumbnail))?.TryGetBytesFromBase64(out thumbnail);
            return new SearchHistoryEntry(title.GetString()!, shownAt, thumbnail);

            JsonElement? Text(string name) => item.ValueKind == JsonValueKind.Object &&
                item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value : null;
        }

        /// <summary>
        /// Retire les lignes inutilisables et les doublons, puis garde les plus récentes, dans la limite de Capacity.
        /// </summary>
        private static SearchHistoryEntry[] Clean(IEnumerable<SearchHistoryEntry?> entries) =>
        [
            .. entries.OfType<SearchHistoryEntry>()
                .Where(entry => !string.IsNullOrWhiteSpace(entry.Title))
                .DistinctBy(entry => entry.Title, StringComparer.OrdinalIgnoreCase)
                .Take(Capacity)
        ];
    }
}
