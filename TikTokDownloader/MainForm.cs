using System.Diagnostics;
using System.Text.RegularExpressions;

namespace TikTokDownloader;

public sealed class MainForm : Form
{
    private readonly TextBox _urlBox = new();
    private readonly TextBox _folderBox = new();
    private readonly CheckBox _cookiesBox = new();
    private readonly CheckBox _autoEditBox = new();
    private readonly ComboBox _presetBox = new();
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
    private string? _downloadedFilePath;

    private string ToolsFolder => Path.Combine(AppContext.BaseDirectory, "tools");

    private string YtDlpPath => Path.Combine(ToolsFolder, "yt-dlp.exe");

    private string FfmpegPath => Path.Combine(ToolsFolder, "ffmpeg.exe");

    public MainForm()
    {
        Text = "TikTok Downloader";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(820, 700);
        MinimumSize = new Size(820, 700);
        Font = new Font("Segoe UI", 10);

        BuildUi();

        _folderBox.Text = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            "TikTok Downloads");

        FormClosing += (_, _) => StopCurrentProcess();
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
            Text = "Скачивает видео TikTok в максимальном качестве и объединяет звук через FFmpeg.",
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

        _autoEditBox.Text = "Автоматическая обработка после скачивания";
        _autoEditBox.AutoSize = true;
        _autoEditBox.Checked = true;
        _autoEditBox.Location = new Point(285, 240);
        Controls.Add(_autoEditBox);

        _presetBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _presetBox.Items.AddRange(new object[] { "Natural", "Cinematic", "Vivid" });
        _presetBox.SelectedIndex = 0;
        _presetBox.Location = new Point(620, 236);
        _presetBox.Size = new Size(170, 30);
        Controls.Add(_presetBox);

        _progressBar.Location = new Point(30, 285);
        _progressBar.Size = new Size(760, 24);
        Controls.Add(_progressBar);

        _statusLabel.Text = "Готово к работе.";
        _statusLabel.Location = new Point(30, 320);
        _statusLabel.Size = new Size(760, 25);
        Controls.Add(_statusLabel);

        _downloadButton.Text = "Скачать";
        _downloadButton.Location = new Point(30, 360);
        _downloadButton.Size = new Size(125, 38);
        _downloadButton.Click += async (_, _) => await DownloadAsync();
        Controls.Add(_downloadButton);

        _cancelButton.Text = "Отмена";
        _cancelButton.Location = new Point(165, 360);
        _cancelButton.Size = new Size(105, 38);
        _cancelButton.Enabled = false;
        _cancelButton.Click += (_, _) => CancelCurrentOperation();
        Controls.Add(_cancelButton);

        _formatsButton.Text = "Показать форматы";
        _formatsButton.Location = new Point(280, 360);
        _formatsButton.Size = new Size(160, 38);
        _formatsButton.Click += async (_, _) => await ShowFormatsAsync();
        Controls.Add(_formatsButton);

        _openFolderButton.Text = "Открыть папку";
        _openFolderButton.Location = new Point(450, 360);
        _openFolderButton.Size = new Size(145, 38);
        _openFolderButton.Click += (_, _) => OpenFolder();
        Controls.Add(_openFolderButton);

        var clearLogButton = new Button
        {
            Text = "Очистить лог",
            Location = new Point(605, 360),
            Size = new Size(125, 38)
        };
        clearLogButton.Click += (_, _) => _logBox.Clear();
        Controls.Add(clearLogButton);

        _logBox.Location = new Point(30, 420);
        _logBox.Size = new Size(760, 245);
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

