using System.Net.Http;
using System.Text.Json;
using MolecularStructureViewer.Services;

namespace MolecularStructureViewer.Forms
{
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
            HorizontalScrollbar = true,
            IntegralHeight = false,
            FormattingEnabled = true,
            TabIndex = 0
        };
        private readonly Button searchButton = new() { Text = "Rechercher", AutoSize = true, Enabled = false };

        internal string? SelectedTitle { get; private set; }

        internal SearchSuggestionsForm(WikipediaService service, string name, string? failedTitle)
        {
            Text = $"Suggestions pour « {name} »";
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.Font;
            MinimizeBox = false;
            MaximizeBox = false;
            MinimumSize = new Size(360, 240);
            ClientSize = new Size(440, 220);
            Padding = new Padding(14);

            var cancelButton = new Button { Text = "Annuler", AutoSize = true, TabIndex = 1 };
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
            Controls.Add(suggestionsList);
            Controls.Add(messageLabel);
            Controls.Add(buttons);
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
            Shown += async (_, _) => await LoadSuggestionsAsync(service, name, failedTitle);
        }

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
                searchButton.Enabled = true;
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
