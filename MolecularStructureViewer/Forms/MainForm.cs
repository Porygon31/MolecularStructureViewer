using MolecularStructureViewer.Controls;
using MolecularStructureViewer.Services;

namespace MolecularStructureViewer.Forms
{
    /// <summary>
    /// Fenêtre principale : l’historique à gauche, la grille des panneaux à droite et l’état en bas.
    /// </summary>
    /// <remarks>
    /// Chaque panneau est un MoleculeViewer, qui cherche et affiche seul sa molécule. Cette fenêtre s’occupe de ce qui les
    /// concerne tous : les ajouter, les disposer, les déplacer et les fermer, tenir le journal et l’historique, et choisir
    /// celui où rouvrir une molécule.
    ///
    /// L’ordre des panneaux dans comparisonLayout.Controls est celui de la grille, ligne par ligne.
    /// Les contrôles de départ sont créés dans MainForm.Designer.cs, un fichier que Visual Studio réécrit.
    /// </remarks>
    public partial class MainForm : Form
    {
        // Journal de la session, affiché par Aide → Log. Il n’est pas enregistré.
        internal readonly List<SearchLogEntry> searchLog = [];
        // Fenêtre du journal, ou null si elle est fermée.
        private SearchLogForm? searchLogForm;
        private readonly WikipediaService? searchService;
        private readonly SearchHistory? history;
        // Dernier panneau où l’utilisateur a travaillé.
        private MoleculeViewer? lastUsedViewer;
        // Panneau en cours de déplacement à la souris, sinon null.
        private MoleculeViewer? draggedViewer;
        // Les panneaux du départ, A et B, portent les numéros 1 et 2.
        private int nextPanelNumber = 3;

        /// <summary>Prépare la fenêtre et ses deux premiers panneaux.</summary>
        public MainForm()
        {
            InitializeComponent();
            foreach (var viewer in new[] { leftMoleculeViewer, rightMoleculeViewer })
            {
                // Le concepteur impose une cellule à ces panneaux, qui ne suivraient alors plus l’ordre de la grille.
                comparisonLayout.SetCellPosition(viewer, new TableLayoutPanelCellPosition(-1, -1));
                TrackPanel(viewer);
            }
            comparisonViewport.SizeChanged += (_, _) => ArrangePanels();
            ArrangePanels();
            historyTitleLabel.Font = Theme.TitleFont;
            historyTargetLabel.Font = addMoleculeButton.Font = helpButton.Font = Theme.BodyFont;
            historyList.EntryChosen += Replay;
            ApplyTheme();
        }

        /// <summary>Relie la fenêtre à Wikipédia et à l’historique enregistré.</summary>
        internal MainForm(WikipediaService searchService, SearchHistory history) : this()
        {
            this.searchService = searchService;
            this.history = history;
            ShowHistory();
            leftMoleculeViewer.SearchService = searchService;
            rightMoleculeViewer.SearchService = searchService;
        }

        /// <summary>Applique les couleurs, au démarrage puis chaque fois que celles de Windows changent.</summary>
        private void ApplyTheme()
        {
            BackColor = comparisonViewport.BackColor = statusPanel.BackColor = Theme.Window;
            railPanel.BackColor = historyList.BackColor = Theme.Rail;
            railLine.BackColor = railButtonsLine.BackColor = statusLine.BackColor = Theme.Line;
            dropLine.BackColor = Theme.Accent;
            historyTitleLabel.ForeColor = Theme.Text;
            applicationStatusLabel.ForeColor = sourceStatusLabel.ForeColor = Theme.SoftText;
            foreach (var button in new[] { addMoleculeButton, helpButton })
            {
                Theme.Style(button, isQuiet: true);
                button.BackColor = Theme.Rail;
                button.ForeColor = Theme.Text;
            }
            UpdateHistoryTarget();
        }