    private void EnsureToolsExist()
    {
        var missing = new List<string>();
        if (!File.Exists(YtDlpPath)) missing.Add("tools\\yt-dlp.exe");
        if (!File.Exists(FfmpegPath)) missing.Add("tools\\ffmpeg.exe");

        if (missing.Count > 0)
        {
            throw new FileNotFoundException(
                "В папке приложения отсутствуют необходимые файлы:\n" +
                string.Join("\n", missing) +
                "\n\nРаспакуй весь архив TikTokDownloader-Windows, а не запускай EXE отдельно.");
        }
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
        _downloadedFilePath = null;
        BeginOperation();

        try
        {
            EnsureToolsExist();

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
                "--ffmpeg-location", ToolsFolder,
                "-f", "bestvideo*+bestaudio/best",
                "--merge-output-format", "mp4",
                "--print", "after_move:__DOWNLOADED_FILE__%(filepath)s",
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

            string completionMessage;
            if (_autoEditBox.Checked && !string.IsNullOrWhiteSpace(_downloadedFilePath))
            {
                SetProgress(0);
                SetStatus("Обрабатываю видео...");
                var editedPath = await AutoEditAsync(_downloadedFilePath, _presetBox.SelectedItem?.ToString() ?? "Natural", _cts.Token);
                completionMessage = $"Исходник и обработанная версия сохранены в:\n{folder}\n\nОбработанный файл:\n{Path.GetFileName(editedPath)}";
            }
            else
            {
                completionMessage = $"Видео сохранено в:\n{folder}";
            }

            SetProgress(100);
            SetStatus("Готово.");
            MessageBox.Show(this, completionMessage, "Готово",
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


    private async Task<string> AutoEditAsync(string inputPath, string preset, CancellationToken token)
    {
        if (!File.Exists(inputPath))
            throw new FileNotFoundException("Скачанный файл не найден для обработки.", inputPath);

        var directory = Path.GetDirectoryName(inputPath) ?? throw new InvalidOperationException("Не удалось определить папку видео.");
        var name = Path.GetFileNameWithoutExtension(inputPath);
        var outputPath = Path.Combine(directory, $"{name}_EDITED.mp4");

        var filter = preset switch
        {
            "Cinematic" => "trim=start=0.3,setpts=PTS-STARTPTS,crop=iw*0.96:ih*0.96,scale=trunc(iw/0.96/2)*2:trunc(ih/0.96/2)*2,eq=contrast=1.06:saturation=0.94:brightness=-0.01,unsharp=5:5:0.35:5:5:0.0",
            "Vivid" => "trim=start=0.3,setpts=PTS-STARTPTS,crop=iw*0.97:ih*0.97,scale=trunc(iw/0.97/2)*2:trunc(ih/0.97/2)*2,eq=contrast=1.05:saturation=1.10:brightness=0.01,unsharp=5:5:0.30:5:5:0.0",
            _ => "trim=start=0.3,setpts=PTS-STARTPTS,crop=iw*0.98:ih*0.98,scale=trunc(iw/0.98/2)*2:trunc(ih/0.98/2)*2,eq=contrast=1.02:saturation=1.03,unsharp=5:5:0.20:5:5:0.0"
        };

        var arguments = new List<string>
        {
            "-y",
            "-i", inputPath,
            "-vf", filter,
            "-af", "atrim=start=0.3,asetpts=PTS-STARTPTS",
            "-c:v", "libx264",
            "-preset", "veryfast",
            "-crf", "18",
            "-pix_fmt", "yuv420p",
            "-c:a", "aac",
            "-b:a", "192k",
            "-movflags", "+faststart",
            outputPath
        };

        AppendLog("");
        AppendLog($"Auto edit preset: {preset}");
        var exitCode = await RunExternalProcessAsync(FfmpegPath, arguments, token, line => AppendLog(line));
        if (exitCode != 0)
            throw new InvalidOperationException($"FFmpeg завершился с кодом {exitCode}. Причина показана в логе.");

        return outputPath;
    }

    private async Task<int> RunExternalProcessAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        CancellationToken token,
        Action<string> onOutput)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = AppContext.BaseDirectory
        };

        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        _process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        _process.OutputDataReceived += (_, e) => { if (e.Data is not null) onOutput(e.Data); };
        _process.ErrorDataReceived += (_, e) => { if (e.Data is not null) onOutput(e.Data); };

        if (!_process.Start())
            throw new InvalidOperationException($"Не удалось запустить {Path.GetFileName(fileName)}.");

        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();

        using var registration = token.Register(StopCurrentProcess);
        await _process.WaitForExitAsync(token);
        var exitCode = _process.ExitCode;
        _process.Dispose();
        _process = null;
        return exitCode;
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
            EnsureToolsExist();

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
            WorkingDirectory = AppContext.BaseDirectory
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
                if (e.Data.StartsWith("__DOWNLOADED_FILE__", StringComparison.Ordinal))
                {
                    _downloadedFilePath = e.Data["__DOWNLOADED_FILE__".Length..].Trim();
                    AppendLog($"Downloaded file: {_downloadedFilePath}");
                }
                else
                {
                    AppendLog(e.Data);
                    ParseProgress(e.Data);
                }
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
        _autoEditBox.Enabled = false;
        _presetBox.Enabled = false;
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
        _autoEditBox.Enabled = true;
        _presetBox.Enabled = true;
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
