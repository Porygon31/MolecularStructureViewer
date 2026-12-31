using MolecularStructureViewer.Controls;
using MolecularStructureViewer.Services;

namespace MolecularStructureViewer.Tests
{
    /// <summary>
    /// Vérifie un panneau seul : recherche, erreurs, place des éléments, début d’un déplacement et miniature. Les recherches
    /// passent par un faux Wikipédia.
    /// </summary>
    [TestClass]
    public class MoleculeViewerTests
    {
        [TestMethod]
        public void Thumbnail_KeepsProportionsOnWhite()
        {
            using var image = new Bitmap(400, 100);
            using (var graphics = Graphics.FromImage(image))
            {
                graphics.Clear(Color.Red);
            }

            using var thumbnail = PngPreview.Decode(Thumbnail.TryCreate(image));

            Assert.AreEqual(new Size(192, 144), thumbnail.Size);
            Assert.AreEqual(Color.White.ToArgb(), thumbnail.GetPixel(0, 0).ToArgb());
            Assert.AreEqual(Color.Red.ToArgb(), thumbnail.GetPixel(96, 72).ToArgb());
        }

        [TestMethod]
        public void Thumbnail_ReturnsNullForUnusableImage()
        {
            var image = new Bitmap(10, 10);
            image.Dispose();

            Assert.IsNull(Thumbnail.TryCreate(image));
        }

        [STATestMethod]
        public void Viewer_ReportsItsState() => Run(async (viewer, wikipedia) =>
        {
            Assert.IsTrue(viewer.IsEmpty);
            wikipedia.HeldTitle = "Caffeine";

            viewer.Search("Caffeine");
            await Task.Yield();

            Assert.IsTrue(viewer.IsSearching);
            Assert.IsFalse(viewer.IsEmpty);
        });

        [STATestMethod]
        public void Viewer_ExposesThumbnailOnceDisplayed() => Run(async (viewer, _) =>
        {
            Assert.IsNull(viewer.StructureThumbnail);

            await Search(viewer, "Caffeine");

            Assert.AreEqual("Caffeine", viewer.Title);
            Assert.IsNotNull(viewer.StructureThumbnail);
            Assert.IsFalse(viewer.IsEmpty);
        });

        [STATestMethod]
        public void Viewer_StaysEmptyAfterFailure() => Run(async (viewer, wikipedia) =>
        {
            wikipedia.Offline = true;

            await Search(viewer, "Caffeine");

            Assert.IsTrue(viewer.IsEmpty);
        });

        [STATestMethod]
        public void Viewer_KeepsThumbnailAfterFailure() => Run(async (viewer, wikipedia) =>
        {
            await Search(viewer, "Caffeine");
            byte[]? thumbnail = viewer.StructureThumbnail;
            wikipedia.Offline = true;

            await Search(viewer, "Aspirin");

            Assert.AreEqual("Caffeine", viewer.Title);
            Assert.AreSame(thumbnail, viewer.StructureThumbnail);
        });

        [STATestMethod]
        public void EmptyPanel_OffersOnlyTheSearch() => Run((viewer, _) =>
        {
            var field = Find(viewer, "searchField");

            Assert.AreEqual(viewer.Width / 2, field.Left + field.Width / 2, 1);
            Assert.AreEqual(viewer.Height / 2, field.Bottom, viewer.Height / 8);
            Assert.IsGreaterThanOrEqualTo(field.Bottom, Find(viewer, "searchButton").Top);
            Assert.IsFalse(Find(viewer, "exportButton").Visible);
            Assert.IsFalse(Find(viewer, "sourceLink").Visible);
            Assert.IsFalse(Find(viewer, "structurePictureBox").Visible);
            Assert.AreEqual(Theme.Accent, Find(viewer, "searchButton").BackColor);
            return Task.CompletedTask;
        });

        [STATestMethod]
        public void FirstMolecule_MovesSearchBelowPlate() => Run(async (viewer, _) =>
        {
            await Search(viewer, "Caffeine");

            Assert.IsGreaterThanOrEqualTo(Find(viewer, "structurePictureBox").Bottom, Find(viewer, "searchField").Top);
            Assert.IsTrue(Find(viewer, "structurePictureBox").Visible);
            Assert.IsTrue(Find(viewer, "exportButton").Visible);
            Assert.IsTrue(Find(viewer, "sourceLink").Visible);
            // Le champ a changé de place sans perdre ni le curseur ni son texte.
            Assert.IsTrue(Find(viewer, "searchTextBox").Focused);
            Assert.AreEqual("Caffeine", Find(viewer, "searchTextBox").Text);
        });

