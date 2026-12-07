using MolecularStructureViewer.Services;

namespace MolecularStructureViewer.Forms
{
    public partial class MainForm : Form
    {
        public MainForm()
        {
            InitializeComponent();
        }

        internal MainForm(PubChemService searchService) : this()
        {
            leftMoleculeViewer.SearchService = searchService;
            rightMoleculeViewer.SearchService = searchService;
        }
    }
}
