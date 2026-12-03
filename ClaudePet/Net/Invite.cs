using System.Text.RegularExpressions;
using ClaudePet.Shared;

namespace ClaudePet.Net;

/// <summary>
/// Die Einladung ist ein Satz zum Weiterschicken: wohin man gehen soll, wo es die App gibt und in der letzten Zeile der kurze Text
/// "K7M3QX@wss://dein-server/ws" (Code plus Server). Beim Einfügen findet die App diesen Text auch mitten in einer Nachricht;
/// wer nur den Code hat, kommt ohne Server-Adresse nicht in die Lobby.
/// Ältere App-Versionen verstehen nur den kurzen Text allein: wer sie noch hat, kopiert die letzte Zeile.
/// </summary>
public static class Invite
{
    public const string DownloadUrl = "https://github.com/fabianhofstetter/claude-pet/releases/latest";

    // Der Code steht nicht mitten in einem Wort; die Adresse reicht bis zum nächsten Leerzeichen (Satzzeichen am Ende gehören nicht dazu).
    private static readonly Regex InText = new(
        $@"(?<![A-Za-z0-9])([{Protocol.CodeAlphabet}]{{{Protocol.CodeLength}}})@((?i:wss?)://\S+)", RegexOptions.CultureInvariant);

    /// <summary>Der kurze Text: Code, mit Server-Adresse dahinter, wenn eine bekannt ist.</summary>
    public static string Token(string code, string? serverUrl)
    {
        var server = (serverUrl ?? "").Trim();
        return server.Length == 0 ? code : $"{code}@{server}";
    }

    /// <summary>Der Text, den "Einladung kopieren" in die Zwischenablage legt.</summary>
    public static string Format(string code, string? serverUrl) =>
        $"Komm in meine Claude-Pet-Lobby! Die App gibt es hier: {DownloadUrl}{Environment.NewLine}" +
        $"Dann Rechtsklick auf die Krabbe, Lobby, und dies einfügen:{Environment.NewLine}{Token(code, serverUrl)}";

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
    /// Liegt eine Einladung in der Zwischenablage? Gelesen wird nur, um das Muster zu prüfen; was nicht wie eine Einladung aussieht,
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

    /// <summary>Zerlegt Eingaben wie "K7M3QX", "K7M3QX@wss://…" oder eine ganze Nachricht mit dem kurzen Text darin. Server ist null, wenn keine (gültige) Adresse dabei ist.</summary>
    public static (string Code, string? Server) Parse(string text)
    {
        text = (text ?? "").Trim();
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
