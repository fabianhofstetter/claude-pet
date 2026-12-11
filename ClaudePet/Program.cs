using System.IO;
using System.Threading;
using System.Windows;
using ClaudePet.Net;
using ClaudePet.Windows;

namespace ClaudePet;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // "--profile 2" erlaubt eine zweite Instanz mit eigenen Einstellungen (zum Testen der Lobby).
        string profile = "";
        int idx = Array.IndexOf(args, "--profile");
        if (idx >= 0 && idx + 1 < args.Length) profile = args[idx + 1];

        // Nur eine Krabbe pro Profil: ein zweiter Start würde sonst ein zweites Tray-Symbol und einen zweiten Tastatur-Hook anlegen.
        using var single = new Mutex(true, "ClaudePet-" + (profile.Length == 0 ? "default" : profile), out bool first);
        if (args.Contains("--updated"))
        {
            // Erst melden, dann warten: die alte beendet sich erst, wenn sie die Meldung sieht.
            Updater.SignalReady(profile);
            if (!first)
            {
                try { first = single.WaitOne(TimeSpan.FromSeconds(30)); }
                catch (AbandonedMutexException) { first = true; } // die alte ist weg, ohne freizugeben
            }
        }
        if (!first)
        {
            MessageBox.Show("Claude Pet läuft schon. Die Krabbe wohnt über der Taskleiste, und im Symbol neben der Uhr (ggf. unter ^) findest du sie auch.",
                "Claude Pet", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        Updater.DeleteLeftovers(Environment.ProcessPath!);

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.DispatcherUnhandledException += (_, e) =>
        {
            try
            {
                File.AppendAllText(Path.Combine(AppSettings.Folder, "error.log"),
                    $"[{DateTime.Now:s}] {e.Exception}\n\n");
            }
            catch { }
            e.Handled = true; // Krabbe soll weiterleben
        };

        var settings = AppSettings.Load(profile);
        var session = new LobbySession(settings);
        var pet = new LocalPetWindow(settings, session);
        pet.Show();
        // "--join CODE@ws://…" tritt gleich bei (für Lasttests, siehe bench.ps1).
        int join = Array.IndexOf(args, "--join");
        if (join >= 0 && join + 1 < args.Length)
        {
            var (code, server) = Invite.Parse(args[join + 1]);
            // "--rejoin KEY" nach einem Update: die Verbindung von vor dem Neustart weicht, statt als zweite Krabbe stehen zu bleiben.
            int rejoin = Array.IndexOf(args, "--rejoin");
            _ = session.JoinAsync(code, server, rejoin >= 0 && rejoin + 1 < args.Length ? args[rejoin + 1] : null);
        }
        app.Run();
        single.ReleaseMutex(); // nach einem Update wartet die neue Instanz darauf, nicht erst auf das Ende des Prozesses
    }
}
