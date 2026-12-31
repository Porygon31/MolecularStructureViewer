using System.Text;
using MolecularStructureViewer.Controls;

namespace MolecularStructureViewer.Forms
{
    internal sealed record SearchLogEntry(DateTime StartedAt, string Panel, string SearchName, string Status, bool IsError);

    internal sealed class SearchLogForm : Form
    {
        private readonly RichTextBox logTextBox = new()
        {
            AccessibleName = "Journal des recherches",
            BackColor = Theme.Rail,
            BorderStyle = BorderStyle.None,
            ForeColor = Theme.Text,
            DetectUrls = false,
            Dock = DockStyle.Fill,
            ReadOnly = true
        };

        internal SearchLogForm()
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(650, 320);
            MinimumSize = new Size(400, 200);
            Padding = new Padding(10);
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "Log";
            Font = Theme.BodyFont;
            BackColor = Theme.Rail;
            Controls.Add(logTextBox);
            ResumeLayout(performLayout: true);
        }

        internal void DisplayEntries(IReadOnlyList<SearchLogEntry> entries)
        {
            var text = new StringBuilder();
            var errors = new List<(int Start, int Length)>();
            foreach (var entry in entries)
            {
                if (text.Length > 0)
                {
                    text.Append('\n');
                }

                int start = text.Length;
                text.Append($"{entry.StartedAt:HH:mm:ss} · {entry.Panel} · {entry.SearchName.ReplaceLineEndings(" ")}");
                text.Append($" · {entry.Status.ReplaceLineEndings(" ")}");
                if (entry.IsError)
                {
                    errors.Add((start, text.Length - start));
                }
            }

            // Une couleur par plage de texte conserve la mise en évidence quand la ligne se replie.
            logTextBox.Text = text.ToString();
            logTextBox.SelectAll();
            logTextBox.SelectionColor = logTextBox.ForeColor;
            foreach (var (start, length) in errors)
            {
                logTextBox.Select(start, length);
                logTextBox.SelectionColor = Theme.Error;
            }

            logTextBox.Select(logTextBox.TextLength, 0);
            logTextBox.ScrollToCaret();
        }
    }
}
