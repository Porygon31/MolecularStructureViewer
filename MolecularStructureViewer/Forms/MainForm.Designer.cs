using MolecularStructureViewer.Controls;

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
            comparisonLayout = new TableLayoutPanel();
            leftMoleculeViewer = new MoleculeViewer();
            rightMoleculeViewer = new MoleculeViewer();
            statusStrip = new StatusStrip();
            applicationStatusLabel = new ToolStripStatusLabel();
            sourceStatusLabel = new ToolStripStatusLabel();
            comparisonLayout.SuspendLayout();
            statusStrip.SuspendLayout();
            SuspendLayout();

            comparisonLayout.ColumnCount = 2;
            comparisonLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            comparisonLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            comparisonLayout.Controls.Add(leftMoleculeViewer, 0, 0);
            comparisonLayout.Controls.Add(rightMoleculeViewer, 1, 0);
            comparisonLayout.Dock = DockStyle.Fill;
            comparisonLayout.Name = "comparisonLayout";
            comparisonLayout.Padding = new Padding(12);
            comparisonLayout.RowCount = 1;
            comparisonLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            comparisonLayout.TabIndex = 0;

            leftMoleculeViewer.Dock = DockStyle.Fill;
            leftMoleculeViewer.Margin = new Padding(0, 0, 6, 0);
            leftMoleculeViewer.Name = "leftMoleculeViewer";
            leftMoleculeViewer.TabIndex = 0;
            leftMoleculeViewer.Title = "Molécule A";

            rightMoleculeViewer.Dock = DockStyle.Fill;
            rightMoleculeViewer.Margin = new Padding(6, 0, 0, 0);
            rightMoleculeViewer.Name = "rightMoleculeViewer";
            rightMoleculeViewer.TabIndex = 1;
            rightMoleculeViewer.Title = "Molécule B";

            statusStrip.Dock = DockStyle.Bottom;
            statusStrip.Items.AddRange(new ToolStripItem[] { applicationStatusLabel, sourceStatusLabel });
            statusStrip.Name = "statusStrip";
            statusStrip.TabIndex = 1;

            applicationStatusLabel.Name = "applicationStatusLabel";
            applicationStatusLabel.Spring = true;
            applicationStatusLabel.Text = "Prêt";
            applicationStatusLabel.TextAlign = ContentAlignment.MiddleLeft;

            sourceStatusLabel.Name = "sourceStatusLabel";
            sourceStatusLabel.Text = "Wikipédia (anglais)";

            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1184, 711);
            Controls.Add(comparisonLayout);
            Controls.Add(statusStrip);
            MinimumSize = new Size(640, 420);
            Name = "MainForm";
            Text = "MolecularStructureViewer";
            comparisonLayout.ResumeLayout(false);
            statusStrip.ResumeLayout(false);
            statusStrip.PerformLayout();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private TableLayoutPanel comparisonLayout;
        private MoleculeViewer leftMoleculeViewer;
        private MoleculeViewer rightMoleculeViewer;
        private StatusStrip statusStrip;
        private ToolStripStatusLabel applicationStatusLabel;
        private ToolStripStatusLabel sourceStatusLabel;
    }
}
