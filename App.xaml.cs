using Microsoft.UI.Xaml;

namespace TaleGraph;

public partial class App : Application
{
    private MainWindow? window;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        window = new MainWindow();
        window.Activate();
        window.OpenOnStartup(Environment.GetCommandLineArgs().Skip(1).FirstOrDefault());
    }
}
