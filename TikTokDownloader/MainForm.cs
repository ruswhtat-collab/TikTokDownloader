using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace TikTokDownloader;

public sealed class MainForm : Form
{
    private readonly TextBox _urlBox = new();
    private readonly TextBox _folderBox = new();
    private readonly CheckBox _cookiesBox = new();
    private readonly CheckBox _autoEditBox = new();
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

    private string ToolsFolder => Path.Combine(AppContext.BaseDirectory, "tools");
    private string YtDlpPath => Path.Combine(ToolsFolder, "yt-dlp.exe");
    private string FfmpegPath => Path.Combine(ToolsFolder, "ffmpeg.exe");
    private string FfprobePath => Path.Combine(ToolsFolder, "ffprobe.exe");

    public MainForm()
    {
        Text = "TikTok Downloader + Auto Edit";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(820, 690);
        MinimumSize = new Size(820, 690);
        Font = new Font("Segoe UI", 10);

        BuildUi();

        _folderBox.Text = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            "TikTok Downloads");

        FormClosing += (_, _) => StopCurrentProcess();
    }

    private void BuildUi()
    {
        Controls.Add(new Label
        {
            Text = "TikTok Downloader + Auto Edit",
            Font = new Font("Segoe UI", 20, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(24, 20)
        });

        Controls.Add(new Label
        {
            Text = "Скачивает видео и при необходимости применяет лёгкий монтаж без текста.",
            AutoSize = true,
            Location = new Point(28, 62)
        });

        Controls.Add(new Label { Text = "Ссылка TikTok:", AutoSize = true, Location = new Point(28, 100) });

        _urlBox.Location = new Point(30, 125);
        _urlBox.Size = new Size(640, 28);
        Controls.Add(_urlBox);

        _pasteButton.Text = "Вставить";
        _pasteButton.Location = new Point(680, 123);
        _pasteButton.Size = new Size(110, 32);
        _pasteButton.Click += (_, _) =>
        {
            if (Clipboard.ContainsText()) _urlBox.Text = Clipboard.GetText().Trim();
        };
        Controls.Add(_pasteButton);

        Controls.Add(new Label { Text = "Папка сохранения:", AutoSize = true, Location = new Point(28, 170) });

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
        _cookiesBox.Location = new Point(30, 238);
        Controls.Add(_cookiesBox);

        _autoEditBox.Text = "Автомонтаж после скачивания (обрезка краёв + лёгкий zoom + цвет)";
        _autoEditBox.AutoSize = true;
        _autoEditBox.Checked = true;
        _autoEditBox.Location = new Point(30, 268);
        Controls.Add(_autoEditBox);

        _progressBar.Location = new Point(30, 305);
        _progressBar.Size = new Size(760, 24);
        Controls.Add(_progressBar);

        _statusLabel.Text = "Готово к работе.";
        _statusLabel.Location = new Point(30, 340);
        _statusLabel.Size = new Size(760, 25);
        Controls.Add(_statusLabel);

        _downloadButton.Text = "Скачать";
        _downloadButton.Location = new Point(30, 380);
        _downloadButton.Size = new Size(125, 38);
        _downloadButton.Click += async (_, _) => await DownloadAsync();
        Controls.Add(_downloadButton);

        _cancelButton.Text = "Отмена";
        _cancelButton.Location = new Point(165, 380);
        _cancelButton.Size = new Size(105, 38);
        _cancelButton.Enabled = false;
        _cancelButton.Click += (_, _) => CancelCurrentOperation();
        Controls.Add(_cancelButton);

        _formatsButton.Text = "Показать форматы";
        _formatsButton.Location = new Point(280, 380);
        _formatsButton.Size = new Size(160, 38);
        _formatsButton.Click += async (_, _) => await ShowFormatsAsync();
        Controls.Add(_formatsButton);

        _openFolderButton.Text = "Открыть папку";
        _openFolderButton.Location = new Point(450, 380);
        _openFolderButton.Size = new Size(145, 38);
        _openFolderButton.Click += (_, _) => OpenFolder();
        Controls.Add(_openFolderButton);

        var clearLogButton = new Button { Text = "Очистить лог", Location = new Point(605, 380), Size = new Size(125, 38) };
        clearLogButton.Click += (_, _) => _logBox.Clear();
        Controls.Add(clearLogButton);

        _logBox.Location = new Point(30, 440);
        _logBox.Size = new Size(760, 220);
        _logBox.Multiline = true;
        _logBox.ScrollBars = ScrollBars.Both;
        _logBox.ReadOnly = true;
        _logBox.WordWrap = false;
        _logBox.Font = new Font("Consolas", 9);
        Controls.Add(_logBox);
    }

    private void ChooseFolder()
    {
        using var dialog = new FolderBrowserDialog { SelectedPath = _folderBox.Text, ShowNewFolderButton = true };
        if (dialog.ShowDialog(this) == DialogResult.OK) _folderBox.Text = dialog.SelectedPath;
    }

    private void OpenFolder()
    {
        try
        {
            Directory.CreateDirectory(_folderBox.Text);
            Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = $"\"{_folderBox.Text}\"", UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void EnsureToolsExist()
    {
        var missing = new List<string>();
        if (!File.Exists(YtDlpPath)) missing.Add("tools\\yt-dlp.exe");
        if (!File.Exists(FfmpegPath)) missing.Add("tools\\ffmpeg.exe");
        if (!File.Exists(FfprobePath)) missing.Add("tools\\ffprobe.exe");
        if (missing.Count > 0)
            throw new FileNotFoundException("Отсутствуют необходимые файлы:\n" + string.Join("\n", missing) + "\n\nРаспакуй весь архив целиком.");
    }

    private async Task DownloadAsync()
    {
        var url = _urlBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(url))
        {
            MessageBox.Show(this, "Вставь ссылку TikTok.", "Нет ссылки", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var folder = _folderBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(folder))
        {
            MessageBox.Show(this, "Выбери папку сохранения.", "Нет папки", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        Directory.CreateDirectory(folder);
        BeginOperation();

        try
        {
            EnsureToolsExist();

            var filesBeforeDownload = Directory
                .EnumerateFiles(folder)
                .ToDictionary(
                    path => Path.GetFullPath(path),
                    path => File.GetLastWriteTimeUtc(path),
                    StringComparer.OrdinalIgnoreCase);

            var downloadStartedUtc = DateTime.UtcNow;
            var outputTemplate = Path.Combine(folder, "%(uploader)s - %(title).100B - %(id)s.%(ext)s");
            var arguments = new List<string>
            {
                "--no-playlist", "--windows-filenames", "--retries", "10", "--fragment-retries", "10",
                "--continue", "--no-overwrites", "--newline", "--progress",
                "--ffmpeg-location", ToolsFolder,
                "-f", "bestvideo*+bestaudio/best", "--merge-output-format", "mp4",
                "--print", "after_move:FINAL_FILE=%(filepath)s", "-o", outputTemplate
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
            var result = await RunProcessAsync(YtDlpPath, arguments, _cts!.Token, ParseProgress);
            if (result.ExitCode != 0)
                throw new InvalidOperationException($"yt-dlp завершился с кодом {result.ExitCode}. Причина показана в логе.");

            var downloadedFile = result.OutputLines
                .Where(x => x.StartsWith("FINAL_FILE=", StringComparison.Ordinal))
                .Select(x => NormalizeDownloadedPath(x["FINAL_FILE=".Length..], folder))
                .LastOrDefault(path => !string.IsNullOrWhiteSpace(path) && File.Exists(path));

            downloadedFile ??= FindDownloadedFile(folder, filesBeforeDownload, downloadStartedUtc);

            string finalFile = downloadedFile ?? "";
            if (_autoEditBox.Checked)
            {
                if (string.IsNullOrWhiteSpace(downloadedFile) || !File.Exists(downloadedFile))
                    throw new FileNotFoundException("Видео скачано, но программа не смогла определить путь к файлу для автомонтажа.");

                finalFile = await ApplyAutoEditAsync(downloadedFile, _cts.Token);
            }

            SetProgress(100);
            SetStatus(_autoEditBox.Checked ? "Готово. Монтаж применён." : "Готово. Видео сохранено.");
            MessageBox.Show(this, $"Готовый файл:\n{finalFile}", "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
            MessageBox.Show(this, ex.Message + "\n\nСмотри полный текст ошибки в нижнем окне.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { EndOperation(); }
    }

    private static string NormalizeDownloadedPath(string rawPath, string folder)
    {
        var path = rawPath.Trim().Trim('"');
        if (string.IsNullOrWhiteSpace(path)) return "";
        if (!Path.IsPathRooted(path)) path = Path.Combine(folder, path);

        try { return Path.GetFullPath(path); }
        catch { return path; }
    }

    private static string? FindDownloadedFile(
        string folder,
        IReadOnlyDictionary<string, DateTime> filesBeforeDownload,
        DateTime downloadStartedUtc)
    {
        var mediaExtensions = new HashSet<string>(
            new[] { ".mp4", ".mkv", ".webm", ".mov", ".m4v" },
            StringComparer.OrdinalIgnoreCase);

        return Directory
            .EnumerateFiles(folder)
            .Where(path => mediaExtensions.Contains(Path.GetExtension(path)))
            .Select(path => new FileInfo(path))
            .Where(file =>
            {
                var fullPath = Path.GetFullPath(file.FullName);
                if (!filesBeforeDownload.TryGetValue(fullPath, out var previousWriteTime)) return true;
                return file.LastWriteTimeUtc > previousWriteTime
                       || file.LastWriteTimeUtc >= downloadStartedUtc.AddSeconds(-3);
            })
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .ThenByDescending(file => file.Length)
            .Select(file => file.FullName)
            .FirstOrDefault();
    }

    private static string GetUniqueOutputPath(string directory, string baseName)
    {
        var candidate = Path.Combine(directory, baseName + "_EDITED.mp4");
        if (!File.Exists(candidate))
            return candidate;

        for (var index = 2; index < 10_000; index++)
        {
            candidate = Path.Combine(directory, $"{baseName}_EDITED_{index}.mp4");
            if (!File.Exists(candidate))
                return candidate;
        }

        throw new IOException("Не удалось подобрать свободное имя для обработанного файла.");
    }

    private async Task<string> ApplyAutoEditAsync(string inputFile, CancellationToken token)
    {
        SetStatus("Применяю автомонтаж...");
        SetProgress(0);
        AppendLog("");
        AppendLog("Starting auto edit...");

        var durationResult = await RunProcessAsync(FfprobePath,
            new[] { "-v", "error", "-show_entries", "format=duration", "-of", "default=noprint_wrappers=1:nokey=1", inputFile }, token);
        if (durationResult.ExitCode != 0 || !double.TryParse(durationResult.OutputLines.LastOrDefault(), NumberStyles.Float, CultureInfo.InvariantCulture, out var duration))
            throw new InvalidOperationException("Не удалось определить длительность видео.");

        var trim = duration > 2.0 ? 0.25 : 0.05;
        var editedDuration = Math.Max(0.5, duration - trim * 2);
        var directory = Path.GetDirectoryName(inputFile)!;
        var name = Path.GetFileNameWithoutExtension(inputFile);
        var outputFile = GetUniqueOutputPath(directory, name);

        // FFmpeg записывает сразу в новый итоговый файл. Переименования через
        // File.Move нет, а уникальное имя исключает конфликт с уже открытым файлом.
        var filter = "scale=iw*1.03:ih*1.03,crop=iw/1.03:ih/1.03,eq=contrast=1.035:saturation=1.06:brightness=0.008";
        var args = new List<string>
        {
            "-y", "-ss", trim.ToString("0.###", CultureInfo.InvariantCulture), "-i", inputFile,
            "-t", editedDuration.ToString("0.###", CultureInfo.InvariantCulture),
            "-vf", filter,
            "-c:v", "libx264", "-preset", "veryfast", "-crf", "18", "-pix_fmt", "yuv420p",
            "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart", outputFile
        };

        var result = await RunProcessAsync(FfmpegPath, args, token);
        if (result.ExitCode != 0 || !File.Exists(outputFile))
            throw new InvalidOperationException($"FFmpeg завершился с кодом {result.ExitCode}. Причина показана в логе.");

        AppendLog($"Edited file: {outputFile}");
        return outputFile;
    }

    private async Task ShowFormatsAsync()
    {
        var url = _urlBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(url))
        {
            MessageBox.Show(this, "Вставь ссылку TikTok.", "Нет ссылки", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        BeginOperation();
        try
        {
            EnsureToolsExist();
            var arguments = new List<string> { "--no-playlist", "--newline", "-F" };
            if (_cookiesBox.Checked) { arguments.Add("--cookies-from-browser"); arguments.Add("chrome"); }
            arguments.Add(url);
            AppendLog("");
            AppendLog("Available formats:");
            SetStatus("Получаю список форматов...");
            var result = await RunProcessAsync(YtDlpPath, arguments, _cts!.Token);
            if (result.ExitCode != 0) throw new InvalidOperationException($"yt-dlp завершился с кодом {result.ExitCode}.");
            SetStatus("Список форматов показан в логе.");
        }
        catch (OperationCanceledException) { SetStatus("Операция отменена."); }
        catch (Exception ex)
        {
            SetStatus("Ошибка.");
            AppendLog($"ERROR: {ex}");
            MessageBox.Show(this, ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { EndOperation(); }
    }

    private sealed record ProcessResult(int ExitCode, List<string> OutputLines);

    private async Task<ProcessResult> RunProcessAsync(string executable, IReadOnlyList<string> arguments, CancellationToken token, Action<string>? stdoutHandler = null)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executable, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
            WorkingDirectory = AppContext.BaseDirectory
        };
        foreach (var argument in arguments) startInfo.ArgumentList.Add(argument);

        var lines = new List<string>();
        var lineLock = new object();
        _process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        _process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            lock (lineLock) lines.Add(e.Data);
            AppendLog(e.Data);
            stdoutHandler?.Invoke(e.Data);
        };
        _process.ErrorDataReceived += (_, e) => { if (e.Data is not null) AppendLog(e.Data); };

        if (!_process.Start()) throw new InvalidOperationException($"Не удалось запустить {Path.GetFileName(executable)}.");
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
        using var registration = token.Register(StopCurrentProcess);
        await _process.WaitForExitAsync(token);
        _process.WaitForExit();
        var exitCode = _process.ExitCode;
        _process.Dispose();
        _process = null;
        lock (lineLock) return new ProcessResult(exitCode, new List<string>(lines));
    }

    private void ParseProgress(string line)
    {
        var match = Regex.Match(line, @"\[download\]\s+(\d+(?:\.\d+)?)%");
        if (!match.Success) return;
        if (double.TryParse(match.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var value))
        {
            SetProgress((int)Math.Clamp(value, 0, 100));
            SetStatus($"Скачивание: {value:0.0}%");
        }
    }

    private void BeginOperation()
    {
        _cts = new CancellationTokenSource();
        _downloadButton.Enabled = false; _formatsButton.Enabled = false; _cancelButton.Enabled = true;
        _pasteButton.Enabled = false; _folderButton.Enabled = false; _autoEditBox.Enabled = false;
        SetProgress(0);
    }

    private void EndOperation()
    {
        _cts?.Dispose(); _cts = null;
        _downloadButton.Enabled = true; _formatsButton.Enabled = true; _cancelButton.Enabled = false;
        _pasteButton.Enabled = true; _folderButton.Enabled = true; _autoEditBox.Enabled = true;
    }

    private void CancelCurrentOperation() { _cts?.Cancel(); StopCurrentProcess(); }
    private void StopCurrentProcess()
    {
        try { if (_process is { HasExited: false }) _process.Kill(true); } catch { }
    }

    private void SetStatus(string text)
    {
        if (InvokeRequired) { BeginInvoke(() => SetStatus(text)); return; }
        _statusLabel.Text = text;
    }

    private void SetProgress(int value)
    {
        if (InvokeRequired) { BeginInvoke(() => SetProgress(value)); return; }
        _progressBar.Value = Math.Clamp(value, 0, 100);
    }

    private void AppendLog(string text)
    {
        if (InvokeRequired) { BeginInvoke(() => AppendLog(text)); return; }
        _logBox.AppendText(text + Environment.NewLine);
        _logBox.SelectionStart = _logBox.TextLength;
        _logBox.ScrollToCaret();
    }
}
