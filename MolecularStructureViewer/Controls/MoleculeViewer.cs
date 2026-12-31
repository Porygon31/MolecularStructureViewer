using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Xml;
using MolecularStructureViewer.Forms;
using MolecularStructureViewer.Models;
using MolecularStructureViewer.Services;

namespace MolecularStructureViewer.Controls
{
    public partial class MoleculeViewer : UserControl
    {
        private CancellationTokenSource? activeSearch;
        private SearchSuggestionsForm? suggestionsForm;
        private string? lastSearchName;
        private readonly System.Windows.Forms.Timer resizeTimer = new() { Interval = 150 };
        private Molecule? displayedMolecule;
        private SvgPreview? preview;
        private Size renderedArea;
        private bool resizeInProgress;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal WikipediaService? SearchService { get; set; }

        internal event Action<string>? SearchStarted;
        internal event Action<string?>? SearchCompleted;

        public MoleculeViewer()
        {
            InitializeComponent();
            searchTextBox.TextChanged += (_, _) => suggestionsForm?.Close();
            resizeTimer.Tick += ResizeTimer_Tick;
            structurePictureBox.SizeChanged += (_, _) => ScheduleResize();
        }

        // Seuls les panneaux supplémentaires disposent d’une commande de fermeture.
        internal MoleculeViewer(string panelName, Action<MoleculeViewer> closePanel) : this()
        {
            Title = panelName;
            var closeButton = new Button
            {
                Name = "closeButton",
                AccessibleName = $"Fermer le panneau {panelName}",
                Text = "×",
                Font = titleLabel.Font,
                ForeColor = SystemColors.GrayText,
                FlatStyle = FlatStyle.Flat,
                Dock = DockStyle.Right,
                Width = headerPanel.Height
            };
            closeButton.FlatAppearance.BorderSize = 0;
            closeButton.FlatAppearance.MouseOverBackColor = Color.MistyRose;
            closeButton.MouseEnter += (_, _) => closeButton.ForeColor = Color.Firebrick;
            closeButton.MouseLeave += (_, _) => closeButton.ForeColor = SystemColors.GrayText;
            closeButton.Click += (_, _) => closePanel(this);
            headerPanel.Controls.Add(closeButton);
        }

        internal bool IsSearching => activeSearch is not null;

        internal bool IsEmpty => displayedMolecule is null && !IsSearching;

        internal byte[]? StructureThumbnail { get; private set; }

        internal void FocusSearch() => searchTextBox.Focus();

        internal void Search(string name)
        {
            // Le curseur suit la recherche, pour que revenir dans un autre panneau le désigne comme dernier utilisé.
            FocusSearch();
            searchTextBox.Text = name;
            searchButton.PerformClick();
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
                suggestionsForm?.Close();
                preview = null;
                displayedMolecule = null;
                resizeTimer.Dispose();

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

            suggestionsForm?.Close();
            using var search = new CancellationTokenSource();
            activeSearch = search;
            string? error = null;
            WikipediaNoResultException? noResult = null;
            try
            {
                searchButton.Enabled = false;
                if (lastSearchName is { } previousName)
                {
                    previousSearchLabel.Text = $"Recherche précédente : {previousName}";
                }

                lastSearchName = name;
                SetSearchStatus("Recherche en cours…", name);
                SearchStarted?.Invoke(name);
                var molecule = await service.SearchMoleculeAsync(name, search.Token);
                if (activeSearch != search)
                {
                    return;
                }

                Size area = structurePictureBox.ClientSize;
                Size initialArea = area.Width > 1 && area.Height > 1 ? area : new Size(300, 300);
                var (newPreview, image, thumbnail) = await Task.Run(() =>
                {
                    var newPreview = molecule.SvgContent is { } content ? new SvgPreview(content) : null;
                    Bitmap image = newPreview?.Draw(initialArea) ?? PngPreview.Decode(molecule.StructureImage);
                    return (newPreview, image, Thumbnail.TryCreate(image));
                }, search.Token);
                if (activeSearch != search)
                {
                    image.Dispose();
                    return;
                }

                ReplaceStructureImage(image);
                displayedMolecule = molecule;
                StructureThumbnail = thumbnail;
                preview = newPreview;
                renderedArea = initialArea;
                Title = molecule.WikipediaTitle ?? molecule.Name;
                bool isSvg = newPreview is not null;
                displayedStructureLabel.Text = $"Structure affichée : {Title}{(isSvg ? "" : " · PNG")}";
                sourceLink.Enabled = true;
                exportButton.Enabled = isSvg;
                statusLabel.Text = !isSvg ? "Export SVG indisponible pour cette image."
                    : molecule.UsesColor ? "Le SVG d’origine contient des couleurs." : "Structure chargée.";
                ScheduleResize();
            }
            catch (Exception exception) when (GetSearchErrorMessage(exception) is { } message)
            {
                if (activeSearch != search)
                {
                    return;
                }

                error = message;
                noResult = exception as WikipediaNoResultException;
                SetSearchStatus(message, name);
            }
            finally
            {
                if (activeSearch == search)
                {
                    activeSearch = null;
                    searchButton.Enabled = true;
                }
            }

            // Le chargement n’est terminé qu’après le rendu de l’image dans le panneau.
            SearchCompleted?.Invoke(error);
            if (noResult is not null && searchTextBox.Text.Trim() == name)
            {
                ShowSuggestions(service, name, noResult.ArticleTitle);
            }
        }

