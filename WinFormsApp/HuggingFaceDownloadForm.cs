using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Newtonsoft.Json.Linq;

namespace LocalAIApp
{
    public sealed class HuggingFaceDownloadForm : Form
    {
        private static readonly HttpClient DnsResolverClient = new() { Timeout = TimeSpan.FromSeconds(8) };
        private static readonly HttpClient HubClient = CreateHubClient();

        private readonly TabControl _tabs;
        private readonly TextBox _searchTextBox;
        private readonly Button _searchButton;
        private readonly ListBox _modelList;
        private readonly ComboBox _fileComboBox;
        private readonly Label _selectedModelLabel;
        private readonly Label _catalogStatusLabel;
        private readonly TextBox _repositoryTextBox;
        private readonly TextBox _filenameTextBox;
        private readonly TextBox _revisionTextBox;
        private readonly Label _folderLabel;
        private readonly Label _statusLabel;
        private readonly ProgressBar _progressBar;
        private readonly Button _downloadButton;
        private readonly Button _cancelDownloadButton;
        private readonly Button _browseButton;
        private CancellationTokenSource? _catalogRequest;
        private CancellationTokenSource? _fileRequest;
        private CancellationTokenSource? _sizeRequest;
        private bool _isDownloading;
        private bool _isCatalogBusy;

        public event Action<string, string, string>? DownloadRequested;
        public event Action? CancelRequested;

        public HuggingFaceDownloadForm(string modelsFolder)
        {
            Text = "Catalogue de modèles Hugging Face — Local IA Runner";
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            MinimumSize = new Size(800, 620);
            Size = new Size(980, 740);
            BackColor = ThemeColors.Background;
            ForeColor = ThemeColors.TextPrimary;
            Font = new Font("Segoe UI", 9.5f);

            _searchTextBox = CreateTextBox("Rechercher un modèle (ex. Qwen, Llama, Mistral)…");
            _searchButton = CreateButton("Rechercher", ThemeColors.Primary, ThemeColors.PrimaryHover);
            _searchButton.Click += async (_, _) => await SearchCatalogAsync();
            _searchTextBox.KeyDown += async (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    await SearchCatalogAsync();
                }
            };

            _modelList = new ListBox
            {
                Dock = DockStyle.Fill,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 60,
                IntegralHeight = false,
                SelectionMode = SelectionMode.One,
                BorderStyle = BorderStyle.None,
                BackColor = ThemeColors.Surface,
                ForeColor = ThemeColors.TextPrimary,
                Font = new Font("Segoe UI", 9.5f)
            };
            _modelList.DrawItem += DrawCatalogModel;
            _modelList.SelectedIndexChanged += async (_, _) => await LoadSelectedModelFilesAsync();

            _fileComboBox = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = ThemeColors.CodeBackground,
                ForeColor = ThemeColors.TextPrimary,
                Font = new Font("Segoe UI", 9.5f),
                Enabled = false
            };
            _selectedModelLabel = new Label
            {
                Dock = DockStyle.Fill,
                Text = "Sélectionne un modèle pour voir ses fichiers GGUF.",
                ForeColor = ThemeColors.TextSecondary,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft
            };
            _catalogStatusLabel = new Label
            {
                Dock = DockStyle.Fill,
                Text = "Chargement du catalogue public…",
                ForeColor = ThemeColors.TextMuted,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft
            };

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
                Text = "Les modèles téléchargés seront enregistrés dans ce dossier.",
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

            _downloadButton = CreateButton("Télécharger le GGUF sélectionné", ThemeColors.Primary, ThemeColors.PrimaryHover);
            _downloadButton.Click += (_, _) => RequestDownload();
            _cancelDownloadButton = CreateButton("Annuler", ThemeColors.BorderLight, ThemeColors.Border);
            _cancelDownloadButton.Enabled = false;
            _cancelDownloadButton.Click += (_, _) => RequestCancel();
            _browseButton = CreateButton("Ouvrir le site", ThemeColors.BorderLight, ThemeColors.Border);
            _browseButton.Click += (_, _) => OpenHuggingFace();
            var closeButton = CreateButton("Fermer", ThemeColors.BorderLight, ThemeColors.Border);
            closeButton.Click += (_, _) => Close();

