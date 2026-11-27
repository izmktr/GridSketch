using System.Windows;
namespace GridSketch;
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        if(e.Args.SequenceEqual(new[]{"--macro-worker"}))
        {
            ShutdownMode=ShutdownMode.OnExplicitShutdown;
            MacroRuntime.Worker();Shutdown();return;
        }
        base.OnStartup(e);
        new MainWindow().Show();
    }
}
