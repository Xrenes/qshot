using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DynamicScreenshot.App.Dialogs;
using DynamicScreenshot.Core.Settings;

namespace DynamicScreenshot.App.Diagnostics;

/// <summary>
/// The welcome window of the first start: both questions in one window, Ctrl + PrtSc suggested, Print Screen for
/// QShot picked, and the answers add up to the right settings. A picture of the window alone (never the desktop) goes
/// into the report folder. Uses a test host: nothing is registered or saved.
/// </summary>
internal static partial class UiFlowTests
{
    public static async Task<(bool Passed, string Details)> WelcomeAsync(string folder)
    {
        var check = new Checklist();
        var host = new TestSettingsHost();
        var window = new WelcomeWindow(host) { Topmost = false, ShowActivated = false };
        try
        {
            window.Show();
            await Task.Delay(400);
            var yes = window.ChoiceQShot;
            var no = window.ChoiceWindows;
            check.Expect(window.ShortcutText == "Ctrl + PrtSc", $"the shortcut box shows Ctrl + PrtSc ({window.ShortcutText})");
            check.Expect(yes.IsChecked == true && no.IsChecked == false, "both questions are in the one window; yes is picked");
            var chosen = window.Chosen(new AppSettings());
            check.Expect(chosen is { IsDefaultScreenshotApp: true, DefaultAppAsked: true } && chosen.Hotkey == WelcomeWindow.Suggested,
                "as shown, the shortcut is Ctrl + PrtSc and Print Screen opens QShot");

            await Task.Delay(2600); // the sheets fan out once
            var content = (FrameworkElement)window.Content;
            var picture = new RenderTargetBitmap((int)((content.ActualWidth + content.Margin.Left + content.Margin.Right) * 1.25), (int)((content.ActualHeight + content.Margin.Top + content.Margin.Bottom) * 1.25), 120, 120, PixelFormats.Pbgra32);
            picture.Render(content);
            SavePicture(picture, System.IO.Path.Combine(folder, "welcome.png"));

            no.IsChecked = true;
            check.Expect(window.Chosen(new AppSettings()) is { IsDefaultScreenshotApp: false, DefaultAppAsked: true }, "No keeps Print Screen for Windows");
        }
        finally
        {
            window.Close();
        }

        return check.Result("welcome window: shortcut and screenshot-app questions");
    }
}
