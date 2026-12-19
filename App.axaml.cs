using System.IO;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;

namespace frutiplayer;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var mainWindow = new MainWindow();
            desktop.MainWindow = mainWindow;

            // Handles Windows/Linux double-clicks 
            if (desktop.Args?.Length > 0 && File.Exists(desktop.Args[0]))
            {
                mainWindow.OpenAndPlayFile(desktop.Args[0]);
            }

            // Handles macOS Finder 
            if (Current?.TryGetFeature(typeof(IActivatableLifetime)) is IActivatableLifetime activatable)
            {
                activatable.Activated += (_, e) =>
                {
                    if (e is FileActivatedEventArgs fileArgs && fileArgs.Files.Count > 0)
                    {
                        string? filePath = fileArgs.Files[0].TryGetLocalPath();
                        if (!string.IsNullOrEmpty(filePath))
                        {
                            mainWindow.OpenAndPlayFile(filePath);
                        }
                    }
                };
            }
        }

        base.OnFrameworkInitializationCompleted();
    }
}
