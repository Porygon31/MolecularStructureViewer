using System.ComponentModel;

namespace MolecularStructureViewer.Controls
{
    public partial class MoleculeViewer : UserControl
    {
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

        private void SearchTextBox_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                // Entrée déclenche le bouton de ce panneau et évite le signal sonore de la saisie.
                e.SuppressKeyPress = true;
                searchButton.PerformClick();
            }
        }

        private void SearchButton_Click(object? sender, EventArgs e)
        {
            statusLabel.Text = "Recherche PubChem à venir.";
        }
    }
}
