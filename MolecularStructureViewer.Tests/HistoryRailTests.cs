using System.Reflection;
using MolecularStructureViewer.Controls;
using MolecularStructureViewer.Forms;
using MolecularStructureViewer.Services;

namespace MolecularStructureViewer.Tests
{
    /// <summary>
    /// Vérifie la fenêtre principale : disposition, fermeture et déplacement des panneaux, historique, et choix du panneau
    /// où rouvrir une molécule. Chaque test utilise un historique temporaire et un faux Wikipédia.
    /// </summary>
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
        public void Crosses_ShowFromThreePanels() => Run([], window =>
        {
            var a = window.A;
            var b = window.B;
            Assert.IsFalse(Cross(a).Visible || Cross(b).Visible);

            var c = window.AddPanel();
            Assert.IsTrue(Cross(a).Visible && Cross(b).Visible && Cross(c).Visible);
            Assert.AreEqual("Fermer le panneau Molécule A", Cross(a).AccessibleName);

            Close(a);
            Assert.AreEqual("BC", window.Order);
            Assert.IsFalse(Cross(b).Visible || Cross(c).Visible);
            return Task.CompletedTask;
        });

        [STATestMethod]
        public void ClosedFirstPanels_LeaveWorkingWindow() => Run(["Caffeine"], async window =>
        {
            var c = window.AddPanel("C");
            var d = window.AddPanel("D");
            Close(window.A);
            Close(window.B);

            Assert.AreEqual("CD", window.Order);
            Assert.AreEqual(c.Top, d.Top);
            Assert.AreEqual("Ouvrir dans : Molécule C", window.Target);

            await Search(d, "Aspirin");
            await Search(c, "Diazepam");
            Assert.AreSequenceEqual(["Molécule D · Droite", "Molécule C · Gauche"], window.Form.searchLog.Select(entry => entry.Panel));

            window.AddPanel("E");
            Assert.AreEqual("CDE", window.Order);
        });

        [STATestMethod]
        public void MovedPanel_ShiftsOthers() => Run([], window =>
        {
            window.AddPanel("C");
            var d = window.AddPanel("D");

            window.Form.MovePanel(d, 1);
            Assert.AreEqual("ADBC", window.Order);

            window.Form.MovePanel(window.A, 3);
            Assert.AreEqual("DBCA", window.Order);
            // La touche Tab suit l’ordre affiché.
            Assert.AreEqual("DBCA", string.Concat(d.Parent!.Controls.Cast<Control>()
                .OrderBy(panel => panel.TabIndex).Select(panel => panel.AccessibleName![^1])));
            return Task.CompletedTask;
        });

        [STATestMethod]
        public void MovedEmptyPanel_BecomesFirstTarget() => Run(["Caffeine"], window =>
        {
            window.Form.MovePanel(window.B, 0);

            Assert.AreEqual("Ouvrir dans : Molécule B", window.Target);
            return Task.CompletedTask;
        });

        [STATestMethod]
        public void MovedWhileSearching_KeepsItsSearch() => Run([], async window =>
        {
            window.B.Search("Caffeine");
            window.Form.MovePanel(window.B, 0);
            Assert.IsTrue(window.B.IsSearching);
            await Ui.WaitUntil(() => !window.B.IsSearching);

            Assert.AreEqual("BA", window.Order);
            Assert.AreEqual("Caffeine", window.B.Title);
            Assert.AreEqual("Caffeine", window.B.Controls.Find("searchTextBox", searchAllChildren: true).Single().Text);
            Assert.IsTrue(window.A.IsEmpty);
        });

        [STATestMethod]
        public void AltArrows_MoveFocusedPanel() => Run(["Caffeine"], window =>
        {
            window.B.FocusSearch();
            window.Press(Keys.Alt | Keys.Right);
            Assert.AreEqual("AB", window.Order);

            window.Press(Keys.Alt | Keys.Left);
            Assert.AreEqual("BA", window.Order);
            Assert.IsTrue(window.B.Controls.Find("searchTextBox", searchAllChildren: true).Single().Focused);

            window.Press(Keys.Alt | Keys.Left);
            Assert.AreEqual("BA", window.Order);

            window.List.Focus();
            window.Press(Keys.Alt | Keys.Right);
            Assert.AreEqual("BA", window.Order);
            return Task.CompletedTask;
        });

