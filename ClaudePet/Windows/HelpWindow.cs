using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClaudePet.Play;
using ClaudePet.Sprites;

namespace ClaudePet.Windows;

/// <summary>"So geht's": alle Gesten auf einen Blick, zum Nachschlagen. Erreichbar über Rechtsklick-Menü und Tray-Symbol.</summary>
public sealed class HelpWindow : Window
{
    private static Brush Ink => Palette.InkBrush;
    private static Brush Hint => Palette.HintBrush;

    // Der Hinweis auf den anderen Bildschirm steht nur da, wo es einen gibt; Tippen sagt, ob es gerade an ist.
    // Wirkungen kurz halten (ein paar Wörter): die Tabelle wird überflogen, nicht gelesen.
    private static (string Gesture, string Effect)[] MakeRows(bool typingOn)
    {
        var rows = new List<(string, string)>
        {
            ("Maus hin und her", "Streicheln, es gibt Herzchen"),
            ("Klicken", "Ich freue mich kurz"),
            ("Zeiger ruhen lassen", "Ich mache Platz für Klicks"),
            ("Ziehen und loslassen", "Ich falle wieder runter"),
            ("Schwungvoll loslassen", "Ich fliege und pralle ab"),
            ("Hart aufprallen lassen", "Knack! Mach das ruhig öfter"),
            ("Fangen spielen", "Menü, „Spiel und Quatsch“"),
        };
        if (Interop.Native.Monitors().Count > 1)
            rows.Add(("Zum anderen Monitor", "Ich wohne jetzt dort"));
        rows.Add(("Tippen (irgendwo)", typingOn ? "Scheren wackeln, ich zähle" : "Aus (an: Menü, „Tippen“)"));
        rows.Add(("60 Sekunden nichts tun", "Ich schlafe ein (Zzz)"));
        rows.Add(("Rechtsklick", "Mein Menü: Aussehen, Lobby …"));
        return rows.ToArray();
    }

    public HelpWindow(string colorKey, bool typingOn, IReadOnlyList<string> found, Action replayTour)
    {
        var rows = MakeRows(typingOn);
        Title = "Claude Pet – So geht's";
        Width = PixelType.Scaled(440); // wächst mit der Windows-Textgröße
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        Background = Palette.CreamBrush;
        Topmost = true; // die Krabbe ist selbst immer im Vordergrund
        PixelTheme.Apply(this);
        Icon = CrabIcon.WindowIcon();
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };

        var root = new StackPanel { Margin = new Thickness(20) };
        Content = root;

