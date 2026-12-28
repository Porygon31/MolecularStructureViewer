using MolecularStructureViewer.Controls;
using MolecularStructureViewer.Services;

namespace MolecularStructureViewer.Forms
{
    public partial class MainForm : Form
    {
        private readonly List<SearchLogEntry> searchLog = [];
        private SearchLogForm? searchLogForm;

        public MainForm()
        {
            InitializeComponent();
            TrackSearches(leftMoleculeViewer, "Gauche");
            TrackSearches(rightMoleculeViewer, "Droite");
        }

        internal MainForm(WikipediaService searchService) : this()
        {
            leftMoleculeViewer.SearchService = searchService;
            rightMoleculeViewer.SearchService = searchService;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData != Keys.F1)
            {
                return base.ProcessCmdKey(ref msg, keyData);
            }

            // F1 ouvre la même aide depuis les deux champs de recherche.
            helpInstructionsItem.PerformClick();
            return true;
        }

        private void TrackSearches(MoleculeViewer viewer, string panel)
        {
            // Un panneau ne lance qu’une recherche à la fois. Son index permet de retrouver
            // sa ligne même si l’autre panneau termine en premier.
            int entryIndex = 0;
            viewer.SearchStarted += name =>
            {
                entryIndex = searchLog.Count;
                searchLog.Add(new SearchLogEntry(DateTime.Now, panel, name, "En cours…", IsError: false));
                searchLogForm?.DisplayEntries(searchLog);
            };
            viewer.SearchCompleted += error =>
            {
                searchLog[entryIndex] = searchLog[entryIndex] with
                {
                    Status = error is null ? "Structure chargée." : $"Échec · {error}",
                    IsError = error is not null
                };
                searchLogForm?.DisplayEntries(searchLog);
            };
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

                Les deux panneaux sont indépendants. En cas d’échec, le panneau conserve sa dernière structure.

                La recherche nécessite une connexion Internet. Les SVG de Wikimedia sont prioritaires et exportables avec leur attribution. Un PNG peut être affiché en secours.
                """;

            MessageBox.Show(this, instructions, "Aide — MolecularStructureViewer", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
