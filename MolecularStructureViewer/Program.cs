using MolecularStructureViewer.Forms;
using MolecularStructureViewer.Services;

namespace MolecularStructureViewer
{
    /// <summary>Démarre le programme : service Wikipédia, historique, puis fenêtre principale.</summary>
    internal static class Program
    {
        /// <summary>
        ///  Point d’entrée de l’application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            // Applique la configuration WinForms du projet, notamment celle de la mise à l’échelle DPI.
            ApplicationConfiguration.Initialize();
            // Interface sombre, même si Windows est en mode clair.
            Application.SetColorMode(SystemColorMode.Dark);

            // Tous les panneaux partagent le service et son client HTTP.
            using var service = new WikipediaService();
            using var mainForm = new MainForm(service, new SearchHistory(SearchHistory.DefaultPath));
            Application.Run(mainForm);
        }
    }
}