        var preview = new Image();
        PixelType.SnapPixels(preview, CrabSprites.W, CrabSprites.H, 3);
        RenderOptions.SetBitmapScalingMode(preview, BitmapScalingMode.NearestNeighbor);
        preview.Source = SpriteRenderer.Create(
            CrabSprites.Compose(new CrabPose(Eyes: Eyes.Happy, Cheeks: true, Arms: Arms.Up)), PetColors.Palette(colorKey));
        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        head.Children.Add(preview);
        var title = PixelFont.Create("So geht's", Palette.Ink, PixelType.Unit(3));
        title.VerticalAlignment = VerticalAlignment.Center;
        title.Margin = new Thickness(12, 0, 0, 0);
        System.Windows.Automation.AutomationProperties.SetHeadingLevel(title, System.Windows.Automation.AutomationHeadingLevel.Level1);
        head.Children.Add(title);
        root.Children.Add(head);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });
        for (int i = 0; i < rows.Length; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var gesture = new TextBlock
            {
                Text = rows[i].Gesture, FontWeight = FontWeights.SemiBold, FontSize = PixelType.Body, Foreground = Ink,
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 12, 6),
            };
            var effect = new TextBlock
            {
                Text = rows[i].Effect, FontSize = PixelType.Body, Foreground = Hint,
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6),
            };
            Grid.SetRow(gesture, i);
            Grid.SetRow(effect, i);
            Grid.SetColumn(effect, 1);
            grid.Children.Add(gesture);
            grid.Children.Add(effect);
        }
        root.Children.Add(grid);

        // Kurze Abschnitte mit Zwischenüberschrift statt einer Wand aus Fließtext: wer etwas Bestimmtes sucht, findet es beim Überfliegen.
        // Was man selten nachschlägt, ist zugeklappt: so passt die Hilfe auch auf kleine Bildschirme.
        Section(root, "Wo wohne ich?",
            "Auch im Symbol neben der Uhr (ggf. unter ^, per Tastatur: Windows-Taste + B). Ein Klick darauf holt mich aus dem Versteck.");
        Section(root, "Was ziehe ich an?",
            $"Rechtsklick, dann „Aussehen …“: {PetColors.All.Count()} Farben und {Accessories.All.Length} Hüte, Brillen und mehr.");
        // Gefundenes mit Anleitung, der Rest als Rätsel: verraten wird nichts, was man noch entdecken kann.
        _secrets = Fold(root, $"Geheimnisse ({Secrets.All.Count(s => found.Contains(s.Key))} von {Secrets.All.Length})", new ScrollViewer
        {
            // Dreizehn Zeilen sprengen kleine Bildschirme: die Liste rollt für sich, die Knöpfe darunter bleiben erreichbar.
            MaxHeight = PixelType.Scaled(190), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = true,
            Content = Bullets(Secrets.All.OrderByDescending(s => found.Contains(s.Key))
                .Select(s => found.Contains(s.Key) ? $"{s.Name}: {s.How}" : $"???: {s.Riddle}").ToArray()),
        });
        Fold(root, "Lobby", Bullets(
            "Eure Krabben laufen gegenseitig über eure Bildschirme. Mit „Freunde einladen“ kopiere ich dir einen Link zum Verschicken. Hast du selbst einen bekommen, klick ihn an, dann frage ich, ob du beitreten willst.",
            "Fremde Krabben kannst du streicheln, ziehen oder mit Doppelklick zwicken. Rechtsklick auf sie zeigt mehr, etwa High-Five oder Umarmen.",
            "Im Lobby-Fenster (vieles auch im Menü unter „Lobby“): chatten (als Sprechblase über deiner Krabbe, der Verlauf steht im Fenster), Emotes wie Herz, Lachen oder Bäh, und den letzten Satz eines anderen nachäffen."));
        Fold(root, "Tippen", PixelType.Hint(
            "Ich merke nur, dass eine Taste gedrückt wurde, nie welche. " +
            "Freunde in einer Lobby sehen es nur, wenn du es erlaubst."));

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        var again = new Button { Content = "Rundgang nochmal", Margin = new Thickness(0, 0, 10, 0) };
        again.Click += (_, _) => { Close(); replayTour(); };
        var close = new Button { Content = "Schließen", Style = (Style)FindResource("PrimaryButton"), IsDefault = true };
        close.Click += (_, _) => Close();
        buttons.Children.Add(again);
        buttons.Children.Add(close);
        root.Children.Add(buttons);
        PixelChrome.Apply(this);
    }

    private static void Section(Panel parent, string heading, string text) => AddHeading(parent, heading, PixelType.Hint(text));

    /// <summary>Drei Gedanken statt sieben Zeilen am Stück; die Punkte stehen in einer eigenen Spalte, damit umbrochene Zeilen unter dem Text einrücken.</summary>
    private static Grid Bullets(params string[] items)
    {
        var list = new Grid();
        list.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        list.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (int i = 0; i < items.Length; i++)
        {
            list.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var dot = PixelType.Hint("•", new Thickness(0, i == 0 ? 0 : 4, 8, 0));
            var text = PixelType.Hint(items[i], new Thickness(0, i == 0 ? 0 : 4, 0, 0));
            Grid.SetRow(dot, i);
            Grid.SetRow(text, i);
            Grid.SetColumn(text, 1);
            list.Children.Add(dot);
            list.Children.Add(text);
        }
        return list;
    }

    private readonly Expander _secrets;

    public void ShowSecrets() => _secrets.IsExpanded = true;

    private static Expander Fold(Panel parent, string heading, UIElement body)
    {
        var fold = new Expander { Header = heading, Content = body, Margin = new Thickness(0, 10, 0, 0) };
        parent.Children.Add(fold);
        return fold;
    }

    private static void AddHeading(Panel parent, string heading, UIElement body)
    {
        var h = PixelType.Label(heading, new Thickness(0, 12, 0, 2));
        System.Windows.Automation.AutomationProperties.SetHeadingLevel(h, System.Windows.Automation.AutomationHeadingLevel.Level2);
        parent.Children.Add(h);
        parent.Children.Add(body);
    }
}
