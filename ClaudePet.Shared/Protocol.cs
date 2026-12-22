using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClaudePet.Shared;

/// <summary>Nachrichtentypen, die zwischen Client und Server hin und her gehen.</summary>
public static class MessageTypes
{
    // Client -> Server
    public const string Create = "create";
    public const string Join = "join";
    public const string Leave = "leave";
    public const string State = "state";
    public const string Pet = "pet";
    /// <summary>Fremde Krabbe gezogen und losgelassen: der Besitzer setzt sie dort ab.</summary>
    public const string Place = "place";
    /// <summary>Chat: Text geht als Sprechblase über die eigene Krabbe an alle anderen (Server → Clients mit Id).</summary>
    public const string Chat = "chat";
    /// <summary>Fremde Krabbe zwicken (Doppelklick): sie hüpft und schimpft.</summary>
    public const string Poke = "poke";
    /// <summary>Emote der eigenen Krabbe (Anim = Schlüssel aus <see cref="Protocol.Emotes"/>), geht mit Id an alle anderen.</summary>
    public const string Emote = "emote";
    /// <summary>Offene Lobbys erfragen; geht auch ohne Lobby. Antwort: <see cref="Lobbies"/>.</summary>
    public const string List = "list";
    /// <summary>Name, Farbe oder Zubehör der eigenen Krabbe ändern, auch in der Lobby. Geht als <see cref="Profile"/> mit Id an alle anderen.</summary>
    public const string Profile = "profile";
    /// <summary>Aktion für eine fremde Krabbe (Anim = Schlüssel aus <see cref="Protocol.Interactions"/>, TargetId); "dance" ohne Ziel gilt für alle.</summary>
    public const string Interact = "interact";

    // Server -> Client
    public const string Joined = "joined";
    public const string PlayerJoined = "playerJoined";
    public const string PlayerLeft = "playerLeft";
    public const string Petted = "petted";
    public const string Placed = "placed";
    public const string Poked = "poked";
    public const string Lobbies = "lobbies";
    public const string Interacted = "interacted";
    public const string Error = "error";
}

/// <summary>
/// Eine einzige Nachrichtenklasse für alles; je nach <see cref="Type"/> sind nur einige Felder belegt.
/// </summary>
public sealed class NetMessage
{
    public string Type { get; set; } = "";
    public string? Code { get; set; }
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Color { get; set; }
    /// <summary>Zubehör aus <see cref="Protocol.Hats"/>; null = keins.</summary>
    public string? Hat { get; set; }
    public string? TargetId { get; set; }
    public string? Anim { get; set; }
    /// <summary>Fehlertext bzw. Name des Streichlers.</summary>
    public string? Text { get; set; }
    /// <summary>Horizontale Position, 0..1 über die Bildschirmbreite.</summary>
    public double X { get; set; }
    /// <summary>Hochgehoben-Höhe, 0..1 der Bildschirmhöhe (0 = am Boden).</summary>
    public double Y { get; set; }
    public int Facing { get; set; }
    /// <summary>Kodierte Pose (siehe CrabPose im Client).</summary>
    public int Pose { get; set; }
    public List<PlayerInfo>? Players { get; set; }
    /// <summary>
    /// Geheimer Schlüssel aus "joined". Kommt er beim Wiederverbinden mit, wirft der Server die alte, hängende Verbindung raus;
    /// sonst stünde dieselbe Krabbe zweimal in der Lobby. Bewusst nicht die Id: die kennt jeder in der Lobby.
    /// </summary>
    public string? Rejoin { get; set; }
    /// <summary>Beim Erstellen: die Lobby steht in der Liste offener Lobbys, jeder kann beitreten.</summary>
    public bool Public { get; set; }
    /// <summary>
    /// Schlüssel zum Erstellen, falls der Server einen verlangt: kommt mit "joined" und geht in "create" zurück.
    /// Bewusst nicht in der Adresse: die steht in Logs und Einladungen.
    /// </summary>
    public string? Key { get; set; }
    public List<LobbyInfo>? Lobbies { get; set; }
}

