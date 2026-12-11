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

/// <summary>Kleines Fenster zum Erstellen/Beitreten einer Lobby per Einladungscode.</summary>
public sealed class LobbyWindow : Window
{
    private static Brush Ink => Palette.InkBrush;
    private static Brush Hint => Palette.HintBrush;
    private static Brush ErrorInk => Palette.ErrorBrush;

    private readonly AppSettings _settings;
    private readonly LobbySession _session;
    private readonly Action _colorChanged;

    private readonly TextBox _name, _server, _codeInput, _chat;
    private readonly Image _preview = MakePreview();

    private static Image MakePreview()
    {
        var img = new Image();
        PixelType.SnapPixels(img, CrabSprites.W, CrabSprites.H, 3);
        return img;
    }
    // Zehn Farben passen nicht in eine Zeile: 5 × 46 DIP (Feld 40 + Abstand 6) bricht genau in 5 + 5, statt 7 + 3.
    private readonly WrapPanel _swatches = new() { Width = PixelType.Scaled(5 * 46), HorizontalAlignment = HorizontalAlignment.Left };
    private readonly UniformGrid _hats = new() { Columns = 4 };
    private TextBlock _identityIntro = null!;
    private string _appliedName; // zuletzt gespeicherter Name: nur eine echte Änderung geht an die Lobby
    private readonly StackPanel _identityPanel = new(), _editPanel = new(), _lookPanel = new();
    private readonly ScrollViewer _playerScroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = PixelType.Scaled(152), Focusable = false, Margin = new Thickness(-4, 0, -4, 0) };
    private readonly System.Windows.Documents.Run _nameRun = new() { FontWeight = FontWeights.SemiBold };
    private readonly Button _editBtn, _doneBtn;
    private readonly UIElement _title, _editTitle; // beim Bearbeiten heißt der Kopf "Deine Krabbe"
    private readonly StackPanel _outPanel = new(), _inPanel = new(), _codeBlock = new(), _playersBlock = new(), _talkBlock = new();
    private readonly StackPanel _playerList = new() { Margin = new Thickness(4) }; // Rand: der Tastaturring wird sonst vom Rollbereich abgeschnitten
    private readonly StackPanel _head = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
    private readonly StackPanel _chatLines = new() { Margin = new Thickness(4, 0, 4, 2) };
    // Fokussierbar: ohne Maus rollt man den Verlauf mit den Pfeiltasten.
    private readonly ScrollViewer _chatScroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = PixelType.Scaled(126), IsTabStop = true, Margin = new Thickness(-4, 0, -4, 6) };
    private IReadOnlyList<LobbySession.ChatLine> _chatShown = Array.Empty<LobbySession.ChatLine>();
    private readonly TextBlock _chatNote = Note(), _aloneNote = Note(); // Meldungen stehen dort, wo man geklickt hat
    private readonly DispatcherTimer _noteClear = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly List<(string Key, Image Icon)> _emoteIcons = new();
    private TextBlock _codeLabel = null!;
    private Button _leaveBtn = null!;
    private Button? _selfEdit;
    private readonly Dictionary<string, Button> _playerButtons = new(), _lobbyButtons = new();
    private string? _playersShown, _lobbiesShown;
    private bool _editing; // Name und Aussehen offen: der Rest tritt zurück
    private StackPanel _shareBlock = null!;
    private bool? _friendsHere;
    private DockPanel _whoRow = null!;
    private bool _firstVisit; // Name noch nie bestätigt: nur das Namensfeld, ohne "Du bist …"-Zeile
    private readonly TextBlock _playersHeader, _status;
    private readonly Border _codeHost = new() { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
    private string? _codeShown;
    private readonly Button _createBtn, _joinBtn;
    private Button _copyBtn = null!;
    private const string CopyLabel = "Einladung kopieren";
    private readonly DispatcherTimer _copyReset = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly StackPanel _createBlock = new(), _joinBlock = new(), _listBlock = new(), _lobbyRows = new();
    private readonly CheckBox _public;
    private readonly TextBlock _joinNote, _serverNote, _inviteHint, _joinLabel, _noInvite;
    private readonly TextBlock _publicHint;
    private readonly DockPanel _codeLine = new();
    private string? _prefilled; // was zuletzt aus der Zwischenablage ins Feld kam: nur das darf überschrieben werden, nie Eigenes
    private readonly Expander _serverExpander;
    private readonly List<(CheckBox Box, TextBlock Hint)> _shares = new(); // eine Einstellung, zwei Plätze (außerhalb und in der Lobby)
    private readonly DispatcherTimer _cheer = new() { Interval = TimeSpan.FromMilliseconds(650) };
    private readonly Dictionary<string, ImageSource> _miniCrabs = new();
    private bool _serverProblemShown, _cheerFrame, _statusIsError;
    private bool _createAttempt;      // der letzte Versuch war "Neue Lobby erstellen": sein Fehler gehört unter diesen Knopf
    private TextBlock _createNote = null!;
    private string? _joinErrorHandled;
    private bool _joinErrorFromSession;// der Fehler unter dem Feld kam vom Server und räumt sich beim nächsten Versuch selbst weg

    public LobbyWindow(AppSettings settings, LobbySession session, Action colorChanged)
    {
        _settings = settings;
        _session = session;
        _colorChanged = colorChanged;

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
        KeyDown += (_, e) => { if (e.Key != Key.Escape) return; e.Handled = true; if (_editing) SetEditing(false); else Close(); };
        RenderOptions.SetBitmapScalingMode(_preview, BitmapScalingMode.NearestNeighbor);

        var root = new StackPanel { Margin = new Thickness(20) };
        Content = root;

        // Kopf mit Vorschau: die Krabbe jubelt, solange das Fenster offen ist (außer Windows hat Animationen abgeschaltet)
        _head.Children.Add(_preview);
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
        _name.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; ApplyIdentity(); } };
        _name.LostFocus += (_, _) => ApplyIdentity();

        var who = new TextBlock
        {
            Foreground = Ink, FontSize = PixelType.Body, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
        };
        who.Inlines.Add(new Run("Du bist "));
        who.Inlines.Add(_nameRun);
        _editBtn = new Button { Content = EditLabel, Style = (Style)FindResource("QuietButton"), Margin = new Thickness(8, 0, 0, 0) };
        AutomationProperties.SetName(_editBtn, "Name, Farbe und Zubehör deiner Krabbe ändern");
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
        _lookPanel.Children.Add(_hats);
        _editPanel.Children.Add(_lookPanel);
        // Der Ausweg steht am Ende, wo man nach dem Aussuchen ankommt, und ist der einzige Hauptknopf dieser Ansicht.
        _doneBtn = new Button { Content = DoneLabel, Style = (Style)FindResource("PrimaryButton"), Margin = new Thickness(0, 16, 0, 0), Visibility = Visibility.Collapsed };
        _doneBtn.Click += (_, _) => SetEditing(false);
        _editPanel.Children.Add(_doneBtn);
        _identityPanel.Children.Add(_editPanel);
        BuildSwatches();
        BuildHats();
        // Beim ersten Mal steht das Namensfeld offen: sonst heißen vier Freunde alle "Krabbe", ohne dass es jemand je gesehen hat.
        // Farbe hat der Rundgang schon gefragt, Zubehör findet, wer "Ändern" öffnet: so bleibt die Einladung ohne Scrollen im Bild.
        // Nur das Feld mit Beschriftung: kein "Du bist Krabbe" über "Krabbe" im Feld und kein "Fertig", bevor man etwas getan hat.
        // Erstellen oder Beitreten bestätigt den Namen; dann wird daraus die Zeile "Du bist … · Ändern" (siehe Refresh).
        if (!settings.NameChosen)
        {
            _firstVisit = true;
            _whoRow.Visibility = Visibility.Collapsed;
            _editPanel.Visibility = Visibility.Visible;
            _editPanel.Margin = new Thickness(0, 14, 0, 0);
            _lookPanel.Visibility = Visibility.Collapsed;
        }

        // Es gibt keinen voreingestellten Server: die Adresse kommt mit der ersten Einladung. Eintippen muss sie nur, wer einen eigenen betreibt.
        // Darum zugeklappt unter den Aktionen (siehe ArrangeOut); es klappt nur auf, wenn eine eigene Adresse nicht stimmt (siehe Refresh).
        _serverExpander = new Expander { Margin = new Thickness(0, 12, 0, 0), Header = "Eigener Server" };
        _server = new TextBox { Text = settings.ServerUrl, Margin = new Thickness(0, 4, 0, 0) };
        AutomationProperties.SetName(_server, "Server-Adresse");
        var serverBox = new StackPanel();
        serverBox.Children.Add(PixelType.Label("Server-Adresse", new Thickness(0, 6, 0, 4)));
        serverBox.Children.Add(_server);
        // Ein Serverfehler gehört direkt unter das Feld, nicht ans Fensterende hinter Erklärtext und Beispiel.
        _serverNote = PixelType.Hint("", new Thickness(0, 4, 0, 0));
        Mark(_serverNote, error: true);
        _serverNote.Visibility = Visibility.Collapsed;
        AutomationProperties.SetLiveSetting(_serverNote, AutomationLiveSetting.Polite);
        serverBox.Children.Add(_serverNote);
        // Das Feld zeigt die Adresse, die gerade gilt; der Satz sagt, wann man sie anfasst (nie, außer mit eigenem Server) und wie man zurückkommt.
        serverBox.Children.Add(PixelType.Hint("Nur für einen Server, den du selbst betreibst. Sonst bringt die erste Einladung die Adresse mit.", new Thickness(0, 4, 0, 0)));
        _serverExpander.Content = serverBox;

        // --- nicht in Lobby: genau eine Hauptaktion. Beitreten, wenn eine Einladung bereitliegt oder noch kein Server bekannt ist, sonst Erstellen. ---
        _createBtn = new Button { Content = "Neue Lobby erstellen" };
        _createBtn.Click += async (_, _) => { SaveInputs(nameChosen: true); HideJoinNote(); _createAttempt = true; await _session.CreateAsync(_settings.PublicLobby); };
        _createBlock.Children.Add(_createBtn);
        // Ohne Server kann Erstellen nur scheitern: dann fehlt der Block ganz (statt gesperrt mit Begründung), siehe SyncCreate.
        _public = new CheckBox
        {
            Content = new TextBlock { Text = "In „Offene Lobbys“ zeigen", TextWrapping = TextWrapping.Wrap },
            IsChecked = settings.PublicLobby, Margin = new Thickness(0, 6, 0, 0),
        };
        // Die Folge steht direkt am Knopf, in beiden Stellungen: wer erstellt, soll wissen, wer hineinkommt.
        _publicHint = PixelType.Hint("", new Thickness(32, 2, 0, 0));
        void SyncPublicHint() => _publicHint.Text = _public.IsChecked == true
            ? "Jeder auf diesem Server kann ohne Code beitreten."
            : "Nur wer deine Einladung hat, kommt hinein.";
        SyncPublicHint();
        _public.Click += (_, _) => { _settings.PublicLobby = _public.IsChecked == true; _settings.Save(); SyncPublicHint(); };
        _createBlock.Children.Add(_public);
        _createBlock.Children.Add(_publicHint);
        // Ein Fehler beim Erstellen (Server voll, Lobby weg) steht unter dem Knopf, der ihn ausgelöst hat, nicht unter dem Einladungsfeld.
        _createNote = PixelType.Hint("", new Thickness(0, 4, 0, 0));
        _createNote.Visibility = Visibility.Collapsed;
        AutomationProperties.SetLiveSetting(_createNote, AutomationLiveSetting.Polite);
        _createBlock.Children.Add(_createNote);

        _joinLabel = Label("Code oder Einladung"); // ohne Server hilft nur die ganze Einladung, siehe PrefillFromClipboard
        _joinBlock.Children.Add(_joinLabel);
        var joinRow = new DockPanel();
        // Der Knopf muss wegen Dock.Right zuerst in die Reihe; Tab soll trotzdem erst ins Feld (TabIndex, gilt nur innerhalb der Reihe).
        KeyboardNavigation.SetTabNavigation(joinRow, KeyboardNavigationMode.Local);
        _joinBtn = new Button { Content = "Beitreten", Margin = new Thickness(10, 0, 0, 0), TabIndex = 1 };
        DockPanel.SetDock(_joinBtn, Dock.Right);
        // Kein MaxLength und keine Großschreibung: eine ganze Einladung enthält die Server-Adresse (Groß-/Kleinschreibung zählt dort).
        _codeInput = new TextBox
        {
            FontFamily = new FontFamily("Consolas"), FontSize = PixelType.Code, FontWeight = FontWeights.Bold,
            VerticalContentAlignment = VerticalAlignment.Center, TabIndex = 0,
        };
        AutomationProperties.SetName(_codeInput, "Einladung oder Code");
        _codeInput.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Join(); } };
        _joinBtn.Click += (_, _) => Join();
        joinRow.Children.Add(_joinBtn);
        joinRow.Children.Add(_codeInput);
        _joinBlock.Children.Add(joinRow);
        // Direkt am Feld, nicht in der Statuszeile ganz unten: dort wird gesagt, woher der Text kommt.
        _joinNote = PixelType.Hint("", new Thickness(0, 4, 0, 0));
        _joinNote.Visibility = Visibility.Collapsed;
        AutomationProperties.SetLiveSetting(_joinNote, AutomationLiveSetting.Polite);
        _joinBlock.Children.Add(_joinNote);
        // Ohne Server: ein Satz der Krabbe für alle ohne Einladung, statt eines gesperrten Erstellen-Knopfs mit Server-Erklärung.
        _noInvite = PixelType.Hint("Noch keine Einladung? Frag einen Freund danach. Erst damit finde ich eine Lobby.", new Thickness(0, 6, 0, 0));
        _joinBlock.Children.Add(_noInvite);
        // Offene Lobbys: ein Klick statt Code abtippen. Geladen beim Öffnen und auf Knopfdruck.
        var listHead = new DockPanel();
        var refresh = new Button { Content = "Neu laden", Style = (Style)FindResource("QuietButton"), VerticalAlignment = VerticalAlignment.Bottom };
        refresh.Click += (_, _) => _ = _session.RefreshLobbiesAsync();
        DockPanel.SetDock(refresh, Dock.Right);
        listHead.Children.Add(refresh);
        listHead.Children.Add(Label("Offene Lobbys"));
        _listBlock.Margin = new Thickness(0, 6, 0, 0);
        _listBlock.Children.Add(listHead);
        _lobbyRows.Margin = new Thickness(4, 0, 4, 4);
        _listBlock.Children.Add(new ScrollViewer
        {
            Content = _lobbyRows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = PixelType.Scaled(150),
            Focusable = false, Margin = new Thickness(-4, 0, -4, 0),
        });
        _lobbyRows.Children.Add(PixelType.Hint("Lade …"));
        root.Children.Add(_outPanel);
        _server.TextChanged += (_, _) =>
        {
            HideServerError(); // wer die Adresse ändert, hat den Fehler gesehen
            _createBtn.IsEnabled = !_session.Busy && ServerKnown;
            // Ohne gespeicherten Server steht Erstellen unter diesem Feld: es erscheint, sobald eine Adresse dasteht, ohne dass etwas über dem Cursor springt.
            if (_arrangedKnown == false) SyncCreate(ServerKnown);
        };
        ArrangeOut(inviteFirst: false, known: true);
        PrefillFromClipboard(focus: true);
        // Ohne Server ist Einfügen das Einzige, was weiterführt: der Cursor steht schon im Feld.
        if (!ServerKnown && _prefilled == null) Loaded += (_, _) => _codeInput.Focus();

        // --- in Lobby ---
        _codeLabel = Label("Code dieser Lobby");
        _codeBlock.Children.Add(_codeLabel);
        // Allein untereinander (großer Code, Knopf darunter), mit Freunden in einer Zeile (kleiner Code, Knopf rechts): siehe ArrangeIn.
        var codeRow = new StackPanel();
        // Allein die Hauptaktion: wer gerade erstellt hat, muss als Nächstes die Einladung verschicken.
        _copyBtn = new Button { Content = CopyLabel, Margin = new Thickness(0, 8, 0, 0), Style = (Style)FindResource("PrimaryButton") };
        // Der Knopf kopiert mehr als den Code, das steht darunter. Erfolg wie Misserfolg stehen am Knopf selbst (nicht in der
        // Statuszeile ganz unten), er ist für Screenreader eine Live-Region.
        AutomationProperties.SetLiveSetting(_copyBtn, AutomationLiveSetting.Polite);
        _copyBtn.Click += (_, _) =>
        {
            try
            {
                Clipboard.SetText(Invite.Format(_session.Code ?? "", _settings.ServerUrl));
                _copyBtn.Content = "Einladung kopiert";
            }
            catch
            {
                _copyBtn.Content = "Belegt, nochmal klicken"; // ein anderes Programm hält die Zwischenablage
            }
            _copyReset.Stop();
            _copyReset.Start();
            Raise(_copyBtn);
        };
        _copyReset.Tick += (_, _) => { _copyReset.Stop(); _copyBtn.Content = CopyLabel; };
        // Das Kind, das füllt, ist der Code: der Knopf dockt unten (allein) oder rechts (mit Freunden).
        _codeLine.Children.Add(_copyBtn);
        _codeLine.Children.Add(_codeHost);
        codeRow.Children.Add(_codeLine);
        _inviteHint = PixelType.Hint("", new Thickness(0, 6, 0, 0)); // Text setzt Refresh: eine Adresse nur für diesen Rechner ist eine Falle für Freunde
        codeRow.Children.Add(_inviteHint);
        codeRow.Children.Add(_aloneNote);
        _codeBlock.Children.Add(codeRow);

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

        // Ausgang, keine Hauptaktion: leise, links, und erst der zweite Klick geht. Wer als Letzter geht, löscht die Lobby samt Code,
        // ein Zurück gäbe es also nicht. Ein Doppelklick zählt nicht als Bestätigung; wer woanders hingeht, hat es sich anders überlegt.
        const string leaveLabel = "Lobby verlassen";
        _leaveBtn = new Button { Content = leaveLabel, Style = quiet, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-6, 12, 0, 0) };
        AutomationProperties.SetLiveSetting(_leaveBtn, AutomationLiveSetting.Polite);
        long armed = 0; // Zeitpunkt des ersten Klicks, 0 = nicht scharf
        void Disarm() { armed = 0; _leaveBtn.Content = leaveLabel; }
        _leaveBtn.Click += async (_, _) =>
        {
            if (armed == 0) { armed = Environment.TickCount64; _leaveBtn.Content = "Wirklich verlassen?"; Raise(_leaveBtn); return; }
            if (Environment.TickCount64 - armed < 500) return;
            Disarm();
            await _session.LeaveAsync();
        };
        _leaveBtn.LostKeyboardFocus += (_, _) => Disarm();
        Deactivated += (_, _) => Disarm();
        ArrangeIn(friends: false);
        root.Children.Add(_inPanel);

        _status = PixelType.Hint("", new Thickness(0, 14, 0, 0));
        _status.Visibility = Visibility.Collapsed; // leer nimmt die Zeile keinen Platz: sonst ist der untere Rand größer als der obere
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite); // Screenreader sagen Fehler und Status an (siehe Announce)
        root.Children.Add(_status);

        _noteClear.Tick += (_, _) => { _noteClear.Stop(); _chatNote.Visibility = _aloneNote.Visibility = Visibility.Collapsed; };

        // Das Menü der Krabbe kann dieselbe Einstellung ändern, solange dieses Fenster offen ist.
        // Wer die Einladung gerade erst kopiert hat (Chat, Mail), kommt mit dem Fenster zurück und findet sie schon eingefügt.
        Activated += (_, _) => { SyncShares(); PrefillFromClipboard(focus: true); };
        _codeInput.TextChanged += (_, _) =>
        {
            if (_codeInput.Text != _prefilled) HideJoinNote(); // eigene Eingabe: Hinweis und Fehler stimmen nicht mehr
            SyncJoinEmphasis();
        };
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
        _ = _session.RefreshLobbiesAsync();
    }

    private const string EditLabel = "Ändern", DoneLabel = "Fertig";

    /// <summary>Kennt die App einen Lobby-Server (gespeichert oder gerade unter „Eigener Server“ eingetragen)? Ohne geht nur Beitreten mit ganzer Einladung.</summary>
    private bool ServerKnown => !string.IsNullOrWhiteSpace(_server.Text);

    /// <summary>Name und Farbe auf- oder zuklappen; der Fokus folgt, damit er nicht ins Leere fällt.</summary>
    private void SetEditing(bool on)
    {
        _editing = on;
        _editPanel.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        if (on) _lookPanel.Visibility = Visibility.Visible; // das erste Öffnen zeigt nur den Namen, "Ändern" danach alles
        _doneBtn.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        if (on) { SyncViews(); UpdateLayout(); _name.Focus(); _name.SelectAll(); }
        else
        {
            ApplyIdentity();
            Refresh(); // die eigene Zeile trägt den neuen Namen
            UpdateLayout();
            (_session.InLobby ? _selfEdit : _editBtn)?.Focus();
        }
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
    /// Allein ist der Code das Einzige, was zählt (Einladung verschicken), Chat und Emotes sähe niemand: sie fehlen.
    /// Mit Freunden kehrt es sich um: Spieler und Chat oben, der Code nur noch für den Nachzügler weiter unten.
    /// Umgestellt wird nur, wenn sich das ändert, nicht bei jedem Refresh.
    /// </summary>
    private void ArrangeIn(bool friends)
    {
        if (_friendsHere == friends) return;
        _friendsHere = friends;
        _talkBlock.Visibility = friends ? Visibility.Visible : Visibility.Collapsed;
        // Mit Freunden ist der Code nur noch für Nachzügler: eine ruhige Zeile mit zweitrangigem Knopf statt der lautesten Fläche.
        DockPanel.SetDock(_copyBtn, friends ? Dock.Right : Dock.Bottom);
        _copyBtn.Margin = friends ? new Thickness(10, 0, 0, 0) : new Thickness(0, 8, 0, 0);
        _copyBtn.VerticalAlignment = friends ? VerticalAlignment.Center : VerticalAlignment.Stretch;
        _copyBtn.Style = (Style)FindResource(friends ? (object)typeof(Button) : "PrimaryButton");
        _codeLabel.Visibility = friends ? Visibility.Collapsed : Visibility.Visible; // der Code mit Knopf erklärt sich dann selbst
        _codeBlock.Margin = new Thickness(0, friends ? 14 : 0, 0, 0);
        SyncShares();
        _codeHost.VerticalAlignment = VerticalAlignment.Center;
        if (_codeShown != null) ShowCode(_codeShown);
        _inPanel.Children.Clear();
        if (friends) { _inPanel.Children.Add(_playersBlock); _inPanel.Children.Add(_talkBlock); _inPanel.Children.Add(_codeBlock); }
        else { _inPanel.Children.Add(_codeBlock); _inPanel.Children.Add(_playersBlock); _inPanel.Children.Add(_talkBlock); }
        _inPanel.Children.Add(_shareBlock);
        _inPanel.Children.Add(_leaveBtn);
    }

    private bool? _inviteFirst, _arrangedKnown;
    private bool _wasInLobby;

    /// <summary>
    /// Mit Einladung im Feld ist Beitreten die Hauptaktion und steht oben; sonst Erstellen.
    /// Ohne Server gibt es nichts zu erstellen: Erstellen steht dann unter „Eigener Server“ und erscheint erst mit einer Adresse.
    /// Nur beim Öffnen und Zurückkehren umgestellt, nie während jemand tippt: sonst springt das Layout unter dem Cursor.
    /// </summary>
    private void ArrangeOut(bool inviteFirst, bool known)
    {
        if (_inviteFirst == inviteFirst && _arrangedKnown == known) return;
        _inviteFirst = inviteFirst;
        _arrangedKnown = known;
        _createBtn.Style = (Style)FindResource(inviteFirst ? (object)typeof(Button) : "PrimaryButton");
        SyncJoinEmphasis();
        _createBlock.Margin = new Thickness(0, inviteFirst ? 14 : 18, 0, 0);
        SyncCreate(known);
        _outPanel.Children.Clear();
        if (!known) { _outPanel.Children.Add(_joinBlock); _outPanel.Children.Add(_serverExpander); _outPanel.Children.Add(_createBlock); }
        else if (inviteFirst) { _outPanel.Children.Add(_joinBlock); _outPanel.Children.Add(_createBlock); }
        else { _outPanel.Children.Add(_createBlock); _outPanel.Children.Add(_joinBlock); }
        if (known) { _outPanel.Children.Add(_listBlock); _outPanel.Children.Add(_serverExpander); }
    }

    /// <summary>Erstellen samt „Offene Lobbys“-Haken gibt es nur mit Server: ohne wäre es ein gesperrter Knopf, der nur „geht nicht“ sagt.</summary>
    private void SyncCreate(bool known) =>
        _createBlock.Visibility = _public.Visibility = _publicHint.Visibility = known ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Steht Beitreten oben, ist es erst die Hauptaktion, wenn etwas im Feld steht: ein leeres Feld lädt sonst zu einem Klick ein, der nur einen Fehler bringt.</summary>
    private void SyncJoinEmphasis() =>
        _joinBtn.Style = (Style)FindResource(_inviteFirst == true && _codeInput.Text.Trim().Length > 0 ? "PrimaryButton" : (object)typeof(Button));

    /// <summary>
    /// Liegt eine Einladung in der Zwischenablage, steht sie im Feld. Gelesen wird nur, um das Muster zu prüfen;
    /// was nicht wie eine Einladung aussieht, wird weder übernommen noch gespeichert. Eigene Eingabe bleibt unangetastet.
    /// </summary>
    private void PrefillFromClipboard(bool focus)
    {
        // Die Einladung aus einem Link geht der Zwischenablage vor: dort kann noch eine ältere liegen.
        if (_session.InLobby || (_fromLink != null && _codeInput.Text == _fromLink)) return;
        bool fieldIsMine = _codeInput.Text.Length > 0 && _codeInput.Text != _prefilled;
        string? invite = fieldIsMine ? null : InviteOnClipboard();
        bool fresh = invite != null && invite != _codeInput.Text;
        if (fresh)
        {
            _codeInput.Text = invite!;
            _prefilled = invite;
            _joinNote.Text = "Einladung aus der Zwischenablage eingefügt.";
            Mark(_joinNote, error: false);
            _joinNote.Visibility = Visibility.Visible;
            _joinErrorFromSession = false;
            Raise(_joinNote);
        }
        // Beitreten steht oben, wenn eine Einladung bereitliegt oder noch kein Server bekannt ist (dann kann nur eine Einladung weiterhelfen);
        // sonst ist Erstellen die Hauptaktion. Wie ArrangeOut nur beim Öffnen und Zurückkehren, nie während jemand tippt.
        bool inviteInField = _prefilled != null && _codeInput.Text == _prefilled;
        bool known = ServerKnown;
        _joinLabel.Text = known ? "Code oder Einladung" : "Einladung eines Freundes";
        _noInvite.Visibility = known || inviteInField ? Visibility.Collapsed : Visibility.Visible; // liegt schon eine im Feld, ist die Frage beantwortet
        ArrangeOut(inviteFirst: inviteInField || !known, known);
        if (fresh && focus) _joinBtn.Focus();
    }

    private string? _fromLink;

    /// <summary>Einladung aus einem angeklickten Link: steht im Feld, es fehlt nur noch der Name und „Beitreten“.</summary>
    public void OfferInvite(string link)
    {
        var (code, server) = Invite.Parse(link);
        if (_session.InLobby || server == null) return;
        _prefilled = _fromLink = _codeInput.Text = Invite.Token(code, server);
        _joinNote.Text = "Einladung aus dem Link eingefügt.";
        Mark(_joinNote, error: false);
        _joinNote.Visibility = Visibility.Visible;
        _noInvite.Visibility = Visibility.Collapsed;
        ArrangeOut(inviteFirst: true, ServerKnown);
        SyncJoinEmphasis();
        _joinBtn.Focus();
    }

    private string? InviteOnClipboard()
    {
        string text;
        try
        {
            if (!Clipboard.ContainsText()) return null;
            text = Clipboard.GetText().Trim();
        }
        catch { return null; } // die Zwischenablage ist gerade von einem anderen Programm gesperrt
        // Auch eine ganze Nachricht mit Einladung zählt: im Feld steht dann nur der kurze Text daraus.
        return Invite.LooksLikeInvite(text, serverKnown: !string.IsNullOrWhiteSpace(_server.Text)) ? Invite.Compact(text) : null;
    }

    private void Join()
    {
        // Eine ganze Einladung (code@wss://…) trägt die Server-Adresse gleich mit ein.
        // Die Adresse daraus gilt nur für diesen Versuch: gespeichert wird sie erst, wenn der Beitritt geklappt hat (siehe LobbySession).
        var (code, server) = Invite.Parse(_codeInput.Text);
        if (code.Length != Protocol.CodeLength)
        {
            // Direkt unter dem Feld, nicht in der Statuszeile unter dem anderen Knopf. Ein leeres Feld ist kein falscher Code.
            ShowJoinError(_codeInput.Text.Trim().Length == 0
                ? "Füge zuerst die Einladung ein, die du bekommen hast."
                : $"Der Code hat {Protocol.CodeLength} Zeichen. Füge den Code oder die ganze Einladung ein.", fromSession: false);
            _codeInput.Focus();
            return;
        }
        SaveInputs(nameChosen: true);
        _createAttempt = false;
        _ = _session.JoinAsync(code, server);
    }

    /// <summary>Fehler beim Beitreten (Code, Einladung) steht unter dem Feld, das man ändern muss; Screenreader sagen ihn an.</summary>
    private void ShowJoinError(string text, bool fromSession)
    {
        var note = _createAttempt && fromSession ? _createNote : _joinNote;
        note.Text = text;
        Mark(note, error: true);
        note.Visibility = Visibility.Visible;
        _joinErrorFromSession = fromSession;
        Raise(note);
    }

    private void ShowServerError(string text)
    {
        if (_serverNote.Text == text && _serverNote.Visibility == Visibility.Visible) return;
        _serverNote.Text = text;
        _serverNote.Visibility = Visibility.Visible;
        Raise(_serverNote);
    }

    /// <summary>Fehler tragen Fehlerfarbe und halbfette Schrift: Wer Rotbraun und Terrakotta nicht unterscheidet, erkennt sie an der Schrift.</summary>
    private static void Mark(TextBlock t, bool error)
    {
        t.Foreground = error ? ErrorInk : Hint;
        t.FontWeight = error ? FontWeights.SemiBold : FontWeights.Normal;
    }

    private void HideServerError() => _serverNote.Visibility = Visibility.Collapsed;

    private void HideJoinNote()
    {
        _joinNote.Visibility = Visibility.Collapsed;
        _createNote.Visibility = Visibility.Collapsed;
        _joinErrorFromSession = false;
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

    /// <param name="nameChosen">Die Person hat das Namensfeld gesehen und erstellt oder tritt jetzt bei: der Name gilt als gewählt.</param>
    private void SaveInputs(bool nameChosen = false)
    {
        if (nameChosen) _settings.NameChosen = true;
        _settings.Name = Protocol.SanitizeName(_name.Text);
        _settings.ServerUrl = _server.Text.Trim();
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
            if (_settings.Hat != "brille") // Augen einen Pixel kleiner, sonst wachsen Braue und Auge zusammen
                grid[6 + CrabSprites.Pad, 7 + CrabSprites.Pad] = grid[13 + CrabSprites.Pad, 7 + CrabSprites.Pad] = 'O';
            foreach (var (x, y) in new[] { (5, 6), (6, 6), (7, 5), (12, 5), (13, 6), (14, 6), (8, 11), (9, 10), (10, 10), (11, 11) })
                grid[x + CrabSprites.Pad, y + CrabSprites.Pad] = 'D';
        }
        _preview.Source = SpriteRenderer.Create(grid, PetColors.Palette(_settings.Color));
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
        var style = (Style)FindResource("PictureChoice");
        foreach (var (key, label) in new (string? Key, string Label)[] { (null, "Keins"), ("hut", "Zylinder"), ("brille", "Sonnenbrille"), ("schleife", "Schleife") })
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
                Margin = new Thickness(0, 4, 6, 0),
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
            _hats.Children.Add(b);
        }
    }

    private const string ConnectText = "Verbinde mit dem Server …", ReconnectText = "Verbindung verloren, verbinde neu …";
    private bool ShowsProgress => _status.Text is ConnectText or ReconnectText;

    private void Refresh()
    {
        DrawPreview();
        bool inLobby = _session.InLobby;
        _identityIntro.Visibility = inLobby || _settings.NameChosen ? Visibility.Collapsed : Visibility.Visible; // wer schon in einer Lobby war, weiß, was das ist
        if (_firstVisit && _settings.NameChosen)
        {
            // Name bestätigt (erstellt oder beigetreten): das Feld klappt zur Zeile "Du bist … · Ändern" zusammen.
            _firstVisit = false;
            _editPanel.Visibility = Visibility.Collapsed;
            _editPanel.Margin = new Thickness(0, 6, 0, 0);
        }
        _joinBtn.IsEnabled = !_session.Busy;
        _createBtn.IsEnabled = !_session.Busy && ServerKnown;

        if (inLobby)
        {
            ShowCode(_session.Code ?? "");
            ArrangeIn(friends: _session.Players.Count > 0);
            // Ein Beitritt mit ganzer Einladung hat die Adresse gerade erst gespeichert; das Feld hinkt sonst hinterher und überschriebe sie beim Schließen.
            if (_server.Text != _settings.ServerUrl) _server.Text = _settings.ServerUrl;
            bool localOnly = Invite.IsLocalOnly(_settings.ServerUrl);
            // Code und Server stehen getrennt: Der Code ist das, was man sagt, der Server das, was man nur bei eigenem Server prüft.
            _inviteHint.Text = localOnly
                ? "Achtung: Die Server-Adresse zeigt auf diesen Rechner (localhost). Freunde kommen damit nicht in die Lobby."
                : "Schick die Einladung deinen Freunden. Darin steht alles, auch wo es mich gibt.";
            // Mit Freunden in der Lobby ist die Erklärung erledigt; nur die Warnung bleibt.
            _inviteHint.Visibility = localOnly || _session.Players.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            Mark(_inviteHint, localOnly);
            int count = _session.Players.Count + 1;
            // Ohne Verbindung wissen wir nicht, wer da ist: keine Zahl und kein "Noch niemand da", die beides falsch behaupteten.
            _playersHeader.Text = _session.Reconnecting ? "Spieler" : $"Spieler ({count}/{Protocol.MaxPlayers})";
            ShowPlayers();
            ShowChat();
        }
        SyncViews();

        if (!inLobby) ShowLobbies();
        if (_wasInLobby && !inLobby)
        {
            _ = _session.RefreshLobbiesAsync(); // gerade raus: die Liste ist von vorher
            PrefillFromClipboard(focus: false); // der Server ist jetzt bekannt: Erstellen wird wieder Hauptaktion
            _chat.Clear(); // der Entwurf gehörte zur alten Lobby
        }
        _wasInLobby = inLobby;

        // Liegt der Fehler an der Adresse: Feld aufklappen und hineinspringen, einmal pro Fehler.
        if (_session.ServerProblem && _session.LastError != null)
        {
            if (!_serverProblemShown)
            {
                _serverProblemShown = true;
                _serverExpander.IsExpanded = true;
                _serverExpander.UpdateLayout(); // zugeklappt hängt das Feld noch nicht im Fenster: ohne Layout ginge Focus() ins Leere
                _server.Focus();
                _server.SelectAll();
            }
        }
        else _serverProblemShown = false;

        if (!(_session.ServerProblem && _session.LastError != null)) HideServerError();

        if (_session.LastError == null)
        {
            _joinErrorHandled = null;
            if (_joinErrorFromSession) HideJoinNote(); // neuer Versuch: der alte Serverfehler ist erledigt
        }

        if (_session.LastError != null)
        {
            // Der Versuch ist gescheitert: "Verbinde mit dem Server …" ist erledigt und stünde sonst unter dem Fehler weiter.
            if (ShowsProgress) { SetStatusText(""); _statusIsError = false; }
            // Liegt es an der Adresse, steht der Fehler direkt unter dem Server-Feld; sonst (Code unbekannt, Lobby voll) beim Einladungsfeld.
            if (_session.ServerProblem) ShowServerError(_session.LastError);
            else if (_joinErrorHandled != _session.LastError) // einmal je Fehler: wer das Feld danach ändert, wird nicht erneut angesprungen
            {
                _joinErrorHandled = _session.LastError;
                ShowJoinError(_session.LastError, fromSession: true);
                if (!_createAttempt)
                {
                    _codeInput.Focus();
                    _codeInput.SelectAll();
                }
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
            .Prepend($"{_settings.Name}|{_settings.Color}|{_settings.Hat}|{_session.Reconnecting}"));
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
            _playerList.Children.Add(PixelType.Hint("Noch niemand da.", new Thickness(0, 6, 0, 0)));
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

    private void ShowLobbies()
    {
        var list = _session.OpenLobbies;
        // Ohne Server gibt es nichts zu laden: keine leere Liste mit "Neu laden", das nichts bewirkt.
        bool noServer = string.IsNullOrWhiteSpace(_settings.ServerUrl);
        _listBlock.Visibility = noServer ? Visibility.Collapsed : Visibility.Visible;
        var shown = $"{noServer}|{_session.ListFailed}|{_session.Busy}|"
            + (list == null ? "?" : string.Join("\n", list.Select(l => $"{l.Code}|{l.Host}|{l.Count}|{l.Color}|{l.Hat}")));
        if (shown == _lobbiesShown) return;
        _lobbiesShown = shown;
        var focused = FocusedKey(_lobbyButtons);
        _lobbyButtons.Clear();
        _lobbyRows.Children.Clear();
        if (noServer) return;
        if (_session.ListFailed) { _lobbyRows.Children.Add(PixelType.Hint("Der Lobby-Server ist gerade nicht erreichbar.")); return; }
        if (list == null) { _lobbyRows.Children.Add(PixelType.Hint("Lade …")); return; }
        if (list.Count == 0) { _lobbyRows.Children.Add(PixelType.Hint("Gerade ist keine offen.")); return; }
        foreach (var l in list)
        {
            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
            // Zeilen sind leise wie in der Spielerliste: den Rahmen trägt nur "Beitreten" am Einladungsfeld.
            var join = new Button { Content = "Beitreten", Style = (Style)FindResource("QuietButton"), Margin = new Thickness(8, 0, 0, 0), IsEnabled = !_session.Busy };
            AutomationProperties.SetName(join, $"Lobby von {l.Host} beitreten");
            var code = l.Code;
            join.Click += (_, _) => { SaveInputs(nameChosen: true); HideJoinNote(); _createAttempt = false; _ = _session.JoinAsync(code); };
            DockPanel.SetDock(join, Dock.Right);
            row.Children.Add(join);
            // Die Krabbe des Gastgebers wie in der Spielerliste. Ältere Server schicken kein Aussehen: dann bleibt die Zeile Text.
            bool crab = l.Color != null;
            if (crab) row.Children.Add(MiniCrab(Protocol.SanitizeColor(l.Color), Protocol.SanitizeHat(l.Hat)));
            // Die Anzahl ist zuerst angedockt: bei langen Namen wird nur der Name gekürzt.
            var text = new DockPanel { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(crab ? 10 : 0, 0, 0, 0) };
            var count = new TextBlock { Text = $"  ·  {l.Count}/{Protocol.MaxPlayers}", FontSize = PixelType.Body, Foreground = Ink };
            DockPanel.SetDock(count, Dock.Right);
            text.Children.Add(count);
            text.Children.Add(new TextBlock { Text = l.Host, FontSize = PixelType.Body, Foreground = Ink, TextTrimming = TextTrimming.CharacterEllipsis });
            row.Children.Add(text);
            _lobbyRows.Children.Add(row);
            _lobbyButtons[code] = join;
        }
        Refocus(_lobbyButtons, focused, null);
    }

    /// <summary>Spielerzeile mit der Mini-Krabbe in der Farbe des Spielers statt eines bunten Quadrats.</summary>
    /// <param name="id">Id des Spielers; bei einem selbst null: statt des Aktionsmenüs steht dort "Ändern".</param>
    private UIElement PlayerRow(string name, string color, string? hat, string? id)
    {
        var row = new DockPanel(); // ohne Abstand: die Krabben haben selbst Luft, und der Chat braucht die Höhe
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
            AutomationProperties.SetName(_selfEdit, "Name, Farbe und Zubehör deiner Krabbe ändern");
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
        PixelType.SnapPixels(img, CrabSprites.W, CrabSprites.H, 2);
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
        return img;
    }

    /// <summary>Der Code in Pixelschrift (Skalierung 5: Ziffern 35 px hoch). Screenreader lesen ihn Zeichen für Zeichen.</summary>
    private void ShowCode(string code)
    {
        // Mit Freunden eine Stufe kleiner (3 statt 5): der Code ist dann nur noch Zwischenablage-Inhalt.
        int scale = _friendsHere == true ? 3 : 5;
        if (code == _codeShown && scale == _codeScale) return;
        _codeShown = code;
        _codeScale = scale;
        _codeHost.Child = PixelFont.Create(code, Palette.Accent, PixelType.Unit(scale), spoken: "Code dieser Lobby: " + string.Join(" ", code.ToCharArray()));
    }
    private int _codeScale;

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
