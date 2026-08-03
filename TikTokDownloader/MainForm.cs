using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;

namespace TikTokDownloader;

public sealed class MainForm : Form
{
    private readonly TextBox _urlBox = new();
    private readonly TextBox _folderBox = new();
    private readonly CheckBox _cookiesBox = new();
    private readonly ComboBox _editModeBox = new();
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
    private readonly SemaphoreSlim _ytDlpUpdateLock = new(1, 1);

    private string ToolsFolder => Path.Combine(AppContext.BaseDirectory, "tools");
    private string YtDlpPath => Path.Combine(ToolsFolder, "yt-dlp.exe");
    private string YtDlpUpdateMarkerPath => Path.Combine(ToolsFolder, "yt-dlp-last-check.txt");
    private const string LatestYtDlpUrl =
        "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe";
    private const string NightlyYtDlpUrl =
        "https://github.com/yt-dlp/yt-dlp-nightly-builds/releases/latest/download/yt-dlp.exe";
    private string FfmpegPath => Path.Combine(ToolsFolder, "ffmpeg.exe");
    private string FfprobePath => Path.Combine(ToolsFolder, "ffprobe.exe");

    public MainForm()
    {
        Text = "TikTok Downloader + Auto Edit";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(820, 730);
        MinimumSize = new Size(820, 730);
        Font = new Font("Segoe UI", 10);

        BuildUi();

        _folderBox.Text = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            "TikTok Downloads");

