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
        args = Invite.SafeArgs(args);
        string? link = args.FirstOrDefault(a => a.StartsWith("claudepet:", StringComparison.OrdinalIgnoreCase));

        // "--profile 2" erlaubt eine zweite Instanz mit eigenen Einstellungen (zum Testen der Lobby).
        string profile = "";
        int idx = Array.IndexOf(args, "--profile");
        if (idx >= 0 && idx + 1 < args.Length) profile = args[idx + 1];

        // Nur eine Krabbe pro Profil: ein zweiter Start würde sonst ein zweites Tray-Symbol und einen zweiten Tastatur-Hook anlegen.
        // Den Namen nie ändern: beim Update warten alte und neue Version über ihn aufeinander (siehe Updater.ReadyName).
        using var single = new Mutex(true, "ClaudePet-" + (profile.Length == 0 ? "default" : profile), out bool first);
        // Nach einem Update läuft die alte noch und hält den Mutex: dann wird unten gewartet, nicht abgebrochen.
        bool updated = args.Contains("--updated");
        if (!first && !updated)
        {
            if (link != null && LinkHandler.TrySend(profile, link)) return;
            MessageBox.Show("Claude Pet läuft schon. Die Krabbe wohnt über der Taskleiste, und im Symbol neben der Uhr (ggf. unter ^) findest du sie auch.",
                "Claude Pet", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.DispatcherUnhandledException += (_, e) =>
        {
            LogError(e.Exception);
            e.Handled = true; // Krabbe soll weiterleben
        };

        var settings = AppSettings.Load(profile);
        var session = new LobbySession(settings);
        var pet = new LocalPetWindow(settings, session);
        pet.Show();
        if (updated)
        {
            // Erst jetzt melden: stürzt die neue Version bis hierher ab, holt die alte ihre exe zurück.
            Updater.SignalReady(profile);
            if (!first)
            {
                // Ohne Zeitgrenze: solange die alte hängt, ist sie die Krabbe; ist sie weg, übernimmt diese.
                try { single.WaitOne(); }
                catch (AbandonedMutexException) { } // die alte ist weg, ohne freizugeben: der Mutex gehört jetzt uns
            }
            pet.AnnounceUpdated(); // erst nach dem Warten: solange es blockiert, liefe die Blase ungesehen ab
        }
        Updater.DeleteLeftovers(Environment.ProcessPath!);
        // Nur echte Releases ohne Profil: ein Test-Build zöge den Eintrag sonst an sich.
        if (Updater.Enabled && profile.Length == 0) LinkHandler.Register(Environment.ProcessPath!);
        // Erst hier: nach einem Update gehört der Name der Leitung bis zum Warten oben noch der alten Instanz.
        LinkHandler.Listen(profile, text => pet.Dispatcher.BeginInvoke(() => pet.OpenInvite(text)));
        if (link != null) pet.Dispatcher.BeginInvoke(() => pet.OpenInvite(link));
        // "--join CODE@ws://…" tritt gleich bei (für Lasttests, siehe bench.ps1).
        int join = Array.IndexOf(args, "--join");
        if (join >= 0 && join + 1 < args.Length)
        {
            var (code, server) = Invite.Parse(args[join + 1]);
            // "--rejoin KEY" nach einem Update: die Verbindung von vor dem Neustart weicht, statt als zweite Krabbe stehen zu bleiben.
            int rejoin = Array.IndexOf(args, "--rejoin");
            _ = session.JoinAsync(code, server, rejoin >= 0 && rejoin + 1 < args.Length ? args[rejoin + 1] : null);
        }
        else if (link == null && !updated && !pet.OpenDownloadInvite()) pet.OfferLastLobby();
        app.Run();
        single.ReleaseMutex(); // nach einem Update wartet die neue Instanz darauf, nicht erst auf das Ende des Prozesses
    }

    internal static void LogError(Exception e)
    {
        try { File.AppendAllText(Path.Combine(AppSettings.Folder, "error.log"), $"[{DateTime.Now:s}] {e}\n\n"); }
        catch { }
    }
}
