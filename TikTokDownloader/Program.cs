namespace TikTokDownloader;

internal static class Program
{
    private static readonly string CrashLogPath = Path.Combine(
        AppContext.BaseDirectory,
        "TikTokDownloader-error.log");

    [STAThread]
    private static void Main()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ShowFatalError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            var exception = e.ExceptionObject as Exception
                ?? new Exception(e.ExceptionObject?.ToString() ?? "Unknown fatal error");
            WriteCrashLog(exception);
        };
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            WriteCrashLog(e.Exception);
            e.SetObserved();
        };

        try
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
        }
        catch (Exception ex)
        {
            ShowFatalError(ex);
        }
    }

    private static void ShowFatalError(Exception exception)
    {
        WriteCrashLog(exception);
        MessageBox.Show(
            $"Приложение столкнулось с критической ошибкой.\n\n{exception.Message}\n\nЛог сохранён здесь:\n{CrashLogPath}",
            "TikTok Downloader — ошибка",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }

    private static void WriteCrashLog(Exception exception)
    {
        try
        {
            File.AppendAllText(
                CrashLogPath,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}]\n{exception}\n\n");
        }
        catch
        {
            // The original exception is more important than a log-write failure.
        }
    }
}
