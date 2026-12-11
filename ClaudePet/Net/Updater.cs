using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace ClaudePet.Net;

/// <summary>Ein neueres Release. Sha256: 64 Hex-Zeichen, klein.</summary>
public sealed record UpdateInfo(Version Version, string Url, long Size, string Sha256);

/// <summary>Findet neue Releases auf GitHub und lädt sie geprüft herunter.</summary>
public static class Updater
{
    public const string LatestUrl = "https://api.github.com/repos/fabianhofstetter/claude-pet/releases/latest";

    // Zeitgrenzen setzt jeder Aufruf selbst: die 100 s von HttpClient würden einen langsamen Download abbrechen.
    private static readonly HttpClient Http = new()
    {
        Timeout = Timeout.InfiniteTimeSpan,
        DefaultRequestHeaders = { { "User-Agent", "ClaudePet" } },
    };

    public static Version Current { get; } = ThreeParts(typeof(Updater).Assembly.GetName().Version!);

    /// <summary>0.0.0 ist ein selbst gebauter Stand: der soll nie nach Updates suchen.</summary>
    public static bool Enabled => Current > new Version(0, 0, 0);

    /// <summary>Die GitHub-Adresse; eine andere (zum Testen) gilt nur, wenn sie auf den eigenen Rechner zeigt.</summary>
    public static string Feed(string? overrideUrl) => IsLocal(overrideUrl) ? overrideUrl! : LatestUrl;

    /// <summary>Liest die Antwort von GitHub. null, wenn nichts Neueres dabei ist oder irgendetwas nicht passt.</summary>
    public static UpdateInfo? Parse(string json, Version current, bool localFeed)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var release = doc.RootElement;
            if (!Version.TryParse(release.GetProperty("tag_name").GetString()?.TrimStart('v'), out var tag)) return null;
            var version = ThreeParts(tag);
            if (version <= ThreeParts(current)) return null;

            var asset = release.GetProperty("assets").EnumerateArray().First(a => a.GetProperty("name").GetString() == "ClaudePet.exe");
            var url = asset.GetProperty("browser_download_url").GetString()!;
            bool trusted = localFeed
                ? IsLocal(url)
                : Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.Host == "github.com";
            var size = asset.GetProperty("size").GetInt64();
            var digest = (asset.GetProperty("digest").GetString() ?? "").ToLowerInvariant();
            var sha = digest.StartsWith("sha256:") ? digest["sha256:".Length..] : "";
            return trusted && size > 0 && sha.Length == 64 && sha.All(char.IsAsciiHexDigit)
                ? new UpdateInfo(version, url, size, sha)
                : null;
        }
        catch { return null; }
    }

    /// <summary>Gibt es etwas Neueres? Offline, Anfrage-Limit oder unerwartete Antwort heißt still: nein.</summary>
    public static async Task<UpdateInfo?> CheckAsync()
    {
        try
        {
            var feed = Feed(Environment.GetEnvironmentVariable("CLAUDEPET_UPDATE_URL"));
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            return Parse(await Http.GetStringAsync(feed, timeout.Token), Current, feed != LatestUrl);
        }
        catch { return null; }
    }

    /// <summary>Lädt die neue exe nach path. Stimmen Größe oder Prüfsumme nicht, gibt es einen Fehler und keine Datei.</summary>
    public static async Task DownloadAsync(UpdateInfo info, string path, IProgress<int>? progress)
    {
        try
        {
            // Abbruch erst, wenn 30 s lang nichts kommt: die Uhr startet vor jedem Warten neu.
            var silence = TimeSpan.FromSeconds(30);
            using var stalled = new CancellationTokenSource(silence);
            using var response = await Http.GetAsync(info.Url, HttpCompletionOption.ResponseHeadersRead, stalled.Token);
            response.EnsureSuccessStatusCode();
            await using var source = await response.Content.ReadAsStreamAsync(stalled.Token);
            await using var file = File.Create(path);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[81920];
            long total = 0;
            int percent = -1;
            while (true)
            {
                stalled.CancelAfter(silence);
                int read = await source.ReadAsync(buffer, stalled.Token);
                if (read == 0) break;
                total += read;
                if (total > info.Size) throw new InvalidDataException("Download ist größer als angekündigt.");
                hash.AppendData(buffer, 0, read);
                await file.WriteAsync(buffer.AsMemory(0, read));
                int now = (int)(total * 100 / info.Size);
                if (now != percent) progress?.Report(percent = now);
            }
            if (total != info.Size || Convert.ToHexStringLower(hash.GetHashAndReset()) != info.Sha256)
                throw new InvalidDataException("Download unvollständig oder verfälscht.");
        }
        catch
        {
            // scheitert auch das Löschen (gesperrt, schreibgeschützt), zählt trotzdem der erste Fehler
            try { File.Delete(path); } catch { }
            throw;
        }
    }

    private static bool IsLocal(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" && uri.IsLoopback;

    // "0.7" und "0.7.0.0" sollen beide gleich 0.7.0 sein
    private static Version ThreeParts(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));
}
