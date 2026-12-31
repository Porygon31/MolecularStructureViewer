using MolecularStructureViewer.Controls;
using MolecularStructureViewer.Forms;
using MolecularStructureViewer.Services;

namespace MolecularStructureViewer.Tests
{
    [TestClass]
    public class HistoryMenuTests
    {
        private readonly string folder = Directory.CreateTempSubdirectory("msv-").FullName;

        private string FilePath => Path.Combine(folder, "history.json");

        [TestCleanup]
        public void DeleteFolder() => Directory.Delete(folder, recursive: true);

        [STATestMethod]
        public void EmptyHistory_ShowsOneDisabledLine() => Run([], window =>
        {
            var line = window.FillMenu().Single();

            Assert.AreEqual("Aucune molécule pour l’instant", line.Text);
            Assert.IsFalse(line.Enabled);
            return Task.CompletedTask;
        });

        [STATestMethod]
        public void OpeningButton_ShowsEveryLineUncut() => Run([.. Enumerable.Range(1, 10).Select(i => $"T{i}")], window =>
        {
            window.HistoryButton.ShowDropDown();
            var menu = window.HistoryButton.DropDown;
            var lines = window.HistoryButton.DropDownItems.OfType<HistoryMenuItem>().ToArray();
            using var drawing = new Bitmap(menu.Width, menu.Height);
            menu.DrawToBitmap(drawing, new Rectangle(Point.Empty, menu.Size));
            window.HistoryButton.HideDropDown();

            Assert.HasCount(10, lines);
            Assert.IsTrue(lines.All(line => line.Bounds.Right <= menu.Width && line.Bounds.Width > 0));
            return Task.CompletedTask;
        });