/// <summary>Eine offene Lobby in der Liste: Code, Name und Aussehen des Gastgebers, Anzahl Spieler.</summary>
public sealed class LobbyInfo
{
    public string Code { get; set; } = "";
    public string Host { get; set; } = "";
    public int Count { get; set; }
    /// <summary>Farbe des Gastgebers; null bei älteren Servern, dann zeigt die App die Zeile ohne Krabbe.</summary>
    public string? Color { get; set; }
    public string? Hat { get; set; }
}

public sealed class PlayerInfo
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Color { get; set; } = "orange";
    public string? Hat { get; set; }
}

public static class Protocol
{
    public const int MaxPlayers = 16;
    public const int MaxNameLength = 20;
    public const int CodeLength = 6;
    public const int MaxChatLength = 100;

    /// <summary>Ohne leicht verwechselbare Zeichen (0/O, 1/I/L).</summary>
    public const string CodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    /// <summary>Antwort des Servers auf einen Code, den es nicht (mehr) gibt. Die App erkennt sie daran, um den Hinweis zur Lage der Person zu machen.</summary>
    public const string UnknownCodeText = "Diesen Code gibt es nicht (mehr). Frag deinen Gastgeber nach einer neuen Einladung.";

    /// <summary>Erlaubte Emotes; der Server leitet nur diese weiter, die App kennt Bild und Text dazu.</summary>
    public static readonly string[] Emotes = { "herz", "lachen", "wut", "winken", "baeh", "gaehnen" };

    public static readonly string[] Colors = { "orange", "blue", "pink", "green", "purple", "yellow", "red", "teal", "white", "gray" };

    /// <summary>
    /// Zubehör; gezeichnet wird es in Accessories (Client). Ältere Apps zeigen Unbekanntes als Krabbe ohne,
    /// ein älterer Server streicht es für alle: neues Zubehör braucht auch dort die neue Fassung.
    /// </summary>
    public static readonly string[] Hats =
    {
        "hut", "kapitaen", "pirat", "krone", "koch", "zauberer", "cowboy", "stroh", "muetze", "kappe", "propeller",
        "wikinger", "nikolaus", "helm", "doktor", "party", "schleife", "blume", "kranz", "seestern", "muschel",
        "koralle", "ente", "spross", "pilz", "spiegelei", "katze", "hase", "teufel", "engel", "kopfhoerer", "brille",
        "rund", "herz", "kino", "taucher", "monokel", "klappe", "schnurrbart", "rauschebart", "clown", "schal",
        "halstuch", "fliege", "krawatte", "medaille", "perlen", "ring", "bast",
    };

    /// <summary>Aktionen für fremde Krabben (Streicheln und Zwicken haben eigene Nachrichten); der Server leitet nur diese weiter.</summary>
    public static readonly string[] Interactions = { "highfive", "hug", "tickle", "dance" };

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
    };

    public static string Serialize(NetMessage m) => JsonSerializer.Serialize(m, Json);

    public static NetMessage? Deserialize(string json) => JsonSerializer.Deserialize<NetMessage>(json, Json);

    public static string NormalizeCode(string? code) =>
        new string((code ?? "").ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());

    public static string SanitizeName(string? name)
    {
        var n = new string((name ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (n.Length > MaxNameLength) n = n[..MaxNameLength];
        return n.Length == 0 ? "Krabbe" : n;
    }

    /// <summary>Chat-Text ohne Steuerzeichen, gekürzt; leer heißt: nichts schicken.</summary>
    public static string SanitizeChat(string? text)
    {
        var t = new string((text ?? "").Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
        return t.Length > MaxChatLength ? t[..MaxChatLength] : t;
    }

    public static string? SanitizeHat(string? hat) => Hats.Contains(hat) ? hat : null;

    public static string SanitizeColor(string? color) =>
        Colors.Contains(color) ? color! : "orange";
}
