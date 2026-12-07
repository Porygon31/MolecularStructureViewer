using System.Net.Http;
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

            // Les deux panneaux partagent le client HTTP pendant toute la durée de l'application.
            using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            using var mainForm = new MainForm(new PubChemService(httpClient));
            Application.Run(mainForm);
        }
    }
}
