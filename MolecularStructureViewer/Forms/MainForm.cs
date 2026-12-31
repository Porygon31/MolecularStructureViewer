using MolecularStructureViewer.Controls;
using MolecularStructureViewer.Services;

namespace MolecularStructureViewer.Forms
{
    public partial class MainForm : Form
    {
        private readonly List<SearchLogEntry> searchLog = [];
        private SearchLogForm? searchLogForm;
        private readonly WikipediaService? searchService;
        private int nextPanelNumber = 3;

        public MainForm()
        {
            InitializeComponent();
            TrackSearches(leftMoleculeViewer, "Gauche");
            TrackSearches(rightMoleculeViewer, "Droite");
            comparisonViewport.SizeChanged += (_, _) => ArrangePanels();
            ArrangePanels();
        }

        internal MainForm(WikipediaService searchService) : this()
        {
            this.searchService = searchService;
            leftMoleculeViewer.SearchService = searchService;
            rightMoleculeViewer.SearchService = searchService;
        }

        private void AddMoleculeButton_Click(object? sender, EventArgs e)
        {
            int number = nextPanelNumber++;
            string label = GetPanelLabel(number);
            var viewer = new MoleculeViewer($"Molécule {label}", ClosePanel)
            {
                Name = $"moleculeViewer{label}",
                SearchService = searchService,
                Dock = DockStyle.Fill,
                Margin = leftMoleculeViewer.Margin,
                TabIndex = number - 1
            };
            TrackSearches(viewer);
            comparisonLayout.Controls.Add(viewer);
            ArrangePanels();
            comparisonViewport.ScrollControlIntoView(viewer);
            viewer.FocusSearch();
        }

        private void ClosePanel(MoleculeViewer viewer)
        {
            comparisonLayout.Controls.Remove(viewer);
            viewer.Dispose();
            ArrangePanels();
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
            int capacity = Math.Max(2, comparisonViewport.Width / LogicalToDeviceUnits(350));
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

            int minimumHeight = rows > 1 ? rows * LogicalToDeviceUnits(400) : 0;
            comparisonLayout.Height = Math.Max(comparisonViewport.ClientSize.Height, minimumHeight);
            comparisonLayout.ResumeLayout();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData != Keys.F1)
            {
                return base.ProcessCmdKey(ref msg, keyData);
            }

            // F1 ouvre la même aide depuis chaque champ de recherche.
            helpInstructionsItem.PerformClick();
            return true;
        }

        private void TrackSearches(MoleculeViewer viewer, string? side = null)
        {
            string panelName = viewer.Title;
            viewer.AccessibleName = panelName;
            // Chaque panneau conserve l’index de sa recherche en cours, même si la grille change.
            int? pendingIndex = null;
            viewer.SearchStarted += name =>
            {
                pendingIndex = searchLog.Count;
                string panel = comparisonLayout.Controls.Count == 2 && side is not null
                    ? $"{panelName} · {side}" : panelName;
                searchLog.Add(new SearchLogEntry(DateTime.Now, panel, name, "En cours…", IsError: false));
                searchLogForm?.DisplayEntries(searchLog);
            };
            viewer.SearchCompleted += error => FinishEntry(
                error is null ? "Structure chargée." : $"Échec · {error}", error is not null);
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

                Cliquez sur « ＋ Ajouter une molécule » pour comparer davantage de structures. La croix en haut à droite ferme le panneau ajouté. Les deux premiers panneaux sont permanents.

                Les recherches sont indépendantes. En cas d’échec, le panneau conserve sa dernière structure.

                La recherche nécessite une connexion Internet. Les SVG de Wikimedia sont prioritaires et exportables avec leur attribution. Un PNG peut être affiché en secours.
                """;

            MessageBox.Show(this, instructions, "Aide — MolecularStructureViewer", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