        protected override void OnSystemColorsChanged(EventArgs e)
        {
            base.OnSystemColorsChanged(e);
            ApplyTheme();
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            // Après minuit, « Aujourd’hui » devient « Hier » sans attendre une nouvelle recherche.
            historyList.Invalidate();
        }

        /// <summary>Ajoute un panneau vide à la fin de la grille et y place le curseur.</summary>
        private void AddMoleculeButton_Click(object? sender, EventArgs e)
        {
            int number = nextPanelNumber++;
            string label = GetPanelLabel(number);
            var viewer = new MoleculeViewer
            {
                Name = $"moleculeViewer{label}",
                Title = $"Molécule {label}",
                SearchService = searchService,
                Dock = DockStyle.Fill,
                Margin = comparisonLayout.Controls[0].Margin
            };
            TrackPanel(viewer);
            comparisonLayout.Controls.Add(viewer);
            ArrangePanels();
            UpdateHistoryTarget();
            comparisonViewport.ScrollControlIntoView(viewer);
            viewer.FocusSearch();
        }

        /// <summary>Ferme un panneau. Sa recherche en cours, s’il y en a une, est annulée.</summary>
        private void ClosePanel(MoleculeViewer viewer)
        {
            comparisonLayout.Controls.Remove(viewer);
            viewer.Dispose();
            ArrangePanels();
            UpdateHistoryTarget();
        }

        /// <summary>Place le panneau à cet index. Les autres se décalent et gardent leur ordre.</summary>
        internal void MovePanel(MoleculeViewer viewer, int index)
        {
            comparisonLayout.Controls.SetChildIndex(viewer, index);
            ArrangePanels();
            UpdateHistoryTarget();
            comparisonViewport.ScrollControlIntoView(viewer);
        }

        /// <summary>Suit un panneau déplacé à la souris, jusqu’à ce que le bouton soit relâché. Échap annule.</summary>
        private void DragPanel(MoleculeViewer viewer)
        {
            draggedViewer = viewer;
            try
            {
                // Sans contenu, rien ne peut être déposé dans un autre programme.
                comparisonViewport.DoDragDrop(new DataObject(), DragDropEffects.Move);
            }
            finally
            {
                draggedViewer = null;
                dropLine.Visible = false;
            }
        }

        // Windows rappelle cette méthode même si la souris ne bouge pas : la grille continue donc de défiler.
        private void ComparisonViewport_DragOver(object? sender, DragEventArgs e)
        {
            // Ce qui vient d’un autre programme est refusé.
            if (draggedViewer is null)
            {
                return;
            }

            e.Effect = DragDropEffects.Move;
            var mouse = new Point(e.X, e.Y);
            // Près du haut ou du bas, fait défiler la grille.
            int y = comparisonViewport.PointToClient(mouse).Y;
            int edge = LogicalToDeviceUnits(40);
            int step = y < edge ? -LogicalToDeviceUnits(12) : y > comparisonViewport.ClientSize.Height - edge ? LogicalToDeviceUnits(12) : 0;
            if (step != 0)
            {
                // Cette position se lit en négatif, mais s’écrit en positif.
                comparisonViewport.AutoScrollPosition = new Point(0, step - comparisonViewport.AutoScrollPosition.Y);
            }

            // Place le trait jaune là où le panneau irait.
            var drop = FindDrop(draggedViewer, comparisonLayout.PointToClient(mouse));
            if (drop is { Line: var line })
            {
                line.Offset(comparisonLayout.Location);
                dropLine.Bounds = line;
            }
            dropLine.Visible = drop is not null;
        }

        private void ComparisonViewport_DragLeave(object? sender, EventArgs e) => dropLine.Visible = false;

        private void ComparisonViewport_DragDrop(object? sender, DragEventArgs e)
        {
            if (draggedViewer is not null && FindDrop(draggedViewer, comparisonLayout.PointToClient(new Point(e.X, e.Y))) is { Index: var index })
            {
                MovePanel(draggedViewer, index);
            }
        }

