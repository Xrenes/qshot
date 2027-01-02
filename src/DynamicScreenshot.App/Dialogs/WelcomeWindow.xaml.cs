using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using DynamicScreenshot.App.Interop;
using DynamicScreenshot.App.Settings;
using DynamicScreenshot.Core.Settings;

namespace DynamicScreenshot.App.Dialogs;

/// <summary>
/// The first start after installing: one window that asks both things up front. First the capture shortcut
/// (Ctrl + PrtSc is suggested; click it and press other keys to pick your own), then whether QShot becomes the
/// screenshot app, so Print Screen opens it instead of Windows' tool. Nothing changes until Start using QShot.
/// </summary>
internal partial class WelcomeWindow : Window
{
    /// <summary>The shortcut the welcome window suggests.</summary>
    internal static readonly HotkeyGesture Suggested = new(HotkeyModifiers.Control, VirtualKeyNames.PrintScreen);

    private readonly ISettingsHost _host;
    private HotkeyGesture _hotkey = Suggested;
    private KeyRecorder? _recorder;
    private bool _recording;

    internal WelcomeWindow(ISettingsHost host)
    {
        _host = host;
        InitializeComponent();
        HeroHost.Children.Insert(0, WelcomeHero.Build());
        Inner.SizeChanged += (_, e) => Inner.Clip = new RectangleGeometry(new Rect(e.NewSize), 15, 15);
        ShowKeys(KeyText(_hotkey).Split(" + "));

        PreviewKeyDown += (_, e) =>
        {
            if (!_recording && e.Key == Key.Escape)
            {
                Close();
                e.Handled = true;
            }
        };
        Deactivated += (_, _) => StopRecording(); // never hold the keyboard while another window is in use
        Closed += (_, _) =>
        {
            StopRecording();
            _recorder?.Dispose();
        };
    }

    internal HotkeyGesture Hotkey => _hotkey;

    /// <summary>The key caps shown in the shortcut box, as text (for the tests).</summary>
    internal string ShortcutText => string.Join(" + ", ShortcutKeys.Children.OfType<Border>().Select(key => (key.Child as TextBlock)?.Text));

    /// <summary>A shortcut as people read it on their keyboard: Ctrl + PrtSc.</summary>
    internal static string KeyText(HotkeyGesture gesture) => gesture.ToString().Replace("PrintScreen", "PrtSc", StringComparison.Ordinal);

    /// <summary>What the two choices add up to (for the tests too).</summary>
    internal AppSettings Chosen(AppSettings current)
    {
        bool makeDefault = ChoiceQShot.IsChecked == true;
        // Print Screen on its own is the default-app key: picking it means yes, with the usual shortcut beside it.
        return _hotkey == HotkeyGesture.PrintScreen
            ? current with { Hotkey = HotkeyGesture.Default, IsDefaultScreenshotApp = true, DefaultAppAsked = true, ShowWelcome = false }
            : current with { Hotkey = _hotkey, IsDefaultScreenshotApp = makeDefault, DefaultAppAsked = true, ShowWelcome = false };
    }

    private void OnStart(object sender, RoutedEventArgs e)
    {
        StopRecording();
        if (_host.TryApply(Chosen(_host.Settings), out string? error))
        {
            DialogResult = true;
            return;
        }

        ErrorText.Text = $"{KeyText(_hotkey)} can't be used: {error ?? "another app already uses it"}. Click the shortcut box and press other keys.";
        ErrorText.Visibility = Visibility.Visible;
    }

    private void OnLater(object sender, RoutedEventArgs e) => Close();

    /// <summary>The window has no title bar: it moves by any part that isn't a button.</summary>
    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        for (var element = e.OriginalSource as DependencyObject; element is not null; element = VisualTreeHelper.GetParent(element))
        {
            if (element is ButtonBase)
            {
                return;
            }
        }

        DragMove();
    }

    private void OnRecord(object sender, RoutedEventArgs e)
    {
        if (_recording)
        {
            StopRecording();
            return;
        }

        _recorder?.Dispose();
        _recorder = new KeyRecorder { Pressed = OnPressed, ModifiersChanged = ShowHeld };
        if (!_recorder.IsListening)
        {
            ShortcutHint.Text = "The keyboard can't be read right now. Try again.";
            return;
        }

        _recording = true;
        _host.SuspendHotkey(); // so the current shortcut can be picked too
        ShortcutBox.Tag = "recording";
        ShowPrompt(null);
        ShortcutHint.Text = "Press a key, or keys together (such as Ctrl + PrtSc). Esc cancels.";
    }

    private bool OnPressed(HotkeyGesture gesture)
    {
        if (gesture == new HotkeyGesture(HotkeyModifiers.None, VirtualKeyNames.Escape))
        {
            StopRecording();
            ShortcutHint.Text = "Kept as it was.";
            return true;
        }

        if (!gesture.IsValid)
        {
            ShortcutHint.Text = "That key can't be used. Try another one.";
            return false;
        }

        _hotkey = gesture;
        StopRecording();
        ErrorText.Visibility = Visibility.Collapsed;
        ShortcutHint.Text = gesture == HotkeyGesture.PrintScreen
            ? "Print Screen on its own makes QShot your screenshot app."
            : gesture.ReplacesUsualKey
                ? $"Careful: {KeyText(gesture)} will take a screenshot in every app instead of its usual job."
                : $"{KeyText(gesture)} will take a screenshot from anywhere.";
        if (gesture == HotkeyGesture.PrintScreen)
        {
            ChoiceQShot.IsChecked = true;
        }

        return true;
    }

    private void ShowHeld(HotkeyModifiers held) =>
        ShowPrompt(held == HotkeyModifiers.None ? null : HotkeyGesture.Describe(held).Split(" + "));

    private void StopRecording()
    {
        if (!_recording)
        {
            return;
        }

        _recording = false;
        _recorder?.Finish();
        ShortcutBox.Tag = null;
        ShowKeys(KeyText(_hotkey).Split(" + "));
        _host.ResumeHotkey();
    }

    /// <summary>While recording: the keys held so far, then "…", or an invitation to press some.</summary>
    private void ShowPrompt(string[]? held)
    {
        if (held is null)
        {
            ShortcutKeys.Children.Clear();
            ShortcutKeys.Children.Add(new TextBlock { Text = "Press your keys…", Foreground = Brush("W.RedText"), FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            return;
        }

        ShowKeys(held);
        ShortcutKeys.Children.Add(Plus());
        ShortcutKeys.Children.Add(new TextBlock { Text = "…", Foreground = Brush("W.RedText"), FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
    }

    /// <summary>The keys as key caps, like the website's: Ctrl + PrtSc.</summary>
    private void ShowKeys(IEnumerable<string> keys)
    {
        ShortcutKeys.Children.Clear();
        foreach (string key in keys)
        {
            if (ShortcutKeys.Children.Count > 0)
            {
                ShortcutKeys.Children.Add(Plus());
            }

            ShortcutKeys.Children.Add(new Border
            {
                Background = Brush("W.Bar"),
                BorderBrush = Brush("W.Line2"),
                BorderThickness = new Thickness(1, 1, 1, 2),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(9, 2, 9, 3),
                MinWidth = 30,
                Child = new TextBlock { Text = key, FontSize = 13, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center },
            });
        }
    }

    private TextBlock Plus() => new() { Text = "+", Foreground = Brush("W.Muted"), Margin = new Thickness(6, 0, 6, 1), VerticalAlignment = VerticalAlignment.Center };

    private Brush Brush(string key) => (Brush)FindResource(key);
}
