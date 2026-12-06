namespace MolecularStructureViewer.Controls
{
    partial class MoleculeViewer
    {
        #region Code généré par le concepteur Windows Forms

        private void InitializeComponent()
        {
            panelLayout = new TableLayoutPanel();
            titleLabel = new Label();
            structurePictureBox = new PictureBox();
            searchTextBox = new TextBox();
            searchButton = new Button();
            statusLabel = new Label();
            panelLayout.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)structurePictureBox).BeginInit();
            SuspendLayout();

            panelLayout.ColumnCount = 2;
            panelLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            panelLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            panelLayout.Controls.Add(titleLabel, 0, 0);
            panelLayout.Controls.Add(structurePictureBox, 0, 1);
            panelLayout.Controls.Add(searchTextBox, 0, 2);
            panelLayout.Controls.Add(searchButton, 1, 2);
            panelLayout.Controls.Add(statusLabel, 0, 3);
            panelLayout.Dock = DockStyle.Fill;
            panelLayout.Margin = Padding.Empty;
            panelLayout.Name = "panelLayout";
            panelLayout.Padding = new Padding(16);
            panelLayout.RowCount = 4;
            panelLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panelLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            panelLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panelLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panelLayout.SetColumnSpan(titleLabel, 2);
            panelLayout.SetColumnSpan(structurePictureBox, 2);
            panelLayout.SetColumnSpan(statusLabel, 2);
            panelLayout.TabIndex = 0;

            titleLabel.AutoSize = true;
            titleLabel.Font = new Font("Segoe UI", 13F, FontStyle.Bold);
            titleLabel.Margin = new Padding(0, 0, 0, 12);
            titleLabel.Name = "titleLabel";
            titleLabel.TabIndex = 0;
            titleLabel.Text = "Molécule";

            structurePictureBox.AccessibleName = "Structure moléculaire";
            structurePictureBox.BackColor = SystemColors.Control;
            structurePictureBox.BorderStyle = BorderStyle.FixedSingle;
            structurePictureBox.Dock = DockStyle.Fill;
            structurePictureBox.Margin = new Padding(0, 0, 0, 12);
            structurePictureBox.Name = "structurePictureBox";
            structurePictureBox.SizeMode = PictureBoxSizeMode.Zoom;
            structurePictureBox.TabIndex = 1;
            structurePictureBox.TabStop = false;

            searchTextBox.AccessibleName = "Nom de la molécule";
            searchTextBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            searchTextBox.Margin = new Padding(0, 0, 8, 0);
            searchTextBox.Name = "searchTextBox";
            searchTextBox.PlaceholderText = "Nom de la molécule";
            searchTextBox.TabIndex = 2;
            searchTextBox.KeyDown += SearchTextBox_KeyDown;

            searchButton.AutoSize = true;
            searchButton.Margin = Padding.Empty;
            searchButton.Name = "searchButton";
            searchButton.Padding = new Padding(8, 3, 8, 3);
            searchButton.TabIndex = 3;
            searchButton.Text = "Rechercher";
            searchButton.UseVisualStyleBackColor = true;
            searchButton.Click += SearchButton_Click;

            statusLabel.AutoSize = true;
            statusLabel.Margin = new Padding(0, 8, 0, 0);
            statusLabel.Name = "statusLabel";
            statusLabel.TabIndex = 4;
            statusLabel.Text = "En attente de saisie.";

            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = SystemColors.Window;
            BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(panelLayout);
            Name = "MoleculeViewer";
            Size = new Size(540, 620);
            panelLayout.ResumeLayout(false);
            panelLayout.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)structurePictureBox).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private TableLayoutPanel panelLayout;
        private Label titleLabel;
        private PictureBox structurePictureBox;
        private TextBox searchTextBox;
        private Button searchButton;
        private Label statusLabel;
    }
}