        /// <summary>
        /// Donne la place finale du panneau s’il est lâché à ce point de la grille, et le trait qui l’annonce.
        /// Renvoie <see langword="null"/> si rien ne bougerait.
        /// </summary>
        internal (int Index, Rectangle Line)? FindDrop(MoleculeViewer dragged, Point point)
        {
            var panels = comparisonLayout.Controls;
            // La marge compte, pour que le trait ne clignote pas entre deux panneaux.
            var hovered = panels.Cast<Control>().FirstOrDefault(panel => Rectangle.FromLTRB(panel.Left - panel.Margin.Left,
                panel.Top - panel.Margin.Top, panel.Right + panel.Margin.Right, panel.Bottom + panel.Margin.Bottom).Contains(point));
            if (hovered is null)
            {
                return null;
            }

            // Sur la moitié droite d’un panneau, se placer après lui. Sur la moitié gauche, se placer avant.
            bool isAfter = point.X >= hovered.Left + hovered.Width / 2;
            int current = panels.GetChildIndex(dragged);
            int index = panels.GetChildIndex(hovered) + (isAfter ? 1 : 0);
            if (index > current)
            {
                // Le panneau libère sa place : ceux qui le suivent reculent d’un rang.
                index--;
            }
            if (index == current)
            {
                return null;
            }

            int width = LogicalToDeviceUnits(3);
            int border = isAfter ? hovered.Right + hovered.Margin.Right : hovered.Left - hovered.Margin.Left;
            return (index, new Rectangle(border - width / 2, hovered.Top, width, hovered.Height));
        }

        /// <summary>Donne les lettres d’un panneau : 1 devient A, 26 devient Z et 27 devient AA.</summary>
        private static string GetPanelLabel(int number)
        {
            // Après Z, poursuivre avec AA, AB… sans réattribuer les lettres du journal.
            string label = "";
            while (number > 0)
            {
                number--;
                label = (char)('A' + number % 26) + label;
                number /= 26;
            }
            return label;
        }

