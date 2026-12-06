using MolecularStructureViewer.Forms;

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
            Application.Run(new MainForm());
        }
    }
}