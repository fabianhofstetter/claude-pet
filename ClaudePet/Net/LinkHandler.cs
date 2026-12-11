using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using Microsoft.Win32;

namespace ClaudePet.Net;

/// <summary>Bringt einen angeklickten claudepet:-Link zur Krabbe: Windows startet die exe, die reicht ihn an die laufende weiter.</summary>
public static class LinkHandler
{
    private const int MaxBytes = 4096;

    // Je Anmeldesitzung, wie der Mutex: zwei gleichzeitig angemeldete Benutzer kommen sich nicht in die Quere.
    private static string PipeName(string profile) =>
        $"ClaudePet-link-{(profile.Length == 0 ? "default" : profile)}-{Process.GetCurrentProcess().SessionId}";

    /// <summary>Trägt claudepet: bei Windows ein, für diesen Benutzer und mit dem Pfad dieser exe (sie kann verschoben worden sein).</summary>
    public static void Register(string exePath)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\claudepet");
            key.SetValue("", "URL:Claude Pet");
            key.SetValue("URL Protocol", "");
            using var command = key.CreateSubKey(@"shell\open\command");
            command.SetValue("", $"\"{exePath}\" \"%1\"");
        }
        catch (Exception e) { Program.LogError(e); } // ohne Eintrag fehlt nur der Klick im Browser
    }

    /// <summary>Gibt den Link an die laufende Krabbe. false, wenn niemand zuhört (z. B. eine ältere Version).</summary>
    public static bool TrySend(string profile, string link)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", PipeName(profile), PipeDirection.Out, PipeOptions.CurrentUserOnly);
            pipe.Connect(1500);
            pipe.Write(Encoding.UTF8.GetBytes(link));
            return true;
        }
        catch (Exception e) when (e is TimeoutException or IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>Nimmt Links von späteren Starts entgegen, bis die App endet. <paramref name="onLink"/> läuft nicht im Takt der Oberfläche.</summary>
    public static void Listen(string profile, Action<string> onLink) => Task.Run(async () =>
    {
        var name = PipeName(profile);
        while (true)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(name, PipeDirection.In, 1, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync();
                using var timeout = new CancellationTokenSource(2000); // wer nichts schickt, blockiert den nächsten Link nicht
                var buffer = new byte[MaxBytes];
                int length = 0, read;
                while (length < MaxBytes && (read = await pipe.ReadAsync(buffer.AsMemory(length), timeout.Token)) > 0) length += read;
                onLink(Encoding.UTF8.GetString(buffer, 0, length));
            }
            catch (Exception e)
            {
                Program.LogError(e);
                await Task.Delay(5000); // z. B. Name noch von der Vorgängerin belegt
            }
        }
    });
}
