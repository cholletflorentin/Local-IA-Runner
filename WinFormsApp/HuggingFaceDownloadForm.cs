using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace LocalAIApp
{
    public sealed class HuggingFaceDownloadForm : Form
    {
        private readonly TextBox _repositoryTextBox;
        private readonly TextBox _filenameTextBox;
        private readonly TextBox _revisionTextBox;
        private readonly Label _folderLabel;
        private readonly Label _statusLabel;
        private readonly ProgressBar _progressBar;
        private readonly Button _downloadButton;
        private readonly Button _cancelDownloadButton;
        private bool _isDownloading;

        public event Action<string, string, string>? DownloadRequested;
        public event Action? CancelRequested;

        public HuggingFaceDownloadForm(string modelsFolder)
        {
            Text = "Télécharger un modèle Hugging Face";
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(680, 510);
            Size = new Size(760, 590);
            BackColor = ThemeColors.Background;
            ForeColor = ThemeColors.TextPrimary;
            Font = new Font("Segoe UI", 9.5f);

            _repositoryTextBox = CreateTextBox("ex. bartowski/Qwen_Qwen3-0.6B-GGUF");
            _repositoryTextBox.Text = "bartowski/Qwen_Qwen3-0.6B-GGUF";
            _filenameTextBox = CreateTextBox("Nom exact du fichier .gguf");
            _filenameTextBox.Text = "Qwen3-0.6B-Q4_K_M.gguf";
            _revisionTextBox = CreateTextBox("main");
            _revisionTextBox.Text = "main";

            _folderLabel = new Label
            {
                AutoSize = false,
                Dock = DockStyle.Fill,
                Text = string.IsNullOrWhiteSpace(modelsFolder) ? "Dossier de modèles non défini" : modelsFolder,
                ForeColor = ThemeColors.TextSecondary,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft
            };
            _statusLabel = new Label
            {
                AutoSize = false,
                Dock = DockStyle.Fill,
                Text = "Prêt. Choisis un dépôt public et le nom exact du fichier GGUF.",
                ForeColor = ThemeColors.TextMuted,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft
            };
            _progressBar = new ProgressBar
            {
                Dock = DockStyle.Fill,
                Minimum = 0,
                Maximum = 1000,
                Style = ProgressBarStyle.Continuous
            };

            _downloadButton = CreateButton("Télécharger", ThemeColors.Primary, ThemeColors.PrimaryHover);
            _downloadButton.Click += (_, _) => RequestDownload();
            _cancelDownloadButton = CreateButton("Annuler le téléchargement", ThemeColors.BorderLight, ThemeColors.Border);
            _cancelDownloadButton.Enabled = false;
            _cancelDownloadButton.Click += (_, _) => RequestCancel();
            var browseButton = CreateButton("Parcourir Hugging Face…", ThemeColors.BorderLight, ThemeColors.Border);
            browseButton.Click += (_, _) => OpenHuggingFace();
            var closeButton = CreateButton("Fermer", ThemeColors.BorderLight, ThemeColors.Border);
            closeButton.Click += (_, _) => Close();

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 8,
                Padding = new Padding(20),
                BackColor = ThemeColors.Background
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var title = new Label
            {
                Dock = DockStyle.Fill,
                Text = "Télécharger un modèle",
                Font = new Font("Segoe UI Semibold", 16f),
                ForeColor = ThemeColors.TextPrimary,
                TextAlign = ContentAlignment.MiddleLeft
            };
            root.Controls.Add(title, 0, 0);
            root.Controls.Add(CreateField("Dépôt Hugging Face", _repositoryTextBox), 0, 1);
            root.Controls.Add(CreateField("Nom exact du fichier GGUF", _filenameTextBox), 0, 2);
            root.Controls.Add(CreateField("Révision (facultatif)", _revisionTextBox), 0, 3);
            root.Controls.Add(CreateField("Enregistrement dans", _folderLabel), 0, 4);
            root.Controls.Add(_progressBar, 0, 5);
            root.Controls.Add(_statusLabel, 0, 6);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = ThemeColors.Background,
                Padding = new Padding(0, 8, 0, 0)
            };
            buttons.Controls.Add(closeButton);
            buttons.Controls.Add(_cancelDownloadButton);
            buttons.Controls.Add(_downloadButton);
            buttons.Controls.Add(browseButton);
            root.Controls.Add(buttons, 0, 7);

            Controls.Add(root);
            FormClosing += (_, e) =>
            {
                if (_isDownloading && e.CloseReason == CloseReason.UserClosing)
                    CancelRequested?.Invoke();
            };
            ThemeColors.ApplyToControlTree(this);
        }

        public void SetProgress(string message, long? downloaded, long? total)
        {
            if (IsDisposed)
                return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => SetProgress(message, downloaded, total)));
                return;
            }

            _isDownloading = true;
            SetInputsEnabled(false);
            _cancelDownloadButton.Enabled = true;
            _statusLabel.Text = message;
            _statusLabel.ForeColor = ThemeColors.TextSecondary;
            if (total is > 0 && downloaded.HasValue)
            {
                _progressBar.Style = ProgressBarStyle.Continuous;
                _progressBar.Value = (int)Math.Clamp(downloaded.Value * 1000 / total.Value, 0, 1000);
            }
            else
            {
                _progressBar.Style = ProgressBarStyle.Marquee;
                _progressBar.MarqueeAnimationSpeed = 24;
            }
        }

        public void SetCompleted(string message, bool success, bool cancelled = false)
        {
            if (IsDisposed)
                return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => SetCompleted(message, success, cancelled)));
                return;
            }

            _isDownloading = false;
            SetInputsEnabled(true);
            _cancelDownloadButton.Enabled = false;
            if (_progressBar.Style == ProgressBarStyle.Marquee)
                _progressBar.MarqueeAnimationSpeed = 0;
            _progressBar.Style = ProgressBarStyle.Continuous;
            _progressBar.Value = success ? _progressBar.Maximum : 0;
            _statusLabel.Text = message;
            _statusLabel.ForeColor = success
                ? ThemeColors.Success
                : cancelled ? ThemeColors.Warning : ThemeColors.Error;
        }

        private void RequestDownload()
        {
            if (_isDownloading)
                return;

            var repository = _repositoryTextBox.Text.Trim().Trim('/');
            var filename = _filenameTextBox.Text.Trim();
            var revision = string.IsNullOrWhiteSpace(_revisionTextBox.Text)
                ? "main"
                : _revisionTextBox.Text.Trim();
            if (!Regex.IsMatch(repository,
                    @"^[A-Za-z0-9][A-Za-z0-9._-]*/[A-Za-z0-9][A-Za-z0-9._-]*$"))
            {
                SetCompleted("Saisis un dépôt public au format auteur/nom-du-dépôt.", false);
                return;
            }
            if (Path.GetFileName(filename) != filename ||
                !string.Equals(Path.GetExtension(filename), ".gguf", StringComparison.OrdinalIgnoreCase) ||
                filename.Contains("mmproj", StringComparison.OrdinalIgnoreCase))
            {
                SetCompleted("Saisis le nom exact d’un fichier de modèle .gguf (pas un mmproj).", false);
                return;
            }

            _progressBar.Value = 0;
            _progressBar.Style = ProgressBarStyle.Marquee;
            _progressBar.MarqueeAnimationSpeed = 24;
            _isDownloading = true;
            SetInputsEnabled(false);
            _cancelDownloadButton.Enabled = true;
            _statusLabel.Text = "Préparation du téléchargement…";
            _statusLabel.ForeColor = ThemeColors.TextSecondary;
            DownloadRequested?.Invoke(repository, filename, revision);
        }

        private void RequestCancel()
        {
            if (!_isDownloading)
                return;
            _cancelDownloadButton.Enabled = false;
            _statusLabel.Text = "Annulation du téléchargement…";
            _statusLabel.ForeColor = ThemeColors.Warning;
            CancelRequested?.Invoke();
        }

        private void OpenHuggingFace()
        {
            try
            {
                Process.Start(new ProcessStartInfo("https://huggingface.co/models?search=GGUF")
                {
                    UseShellExecute = true
                });
            }
            catch (Exception exception)
            {
                SetCompleted("Impossible d’ouvrir Hugging Face : " + exception.Message, false);
            }
        }

        private void SetInputsEnabled(bool enabled)
        {
            _repositoryTextBox.Enabled = enabled;
            _filenameTextBox.Enabled = enabled;
            _revisionTextBox.Enabled = enabled;
            _downloadButton.Enabled = enabled;
        }

        private static TextBox CreateTextBox(string placeholder)
        {
            return new TextBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = ThemeColors.CodeBackground,
                ForeColor = ThemeColors.TextPrimary,
                Font = new Font("Segoe UI", 10f),
                PlaceholderText = placeholder,
                Margin = new Padding(0, 5, 0, 0)
            };
        }

        private static Control CreateField(string caption, Control editor)
        {
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = ThemeColors.Background,
                Margin = new Padding(0, 0, 0, 4)
            };
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            panel.Controls.Add(new Label
            {
                Dock = DockStyle.Fill,
                Text = caption,
                ForeColor = ThemeColors.TextSecondary,
                TextAlign = ContentAlignment.MiddleLeft
            }, 0, 0);
            panel.Controls.Add(editor, 0, 1);
            return panel;
        }

        private static Button CreateButton(string text, Color background, Color hover)
        {
            var button = new Button
            {
                Text = text,
                AutoSize = true,
                MinimumSize = new Size(100, 34),
                FlatStyle = FlatStyle.Flat,
                BackColor = background,
                ForeColor = ThemeColors.TextPrimary,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Margin = new Padding(5),
                Cursor = Cursors.Hand
            };
            button.FlatAppearance.MouseOverBackColor = hover;
            button.FlatAppearance.BorderColor = ThemeColors.Border;
            return button;
        }
    }
}
