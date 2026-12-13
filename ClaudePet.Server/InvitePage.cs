/// <summary>Die Seite hinter einem Einladungslink: öffnet die Krabbe oder bietet sie zum Herunterladen an.</summary>
/// <remarks>
/// Krabbe und Schriftzug sind Pixel für Pixel aus CrabSprites (Orange, fröhlich, Scheren hoch) und PixelFont übernommen,
/// Farben aus Palette und PetColors: der eingeladene Freund sieht hier zuerst dieselbe Krabbe wie später auf dem Bildschirm.
/// Nur der Knopf ist dunkler als Palette.Accent, damit weiße Schrift 4,5:1 schafft.
/// </remarks>
static class InvitePage
{
    /// <summary>Das Bild für die Linkvorschau (zwei Krabben, 1200 × 630).</summary>
    public static readonly byte[] Preview = ReadPreview();

    private static byte[] ReadPreview()
    {
        using var from = typeof(InvitePage).Assembly.GetManifestResourceStream("og.png")!;
        using var to = new MemoryStream();
        from.CopyTo(to);
        return to.ToArray();
    }

    // Vorschau-Roboter brauchen die volle Adresse. Immer https: sie erreichen den Server ohnehin nur öffentlich, und hinter Funnel kommt die Anfrage als http an.
    // shortcut: ohne Pfad-Präfix eines Proxys; wer den Server unter /pfad betreibt, bekommt nur kein Vorschaubild.
    public static string Render(HttpRequest request) =>
        Html.Replace("__ORIGIN__", System.Net.WebUtility.HtmlEncode($"https://{request.Host.Value}"));

