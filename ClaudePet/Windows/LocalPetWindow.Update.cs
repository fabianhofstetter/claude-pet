using System.Windows;
using ClaudePet.Net;

namespace ClaudePet.Windows;

/// <summary>Neue Versionen: suchen, fragen, laden, neu starten. Die Arbeit selbst macht <see cref="Updater"/>.</summary>
public sealed partial class LocalPetWindow
{
    private UpdateInfo? _update;      // gefunden, noch nicht installiert
    private Version? _askedVersion;   // je Version fragt sie nur einmal pro Lauf, danach steht sie nur im Menü
    private bool _updating;
    private bool _updateFailed;       // noch nicht gesagt
    private Action<bool?>? _updateQuestion;
    private double _nextUpdateCheck = Now + 5; // nicht mitten in den Start

    /// <summary>Einmal pro Takt: kurz nach dem Start und dann täglich nachsehen, und bei einem Fund fragen, sobald es passt.</summary>
    private void WatchUpdate(double now)
    {
        // Erst wenn keine Frage offen ist: sie würde die Meldung verschlucken.
        if (_updateFailed && !Asking && IsVisible)
        {
            _updateFailed = false;
            ShowBubble("Das Update hat nicht geklappt. Im Menü kannst du es nochmal versuchen.", 8, BubbleLevel.Important);
        }
        if (!Updater.Enabled || !_settings.CheckUpdates) return;
        if (now >= _nextUpdateCheck)
        {
            _nextUpdateCheck = now + 24 * 60 * 60;
            _ = CheckUpdateAsync();
        }
        if (_update is not { } update || update.Version == _askedVersion || _updating) return;
        // Gerade ungelegen (Rundgang, andere Blase, Menü, versteckt, in der Hand oder in der Luft): beim nächsten Takt nochmal.
        if (_session.Busy || _tour != Tour.Off || _typingUndecided || BubbleBusy || !IsVisible || Crab.ContextMenu.IsOpen
            || _pressed || _state is State.Held or State.Falling) return;
        _askedVersion = update.Version;
        Interact();
        _updateQuestion = answer => { if (answer == true) _ = UpdateAsync(); };
        ShowChoice($"Version {update.Version} ist da. Jetzt aktualisieren?", "Ja", "Später", _updateQuestion,
            spoken: $"Zum Antworten ohne Maus: Windows-Taste plus B, Krabben-Symbol öffnen, im Menü Update auf {update.Version}.");
    }

    private async Task CheckUpdateAsync()
    {
        var found = await Updater.CheckAsync();
        // null heißt auch "offline": ein früherer Fund bleibt dann. Inzwischen abgeschaltet: verwerfen.
        if (found != null && _settings.CheckUpdates) _update = found;
    }

    private void SetCheckUpdates(bool on)
    {
        _settings.CheckUpdates = on;
        _settings.Save();
        if (on) _nextUpdateCheck = Now;
        else
        {
            _update = null;
            DismissUpdateQuestion(); // "Ja" täte jetzt nichts mehr
        }
    }

    /// <summary>Nur die Update-Frage: eine andere (Rundgang, Einladung) wartet weiter auf ihre Antwort.</summary>
    private void DismissUpdateQuestion()
    {
        if (_updateQuestion != null) DismissChoice(_updateQuestion);
    }

    private async Task UpdateAsync()
    {
        if (_updating || _update is not { } update) return;
        _updating = true;
        _updateFailed = false;
        DismissUpdateQuestion(); // über das Menü gestartet: die Frage ist beantwortet und stünde sonst über dem Fortschritt
        try
        {
            var exe = Environment.ProcessPath!;
            var fresh = exe + ".new";
            // Ambient: die Krabbe läuft dabei weiter.
            IProgress<int> progress = new Progress<int>(p => ShowBubble($"Lade Update … {p} %", 5, BubbleLevel.Ambient));
            progress.Report(0);
            await Task.Run(() => Updater.DownloadAsync(update, fresh, progress)); // sonst rechnet und schreibt der Download im Takt der Oberfläche

            // Die neue liest die Einstellungen, während diese hier noch läuft: erst alles speichern, dann nichts mehr schreiben.
            if (_lobbyWindow is { IsLoaded: true }) _lobbyWindow.Close(); // speichert beim Schließen seine Felder
            RememberHome();
            var profile = _settings.Profile;
            var args = Updater.RestartArgs(profile, _session.Code, _settings.ServerUrl, _session.RejoinKey);
            _settings.Frozen = true;
            await Task.Run(() => Updater.Swap(exe, fresh, () => Updater.Start(exe, args, profile)));
            // Nicht QuitAsync: das verlässt die Lobby, und wer allein darin ist, löscht sie damit.
            Application.Current.Shutdown();
        }
        catch (Exception e)
        {
            _updating = false;
            _settings.Frozen = false; // diese Instanz bleibt die Krabbe
            _settings.Save();
            Program.LogError(e);
            _updateFailed = true; // sagt WatchUpdate
        }
    }

    /// <summary>Nach dem Neustart durch ein Update.</summary>
    public void AnnounceUpdated() => ShowBubble($"Ich bin jetzt Version {Updater.Current}", 6, BubbleLevel.Important);
}
