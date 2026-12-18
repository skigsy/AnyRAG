// Run as a separate .NET Framework process. A successful render alone misses shutdown faults.
using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

internal static class PdfExitTest
{
    static Window window;
    static T Control<T>(string name) where T : FrameworkElement { return (T)window.FindName(name); }

    static async Task Press(Button button)
    {
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (!Control<StackPanel>("Panel").IsEnabled) {
            if (DateTime.UtcNow >= deadline) throw new TimeoutException();
            await Task.Delay(20);
        }
        string error = Control<TextBlock>("ErrorText").Text;
        if (error.Length > 0) throw new Exception(error);
    }

    [STAThread]
    static int Main(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        int result = 1;
        window = FirstSearch.Create(args[0]);
        app.Startup += async (s, e) => {
            try {
                Control<TextBox>("Folder").Text = args[1];
                await Press(Control<Button>("Start"));
                Control<TextBox>("Question").Text = "cabinet";
                await Press(Control<Button>("Search"));
                for (int attempt = 0; attempt < 3; attempt++) {
                    await Press((Button)Control<StackPanel>("Hits").Children[0]);
                    if (Control<Image>("Pdf").Source == null) throw new Exception("Original PDF did not render.");
                    await Press(Control<Button>("Back"));
                }
                // Thumbnails render separately from the reader. Exit right after both.
                var search = (FirstSearch)window.DataContext;
                for (int attempt = 0; attempt < 3; attempt++) {
                    await Press(Control<Button>("SearchMode"));
                    await Press(Control<Button>("BrowseMode"));
                    var deadline = DateTime.UtcNow.AddSeconds(30);
                    while (search.ThumbnailCount < 1) {
                        if (DateTime.UtcNow >= deadline) throw new Exception("PDF thumbnail did not render.");
                        await Task.Delay(25);
                    }
                }
                result = 0;
            } catch (Exception error) { Console.Error.WriteLine(error.Message); }
            finally { window.Close(); app.Shutdown(); }
        };
        app.Run();
        return result;
    }
}