        private void ShowSuggestions(WikipediaService service, string name, string? failedTitle)
        {
            var window = new SearchSuggestionsForm(service, name, failedTitle);
            suggestionsForm = window;
            window.FormClosed += (_, _) =>
            {
                suggestionsForm = null;
                if (window.SelectedTitle is { } title)
                {
                    // La sélection emprunte le même parcours que la saisie manuelle, journal compris.
                    Search(title);
                }
            };

            // Chaque fenêtre se place sur son panneau, sans bloquer l’autre recherche.
            var bounds = RectangleToScreen(ClientRectangle);
            var area = Screen.FromControl(this).WorkingArea;
            int x = bounds.Left + (bounds.Width - window.Width) / 2;
            int y = bounds.Top + (bounds.Height - window.Height) / 2;
            window.Location = new Point(
                Math.Max(area.Left, Math.Min(x, area.Right - window.Width)),
                Math.Max(area.Top, Math.Min(y, area.Bottom - window.Height)));
            window.Show(FindForm());
        }

        private void SetSearchStatus(string message, string name)
        {
            statusLabel.Text = $"{message} · « {name} »";
        }

        private static string? GetSearchErrorMessage(Exception exception) => exception switch
        {
            WikipediaSearchException known => known.Message,
            TimeoutException or OperationCanceledException { InnerException: TimeoutException }
                or HttpRequestException { StatusCode: HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout }
                => "Délai d’attente dépassé.",
            OperationCanceledException => "Recherche annulée.",
            HttpRequestException { StatusCode: null } => "Connexion à Wikimedia impossible.",
            HttpRequestException { StatusCode: HttpStatusCode.NotFound } => "Article ou fichier introuvable.",
            HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests } => "Trop de requêtes. Réessayez plus tard.",
            HttpRequestException { StatusCode: HttpStatusCode.ServiceUnavailable } => "Wikimedia est indisponible ou surchargé.",
            HttpRequestException => "La requête Wikimedia a échoué.",
            JsonException => "Réponse Wikipédia illisible.",
            XmlException => "SVG invalide ou non autorisé.",
            InvalidDataException invalid => invalid.Message,
            IOException => "Le téléchargement Wikimedia a été interrompu.",
            ArgumentException or InvalidOperationException or ExternalException or OutOfMemoryException or NotSupportedException
                => "Le SVG n’a pas pu être affiché.",
            _ => null
        };

        private void ScheduleResize()
        {
            if (preview is not null && structurePictureBox.ClientSize != renderedArea)
            {
                resizeTimer.Stop();
                resizeTimer.Start();
            }
        }

        private async void ResizeTimer_Tick(object? sender, EventArgs e)
        {
            resizeTimer.Stop();
            Size area = structurePictureBox.ClientSize;
            if (preview is not { } current || resizeInProgress || area == renderedArea || area.Width <= 1 || area.Height <= 1)
            {
                return;
            }

            resizeInProgress = true;
            try
            {
                var image = await Task.Run(() => current.Draw(area));
                if (preview == current && area == structurePictureBox.ClientSize)
                {
                    ReplaceStructureImage(image);
                    renderedArea = area;
                }
                else
                {
                    image.Dispose();
                }
            }
            catch (Exception exception) when (GetSearchErrorMessage(exception) is not null)
            {
                // L’image précédente reste utilisable avec le mode Zoom du contrôle.
                Debug.WriteLine(exception);
            }
            finally
            {
                resizeInProgress = false;
                if (preview is not null && (preview != current || area != structurePictureBox.ClientSize))
                {
                    ScheduleResize();
                }
            }
        }

        public void ExportToSvg(string filePath)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
            if (displayedMolecule is not { SvgContent: { } content, WikimediaSource: { } source })
            {
                throw new InvalidOperationException("Aucune structure SVG à exporter.");
            }

            SvgExport.Save(filePath, content, source);
        }

        private void ExportButton_Click(object? sender, EventArgs e)
        {
            if (displayedMolecule is not { SvgContent: not null, WikimediaSource: { } source })
            {
                return;
            }

            char[] invalid = Path.GetInvalidFileNameChars();
            using var dialog = new SaveFileDialog
            {
                Filter = "Structure SVG (*.svg)|*.svg",
                DefaultExt = "svg",
                FileName = string.Concat(source.FileName.Select(letter => invalid.Contains(letter) ? '_' : letter))
            };
            if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
            {
                return;
            }

            try
            {
                ExportToSvg(dialog.FileName);
                // La confirmation d’export n’efface pas le résultat de la dernière recherche.
                MessageBox.Show(FindForm(), "Le SVG et sa notice d’attribution ont été enregistrés.",
                    "Export SVG", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            {
                MessageBox.Show(FindForm(), exception.Message, "Export SVG impossible", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void SourceLink_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e)
        {
            if (displayedMolecule?.WikimediaSource is { } source)
            {
                try
                {
                    using var browser = Process.Start(new ProcessStartInfo(source.FilePageUrl.AbsoluteUri) { UseShellExecute = true });
                }
                catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
                {
                    MessageBox.Show(FindForm(), source.FilePageUrl.AbsoluteUri, "Fiche Wikimedia",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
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
