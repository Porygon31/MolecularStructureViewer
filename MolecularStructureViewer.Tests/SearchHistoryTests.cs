using System.Text;
using System.Text.Json;
using MolecularStructureViewer.Services;

namespace MolecularStructureViewer.Tests
{
    /// <summary>
    /// Vérifie le fichier de l’historique : ordre, limite de 10, doublons, fichier abîmé et dates affichées. Chaque test
    /// travaille dans un dossier temporaire, jamais dans l’historique de l’utilisateur.
    /// </summary>
    [TestClass]
    public class SearchHistoryTests
    {
        private readonly string folder = Directory.CreateTempSubdirectory("msv-").FullName;

        // Le sous-dossier n’existe pas encore, comme au premier lancement du programme.
        private string FilePath => Path.Combine(folder, "sub", "history.json");

        [TestCleanup]
        public void DeleteFolder() => Directory.Delete(folder, recursive: true);

        private static SearchHistoryEntry Entry(string title, int minute = 0) =>
            new(title, new DateTime(2026, 12, 31, 14, minute, 0, DateTimeKind.Local), [1, 2]);

        private static string[] Titles(SearchHistory history) => [.. history.Entries.Select(entry => entry.Title)];

        private void WriteFile(string content)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, content);
        }

        [TestMethod]
        public void Add_KeepsTenNewestFirst()
        {
            var history = new SearchHistory(FilePath);
            for (int i = 1; i <= 11; i++)
            {
                Assert.IsTrue(history.Add(Entry($"T{i}")));
            }

            Assert.AreSequenceEqual(["T11", "T10", "T9", "T8", "T7", "T6", "T5", "T4", "T3", "T2"], Titles(history));
        }

        [TestMethod]
        public void Add_MovesKnownTitleToTop()
        {
            var history = new SearchHistory(FilePath);
            history.Add(Entry("Caffeine"));
            history.Add(Entry("Aspirin"));
            history.Add(Entry("caffeine", minute: 5));

            Assert.AreSequenceEqual(["caffeine", "Aspirin"], Titles(history));
            Assert.AreEqual(5, history.Entries[0].ShownAt.Minute);
        }

        [TestMethod]
        public void Reload_RestoresEntries()
        {
            var history = new SearchHistory(FilePath);
            history.Add(Entry("Caffeine", minute: 1));
            history.Add(new SearchHistoryEntry("Γ-Hydroxybutyrate", new DateTime(2026, 12, 31, 14, 2, 0, DateTimeKind.Local), null));

            var reloaded = new SearchHistory(FilePath);

            Assert.AreSequenceEqual(["Γ-Hydroxybutyrate", "Caffeine"], Titles(reloaded));
            Assert.AreEqual(history.Entries[1].ShownAt, reloaded.Entries[1].ShownAt);
            Assert.IsNull(reloaded.Entries[0].Thumbnail);
            Assert.AreSequenceEqual(new byte[] { 1, 2 }, reloaded.Entries[1].Thumbnail!);
        }

        [TestMethod]
        [DataRow("")]
        [DataRow("{")]
        [DataRow("null")]
        [DataRow("[null]")]
        [DataRow("{\"a\":1}")]
        [DataRow("[{\"Title\":\" \"}]")]
        public void Load_IgnoresUnusableFile(string content)
        {
            WriteFile(content);

            var history = new SearchHistory(FilePath);

            Assert.IsEmpty(history.Entries);
            Assert.IsTrue(history.Add(Entry("Caffeine")));
            Assert.AreSequenceEqual(["Caffeine"], Titles(new SearchHistory(FilePath)));
        }

        [TestMethod]
        public void Load_CleansValidFile()
        {
            string[] titles = [.. Enumerable.Range(1, 12).Select(i => $"T{i}")];
            WriteFile(JsonSerializer.Serialize(titles.Append("t1").Select(title => Entry(title))));

            Assert.AreSequenceEqual(titles[..10], Titles(new SearchHistory(FilePath)));
        }

        [TestMethod]
        [DataRow("{\"Title\":\"X\",\"ShownAt\":\"hier\"}")]
        [DataRow("{\"Title\":\"X\",\"ShownAt\":5}")]
        [DataRow("{\"Title\":42,\"ShownAt\":\"2026-12-31T14:00:00\"}")]
        [DataRow("{\"Title\":\"X\"}")]
        [DataRow("7")]
        public void Load_SkipsOnlyDamagedEntry(string damaged)
        {
            WriteFile($"[{JsonSerializer.Serialize(Entry("Caffeine"))},{damaged},{JsonSerializer.Serialize(Entry("Aspirin"))}]");

            Assert.AreSequenceEqual(["Caffeine", "Aspirin"], Titles(new SearchHistory(FilePath)));
        }

        [TestMethod]
        [DataRow("\"***\"")]
        [DataRow("5")]
        public void Load_KeepsEntryWithDamagedThumbnail(string thumbnail)
        {
            WriteFile($"[{{\"Title\":\"Caffeine\",\"ShownAt\":\"2026-12-31T14:00:00\",\"Thumbnail\":{thumbnail}}}]");

            var entry = new SearchHistory(FilePath).Entries.Single();

            Assert.AreEqual("Caffeine", entry.Title);
            Assert.IsNull(entry.Thumbnail);
        }

        [TestMethod]
        public void Load_AcceptsFileSavedByTextEditor()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(new[] { Entry("Caffeine") }), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            Assert.AreSequenceEqual(["Caffeine"], Titles(new SearchHistory(FilePath)));
        }

        [TestMethod]
        public void Add_ReportsSaveFailure()
        {
            Directory.CreateDirectory(FilePath);
            var history = new SearchHistory(FilePath);

            Assert.IsFalse(history.Add(Entry("Caffeine")));
            Assert.AreSequenceEqual(["Caffeine"], Titles(history));
        }

        [TestMethod]
        [DataRow("2026-12-31T14:32", "2026-12-31T23:00", "Aujourd’hui, 14:32")]
        [DataRow("2026-12-31T14:32", "2027-01-01T00:05", "Hier, 14:32")]
        [DataRow("2026-12-12T09:10", "2026-12-31T08:00", "12 décembre, 09:10")]
        [DataRow("2026-12-12T09:10", "2027-01-05T08:00", "12 décembre 2026, 09:10")]
        [DataRow("2026-12-12T09:10", "2026-12-11T08:00", "12 décembre, 09:10")] // horloge reculée
        public void DescribeDate_UsesFrenchWording(string shownAt, string now, string expected) =>
            Assert.AreEqual(expected,
                new SearchHistoryEntry("Caffeine", DateTime.Parse(shownAt), null).DescribeDate(DateTime.Parse(now)));
    }
}