            _tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5f)
            };
            _tabs.TabPages.Add(CreateCatalogPage());
            _tabs.TabPages.Add(CreateManualPage());
            _tabs.SelectedIndexChanged += (_, _) => UpdateDownloadButtonText();

            var title = new Label
            {
                Dock = DockStyle.Fill,
                Text = "Catalogue de modèles",
                Font = new Font("Segoe UI Semibold", 17f),
                ForeColor = ThemeColors.TextPrimary,
                TextAlign = ContentAlignment.MiddleLeft
            };

            var header = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = ThemeColors.Background,
                Margin = new Padding(0)
            };
            header.RowStyles.Add(new RowStyle(SizeType.Absolute, 33));
            header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            header.Controls.Add(title, 0, 0);
            header.Controls.Add(new Label
            {
                Dock = DockStyle.Fill,
                Text = "Seuls les modèles texte compatibles s’affichent; le poids indiqué correspond au GGUF conseillé.",
                ForeColor = ThemeColors.TextMuted,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            }, 0, 1);

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 6,
                Padding = new Padding(18, 12, 18, 12),
                BackColor = ThemeColors.Background
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            root.Controls.Add(header, 0, 0);
            root.Controls.Add(_tabs, 0, 1);
            root.Controls.Add(CreateField("Dossier d’enregistrement", _folderLabel), 0, 2);
            root.Controls.Add(_progressBar, 0, 3);
            root.Controls.Add(_statusLabel, 0, 4);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = ThemeColors.Background,
                Padding = new Padding(0, 6, 0, 0)
            };
            buttons.Controls.Add(closeButton);
            buttons.Controls.Add(_cancelDownloadButton);
            buttons.Controls.Add(_downloadButton);
            buttons.Controls.Add(_browseButton);
            root.Controls.Add(buttons, 0, 5);

            Controls.Add(root);
            Shown += async (_, _) => await SearchCatalogAsync();
            FormClosing += (_, e) =>
            {
                _catalogRequest?.Cancel();
                _fileRequest?.Cancel();
                _sizeRequest?.Cancel();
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

        private TabPage CreateCatalogPage()
        {
            var page = new TabPage("Catalogue")
            {
                BackColor = ThemeColors.Background,
                ForeColor = ThemeColors.TextPrimary,
                Padding = new Padding(10)
            };
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                BackColor = ThemeColors.Background
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 108));

            var searchRow = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = ThemeColors.Background,
                Margin = new Padding(0, 2, 0, 2)
            };
            searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 128));
            searchRow.Controls.Add(_searchTextBox, 0, 0);
            searchRow.Controls.Add(_searchButton, 1, 0);

            var suggestions = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = ThemeColors.Background,
                Padding = new Padding(0, 2, 0, 0),
                Margin = new Padding(0)
            };
            suggestions.Controls.Add(new Label
            {
                Text = "Suggestions :",
                AutoSize = true,
                ForeColor = ThemeColors.TextMuted,
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = new Padding(0, 5, 10, 0)
            });
            foreach (var term in new[] { "Qwen", "Llama", "Mistral", "Gemma" })
            {
                var suggestion = CreateButton(term, ThemeColors.Surface, ThemeColors.SurfaceHover);
                suggestion.MinimumSize = new Size(76, 28);
                suggestion.Height = 28;
                suggestion.Margin = new Padding(0, 0, 8, 0);
                suggestion.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
                suggestion.Click += async (_, _) =>
                {
                    _searchTextBox.Text = term;
                    await SearchCatalogAsync();
                };
                suggestions.Controls.Add(suggestion);
            }

            var selection = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = ThemeColors.Background,
                Padding = new Padding(0, 4, 0, 0)
            };
            selection.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            selection.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            selection.Controls.Add(_selectedModelLabel, 0, 0);
            selection.Controls.Add(CreateField("Fichier GGUF (les projecteurs mmproj sont masqués)", _fileComboBox), 0, 1);

            layout.Controls.Add(searchRow, 0, 0);
            layout.Controls.Add(suggestions, 0, 1);
            var listFrame = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ThemeColors.Border,
                Padding = new Padding(1),
                Margin = new Padding(0, 3, 0, 3)
            };
            var listSurface = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ThemeColors.Surface,
                Padding = new Padding(3)
            };
            listSurface.Controls.Add(_modelList);
            listFrame.Controls.Add(listSurface);
            layout.Controls.Add(listFrame, 0, 2);
            layout.Controls.Add(_catalogStatusLabel, 0, 3);
            layout.Controls.Add(selection, 0, 4);
            page.Controls.Add(layout);
            return page;
        }

        private TabPage CreateManualPage()
        {
            var page = new TabPage("Saisie manuelle")
            {
                BackColor = ThemeColors.Background,
                ForeColor = ThemeColors.TextPrimary,
                Padding = new Padding(16)
            };
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 252,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = ThemeColors.Background
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            layout.Controls.Add(CreateField("Dépôt Hugging Face public", _repositoryTextBox), 0, 0);
            layout.Controls.Add(CreateField("Nom exact du fichier GGUF", _filenameTextBox), 0, 1);
            layout.Controls.Add(CreateField("Révision (facultatif)", _revisionTextBox), 0, 2);
            layout.Controls.Add(new Label
            {
                Dock = DockStyle.Fill,
                Text = "Le fichier est enregistré dans le dossier configuré ci-dessous. Les dépôts privés ou protégés demandant une connexion ne sont pas pris en charge.",
                ForeColor = ThemeColors.TextMuted,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft
            }, 0, 3);
            page.Controls.Add(layout);
            return page;
        }

        private async Task SearchCatalogAsync()
        {
            if (_isCatalogBusy || _isDownloading || IsDisposed)
                return;

            _catalogRequest?.Cancel();
            _catalogRequest?.Dispose();
            _sizeRequest?.Cancel();
            _sizeRequest?.Dispose();
            _fileRequest?.Cancel();
            _fileRequest?.Dispose();
            _catalogRequest = new CancellationTokenSource(TimeSpan.FromSeconds(45));
            var token = _catalogRequest.Token;
            _isCatalogBusy = true;
            _searchButton.Enabled = false;
            _modelList.Items.Clear();
            _fileComboBox.Items.Clear();
            _fileComboBox.Enabled = false;
            _selectedModelLabel.Text = "Sélectionne un modèle pour voir ses fichiers GGUF.";
            _catalogStatusLabel.Text = "Recherche dans le catalogue Hugging Face…";
            _catalogStatusLabel.ForeColor = ThemeColors.TextSecondary;

            try
            {
                var query = _searchTextBox.Text.Trim();
                var url = "https://huggingface.co/api/models?filter=gguf&sort=downloads&direction=-1&limit=24&expand%5B%5D=tags&expand%5B%5D=pipeline_tag&expand%5B%5D=downloads&expand%5B%5D=likes";
                if (!string.IsNullOrWhiteSpace(query))
                    url += "&search=" + Uri.EscapeDataString(query);

                using var response = await HubClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token);
                if (!response.IsSuccessStatusCode)
                    throw new HttpRequestException($"Hugging Face a répondu HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).");

                var json = await response.Content.ReadAsStringAsync(token);
                var models = JArray.Parse(json);
                foreach (var item in models)
                {
                    var id = item.Value<string>("id") ?? item.Value<string>("modelId");
                    if (string.IsNullOrWhiteSpace(id) || !IsValidRepository(id))
                        continue;
                    if (!IsCompatibleTextModel(item.Value<string>("pipeline_tag"), item["tags"] as JArray))
                        continue;

                    var downloads = ReadLong(item["downloads"]);
                    var likes = ReadLong(item["likes"]);
                    _modelList.Items.Add(new CatalogModel(id, downloads, likes));
                }

                _catalogStatusLabel.Text = _modelList.Items.Count == 0
                    ? "Aucun modèle texte GGUF compatible trouvé. Essaie un autre nom ou utilise la saisie manuelle."
                    : $"{_modelList.Items.Count} modèles texte compatibles · lecture du poids conseillé…";
                _catalogStatusLabel.ForeColor = ThemeColors.TextMuted;
                if (_modelList.Items.Count > 0)
                {
                    var entries = new CatalogModel[_modelList.Items.Count];
                    _modelList.Items.CopyTo(entries, 0);
                    _sizeRequest = new CancellationTokenSource(TimeSpan.FromSeconds(90));
                    _ = PopulateCatalogDetailsAsync(entries, _sizeRequest.Token);
                }
            }
            catch (OperationCanceledException)
            {
                _catalogStatusLabel.Text = "Recherche annulée ou délai de réponse dépassé.";
                _catalogStatusLabel.ForeColor = ThemeColors.Warning;
            }
            catch (Exception exception)
            {
                _catalogStatusLabel.Text = "Catalogue indisponible : " + GetNetworkError(exception);
                _catalogStatusLabel.ForeColor = ThemeColors.Error;
            }
            finally
            {
                _isCatalogBusy = false;
                _searchButton.Enabled = !_isDownloading;
            }
        }

        private async Task LoadSelectedModelFilesAsync()
        {
            if (_modelList.SelectedItem is not CatalogModel selectedModel || _isDownloading || IsDisposed)
                return;

            var repository = selectedModel.Id;

            _fileRequest?.Cancel();
            _fileRequest?.Dispose();
            _fileComboBox.Items.Clear();
            _fileComboBox.Enabled = false;
            _selectedModelLabel.Text = repository + " — chargement des fichiers…";
            _catalogStatusLabel.Text = "Lecture de la liste des fichiers du dépôt…";
            _catalogStatusLabel.ForeColor = ThemeColors.TextSecondary;

            if (selectedModel.Files is not null)
            {
                DisplayModelFiles(selectedModel);
                return;
            }

            _fileRequest = new CancellationTokenSource(TimeSpan.FromSeconds(45));
            var token = _fileRequest.Token;

            try
            {
                using var response = await HubClient.GetAsync(GetModelInfoUrl(repository), HttpCompletionOption.ResponseHeadersRead, token);
                if (!response.IsSuccessStatusCode)
                    throw new HttpRequestException($"Hugging Face a répondu HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).");

                var json = await response.Content.ReadAsStringAsync(token);
                var model = JObject.Parse(json);
                selectedModel.Files = GetDownloadableGgufFiles(model["siblings"] as JArray);
                SetRecommendedFile(selectedModel);
                selectedModel.SizeLookupComplete = true;
                DisplayModelFiles(selectedModel);
            }
            catch (OperationCanceledException)
            {
                _catalogStatusLabel.Text = "Chargement des fichiers annulé ou délai de réponse dépassé.";
                _catalogStatusLabel.ForeColor = ThemeColors.Warning;
            }
            catch (Exception exception)
            {
                _catalogStatusLabel.Text = "Impossible de lire ce dépôt : " + GetNetworkError(exception);
                _catalogStatusLabel.ForeColor = ThemeColors.Error;
            }
        }

        private void DisplayModelFiles(CatalogModel model)
        {
            _fileComboBox.Items.Clear();
            _selectedModelLabel.Text = model.Id;
            foreach (var file in model.Files ?? new List<HubFile>())
                _fileComboBox.Items.Add(file);

            if (_fileComboBox.Items.Count > 0)
            {
                _fileComboBox.SelectedIndex = FindRecommendedFileIndex(model.Files!);
                _fileComboBox.Enabled = true;
                _catalogStatusLabel.Text = $"{_fileComboBox.Items.Count} fichiers GGUF compatibles · poids indiqué pour le fichier conseillé.";
                _catalogStatusLabel.ForeColor = ThemeColors.TextMuted;
            }
            else
            {
                _catalogStatusLabel.Text = "Aucun fichier GGUF texte téléchargeable trouvé dans ce dépôt.";
                _catalogStatusLabel.ForeColor = ThemeColors.Warning;
            }
        }

        private static int FindRecommendedFileIndex(IReadOnlyList<HubFile> files)
        {
            for (var i = 0; i < files.Count; i++)
                if (files[i].Name.Contains("Q4_K_M", StringComparison.OrdinalIgnoreCase))
                    return i;
            for (var i = 0; i < files.Count; i++)
                if (files[i].Name.Contains("Q4", StringComparison.OrdinalIgnoreCase))
                    return i;
            return 0;
        }

        private void RequestDownload()
        {
            if (_isDownloading)
                return;

            string repository;
            string filename;
            string revision;
            if (_tabs.SelectedIndex == 0)
            {
                if (_modelList.SelectedItem is not CatalogModel selectedModel || _fileComboBox.SelectedItem is not HubFile selectedFile)
                {
                    SetCompleted("Choisis un modèle dans le catalogue, puis un fichier GGUF.", false);
                    return;
                }
                repository = selectedModel.Id;
                filename = selectedFile.Name;
                revision = "main";
            }
            else
            {
                repository = _repositoryTextBox.Text.Trim().Trim('/');
                filename = _filenameTextBox.Text.Trim();
                revision = string.IsNullOrWhiteSpace(_revisionTextBox.Text) ? "main" : _revisionTextBox.Text.Trim();
            }

            if (!IsValidRepository(repository))
            {
                SetCompleted("Saisis un dépôt public au format auteur/nom-du-dépôt.", false);
                return;
            }
            if (Path.GetFileName(filename) != filename ||
                !string.Equals(Path.GetExtension(filename), ".gguf", StringComparison.OrdinalIgnoreCase) ||
                filename.Contains("mmproj", StringComparison.OrdinalIgnoreCase))
            {
                SetCompleted("Choisis un fichier de modèle .gguf (pas un fichier mmproj).", false);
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
                Process.Start(new ProcessStartInfo("https://huggingface.co/models?library=gguf&sort=downloads")
                {
                    UseShellExecute = true
                });
            }
            catch (Exception exception)
            {
                SetCompleted("Impossible d’ouvrir Hugging Face : " + exception.Message, false);
            }
        }

        private void UpdateDownloadButtonText()
        {
            _downloadButton.Text = _tabs.SelectedIndex == 0 ? "Télécharger le GGUF sélectionné" : "Télécharger le fichier GGUF";
        }

        private void SetInputsEnabled(bool enabled)
        {
            _repositoryTextBox.Enabled = enabled;
            _filenameTextBox.Enabled = enabled;
            _revisionTextBox.Enabled = enabled;
            _downloadButton.Enabled = enabled;
            _searchTextBox.Enabled = enabled;
            _searchButton.Enabled = enabled && !_isCatalogBusy;
            _modelList.Enabled = enabled;
            _fileComboBox.Enabled = enabled && _fileComboBox.Items.Count > 0;
            _browseButton.Enabled = enabled;
        }

        private static HttpClient CreateHubClient()
        {
            var handler = new SocketsHttpHandler
            {
                ConnectTimeout = TimeSpan.FromSeconds(20),
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                ConnectCallback = ConnectWithDnsFallbackAsync
            };
            var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("LocalIARunner/1.0 (+https://github.com/cholletflorentin/Local-IA-Runner)");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
            return client;
        }

        private static async ValueTask<Stream> ConnectWithDnsFallbackAsync(
            SocketsHttpConnectionContext context,
            CancellationToken cancellationToken)
        {
            var endpoint = context.DnsEndPoint;
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(endpoint, cancellationToken);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (SocketException dnsError) when (
                IsDnsLookupFailure(dnsError) && IsHuggingFaceHost(endpoint.Host))
            {
                socket.Dispose();
                IPAddress[] addresses;
                try
                {
                    addresses = await ResolveHuggingFaceHostAsync(endpoint.Host, cancellationToken);
                }
                catch (Exception fallbackError) when (fallbackError is not OperationCanceledException)
                {
                    throw new HttpRequestException(
                        $"Le DNS local ne résout pas {endpoint.Host} (WinError 11001) et la résolution HTTPS de secours a échoué : {fallbackError.Message}",
                        dnsError);
                }

                Exception? lastConnectionError = null;
                foreach (var address in addresses)
                {
                    var fallbackSocket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp)
                    {
                        NoDelay = true
                    };
                    try
                    {
                        await fallbackSocket.ConnectAsync(new IPEndPoint(address, endpoint.Port), cancellationToken);
                        return new NetworkStream(fallbackSocket, ownsSocket: true);
                    }
                    catch (SocketException exception)
                    {
                        lastConnectionError = exception;
                        fallbackSocket.Dispose();
                    }
                    catch
                    {
                        fallbackSocket.Dispose();
                        throw;
                    }
                }

                throw new HttpRequestException(
                    $"Le DNS HTTPS a trouvé Hugging Face, mais la connexion à {endpoint.Host} a échoué.",
                    lastConnectionError ?? dnsError);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        private static async Task<IPAddress[]> ResolveHuggingFaceHostAsync(
            string host,
            CancellationToken cancellationToken)
        {
            var url = "https://dns.google/resolve?name=" + Uri.EscapeDataString(host) + "&type=A";
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.ParseAdd("application/dns-json");
            using var response = await DnsResolverClient.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();

            var payload = JObject.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            var answers = payload["Answer"] as JArray;
            if (answers == null)
                return Array.Empty<IPAddress>();

            return answers
                .Where(answer => answer.Value<int?>("type") is 1 or 28)
                .Select(answer => IPAddress.TryParse(answer.Value<string>("data"), out var address) ? address : null)
                .Where(address => address != null)
                .Cast<IPAddress>()
                .Distinct()
                .ToArray();
        }

        private static bool IsHuggingFaceHost(string host) =>
            string.Equals(host, "huggingface.co", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(host, "www.huggingface.co", StringComparison.OrdinalIgnoreCase);

        private static bool IsDnsLookupFailure(SocketException exception) =>
            exception.ErrorCode == 11001 || exception.SocketErrorCode == SocketError.HostNotFound ||
            exception.SocketErrorCode == SocketError.NoData;

        private void DrawCatalogModel(object? sender, DrawItemEventArgs e)
        {
            e.DrawBackground();
            if (e.Index < 0 || e.Index >= _modelList.Items.Count ||
                _modelList.Items[e.Index] is not CatalogModel model)
                return;

            var graphics = e.Graphics;
            var bounds = e.Bounds;
            var selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            var row = Rectangle.Inflate(bounds, -4, -3);
            graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var background = new SolidBrush(selected ? ThemeColors.UserBubble : ThemeColors.Surface))
                graphics.FillRectangle(background, row);
            if (selected)
            {
                using var accent = new SolidBrush(ThemeColors.Primary);
                graphics.FillRectangle(accent, row.Left, row.Top + 7, 3, Math.Max(1, row.Height - 14));
            }

            var left = row.Left + 14;
            var textWidth = Math.Max(80, row.Width - 28);
            using var modelFont = new Font(Font.FontFamily, 9.5f, FontStyle.Bold);
            using var detailFont = new Font(Font.FontFamily, 8.25f, FontStyle.Regular);
            var modelBounds = new Rectangle(left, row.Top + 8, textWidth, 21);
            TextRenderer.DrawText(graphics, model.Id, modelFont, modelBounds, ThemeColors.TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            var weightText = model.SizeLookupComplete
                ? model.RecommendedFile is { Size: > 0 } recommended
                    ? $"{FormatFileSize(recommended.Size)} · {GetQuantizationLabel(recommended.Name)} conseillé"
                    : "Poids indisponible"
                : "Lecture du poids conseillé…";
            TextRenderer.DrawText(graphics, weightText, detailFont,
                new Rectangle(left, row.Top + 31, 205, 18), ThemeColors.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            var metrics = $"{FormatCount(model.Downloads)} téléchargements   ·   {FormatCount(model.Likes)} j’aime";
            TextRenderer.DrawText(graphics, metrics, detailFont,
                new Rectangle(left + 210, row.Top + 23, Math.Max(80, row.Width - 225), 22), ThemeColors.TextSecondary,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            e.DrawFocusRectangle();
        }

        private static string GetModelInfoUrl(string repository)
        {
            var parts = repository.Split('/');
            return "https://huggingface.co/api/models/" + Uri.EscapeDataString(parts[0]) + "/" + Uri.EscapeDataString(parts[1]);
        }

        private static bool IsValidRepository(string repository) => Regex.IsMatch(repository,
            @"^[A-Za-z0-9][A-Za-z0-9._-]*/[A-Za-z0-9][A-Za-z0-9._-]*$");

        private static bool IsCompatibleTextModel(string? pipelineTag, JArray? tags)
        {
            static bool IsTextGenerationTask(string value) =>
                value.Equals("text-generation", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("text2text-generation", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("conversational", StringComparison.OrdinalIgnoreCase);

            if (!string.IsNullOrWhiteSpace(pipelineTag))
                return IsTextGenerationTask(pipelineTag);

            if (tags is null)
                return false;
            foreach (var tag in tags)
            {
                var value = tag.Value<string>();
                if (!string.IsNullOrWhiteSpace(value) && IsTextGenerationTask(value))
                    return true;
            }
            return false;
        }

        private static List<HubFile> GetDownloadableGgufFiles(JArray? siblings)
        {
            var files = new List<HubFile>();
            if (siblings is null)
                return files;

            foreach (var sibling in siblings)
            {
                var name = sibling.Value<string>("rfilename");
                if (string.IsNullOrWhiteSpace(name) || name.Contains('/') || name.Contains('\\') ||
                    !string.Equals(Path.GetExtension(name), ".gguf", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("mmproj", StringComparison.OrdinalIgnoreCase) ||
                    Regex.IsMatch(name, @"-\d{5}-of-\d{5}\.gguf$", RegexOptions.IgnoreCase))
                    continue;
                files.Add(new HubFile(name, ReadLong(sibling["size"])));
            }
            return files;
        }

        private static string GetQuantizationLabel(string filename)
        {
            var match = Regex.Match(filename, @"(?:^|[-_.])(Q\d(?:_[A-Z0-9]+)*)", RegexOptions.IgnoreCase);
            return match.Success ? match.Groups[1].Value : "fichier";
        }

        private static string FormatFileSize(long bytes) =>
            $"{(bytes / (1024d * 1024d * 1024d)).ToString("0.##")} Gio";

        private async Task PopulateCatalogDetailsAsync(CatalogModel[] models, CancellationToken cancellationToken)
        {
            using var limiter = new SemaphoreSlim(4);
            var tasks = new List<Task>(models.Length);
            foreach (var model in models)
                tasks.Add(LoadCatalogModelDetailsAsync(model, limiter, cancellationToken));

            try
            {
                await Task.WhenAll(tasks);
            }
            catch (OperationCanceledException)
            {
                if (!IsDisposed && _sizeRequest?.Token == cancellationToken)
                {
                    _catalogStatusLabel.Text = "Le délai de lecture du poids est dépassé; sélectionne un modèle pour réessayer.";
                    _catalogStatusLabel.ForeColor = ThemeColors.Warning;
                }
                return;
            }

            if (IsDisposed || cancellationToken.IsCancellationRequested)
                return;

            void UpdateCatalog()
            {
                for (var index = _modelList.Items.Count - 1; index >= 0; index--)
                    if (_modelList.Items[index] is CatalogModel model && model.Files is { Count: 0 })
                        _modelList.Items.RemoveAt(index);

                _modelList.Invalidate();
                _catalogStatusLabel.Text = _modelList.Items.Count == 0
                    ? "Aucun dépôt trouvé avec un fichier GGUF texte complet téléchargeable."
                    : $"{_modelList.Items.Count} modèles compatibles · poids affiché pour la quantification conseillée.";
                _catalogStatusLabel.ForeColor = _modelList.Items.Count == 0 ? ThemeColors.Warning : ThemeColors.TextMuted;
            }

            if (InvokeRequired)
                BeginInvoke(new Action(UpdateCatalog));
            else
                UpdateCatalog();
        }

        private async Task LoadCatalogModelDetailsAsync(CatalogModel model, SemaphoreSlim limiter, CancellationToken cancellationToken)
        {
            await limiter.WaitAsync(cancellationToken);
            try
            {
                using var response = await HubClient.GetAsync(GetModelInfoUrl(model.Id), HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    model.SizeLookupComplete = true;
                    return;
                }

                var payload = JObject.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
                model.Files = GetDownloadableGgufFiles(payload["siblings"] as JArray);
                SetRecommendedFile(model);
                model.SizeLookupComplete = true;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                model.SizeLookupComplete = true;
            }
            finally
            {
                limiter.Release();
            }
        }

        private static void SetRecommendedFile(CatalogModel model)
        {
            model.RecommendedFile = model.Files is { Count: > 0 }
                ? model.Files[FindRecommendedFileIndex(model.Files)]
                : null;
        }

        private static long ReadLong(JToken? token) => long.TryParse(token?.ToString(), out var value) ? value : 0;

        private static string FormatCount(long count) => count >= 1_000_000
            ? (count / 1_000_000d).ToString("0.#") + " M"
            : count >= 1_000 ? (count / 1_000d).ToString("0.#") + " k" : count.ToString();

        private static string GetNetworkError(Exception exception)
        {
            var messages = new List<string>();
            for (var current = exception; current != null; current = current.InnerException)
                if (!string.IsNullOrWhiteSpace(current.Message))
                    messages.Add(current.Message);
            var message = string.Join(" — ", messages.Distinct(StringComparer.OrdinalIgnoreCase));
            var baseException = exception.GetBaseException();
            if (baseException is SocketException socketException && socketException.ErrorCode == 11001)
                return "WinError 11001 : le nom d’hôte Hugging Face reste introuvable après la tentative DNS HTTPS de secours. Vérifie l’accès Internet ou le proxy. " + message;
            if (message.Contains("11001", StringComparison.OrdinalIgnoreCase))
                return "WinError 11001 : le nom d’hôte Hugging Face reste introuvable après la tentative DNS HTTPS de secours. Vérifie l’accès Internet ou le proxy. " + message;
            if (message.Contains("403", StringComparison.OrdinalIgnoreCase))
                return "accès refusé. Le dépôt peut être privé ou demander l’acceptation de sa licence.";
            return message;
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

        private sealed class CatalogModel
        {
            public string Id { get; }
            public long Downloads { get; }
            public long Likes { get; }
            public List<HubFile>? Files { get; set; }
            public HubFile? RecommendedFile { get; set; }
            public bool SizeLookupComplete { get; set; }

            public CatalogModel(string id, long downloads, long likes)
            {
                Id = id;
                Downloads = downloads;
                Likes = likes;
            }
        }

        private sealed class HubFile
        {
            public string Name { get; }

            public HubFile(string name, long size)
            {
                Name = name;
                Size = size;
            }

            public long Size { get; }

            public override string ToString()
            {
                var size = Size <= 0 ? string.Empty : " — " + (Size / (1024d * 1024d * 1024d)).ToString("0.##") + " Gio";
                return Name + size;
            }
        }
    }
}

