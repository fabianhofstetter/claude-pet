using System.Text.RegularExpressions;
using ClaudePet.Shared;

namespace ClaudePet.Net;

/// <summary>
/// Die Einladung ist ein Link zum Anklicken: https://dein-server/j/K7M3QX. Aus ihm folgt die Server-Adresse (wss://dein-server/ws).
/// Beim Einfügen findet die App ihn auch mitten in einer Nachricht, ebenso das alte "K7M3QX@wss://dein-server/ws".
/// </summary>
public static class Invite
{
    // Der Code steht nicht mitten in einem Wort; die Adresse reicht bis zum nächsten Leerzeichen (Satzzeichen am Ende gehören nicht dazu).
    private static readonly Regex InText = new(
        $@"(?<![A-Za-z0-9])([{Protocol.CodeAlphabet}]{{{Protocol.CodeLength}}})@((?i:wss?)://\S+)", RegexOptions.CultureInvariant);

    // http(s)://host[:port][/pfad]/j/CODE; "?" und "#" gehören nicht davor, danach geht der Pfad nicht weiter.
    private static readonly Regex LinkInText = new(
        $@"((?i:https?))://([^\s<>""?#]+?)/j/([{Protocol.CodeAlphabet}]{{{Protocol.CodeLength}}})(?![A-Za-z0-9]|/[A-Za-z0-9])", RegexOptions.CultureInvariant);

    /// <summary>Der Link zum Anklicken. null, wenn die Server-Adresse nicht auf /ws endet: dann lässt sie sich nicht zurückrechnen.</summary>
    public static string? Link(string code, string? serverUrl)
    {
        if (!Uri.TryCreate((serverUrl ?? "").Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("ws" or "wss")) return null;
        if (!uri.AbsolutePath.EndsWith("/ws", StringComparison.Ordinal)) return null;
        return $"{(uri.Scheme == "wss" ? "https" : "http")}://{uri.Authority}{uri.AbsolutePath[..^3]}/j/{code}";
    }

    /// <summary>
    /// Ruft Windows die App über claudepet: auf, ist das fremde Eingabe: dann zählt nur dieses eine Argument,
    /// damit ein präparierter Link nichts wie "--join" unterschieben kann.
    /// </summary>
    public static string[] SafeArgs(string[] args) =>
        args.Length > 0 && args[0].StartsWith("claudepet:", StringComparison.OrdinalIgnoreCase) ? [args[0]] : args;

    /// <summary>Der kurze Text: Code, mit Server-Adresse dahinter, wenn eine bekannt ist.</summary>
    public static string Token(string code, string? serverUrl)
    {
        var server = (serverUrl ?? "").Trim();
        return server.Length == 0 ? code : $"{code}@{server}";
    }

    /// <summary>Der Text, den "Freunde einladen" in die Zwischenablage legt.</summary>
    public static string Format(string code, string? serverUrl) =>
        $"Komm in meine Claude-Pet-Lobby: {Link(code, serverUrl) ?? Token(code, serverUrl)}";

    /// <summary>
    /// Die Einladung, über deren Seite diese exe heruntergeladen wurde: so fragt die Krabbe schon beim ersten Start, ohne zweiten Klick im Browser.
    /// Die Seite hängt ihren Link als #… an die Download-Adresse; Browser schicken das nie mit, vermerken es aber in Windows' Herkunftsmarke
    /// der Datei. null ohne Marke (anderer Browser, "Zulassen" in den Eigenschaften, kein NTFS): dann bleibt der Knopf auf der Seite.
    /// </summary>
    public static string? FromDownload(string exePath)
    {
        try { return FromMark(System.IO.File.ReadAllText(exePath + ":Zone.Identifier")); }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException) { return null; }
    }

    /// <summary>Der kurze Text der Einladung aus dem Inhalt einer Herkunftsmarke. Nur was in HostUrl hinter # steht, zählt.</summary>
    public static string? FromMark(string mark)
    {
        var host = mark.Split('\n').FirstOrDefault(l => l.StartsWith("HostUrl=", StringComparison.OrdinalIgnoreCase)) ?? "";
        int hash = host.IndexOf('#');
        if (hash < 0) return null;
        var (code, server) = Parse(host[(hash + 1)..]);
        return server != null && code.Length == Protocol.CodeLength ? Token(code, server) : null;
    }

