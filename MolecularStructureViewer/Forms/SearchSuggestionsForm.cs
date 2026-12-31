using System.Net.Http;
using System.Text.Json;
using MolecularStructureViewer.Controls;
using MolecularStructureViewer.Services;

namespace MolecularStructureViewer.Forms
{
    /// <summary>
    /// Fenêtre ouverte par un panneau quand sa recherche ne trouve rien. Elle propose des titres d’articles proches.
    /// </summary>
    internal sealed class SearchSuggestionsForm : Form
    {
        private readonly Label messageLabel = new()
        {
            Name = "messageLabel",
            Dock = DockStyle.Top,
            AutoEllipsis = true,
            Height = 32,
            UseMnemonic = false
        };
        private readonly ListBox suggestionsList = new()
        {
            Name = "suggestionsList",
            AccessibleName = "Titres Wikipédia suggérés",
            Dock = DockStyle.Fill,
            IntegralHeight = false,
            FormattingEnabled = true,
            BorderStyle = BorderStyle.FixedSingle,
            DrawMode = DrawMode.OwnerDrawFixed,
            TabIndex = 0
        };
        private readonly FlatButton searchButton = new()
        {
            Text = "Rechercher",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(4, 2, 4, 2),
            Visible = false
        };

        /// <summary>Titre choisi, que le panneau lit à la fermeture. null si la fenêtre est fermée sans choix.</summary>
        internal string? SelectedTitle { get; private set; }

        internal SearchSuggestionsForm(WikipediaService service, string name, string? failedTitle)
        {
            SuspendLayout();
            Text = $"Suggestions pour « {name} »";
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            MinimizeBox = false;
            MaximizeBox = false;
            MinimumSize = new Size(360, 240);
            ClientSize = new Size(440, 264);
            Padding = new Padding(14);

            var cancelButton = new FlatButton
            {
                Text = "Annuler",
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(4, 2, 4, 2),
                TabIndex = 1
            };
            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 10, 0, 0),
                TabIndex = 1
            };
            buttons.Controls.Add(cancelButton);
            buttons.Controls.Add(searchButton);
            Font = Theme.BodyFont;
            BackColor = Theme.Window;
            ForeColor = Theme.Text;
            suggestionsList.BackColor = Theme.Rail;
            suggestionsList.ForeColor = Theme.Text;
            suggestionsList.ItemHeight = Theme.BodyFont.Height + LogicalToDeviceUnits(12);
            suggestionsList.DrawItem += SuggestionsList_DrawItem;
            // Un titre raccourci doit s’allonger quand la fenêtre s’élargit.
            suggestionsList.Resize += (_, _) => suggestionsList.Invalidate();
            Theme.Style(cancelButton);
            Theme.Style(searchButton, isPrimary: true);
            Controls.Add(suggestionsList);
            Controls.Add(messageLabel);
            Controls.Add(buttons);
            ResumeLayout(performLayout: true);
            // Entrée équivaut à « Rechercher » et Échap à « Annuler ».
            AcceptButton = searchButton;
            CancelButton = cancelButton;
            cancelButton.Click += (_, _) => Close();
            searchButton.Click += (_, _) => ChooseTitle();
            suggestionsList.MouseDoubleClick += (_, e) =>
            {
                if (e.Button == MouseButtons.Left && suggestionsList.IndexFromPoint(e.Location) >= 0)
                {
                    ChooseTitle();
                }
            };
            suggestionsList.Format += (_, e) =>
            {
                if (e.ListItem is WikipediaSuggestion item)
                {
                    e.Value = item.RedirectedFrom is { } alias ? $"{item.Title}  —  redirection de « {alias} »" : item.Title;
                }
            };
            messageLabel.Text = "Recherche de titres proches sur Wikipédia…";
            // La liste se remplit une fois la fenêtre visible, pour ne pas retarder son ouverture.
            Shown += async (_, _) => await LoadSuggestionsAsync(service, name, failedTitle);
        }

        /// <summary>Remplit la liste. Abandonne après 10 secondes, ou dès que la fenêtre est fermée.</summary>
        private async Task LoadSuggestionsAsync(WikipediaService service, string name, string? failedTitle)
        {
            using var loading = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            void CancelLoading(object? sender, FormClosedEventArgs e) => loading.Cancel();
            FormClosed += CancelLoading;
            try
            {
                var suggestions = await service.GetSuggestionsAsync(name, failedTitle, loading.Token);
                if (IsDisposed)
                {
                    return;
                }

                if (suggestions.Count == 0)
                {
                    messageLabel.Text = "Aucune fiche chimique proche trouvée sur Wikipédia.";
                    return;
                }

                messageLabel.Text = "Sélectionnez un titre Wikipédia pour relancer la recherche.";
                suggestionsList.Items.AddRange(suggestions.ToArray());
                suggestionsList.SelectedIndex = 0;
                searchButton.Visible = true;
            }
            catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException
                or IOException or InvalidDataException or JsonException or WikipediaSearchException)
            {
                // Un incident sur les suggestions ne remplace pas l’erreur de la recherche initiale.
                if (!IsDisposed)
                {
                    messageLabel.Text = "Suggestions indisponibles pour le moment.";
                }
            }
            finally
            {
                FormClosed -= CancelLoading;
            }
        }

        /// <summary>
        /// Dessine une ligne comme dans l’historique : fond plus clair et trait jaune si elle est choisie.
        /// </summary>
        private void SuggestionsList_DrawItem(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0)
            {
                return;
            }

            bool isSelected = e.State.HasFlag(DrawItemState.Selected);
            using var background = new SolidBrush(isSelected ? Theme.Strip : Theme.Rail);
            e.Graphics.FillRectangle(background, e.Bounds);
            if (isSelected)
            {
                using var marker = new SolidBrush(Theme.Accent);
                e.Graphics.FillRectangle(marker, e.Bounds.X, e.Bounds.Y, LogicalToDeviceUnits(3), e.Bounds.Height);
            }

            var text = Rectangle.FromLTRB(e.Bounds.X + LogicalToDeviceUnits(12), e.Bounds.Y, e.Bounds.Right, e.Bounds.Bottom);
            TextRenderer.DrawText(e.Graphics, suggestionsList.GetItemText(suggestionsList.Items[e.Index]), Theme.BodyFont, text,
                Theme.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
        }

        private void ChooseTitle()
        {
            if (suggestionsList.SelectedItem is WikipediaSuggestion item)
            {
                SelectedTitle = item.Title;
                Close();
            }
        }
    }
}
