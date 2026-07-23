namespace TikTokDownloader;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        Application.ThreadException += (_, e) => ShowFatalError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            ShowFatalError(e.ExceptionObject as Exception ?? new Exception("Неизвестная критическая ошибка."));

        try
        {
            Application.Run(new MainForm());
        }
        catch (Exception ex)
        {
            ShowFatalError(ex);
        }
    }

    private static void ShowFatalError(Exception ex)
    {
        try
        {
            var logPath = Path.Combine(AppContext.BaseDirectory, "TikTokDownloader-error.log");
            File.AppendAllText(logPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}]\n{ex}\n\n");
            MessageBox.Show(
                $"Критическая ошибка:\n\n{ex.Message}\n\nПодробности сохранены в:\n{logPath}",
                "TikTokDownloader",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        catch
        {
            MessageBox.Show(ex.ToString(), "TikTokDownloader", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
