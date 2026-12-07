using System.ComponentModel;
using System.Drawing.Imaging;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using MolecularStructureViewer.Services;

namespace MolecularStructureViewer.Controls
{
    public partial class MoleculeViewer : UserControl
    {
        private CancellationTokenSource? activeSearch;
        private string? lastSearchName;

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
            if (disposing)
            {
                // Retire la recherche avant de l’annuler pour ignorer toute réponse tardive.
                var search = activeSearch;
                activeSearch = null;
                search?.Cancel();

                if (structurePictureBox?.Image is not null)
                {
                    ReplaceStructureImage(null);
                }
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
            if (activeSearch is not null || SearchService is not { } service)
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

            using var search = new CancellationTokenSource();
            activeSearch = search;
            try
            {
                searchButton.Enabled = false;
                if (lastSearchName is { } previousName)
                {
                    previousSearchLabel.Text = $"Recherche précédente : {previousName}";
                }

                lastSearchName = name;
                SetSearchStatus("Recherche en cours…", name);
                var molecule = await service.SearchMoleculeAsync(name, search.Token);
                if (activeSearch != search)
                {
                    return;
                }

                if (molecule is null)
                {
                    SetSearchStatus("Molécule introuvable. Essayez le nom anglais.", name);
                    return;
                }

                Bitmap? image = DecodePng(molecule.StructureImage);
                if (image is null)
                {
                    SetSearchStatus("L’image PNG reçue est invalide.", name);
                    return;
                }

                ReplaceStructureImage(image);
                displayedStructureLabel.Text = $"Structure affichée : CID {molecule.CID} · {molecule.Name}";
                statusLabel.Text = molecule.IsAmbiguous
                    ? $"Nom ambigu ({molecule.MatchCount} résultats)."
                    : "Structure chargée.";
            }
            catch (Exception exception) when (GetSearchErrorMessage(exception) is { } message)
            {
                if (activeSearch == search)
                {
                    SetSearchStatus(message, name);
                }
            }
            finally
            {
                if (activeSearch == search)
                {
                    activeSearch = null;
                    searchButton.Enabled = true;
                }
            }
        }

        private void SetSearchStatus(string message, string name)
        {
            statusLabel.Text = $"{message} · « {name} »";
        }

        private static string? GetSearchErrorMessage(Exception exception) => exception switch
        {
            OperationCanceledException { InnerException: TimeoutException }
                or HttpRequestException { StatusCode: HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout }
                => "Délai d’attente dépassé.",
            OperationCanceledException => "Recherche annulée.",
            HttpRequestException { StatusCode: null } => "Connexion à PubChem impossible.",
            HttpRequestException { StatusCode: HttpStatusCode.NotFound } => "Structure introuvable sur PubChem.",
            HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests } => "Trop de requêtes. Réessayez plus tard.",
            HttpRequestException { StatusCode: HttpStatusCode.ServiceUnavailable } => "PubChem est indisponible ou surchargé.",
            HttpRequestException { StatusCode: >= HttpStatusCode.InternalServerError } => "Erreur du serveur PubChem.",
            HttpRequestException => "La requête PubChem a échoué.",
            JsonException or ArgumentException => "Réponse PubChem illisible.",
            _ => null
        };

        private static Bitmap? DecodePng(byte[] bytes)
        {
            try
            {
                using var stream = new MemoryStream(bytes, writable: false);
                using var decodedImage = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: true);
                // La copie affichée reste utilisable après la fermeture du flux de décodage.
                return decodedImage.RawFormat.Guid == ImageFormat.Png.Guid ? new Bitmap(decodedImage) : null;
            }
            catch (Exception exception) when (exception is ArgumentException or ExternalException or OutOfMemoryException)
            {
                return null;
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
