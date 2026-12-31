using MolecularStructureViewer.Controls;
using MolecularStructureViewer.Forms;
using MolecularStructureViewer.Services;

namespace MolecularStructureViewer.Tests
{
    [TestClass]
    public class HistoryRailTests
    {
        private readonly string folder = Directory.CreateTempSubdirectory("msv-").FullName;

        private string FilePath => Path.Combine(folder, "history.json");

        [TestCleanup]
        public void DeleteFolder() => Directory.Delete(folder, recursive: true);

        [STATestMethod]
        public void EmptyHistory_ShowsOnlyMessage() => Run([], window =>
        {
            Assert.AreEqual("Aucune molécule pour l’instant", window.Target);
            Assert.IsFalse(window.List.Visible);
            return Task.CompletedTask;
        });

        [STATestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void Cursor_StartsInFirstPanel(bool hasHistory) => Run(hasHistory ? ["Caffeine"] : [], window =>
        {
            Assert.IsTrue(window.A.ContainsFocus);
            return Task.CompletedTask;
        });

        [STATestMethod]
        public void ThreePanels_FitSideBySideInDefaultWindow() => Run([], window =>
        {
            var added = window.AddPanel();

            MoleculeViewer[] panels = [window.A, window.B, added];
            Assert.HasCount(1, panels.Select(panel => panel.Top).Distinct());
            Assert.IsTrue(panels.All(panel => panel.Width >= panel.LogicalToDeviceUnits(300)), string.Join(", ", panels.Select(panel => panel.Width)));
            return Task.CompletedTask;
        });

        [STATestMethod]
        public void FourPanels_MakeSquareWithoutScrolling() => Run([], window =>
        {
            var c = window.AddPanel("C");
            var d = window.AddPanel("D");

            Assert.AreEqual(window.A.Left, c.Left);
            Assert.AreEqual(window.B.Left, d.Left);
            Assert.AreEqual(c.Top, d.Top);
            Assert.IsGreaterThan(window.A.Bottom, c.Top);
            Assert.IsFalse(((ScrollableControl)c.Parent!.Parent!).VerticalScroll.Visible);
            return Task.CompletedTask;
        });

        [STATestMethod]
        public void SuccessfulSearch_EntersHistory() => Run([], async window =>
        {
            await Search(window.A, "Caffeine");

            var entry = window.History.Entries.Single();
            Assert.AreEqual("Caffeine", entry.Title);
            Assert.IsNotNull(entry.Thumbnail);
            Assert.AreSame(entry, window.List.Items[0]);
            Assert.IsTrue(window.List.Visible);
        });

        [STATestMethod]
        public void TwoClicks_FillBothPanels() => Run(["Aspirin", "Caffeine"], async window =>
        {
            Assert.AreEqual("Ouvrir dans : Molécule A", window.Target);
            await window.Replay("Aspirin", window.A);
            Assert.AreEqual("Ouvrir dans : Molécule B", window.Target);
            await window.Replay("Caffeine", window.B);

            Assert.AreEqual("Aspirin", window.A.Title);
            Assert.AreEqual("Caffeine", window.B.Title);
            Assert.AreSequenceEqual(["Caffeine", "Aspirin"], window.HistoryTitles);
        });

        [STATestMethod]
        public void FullPanels_ReplaceLastUsed() => Run([], async window =>
        {
            await Search(window.A, "Caffeine");
            await Search(window.B, "Aspirin");
            window.B.FocusSearch();
            window.AssertReplaces("Aspirin", window.B);

            window.A.FocusSearch();
            window.AssertReplaces("Caffeine", window.A);
        });

        [STATestMethod]
        public void Replay_MovesCursorToItsPanel() => Run(["Aspirin", "Caffeine"], async window =>
        {
            await window.Replay("Aspirin", window.A);
            await window.Replay("Caffeine", window.B);
            Assert.IsTrue(window.B.ContainsFocus);

            // Sans ce déplacement, revenir dans A ne serait pas détecté et B serait remplacé.
            window.A.FocusSearch();
            window.AssertReplaces("Aspirin", window.A);
        });

        [STATestMethod]
        public void Suggestion_MovesCursorToItsPanel() => Run([], async window =>
        {
            await Search(window.A, "Caffeine");
            await Search(window.B, "Aspirin");
            window.B.FocusSearch();

            // Une suggestion choisie pour A passe par Search, pendant que le curseur est dans B.
            await Search(window.A, "Diazepam");
            window.B.FocusSearch();

            window.AssertReplaces("Aspirin", window.B);
        });

        [STATestMethod]
        public void BusyLastPanel_FallsBackToFreePanel() => Run([], async window =>
        {
            await Search(window.A, "Caffeine");
            await Search(window.B, "Aspirin");
            window.Wikipedia.HeldTitle = "Slow";
            window.B.Search("Slow");

            window.AssertReplaces("Caffeine", window.A);
        });

        [STATestMethod]
        public void AllPanelsBusy_OpensNothing() => Run(["Caffeine"], window =>
        {
            window.Wikipedia.HeldTitle = "Slow";
            window.A.Search("Slow");
            window.B.Search("Slow");

            Assert.AreEqual("Recherches en cours…", window.Target);
            Assert.IsFalse(window.List.CanOpen);
            return Task.CompletedTask;
        });

        [STATestMethod]
        public void ClosedLastPanel_IsNeverTargeted() => Run([], async window =>
        {
            await Search(window.A, "Caffeine");
            await Search(window.B, "Aspirin");
            var added = window.AddPanel();
            await Search(added, "Diazepam");
            window.AssertReplaces("Diazepam", added);

            Close(added);

            window.AssertReplaces("Caffeine", window.A);
        });

        [STATestMethod]
        public void ClosedWhileSearching_AddsNothing() => Run(["Caffeine"], async window =>
        {
            window.Wikipedia.HeldTitle = "Slow";
            var added = window.AddPanel();
            added.Search("Slow");

            Close(added);
            await Task.Delay(100);

            Assert.AreSequenceEqual(["Caffeine"], window.HistoryTitles);
        });

        [STATestMethod]
        public void OfflineReplay_ChangesNothing() => Run([], async window =>
        {
            await Search(window.A, "Caffeine");
            await Search(window.B, "Aspirin");
            window.B.FocusSearch();
            window.A.FocusSearch();
            window.Wikipedia.Offline = true;

            await window.Replay("Aspirin", window.A);

            // Si l’échec entrait dans l’historique, Caffeine, encore affichée dans A, remonterait en tête.
            Assert.AreEqual("Caffeine", window.A.Title);
            Assert.AreSequenceEqual(["Aspirin", "Caffeine"], window.HistoryTitles);
        });

        [STATestMethod]
        public void SaveFailure_IsShownInStatusBar()
        {
            Directory.CreateDirectory(FilePath);
            Run([], async window =>
            {
                await Search(window.A, "Caffeine");

                Assert.AreEqual("Caffeine", window.A.Title);
                Assert.AreEqual("L’historique n’a pas pu être enregistré.", window.Status);
            });
        }

        private static async Task Search(MoleculeViewer viewer, string name)
        {
            viewer.Search(name);
            await Ui.WaitUntil(() => !viewer.IsSearching);
        }

        private static void Close(MoleculeViewer viewer) =>
            ((Button)viewer.Controls.Find("closeButton", searchAllChildren: true).Single()).PerformClick();

        // Les titres sont donnés dans l’ordre de la liste, le plus récent en premier.
        private void Run(string[] titles, Func<Window, Task> body)
        {
            var history = new SearchHistory(FilePath);
            foreach (string title in titles.Reverse())
            {
                history.Add(new SearchHistoryEntry(title, DateTime.Now, null));
            }

            var wikipedia = new FakeWikipedia();
            using var service = new WikipediaService(wikipedia);
            using var form = new MainForm(service, history);
            Ui.Run(form, () => body(new Window(form, wikipedia, history)));
        }

        private sealed record Window(MainForm Form, FakeWikipedia Wikipedia, SearchHistory History)
        {
            internal MoleculeViewer A => Find<MoleculeViewer>("leftMoleculeViewer");
            internal MoleculeViewer B => Find<MoleculeViewer>("rightMoleculeViewer");
            internal HistoryList List => Find<HistoryList>("historyList");
            internal string Target => Find<Label>("historyTargetLabel").Text;
            internal string Status => Find<Label>("applicationStatusLabel").Text;
            internal string[] HistoryTitles => [.. History.Entries.Select(entry => entry.Title)];

            // La ligne jaune et le repère doivent toujours désigner le même panneau.
            internal void AssertReplaces(string title, MoleculeViewer panel)
            {
                Assert.AreEqual($"Remplacer : {title}", Target);
                Assert.AreSame(panel, panel.Parent!.Controls.OfType<MoleculeViewer>().Single(viewer => viewer.IsHistoryTarget));
            }

            internal async Task Replay(string title, MoleculeViewer expectedPanel)
            {
                HistoryListTests.Click(List, Array.IndexOf(HistoryTitles, title));
                Assert.IsTrue(expectedPanel.IsSearching);
                await Ui.WaitUntil(() => !expectedPanel.IsSearching);
            }

            internal MoleculeViewer AddPanel(string label = "C")
            {
                Find<Button>("addMoleculeButton").PerformClick();
                return Find<MoleculeViewer>($"moleculeViewer{label}");
            }

            private T Find<T>(string name) where T : Control => (T)Form.Controls.Find(name, searchAllChildren: true).Single();
        }
    }
}