        [STATestMethod]
        public void Marker_ShowsOnlyOnFilledTarget() => Run(async (viewer, _) =>
        {
            var marker = Find(viewer, "targetMarker");
            viewer.IsHistoryTarget = true;
            Assert.IsFalse(marker.Visible);

            await Search(viewer, "Caffeine");
            Assert.IsTrue(marker.Visible);
            Assert.AreEqual(Find(viewer, "structurePictureBox").Top, marker.Top);

            viewer.IsHistoryTarget = false;
            Assert.IsFalse(marker.Visible);
        });

        [STATestMethod]
        public void Failure_IsColoredUntilNextSuccess() => Run(async (viewer, wikipedia) =>
        {
            wikipedia.Offline = true;
            await Search(viewer, "Caffeine");
            Assert.AreEqual(Theme.Error, Find(viewer, "statusLabel").ForeColor);

            wikipedia.Offline = false;
            await Search(viewer, "Caffeine");
            Assert.AreEqual(Theme.SoftText, Find(viewer, "statusLabel").ForeColor);
            Assert.IsTrue(Find(viewer, "previousSearchLabel").Visible);

            // L’erreur prend toute la ligne.
            wikipedia.Offline = true;
            await Search(viewer, "Aspirin");
            Assert.IsFalse(Find(viewer, "previousSearchLabel").Visible);
        });

        [STATestMethod]
        [DataRow(300, 340, false)]
        [DataRow(540, 620, false)]
        [DataRow(300, 340, true)]
        [DataRow(540, 620, true)]
        public void Controls_NeverOverlap(int width, int height, bool canClose) => Run(async (viewer, wikipedia) =>
        {
            viewer.CanClose = canClose;
            viewer.FindForm()!.ClientSize = new Size(width, height);
            AssertSeparate(viewer);

            await Search(viewer, new string('W', 80));
            AssertSeparate(viewer);

            wikipedia.Offline = true;
            await Search(viewer, new string('M', 80));
            AssertSeparate(viewer);
        });

        [STATestMethod]
        public void Title_StartsDragOnlyAfterRealMove() => Run((viewer, _) =>
        {
            const int mouseMove = 0x200, mouseDown = 0x201, mouseUp = 0x202;
            const int start = 10 << 16 | 50, near = 10 << 16 | 51, far = 10 << 16 | 70;
            var title = Find(viewer, "titleLabel");
            int drags = 0;
            viewer.DragRequested += () => drags++;

            HistoryListTests.Send(title, mouseMove, far);
            HistoryListTests.Send(title, mouseDown, start);
            HistoryListTests.Send(title, mouseMove, near);
            HistoryListTests.Send(title, mouseUp, near);
            HistoryListTests.Send(title, mouseMove, far);
            Assert.AreEqual(0, drags);

            HistoryListTests.Send(title, mouseDown, start);
            HistoryListTests.Send(title, mouseMove, far);
            HistoryListTests.Send(title, mouseMove, start);
            Assert.AreEqual(1, drags);
            HistoryListTests.Send(title, mouseUp, start);
            return Task.CompletedTask;
        });

        private static void AssertSeparate(MoleculeViewer viewer)
        {
            Assert.IsGreaterThanOrEqualTo(viewer.LogicalToDeviceUnits(130), Find(viewer, "searchTextBox").Width);
            Control[] shown = [.. viewer.Controls.Cast<Control>().Where(control =>
                control.Visible && !control.Size.IsEmpty && control.Name != "targetMarker")];
            foreach (var control in shown)
            {
                // Le titre commence avant la plaque, pour que ses lettres s’alignent sur elle malgré la marge du texte.
                var area = control.Name == "titleLabel" ? Rectangle.Inflate(viewer.ClientRectangle, 6, 0) : viewer.ClientRectangle;
                Assert.IsTrue(area.Contains(control.Bounds), $"{control.Name} dépasse : {control.Bounds}");
                foreach (var other in shown.Where(other => other != control))
                {
                    Assert.IsFalse(control.Bounds.IntersectsWith(other.Bounds), $"{control.Name} couvre {other.Name}");
                }
            }
        }

        private static Control Find(MoleculeViewer viewer, string name) =>
            viewer.Controls.Find(name, searchAllChildren: true).Single();

        private static async Task Search(MoleculeViewer viewer, string name)
        {
            viewer.Search(name);
            Assert.IsTrue(viewer.IsSearching);
            await Ui.WaitUntil(() => !viewer.IsSearching);
        }

        private static void Run(Func<MoleculeViewer, FakeWikipedia, Task> body)
        {
            var wikipedia = new FakeWikipedia();
            using var service = new WikipediaService(wikipedia);
            using var form = new Form { ClientSize = new Size(540, 620) };
            var viewer = new MoleculeViewer { Dock = DockStyle.Fill, SearchService = service };
            form.Controls.Add(viewer);
            Ui.Run(form, () => body(viewer, wikipedia));
        }
    }
}
