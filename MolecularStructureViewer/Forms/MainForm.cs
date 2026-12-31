using MolecularStructureViewer.Controls;
using MolecularStructureViewer.Services;

namespace MolecularStructureViewer.Forms
{
    public partial class MainForm : Form
    {
        internal readonly List<SearchLogEntry> searchLog = [];
        private SearchLogForm? searchLogForm;
        private readonly WikipediaService? searchService;
        private readonly SearchHistory? history;
        private MoleculeViewer? lastUsedViewer;
        private MoleculeViewer? draggedViewer;
        private int nextPanelNumber = 3;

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

        internal MainForm(WikipediaService searchService, SearchHistory history) : this()
        {
            this.searchService = searchService;
            this.history = history;
            ShowHistory();
            leftMoleculeViewer.SearchService = searchService;
            rightMoleculeViewer.SearchService = searchService;
        }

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
            if (draggedViewer is null)
            {
                return;
            }

            e.Effect = DragDropEffects.Move;
            var mouse = new Point(e.X, e.Y);
            int y = comparisonViewport.PointToClient(mouse).Y;
            int edge = LogicalToDeviceUnits(40);
            int step = y < edge ? -LogicalToDeviceUnits(12) : y > comparisonViewport.ClientSize.Height - edge ? LogicalToDeviceUnits(12) : 0;
            if (step != 0)
            {
                comparisonViewport.AutoScrollPosition = new Point(0, step - comparisonViewport.AutoScrollPosition.Y);
            }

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

        private void ArrangePanels()
        {
            int count = comparisonLayout.Controls.Count;
            // Utiliser la largeur extérieure évite de changer de grille à l’apparition du défilement.
            int capacity = Math.Max(2, (comparisonViewport.Width - comparisonLayout.Padding.Horizontal) / LogicalToDeviceUnits(300));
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

            foreach (var viewer in comparisonLayout.Controls.OfType<MoleculeViewer>())
            {
                viewer.CanClose = count > 2;
                viewer.TabIndex = comparisonLayout.Controls.GetChildIndex(viewer);
            }

            int minimumHeight = rows > 1 ? rows * LogicalToDeviceUnits(340) : 0;
            comparisonLayout.Height = Math.Max(comparisonViewport.ClientSize.Height, minimumHeight);
            comparisonLayout.ResumeLayout();
        }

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
                MovePanel(focused, Math.Clamp(index, 0, comparisonLayout.Controls.Count - 1));
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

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
                string panel = comparisonLayout.Controls.Count > 2 ? panelName
                    : $"{panelName} · {(comparisonLayout.Controls.GetChildIndex(viewer) == 0 ? "Gauche" : "Droite")}";
                searchLog.Add(new SearchLogEntry(DateTime.Now, panel, name, "En cours…", IsError: false));
                searchLogForm?.DisplayEntries(searchLog);
                UpdateHistoryTarget();
            };
            viewer.SearchCompleted += error =>
            {
                FinishEntry(error is null ? "Structure chargée." : $"Échec · {error}", error is not null);
                if (error is null && history?.Add(
                    new SearchHistoryEntry(viewer.Title, DateTime.Now, viewer.StructureThumbnail)) is bool saved)
                {
                    applicationStatusLabel.Text = saved ? "Prêt" : "L’historique n’a pas pu être enregistré.";
                }
                ShowHistory();
            };
            viewer.Disposed += (_, _) => FinishEntry("Recherche annulée · panneau fermé.", false);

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

        private MoleculeViewer? FindHistoryTarget()
        {
            MoleculeViewer[] viewers = [.. comparisonLayout.Controls.OfType<MoleculeViewer>()];
            return viewers.FirstOrDefault(viewer => viewer.IsEmpty)
                ?? viewers.FirstOrDefault(viewer => viewer == lastUsedViewer && !viewer.IsSearching)
                ?? viewers.FirstOrDefault(viewer => !viewer.IsSearching);
        }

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
