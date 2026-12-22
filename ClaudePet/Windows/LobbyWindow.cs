using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ClaudePet.Net;
using ClaudePet.Shared;
using ClaudePet.Sprites;

namespace ClaudePet.Windows;

/// <summary>Kleines Fenster der Lobby: Freunde einladen, einem Link beitreten, chatten.</summary>
public sealed class LobbyWindow : Window
{
    private static Brush Ink => Palette.InkBrush;
    private static Brush Hint => Palette.HintBrush;
    private static Brush ErrorInk => Palette.ErrorBrush;

    private readonly AppSettings _settings;
    private readonly LobbySession _session;
    private readonly Action _colorChanged;
    private readonly Action<Action<bool>?> _invite;
    private readonly Action _declineOffer;

    private readonly TextBox _name, _chat;
    private readonly Image _preview = MakePreview(3), _bigPreview = MakePreview(4); // groß beim Aussuchen: dort zählt jedes Pixel des Zubehörs

    private static Image MakePreview(int unit)
    {
        var img = new Image();
        PixelType.SnapPixels(img, CrabSprites.W, CrabSprites.H, PixelType.Unit(unit));
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
        return img;
    }
    // Zehn Farben passen nicht in eine Zeile: 5 × 46 DIP (Feld 40 + Abstand 6) bricht genau in 5 + 5, statt 7 + 3.
    private readonly WrapPanel _swatches = new() { Width = PixelType.Scaled(5 * 46), HorizontalAlignment = HorizontalAlignment.Left };
    private readonly StackPanel _hats = new() { Margin = new Thickness(4) };
    private readonly List<(FrameworkElement Heading, UniformGrid Tiles)> _hatGroups = new();
    // Kopf mit Vorschau und "Fertig" bleiben stehen, nur das Zubehör rollt; wie hoch, richtet sich nach dem Bildschirm (siehe FitHats).
    private readonly ScrollViewer _hatScroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Margin = new Thickness(-4, 0, -4, 0) };
    private TextBlock _identityIntro = null!;
    private string _appliedName; // zuletzt gespeicherter Name: nur eine echte Änderung geht an die Lobby
    private readonly StackPanel _identityPanel = new(), _editPanel = new(), _lookPanel = new();
    private readonly ScrollViewer _playerScroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = PixelType.Scaled(152), Focusable = false, Margin = new Thickness(-4, 0, -4, 0) };
    private readonly System.Windows.Documents.Run _nameRun = new() { FontWeight = FontWeights.SemiBold };
    private readonly Button _editBtn, _doneBtn;
    private readonly UIElement _title, _editTitle; // beim Bearbeiten heißt der Kopf "Deine Krabbe"
    private readonly StackPanel _outPanel = new(), _inPanel = new(), _inviteBlock = new(), _playersBlock = new(), _talkBlock = new(), _pasteBlock = new();
    private readonly StackPanel _playerList = new() { Margin = new Thickness(4) }; // Rand: der Tastaturring wird sonst vom Rollbereich abgeschnitten
    private readonly StackPanel _head = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
    private readonly StackPanel _chatLines = new() { Margin = new Thickness(4, 0, 4, 2) };
    // Fokussierbar: ohne Maus rollt man den Verlauf mit den Pfeiltasten.
    private readonly ScrollViewer _chatScroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = PixelType.Scaled(126), IsTabStop = true, Margin = new Thickness(-4, 0, -4, 6) };
    private IReadOnlyList<LobbySession.ChatLine> _chatShown = Array.Empty<LobbySession.ChatLine>();
    private readonly TextBlock _chatNote = Note(), _aloneNote = Note(); // Meldungen stehen dort, wo man geklickt hat
    private readonly DispatcherTimer _noteClear = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly List<(string Key, Image Icon)> _emoteIcons = new();
    private Button? _selfEdit;
    private readonly Dictionary<string, Button> _playerButtons = new();
    private string? _playersShown;
    private bool _editing; // Name und Aussehen offen: der Rest tritt zurück
    private bool _tight; // wenig Bildschirmhöhe: kleine Vorschau und kein Erklärsatz, der Platz gehört dem Zubehör
    private readonly TextBlock _replaceHint = PixelType.Hint("Ein neues Teil ersetzt das alte.", new Thickness(0, 0, 0, 2));
    private bool _lookOnly; // nur fürs Aussehen geöffnet (Menü): "Fertig" schließt das Fenster
    private StackPanel _shareBlock = null!;
    private bool? _friendsHere;
    private DockPanel _whoRow = null!;
    private bool _firstVisit; // Name noch nie bestätigt: nur das Namensfeld, ohne "Du bist …"-Zeile
    private readonly TextBlock _playersHeader, _status;
    private readonly Button _joinBtn, _declineBtn, _newBtn, _copyBtn, _dressBtn;
    private const string InviteLabel = "Freunde einladen";
    private readonly DispatcherTimer _copyReset = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly TextBlock _outNote, _inviteHint;
    private string? _offer; // angeklickte Einladung, die noch auf den Namen und "Beitreten" wartet
    private readonly TextBlock _offerLead = PixelType.Label("", new Thickness(0, 0, 0, 2));
    private readonly List<(CheckBox Box, TextBlock Hint)> _shares = new(); // eine Einstellung, zwei Plätze (außerhalb und in der Lobby)
    private readonly DispatcherTimer _cheer = new() { Interval = TimeSpan.FromMilliseconds(650) };
    private readonly Dictionary<string, ImageSource> _miniCrabs = new();
    private bool _cheerFrame, _statusIsError;
    private string? _errorHandled;
    private bool _errorFromSession; // die Meldung unter den Knöpfen kam von der Sitzung und räumt sich beim nächsten Versuch selbst weg

    public LobbyWindow(AppSettings settings, LobbySession session, Action colorChanged, Action<Action<bool>?> invite, Action declineOffer)
    {
        _settings = settings;
        _session = session;
        _colorChanged = colorChanged;
        _invite = invite;
        _declineOffer = declineOffer;

        Title = "Claude Pet – Lobby";
        Width = PixelType.Scaled(386); // wächst mit der Windows-Textgröße, sonst bricht jeder Absatz in schmale Streifen
        // 386 statt 380: Die Pixel des Titels runden auf ganze Bildschirm-Pixel auf, am stärksten bei 150 % (5 statt 4,5).
        // Krabbe und „Krabben-Lobby“ brauchen dann 342 DIP Innenbreite; bei 380 wurde der Titel abgeschnitten.
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.CanMinimize; // das Fenster liegt vorn: so kommt man ans Darunter, ohne es zu schließen
        Background = Palette.CreamBrush;
        Topmost = true;
        PixelTheme.Apply(this);
        Icon = CrabIcon.WindowIcon();
        // Esc geht eine Stufe zurück: erst aus dem Bearbeiten, dann zu.
        KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            if (_editing) { _name!.Text = _appliedName; DoneEditing(); } // ein halb getippter Name gilt nicht
            else Close();
        };

        var root = new StackPanel { Margin = new Thickness(20) };
        Content = root;

        // Kopf mit Vorschau: die Krabbe jubelt, solange das Fenster offen ist (außer Windows hat Animationen abgeschaltet)
        _head.Children.Add(_preview);
        _head.Children.Add(_bigPreview);
        // Titel in der Krabben-Pixelschrift (Raster wie das Sprite daneben); Screenreader bekommen den Klartext als Überschrift.
        var title = PixelFont.Create("Krabben-Lobby", Palette.Ink, PixelType.Unit(3));
        title.VerticalAlignment = VerticalAlignment.Center;
        title.Margin = new Thickness(12, 0, 0, 0);
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level1);
        _head.Children.Add(title);
        _title = title;
        var editTitle = PixelFont.Create("Deine Krabbe", Palette.Ink, PixelType.Unit(3));
        editTitle.VerticalAlignment = VerticalAlignment.Center;
        editTitle.Margin = title.Margin;
        editTitle.Visibility = Visibility.Collapsed;
        AutomationProperties.SetHeadingLevel(editTitle, AutomationHeadingLevel.Level1);
        _head.Children.Add(editTitle);
        _editTitle = editTitle;
        root.Children.Add(_head);

        // Name, Farbe und Zubehör lassen sich auch in der Lobby ändern: die anderen sehen es gleich.
        root.Children.Add(_identityPanel);
        // Eine wartende Einladung steht zuerst da, über Name und Knopf: sie ist der Grund, warum das Fenster offen ist.
        _offerLead.Visibility = Visibility.Collapsed;
        AutomationProperties.SetLiveSetting(_offerLead, AutomationLiveSetting.Polite);
        _identityPanel.Children.Add(_offerLead);
        _identityIntro = PixelType.Hint("In einer Lobby laufe ich auch über die Bildschirme deiner Freunde, und ihre Krabben über deinen.");
        _identityPanel.Children.Add(_identityIntro);
        // Name und Farbe sind schon gewählt (die Vorschau oben zeigt die Farbe): als eine Zeile "Du bist …" mit Ändern,
        // Feld und Farbfelder erst auf Wunsch. So steht beim Öffnen die Entscheidung im Vordergrund, nicht ein Formular.
        // In der Lobby steht "Ändern" an der eigenen Zeile der Spielerliste. Beim Bearbeiten ersetzt der Kopf "Deine Krabbe" die Zeile, "Fertig" steht unten.
        // Das Tippen für Freunde freizugeben wird erst in der Lobby gefragt, nicht vor dem Beitreten; bis dahin bleibt es aus.
        _name = new TextBox { Text = settings.Name, MaxLength = Protocol.MaxNameLength };
        AutomationProperties.SetName(_name, "Dein Name");
        _nameRun.Text = Protocol.SanitizeName(settings.Name);
        _name.TextChanged += (_, _) => _nameRun.Text = Protocol.SanitizeName(_name.Text);
        _appliedName = Protocol.SanitizeName(settings.Name);
        // Enter und Verlassen des Feldes übernehmen den Namen: nicht bei jedem Buchstaben, sonst sähen die anderen halbe Namen.
        // Beim ersten Mal ist der Name die einzige Frage: Enter lädt dann gleich ein oder tritt bei.
        _name.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            var main = _offer != null ? _joinBtn! : _newBtn!;
            if (_firstVisit && !_editing && main.IsEnabled) main.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            else ApplyIdentity();
        };
        _name.LostFocus += (_, _) => ApplyIdentity();

        var who = new TextBlock
        {
            Foreground = Ink, FontSize = PixelType.Body, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
        };
        who.Inlines.Add(new Run("Du bist "));
        who.Inlines.Add(_nameRun);
        _editBtn = new Button { Content = EditLabel, Style = (Style)FindResource("QuietButton"), Margin = new Thickness(8, 0, 0, 0) };
        AutomationProperties.SetName(_editBtn, EditName);
        DockPanel.SetDock(_editBtn, Dock.Right);
        _editBtn.Click += (_, _) => SetEditing(true);
        _whoRow = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
        _whoRow.Children.Add(_editBtn);
        _whoRow.Children.Add(who);
        _identityPanel.Children.Add(_whoRow);

        _editPanel.Visibility = Visibility.Collapsed;
        _editPanel.Margin = new Thickness(0, 6, 0, 0);
        _editPanel.Children.Add(PixelType.Label("Dein Name in der Lobby", new Thickness(0, 0, 0, 4)));
        _editPanel.Children.Add(_name);
        _lookPanel.Children.Add(PixelType.Label("Farbe", new Thickness(0, 10, 0, 0)));
        _lookPanel.Children.Add(_swatches);
        _lookPanel.Children.Add(PixelType.Label("Zubehör", new Thickness(0, 10, 0, 0)));
        _lookPanel.Children.Add(_replaceHint);
        // 49 Teile sind viel zum Rollen: ein Klick springt zur Gruppe und stellt die Tastatur gleich hinein.
        var jumps = new WrapPanel { Margin = new Thickness(-6, 0, 0, 2) };
        foreach (var (label, i) in new[] { "Hüte", "Kopf", "Gesicht", "Körper" }.Select((l, i) => (l, i)))
        {
            var jump = new Button { Content = label, Style = (Style)FindResource("QuietButton"), Margin = new Thickness(0, 0, 6, 0) };
            AutomationProperties.SetName(jump, label + ": dorthin springen");
            jump.Click += (_, _) =>
            {
                var (heading, tiles) = _hatGroups[i];
                _hatScroll.ScrollToVerticalOffset(heading.TranslatePoint(default, _hats).Y);
                _hatScroll.UpdateLayout(); // erst rollen: der Fokus schöbe sonst nur bis zur ersten Reihe
                tiles.Children[0].Focus();
            };
            jumps.Children.Add(jump);
        }
        KeyboardNavigation.SetTabNavigation(jumps, KeyboardNavigationMode.Once);
        KeyboardNavigation.SetDirectionalNavigation(jumps, KeyboardNavigationMode.Contained);
        _lookPanel.Children.Add(jumps);
        // Ein Tab-Halt für alle statt einer je Teil: darin geht es mit den Pfeiltasten weiter.
        KeyboardNavigation.SetTabNavigation(_hats, KeyboardNavigationMode.Once);
        KeyboardNavigation.SetDirectionalNavigation(_hats, KeyboardNavigationMode.Contained);
        _hatScroll.Content = _hats;
        _lookPanel.Children.Add(_hatScroll);
        _editPanel.Children.Add(_lookPanel);
        // Der Ausweg steht am Ende, wo man nach dem Aussuchen ankommt, und ist der einzige Hauptknopf dieser Ansicht.
        _doneBtn = new Button { Content = DoneLabel, Style = (Style)FindResource("PrimaryButton"), Margin = new Thickness(0, 16, 0, 0), Visibility = Visibility.Collapsed };
        _doneBtn.Click += (_, _) => DoneEditing();
        _editPanel.Children.Add(_doneBtn);
        _identityPanel.Children.Add(_editPanel);
        BuildSwatches();
        BuildHats();
        // Beim ersten Mal steht das Namensfeld offen: sonst heißen vier Freunde alle "Krabbe", ohne dass es jemand je gesehen hat.
        // Farbe hat der Rundgang schon gefragt, Zubehör steht im Menü unter "Aussehen …": so bleibt die Einladung ohne Scrollen im Bild.
        // Nur das Feld mit Beschriftung: kein "Du bist Krabbe" über "Krabbe" im Feld und kein "Fertig", bevor man etwas getan hat.
        // Einladen oder Beitreten bestätigt den Namen; dann wird daraus die Zeile "Du bist …" (siehe Refresh).
        if (!settings.NameChosen)
        {
            _firstVisit = true;
            _whoRow.Visibility = Visibility.Collapsed;
            _editPanel.Visibility = Visibility.Visible;
            _editPanel.Margin = new Thickness(0, 14, 0, 0);
            _lookPanel.Visibility = Visibility.Collapsed;
        }

        // --- nicht in Lobby: eine Hauptaktion. "Beitreten", wenn eine angeklickte Einladung wartet, sonst "Freunde einladen". ---
        _joinBtn = new Button { Content = "Beitreten", Style = (Style)FindResource("PrimaryButton"), Margin = new Thickness(0, 18, 0, 0), Visibility = Visibility.Collapsed };
        _joinBtn.Click += (_, _) =>
        {
            if (_offer == null) return;
            var (code, server) = Invite.Parse(_offer);
            Join(code, server); // sie bleibt stehen, bis man drin ist: nach einem Fehler genügt noch ein Klick
        };
        _declineBtn = new Button { Content = "Nein danke", Style = (Style)FindResource("QuietButton"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-6, 8, 0, 0), Visibility = Visibility.Collapsed };
        _declineBtn.Click += (_, _) => { _declineOffer(); Close(); };
        _newBtn = new Button { Content = InviteLabel, Style = (Style)FindResource("PrimaryButton"), Margin = new Thickness(0, 18, 0, 0) };
        _newBtn.Click += (_, _) => InviteFriends();
        _pasteBlock.Children.Add(PixelType.Hint("Link bekommen? Klick ihn an.", new Thickness(0, 10, 0, 0)));
        // Notlösung, falls das Anklicken nicht geht: gelesen wird die Zwischenablage nur bei diesem Klick.
        var paste = new Button { Content = "Link einfügen", Style = (Style)FindResource("QuietButton"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-6, 4, 0, 0) };
        paste.Click += (_, _) =>
        {
            var found = Invite.FromClipboard(serverKnown: !string.IsNullOrWhiteSpace(_settings.ServerUrl));
            if (found == null) { ShowOutNote("Kopier zuerst den Link.", error: true, fromSession: false); return; }
            var (code, server) = Invite.Parse(found);
            Join(code, server);
        };
        _pasteBlock.Children.Add(paste);
        // Meldungen (Fehler vom Server, "Einladung angekommen") stehen direkt bei den Knöpfen, nicht am Fensterende.
        _outNote = Note();
        _outPanel.Children.Add(_joinBtn);
        _outPanel.Children.Add(_newBtn);
        _outPanel.Children.Add(_pasteBlock);
        _outPanel.Children.Add(_outNote);
        _outPanel.Children.Add(_declineBtn);
        root.Children.Add(_outPanel);

        // --- in Lobby ---
        _copyBtn = new Button { Content = InviteLabel };
        // Erfolg wie Misserfolg stehen am Knopf selbst (nicht in der Statuszeile ganz unten), er ist für Screenreader eine Live-Region.
        AutomationProperties.SetLiveSetting(_copyBtn, AutomationLiveSetting.Polite);
        _copyBtn.Click += (_, _) => InviteFriends();
        _copyReset.Tick += (_, _) => { _copyReset.Stop(); _copyBtn.Content = InviteLabel; };
        // Wer eingeladen wurde und als Erster da ist, wartet auf den Gastgeber: solange gibt es etwas Schöneres zu tun als weiter einzuladen.
        _dressBtn = new Button { Content = "Krabbe anziehen", Style = (Style)FindResource("PrimaryButton"), Margin = new Thickness(0, 0, 0, 10) };
        _dressBtn.Click += (_, _) => SetEditing(true);
        _inviteBlock.Children.Add(_dressBtn);
        _inviteBlock.Children.Add(_copyBtn);
        _inviteHint = PixelType.Hint("", new Thickness(0, 6, 0, 0)); // Text setzt Refresh: eine Adresse nur für diesen Rechner ist eine Falle für Freunde
        _inviteBlock.Children.Add(_inviteHint);
        _inviteBlock.Children.Add(_aloneNote);

        _playersHeader = Label("");
        _playersBlock.Children.Add(_playersHeader);
        // Bei bis zu 16 Spielern scrollt die Liste, statt das Fenster über den Bildschirm wachsen zu lassen.
        _playerScroll.Content = _playerList;
        _playersBlock.Children.Add(_playerScroll);

        // Chat: die Zeile erscheint als Sprechblase über deiner Krabbe, bei allen in der Lobby.
        _talkBlock.Children.Add(Label("Chat"));
        _chatScroll.Content = _chatLines;
        _chatScroll.FocusVisualStyle = (Style)FindResource("PixelFocus");
        _chatScroll.Visibility = Visibility.Collapsed;
        AutomationProperties.SetName(_chatScroll, "Chatverlauf");
        _talkBlock.Children.Add(_chatScroll);
        var chatRow = new DockPanel();
        KeyboardNavigation.SetTabNavigation(chatRow, KeyboardNavigationMode.Local); // wie beim Beitreten: erst das Feld, dann der Knopf
        var sayBtn = new Button { Content = "Sagen", Margin = new Thickness(10, 0, 0, 0), Style = (Style)FindResource("PrimaryButton"), TabIndex = 1 };
        DockPanel.SetDock(sayBtn, Dock.Right);
        _chat = new TextBox { MaxLength = Protocol.MaxChatLength, VerticalContentAlignment = VerticalAlignment.Center, TabIndex = 0 };
        AutomationProperties.SetName(_chat, "Etwas sagen");
        _chat.Text = _session.ChatDraft; // ein halber Satz überlebt Esc und Schließen
        // Die Aufforderung steht im Feld, über dem Verlauf wäre sie weit weg vom Tippen; beim ersten Zeichen ist sie weg.
        var placeholder = PixelType.Hint("Etwas sagen", new Thickness(10, 0, 10, 0));
        placeholder.IsHitTestVisible = false;
        placeholder.VerticalAlignment = VerticalAlignment.Center;
        void SyncPlaceholder() => placeholder.Visibility = _chat.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        SyncPlaceholder();
        _chat.TextChanged += (_, _) => { _session.ChatDraft = _chat.Text; SyncPlaceholder(); };
        void Say()
        {
            if (_session.SendChat(_chat.Text)) _chat.Clear();
            else if (_session.Reconnecting) ShowNote(_chatNote, "Gerade keine Verbindung zur Lobby. Dein Text bleibt im Feld.", isError: true);
            else if (_chat.Text.Trim().Length > 0) ShowNote(_chatNote, "Nicht so schnell: eine Blase pro Sekunde.", isError: true);
            _chat.Focus();
        }
        _chat.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Say(); } };
        sayBtn.Click += (_, _) => Say();
        chatRow.Children.Add(sayBtn);
        var chatField = new Grid();
        chatField.Children.Add(_chat);
        chatField.Children.Add(placeholder);
        chatRow.Children.Add(chatField);
        _talkBlock.Children.Add(chatRow);
        _talkBlock.Children.Add(_chatNote);

        // Emotes: ein Klick, die eigene Krabbe zeigt es bei allen. Eine Reihe aus Gesichtern in der eigenen Farbe mit Wort darunter;
        // Nachäffen und Tanzen wirken auf andere und stehen darunter als leise Gruppe. Der Abstand kommt vom Rand der Knöpfe (-4 gleicht den letzten aus).
        var emoteRow = new UniformGrid { Columns = 6, Margin = new Thickness(0, 10, -4, 0) };
        foreach (var (key, label) in PetWindow.EmoteLabels)
        {
            var icon = new Image();
            RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.NearestNeighbor);
            _emoteIcons.Add((key, icon));
            var face = new Grid { Height = PixelType.Scaled(22) }; // gleiche Höhe, damit die Wörter auf einer Linie stehen
            face.Children.Add(icon);
            var stack = new StackPanel();
            stack.Children.Add(face);
            stack.Children.Add(new TextBlock { Text = label, FontSize = PixelType.Scaled(12), HorizontalAlignment = HorizontalAlignment.Center });
            var b = new Button { Content = stack, ToolTip = label, Padding = new Thickness(0, 3, 0, 2), Margin = new Thickness(0, 0, 4, 6) };
            AutomationProperties.SetName(b, label);
            b.Click += (_, _) => _session.SendEmote(key);
            emoteRow.Children.Add(b);
        }
        var quiet = (Style)FindResource("QuietButton");
        var withOthers = new WrapPanel { Margin = new Thickness(-6, 0, 0, 0) };
        var mock = new Button { Content = "Letzten Satz nachäffen", Style = quiet, Margin = new Thickness(0, 0, 12, 0) };
        mock.Click += (_, _) =>
        {
            if (_session.LastHeard == null) ShowNote(_chatNote, "Noch hat niemand etwas gesagt, das du nachäffen kannst.", isError: false);
            else if (!_session.SendMock()) ShowNote(_chatNote, "Nicht so schnell: eine Blase pro Sekunde.", isError: true);
        };
        withOthers.Children.Add(mock);
        var dance = new Button { Content = "Alle tanzen", Style = quiet };
        dance.Click += (_, _) => { if (!_session.SendDance()) ShowNote(_chatNote, "Nicht so schnell.", isError: true); };
        withOthers.Children.Add(dance);
        _talkBlock.Children.Add(emoteRow);
        _talkBlock.Children.Add(withOthers);

        _shareBlock = ShareBlock();

        // Ausgang, keine Hauptaktion: leise und links. Ein Klick genügt, "Freunde einladen" führt in dieselbe Lobby zurück, solange es sie gibt.
        var leave = new Button { Content = "Lobby verlassen", Style = quiet, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-6, 12, 0, 0) };
        leave.Click += async (_, _) => await _session.LeaveAsync();
        // Allein fehlt der Chat (siehe ArrangeIn), dann rückt "Freunde einladen" von selbst unter die Spielerliste.
        foreach (var part in new UIElement[] { _playersBlock, _talkBlock, _inviteBlock, _shareBlock, leave }) _inPanel.Children.Add(part);
        ArrangeIn(friends: false);
        root.Children.Add(_inPanel);

        _status = PixelType.Hint("", new Thickness(0, 14, 0, 0));
        _status.Visibility = Visibility.Collapsed; // leer nimmt die Zeile keinen Platz: sonst ist der untere Rand größer als der obere
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite); // Screenreader sagen Fehler und Status an (siehe Announce)
        root.Children.Add(_status);

        _noteClear.Tick += (_, _) => { _noteClear.Stop(); _chatNote.Visibility = _aloneNote.Visibility = Visibility.Collapsed; };

        // Das Menü der Krabbe kann dieselbe Einstellung ändern, solange dieses Fenster offen ist.
        Activated += (_, _) => SyncShares();
        _session.Changed += Refresh;
        Closed += (_, _) => { _cheer.Stop(); _noteClear.Stop(); _copyReset.Stop(); _session.Changed -= Refresh; SaveInputs(); };

        if (SystemParameters.ClientAreaAnimation)
        {
            _cheer.Tick += (_, _) => { _cheerFrame = !_cheerFrame; DrawPreview(); };
            _cheer.Start();
        }
        PixelChrome.Apply(this);
        DrawEmoteIcons();
        Refresh();
        if (_firstVisit) Loaded += (_, _) => FocusName();
    }

    /// <summary>Der Vorschlag "Krabbe" ist markiert: wer gleich tippt, ersetzt ihn.</summary>
    private void FocusName()
    {
        _name.Focus();
        _name.SelectAll();
    }

    private const string EditLabel = "Aussehen ändern", EditName = EditLabel + ": Name, Farbe und Zubehör", DoneLabel = "Fertig";

    /// <summary>Aus dem Menü gleich zu Farbe und Zubehör.</summary>
    /// <param name="closeAfter">Das Fenster ist nur dafür aufgegangen.</param>
    public void EditLook(bool closeAfter)
    {
        if (_editing) return;
        _lookOnly = closeAfter;
        SetEditing(true);
    }

    /// <summary>Das Fenster soll die Lobby zeigen, auch wenn es fürs Aussehen aufging.</summary>
    public void ShowLobby()
    {
        if (_lookOnly && _editing) SetEditing(false);
        _lookOnly = false;
    }

    private void DoneEditing()
    {
        if (_lookOnly) { ApplyIdentity(); Close(); }
        else SetEditing(false);
    }

    /// <summary>Name und Farbe auf- oder zuklappen; der Fokus folgt, damit er nicht ins Leere fällt.</summary>
    private void SetEditing(bool on)
    {
        _editing = on;
        // Vor der ersten Lobby steht das Namensfeld auch ohne Bearbeiten offen, dann aber ohne Farbe und Zubehör.
        _editPanel.Visibility = on || _firstVisit ? Visibility.Visible : Visibility.Collapsed;
        _lookPanel.Visibility = on || !_firstVisit ? Visibility.Visible : Visibility.Collapsed;
        _doneBtn.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        if (on)
        {
            SyncViews();
            FitHats();
            // Der Fokus rollt auch hin: man sieht sofort, was die Krabbe trägt.
            _hatGroups.SelectMany(g => g.Tiles.Children.OfType<RadioButton>()).FirstOrDefault(b => b.IsChecked == true)?.Focus();
        }
        else
        {
            ApplyIdentity();
            Refresh(); // die eigene Zeile trägt den neuen Namen
            UpdateLayout();
            if (_firstVisit) FocusName();
            else (_session.InLobby ? _selfEdit : _editBtn)?.Focus();
        }
    }

    /// <summary>Das Zubehör bekommt die Höhe, die der Bildschirm hergibt: bis zu sechs Reihen, sonst so viele, wie neben dem Rest Platz haben.</summary>
    private void FitHats()
    {
        double Room()
        {
            SyncViews();
            _hatScroll.MaxHeight = 0;
            UpdateLayout();
            return MaxHeight - ActualHeight - 16; // MaxHeight ist die Arbeitsfläche (siehe Native.ShowCentered)
        }
        _tight = false;
        double room = Room();
        if (room < PixelType.Scaled(240)) { _tight = true; room = Room(); }
        _hatScroll.MaxHeight = Math.Clamp(room, PixelType.Scaled(120), PixelType.Scaled(480));
        UpdateLayout();
        Interop.Native.KeepInWorkArea(this);
    }

    /// <summary>
    /// Was gerade Platz bekommt. Beim Bearbeiten von Name und Aussehen tritt der Rest zurück, sonst wächst das Fenster über den Bildschirm.
    /// Mit Freunden fehlt der Kopf: die eigene Krabbe steht schon in der Liste, Spieler und Chat brauchen die Höhe.
    /// </summary>
    private void SyncViews()
    {
        bool inLobby = _session.InLobby;
        bool headless = inLobby && _friendsHere == true && !_editing;
        _head.Visibility = headless ? Visibility.Collapsed : Visibility.Visible;
        _outPanel.Visibility = inLobby || _editing ? Visibility.Collapsed : Visibility.Visible;
        _inPanel.Visibility = inLobby && !_editing ? Visibility.Visible : Visibility.Collapsed;
        _inPanel.Margin = new Thickness(0, headless ? -14 : 0, 0, 0); // ohne Kopf braucht die erste Überschrift keinen Abstand nach oben
        _whoRow.Visibility = !_editing && !inLobby && !_firstVisit ? Visibility.Visible : Visibility.Collapsed;
        _identityIntro.Visibility = inLobby || _editing || _settings.NameChosen ? Visibility.Collapsed : Visibility.Visible; // wer schon in einer Lobby war, weiß, was das ist
        _preview.Visibility = _editing && !_tight ? Visibility.Collapsed : Visibility.Visible;
        _bigPreview.Visibility = _editing && !_tight ? Visibility.Visible : Visibility.Collapsed;
        _replaceHint.Visibility = _tight ? Visibility.Collapsed : Visibility.Visible;
        _title.Visibility = _editing ? Visibility.Collapsed : Visibility.Visible;
        _editTitle.Visibility = _editing ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Neuer Name: speichern und, in einer Lobby, den anderen sagen. Farbe und Zubehör gehen sofort, siehe BuildSwatches und BuildHats.</summary>
    private void ApplyIdentity()
    {
        var name = Protocol.SanitizeName(_name.Text);
        if (name == _appliedName) return;
        _appliedName = name;
        SaveInputs();
        if (_session.InLobby) _session.SendProfile();
    }

    private StackPanel ShareBlock()
    {
        var box = new CheckBox
        {
            Content = new TextBlock { Text = "Meine Scheren beim Tippen für die Lobby zeigen", TextWrapping = TextWrapping.Wrap },
            Margin = new Thickness(0, 16, 0, 0),
        };
        box.Click += (_, _) =>
        {
            _settings.ShareTyping = box.IsChecked == true;
            _settings.Save();
            SyncShares();
        };
        var hint = PixelType.Hint("", new Thickness(32, 2, 0, 0)); // Text setzt SyncShares
        _shares.Add((box, hint));
        SyncShares();

        var block = new StackPanel();
        block.Children.Add(box);
        block.Children.Add(hint);
        return block;
    }

    private void SyncShares()
    {
        foreach (var (box, hint) in _shares)
        {
            box.IsChecked = _settings.ShareTyping;
            // Reagiert die Krabbe nicht aufs Tippen, gibt es nichts freizugeben: nur eine Zeile, kein Knopf.
            // Wer sich dagegen entschieden hat, wird hier nicht noch einmal gefragt; das Einschalten steht im Menü.
            var on = _settings.ShowTyping;
            box.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            // Mit Freunden zählt der Platz: der Satz steht dann als Tooltip (und für Screenreader) am Haken.
            bool compact = _friendsHere == true;
            box.Margin = new Thickness(0, compact ? 12 : 16, 0, 0);
            hint.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            hint.Margin = on ? new Thickness(32, 2, 0, 0) : new Thickness(0, 16, 0, 0);
            hint.Text = on
                ? (_settings.ShareTyping
                    ? "Ich zeige deinen Freunden, wann du tippst. Welche Taste, verrate ich nie."
                    : "Ich verrate niemandem, wann du tippst.")
                : "Ich reagiere gerade nicht aufs Tippen, also sieht auch niemand etwas davon. Einschalten: mein Menü, „Tippen“.";
            box.ToolTip = compact ? hint.Text : null;
            AutomationProperties.SetHelpText(box, hint.Text);
        }
    }

    /// <summary>
    /// Allein ist "Freunde einladen" die Hauptaktion, Chat, Emotes und die Tipp-Freigabe beträfen niemanden: sie fehlen.
    /// Mit Freunden kehrt es sich um: Spieler und Chat oben, Einladen nur noch für Nachzügler als zweitrangiger Knopf.
    /// Umgestellt wird nur, wenn sich das ändert, nicht bei jedem Refresh.
    /// </summary>
    private void ArrangeIn(bool friends)
    {
        if (_friendsHere == friends) return;
        _friendsHere = friends;
        _talkBlock.Visibility = friends ? Visibility.Visible : Visibility.Collapsed;
        _shareBlock.Visibility = _talkBlock.Visibility; // wem die Scheren gezeigt würden, ist allein niemand da
        _inviteBlock.Margin = new Thickness(0, friends ? 14 : 12, 0, 0);
        SyncShares();
    }

    private bool _wasInLobby;

    /// <summary>
    /// Einladung aus einem angeklickten Link: es fehlt nur noch der Name und "Beitreten". Solange sie wartet, ist das die einzige Hauptaktion.
    /// </summary>
    /// <param name="lead">Der Satz der Krabbe dazu, z. B. "Du bist eingeladen."</param>
    public void OfferInvite(string link, string lead)
    {
        if (_session.InLobby || Invite.Parse(link).Server == null) return;
        ShowLobby();
        if (_editing) SetEditing(false); // sonst läge die Einladung unsichtbar hinter Farbe und Zubehör
        _offer = link;
        _offerLead.Text = lead;
        _outNote.Visibility = Visibility.Collapsed; // eine alte Meldung gehört nicht zu dieser Einladung
        SyncOffer();
        Raise(_offerLead);
        if (_firstVisit) FocusName(); else _joinBtn.Focus();
    }

    /// <summary>Die wartende Einladung ist erledigt (beigetreten oder "Nein danke").</summary>
    public void ClearInvite()
    {
        if (_offer == null) return;
        _offer = null;
        SyncOffer();
        _outNote.Visibility = Visibility.Collapsed;
    }

    private void SyncOffer()
    {
        _offerLead.Visibility = _joinBtn.Visibility = _declineBtn.Visibility = _offer != null ? Visibility.Visible : Visibility.Collapsed;
        _newBtn.Visibility = _pasteBlock.Visibility = _offer == null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Join(string code, string? server)
    {
        SaveInputs(nameChosen: true);
        _outNote.Visibility = Visibility.Collapsed;
        // Die Adresse aus dem Link gilt nur für diesen Versuch: gespeichert wird sie erst, wenn der Beitritt geklappt hat (siehe LobbySession).
        _ = _session.JoinAsync(code, server);
    }

    private void InviteFriends()
    {
        SaveInputs(nameChosen: true); // das Namensfeld stand offen: der Name gilt als gewählt
        _outNote.Visibility = Visibility.Collapsed;
        _invite(copied =>
        {
            _copyBtn.Content = copied ? "Link kopiert!" : "Belegt, nochmal klicken"; // ein anderes Programm hält die Zwischenablage
            _copyReset.Stop();
            _copyReset.Start();
            Raise(_copyBtn);
        });
    }

    private void ShowOutNote(string text, bool error, bool fromSession)
    {
        _outNote.Text = text;
        Mark(_outNote, error);
        _outNote.Visibility = Visibility.Visible;
        _errorFromSession = fromSession;
        Raise(_outNote);
    }

    /// <summary>Fehler tragen Fehlerfarbe und halbfette Schrift: Wer Rotbraun und Terrakotta nicht unterscheidet, erkennt sie an der Schrift.</summary>
    private static void Mark(TextBlock t, bool error)
    {
        t.Foreground = error ? ErrorInk : Hint;
        t.FontWeight = error ? FontWeights.SemiBold : FontWeights.Normal;
    }

    /// <summary>
    /// Statusmeldung setzen und Screenreadern ansagen: LiveSetting allein sagt nur, wie wichtig die Region ist,
    /// das Ereignis muss ausgelöst werden.
    /// </summary>
    private void Announce(string text, bool isError)
    {
        SetStatusText(text);
        Mark(_status, isError);
        _statusIsError = isError;
        Raise(_status);
    }

    private static void Raise(UIElement region)
    {
        if (AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
            UIElementAutomationPeer.CreatePeerForElement(region)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private static TextBlock Note()
    {
        var note = PixelType.Hint("", new Thickness(0, 4, 0, 0));
        note.Visibility = Visibility.Collapsed;
        AutomationProperties.SetLiveSetting(note, AutomationLiveSetting.Polite);
        return note;
    }

    /// <summary>Kurze Rückmeldung direkt beim Auslöser; sie räumt sich selbst weg.</summary>
    private void ShowNote(TextBlock note, string text, bool isError)
    {
        note.Text = text;
        Mark(note, isError);
        note.Visibility = Visibility.Visible;
        _noteClear.Stop();
        _noteClear.Start();
        Raise(note);
    }

    private void SetStatusText(string text)
    {
        _status.Text = text;
        _status.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <param name="nameChosen">Die Person hat das Namensfeld gesehen und lädt ein oder tritt bei: der Name gilt als gewählt.</param>
    private void SaveInputs(bool nameChosen = false)
    {
        if (nameChosen) _settings.NameChosen = true;
        _settings.Name = Protocol.SanitizeName(_name.Text);
        _settings.Save();
    }

    private void DrawPreview()
    {
        // Die Krabbe oben spiegelt den Zustand: bei Fehler besorgt (Sorgenfalten, Schnute), ohne Verbindung müde, sonst jubelnd.
        var pose = _session.LastError != null ? new CrabPose()
            : _session.Reconnecting ? new CrabPose(Eyes: Eyes.Sleep)
            : new CrabPose(Eyes: Eyes.Happy, Cheeks: true, Arms: _cheerFrame ? Arms.Down : Arms.Up, Bob: _cheerFrame ? 1 : 0);
        var grid = CrabSprites.Compose(pose, _settings.Hat);
        if (_session.LastError != null) // Brauen innen hochgezogen, Mundwinkel unten: "Augen zu" allein sah verschlafen aus
        {
            foreach (int eye in new[] { 6 + CrabSprites.Pad, 13 + CrabSprites.Pad }) // Augen einen Pixel kleiner, sonst wachsen Braue und Auge zusammen
                if (_settings.Hat != "brille" && grid[eye, 7 + CrabSprites.Pad] == 'D') grid[eye, 7 + CrabSprites.Pad] = 'O';
            foreach (var (x, y) in new[] { (5, 6), (6, 6), (7, 5), (12, 5), (13, 6), (14, 6), (8, 11), (9, 10), (10, 10), (11, 11) })
                if (grid[x + CrabSprites.Pad, y + CrabSprites.Pad] is 'O' or 'S') grid[x + CrabSprites.Pad, y + CrabSprites.Pad] = 'D'; // nie übers Zubehör malen
        }
        _preview.Source = _bigPreview.Source = SpriteRenderer.Create(grid, PetColors.Palette(_settings.Color));
    }

    private void DrawEmoteIcons()
    {
        foreach (var (key, icon) in _emoteIcons)
        {
            var bmp = SpriteRenderer.Create(EmoteIcons.For(key), PetColors.Palette(_settings.Color));
            if (icon.Source == null) PixelType.SnapPixels(icon, bmp.PixelWidth, bmp.PixelHeight, PixelType.Unit(2));
            icon.Source = bmp;
        }
    }

    /// <summary>Farbfelder als Radiogruppe: Pfeiltasten wechseln, jedes Feld hat einen Namen, die Auswahl zeigt Ring und Häkchen.</summary>
    private void BuildSwatches()
    {
        _swatches.Children.Clear();
        var style = (Style)FindResource("Swatch");
        foreach (var c in PetColors.All)
        {
            var key = c.Key;
            var b = new RadioButton
            {
                GroupName = "crab-color", Style = style, Background = new SolidColorBrush(c.Main),
                IsChecked = key == _settings.Color, ToolTip = c.Label,
                Margin = new Thickness(0, 4, 6, 0),
            };
            AutomationProperties.SetName(b, "Farbe " + c.Label); // die Gruppe hat sonst keinen Namen: "Farbe Orange", nicht nur "Orange"
            b.Checked += (_, _) =>
            {
                if (key == _settings.Color) return;
                _settings.Color = key;
                _settings.Save();
                _colorChanged();
                DrawPreview();
                BuildHats(); // die Vorschauen des Zubehörs tragen die neue Farbe
                DrawEmoteIcons();
                _session.SendProfile(); // in einer Lobby sehen es die anderen gleich
            };
            _swatches.Children.Add(b);
        }
        DrawPreview();
    }

    /// <summary>Zubehör als Radiogruppe wie die Farben; jedes Feld zeigt die eigene Krabbe damit, "Keins" ohne.</summary>
    private void BuildHats()
    {
        _hats.Children.Clear();
        _hatGroups.Clear();
        Fill("Hüte", Accessories.All.Where(a => a.Spot == Spot.Hat).Select(a => ((string?)a.Key, a.Label)).Prepend((null, "Keins")));
        foreach (var (spot, heading) in new[] { (Spot.Top, "Auf dem Kopf"), (Spot.Face, "Gesicht"), (Spot.Body, "Körper") })
            Fill(heading, Accessories.All.Where(a => a.Spot == spot).Select(a => ((string?)a.Key, a.Label)));
    }

    private void Fill(string heading, IEnumerable<(string? Key, string Label)> choices)
    {
        var title = PixelType.Hint(heading, new Thickness(0, _hatGroups.Count == 0 ? 0 : 12, 0, 0));
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level2);
        _hats.Children.Add(title);
        var tiles = new UniformGrid { Columns = 4 };
        _hatGroups.Add((title, tiles));
        _hats.Children.Add(tiles);
        var style = (Style)FindResource("PictureChoice");
        foreach (var (key, label) in choices)
        {
            var picture = new Image { Source = SpriteRenderer.Create(CrabSprites.Compose(new CrabPose(), key), PetColors.Palette(_settings.Color)) };
            PixelType.SnapPixels(picture, CrabSprites.W, CrabSprites.H, PixelType.Unit(2));
            RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.NearestNeighbor);
            var stack = new StackPanel(); // Wort unter dem Bild wie bei den Emotes: sonst ist "Keins" nur eine weitere Krabbe
            stack.Children.Add(picture);
            stack.Children.Add(new TextBlock { Text = label, Foreground = Ink, FontSize = PixelType.Scaled(12), HorizontalAlignment = HorizontalAlignment.Center });
            var b = new RadioButton
            {
                GroupName = "crab-hat", Style = style, Content = stack, IsChecked = key == _settings.Hat,
                TabIndex = key == _settings.Hat ? 0 : 1, // Tab landet auf dem getragenen Teil, nicht auf "Keins"
                Margin = new Thickness(0, 4, 2, 0),
            };
            AutomationProperties.SetName(b, "Zubehör " + label);
            b.Checked += (_, _) =>
            {
                if (key == _settings.Hat) return;
                _settings.Hat = key;
                _settings.Save();
                _colorChanged();
                DrawPreview();
                _session.SendProfile();
            };
            tiles.Children.Add(b);
        }
    }

    private const string ConnectText = "Verbinde mit dem Server …", ReconnectText = "Verbindung verloren, verbinde neu …";
    private bool ShowsProgress => _status.Text is ConnectText or ReconnectText;

    private void Refresh()
    {
        DrawPreview();
        bool inLobby = _session.InLobby;
        if (_firstVisit && _settings.NameChosen)
        {
            // Name bestätigt (eingeladen oder beigetreten): das Feld klappt zur Zeile "Du bist …" zusammen.
            _firstVisit = false;
            _editPanel.Visibility = Visibility.Collapsed;
            _editPanel.Margin = new Thickness(0, 6, 0, 0);
        }
        _joinBtn.IsEnabled = _declineBtn.IsEnabled = _newBtn.IsEnabled = _pasteBlock.IsEnabled = !_session.Busy;

        if (inLobby)
        {
            ClearInvite(); // beigetreten, hier oder über die Frage der Krabbe
            bool friends = _session.Players.Count > 0;
            bool waiting = !friends && _session.CameByInvite; // eingeladen, aber der Gastgeber ist noch nicht da
            ArrangeIn(friends);
            _dressBtn.Visibility = waiting ? Visibility.Visible : Visibility.Collapsed;
            _copyBtn.Style = (Style)FindResource(friends || waiting ? (object)typeof(Button) : "PrimaryButton");
            bool localOnly = Invite.IsLocalOnly(_session.Server);
            _inviteHint.Text = localOnly
                ? "Achtung: Die Server-Adresse zeigt auf diesen Rechner (localhost). Freunde kommen damit nicht in die Lobby."
                : "Schick den Link deinen Freunden. Ein Klick darauf bringt sie her.";
            // Mit Freunden in der Lobby ist die Erklärung erledigt; nur die Warnung bleibt.
            _inviteHint.Visibility = localOnly || (!friends && !waiting) ? Visibility.Visible : Visibility.Collapsed;
            Mark(_inviteHint, localOnly);
            int count = _session.Players.Count + 1;
            // Ohne Verbindung wissen wir nicht, wer da ist: keine Zahl und kein "Noch niemand da", die beides falsch behaupteten.
            _playersHeader.Text = _session.Reconnecting ? "Spieler" : $"Spieler ({count}/{Protocol.MaxPlayers})";
            ShowPlayers();
            ShowChat();
        }
        SyncViews();

        if (_wasInLobby && !inLobby)
        {
            _chat.Clear(); // der Entwurf gehörte zur alten Lobby
            _outNote.Visibility = Visibility.Collapsed;
        }
        _wasInLobby = inLobby;

        if (_session.LastError == null)
        {
            _errorHandled = null;
            if (_errorFromSession) { _outNote.Visibility = Visibility.Collapsed; _errorFromSession = false; } // neuer Versuch: der alte Fehler ist erledigt
        }

        if (_session.LastError != null)
        {
            // Der Versuch ist gescheitert: "Verbinde mit dem Server …" ist erledigt und stünde sonst unter dem Fehler weiter.
            if (ShowsProgress) { SetStatusText(""); _statusIsError = false; }
            if (_errorHandled != _session.LastError) // einmal je Fehler
            {
                _errorHandled = _session.LastError;
                if (_session.LastError == LobbySession.GoneText) ClearInvite(); // noch ein Klick brächte nichts
                ShowOutNote(_session.LastError, error: true, fromSession: true);
            }
        }
        else if (_session.Reconnecting)
        {
            if (_status.Text != ReconnectText) Announce(ReconnectText, isError: false);
        }
        else if (_session.Busy)
        {
            if (_status.Text != ConnectText) Announce(ConnectText, isError: false);
        }
        else if (_statusIsError || ShowsProgress)
        {
            SetStatusText(""); // alte Fehler und Fortschritt räumen sich selbst weg
            _statusIsError = false;
        }
    }

    /// <summary>
    /// Nur neu bauen, wenn sich etwas geändert hat: sonst verlöre der Knopf mit dem Tastaturfokus ihn bei jeder Meldung vom Server.
    /// Ändert sich wirklich etwas, bekommt derselbe Spieler den Fokus zurück.
    /// </summary>
    private void ShowPlayers()
    {
        var shown = string.Join("\n", _session.Players.Select(p => $"{p.Id}|{p.Name}|{p.Color}|{p.Hat}")
            .Prepend($"{_settings.Name}|{_settings.Color}|{_settings.Hat}|{_session.Reconnecting}|{_session.CameByInvite}"));
        if (shown == _playersShown) return;
        _playersShown = shown;
        var focused = FocusedKey(_playerButtons);
        _playerButtons.Clear();
        _playerList.Children.Clear();
        _playerList.Children.Add(PlayerRow(_settings.Name + " (du)", _settings.Color, _settings.Hat, null));
        foreach (var p in _session.Players) _playerList.Children.Add(PlayerRow(p.Name, p.Color, p.Hat, p.Id));
        if (_session.Reconnecting)
            _playerList.Children.Add(PixelType.Hint("Die anderen sind gleich wieder da, sobald die Verbindung steht.", new Thickness(0, 6, 0, 0)));
        else if (_session.Players.Count == 0)
            _playerList.Children.Add(PixelType.Hint(_session.CameByInvite ? "Du bist drin! Noch ist niemand da. Ich sage Bescheid, sobald jemand kommt." : "Noch niemand da.", new Thickness(0, 6, 0, 0)));
        Refocus(_playerButtons, focused, _selfEdit);
    }

    private static string? FocusedKey(Dictionary<string, Button> buttons) => buttons.FirstOrDefault(b => b.Value.IsKeyboardFocused).Key;

    private void Refocus(Dictionary<string, Button> buttons, string? key, Button? fallback)
    {
        if (key == null) return;
        UpdateLayout();
        (buttons.GetValueOrDefault(key) ?? fallback)?.Focus();
    }

    private void ShowChat()
    {
        var log = _session.ChatLog;
        if (log.SequenceEqual(_chatShown)) return;
        _chatShown = log;
        _chatLines.Children.Clear();
        foreach (var line in log)
        {
            var t = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = PixelType.Body, Foreground = Ink, Margin = new Thickness(0, 2, 0, 0) };
            t.Inlines.Add(new Run(line.Name + ": ") { FontWeight = FontWeights.SemiBold });
            t.Inlines.Add(new Run(line.Text));
            _chatLines.Children.Add(t);
        }
        _chatScroll.Visibility = log.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        _chatScroll.ScrollToEnd();
    }

    /// <summary>Spielerzeile mit der Mini-Krabbe in der Farbe des Spielers statt eines bunten Quadrats.</summary>
    /// <param name="id">Id des Spielers; bei einem selbst null: statt des Aktionsmenüs steht dort "Aussehen ändern".</param>
    private UIElement PlayerRow(string name, string color, string? hat, string? id)
    {
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4) }; // knapp, der Chat braucht die Höhe: nur so viel, dass Hörner nicht an der Krabbe darüber kleben
        if (id != null)
        {
            // Dieselben Aktionen wie der Rechtsklick auf die Krabbe, aber auch per Tastatur erreichbar.
            var actions = new Button { Content = "Aktionen", Style = (Style)FindResource("QuietButton"), Margin = new Thickness(8, 0, 0, 0) };
            _playerButtons[id] = actions;
            AutomationProperties.SetName(actions, $"Aktionen für {name}");
            actions.Click += (_, _) =>
            {
                var items = _session.PlayerMenu(id);
                if (items.Count == 0) return;
                var menu = new ContextMenu { PlacementTarget = actions, Placement = PlacementMode.Bottom };
                PixelTheme.Apply(menu);
                PixelMenu.Fill(menu.Items, items);
                menu.IsOpen = true;
            };
            DockPanel.SetDock(actions, Dock.Right);
            row.Children.Add(actions);
        }
        else
        {
            _selfEdit = new Button { Content = EditLabel, Style = (Style)FindResource("QuietButton"), Margin = new Thickness(8, 0, 0, 0) };
            _playerButtons[""] = _selfEdit;
            AutomationProperties.SetName(_selfEdit, EditName);
            _selfEdit.Click += (_, _) => SetEditing(true);
            DockPanel.SetDock(_selfEdit, Dock.Right);
            row.Children.Add(_selfEdit);
        }
        var who = new StackPanel { Orientation = Orientation.Horizontal };
        who.Children.Add(MiniCrab(color, hat));
        who.Children.Add(new TextBlock
        {
            Text = name, Margin = new Thickness(10, 0, 0, 0), FontSize = PixelType.Body, Foreground = Ink,
            VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = PixelType.Scaled(170),
        });
        row.Children.Add(who);
        return row;
    }

    private Image MiniCrab(string color, string? hat)
    {
        var key = color + "/" + hat;
        if (!_miniCrabs.TryGetValue(key, out var src))
        {
            var bmp = SpriteRenderer.Create(CrabSprites.Compose(new CrabPose(), hat), PetColors.Palette(color));
            bmp.Freeze();
            _miniCrabs[key] = src = bmp;
        }
        var img = new Image { Source = src };
        PixelType.SnapPixels(img, CrabSprites.W, CrabSprites.H, PixelType.Unit(2));
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
        return img;
    }

    /// <summary>"Etwas sagen" aus dem Menü: gleich ins Chat-Feld tippen.</summary>
    public void FocusChat()
    {
        if (_editing) SetEditing(false);
        if (_friendsHere != true) { ShowNote(_aloneNote, "Noch niemand da, der es lesen könnte.", isError: false); return; } // der Chat ist allein ausgeblendet
        if (IsLoaded) _chat.Focus();
        else Loaded += (_, _) => _chat.Focus();
    }

    /// <summary>Feldname: Tinte und halbfett, damit er sich vom grauen Erklärtext unterscheidet.</summary>
    private static TextBlock Label(string text) => PixelType.Label(text, new Thickness(0, 14, 0, 4));
}
