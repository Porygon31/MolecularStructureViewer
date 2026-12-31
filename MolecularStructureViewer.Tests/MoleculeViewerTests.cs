using MolecularStructureViewer.Controls;
using MolecularStructureViewer.Services;

namespace MolecularStructureViewer.Tests
{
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
