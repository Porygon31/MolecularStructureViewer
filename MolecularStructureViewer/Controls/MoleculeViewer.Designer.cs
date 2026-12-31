namespace MolecularStructureViewer.Controls
{
    partial class MoleculeViewer
    {
        #region Code généré par le concepteur Windows Forms

        private void InitializeComponent()
        {
            titleLabel = new Label();
            targetMarker = new Panel();
            structurePictureBox = new PictureBox();
            searchField = new Panel();
            searchTextBox = new TextBox();
            searchButton = new FlatButton();
            exportButton = new FlatButton();
            sourceLink = new LinkLabel();
            statusLabel = new Label();
            previousSearchLabel = new Label();
            closeButton = new FlatButton();
            searchField.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)structurePictureBox).BeginInit();
            SuspendLayout();

            titleLabel.AutoEllipsis = true;
            titleLabel.Cursor = Cursors.SizeAll;
            titleLabel.Name = "titleLabel";
            titleLabel.TabIndex = 0;
            titleLabel.Text = "Molécule";
            titleLabel.TextAlign = ContentAlignment.MiddleLeft;
            titleLabel.UseMnemonic = false;
            titleLabel.MouseCaptureChanged += TitleLabel_MouseCaptureChanged;
            titleLabel.MouseDown += TitleLabel_MouseDown;
            titleLabel.MouseMove += TitleLabel_MouseMove;

            targetMarker.Name = "targetMarker";
            targetMarker.TabIndex = 1;
            targetMarker.Visible = false;

            structurePictureBox.AccessibleName = "Structure moléculaire";
            structurePictureBox.BackColor = Color.White;
            structurePictureBox.Name = "structurePictureBox";
            structurePictureBox.SizeMode = PictureBoxSizeMode.Zoom;
            structurePictureBox.TabIndex = 2;
            structurePictureBox.TabStop = false;
            structurePictureBox.Visible = false;

            searchField.Controls.Add(searchTextBox);
            searchField.Cursor = Cursors.IBeam;
            searchField.Name = "searchField";
            searchField.TabIndex = 3;
            searchField.Click += SearchField_Click;
            searchField.Paint += SearchField_Paint;

            searchTextBox.AccessibleName = "Nom anglais de la molécule";
            searchTextBox.BorderStyle = BorderStyle.None;
            searchTextBox.Name = "searchTextBox";
            searchTextBox.PlaceholderText = "Nom anglais de la molécule";
            searchTextBox.TabIndex = 0;
            searchTextBox.KeyDown += SearchTextBox_KeyDown;

            searchButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            searchButton.Name = "searchButton";
            searchButton.Padding = new Padding(2);
            searchButton.TabIndex = 4;
            searchButton.Text = "Rechercher";
            searchButton.Click += SearchButton_Click;

            exportButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            exportButton.Name = "exportButton";
            exportButton.Padding = new Padding(2);
            exportButton.TabIndex = 5;
            exportButton.Text = "Exporter SVG…";
            exportButton.Visible = false;
            exportButton.Click += ExportButton_Click;

            sourceLink.AutoEllipsis = true;
            sourceLink.Name = "sourceLink";
            sourceLink.TabIndex = 6;
            sourceLink.Text = "Wikimedia · fichier et licence";
            sourceLink.TextAlign = ContentAlignment.MiddleRight;
            sourceLink.Visible = false;
            sourceLink.LinkClicked += SourceLink_LinkClicked;

            statusLabel.AutoEllipsis = true;
            statusLabel.Name = "statusLabel";
            statusLabel.TabIndex = 7;
            statusLabel.Text = "En attente de saisie.";
            statusLabel.UseMnemonic = false;

            previousSearchLabel.AutoEllipsis = true;
            previousSearchLabel.Name = "previousSearchLabel";
            previousSearchLabel.TabIndex = 8;
            previousSearchLabel.Text = "Recherche précédente : aucune.";
            previousSearchLabel.TextAlign = ContentAlignment.TopRight;
            previousSearchLabel.UseMnemonic = false;
            previousSearchLabel.Visible = false;

            closeButton.Name = "closeButton";
            closeButton.TabIndex = 9;
            closeButton.Text = "×";
            closeButton.Visible = false;
            closeButton.Click += CloseButton_Click;

            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(targetMarker);
            Controls.Add(titleLabel);
            Controls.Add(structurePictureBox);
            Controls.Add(searchField);
            Controls.Add(searchButton);
            Controls.Add(exportButton);
            Controls.Add(sourceLink);
            Controls.Add(statusLabel);
            Controls.Add(previousSearchLabel);
            Controls.Add(closeButton);
            Name = "MoleculeViewer";
            Size = new Size(540, 620);
            searchField.ResumeLayout(false);
            searchField.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)structurePictureBox).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private Label titleLabel;
        private Panel targetMarker;
        private PictureBox structurePictureBox;
        private Panel searchField;
        private TextBox searchTextBox;
        private FlatButton searchButton;
        private FlatButton exportButton;
        private LinkLabel sourceLink;
        private Label statusLabel;
        private Label previousSearchLabel;
        private FlatButton closeButton;
    }
}
