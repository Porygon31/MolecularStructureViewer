using MolecularStructureViewer.Forms;
using MolecularStructureViewer.Services;

namespace MolecularStructureViewer
{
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

            // Les deux panneaux partagent le service et son client HTTP.
            using var service = new WikipediaService();
            using var mainForm = new MainForm(service);
            Application.Run(mainForm);
        }
    }
}
