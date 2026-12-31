namespace MolecularStructureViewer.Controls
{
    partial class MoleculeViewer
    {
        #region Code généré par le concepteur Windows Forms

        private void InitializeComponent()
        {
            panelLayout = new TableLayoutPanel();
            headerPanel = new Panel();
            titleLabel = new Label();
            structurePictureBox = new PictureBox();
            displayedStructureLabel = new Label();
            sourceLink = new LinkLabel();
            exportButton = new Button();
            searchTextBox = new TextBox();
            searchButton = new Button();
            statusLabel = new Label();
            previousSearchLabel = new Label();
            panelLayout.SuspendLayout();
            headerPanel.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)structurePictureBox).BeginInit();
            SuspendLayout();

            panelLayout.ColumnCount = 2;
            panelLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            panelLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            panelLayout.Controls.Add(headerPanel, 0, 0);
            panelLayout.Controls.Add(structurePictureBox, 0, 1);
            panelLayout.Controls.Add(displayedStructureLabel, 0, 2);
            panelLayout.Controls.Add(sourceLink, 0, 3);
            panelLayout.Controls.Add(exportButton, 1, 3);
            panelLayout.Controls.Add(searchTextBox, 0, 4);
            panelLayout.Controls.Add(searchButton, 1, 4);
            panelLayout.Controls.Add(statusLabel, 0, 5);
            panelLayout.Controls.Add(previousSearchLabel, 0, 6);
            panelLayout.Dock = DockStyle.Fill;
            panelLayout.Margin = Padding.Empty;
            panelLayout.Name = "panelLayout";
            panelLayout.Padding = new Padding(16);
            panelLayout.RowCount = 7;
            panelLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panelLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            panelLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panelLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panelLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panelLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panelLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panelLayout.SetColumnSpan(headerPanel, 2);
            panelLayout.SetColumnSpan(structurePictureBox, 2);
            panelLayout.SetColumnSpan(displayedStructureLabel, 2);
            panelLayout.SetColumnSpan(statusLabel, 2);
            panelLayout.SetColumnSpan(previousSearchLabel, 2);
            panelLayout.TabIndex = 0;

            headerPanel.Controls.Add(titleLabel);
            headerPanel.Dock = DockStyle.Fill;
            headerPanel.Margin = new Padding(0, 0, 0, 12);
            headerPanel.Name = "headerPanel";
            headerPanel.Size = new Size(100, 26);
            headerPanel.TabIndex = 0;

            titleLabel.AutoEllipsis = true;
            titleLabel.Dock = DockStyle.Fill;
            titleLabel.Font = new Font("Segoe UI", 13F, FontStyle.Bold);
            titleLabel.Name = "titleLabel";
            titleLabel.Size = new Size(100, 26);
            titleLabel.TabIndex = 0;
            titleLabel.Text = "Molécule";

            structurePictureBox.AccessibleName = "Structure moléculaire";
            structurePictureBox.BackColor = Color.White;
            structurePictureBox.BorderStyle = BorderStyle.FixedSingle;
            structurePictureBox.Dock = DockStyle.Fill;
            structurePictureBox.Margin = new Padding(0, 0, 0, 6);
            structurePictureBox.Name = "structurePictureBox";
            structurePictureBox.SizeMode = PictureBoxSizeMode.Zoom;
            structurePictureBox.TabIndex = 1;
            structurePictureBox.TabStop = false;

            displayedStructureLabel.AutoEllipsis = true;
            displayedStructureLabel.Dock = DockStyle.Fill;
            displayedStructureLabel.Margin = new Padding(0, 0, 0, 8);
            displayedStructureLabel.Name = "displayedStructureLabel";
            displayedStructureLabel.Size = new Size(100, 18);
            displayedStructureLabel.TabIndex = 2;
            displayedStructureLabel.Text = "Structure affichée : aucune.";

            sourceLink.Anchor = AnchorStyles.Left;
            sourceLink.AutoSize = true;
            sourceLink.Enabled = false;
            sourceLink.Margin = new Padding(0, 0, 6, 8);
            sourceLink.Name = "sourceLink";
            sourceLink.TabIndex = 3;
            sourceLink.Text = "Wikimedia · fichier et licence";
            sourceLink.LinkClicked += SourceLink_LinkClicked;

            exportButton.AutoSize = true;
            exportButton.Enabled = false;
            exportButton.Margin = new Padding(0, 0, 0, 8);
            exportButton.Name = "exportButton";
            exportButton.Padding = new Padding(8, 3, 8, 3);
            exportButton.TabIndex = 4;
            exportButton.Text = "Exporter SVG…";
            exportButton.UseVisualStyleBackColor = true;
            exportButton.Click += ExportButton_Click;

            searchTextBox.AccessibleName = "Nom anglais de la molécule";
            searchTextBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            searchTextBox.Margin = new Padding(0, 0, 8, 0);
            searchTextBox.Name = "searchTextBox";
            searchTextBox.PlaceholderText = "Nom anglais de la molécule";
            searchTextBox.TabIndex = 5;
            searchTextBox.KeyDown += SearchTextBox_KeyDown;

            searchButton.AutoSize = true;
            searchButton.Margin = Padding.Empty;
            searchButton.Name = "searchButton";
            searchButton.Padding = new Padding(8, 3, 8, 3);
            searchButton.TabIndex = 6;
            searchButton.Text = "Rechercher";
            searchButton.UseVisualStyleBackColor = true;
            searchButton.Click += SearchButton_Click;

            statusLabel.AutoEllipsis = true;
            statusLabel.Dock = DockStyle.Fill;
            statusLabel.Margin = new Padding(0, 8, 0, 0);
            statusLabel.Name = "statusLabel";
            statusLabel.Size = new Size(100, 18);
            statusLabel.TabIndex = 7;
            statusLabel.Text = "En attente de saisie.";

            previousSearchLabel.AutoEllipsis = true;
            previousSearchLabel.Dock = DockStyle.Fill;
            previousSearchLabel.Margin = new Padding(0, 2, 0, 0);
            previousSearchLabel.Name = "previousSearchLabel";
            previousSearchLabel.Size = new Size(100, 18);
            previousSearchLabel.TabIndex = 8;
            previousSearchLabel.Text = "Recherche précédente : aucune.";

            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = SystemColors.Window;
            BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(panelLayout);
            Name = "MoleculeViewer";
            Size = new Size(540, 620);
            panelLayout.ResumeLayout(false);
            panelLayout.PerformLayout();
            headerPanel.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)structurePictureBox).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private TableLayoutPanel panelLayout;
        private Panel headerPanel;
        private Label titleLabel;
        private PictureBox structurePictureBox;
        private Label displayedStructureLabel;
        private LinkLabel sourceLink;
        private Button exportButton;
        private TextBox searchTextBox;
        private Button searchButton;
        private Label statusLabel;
        private Label previousSearchLabel;
    }
}