        /// <summary>Répartit les panneaux en lignes et en colonnes selon la largeur de la fenêtre.</summary>
        private void ArrangePanels()
        {
            int count = comparisonLayout.Controls.Count;
            // Nombre de panneaux par ligne, si chacun garde 300 pixels de large : toujours au moins deux.
            // Utiliser la largeur extérieure évite de changer de grille à l’apparition du défilement.
            int capacity = Math.Max(2, (comparisonViewport.Width - comparisonLayout.Padding.Horizontal) / LogicalToDeviceUnits(300));
            // Divisions arrondies vers le haut : quatre panneaux, à trois au plus par ligne, donnent deux lignes de deux.
            int rows = (count + capacity - 1) / capacity;
            int columns = (count + rows - 1) / rows;

            comparisonLayout.SuspendLayout();
            if (columns != comparisonLayout.ColumnCount || rows != comparisonLayout.RowCount)
            {
                comparisonLayout.ColumnCount = columns;
                comparisonLayout.RowCount = rows;
                comparisonLayout.ColumnStyles.Clear();
                comparisonLayout.RowStyles.Clear();
                for (int i = 0; i < columns; i++)
                {
                    comparisonLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / columns));
                }
                for (int i = 0; i < rows; i++)
                {
                    comparisonLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F / rows));
                }
            }

            // Il reste toujours au moins deux panneaux. La touche Tab suit l’ordre de la grille.
            foreach (var viewer in comparisonLayout.Controls.OfType<MoleculeViewer>())
            {
                viewer.CanClose = count > 2;
                viewer.TabIndex = comparisonLayout.Controls.GetChildIndex(viewer);
            }

            // À partir de deux lignes, les panneaux gardent une hauteur lisible et la grille défile si la place manque.
            int minimumHeight = rows > 1 ? rows * LogicalToDeviceUnits(340) : 0;
            comparisonLayout.Height = Math.Max(comparisonViewport.ClientSize.Height, minimumHeight);
            comparisonLayout.ResumeLayout();
        }

        /// <summary>Raccourcis : F1 ouvre l’aide, Alt+← et Alt+→ déplacent le panneau où se trouve le curseur.</summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F1)
            {
                // F1 ouvre la même aide depuis chaque champ de recherche.
                helpInstructionsItem.PerformClick();
                return true;
            }

            if (keyData is (Keys.Alt | Keys.Left) or (Keys.Alt | Keys.Right)
                && comparisonLayout.Controls.OfType<MoleculeViewer>().FirstOrDefault(viewer => viewer.ContainsFocus) is { } focused)
            {
                int index = comparisonLayout.Controls.GetChildIndex(focused) + (keyData == (Keys.Alt | Keys.Left) ? -1 : 1);
                // Au bord de la grille, le panneau reste à sa place.
                MovePanel(focused, Math.Clamp(index, 0, comparisonLayout.Controls.Count - 1));
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>Relie un panneau au journal, à l’historique et à la grille.</summary>
        private void TrackPanel(MoleculeViewer viewer)
        {
            string panelName = viewer.Title;
            viewer.AccessibleName = panelName;
            // Chaque panneau conserve l’index de sa recherche en cours, même si la grille change.
            int? pendingIndex = null;
            viewer.CloseRequested += () => ClosePanel(viewer);
            viewer.DragRequested += () => DragPanel(viewer);
            viewer.Enter += (_, _) =>
            {
                lastUsedViewer = viewer;
                UpdateHistoryTarget();
            };
            viewer.SearchStarted += name =>
            {
                lastUsedViewer = viewer;
                pendingIndex = searchLog.Count;
                // Avec deux panneaux seulement, le journal précise aussi le côté.
                string panel = comparisonLayout.Controls.Count > 2 ? panelName
                    : $"{panelName} · {(comparisonLayout.Controls.GetChildIndex(viewer) == 0 ? "Gauche" : "Droite")}";
                searchLog.Add(new SearchLogEntry(DateTime.Now, panel, name, "En cours…", IsError: false));
                searchLogForm?.DisplayEntries(searchLog);
                UpdateHistoryTarget();
            };
            viewer.SearchCompleted += error =>
            {
                // Une recherche réussie entre dans l’historique. Un échec figure seulement dans le journal.
                FinishEntry(error is null ? "Structure chargée." : $"Échec · {error}", error is not null);
                if (error is null && history?.Add(
                    new SearchHistoryEntry(viewer.Title, DateTime.Now, viewer.StructureThumbnail)) is bool saved)
                {
                    applicationStatusLabel.Text = saved ? "Prêt" : "L’historique n’a pas pu être enregistré.";
                }
                ShowHistory();
            };
            viewer.Disposed += (_, _) => FinishEntry("Recherche annulée · panneau fermé.", false);

            // Complète la ligne du journal écrite au début de la recherche. Ne fait rien sans recherche en cours, ni pendant
            // la fermeture du programme.
            void FinishEntry(string status, bool isError)
            {
                if (pendingIndex is not int index || Disposing)
                {
                    return;
                }

                pendingIndex = null;
                searchLog[index] = searchLog[index] with { Status = status, IsError = isError };
                searchLogForm?.DisplayEntries(searchLog);
            }
        }

        /// <summary>Met à jour la liste de l’historique, masquée tant qu’elle est vide.</summary>
        private void ShowHistory()
        {
            if (history is not null)
            {
                historyList.Display(history.Entries);
                historyList.Visible = history.Entries.Count > 0;
            }
            UpdateHistoryTarget();
        }

        // La ligne jaune et le repère du panneau disent toujours où s’ouvrira le prochain clic.
        private void UpdateHistoryTarget()
        {
            bool isEmpty = history is not { Entries.Count: > 0 };
            var target = isEmpty ? null : FindHistoryTarget();
            historyTargetLabel.ForeColor = isEmpty ? Theme.SoftText : Theme.AccentText;
            historyTargetLabel.Text = (isEmpty, target) switch
            {
                (true, _) => "Aucune molécule pour l’instant",
                (_, null) => "Recherches en cours…",
                (_, { IsEmpty: true }) => $"Ouvrir dans : {target.AccessibleName}",
                _ => $"Remplacer : {target.Title}"
            };
            historyList.AccessibleDescription = historyTargetLabel.Text;
            historyList.CanOpen = target is not null;
            foreach (var viewer in comparisonLayout.Controls.OfType<MoleculeViewer>())
            {
                viewer.IsHistoryTarget = viewer == target;
            }
        }

        /// <summary>
        /// Choisit où rouvrir une molécule : le premier panneau vide, sinon le dernier utilisé, sinon le premier disponible.
        /// </summary>
        /// <returns>null si une recherche est en cours dans tous les panneaux.</returns>
        private MoleculeViewer? FindHistoryTarget()
        {
            MoleculeViewer[] viewers = [.. comparisonLayout.Controls.OfType<MoleculeViewer>()];
            return viewers.FirstOrDefault(viewer => viewer.IsEmpty)
                ?? viewers.FirstOrDefault(viewer => viewer == lastUsedViewer && !viewer.IsSearching)
                ?? viewers.FirstOrDefault(viewer => !viewer.IsSearching);
        }

        /// <summary>Rouvre une molécule de l’historique en relançant sa recherche.</summary>
        private void Replay(SearchHistoryEntry entry)
        {
            if (FindHistoryTarget() is { } viewer)
            {
                comparisonViewport.ScrollControlIntoView(viewer);
                viewer.Search(entry.Title);
            }
        }

        private void HelpButton_Click(object? sender, EventArgs e) =>
            helpMenu.Show(helpButton, Point.Empty, ToolStripDropDownDirection.AboveRight);

        private void SearchLogItem_Click(object? sender, EventArgs e)
        {
            // Le journal est déjà ouvert : le ramener au premier plan.
            if (searchLogForm is { } openedLog)
            {
                if (openedLog.WindowState == FormWindowState.Minimized)
                {
                    openedLog.WindowState = FormWindowState.Normal;
                }

                openedLog.Activate();
                return;
            }

            searchLogForm = new SearchLogForm();
            searchLogForm.FormClosed += (_, _) => searchLogForm = null;
            searchLogForm.DisplayEntries(searchLog);
            searchLogForm.Show(this);
        }

        private void HelpInstructionsItem_Click(object? sender, EventArgs e)
        {
            const string instructions = """
                Saisissez le nom anglais de la molécule, par exemple caffeine ou aspirin. Appuyez sur Entrée ou cliquez sur Rechercher.

                Si la recherche ne donne aucun résultat, choisissez un titre proche dans les suggestions de Wikipédia. Appuyez sur Entrée ou double-cliquez sur le titre pour relancer la recherche.

                Cliquez sur « Ajouter un emplacement », en bas à gauche, pour comparer davantage de structures. À partir de trois panneaux, la croix en haut à droite de chacun permet de le fermer. Il en reste toujours au moins deux.

                Pour déplacer un panneau, faites glisser son titre. Un trait jaune montre où il ira, et Échap annule. Au clavier, Alt+← et Alt+→ déplacent le panneau où se trouve le curseur.

                La colonne de gauche garde les 10 dernières molécules. Un clic en réaffiche une dans le premier panneau vide, sinon dans le dernier panneau utilisé. La ligne jaune indique ce panneau. Au clavier, choisissez une molécule avec les flèches, puis appuyez sur Entrée. L’historique est conservé après la fermeture du programme.

                Les recherches sont indépendantes. En cas d’échec, le panneau conserve sa dernière structure.

                La recherche nécessite une connexion Internet. Les SVG de Wikimedia sont prioritaires et exportables avec leur attribution. Un PNG peut être affiché en secours.
                """;

            MessageBox.Show(this, instructions, "Aide — MolecularStructureViewer", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
