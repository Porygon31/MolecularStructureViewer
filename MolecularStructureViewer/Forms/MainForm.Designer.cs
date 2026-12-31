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
            comparisonViewport = new Panel();
            comparisonLayout = new TableLayoutPanel();
            leftMoleculeViewer = new MoleculeViewer();
            rightMoleculeViewer = new MoleculeViewer();
            mainToolStrip = new ToolStrip();
            addMoleculeButton = new ToolStripButton();
            toolbarSeparator = new ToolStripSeparator();
            historyButton = new ToolStripDropDownButton();
            historySeparator = new ToolStripSeparator();
            helpButton = new ToolStripDropDownButton();
            helpInstructionsItem = new ToolStripMenuItem();
            searchLogItem = new ToolStripMenuItem();
            statusStrip = new StatusStrip();
            applicationStatusLabel = new ToolStripStatusLabel();
            sourceStatusLabel = new ToolStripStatusLabel();
            comparisonViewport.SuspendLayout();
            comparisonLayout.SuspendLayout();
            mainToolStrip.SuspendLayout();
            statusStrip.SuspendLayout();
            SuspendLayout();

            comparisonViewport.AutoScroll = true;
            comparisonViewport.Controls.Add(comparisonLayout);
            comparisonViewport.Dock = DockStyle.Fill;
            comparisonViewport.Name = "comparisonViewport";
            comparisonViewport.TabIndex = 0;

            comparisonLayout.ColumnCount = 2;
            comparisonLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            comparisonLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            comparisonLayout.Controls.Add(leftMoleculeViewer, 0, 0);
            comparisonLayout.Controls.Add(rightMoleculeViewer, 1, 0);
            comparisonLayout.Dock = DockStyle.Top;
            comparisonLayout.Name = "comparisonLayout";
            comparisonLayout.Padding = new Padding(6);
            comparisonLayout.RowCount = 1;
            comparisonLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            comparisonLayout.Size = new Size(1184, 664);
            comparisonLayout.TabIndex = 0;

            leftMoleculeViewer.Dock = DockStyle.Fill;
            leftMoleculeViewer.Margin = new Padding(6);
            leftMoleculeViewer.Name = "leftMoleculeViewer";
            leftMoleculeViewer.TabIndex = 0;
            leftMoleculeViewer.Title = "Molécule A";

            rightMoleculeViewer.Dock = DockStyle.Fill;
            rightMoleculeViewer.Margin = new Padding(6);
            rightMoleculeViewer.Name = "rightMoleculeViewer";
            rightMoleculeViewer.TabIndex = 1;
            rightMoleculeViewer.Title = "Molécule B";

            mainToolStrip.Dock = DockStyle.Top;
            mainToolStrip.GripStyle = ToolStripGripStyle.Hidden;
            mainToolStrip.Items.AddRange(new ToolStripItem[] { addMoleculeButton, toolbarSeparator, historyButton, historySeparator, helpButton });
            mainToolStrip.Name = "mainToolStrip";
            mainToolStrip.TabStop = true;

            addMoleculeButton.AccessibleName = "Ajouter une molécule";
            addMoleculeButton.DisplayStyle = ToolStripItemDisplayStyle.Text;
            addMoleculeButton.Name = "addMoleculeButton";
            addMoleculeButton.Padding = new Padding(6, 0, 6, 0);
            addMoleculeButton.Text = "＋ Ajouter une molécule";
            addMoleculeButton.Click += AddMoleculeButton_Click;

            toolbarSeparator.Name = "toolbarSeparator";

            historyButton.AccessibleName = "Historique";
            historyButton.DisplayStyle = ToolStripItemDisplayStyle.Text;
            historyButton.Name = "historyButton";
            historyButton.Padding = new Padding(6, 0, 6, 0);
            historyButton.Text = "Historique";
            historyButton.ToolTipText = "Réafficher une des 10 dernières molécules";
            historyButton.DropDownOpening += HistoryButton_DropDownOpening;

            historySeparator.Name = "historySeparator";

            helpButton.AccessibleName = "Aide";
            helpButton.DisplayStyle = ToolStripItemDisplayStyle.Text;
            helpButton.DropDownItems.AddRange(new ToolStripItem[] { helpInstructionsItem, searchLogItem });
            helpButton.Name = "helpButton";
            helpButton.Padding = new Padding(6, 0, 6, 0);
            helpButton.Text = "Aide";
            helpButton.ToolTipText = "Afficher le mode d’emploi ou le journal des recherches";

            helpInstructionsItem.Name = "helpInstructionsItem";
            helpInstructionsItem.Text = "Mode d’emploi";
            helpInstructionsItem.ShortcutKeyDisplayString = "F1";
            helpInstructionsItem.Click += HelpInstructionsItem_Click;

            searchLogItem.Name = "searchLogItem";
            searchLogItem.Text = "Log";
            searchLogItem.Click += SearchLogItem_Click;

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
            Controls.Add(comparisonViewport);
            Controls.Add(statusStrip);
            Controls.Add(mainToolStrip);
            MinimumSize = new Size(640, 420);
            Name = "MainForm";
            Text = "MolecularStructureViewer";
            comparisonViewport.ResumeLayout(false);
            comparisonLayout.ResumeLayout(false);
            mainToolStrip.ResumeLayout(false);
            mainToolStrip.PerformLayout();
            statusStrip.ResumeLayout(false);
            statusStrip.PerformLayout();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Panel comparisonViewport;
        private TableLayoutPanel comparisonLayout;
        private MoleculeViewer leftMoleculeViewer;
        private MoleculeViewer rightMoleculeViewer;
        private ToolStrip mainToolStrip;
        private ToolStripButton addMoleculeButton;
        private ToolStripSeparator toolbarSeparator;
        private ToolStripDropDownButton historyButton;
        private ToolStripSeparator historySeparator;
        private ToolStripDropDownButton helpButton;
        private ToolStripMenuItem helpInstructionsItem;
        private ToolStripMenuItem searchLogItem;
        private StatusStrip statusStrip;
        private ToolStripStatusLabel applicationStatusLabel;
        private ToolStripStatusLabel sourceStatusLabel;
    }
}
