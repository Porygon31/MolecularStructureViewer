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
            dropLine = new Panel();
            comparisonLayout = new TableLayoutPanel();
            leftMoleculeViewer = new MoleculeViewer();
            rightMoleculeViewer = new MoleculeViewer();
            railPanel = new Panel();
            historyList = new HistoryList();
            historyTargetLabel = new Label();
            historyTitleLabel = new Label();
            railButtons = new Panel();
            helpButton = new FlatButton();
            addMoleculeButton = new FlatButton();
            railButtonsLine = new Panel();
            railLine = new Panel();
            components = new System.ComponentModel.Container();
            helpMenu = new ContextMenuStrip(components);
            helpInstructionsItem = new ToolStripMenuItem();
            searchLogItem = new ToolStripMenuItem();
            statusPanel = new Panel();
            applicationStatusLabel = new Label();
            sourceStatusLabel = new Label();
            statusLine = new Panel();
            comparisonViewport.SuspendLayout();
            comparisonLayout.SuspendLayout();
            railPanel.SuspendLayout();
            railButtons.SuspendLayout();
            helpMenu.SuspendLayout();
            statusPanel.SuspendLayout();
            SuspendLayout();

            comparisonViewport.AllowDrop = true;
            comparisonViewport.AutoScroll = true;
            comparisonViewport.Controls.Add(dropLine);
            comparisonViewport.Controls.Add(comparisonLayout);
            comparisonViewport.Dock = DockStyle.Fill;
            comparisonViewport.Name = "comparisonViewport";
            comparisonViewport.TabIndex = 0;
            comparisonViewport.DragDrop += ComparisonViewport_DragDrop;
            comparisonViewport.DragLeave += ComparisonViewport_DragLeave;
            comparisonViewport.DragOver += ComparisonViewport_DragOver;

            dropLine.Name = "dropLine";
            dropLine.TabIndex = 1;
            dropLine.Visible = false;

            comparisonLayout.ColumnCount = 2;
            comparisonLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            comparisonLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            comparisonLayout.Controls.Add(leftMoleculeViewer, 0, 0);
            comparisonLayout.Controls.Add(rightMoleculeViewer, 1, 0);
            comparisonLayout.Dock = DockStyle.Top;
            comparisonLayout.Name = "comparisonLayout";
            comparisonLayout.Padding = new Padding(22, 14, 22, 14);
            comparisonLayout.RowCount = 1;
            comparisonLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            comparisonLayout.Size = new Size(952, 683);
            comparisonLayout.TabIndex = 0;

            leftMoleculeViewer.Dock = DockStyle.Fill;
            leftMoleculeViewer.Margin = new Padding(1, 6, 1, 6);
            leftMoleculeViewer.Name = "leftMoleculeViewer";
            leftMoleculeViewer.TabIndex = 0;
            leftMoleculeViewer.Title = "Molécule A";

            rightMoleculeViewer.Dock = DockStyle.Fill;
            rightMoleculeViewer.Margin = new Padding(1, 6, 1, 6);
            rightMoleculeViewer.Name = "rightMoleculeViewer";
            rightMoleculeViewer.TabIndex = 1;
            rightMoleculeViewer.Title = "Molécule B";

            railPanel.Controls.Add(historyList);
            railPanel.Controls.Add(historyTargetLabel);
            railPanel.Controls.Add(historyTitleLabel);
            railPanel.Controls.Add(railButtons);
            railPanel.Controls.Add(railLine);
            railPanel.Dock = DockStyle.Left;
            railPanel.Name = "railPanel";
            railPanel.Size = new Size(232, 711);
            railPanel.TabIndex = 1;

            historyList.Dock = DockStyle.Fill;
            historyList.Name = "historyList";
            historyList.TabIndex = 2;
            historyList.Visible = false;

            historyTargetLabel.AutoEllipsis = true;
            historyTargetLabel.Dock = DockStyle.Top;
            historyTargetLabel.Name = "historyTargetLabel";
            historyTargetLabel.Padding = new Padding(13, 0, 4, 0);
            historyTargetLabel.Size = new Size(231, 32);
            historyTargetLabel.TabIndex = 1;
            historyTargetLabel.Text = "Aucune molécule pour l’instant";
            historyTargetLabel.UseMnemonic = false;

            historyTitleLabel.Dock = DockStyle.Top;
            historyTitleLabel.Name = "historyTitleLabel";
            historyTitleLabel.Padding = new Padding(10, 0, 0, 0);
            historyTitleLabel.Size = new Size(231, 68);
            historyTitleLabel.TabIndex = 0;
            historyTitleLabel.Text = "Historique";
            historyTitleLabel.TextAlign = ContentAlignment.MiddleLeft;

            railButtons.Controls.Add(helpButton);
            railButtons.Controls.Add(addMoleculeButton);
            railButtons.Controls.Add(railButtonsLine);
            railButtons.Dock = DockStyle.Bottom;
            railButtons.Name = "railButtons";
            railButtons.Size = new Size(231, 85);
            railButtons.TabIndex = 3;

            helpButton.Dock = DockStyle.Top;
            helpButton.Icon = "\uE9CE";
            helpButton.Name = "helpButton";
            helpButton.Padding = new Padding(13, 0, 0, 0);
            helpButton.Size = new Size(231, 38);
            helpButton.TabIndex = 1;
            helpButton.Text = "Aide";
            helpButton.TextAlign = ContentAlignment.MiddleLeft;
            helpButton.Click += HelpButton_Click;

            addMoleculeButton.Dock = DockStyle.Top;
            addMoleculeButton.Icon = "\uE710";
            addMoleculeButton.Name = "addMoleculeButton";
            addMoleculeButton.Padding = new Padding(13, 0, 0, 0);
            addMoleculeButton.Size = new Size(231, 38);
            addMoleculeButton.TabIndex = 0;
            addMoleculeButton.Text = "Ajouter un emplacement";
            addMoleculeButton.TextAlign = ContentAlignment.MiddleLeft;
            addMoleculeButton.Click += AddMoleculeButton_Click;

            railButtonsLine.Dock = DockStyle.Top;
            railButtonsLine.Name = "railButtonsLine";
            railButtonsLine.Size = new Size(231, 1);

            railLine.Dock = DockStyle.Right;
            railLine.Name = "railLine";
            railLine.Size = new Size(1, 711);

            helpMenu.Items.AddRange(new ToolStripItem[] { helpInstructionsItem, searchLogItem });
            helpMenu.Name = "helpMenu";
            helpMenu.ShowImageMargin = false;

            helpInstructionsItem.Name = "helpInstructionsItem";
            helpInstructionsItem.Text = "Mode d’emploi";
            helpInstructionsItem.ShortcutKeyDisplayString = "F1";
            helpInstructionsItem.Click += HelpInstructionsItem_Click;

            searchLogItem.Name = "searchLogItem";
            searchLogItem.Text = "Log";
            searchLogItem.Click += SearchLogItem_Click;

            statusPanel.Controls.Add(applicationStatusLabel);
            statusPanel.Controls.Add(sourceStatusLabel);
            statusPanel.Controls.Add(statusLine);
            statusPanel.Dock = DockStyle.Bottom;
            statusPanel.Name = "statusPanel";
            statusPanel.Size = new Size(952, 28);
            statusPanel.TabIndex = 2;

            applicationStatusLabel.AutoEllipsis = true;
            applicationStatusLabel.Dock = DockStyle.Fill;
            applicationStatusLabel.Name = "applicationStatusLabel";
            applicationStatusLabel.Padding = new Padding(13, 0, 0, 0);
            applicationStatusLabel.Text = "Prêt";
            applicationStatusLabel.TextAlign = ContentAlignment.MiddleLeft;

            sourceStatusLabel.Dock = DockStyle.Right;
            sourceStatusLabel.Name = "sourceStatusLabel";
            sourceStatusLabel.Padding = new Padding(0, 0, 13, 0);
            sourceStatusLabel.Size = new Size(160, 27);
            sourceStatusLabel.Text = "Wikipédia (anglais)";
            sourceStatusLabel.TextAlign = ContentAlignment.MiddleRight;

            statusLine.Dock = DockStyle.Top;
            statusLine.Name = "statusLine";
            statusLine.Size = new Size(952, 1);

            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1184, 711);
            Controls.Add(comparisonViewport);
            Controls.Add(statusPanel);
            Controls.Add(railPanel);
            MinimumSize = new Size(920, 420);
            Name = "MainForm";
            Text = "MolecularStructureViewer";
            comparisonViewport.ResumeLayout(false);
            comparisonLayout.ResumeLayout(false);
            railPanel.ResumeLayout(false);
            railButtons.ResumeLayout(false);
            helpMenu.ResumeLayout(false);
            statusPanel.ResumeLayout(false);
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Panel comparisonViewport;
        private Panel dropLine;
        private TableLayoutPanel comparisonLayout;
        private MoleculeViewer leftMoleculeViewer;
        private MoleculeViewer rightMoleculeViewer;
        private Panel railPanel;
        private HistoryList historyList;
        private Label historyTargetLabel;
        private Label historyTitleLabel;
        private Panel railButtons;
        private FlatButton helpButton;
        private FlatButton addMoleculeButton;
        private Panel railButtonsLine;
        private Panel railLine;
        private ContextMenuStrip helpMenu;
        private ToolStripMenuItem helpInstructionsItem;
        private ToolStripMenuItem searchLogItem;
        private Panel statusPanel;
        private Label applicationStatusLabel;
        private Label sourceStatusLabel;
        private Panel statusLine;
    }
}
