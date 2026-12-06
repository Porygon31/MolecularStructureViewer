namespace MolecularStructureViewer.Forms
{
    partial class MainForm
    {
        /// <summary>
        ///  Conteneur de composants utilisé par le concepteur.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        ///  Libère les ressources utilisées par le formulaire.
        /// </summary>
        /// <param name="disposing">Indique si les ressources managées doivent être libérées.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Code généré par le concepteur Windows Forms

        /// <summary>
        ///  Méthode requise par le concepteur. Modifier la mise en page depuis
        ///  le concepteur Windows Forms.
        /// </summary>
        private void InitializeComponent()
        {
            SuspendLayout();
            // 
            // MainForm
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            AutoSize = true;
            ClientSize = new Size(1184, 711);
            Name = "MainForm";
            Text = "MolecularStructureViewer";
            ResumeLayout(false);
        }

        #endregion
    }
}