        [STATestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void Button_OpensWithoutMouseAtStartup(bool hasHistory) => Run(hasHistory ? ["Caffeine"] : [], window =>
        {
            // L’action par défaut est celle du clavier et des lecteurs d’écran.
            window.HistoryButton.AccessibilityObject.DoDefaultAction();
            bool opened = window.HistoryButton.DropDown.Visible;
            window.HistoryButton.HideDropDown();

            Assert.IsTrue(opened);
            Assert.IsTrue(window.HistoryButton.Owner!.TabStop);
            Assert.IsTrue(window.A.ContainsFocus);
            return Task.CompletedTask;
        });

        [STATestMethod]
        public void Line_IsDrawnAlikeWithLargerMenuFont() => Run(["Caffeine"], window =>
        {
            var normal = Draw(9F);
            var large = Draw(18F);

            Assert.AreSequenceEqual(normal, large);
            return Task.CompletedTask;

            int[] Draw(float fontSize)
            {
                using var font = new Font("Segoe UI", fontSize);
                using var menu = new ToolStripDropDownMenu { ShowImageMargin = false, AutoSize = false, Font = font };
                var line = new HistoryMenuItem(window.History.Entries[0], DateTime.Now);
                menu.Items.Add(line);
                menu.Size = new Size(324, 200);
                using var drawing = new Bitmap(menu.Width, menu.Height);
                menu.DrawToBitmap(drawing, new Rectangle(Point.Empty, menu.Size));
                // La zone des textes, sans les bords du menu.
                return [.. from y in Enumerable.Range(5, 50)
                           from x in Enumerable.Range(80, 120)
                           select drawing.GetPixel(line.Bounds.X + x, line.Bounds.Y + y).ToArgb()];
            }
        });

        [STATestMethod]
        public void LongTitle_DoesNotWidenMenu() => Run([new string('W', 80)], window =>
        {
            window.HistoryButton.ShowDropDown();
            int width = window.HistoryButton.DropDown.Width;
            window.HistoryButton.HideDropDown();

            Assert.AreEqual(window.HistoryButton.DropDown.MinimumSize.Width, width);
            return Task.CompletedTask;
        });

        [STATestMethod]
        public void SuccessfulSearch_EntersHistory() => Run([], async window =>
        {
            await Search(window.A, "Caffeine");

            var entry = window.History.Entries.Single();
            Assert.AreEqual("Caffeine", entry.Title);
            Assert.IsNotNull(entry.Thumbnail);
        });

        [STATestMethod]
        public void TwoClicks_FillBothPanels() => Run(["Aspirin", "Caffeine"], async window =>
        {
            Assert.AreEqual("Ouvrir dans : Molécule A", window.FillMenu()[0].Text);
            await window.Replay("Aspirin", window.A);
            Assert.AreEqual("Ouvrir dans : Molécule B", window.FillMenu()[0].Text);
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
            Assert.AreEqual("Remplacer : Aspirin (Molécule B)", window.FillMenu()[0].Text);

            window.A.FocusSearch();
            Assert.AreEqual("Remplacer : Caffeine (Molécule A)", window.FillMenu()[0].Text);
        });

        [STATestMethod]
        public void Replay_MovesCursorToItsPanel() => Run(["Aspirin", "Caffeine"], async window =>
        {
            window.FillMenu();
            await window.Replay("Aspirin", window.A);
            window.FillMenu();
            await window.Replay("Caffeine", window.B);
            Assert.IsTrue(window.B.ContainsFocus);

            // Sans ce déplacement, revenir dans A ne serait pas détecté et B serait remplacé.
            window.A.FocusSearch();
            Assert.AreEqual("Remplacer : Aspirin (Molécule A)", window.FillMenu()[0].Text);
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

            Assert.AreEqual("Remplacer : Aspirin (Molécule B)", window.FillMenu()[0].Text);
        });

        [STATestMethod]
        public void BusyLastPanel_FallsBackToFreePanel() => Run([], async window =>
        {
            await Search(window.A, "Caffeine");
            await Search(window.B, "Aspirin");
            window.Wikipedia.HeldTitle = "Slow";
            window.B.Search("Slow");

            Assert.AreEqual("Remplacer : Caffeine (Molécule A)", window.FillMenu()[0].Text);
        });

        [STATestMethod]
        public void AllPanelsBusy_DisablesLines() => Run(["Caffeine"], window =>
        {
            window.Wikipedia.HeldTitle = "Slow";
            window.A.Search("Slow");
            window.B.Search("Slow");

            var items = window.FillMenu();
            Assert.AreEqual("Recherches en cours…", items[0].Text);
            Assert.IsFalse(items.OfType<HistoryMenuItem>().Single().Enabled);
            return Task.CompletedTask;
        });

        [STATestMethod]
        public void ClosedLastPanel_IsNeverTargeted() => Run([], async window =>
        {
            await Search(window.A, "Caffeine");
            await Search(window.B, "Aspirin");
            var added = window.AddPanel();
            await Search(added, "Diazepam");
            Assert.AreEqual("Remplacer : Diazepam (Molécule C)", window.FillMenu()[0].Text);

            Close(added);

            string header = window.FillMenu()[0].Text!;
            Assert.StartsWith("Remplacer : ", header);
            Assert.DoesNotContain("Molécule C", header);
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

            window.FillMenu();
            await window.Replay("Aspirin", window.A);

            // Si l’échec entrait dans l’historique, Caffeine, encore affichée dans A, remonterait en tête.
            Assert.AreEqual("Caffeine", window.A.Title);
            Assert.AreSequenceEqual(["Aspirin", "Caffeine"], window.HistoryTitles);
        });

        [STATestMethod]
        public void UnreadableThumbnail_KeepsLine()
        {
            new SearchHistory(FilePath).Add(new SearchHistoryEntry("Caffeine", DateTime.Now, [1, 2]));
            Run([], window =>
            {
                var line = window.FillMenu().OfType<HistoryMenuItem>().Single();
                Assert.AreEqual("Caffeine", line.Text);
                Assert.IsTrue(line.Enabled);
                return Task.CompletedTask;
            });
        }

        [STATestMethod]
        public void LongTitle_IsShortenedInHeader() => Run([], async window =>
        {
            await Search(window.A, "Methylenedioxy&methamphetamine");
            await Search(window.B, "Aspirin");
            window.B.FocusSearch();
            window.A.FocusSearch();

            // Le menu affiche « && » comme un seul caractère.
            Assert.AreEqual("Remplacer : Methylenedioxy&&meth… (Molécule A)", window.FillMenu()[0].Text);
        });

        [STATestMethod]
        public void Line_IsReadableByScreenReader()
        {
            var shownAt = new DateTime(2026, 12, 31, 14, 32, 0);
            using var line = new HistoryMenuItem(new SearchHistoryEntry("Caffeine", shownAt, null), shownAt);

            Assert.AreEqual("Caffeine, Aujourd’hui, 14:32", line.AccessibleName);
        }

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

        // Les titres sont donnés dans l’ordre du menu, le plus récent en premier.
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
            private ToolStrip ToolStrip => (ToolStrip)Form.Controls["mainToolStrip"]!;

            internal MoleculeViewer A => Find("leftMoleculeViewer");
            internal MoleculeViewer B => Find("rightMoleculeViewer");
            internal ToolStripDropDownButton HistoryButton => (ToolStripDropDownButton)ToolStrip.Items["historyButton"]!;
            internal string? Status => ((StatusStrip)Form.Controls["statusStrip"]!).Items["applicationStatusLabel"]!.Text;
            internal string[] HistoryTitles => [.. History.Entries.Select(entry => entry.Title)];

            internal ToolStripItem[] FillMenu()
            {
                Form.FillHistoryMenu();
                return [.. HistoryButton.DropDownItems.Cast<ToolStripItem>()];
            }

            internal async Task Replay(string title, MoleculeViewer expectedPanel)
            {
                HistoryButton.DropDownItems.OfType<HistoryMenuItem>().Single(line => line.Text == title).PerformClick();
                Assert.IsTrue(expectedPanel.IsSearching);
                await Ui.WaitUntil(() => !expectedPanel.IsSearching);
            }

            internal MoleculeViewer AddPanel()
            {
                ToolStrip.Items["addMoleculeButton"]!.PerformClick();
                return Find("moleculeViewerC");
            }

            private MoleculeViewer Find(string name) =>
                (MoleculeViewer)Form.Controls.Find(name, searchAllChildren: true).Single();
        }
    }
}
