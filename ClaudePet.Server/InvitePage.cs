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
          h2 { font-size: 1.1rem; margin: 32px 0 0; }
          ol { padding-left: 1.4em; }
          li { margin: 6px 0; }
          li em { white-space: nowrap; }
          p.hint { font-size: .9rem; }
        </style>
        </head>
        <body>
        <main>
          <h1>🦀 Du bist in eine Krabben-Lobby eingeladen</h1>
          <p>Eure Krabben laufen dann gegenseitig über eure Bildschirme.</p>
          <a class="button primary" href="https://github.com/fabianhofstetter/claude-pet/releases/latest/download/ClaudePet.exe">ClaudePet.exe herunterladen</a>
          <ol>
            <li>Die heruntergeladene <strong>ClaudePet.exe</strong> starten. Läuft unter Windows 10 und 11.</li>
            <li>Zeigt Windows ein blaues Fenster? Auf <em>Weitere Informationen</em> klicken, dann auf <em>Trotzdem ausführen</em>.</li>
            <li>Zurück zu dieser Seite und unten auf <em>In der Krabbe öffnen</em>.</li>
          </ol>
          <h2>Krabbe schon da?</h2>
          <a class="button" id="open" href="#">In der Krabbe öffnen</a>
          <p class="hint">Passiert dabei nichts, ist deine Krabbe zu alt. Lade sie oben neu herunter.</p>
        </main>
        <script>document.getElementById("open").href = "claudepet:" + location.origin + location.pathname;</script>
        </body>
        </html>
        """;
}
