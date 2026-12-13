/// <summary>Die Seite hinter einem Einladungslink: öffnet die Krabbe oder bietet sie zum Herunterladen an.</summary>
/// <remarks>
/// Krabbe und Schriftzug sind Pixel für Pixel aus CrabSprites (Orange, fröhlich, Scheren hoch) und PixelFont übernommen,
/// Farben aus Palette und PetColors: der eingeladene Freund sieht hier zuerst dieselbe Krabbe wie später auf dem Bildschirm.
/// Nur der Knopf ist dunkler als Palette.Accent, damit weiße Schrift 4,5:1 schafft.
/// </remarks>
static class InvitePage
{
    public const string Html = """
        <!doctype html>
        <html lang="de">
        <head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <meta name="robots" content="noindex">
        <meta name="theme-color" content="#FAF7F2">
        <meta property="og:title" content="Komm in meine Claude-Pet-Lobby">
        <meta property="og:description" content="Eure Krabben laufen gegenseitig über eure Bildschirme.">
        <title>Einladung – Claude Pet</title>
        <style>
          body { margin: 0; padding: 32px 20px; background: #FAF7F2; color: #3A2A22; font: 17px/1.5 "Segoe UI", system-ui, sans-serif; }
          ::selection { background: #D97757; color: #fff; }
          main { max-width: 26rem; margin: 0 auto; }
          header { display: flex; align-items: flex-end; gap: 15px; padding-bottom: 18px; border-bottom: 3px solid #D8C9BA; }
          header svg { display: block; image-rendering: pixelated; }
          /* ganze Vielfache des Rasters (4 px, auf schmalen Handys 3 px), sonst werden die Pixel ungleich breit */
          .crab { width: 88px; height: 72px; }
          .wordmark { width: 228px; height: 28px; margin-bottom: 8px; }
          @media (max-width: 370px) { .crab { width: 66px; height: 54px; } .wordmark { width: 171px; height: 21px; margin-bottom: 6px; } }
          h1 { font-size: 1.6rem; line-height: 1.2; margin: 24px 0 8px; text-wrap: balance; }
          p, li { text-wrap: pretty; }
          a.button { display: block; margin: 12px 0; padding: 12px; border: 2px solid #3A2A22; box-shadow: 4px 4px 0 #3A2A224d;
                     color: #3A2A22; text-align: center; text-decoration: none; font-weight: 600; }
          a.button:active { box-shadow: none; transform: translate(4px, 4px); }
          a.primary { background: #a8472a; color: #fff; margin-top: 20px; }
          a:focus-visible { outline: 3px solid #3A2A22; outline-offset: 3px; }
          .note { margin: 4px 0 0; font-size: .9rem; color: #6B5B52; text-align: center; }
          h2 { font-size: 1.1rem; margin: 32px 0 0; }
          ol { padding-left: 1.4em; }
          li { margin: 6px 0; }
          li::marker { font-weight: 700; color: #a8472a; }
          li em { white-space: nowrap; }
          p.hint { font-size: .9rem; color: #6B5B52; }
        </style>
        </head>
        <body>
        <main>
          <header>
            <svg class="crab" aria-hidden="true" viewBox="0 0 22 18" shape-rendering="crispEdges"><path fill="#D97757" d="M2 3h2v1h-2zM18 3h2v1h-2zM2 4h2v1h-2zM18 4h2v1h-2zM2 5h2v1h-2zM18 5h2v1h-2zM2 6h18v1h-18zM4 7h14v1h-14zM4 8h3v1h-3zM8 8h6v1h-6zM15 8h3v1h-3zM4 9h2v1h-2zM7 9h1v1h-1zM9 9h4v1h-4zM14 9h1v1h-1zM16 9h2v1h-2zM6 10h10v1h-10zM4 11h14v1h-14zM4 12h14v1h-14zM5 14h1v1h-1zM7 14h1v1h-1zM14 14h1v1h-1zM16 14h1v1h-1zM5 15h1v1h-1zM7 15h1v1h-1zM14 15h1v1h-1zM16 15h1v1h-1zM5 16h1v1h-1zM7 16h1v1h-1zM14 16h1v1h-1zM16 16h1v1h-1z"/><path fill="#B4583B" d="M4 13h14v1h-14z"/><path fill="#1F1A17" d="M7 8h1v1h-1zM14 8h1v1h-1zM6 9h1v1h-1zM8 9h1v1h-1zM13 9h1v1h-1zM15 9h1v1h-1z"/><path fill="#FF9EB8" d="M4 10h2v1h-2zM16 10h2v1h-2z"/><path fill="#2B1F1A" d="M2 2h2v1h-2zM18 2h2v1h-2zM1 3h1v1h-1zM4 3h1v1h-1zM17 3h1v1h-1zM20 3h1v1h-1zM1 4h1v1h-1zM4 4h1v1h-1zM17 4h1v1h-1zM20 4h1v1h-1zM1 5h1v1h-1zM4 5h14v1h-14zM20 5h1v1h-1zM1 6h1v1h-1zM20 6h1v1h-1zM2 7h2v1h-2zM18 7h2v1h-2zM3 8h1v1h-1zM18 8h1v1h-1zM3 9h1v1h-1zM18 9h1v1h-1zM3 10h1v1h-1zM18 10h1v1h-1zM3 11h1v1h-1zM18 11h1v1h-1zM3 12h1v1h-1zM18 12h1v1h-1zM3 13h1v1h-1zM18 13h1v1h-1zM4 14h1v1h-1zM6 14h1v1h-1zM8 14h6v1h-6zM15 14h1v1h-1zM17 14h1v1h-1zM4 15h1v1h-1zM6 15h1v1h-1zM8 15h1v1h-1zM13 15h1v1h-1zM15 15h1v1h-1zM17 15h1v1h-1zM4 16h1v1h-1zM6 16h1v1h-1zM8 16h1v1h-1zM13 16h1v1h-1zM15 16h1v1h-1zM17 16h1v1h-1zM5 17h1v1h-1zM7 17h1v1h-1zM14 17h1v1h-1zM16 17h1v1h-1z"/></svg>
            <svg class="wordmark" role="img" aria-label="Claude Pet" viewBox="0 0 57 7" shape-rendering="crispEdges"><path fill="#3A2A22" d="M1 0h3v1h-3zM6 0h1v1h-1zM13 0h3v1h-3zM18 0h1v1h-1zM22 0h1v1h-1zM24 0h4v1h-4zM30 0h5v1h-5zM40 0h4v1h-4zM46 0h5v1h-5zM52 0h5v1h-5zM0 1h1v1h-1zM4 1h1v1h-1zM6 1h1v1h-1zM12 1h1v1h-1zM16 1h1v1h-1zM18 1h1v1h-1zM22 1h1v1h-1zM24 1h1v1h-1zM28 1h1v1h-1zM30 1h1v1h-1zM40 1h1v1h-1zM44 1h1v1h-1zM46 1h1v1h-1zM54 1h1v1h-1zM0 2h1v1h-1zM6 2h1v1h-1zM12 2h1v1h-1zM16 2h1v1h-1zM18 2h1v1h-1zM22 2h1v1h-1zM24 2h1v1h-1zM28 2h1v1h-1zM30 2h1v1h-1zM40 2h1v1h-1zM44 2h1v1h-1zM46 2h1v1h-1zM54 2h1v1h-1zM0 3h1v1h-1zM6 3h1v1h-1zM12 3h5v1h-5zM18 3h1v1h-1zM22 3h1v1h-1zM24 3h1v1h-1zM28 3h1v1h-1zM30 3h4v1h-4zM40 3h4v1h-4zM46 3h4v1h-4zM54 3h1v1h-1zM0 4h1v1h-1zM6 4h1v1h-1zM12 4h1v1h-1zM16 4h1v1h-1zM18 4h1v1h-1zM22 4h1v1h-1zM24 4h1v1h-1zM28 4h1v1h-1zM30 4h1v1h-1zM40 4h1v1h-1zM46 4h1v1h-1zM54 4h1v1h-1zM0 5h1v1h-1zM4 5h1v1h-1zM6 5h1v1h-1zM12 5h1v1h-1zM16 5h1v1h-1zM18 5h1v1h-1zM22 5h1v1h-1zM24 5h1v1h-1zM28 5h1v1h-1zM30 5h1v1h-1zM40 5h1v1h-1zM46 5h1v1h-1zM54 5h1v1h-1zM1 6h3v1h-3zM6 6h5v1h-5zM12 6h1v1h-1zM16 6h1v1h-1zM19 6h3v1h-3zM24 6h4v1h-4zM30 6h5v1h-5zM40 6h1v1h-1zM46 6h5v1h-5zM54 6h1v1h-1z"/></svg>
          </header>
          <h1>Du bist in eine Krabben-Lobby eingeladen</h1>
          <p>Eure Krabben laufen dann gegenseitig über eure Bildschirme.</p>
          <a class="button primary" href="https://github.com/fabianhofstetter/claude-pet/releases/latest/download/ClaudePet.exe">ClaudePet.exe herunterladen</a>
          <p class="note">Kostenlos, ohne Anmeldung, für Windows 10 und 11</p>
          <ol>
            <li>Die heruntergeladene <strong>ClaudePet.exe</strong> starten.</li>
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
