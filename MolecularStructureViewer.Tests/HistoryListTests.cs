using System.Runtime.InteropServices;
using MolecularStructureViewer.Controls;
using MolecularStructureViewer.Services;

namespace MolecularStructureViewer.Tests
{
    /// <summary>
    /// Vérifie la liste de l’historique : ouverture d’une ligne à la souris et au clavier, miniatures, taille du texte et
    /// lecture par un lecteur d’écran. Les clics et les touches sont des messages Windows envoyés directement à la liste.
    /// </summary>
    [TestClass]
    public class HistoryListTests
    {
        private const int KeyDown = 0x100;
        private const int MouseDown = 0x201;
        private const int MouseUp = 0x202;
        private const int MouseDoubleClick = 0x203;

        [STATestMethod]
        public void Click_OpensLine() => Run((list, opened) =>
        {
            Click(list, line: 1);

            Assert.AreSequenceEqual(["Aspirin"], opened);
        });

        [STATestMethod]
        public void DoubleClick_OpensOnce() => Run((list, opened) =>
        {
            Click(list, line: 1);
            Send(list, MouseDoubleClick, Middle(list, 1));
            Send(list, MouseUp, Middle(list, 1));

            Assert.AreSequenceEqual(["Aspirin"], opened);
        });

        [STATestMethod]
        public void ClickBelowLastLine_OpensNothing() => Run((list, opened) =>
        {
            Click(list, line: 4);

            Assert.IsEmpty(opened);
        });

        [STATestMethod]
        public void OnlyEnter_OpensFromKeyboard() => Run((list, opened) =>
        {
            list.Focus();
            Assert.AreEqual(0, list.SelectedIndex);
            Send(list, KeyDown, 0, (int)Keys.Down);
            Assert.AreEqual(1, list.SelectedIndex);
            Assert.IsEmpty(opened);

            Send(list, KeyDown, 0, (int)Keys.Enter);

            Assert.AreSequenceEqual(["Aspirin"], opened);
        });

        [STATestMethod]
        public void NothingOpens_WhenEveryPanelIsBusy() => Run((list, opened) =>
        {
            list.CanOpen = false;

            Click(list, line: 1);
            Send(list, KeyDown, 0, (int)Keys.Enter);

            Assert.IsEmpty(opened);
        });

        [STATestMethod]
        public void Update_KeepsChosenLine() => Run((list, opened) =>
        {
            list.Focus();
            Send(list, KeyDown, 0, (int)Keys.Down);

            list.Display([new SearchHistoryEntry("Dopamine", DateTime.Now, null), .. list.Items.Cast<SearchHistoryEntry>()]);
            Send(list, KeyDown, 0, (int)Keys.Enter);

            Assert.AreSequenceEqual(["Aspirin"], opened);
        });

        [STATestMethod]
        public void Line_IsReadableByScreenReader() => Run((list, _) =>
            Assert.AreEqual("Caffeine, Aujourd’hui, 14:32", list.AccessibilityObject.GetChild(0)!.Name));

        [STATestMethod]
        public void UnreadableThumbnail_KeepsLine() => Run((list, opened) =>
        {
            list.Display([new SearchHistoryEntry("Caffeine", DateTime.Now, [1, 2])]);
            Draw(list);

            Click(list, line: 0);

            Assert.AreSequenceEqual(["Caffeine"], opened);
        });

        [STATestMethod]
        public void Line_IsDrawnAlikeWithLargerFont() => Run((list, _) =>
        {
            var normal = Draw(list);
            list.Font = new Font("Segoe UI", 18F);

            Assert.AreSequenceEqual(normal, Draw(list));
        });

        private static int[] Draw(HistoryList list)
        {
            using var drawing = new Bitmap(list.Width, list.Height);
            list.DrawToBitmap(drawing, new Rectangle(Point.Empty, list.Size));
            return [.. from y in Enumerable.Range(0, 180) from x in Enumerable.Range(0, 200) select drawing.GetPixel(x, y).ToArgb()];
        }

        internal static void Click(HistoryList list, int line)
        {
            Send(list, MouseDown, Middle(list, line));
            Send(list, MouseUp, Middle(list, line));
        }

        private static int Middle(HistoryList list, int line) => ((line * list.ItemHeight + list.ItemHeight / 2) << 16) | 100;

        // Les messages ne vont qu’à ce contrôle, jamais à la fenêtre active de l’utilisateur.
        internal static void Send(Control control, int message, int position, int key = 0) =>
            SendMessage(control.Handle, message, key, position);

        [DllImport("user32.dll")]
        private static extern nint SendMessage(nint window, int message, nint first, nint second);

        private static void Run(Action<HistoryList, List<string>> body)
        {
            DateTime shownAt = DateTime.Today.AddHours(14).AddMinutes(32);
            using var form = new Form { ClientSize = new Size(232, 420) };
            var list = new HistoryList { Dock = DockStyle.Fill };
            form.Controls.Add(list);
            var opened = new List<string>();
            list.EntryChosen += entry => opened.Add(entry.Title);
            list.Display([.. new[] { "Caffeine", "Aspirin", "Diazepam" }.Select(title => new SearchHistoryEntry(title, shownAt, null))]);
            Ui.Run(form, () =>
            {
                body(list, opened);
                return Task.CompletedTask;
            });
        }
    }
}
