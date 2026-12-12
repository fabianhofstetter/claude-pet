/// <summary>Die Seite hinter einem Einladungslink: öffnet die Krabbe oder bietet sie zum Herunterladen an.</summary>
static class InvitePage
{
    public const string Html = """
        <!doctype html>
        <html lang="de">
        <head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <meta name="robots" content="noindex">
        <meta property="og:title" content="Komm in meine Claude-Pet-Lobby">
        <meta property="og:description" content="Eure Krabben laufen gegenseitig über eure Bildschirme.">
        <title>Einladung – Claude Pet</title>
        <style>
          body { margin: 0; padding: 32px 20px; background: #f7f0e6; color: #35241c; font: 17px/1.5 "Segoe UI", system-ui, sans-serif; }
          main { max-width: 26rem; margin: 0 auto; }
          h1 { font-size: 1.5rem; line-height: 1.25; }
          a.button { display: block; margin: 12px 0; padding: 12px; border: 2px solid #35241c; box-shadow: 4px 4px 0 #35241c4d;
                     color: #35241c; text-align: center; text-decoration: none; font-weight: 600; }
          a.primary { background: #a8472a; color: #fff; }
          a:focus-visible { outline: 3px solid #35241c; outline-offset: 3px; }
          p.hint { font-size: .9rem; }
        </style>
        </head>
        <body>
        <main>
          <h1>🦀 Du bist in eine Krabben-Lobby eingeladen</h1>
          <a class="button primary" id="open" href="#">In der Krabbe öffnen</a>
          <a class="button" href="https://github.com/fabianhofstetter/claude-pet/releases/latest/download/ClaudePet.exe">ClaudePet.exe herunterladen</a>
          <p><strong>Neu hier?</strong> Herunterladen, starten, dann oben auf <em>In der Krabbe öffnen</em>. Läuft unter Windows 10 und 11.</p>
          <p class="hint">Blockiert Windows die Datei? <em>Weitere Informationen</em> → <em>Trotzdem ausführen</em>.</p>
          <p class="hint">Passiert beim Öffnen nichts? Dann lade die neue Version.</p>
        </main>
        <script>document.getElementById("open").href = "claudepet:" + location.origin + location.pathname;</script>
        </body>
        </html>
        """;
}
