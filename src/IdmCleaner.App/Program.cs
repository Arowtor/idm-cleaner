namespace IdmCleaner.App;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        // Direct-open modes (also handy for screenshots/shortcuts):
        //   IdmCleaner.exe --temp   -> temp folder manager
        //   IdmCleaner.exe --help   -> user guide
        if (args.Contains("--temp"))
        {
            Application.Run(new TempManagerForm(new IdmCleaner.Core.RegistryStore()));
        }
        else if (args.Contains("--help"))
        {
            Application.Run(new HelpForm());
        }
        else
        {
            Application.Run(new MainForm());
        }
    }
}
