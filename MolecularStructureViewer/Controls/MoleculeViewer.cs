using System.ComponentModel;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using MolecularStructureViewer.Services;

namespace MolecularStructureViewer.Controls
{
    public partial class MoleculeViewer : UserControl
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal PubChemService? SearchService { get; set; }

        public MoleculeViewer()
        {
            InitializeComponent();
        }

        [Category("Appearance")]
        [Description("Titre affiché en haut du panneau.")]
        [DefaultValue("Molécule")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public string Title
        {
            get => titleLabel.Text;
            set => titleLabel.Text = value;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && structurePictureBox?.Image is not null)
            {
                ReplaceStructureImage(null);
            }

            base.Dispose(disposing);
        }

        private void SearchTextBox_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                // Entrée déclenche le bouton de ce panneau et évite le signal sonore de la saisie.
                e.SuppressKeyPress = true;
                searchButton.PerformClick();
            }
        }

        private async void SearchButton_Click(object? sender, EventArgs e)
        {
            if (!searchButton.Enabled || SearchService is not { } service)
            {
                return;
            }

            string name = searchTextBox.Text.Trim();
            if (name.Length == 0)
            {
                statusLabel.Text = "Saisissez le nom d’une molécule.";
                searchTextBox.Focus();
                return;
            }

            searchButton.Enabled = false;
            try
            {
                statusLabel.Text = "Recherche en cours…";
                var molecule = await service.SearchMoleculeAsync(name, CancellationToken.None);
                if (IsDisposed || Disposing)
                {
                    return;
                }

                if (molecule is null)
                {
                    statusLabel.Text = "Molécule introuvable. Essayez le nom anglais.";
                    return;
                }

                using var stream = new MemoryStream(molecule.StructureImage, writable: false);
                using var decodedImage = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: true);
                // La copie affichée doit rester utilisable après la fermeture du flux de décodage.
                ReplaceStructureImage(new Bitmap(decodedImage));
                statusLabel.Text = molecule.IsAmbiguous
                    ? $"Nom ambigu : CID {molecule.CID} affiché."
                    : $"CID PubChem {molecule.CID} affiché.";
            }
            catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException
                or JsonException or ArgumentException or ExternalException or OutOfMemoryException)
            {
                if (!IsDisposed && !Disposing)
                {
                    statusLabel.Text = "La recherche a échoué.";
                }
            }
            finally
            {
                if (!IsDisposed && !Disposing)
                {
                    searchButton.Enabled = true;
                }
            }
        }

        private void ReplaceStructureImage(Image? replacement)
        {
            Image? previous = structurePictureBox.Image;
            structurePictureBox.Image = replacement;
            previous?.Dispose();
        }
    }
}