    /// <summary>true, wenn die Adresse auf den eigenen Rechner zeigt (localhost, 127.0.0.1, ::1): Freunde erreichen darüber nichts.</summary>
    public static bool IsLocalOnly(string? serverUrl) =>
        Uri.TryCreate((serverUrl ?? "").Trim(), UriKind.Absolute, out var uri) &&
        (uri.IsLoopback || uri.Host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase));

    /// <summary>Der Rechnername aus der Server-Adresse, für die Anzeige neben dem Code. Leer bei einer ungültigen Adresse.</summary>
    public static string HostOf(string? serverUrl) =>
        Uri.TryCreate((serverUrl ?? "").Trim(), UriKind.Absolute, out var uri) ? uri.Host : "";

    /// <summary>
    /// Sieht der Text wie eine Einladung aus? Eine ganze Einladung (Code plus gültige ws-/wss-Adresse, auch mitten in einer Nachricht) immer;
    /// nur der Code (genau 6 Zeichen aus dem Code-Alphabet, groß geschrieben) nur, wenn die Adresse schon bekannt ist,
    /// sonst wäre jedes sechsstellige Wort eine "Einladung".
    /// </summary>
    public static bool LooksLikeInvite(string? text, bool serverKnown)
    {
        text = (text ?? "").Trim();
        if (text.Length is 0 or > 600) return false;

        var (code, server) = Parse(text);
        if (code.Length != Protocol.CodeLength || !code.All(Protocol.CodeAlphabet.Contains)) return false;
        if (server != null) return true;
        var last = LastLine(text);
        return serverKnown && last.Length == Protocol.CodeLength && last == last.ToUpperInvariant();
    }

    /// <summary>
    /// Liegt eine Einladung in der Zwischenablage? Nur für den Klick auf "Link einfügen". Gelesen wird nur, um das Muster zu prüfen; was nicht wie eine Einladung aussieht,
    /// wird weder übernommen noch gespeichert. Der kurze Text, sonst null (auch wenn ein anderes Programm die Ablage gerade sperrt).
    /// </summary>
    public static string? FromClipboard(bool serverKnown)
    {
        string text;
        try
        {
            if (!System.Windows.Clipboard.ContainsText()) return null;
            text = System.Windows.Clipboard.GetText().Trim();
        }
        catch { return null; }
        return LooksLikeInvite(text, serverKnown) ? Compact(text) : null;
    }

    /// <summary>Aus einer Nachricht mit Einladung nur den kurzen Text: das steht dann im Feld statt der ganzen Nachricht.</summary>
    public static string Compact(string text)
    {
        var (code, server) = Parse(text);
        return server == null ? code : Token(code, server);
    }

    private static string LastLine(string text) => text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault() ?? "";

    /// <summary>Zerlegt Eingaben wie "K7M3QX", "K7M3QX@wss://…", einen Link oder eine ganze Nachricht mit einem davon darin. Server ist null, wenn keine (gültige) Adresse dabei ist.</summary>
    public static (string Code, string? Server) Parse(string text)
    {
        text = (text ?? "").Trim();
        var link = LinkInText.Match(text);
        if (link.Success && Uri.TryCreate("https://" + link.Groups[2].Value, UriKind.Absolute, out var page) && page.UserInfo.Length == 0)
        {
            var scheme = link.Groups[1].Value.Equals("https", StringComparison.OrdinalIgnoreCase) ? "wss" : "ws";
            return (link.Groups[3].Value, $"{scheme}://{link.Groups[2].Value}/ws");
        }
        var found = InText.Match(text);
        if (found.Success)
        {
            var url = found.Groups[2].Value.TrimEnd('.', ',', ';', ')', ']', '}', '!', '?', '`', '"', '\'', '>', '*');
            if (Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme is "ws" or "wss") return (found.Groups[1].Value, url);
        }

        int at = text.IndexOf('@');
        if (at < 0) return (Protocol.NormalizeCode(LastLine(text)), null); // eine ganze Einladung ohne Server: der Code steht in der letzten Zeile

        var code = Protocol.NormalizeCode(text[..at]);
        var server = text[(at + 1)..].Trim();
        bool valid = Uri.TryCreate(server, UriKind.Absolute, out var uri) && uri.Scheme is "ws" or "wss";
        return (code, valid ? server : null);
    }
}
