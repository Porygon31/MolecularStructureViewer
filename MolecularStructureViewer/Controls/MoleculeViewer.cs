using System.ComponentModel;
using System.Diagnostics;
using System.Drawing.Drawing2D;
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
    /// <summary>
    /// Un panneau : il cherche une molécule, affiche son dessin et permet de l’exporter. Chaque panneau travaille seul.
    /// </summary>
    /// <remarks>
    /// Vide, le panneau montre un cadre en pointillé avec la recherche au centre. Rempli, il montre le dessin sur une plaque
    /// blanche et, dessous, une bande avec la recherche, l’export, la source et l’état.
    ///
    /// Trois fonctions portent l’essentiel :
    /// - SearchButton_Click mène la recherche, du clic à l’affichage ;
    /// - OnLayout place les éléments à chaque changement de taille ;
    /// - OnPaint dessine le cadre ou la bande.
    /// Windows appelle de lui-même les fonctions dont le nom commence par On.
    ///
    /// Un SVG est redessiné quand le panneau change de taille, pour rester net. Un PNG est seulement agrandi ou réduit.
    /// </remarks>
    public partial class MoleculeViewer : UserControl
    {
        // Recherche en cours, ou null. Un panneau n’en mène qu’une à la fois.
        private CancellationTokenSource? activeSearch;
        private SearchSuggestionsForm? suggestionsForm;
        private string? lastSearchName;
        // Attend que la taille du panneau se stabilise avant de redessiner un SVG.
        private readonly System.Windows.Forms.Timer resizeTimer = new() { Interval = 150 };
        // Molécule affichée, ou null si le panneau est vide.
        private Molecule? displayedMolecule;
        // Dessin SVG affiché, ou null pour un PNG, puis taille pour laquelle l’image a été dessinée.
        private SvgPreview? preview;
        private Size renderedArea;
        private bool resizeInProgress;
        private bool isHistoryTarget;
        private bool statusIsError;
        // Emplacements de la plaque et de la bande, calculés par OnLayout et repris par OnPaint.
        private Rectangle plate;
        private Rectangle strip;
        // Le curseur se trouve dans ce panneau.
        private bool isActive;
        private bool canClose;
        // Petite zone autour du clic sur le titre, vide si aucun déplacement ne se prépare.
        private Rectangle dragStart;

        // Cet attribut, répété plus bas, empêche Visual Studio d’enregistrer la valeur dans le fichier Designer.
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal WikipediaService? SearchService { get; set; }

        // Événements suivis par la fenêtre principale. SearchCompleted donne le message d’erreur, ou null en cas de succès.
        internal event Action<string>? SearchStarted;
        internal event Action<string?>? SearchCompleted;
        internal event Action? CloseRequested;
        internal event Action? DragRequested;

        public MoleculeViewer()
        {
            InitializeComponent();
            DoubleBuffered = true;
            ResizeRedraw = true;
            titleLabel.Font = Theme.TitleFont;
            searchTextBox.Font = searchButton.Font = exportButton.Font = Theme.BodyFont;
            sourceLink.Font = statusLabel.Font = previousSearchLabel.Font = Theme.SmallFont;
            closeButton.Font = new Font("Segoe UI", 13F);
            ApplyTheme();
            // Dès que le nom change, les suggestions ouvertes ne lui correspondent plus.
            searchTextBox.TextChanged += (_, _) => suggestionsForm?.Close();
            resizeTimer.Tick += ResizeTimer_Tick;
            structurePictureBox.SizeChanged += (_, _) => ScheduleResize();
        }

        internal bool IsSearching => activeSearch is not null;

        internal bool IsEmpty => displayedMolecule is null && !IsSearching;

        /// <summary>Miniature de la structure affichée, pour l’historique. null s’il n’y en a pas.</summary>
        internal byte[]? StructureThumbnail { get; private set; }

        // Un panneau vide est déjà nommé par la ligne jaune de l’historique : il n’a pas besoin du repère.
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal bool IsHistoryTarget
        {
            get => isHistoryTarget;
            set
            {
                isHistoryTarget = value;
                targetMarker.Visible = value && displayedMolecule is not null;
            }
        }

        /// <summary>Affiche la croix, qui réserve alors sa place à droite du titre.</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal bool CanClose
        {
            get => canClose;
            set
            {
                canClose = value;
                closeButton.AccessibleName = $"Fermer le panneau {AccessibleName}";
                closeButton.Visible = value;
            }
        }

        internal void FocusSearch() => searchTextBox.Focus();

        /// <summary>
        /// Lance une recherche comme si ce nom venait d’être saisi. Sert à l’historique et aux suggestions.
        /// </summary>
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

        /// <summary>
        /// Applique les couleurs selon l’état du panneau : vide ou rempli, actif ou non, en erreur ou non.
        /// </summary>
        private void ApplyTheme()
        {
            BackColor = Theme.Window;
            titleLabel.ForeColor = displayedMolecule is null ? Theme.SoftText : Theme.Text;
            targetMarker.BackColor = Theme.Accent;
            searchField.BackColor = searchTextBox.BackColor = Theme.Window;
            searchTextBox.ForeColor = Theme.Text;
            Color strip = displayedMolecule is null ? Theme.Window : Theme.Strip;
            sourceLink.BackColor = statusLabel.BackColor = previousSearchLabel.BackColor = strip;
            sourceLink.LinkColor = sourceLink.VisitedLinkColor = previousSearchLabel.ForeColor = Theme.SoftText;
            sourceLink.ActiveLinkColor = Theme.Text;
            statusLabel.ForeColor = statusIsError ? Theme.Error : Theme.SoftText;
            Theme.Style(exportButton);
            // Le bouton d’un panneau vide devient jaune quand on y travaille.
            Theme.Style(searchButton, isPrimary: displayedMolecule is null && isActive);
            Theme.Style(closeButton, isQuiet: true);
            Invalidate(invalidateChildren: true);
        }

        protected override void OnSystemColorsChanged(EventArgs e)
        {
            base.OnSystemColorsChanged(e);
            ApplyTheme();
        }

        protected override void OnEnter(EventArgs e)
        {
            base.OnEnter(e);
            isActive = true;
            ApplyTheme();
        }

        protected override void OnLeave(EventArgs e)
        {
            base.OnLeave(e);
            isActive = false;
            ApplyTheme();
        }

        /// <summary>
        /// Place tous les éléments, à chaque changement de taille ou d’état.
        /// LogicalToDeviceUnits adapte une longueur à l’échelle de l’écran.
        /// </summary>
        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            bool isEmpty = displayedMolecule is null;
            // Les plaques remplies se touchent presque. Les contours des panneaux vides restent séparés.
            var area = Rectangle.Inflate(ClientRectangle, isEmpty ? -LogicalToDeviceUnits(11) : 0, 0);
            int gap = LogicalToDeviceUnits(8);
            int titleHeight = titleLabel.PreferredHeight;
            int closeWidth = canClose ? LogicalToDeviceUnits(32) : 0;
            // La marge interne du texte décalerait les lettres par rapport à la plaque.
            int textMargin = LogicalToDeviceUnits(6);
            titleLabel.SetBounds(area.X - textMargin, 0, area.Width - closeWidth + textMargin, titleHeight);
            closeButton.SetBounds(area.Right - closeWidth, (titleHeight - closeWidth) / 2, closeWidth, closeWidth);

            int fieldHeight = Math.Max(LogicalToDeviceUnits(32), searchTextBox.PreferredHeight + LogicalToDeviceUnits(10));
            int lineHeight = statusLabel.PreferredHeight;
            Size searchSize = searchButton.GetPreferredSize(Size.Empty);
            int top = titleHeight + gap;
            if (isEmpty)
            {
                // Panneau vide : la recherche au centre du cadre et l’état en bas.
                plate = new Rectangle(area.X, top, area.Width, Height - top);
                int margin = LogicalToDeviceUnits(16);
                int width = Math.Min(LogicalToDeviceUnits(280), plate.Width - 2 * margin);
                int x = plate.X + (plate.Width - width) / 2;
                int y = plate.Y + (plate.Height - 2 * fieldHeight - gap) / 2;
                searchField.SetBounds(x, y, width, fieldHeight);
                searchButton.SetBounds(x, searchField.Bottom + gap, width, fieldHeight);
                int statusHeight = Math.Min(3 * lineHeight, plate.Bottom - searchButton.Bottom - 2 * gap);
                statusLabel.TextAlign = ContentAlignment.BottomCenter;
                statusLabel.SetBounds(plate.X + margin, plate.Bottom - gap - statusHeight, plate.Width - 2 * margin, statusHeight);
            }
            else
            {
                // Panneau rempli : la bande se cale en bas et la plaque occupe le reste.
                int margin = LogicalToDeviceUnits(12);
                Size exportSize = exportButton.GetPreferredSize(Size.Empty);
                int height = 2 * margin + 2 * gap + fieldHeight + exportSize.Height + lineHeight;
                strip = new Rectangle(area.X, Height - height, area.Width, height);
                plate = new Rectangle(area.X, top, area.Width, strip.Top - gap - top);
                int left = strip.X + margin, right = strip.Right - margin;
                searchField.SetBounds(left, strip.Y + margin, right - left - gap - searchSize.Width, fieldHeight);
                searchButton.SetBounds(right - searchSize.Width, searchField.Top, searchSize.Width, fieldHeight);

                int exportWidth = exportButton.Visible ? exportSize.Width : 0;
                exportButton.SetBounds(left, searchField.Bottom + gap, exportSize.Width, exportSize.Height);
                sourceLink.SetBounds(left + exportWidth + gap, exportButton.Top, right - left - exportWidth - gap, exportSize.Height);

                // L’état passe avant la recherche précédente, raccourcie si la place manque.
                int statusWidth = Math.Min(statusLabel.PreferredWidth, right - left);
                statusLabel.TextAlign = ContentAlignment.TopLeft;
                statusLabel.SetBounds(left, exportButton.Bottom + gap, statusWidth, lineHeight);
                previousSearchLabel.SetBounds(statusLabel.Right + gap, statusLabel.Top,
                    Math.Max(0, right - statusLabel.Right - gap), lineHeight);
            }

            structurePictureBox.Bounds = plate;
            targetMarker.SetBounds(plate.X, plate.Y, plate.Width, LogicalToDeviceUnits(3));
            int inside = LogicalToDeviceUnits(8);
            searchTextBox.SetBounds(inside, (searchField.Height - searchTextBox.PreferredHeight) / 2,
                searchField.Width - 2 * inside, searchTextBox.PreferredHeight);
            searchField.Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (displayedMolecule is null)
            {
                using var outline = new Pen(Theme.Line) { DashStyle = DashStyle.Dash };
                e.Graphics.DrawRectangle(outline, plate.X, plate.Y, plate.Width - 1, plate.Height - 1);
                return;
            }

            using var background = new SolidBrush(Theme.Strip);
            using var border = new Pen(Theme.Line);
            e.Graphics.FillRectangle(background, strip);
            e.Graphics.DrawRectangle(border, strip.X, strip.Y, strip.Width - 1, strip.Height - 1);
        }

        private void CloseButton_Click(object? sender, EventArgs e) => CloseRequested?.Invoke();

        private void TitleLabel_MouseDown(object? sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                // Un clic un peu tremblé reste dans cette zone et ne déplace pas le panneau.
                Size zone = SystemInformation.DragSize;
                dragStart = new Rectangle(e.X - zone.Width / 2, e.Y - zone.Height / 2, zone.Width, zone.Height);
            }
        }

        private void TitleLabel_MouseMove(object? sender, MouseEventArgs e)
        {
            if (!dragStart.IsEmpty && !dragStart.Contains(e.Location))
            {
                dragStart = Rectangle.Empty;
                DragRequested?.Invoke();
            }
        }

        // Se produit quand le bouton est relâché, mais aussi quand Windows interrompt le geste.
        private void TitleLabel_MouseCaptureChanged(object? sender, EventArgs e) => dragStart = Rectangle.Empty;

        // Le cadre du champ dépasse la zone de texte. Un clic sur le bord doit aussi y placer le curseur.
        private void SearchField_Click(object? sender, EventArgs e) => FocusSearch();

        // Contour du champ, jaune et plus épais quand le curseur s’y trouve.
        private void SearchField_Paint(object? sender, PaintEventArgs e)
        {
            using var border = new Pen(searchTextBox.Focused ? Theme.Accent : Theme.Outline,
                searchTextBox.Focused ? LogicalToDeviceUnits(2) : 1) { Alignment = PenAlignment.Inset };
            e.Graphics.DrawRectangle(border, 0, 0, searchField.Width - 1, searchField.Height - 1);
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

        /// <summary>
        /// Mène une recherche complète : Wikipédia, dessin de l’image, puis affichage ou message d’erreur. En cas d’échec,
        /// la structure précédente reste affichée.
        /// </summary>
        /// <remarks>
        /// Le panneau peut être fermé pendant chaque attente (await). activeSearch ne désigne alors plus cette recherche, et
        /// la réponse est ignorée.
        /// </remarks>
        private async void SearchButton_Click(object? sender, EventArgs e)
        {
            if (activeSearch is not null || SearchService is not { } service)
            {
                return;
            }

            string name = searchTextBox.Text.Trim();
            if (name.Length == 0)
            {
                SetStatus("Saisissez le nom d’une molécule.");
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
                if (lastSearchName is { } previousName)
                {
                    previousSearchLabel.Text = $"Recherche précédente : {previousName}";
                }

                lastSearchName = name;
                SetStatus($"Recherche en cours… · « {name} »");
                SearchStarted?.Invoke(name);
                var molecule = await service.SearchMoleculeAsync(name, search.Token);
                if (activeSearch != search)
                {
                    return;
                }

                Size area = structurePictureBox.ClientSize;
                // Une zone trop petite pour dessiner reçoit une taille provisoire, corrigée ensuite.
                Size initialArea = area.Width > 1 && area.Height > 1 ? area : new Size(300, 300);
                // Le dessin se fait en arrière-plan, pour ne pas figer la fenêtre.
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

                // Tout a réussi : la nouvelle molécule remplace la précédente.
                ReplaceStructureImage(image);
                displayedMolecule = molecule;
                StructureThumbnail = thumbnail;
                preview = newPreview;
                renderedArea = initialArea;
                Title = molecule.WikipediaTitle ?? molecule.Name;
                bool isSvg = newPreview is not null;
                structurePictureBox.Visible = sourceLink.Visible = true;
                exportButton.Visible = isSvg;
                // Le repère, masqué sur un panneau vide, apparaît avec la première structure.
                IsHistoryTarget = isHistoryTarget;
                SetStatus(!isSvg ? "Image PNG, sans export SVG."
                    : molecule.UsesColor ? "Le SVG d’origine contient des couleurs." : "Structure chargée.");
                // La plaque peut avoir changé de taille, car un panneau vide n’a pas de bande.
                ScheduleResize();
            }
            catch (Exception exception) when (GetSearchErrorMessage(exception) is { } message)
            {
                // Seules les erreurs prévues arrivent ici. Une autre révélerait un défaut du programme et n’est pas masquée.
                if (activeSearch != search)
                {
                    return;
                }

                error = message;
                noResult = exception as WikipediaNoResultException;
                SetStatus($"{message} · « {name} »", isError: true);
            }
            finally
            {
                if (activeSearch == search)
                {
                    activeSearch = null;
                }
            }

            // Le chargement n’est terminé qu’après le rendu de l’image dans le panneau.
            SearchCompleted?.Invoke(error);
            // Inutile de proposer des titres si l’utilisateur a déjà commencé à saisir autre chose.
            if (noResult is not null && searchTextBox.Text.Trim() == name)
            {
                ShowSuggestions(service, name, noResult.ArticleTitle);
            }
        }

        /// <summary>Ouvre la fenêtre des suggestions. Un titre choisi relance la recherche dans ce panneau.</summary>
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

        /// <summary>Affiche l’état du panneau. Une erreur masque la recherche précédente et prend toute la ligne.</summary>
        private void SetStatus(string message, bool isError = false)
        {
            statusIsError = isError;
            statusLabel.Text = message;
            previousSearchLabel.Visible = displayedMolecule is not null && !isError;
            ApplyTheme();
            PerformLayout();
        }

        /// <summary>Traduit une erreur en message pour l’utilisateur. Renvoie null si elle n’était pas prévue.</summary>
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

        /// <summary>Prévoit de redessiner le SVG. Chaque nouveau changement de taille fait repartir l’attente.</summary>
        private void ScheduleResize()
        {
            if (preview is not null && structurePictureBox.ClientSize != renderedArea)
            {
                resizeTimer.Stop();
                resizeTimer.Start();
            }
        }

        /// <summary>Redessine le SVG à la taille actuelle, en arrière-plan.</summary>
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
                // La molécule ou la taille a changé pendant le dessin : recommencer.
                if (preview is not null && (preview != current || area != structurePictureBox.ClientSize))
                {
                    ScheduleResize();
                }
            }
        }

        /// <summary>Enregistre le dessin affiché et sa notice d’attribution.</summary>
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

            // Propose le nom du fichier original, sans les signes interdits par Windows.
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
                    // Le navigateur n’a pas pu s’ouvrir : afficher l’adresse.
                    MessageBox.Show(FindForm(), source.FilePageUrl.AbsoluteUri, "Fiche Wikimedia",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        /// <summary>Change l’image affichée et libère aussitôt la mémoire de la précédente.</summary>
        private void ReplaceStructureImage(Image? replacement)
        {
            Image? previous = structurePictureBox.Image;
            structurePictureBox.Image = replacement;
            previous?.Dispose();
        }
    }
}