    private const string Html = """
        <!doctype html>
        <html lang="de">
        <head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <meta name="robots" content="noindex">
        <meta name="theme-color" content="#FAF7F2">
        <meta property="og:title" content="Komm in meine Claude-Pet-Lobby">
        <meta property="og:description" content="Eure Krabben laufen gegenseitig über eure Bildschirme.">
        <meta property="og:image" content="__ORIGIN__/og.png">
        <meta property="og:image:width" content="1200">
        <meta property="og:image:height" content="630">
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
          .button { display: block; width: 100%; box-sizing: border-box; margin: 12px 0; padding: 12px; border: 2px solid #3A2A22; border-radius: 0; box-shadow: 4px 4px 0 #3A2A224d;
                    background: transparent; color: #3A2A22; font: inherit; font-weight: 600; text-align: center; text-decoration: none; cursor: pointer; }
          .button:hover { background: #F0E6DA; }
          a.button:active, button.button:active { box-shadow: none; transform: translate(4px, 4px); }
          .primary { background: #a8472a; color: #fff; }
          .primary:hover { background: #93391f; }
          .download { margin-top: 8px; }
          a { color: #a8472a; text-underline-offset: 2px; }
          a.button { color: #3A2A22; }
          a.primary { color: #fff; }
          :focus-visible { outline: 3px solid #3A2A22; outline-offset: 3px; }
          button.link { font: inherit; color: #a8472a; background: none; border: 0; padding: 0; text-decoration: underline; text-underline-offset: 2px; cursor: pointer; }
          .note { margin: 4px 0 0; font-size: .9rem; color: #6B5B52; text-align: center; }
          h2 { font-size: 1.1rem; margin: 32px 0 0; }
          ol { padding-left: 1.4em; }
          li { margin: 6px 0; }
          li::marker { font-weight: 700; color: #a8472a; }
          li em { white-space: nowrap; }
          .why { display: block; margin-top: 4px; font-size: .9rem; color: #6B5B52; }
          details { margin-top: 24px; border-top: 3px solid #D8C9BA; padding-top: 16px; }
          summary { cursor: pointer; font-weight: 600; }
          details ul { padding-left: 1.4em; }
          .status { overflow-wrap: anywhere; user-select: all; }
          .only-other, .other .only-pc { display: none; }
          .other .only-other { display: revert; }
          .other a.download { background: transparent; color: #3A2A22; }
          /* die Krabbe läuft einmal in Pixelschritten herein */
          @media (prefers-reduced-motion: no-preference) { .crab { animation: walk 1.2s steps(10) both; } }
          @keyframes walk { from { transform: translateX(-120px); } }
        </style>
        <noscript><style>.js-only { display: none; }</style></noscript>
        <script>if (!/Windows/.test(navigator.userAgent)) document.documentElement.className = "other";</script>
        </head>
        <body>
        <main>
          <header>
            <svg class="crab" aria-hidden="true" viewBox="0 0 22 18" shape-rendering="crispEdges"><path fill="#D97757" d="M2 3h2v1h-2zM18 3h2v1h-2zM2 4h2v1h-2zM18 4h2v1h-2zM2 5h2v1h-2zM18 5h2v1h-2zM2 6h18v1h-18zM4 7h14v1h-14zM4 8h3v1h-3zM8 8h6v1h-6zM15 8h3v1h-3zM4 9h2v1h-2zM7 9h1v1h-1zM9 9h4v1h-4zM14 9h1v1h-1zM16 9h2v1h-2zM6 10h10v1h-10zM4 11h14v1h-14zM4 12h14v1h-14zM5 14h1v1h-1zM7 14h1v1h-1zM14 14h1v1h-1zM16 14h1v1h-1zM5 15h1v1h-1zM7 15h1v1h-1zM14 15h1v1h-1zM16 15h1v1h-1zM5 16h1v1h-1zM7 16h1v1h-1zM14 16h1v1h-1zM16 16h1v1h-1z"/><path fill="#B4583B" d="M4 13h14v1h-14z"/><path fill="#1F1A17" d="M7 8h1v1h-1zM14 8h1v1h-1zM6 9h1v1h-1zM8 9h1v1h-1zM13 9h1v1h-1zM15 9h1v1h-1z"/><path fill="#FF9EB8" d="M4 10h2v1h-2zM16 10h2v1h-2z"/><path fill="#2B1F1A" d="M2 2h2v1h-2zM18 2h2v1h-2zM1 3h1v1h-1zM4 3h1v1h-1zM17 3h1v1h-1zM20 3h1v1h-1zM1 4h1v1h-1zM4 4h1v1h-1zM17 4h1v1h-1zM20 4h1v1h-1zM1 5h1v1h-1zM4 5h14v1h-14zM20 5h1v1h-1zM1 6h1v1h-1zM20 6h1v1h-1zM2 7h2v1h-2zM18 7h2v1h-2zM3 8h1v1h-1zM18 8h1v1h-1zM3 9h1v1h-1zM18 9h1v1h-1zM3 10h1v1h-1zM18 10h1v1h-1zM3 11h1v1h-1zM18 11h1v1h-1zM3 12h1v1h-1zM18 12h1v1h-1zM3 13h1v1h-1zM18 13h1v1h-1zM4 14h1v1h-1zM6 14h1v1h-1zM8 14h6v1h-6zM15 14h1v1h-1zM17 14h1v1h-1zM4 15h1v1h-1zM6 15h1v1h-1zM8 15h1v1h-1zM13 15h1v1h-1zM15 15h1v1h-1zM17 15h1v1h-1zM4 16h1v1h-1zM6 16h1v1h-1zM8 16h1v1h-1zM13 16h1v1h-1zM15 16h1v1h-1zM17 16h1v1h-1zM5 17h1v1h-1zM7 17h1v1h-1zM14 17h1v1h-1zM16 17h1v1h-1z"/></svg>
            <svg class="wordmark" role="img" aria-label="Claude Pet" viewBox="0 0 57 7" shape-rendering="crispEdges"><path fill="#3A2A22" d="M1 0h3v1h-3zM6 0h1v1h-1zM13 0h3v1h-3zM18 0h1v1h-1zM22 0h1v1h-1zM24 0h4v1h-4zM30 0h5v1h-5zM40 0h4v1h-4zM46 0h5v1h-5zM52 0h5v1h-5zM0 1h1v1h-1zM4 1h1v1h-1zM6 1h1v1h-1zM12 1h1v1h-1zM16 1h1v1h-1zM18 1h1v1h-1zM22 1h1v1h-1zM24 1h1v1h-1zM28 1h1v1h-1zM30 1h1v1h-1zM40 1h1v1h-1zM44 1h1v1h-1zM46 1h1v1h-1zM54 1h1v1h-1zM0 2h1v1h-1zM6 2h1v1h-1zM12 2h1v1h-1zM16 2h1v1h-1zM18 2h1v1h-1zM22 2h1v1h-1zM24 2h1v1h-1zM28 2h1v1h-1zM30 2h1v1h-1zM40 2h1v1h-1zM44 2h1v1h-1zM46 2h1v1h-1zM54 2h1v1h-1zM0 3h1v1h-1zM6 3h1v1h-1zM12 3h5v1h-5zM18 3h1v1h-1zM22 3h1v1h-1zM24 3h1v1h-1zM28 3h1v1h-1zM30 3h4v1h-4zM40 3h4v1h-4zM46 3h4v1h-4zM54 3h1v1h-1zM0 4h1v1h-1zM6 4h1v1h-1zM12 4h1v1h-1zM16 4h1v1h-1zM18 4h1v1h-1zM22 4h1v1h-1zM24 4h1v1h-1zM28 4h1v1h-1zM30 4h1v1h-1zM40 4h1v1h-1zM46 4h1v1h-1zM54 4h1v1h-1zM0 5h1v1h-1zM4 5h1v1h-1zM6 5h1v1h-1zM12 5h1v1h-1zM16 5h1v1h-1zM18 5h1v1h-1zM22 5h1v1h-1zM24 5h1v1h-1zM28 5h1v1h-1zM30 5h1v1h-1zM40 5h1v1h-1zM46 5h1v1h-1zM54 5h1v1h-1zM1 6h3v1h-3zM6 6h5v1h-5zM12 6h1v1h-1zM16 6h1v1h-1zM19 6h3v1h-3zM24 6h4v1h-4zM30 6h5v1h-5zM40 6h1v1h-1zM46 6h5v1h-5zM54 6h1v1h-1z"/></svg>
          </header>
          <h1>Du bist in eine Krabben-Lobby eingeladen</h1>
          <p>Eure Krabben laufen dann gegenseitig über eure Bildschirme.</p>
          <div class="only-other">
            <p><strong>Die Krabbe läuft nur auf Windows-PCs.</strong> Schick dir diese Seite an deinen PC und öffne sie dort.</p>
            <button type="button" class="button primary js-only" id="send">Link kopieren</button>
            <p class="note status" id="send-status" role="status"></p>
          </div>
          <p class="note only-pc">Für Windows 10 und 11, kostenlos und ohne Anmeldung</p>
          <a class="button primary download" href="https://github.com/fabianhofstetter/claude-pet/releases/latest/download/ClaudePet.exe">ClaudePet.exe herunterladen</a>
          <p class="note only-pc">Krabbe schon installiert? <a href="#schritt3">Direkt zu Schritt 3</a></p>
          <h2>So geht's<span class="only-other"> dann am PC</span></h2>
          <ol>
            <li>Die heruntergeladene <strong>ClaudePet.exe</strong> starten.
              <span class="why">Warnt dein Browser vor der Datei? Dann im Download-Menü auswählen, dass du sie behalten willst (oft hinter den drei Punkten).</span></li>
            <li>Zeigt Windows ein blaues Fenster? Auf <em>Weitere Informationen</em> klicken, dann auf <em>Trotzdem ausführen</em>.
              <span class="why">Die Warnungen kommen, weil die Krabbe ein kleines Freizeitprojekt ohne Signatur ist. Der <a href="https://github.com/fabianhofstetter/claude-pet">Quellcode liegt offen auf GitHub</a>.</span></li>
            <li id="schritt3"><span class="js-only">Zurück zu dieser Seite und auf <em>In der Krabbe öffnen</em> klicken.</span>
              <a class="button only-pc js-only" id="open" href="#">In der Krabbe öffnen</a>
              <noscript>Kopier den Link aus der Adresszeile und füg ihn in der Krabbe ein: Rechtsklick auf die Krabbe, <em>Lobby …</em>, dann <em>Link einfügen</em>.</noscript>
              <span class="why js-only">Fragt der Browser, ob er ClaudePet öffnen darf, bestätige das. Danach fragt deine Krabbe, ob du beitreten willst: <em>Beitreten</em>.</span></li>
          </ol>
          <details class="only-pc">
            <summary>Beim Öffnen passiert nichts?</summary>
            <ul>
              <li>Starte zuerst <strong>ClaudePet.exe</strong> (Schritt 1) und klick dann noch einmal.</li>
              <li class="js-only"><button type="button" class="link" id="copy">Link kopieren</button> und in der Krabbe einfügen: Rechtsklick auf die Krabbe, <em>Lobby …</em>, dann <em>Link einfügen</em>. <span class="why status" id="copy-status" role="status"></span></li>
              <li>Hilft beides nicht, ist deine Krabbe zu alt. Lade sie oben neu herunter.</li>
            </ul>
          </details>
        </main>
        <script>
          const link = location.origin + location.pathname;
          const share = !!navigator.share && document.documentElement.className === "other";
          document.getElementById("open").href = "claudepet:" + link;
          if (share) document.getElementById("send").textContent = "Link teilen";
          async function send(status, useShare) {
            try {
              if (useShare) { await navigator.share({ url: link }); return; }
              await navigator.clipboard.writeText(link);
              status.textContent = "Link kopiert.";
            } catch (e) {
              if (e.name !== "AbortError") status.textContent = link; // ohne Zwischenablage (http): zum Abtippen und Markieren
            }
          }
          document.getElementById("send").onclick = () => send(document.getElementById("send-status"), share);
          document.getElementById("copy").onclick = () => send(document.getElementById("copy-status"), false);
        </script>
        </body>
        </html>
        """;
}