        [STATestMethod]
        [DataRow('D', 'B', 0.25, 1)]
        [DataRow('D', 'A', 0.75, 1)]
        [DataRow('A', 'D', 0.75, 3)]
        [DataRow('D', 'D', 0.25, null)]
        [DataRow('D', 'C', 0.75, null)]
        public void Drop_FollowsNearestSide(char dragged, char hovered, double side, int? index) => Run([], window =>
        {
            window.AddPanel("C");
            window.AddPanel("D");
            var panel = window.Panel(hovered);

            var drop = window.Form.FindDrop(window.Panel(dragged),
                new Point(panel.Left + (int)(side * panel.Width), panel.Top + panel.Height / 2));

            Assert.AreEqual(index, drop?.Index);
            if (drop is { Line: var line })
            {
                Assert.AreEqual(side < 0.5 ? panel.Left : panel.Right, line.Left + line.Width / 2, 3);
                Assert.AreEqual((panel.Top, panel.Height), (line.Top, line.Height));
            }
            Assert.IsNull(window.Form.FindDrop(window.Panel(dragged), new Point(2, 2)));
            return Task.CompletedTask;
        });

        [STATestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void Drag_MovesOnlyPanels(bool isPanel) => Run([], window =>
        {
            window.AddPanel("C");
            var dragged = window.AddPanel("D");
            var line = window.Form.Controls.Find("dropLine", searchAllChildren: true).Single();
            typeof(MainForm).GetField("draggedViewer", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(window.Form, isPanel ? dragged : null);
            var point = window.B.PointToScreen(new Point(20, window.B.Height / 2));
            // Un fichier glissé depuis l’Explorateur doit être refusé.
            var drag = new DragEventArgs(new DataObject(DataFormats.FileDrop, new[] { "caffeine.svg" }), 0,
                point.X, point.Y, DragDropEffects.All, DragDropEffects.None);

            window.Raise("OnDragOver", drag);
            Assert.AreEqual(isPanel ? DragDropEffects.Move : DragDropEffects.None, drag.Effect);
            Assert.AreEqual(isPanel, line.Visible);

            window.Raise("OnDragDrop", drag);
            Assert.AreEqual(isPanel ? "ADBC" : "ABCD", window.Order);

            window.Raise("OnDragLeave", EventArgs.Empty);
            Assert.IsFalse(line.Visible);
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
        [DataRow(true)]
        [DataRow(false)]
        public void ClosedWhileSearching_AddsNothing(bool isAdded) => Run(["Caffeine"], async window =>
        {
            window.Wikipedia.HeldTitle = "Slow";
            var panel = isAdded ? window.AddPanel() : window.A;
            if (!isAdded)
            {
                window.AddPanel();
            }
            panel.Search("Slow");

            Close(panel);
            await Task.Delay(100);

            Assert.AreSequenceEqual(["Caffeine"], window.HistoryTitles);
            Assert.AreEqual("Recherche annulée · panneau fermé.", window.Form.searchLog.Single().Status);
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

        private static Button Cross(MoleculeViewer viewer) =>
            (Button)viewer.Controls.Find("closeButton", searchAllChildren: true).Single();

        private static void Close(MoleculeViewer viewer) => Cross(viewer).PerformClick();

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

            // Lettres des panneaux telles qu’on les voit, ligne par ligne.
            internal string Order => string.Concat(Find<TableLayoutPanel>("comparisonLayout").Controls.Cast<Control>()
                .OrderBy(panel => panel.Top).ThenBy(panel => panel.Left).Select(panel => panel.AccessibleName![^1]));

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

            internal MoleculeViewer Panel(char letter) => A.Parent!.Controls.OfType<MoleculeViewer>()
                .Single(panel => panel.AccessibleName![^1] == letter);

            internal void Raise(string method, EventArgs e) => typeof(Control)
                .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(Find<Panel>("comparisonViewport"), [e]);

            // Appel direct : aucune touche n’est envoyée à la fenêtre active de l’utilisateur.
            internal void Press(Keys keys) => typeof(MainForm)
                .GetMethod("ProcessCmdKey", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(Form, [new Message(), keys]);

            internal MoleculeViewer AddPanel(string label = "C")
            {
                Find<Button>("addMoleculeButton").PerformClick();
                return Find<MoleculeViewer>($"moleculeViewer{label}");
            }

            private T Find<T>(string name) where T : Control => (T)Form.Controls.Find(name, searchAllChildren: true).Single();
        }
    }
}
