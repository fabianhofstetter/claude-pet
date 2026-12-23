using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClaudePet;

public sealed class AppSettings
{
    public static string Folder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClaudePet");

    // Kein Windows-Login-Name als Vorgabe: Er würde sonst unbemerkt an fremde Lobbys gehen.
    public string Name { get; set; } = "Krabbe";
    public string Color { get; set; } = "orange";
    /// <summary>Zubehör der Krabbe (Schlüssel aus Protocol.Hats); null = keins.</summary>
    public string? Hat { get; set; }
    /// <summary>true, sobald der Name beim Einladen oder Beitreten bestätigt wurde: bis dahin steht das Namensfeld im Lobby-Fenster offen.</summary>
    public bool NameChosen { get; set; }
    /// <summary>
    /// Lobby-Server. Bewusst ohne Voreinstellung: die Adresse kommt mit der ersten Einladung (Code@Adresse) und bleibt dann gespeichert.
    /// So landen nur eingeladene Freunde auf einem privaten Server, nicht jeder, der die App lädt.
    /// </summary>
    public string ServerUrl { get; set; } = "";
    /// <summary>Schlüssel zum Erstellen von Lobbys, gehört immer zu <see cref="ServerUrl"/>; null = keiner. Kommt mit dem ersten Beitritt.</summary>
    public string? ServerKey { get; set; }
    /// <summary>Die Lobby, in der man zuletzt war: nach einem Neustart fragt die Krabbe, ob sie zurück soll. Leer nach "Lobby verlassen".</summary>
    public string LastLobbyCode { get; set; } = "";
    public string LastLobbyServer { get; set; } = "";
    public DateTime LastLobbyAt { get; set; }
    /// <summary>Die Einladung aus dem Download dieser exe, sobald sie erledigt ist: die Marke bleibt an der Datei, gefragt wird nur einmal.</summary>
    public string DownloadInvite { get; set; } = "";
    /// <summary>Bildschirm-Pixel pro Sprite-Pixel: 3 = klein, 5 = mittel, 7 = groß.</summary>
    public int Scale { get; set; } = 5;
    public bool Walking { get; set; } = true;
    /// <summary>Ruhig: kein Laufen, kein Wippen. Gilt auch, wenn Windows Animationen abgeschaltet hat.</summary>
    public bool Calm { get; set; }
    /// <summary>Tastatur-Hook an: Scheren wackeln beim Tippen, Zähler zählt. Aus = die App bekommt keine Tastatureingaben mit.</summary>
    public bool ShowTyping { get; set; } = true;
    /// <summary>Der Tipp-Zähler in der Sprechblase, getrennt von den Scheren: wer nur die Scheren mag, braucht keine Zahl, die nach jeder Pause aufpoppt.</summary>
    public bool ShowCounter { get; set; } = true;
    /// <summary>Freunde in der Lobby sehen, wann man tippt. Standard aus: sonst verrät die Krabbe die eigene Tipp-Aktivität.</summary>
    public bool ShareTyping { get; set; }
    /// <summary>true, sobald der Rundgang beim ersten Start einmal durch ist (oder per Rechtsklick übersprungen wurde).</summary>
    public bool Welcomed { get; set; }

    /// <summary>true, wenn der Rundgang per Rechtsklick endete, bevor die Tipp-Frage beantwortet war: beim nächsten Start einmal nachfragen.</summary>
    public bool TypingOpen { get; set; }

    /// <summary>true, sobald die Person das Menü oder "So geht's" einmal geöffnet hat: bis dahin trägt die Krabbe ein "?" als Wegweiser.</summary>
    public bool HelpSeen { get; set; }

    /// <summary>true, sobald die Krabbe beim ersten Freund in der Lobby einmal erklärt hat, was man mit fremden Krabben machen kann.</summary>
    public bool GesturesShown { get; set; }

    /// <summary>Monitor (Gerätename), auf dem die Krabbe wohnt, und wie weit rechts sie dort steht (0 bis 1). Fehlt der Monitor, gilt der Hauptmonitor.</summary>
    public string Monitor { get; set; } = "";
    public double MonitorX { get; set; } = 0.75;

    /// <summary>Entdeckte Geheimnisse (Schlüssel aus Play.Secrets) und der Rekord im Fangen.</summary>
    public List<string> Found { get; set; } = new();
    public int TagRecord { get; set; }

    /// <summary>Beim Start und einmal am Tag bei GitHub nach einer neuen Version fragen.</summary>
    public bool CheckUpdates { get; set; } = true;

    /// <summary>Das Profil, zu dem diese Einstellungen gehören ("" = das normale).</summary>
    [JsonIgnore] public string Profile { get; private set; } = "";

    /// <summary>Gesetzt, während ein Update die neue Instanz startet: sie liest die Datei, da darf diese hier nicht hineinschreiben.</summary>
    [JsonIgnore] public bool Frozen { get; set; }

    [JsonIgnore] private string _path = "";

    public static AppSettings Load(string profile)
    {
        var path = Path.Combine(Folder, string.IsNullOrEmpty(profile) ? "settings.json" : $"settings-{profile}.json");
        AppSettings s;
        try
        {
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                s = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
                // Einstellungen aus einer Version ohne Rundgang: die Person nutzt die Krabbe schon, kein Rundgang.
                if (!json.Contains("\"Welcomed\"")) s.Welcomed = true;
                // Wer die Krabbe schon nutzt, braucht keinen Wegweiser: das "?" ist nur für neue Einstellungen.
                if (!json.Contains("\"HelpSeen\"")) s.HelpSeen = true;
                // Wer schon einen eigenen Namen trägt, hat ihn gewählt.
                if (!json.Contains("\"NameChosen\"")) s.NameChosen = s.Name != "Krabbe";
            }
            else
            {
                s = new AppSettings { Color = ClaudePet.Shared.Protocol.Colors[Random.Shared.Next(ClaudePet.Shared.Protocol.Colors.Length)] }; // sonst sind alle Krabben der Freunde orange
                s._path = path;
                s.Save(); // sonst würfelt der nächste Start eine andere Farbe, wenn vorher nichts gespeichert wurde
            }
        }
        catch
        {
            s = new AppSettings();
        }
        if (s.Scale is not (3 or 5 or 7)) s.Scale = 5;
        s.Hat = ClaudePet.Shared.Protocol.SanitizeHat(s.Hat);
        s.ServerUrl = (s.ServerUrl ?? "").Trim();
        s.Found ??= new();
        s._path = path;
        s.Profile = profile;
        return s;
    }

    public void Save()
    {
        if (Frozen) return;
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(_path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}