        FormClosing += (_, _) => StopCurrentProcess();
        Shown += async (_, _) => await CheckForYtDlpUpdateOnStartupAsync();
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(5)
        };
        client.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue("TikTokDownloader", "2.0"));
        client.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue("(Windows)"));
        return client;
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
            Text = "Скачивает видео и применяет выбранный режим автоматического монтажа.",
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

        Controls.Add(new Label
        {
            Text = "Режим обработки:",
            AutoSize = true,
            Location = new Point(30, 270)
        });

        _editModeBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _editModeBox.Location = new Point(175, 265);
        _editModeBox.Size = new Size(495, 28);
        _editModeBox.Items.AddRange(new object[]
        {
            "Без обработки",
            "Лёгкий монтаж (со звуком)",
            "Обратный порядок целых сцен (без звука)"
        });
        _editModeBox.SelectedIndex = 2;
        Controls.Add(_editModeBox);

        _progressBar.Location = new Point(30, 315);
        _progressBar.Size = new Size(760, 24);
        Controls.Add(_progressBar);

        _statusLabel.Text = "Готово к работе.";
        _statusLabel.Location = new Point(30, 350);
        _statusLabel.Size = new Size(760, 25);
        Controls.Add(_statusLabel);

        _downloadButton.Text = "Скачать";
        _downloadButton.Location = new Point(30, 390);
        _downloadButton.Size = new Size(125, 38);
        _downloadButton.Click += async (_, _) => await DownloadAsync();
        Controls.Add(_downloadButton);

        _cancelButton.Text = "Отмена";
        _cancelButton.Location = new Point(165, 390);
        _cancelButton.Size = new Size(105, 38);
        _cancelButton.Enabled = false;
        _cancelButton.Click += (_, _) => CancelCurrentOperation();
        Controls.Add(_cancelButton);

        _formatsButton.Text = "Показать форматы";
        _formatsButton.Location = new Point(280, 390);
        _formatsButton.Size = new Size(160, 38);
        _formatsButton.Click += async (_, _) => await ShowFormatsAsync();
        Controls.Add(_formatsButton);

        _openFolderButton.Text = "Открыть папку";
        _openFolderButton.Location = new Point(450, 390);
        _openFolderButton.Size = new Size(145, 38);
        _openFolderButton.Click += (_, _) => OpenFolder();
        Controls.Add(_openFolderButton);

        var clearLogButton = new Button { Text = "Очистить лог", Location = new Point(605, 390), Size = new Size(125, 38) };
        clearLogButton.Click += (_, _) => _logBox.Clear();
        Controls.Add(clearLogButton);

        _logBox.Location = new Point(30, 450);
        _logBox.Size = new Size(760, 250);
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

    private void EnsureMediaToolsExist()
    {
        var missing = new List<string>();
        if (!File.Exists(FfmpegPath)) missing.Add("tools\\ffmpeg.exe");
        if (!File.Exists(FfprobePath)) missing.Add("tools\\ffprobe.exe");
        if (missing.Count > 0)
            throw new FileNotFoundException(
                "Отсутствуют необходимые файлы:\n" +
                string.Join("\n", missing) +
                "\n\nРаспакуй весь архив целиком.");
    }

    private async Task CheckForYtDlpUpdateOnStartupAsync()
    {
        try
        {
            await EnsureYtDlpUpToDateAsync(CancellationToken.None, forceCheck: false);
        }
        catch (Exception ex)
        {
            AppendLog($"Не удалось проверить обновление yt-dlp: {ex.Message}");
            if (!IsValidYtDlpFile())
            {
                SetStatus("Не удалось подготовить yt-dlp.");
                MessageBox.Show(
                    this,
                    "Не удалось скачать yt-dlp. Проверь подключение к интернету и повтори запуск.\n\n" + ex.Message,
                    "Ошибка обновления",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            else
            {
                SetStatus("Готово к работе. Проверка обновления не удалась, используется текущая версия.");
            }
        }
    }

    private bool IsValidYtDlpFile()
    {
        try
        {
            return File.Exists(YtDlpPath) && new FileInfo(YtDlpPath).Length > 1_000_000;
        }
        catch
        {
            return false;
        }
    }

    private bool WasYtDlpCheckedRecently()
    {
        try
        {
            if (!File.Exists(YtDlpUpdateMarkerPath))
                return false;

            var text = File.ReadAllText(YtDlpUpdateMarkerPath).Trim();
            return DateTimeOffset.TryParse(
                       text,
                       CultureInfo.InvariantCulture,
                       DateTimeStyles.RoundtripKind,
                       out var checkedAt)
                   && DateTimeOffset.UtcNow - checkedAt < TimeSpan.FromHours(12);
        }
        catch
        {
            return false;
        }
    }

    private async Task EnsureYtDlpUpToDateAsync(
        CancellationToken token,
        bool forceCheck)
    {
        Directory.CreateDirectory(ToolsFolder);

        if (!forceCheck && IsValidYtDlpFile() && WasYtDlpCheckedRecently())
            return;

        await _ytDlpUpdateLock.WaitAsync(token);
        try
        {
            if (!forceCheck && IsValidYtDlpFile() && WasYtDlpCheckedRecently())
                return;

            var hadWorkingVersion = IsValidYtDlpFile();
            var tempPath = YtDlpPath + ".download";

            try
            {
                SetStatus(hadWorkingVersion
                    ? "Проверяю обновление yt-dlp..."
                    : "Скачиваю yt-dlp...");
                AppendLog("");
                AppendLog("Checking latest yt-dlp...");

                if (File.Exists(tempPath))
                    File.Delete(tempPath);

                using var response = await Http.GetAsync(
                    LatestYtDlpUrl,
                    HttpCompletionOption.ResponseHeadersRead,
                    token);
                response.EnsureSuccessStatusCode();

                var total = response.Content.Headers.ContentLength;
                {
                    await using var input = await response.Content.ReadAsStreamAsync(token);
                    await using var output = new FileStream(
                        tempPath,
                        FileMode.Create,
                        FileAccess.Write,
                        FileShare.None,
                        81920,
                        useAsync: true);

                    var buffer = new byte[81920];
                    long downloaded = 0;
                    while (true)
                    {
                        var read = await input.ReadAsync(buffer.AsMemory(0, buffer.Length), token);
                        if (read == 0)
                            break;

                        await output.WriteAsync(buffer.AsMemory(0, read), token);
                        downloaded += read;

                        if (total is > 0)
                        {
                            var percent = (int)Math.Clamp(downloaded * 100 / total.Value, 0, 100);
                            SetProgress(percent);
                            SetStatus($"Обновляю yt-dlp: {percent}%");
                        }
                    }

                    await output.FlushAsync(token);
                }

                if (!File.Exists(tempPath) || new FileInfo(tempPath).Length <= 1_000_000)
                    throw new InvalidOperationException(
                        "Новая версия yt-dlp скачалась некорректно или была заблокирована.");

                File.Move(tempPath, YtDlpPath, overwrite: true);
                File.WriteAllText(
                    YtDlpUpdateMarkerPath,
                    DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));

                AppendLog($"yt-dlp ready: {YtDlpPath}");
                SetProgress(0);
                SetStatus("Готово к работе.");
            }
            catch
            {
                try
                {
                    if (File.Exists(tempPath))
                        File.Delete(tempPath);
                }
                catch
                {
                    // Не мешаем обработке основной ошибки.
                }

                if (!hadWorkingVersion || !IsValidYtDlpFile())
                    throw;

                // Если сеть или GitHub временно недоступны, рабочую локальную
                // версию не удаляем и разрешаем продолжить скачивание.
                File.WriteAllText(
                    YtDlpUpdateMarkerPath,
                    DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
                AppendLog("Обновление yt-dlp не удалось. Используется текущая рабочая версия.");
                SetProgress(0);
            }
        }
        finally
        {
            _ytDlpUpdateLock.Release();
        }
    }

    private async Task DownloadAsync()
    {
        var originalUrl = _urlBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(originalUrl))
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
            EnsureMediaToolsExist();
            await EnsureYtDlpUpToDateAsync(_cts!.Token, forceCheck: false);

            var filesBeforeDownload = Directory
                .EnumerateFiles(folder)
                .ToDictionary(
                    path => Path.GetFullPath(path),
                    path => File.GetLastWriteTimeUtc(path),
                    StringComparer.OrdinalIgnoreCase);

            var downloadStartedUtc = DateTime.UtcNow;
            var normalizedUrl = NormalizeTikTokUrl(originalUrl);
            var outputTemplate = Path.Combine(folder, "%(uploader)s - %(title).100B - %(id)s.%(ext)s");

            SetStatus("Скачиваю видео...");
            AppendLog("");
            AppendLog("Starting yt-dlp...");

            var result = await TryDownloadWithFallbacksAsync(
                normalizedUrl,
                outputTemplate,
                _cts.Token);

            if (result.ExitCode != 0)
                ThrowFriendlyDownloadError(result);

            var downloadedFile = result.OutputLines
                .Where(x => x.StartsWith("FINAL_FILE=", StringComparison.Ordinal))
                .Select(x => NormalizeDownloadedPath(x["FINAL_FILE=".Length..], folder))
                .LastOrDefault(path => !string.IsNullOrWhiteSpace(path) && File.Exists(path));

            downloadedFile ??= FindDownloadedFile(folder, filesBeforeDownload, downloadStartedUtc);

            string finalFile = downloadedFile ?? "";
            var editMode = _editModeBox.SelectedIndex;

            if (editMode != 0)
            {
                if (string.IsNullOrWhiteSpace(downloadedFile) || !File.Exists(downloadedFile))
                    throw new FileNotFoundException("Видео скачано, но программа не смогла определить путь к файлу для обработки.");

                finalFile = editMode == 2
                    ? await ApplyReverseScenesEditAsync(downloadedFile, _cts.Token)
                    : await ApplyAutoEditAsync(downloadedFile, _cts.Token);
            }

            SetProgress(100);
            SetStatus(editMode == 0 ? "Готово. Видео сохранено." : "Готово. Монтаж применён.");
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

    private static string NormalizeTikTokUrl(string url)
    {
        var trimmed = url.Trim();
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
            return trimmed;

        // Удаляем рекламные и webapp-параметры. ID ролика и путь остаются прежними.
        return uri.GetLeftPart(UriPartial.Path);
    }

    private List<string> CreateDownloadArguments(
        string url,
        string outputTemplate,
        string? apiHostname = null)
    {
        var arguments = new List<string>
        {
            "--no-playlist", "--windows-filenames",
            "--retries", "10", "--fragment-retries", "10",
            "--retry-sleep", "1:2", "--continue", "--no-overwrites",
            "--newline", "--progress", "--ffmpeg-location", ToolsFolder,
            "-f", "bestvideo*+bestaudio/best", "--merge-output-format", "mp4",
            "--print", "after_move:FINAL_FILE=%(filepath)s", "-o", outputTemplate
        };

        if (!string.IsNullOrWhiteSpace(apiHostname))
        {
            arguments.Add("--extractor-args");
            arguments.Add($"tiktok:api_hostname={apiHostname}");
        }

        if (_cookiesBox.Checked)
        {
            arguments.Add("--cookies-from-browser");
            arguments.Add("chrome");
        }

        arguments.Add(url);
        return arguments;
    }

    private async Task<ProcessResult> TryDownloadWithFallbacksAsync(
        string url,
        string outputTemplate,
        CancellationToken token)
    {
        var attempts = new (string Name, string? ApiHostname)[]
        {
            ("обычный веб-режим", null),
            ("резервный TikTok API №1", "api22-normal-c-useast2a.tiktokv.com"),
            ("резервный TikTok API №2", "api16-normal-c-useast1a.tiktokv.com")
        };

        ProcessResult? lastResult = null;

        for (var index = 0; index < attempts.Length; index++)
        {
            var attempt = attempts[index];
            AppendLog($"Attempt {index + 1}/{attempts.Length}: {attempt.Name}");
            lastResult = await RunProcessAsync(
                YtDlpPath,
                CreateDownloadArguments(url, outputTemplate, attempt.ApiHostname),
                token,
                ParseProgress);

            if (lastResult.ExitCode == 0)
                return lastResult;

            if (ContainsCookieDatabaseError(lastResult))
                return lastResult;

            if (index == 0 && ContainsExtractorBreakage(lastResult))
            {
                AppendLog("TikTok extractor error detected. Installing latest nightly yt-dlp and retrying...");
                await InstallYtDlpFromUrlAsync(NightlyYtDlpUrl, token);
            }

            if (ContainsDefinitiveUnavailableStatus(lastResult))
                return lastResult;
        }

        return lastResult ?? new ProcessResult(1, new List<string> { "Не удалось запустить загрузку." });
    }

    private static bool ContainsExtractorBreakage(ProcessResult result) =>
        result.OutputLines.Any(line =>
            line.Contains("Unable to extract universal data for rehydration", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("Failed to parse JSON", StringComparison.OrdinalIgnoreCase));

    private static bool ContainsCookieDatabaseError(ProcessResult result) =>
        result.OutputLines.Any(line =>
            line.Contains("Could not copy Chrome cookie database", StringComparison.OrdinalIgnoreCase));

    private static bool ContainsDefinitiveUnavailableStatus(ProcessResult result) =>
        result.OutputLines.Any(line =>
            line.Contains("status code 10231", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("private video", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("Video not available", StringComparison.OrdinalIgnoreCase));

    private static void ThrowFriendlyDownloadError(ProcessResult result)
    {
        var fullLog = string.Join("\n", result.OutputLines);

        if (fullLog.Contains("Could not copy Chrome cookie database", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                "Не удалось прочитать cookies Chrome. Полностью закрой Chrome через Диспетчер задач " +
                "или сними галочку «Использовать cookies из Chrome» и повтори попытку.");

        if (fullLog.Contains("status code 10231", StringComparison.OrdinalIgnoreCase) ||
            fullLog.Contains("Video not available", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                "TikTok не отдаёт этот ролик текущему IP/региону или без авторизации. " +
                "Проверь, открывается ли ролик в обычном браузере без входа. " +
                "Если он доступен только твоему профилю, включи cookies из обычного Chrome.");

        if (fullLog.Contains("This post may not be comfortable for some audiences", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                "TikTok ограничил ролик предупреждением для чувствительного контента. " +
                "Для такого видео может понадобиться авторизация через cookies Chrome.");

        throw new InvalidOperationException(
            $"yt-dlp завершился с кодом {result.ExitCode}. Полная причина показана в логе.");
    }

    private async Task InstallYtDlpFromUrlAsync(string url, CancellationToken token)
    {
        Directory.CreateDirectory(ToolsFolder);
        var tempPath = YtDlpPath + ".nightly.download";

        try
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);

            SetStatus("Устанавливаю свежий nightly yt-dlp...");
            using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token);
            response.EnsureSuccessStatusCode();

            await using (var input = await response.Content.ReadAsStreamAsync(token))
            await using (var output = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
            {
                await input.CopyToAsync(output, token);
                await output.FlushAsync(token);
            }

            if (!File.Exists(tempPath) || new FileInfo(tempPath).Length <= 1_000_000)
                throw new InvalidOperationException("Nightly yt-dlp скачался некорректно.");

            File.Move(tempPath, YtDlpPath, overwrite: true);
            File.WriteAllText(
                YtDlpUpdateMarkerPath,
                DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            AppendLog($"Nightly yt-dlp installed: {YtDlpPath}");
            SetProgress(0);
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
            catch { }
        }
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

    private static string GetUniqueOutputPath(string directory, string baseName, string suffix = "_EDITED")
    {
        var candidate = Path.Combine(directory, baseName + suffix + ".mp4");
        if (!File.Exists(candidate))
            return candidate;

        for (var index = 2; index < 10_000; index++)
        {
            candidate = Path.Combine(directory, $"{baseName}{suffix}_{index}.mp4");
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

    private async Task<string> ApplyReverseScenesEditAsync(string inputFile, CancellationToken token)
    {
        SetStatus("Определяю границы сцен...");
        SetProgress(0);
        AppendLog("");
        AppendLog("Detecting scene changes...");

        var duration = await GetVideoDurationAsync(inputFile, token);
        var sceneChanges = await DetectSceneChangesAsync(inputFile, duration, token);
        var boundaries = BuildSceneBoundaries(sceneChanges, duration, 0.60);

        AppendLog($"Detected complete scenes: {boundaries.Count - 1}");
        for (var index = 0; index < boundaries.Count - 1; index++)
            AppendLog($"  Scene {index + 1}: {boundaries[index]:0.###} - {boundaries[index + 1]:0.###} sec");

        var directory = Path.GetDirectoryName(inputFile)!;
        var name = Path.GetFileNameWithoutExtension(inputFile);
        var outputFile = GetUniqueOutputPath(directory, name, "_SCENES_REVERSED_MUTED");

        SetStatus(boundaries.Count > 2
            ? "Переставляю целые сцены..."
            : "Склеек не найдено: создаю версию без звука...");

        var filterParts = new List<string>();
        var reversedLabels = new List<string>();
        var sceneCount = boundaries.Count - 1;

        for (var index = 0; index < sceneCount; index++)
        {
            var start = boundaries[index].ToString("0.######", CultureInfo.InvariantCulture);
            var end = boundaries[index + 1].ToString("0.######", CultureInfo.InvariantCulture);
            filterParts.Add($"[0:v]trim=start={start}:end={end},setpts=PTS-STARTPTS[scene{index}]");
        }

        for (var index = sceneCount - 1; index >= 0; index--)
            reversedLabels.Add($"[scene{index}]");

        filterParts.Add(
            string.Concat(reversedLabels) +
            $"concat=n={sceneCount}:v=1:a=0," +
            "scale=trunc(iw*1.03/2)*2:trunc(ih*1.03/2)*2," +
            "crop=trunc(iw/1.03/2)*2:trunc(ih/1.03/2)*2," +
            "eq=contrast=1.035:saturation=1.06:brightness=0.008[vout]");

        var filterComplex = string.Join(";", filterParts);
        var args = new List<string>
        {
            "-y", "-i", inputFile,
            "-filter_complex", filterComplex,
            "-map", "[vout]",
            "-an",
            "-c:v", "libx264", "-preset", "veryfast", "-crf", "18", "-pix_fmt", "yuv420p",
            "-movflags", "+faststart",
            outputFile
        };

        var result = await RunProcessAsync(FfmpegPath, args, token);
        if (result.ExitCode != 0 || !File.Exists(outputFile) || new FileInfo(outputFile).Length == 0)
            throw new InvalidOperationException($"FFmpeg завершился с кодом {result.ExitCode}. Причина показана в логе.");

        AppendLog($"Reverse-scenes file: {outputFile}");
        return outputFile;
    }

    private async Task<double> GetVideoDurationAsync(string inputFile, CancellationToken token)
    {
        var result = await RunProcessAsync(
            FfprobePath,
            new[]
            {
                "-v", "error",
                "-show_entries", "format=duration",
                "-of", "default=noprint_wrappers=1:nokey=1",
                inputFile
            },
            token);

        var durationText = result.OutputLines
            .Select(line => line.Trim())
            .LastOrDefault(line => double.TryParse(
                line,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out _));

        if (result.ExitCode != 0 || durationText is null ||
            !double.TryParse(durationText, NumberStyles.Float, CultureInfo.InvariantCulture, out var duration) ||
            duration <= 0)
        {
            throw new InvalidOperationException("Не удалось определить длительность видео.");
        }

        return duration;
    }

    private async Task<List<double>> DetectSceneChangesAsync(
        string inputFile,
        double duration,
        CancellationToken token)
    {
        const double sceneThreshold = 0.32;
        var result = await RunProcessAsync(
            FfmpegPath,
            new[]
            {
                "-hide_banner",
                "-i", inputFile,
                "-vf", $"select='gt(scene,{sceneThreshold.ToString(CultureInfo.InvariantCulture)})',showinfo",
                "-an",
                "-f", "null",
                "-"
            },
            token);

        if (result.ExitCode != 0)
            throw new InvalidOperationException("FFmpeg не смог проанализировать границы сцен. Причина показана в логе.");

        var values = new List<double>();
        var regex = new Regex(@"pts_time:(?<time>\d+(?:\.\d+)?)", RegexOptions.CultureInvariant);

        foreach (var line in result.OutputLines)
        {
            var match = regex.Match(line);
            if (!match.Success)
                continue;

            if (double.TryParse(
                    match.Groups["time"].Value,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out var time) &&
                time > 0.05 && time < duration - 0.05)
            {
                values.Add(time);
            }
        }

        return values
            .Distinct()
            .OrderBy(value => value)
            .ToList();
    }

    private static List<double> BuildSceneBoundaries(
        IEnumerable<double> detectedChanges,
        double duration,
        double minimumSceneLength)
    {
        var boundaries = new List<double> { 0.0 };

        foreach (var change in detectedChanges.OrderBy(value => value))
        {
            if (change - boundaries[^1] >= minimumSceneLength)
                boundaries.Add(change);
        }

        if (boundaries.Count > 1 && duration - boundaries[^1] < minimumSceneLength)
            boundaries.RemoveAt(boundaries.Count - 1);

        boundaries.Add(duration);
        return boundaries;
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
            EnsureMediaToolsExist();
            await EnsureYtDlpUpToDateAsync(_cts!.Token, forceCheck: false);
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
        _process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            lock (lineLock) lines.Add(e.Data);
            AppendLog(e.Data);
        };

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
        _pasteButton.Enabled = false; _folderButton.Enabled = false; _editModeBox.Enabled = false;
        SetProgress(0);
    }

    private void EndOperation()
    {
        _cts?.Dispose(); _cts = null;
        _downloadButton.Enabled = true; _formatsButton.Enabled = true; _cancelButton.Enabled = false;
        _pasteButton.Enabled = true; _folderButton.Enabled = true; _editModeBox.Enabled = true;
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
