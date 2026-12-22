using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using ClaudePet.Sprites;

namespace ClaudePet.Windows;

/// <summary>"Eigener Server …": das eine Feld für alle, die selbst einen Lobby-Server betreiben. Sonst bringt der erste Link die Adresse mit.</summary>
public sealed class ServerWindow : Window
{
    /// <param name="invite">Gesetzt, wenn "Freunde einladen" ohne bekannten Server geklickt wurde: dann erklärt das Fenster, warum es aufgeht,
    /// und lädt nach dem Speichern gleich ein.</param>
    public ServerWindow(AppSettings settings, Action? invite)
    {
        Title = "Claude Pet – Eigener Server";
        Width = PixelType.Scaled(386);
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        Background = Palette.CreamBrush;
        Topmost = true; // die Krabbe ist selbst immer im Vordergrund
        PixelTheme.Apply(this);
        Icon = CrabIcon.WindowIcon();
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };

        var root = new StackPanel { Margin = new Thickness(20) };
        Content = root;

        var title = PixelFont.Create("Eigener Server", Palette.Ink, PixelType.Unit(3));
        title.HorizontalAlignment = HorizontalAlignment.Left;
        title.Margin = new Thickness(0, 0, 0, 12);
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level1);
        root.Children.Add(title);
        root.Children.Add(PixelType.Hint(invite != null
            ? "Du hast noch keinen Server. Klick den Link eines Freundes an, oder trag hier deinen eigenen ein."
            : "Nur für einen Server, den du selbst betreibst. Sonst bringt der erste Link die Adresse mit."));

        var box = new TextBox { Text = settings.ServerUrl };
        AutomationProperties.SetName(box, "Server-Adresse");
        root.Children.Add(PixelType.Label("Server-Adresse", new Thickness(0, 14, 0, 4)));
        root.Children.Add(box);

        var error = PixelType.Hint("", new Thickness(0, 4, 0, 0));
        error.Foreground = Palette.ErrorBrush;
        error.FontWeight = FontWeights.SemiBold;
        error.Visibility = Visibility.Collapsed;
        AutomationProperties.SetLiveSetting(error, AutomationLiveSetting.Polite);
        root.Children.Add(error);
        box.TextChanged += (_, _) => error.Visibility = Visibility.Collapsed;

        var key = new TextBox { Text = settings.ServerKey ?? "" };
        AutomationProperties.SetName(key, "Schlüssel");
        root.Children.Add(PixelType.Label("Schlüssel (falls der Server einen verlangt)", new Thickness(0, 14, 0, 4)));
        root.Children.Add(key);
        box.TextChanged += (_, _) => key.Clear(); // er gehört zur alten Adresse

        var save = new Button { Content = invite != null ? "Speichern und einladen" : "Speichern", Style = (Style)FindResource("PrimaryButton"), IsDefault = true, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        save.Click += (_, _) =>
        {
            var url = box.Text.Trim();
            // Leer ist erlaubt: so wird man eine falsche Adresse wieder los.
            if (url.Length > 0 && !(Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "ws" or "wss"))
            {
                error.Text = "Die Adresse muss mit ws:// oder wss:// beginnen.";
                error.Visibility = Visibility.Visible;
                box.Focus();
                return;
            }
            settings.ServerUrl = url;
            settings.ServerKey = key.Text.Trim() is { Length: > 0 } k ? k : null;
            settings.Save();
            Close();
            if (url.Length > 0) invite?.Invoke();
        };
        root.Children.Add(save);
        Loaded += (_, _) => box.Focus();
        PixelChrome.Apply(this);
    }
}
