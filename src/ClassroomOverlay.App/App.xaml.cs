using System.Windows;

namespace ClassroomOverlay.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var adapter = AdapterFactory.Create(e.Args);
        var window = new OverlayWindow(adapter);
        window.Show();
    }
}
