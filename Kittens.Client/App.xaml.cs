namespace Kittens.Client;
public partial class App : Application
{
    public App(LoginPage loginPage)
    {
        InitializeComponent();

        // любая необработанная ошибка пишется в файл
        // kittens_crash.txt на рабочем столе — вместо молчаливого вылета
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            LogCrash(e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
            LogCrash(e.Exception);

        MainPage = new NavigationPage(loginPage)
        {
            BarBackgroundColor = Color.FromArgb("#252542"),
            BarTextColor = Colors.White
        };
    }

    private static void LogCrash(Exception? ex)
    {
        if (ex == null) return;
        try
        {
            string path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                "kittens_crash.txt");
            File.AppendAllText(path, $"[{DateTime.Now:HH:mm:ss}] {ex}\n\n");
        }
        catch {}
    }
}