using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;

namespace TikTokDownloader;

public sealed class MainForm : Form
{
    private readonly TextBox _urlBox = new();
    private readonly TextBox _folderBox = new();
    private readonly CheckBox _cookiesBox = new();
    private readonly Button _downloadButton = new();
    private readonly Button _cancelButton = new();
    private readonly Button _pasteButton = new();
    private readonly Button _folderButton = new();
    private readonly Button _openFolderButton = new();
    private readonly Button _formatsButton = new();
    private readonly ProgressBar _progressBar = new();
    private readonly Label _statusLabel = new();
    private readonly TextBox _logBox = new();

    private CancellationTokenSource? _cts;
    private Process? _process;

    private static readonly HttpClient Http = CreateHttpClient();

    private string AppDataFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TikTokDownloader");

    private string YtDlpPath => Path.Combine(AppDataFolder, "yt-dlp.exe");

    public MainForm()
    {
        Text = "TikTok Downloader";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(820, 650);
        MinimumSize = new Size(820, 650);
        Font = new Font("Segoe UI", 10);

        BuildUi();

        _folderBox.Text = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            "TikTok Downloads");

        FormClosing += (_, _) => StopCurrentProcess();
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(10)
        };
        client.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue("TikTokDownloader", "1.0"));
        client.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue("(Windows)"));
        return client;
    }

    private void BuildUi()
    {
        var title = new Label
        {
            Text = "TikTok Downloader",
            Font = new Font("Segoe UI", 20, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(24, 20)
        };
        Controls.Add(title);

        var subtitle = new Label
        {
            Text = "Скачивает лучшее доступное цельное MP4-видео без необходимости FFmpeg.",
            AutoSize = true,
            Location = new Point(28, 62)
        };
        Controls.Add(subtitle);

        Controls.Add(new Label
        {
            Text = "Ссылка TikTok:",
            AutoSize = true,
            Location = new Point(28, 100)
        });

        _urlBox.Location = new Point(30, 125);
        _urlBox.Size = new Size(640, 28);
        Controls.Add(_urlBox);

        _pasteButton.Text = "Вставить";
        _pasteButton.Location = new Point(680, 123);
        _pasteButton.Size = new Size(110, 32);
        _pasteButton.Click += (_, _) =>
        {
            if (Clipboard.ContainsText())
                _urlBox.Text = Clipboard.GetText().Trim();
        };
        Controls.Add(_pasteButton);

        Controls.Add(new Label
        {
            Text = "Папка сохранения:",
            AutoSize = true,
            Location = new Point(28, 170)
        });

        _folderBox.Location = new Point(30, 195);
        _folderBox.Size = new Size(640, 28);
        Controls.Add(_folderBox);

        _folderButton.Text = "Выбрать";
        _folderButton.Location = new Point(680, 193);
        _folderButton.Size = new Size(110, 32);
        _folderButton.Click += (_, _) => ChooseFolder();
        Controls.Add(_folderButton);

        _cookiesBox.Text = "Использовать cookies из Chrome";
        _cookiesBox.AutoSize = true;
        _cookiesBox.Location = new Point(30, 240);
        Controls.Add(_cookiesBox);

        _progressBar.Location = new Point(30, 275);
        _progressBar.Size = new Size(760, 24);
        Controls.Add(_progressBar);

        _statusLabel.Text = "Готово к работе.";
        _statusLabel.Location = new Point(30, 310);
        _statusLabel.Size = new Size(760, 25);
        Controls.Add(_statusLabel);

        _downloadButton.Text = "Скачать";
        _downloadButton.Location = new Point(30, 350);
        _downloadButton.Size = new Size(125, 38);
        _downloadButton.Click += async (_, _) => await DownloadAsync();
        Controls.Add(_downloadButton);

        _cancelButton.Text = "Отмена";
        _cancelButton.Location = new Point(165, 350);
        _cancelButton.Size = new Size(105, 38);
        _cancelButton.Enabled = false;
        _cancelButton.Click += (_, _) => CancelCurrentOperation();
        Controls.Add(_cancelButton);

        _formatsButton.Text = "Показать форматы";
        _formatsButton.Location = new Point(280, 350);
        _formatsButton.Size = new Size(160, 38);
        _formatsButton.Click += async (_, _) => await ShowFormatsAsync();
        Controls.Add(_formatsButton);

        _openFolderButton.Text = "Открыть папку";
        _openFolderButton.Location = new Point(450, 350);
        _openFolderButton.Size = new Size(145, 38);
        _openFolderButton.Click += (_, _) => OpenFolder();
        Controls.Add(_openFolderButton);

        var clearLogButton = new Button
        {
            Text = "Очистить лог",
            Location = new Point(605, 350),
            Size = new Size(125, 38)
        };
        clearLogButton.Click += (_, _) => _logBox.Clear();
        Controls.Add(clearLogButton);

        _logBox.Location = new Point(30, 410);
        _logBox.Size = new Size(760, 210);
        _logBox.Multiline = true;
        _logBox.ScrollBars = ScrollBars.Both;
        _logBox.ReadOnly = true;
        _logBox.WordWrap = false;
        _logBox.Font = new Font("Consolas", 9);
        Controls.Add(_logBox);
    }

    private void ChooseFolder()
    {
        using var dialog = new FolderBrowserDialog
        {
            SelectedPath = _folderBox.Text,
            ShowNewFolderButton = true
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
            _folderBox.Text = dialog.SelectedPath;
    }

    private void OpenFolder()
    {
        try
        {
            Directory.CreateDirectory(_folderBox.Text);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{_folderBox.Text}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Ошибка",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task EnsureYtDlpAsync(CancellationToken token)
    {
        Directory.CreateDirectory(AppDataFolder);

        if (File.Exists(YtDlpPath) && new FileInfo(YtDlpPath).Length > 1_000_000)
            return;

        SetStatus("Первый запуск: скачиваю официальный yt-dlp.exe...");
        AppendLog("Downloading yt-dlp.exe from GitHub...");

        const string url =
            "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe";

        var tempPath = YtDlpPath + ".download";
        if (File.Exists(tempPath))
            File.Delete(tempPath);

        using var response = await Http.GetAsync(
            url,
            HttpCompletionOption.ResponseHeadersRead,
            token);

        response.EnsureSuccessStatusCode();

        var total = response.Content.Headers.ContentLength;
        await using var input = await response.Content.ReadAsStreamAsync(token);
        await using var output = new FileStream(
            tempPath,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            81920,
            true);

        var buffer = new byte[81920];
        long downloaded = 0;

        while (true)
        {
            var read = await input.ReadAsync(buffer, token);
            if (read == 0)
                break;

            await output.WriteAsync(buffer.AsMemory(0, read), token);
            downloaded += read;

            if (total is > 0)
            {
                var percent = (int)Math.Clamp(downloaded * 100 / total.Value, 0, 100);
                SetProgress(percent);
                SetStatus($"Скачиваю yt-dlp: {percent}%");
            }
        }

        await output.FlushAsync(token);

        if (new FileInfo(tempPath).Length < 1_000_000)
            throw new InvalidOperationException(
                "Файл yt-dlp скачался некорректно или был заблокирован антивирусом.");

        File.Move(tempPath, YtDlpPath, true);
        AppendLog($"yt-dlp saved to: {YtDlpPath}");
        SetProgress(0);
    }

    private async Task DownloadAsync()
    {
        var url = _urlBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(url))
        {
            MessageBox.Show(this, "Вставь ссылку TikTok.", "Нет ссылки",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var folder = _folderBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(folder))
        {
            MessageBox.Show(this, "Выбери папку сохранения.", "Нет папки",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        Directory.CreateDirectory(folder);
        BeginOperation();

        try
        {
            await EnsureYtDlpAsync(_cts!.Token);

            var outputTemplate = Path.Combine(
                folder,
                "%(uploader)s - %(title).100B - %(id)s.%(ext)s");

            var arguments = new List<string>
            {
                "--no-playlist",
                "--windows-filenames",
                "--retries", "10",
                "--fragment-retries", "10",
                "--continue",
                "--no-overwrites",
                "--newline",
                "--progress",
                "-S", "res,fps,br",
                "-f", "best[ext=mp4]/best",
                "-o", outputTemplate
            };

            if (_cookiesBox.Checked)
            {
                arguments.Add("--cookies-from-browser");
                arguments.Add("chrome");
            }

            arguments.Add(url);

            SetStatus("Скачиваю видео...");
            AppendLog("");
            AppendLog("Starting yt-dlp...");

            var exitCode = await RunProcessAsync(arguments, _cts.Token);

            if (exitCode != 0)
                throw new InvalidOperationException(
                    $"yt-dlp завершился с кодом {exitCode}. Полная причина показана в логе.");

            SetProgress(100);
            SetStatus("Готово. Видео сохранено.");
            MessageBox.Show(this, $"Видео сохранено в:\n{folder}", "Готово",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (OperationCanceledException)
        {
            SetStatus("Операция отменена.");
            AppendLog("Cancelled.");
        }
        catch (Exception ex)
        {
            SetStatus("Ошибка.");
            AppendLog($"ERROR: {ex}");
            MessageBox.Show(this,
                ex.Message + "\n\nСмотри полный текст ошибки в нижнем окне.",
                "Ошибка скачивания",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            EndOperation();
        }
    }

    private async Task ShowFormatsAsync()
    {
        var url = _urlBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(url))
        {
            MessageBox.Show(this, "Вставь ссылку TikTok.", "Нет ссылки",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        BeginOperation();

        try
        {
            await EnsureYtDlpAsync(_cts!.Token);

            var arguments = new List<string>
            {
                "--no-playlist",
                "--newline",
                "-F"
            };

            if (_cookiesBox.Checked)
            {
                arguments.Add("--cookies-from-browser");
                arguments.Add("chrome");
            }

            arguments.Add(url);

            AppendLog("");
            AppendLog("Available formats:");
            SetStatus("Получаю список форматов...");

            var exitCode = await RunProcessAsync(arguments, _cts.Token);
            if (exitCode != 0)
                throw new InvalidOperationException(
                    $"yt-dlp завершился с кодом {exitCode}. Причина показана в логе.");

            SetStatus("Список форматов показан в логе.");
        }
        catch (OperationCanceledException)
        {
            SetStatus("Операция отменена.");
        }
        catch (Exception ex)
        {
            SetStatus("Ошибка.");
            AppendLog($"ERROR: {ex}");
            MessageBox.Show(this, ex.Message, "Ошибка",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            EndOperation();
        }
    }

    private async Task<int> RunProcessAsync(
        IReadOnlyList<string> arguments,
        CancellationToken token)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = YtDlpPath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = AppDataFolder
        };

        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        _process = new Process
        {
            StartInfo = startInfo,
            EnableRaisingEvents = true
        };

        _process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                AppendLog(e.Data);
                ParseProgress(e.Data);
            }
        };

        _process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null)
                AppendLog(e.Data);
        };

        if (!_process.Start())
            throw new InvalidOperationException("Не удалось запустить yt-dlp.");

        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();

        using var registration = token.Register(StopCurrentProcess);
        await _process.WaitForExitAsync(token);

        var exitCode = _process.ExitCode;
        _process.Dispose();
        _process = null;
        return exitCode;
    }

    private void ParseProgress(string line)
    {
        var match = Regex.Match(line, @"\[download\]\s+(\d+(?:\.\d+)?)%");
        if (!match.Success)
            return;

        if (double.TryParse(
                match.Groups[1].Value,
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture,
                out var value))
        {
            SetProgress((int)Math.Clamp(value, 0, 100));
            SetStatus($"Скачивание: {value:0.0}%");
        }
    }

    private void BeginOperation()
    {
        _cts = new CancellationTokenSource();
        _downloadButton.Enabled = false;
        _formatsButton.Enabled = false;
        _cancelButton.Enabled = true;
        _pasteButton.Enabled = false;
        _folderButton.Enabled = false;
        SetProgress(0);
    }

    private void EndOperation()
    {
        _cts?.Dispose();
        _cts = null;

        _downloadButton.Enabled = true;
        _formatsButton.Enabled = true;
        _cancelButton.Enabled = false;
        _pasteButton.Enabled = true;
        _folderButton.Enabled = true;
    }

    private void CancelCurrentOperation()
    {
        _cts?.Cancel();
        StopCurrentProcess();
    }

    private void StopCurrentProcess()
    {
        try
        {
            if (_process is { HasExited: false })
                _process.Kill(true);
        }
        catch
        {
            // Ignore process termination errors.
        }
    }

    private void SetStatus(string text)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => SetStatus(text));
            return;
        }

        _statusLabel.Text = text;
    }

    private void SetProgress(int value)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => SetProgress(value));
            return;
        }

        _progressBar.Value = Math.Clamp(value, 0, 100);
    }

    private void AppendLog(string text)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => AppendLog(text));
            return;
        }

        _logBox.AppendText(text + Environment.NewLine);
        _logBox.SelectionStart = _logBox.TextLength;
        _logBox.ScrollToCaret();
    }
}
