using System.Globalization;
using System.Text.Json;

namespace MolecularStructureViewer.Services
{
    internal sealed record SearchHistoryEntry(string Title, DateTime ShownAt, byte[]? Thumbnail)
    {
        private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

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

        internal static string DefaultPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MolecularStructureViewer", "history.json");

        internal IReadOnlyList<SearchHistoryEntry> Entries { get; private set; }

        internal SearchHistory(string filePath)
        {
            this.filePath = filePath;
            Entries = Clean(Load(filePath));
        }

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

        private static SearchHistoryEntry[] Clean(IEnumerable<SearchHistoryEntry?> entries) =>
        [
            .. entries.OfType<SearchHistoryEntry>()
                .Where(entry => !string.IsNullOrWhiteSpace(entry.Title))
                .DistinctBy(entry => entry.Title, StringComparer.OrdinalIgnoreCase)
                .Take(Capacity)
        ];
    }
}
