using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClaudePet.Sprites;

namespace ClaudePet.Windows;

/// <summary>"So geht's": alle Gesten auf einen Blick, zum Nachschlagen. Erreichbar über Rechtsklick-Menü und Tray-Symbol.</summary>
public sealed class HelpWindow : Window
{
    private static Brush Ink => Palette.InkBrush;
    private static Brush Hint => Palette.HintBrush;

    // Der Hinweis auf den anderen Bildschirm steht nur da, wo es einen gibt; Tippen sagt, ob es gerade an ist.
    private static (string Gesture, string Effect)[] MakeRows(bool typingOn) => new[]
    {
        ("Maus über mich hin und her", "Ich werde gestreichelt, es gibt Herzchen"),
        ("Klicken", "Ich freue mich kurz"),
        ("Maus kurz auf mir ruhen lassen", "Ich mache Platz, damit du anklicken kannst, was unter mir liegt"),
        ("Ziehen und loslassen", Interop.Native.Monitors().Count > 1
            ? "Hochheben – ich falle wieder runter. Schwungvoll losgelassen, fliege ich und pralle von den Rändern ab. Auf einen anderen Bildschirm gezogen, wohne ich dort (auch über mein Menü)"
            : "Hochheben – ich falle wieder runter. Schwungvoll losgelassen, fliege ich und pralle von den Rändern ab"),
        ("Tippen (irgendwo)", typingOn
            ? "Meine Scheren wackeln, der Zähler zählt"
            : "Gerade nichts: Das ist ausgeschaltet. Einschalten geht in meinem Menü unter Tippen"),
        ("60 Sekunden nichts tun", "Ich schlafe ein (Zzz)"),
        ("Rechtsklick", "Mein Menü: Verstecken (auch die Gäste), Lobby, Tippen, Größe und Bewegung, Beenden"),
    };

    public HelpWindow(string colorKey, bool typingOn, Action replayTour)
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
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 12, 8),
            };
            var effect = new TextBlock
            {
                Text = rows[i].Effect, FontSize = PixelType.Body, Foreground = Hint,
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8),
            };
            Grid.SetRow(gesture, i);
            Grid.SetRow(effect, i);
            Grid.SetColumn(effect, 1);
            grid.Children.Add(gesture);
            grid.Children.Add(effect);
        }
        root.Children.Add(grid);

        // Kurze Abschnitte mit Zwischenüberschrift statt einer Wand aus Fließtext: wer etwas Bestimmtes sucht, findet es beim Überfliegen.
        Section(root, "Wo wohne ich?",
            "Auch im Symbol neben der Uhr (ggf. unter ^; mit der Tastatur: Windows-Taste + B). " +
            "Hast du mich versteckt, holt mich ein Doppelklick darauf zurück.");
        Bullets(root, "Lobby",
            "Eure Krabben laufen gegenseitig über eure Bildschirme. Hast du eine Einladung bekommen, füg sie im Lobby-Fenster ein; danach kannst du auch selbst eine Lobby erstellen.",
            "Chatten unter „Etwas sagen“ (als Sprechblase über deiner Krabbe). Fremde Krabben kannst du streicheln, ziehen oder mit Doppelklick zwicken.",
            "Im Menü unter „Lobby“: Emotes wie Herz, Lachen oder Bäh, und den letzten Satz eines anderen nachäffen.");
        Section(root, "Tippen",
            "Ich merke nur, dass eine Taste gedrückt wurde, nie welche. " +
            "Freunde in einer Lobby sehen es nur, wenn du es erlaubst.");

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
    private static void Bullets(Panel parent, string heading, params string[] items)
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
        AddHeading(parent, heading, list);
    }

    private static void AddHeading(Panel parent, string heading, UIElement body)
    {
        var h = PixelType.Label(heading, new Thickness(0, 12, 0, 2));
        System.Windows.Automation.AutomationProperties.SetHeadingLevel(h, System.Windows.Automation.AutomationHeadingLevel.Level2);
        parent.Children.Add(h);
        parent.Children.Add(body);
    }
}
