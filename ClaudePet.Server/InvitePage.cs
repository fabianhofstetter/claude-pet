/// <summary>Die Seite hinter einem Einladungslink: öffnet die Krabbe oder bietet sie zum Herunterladen an.</summary>
/// <remarks>
/// Krabbe und Schriftzug sind Pixel für Pixel aus CrabSprites (Orange, fröhlich, Scheren hoch) und PixelFont übernommen,
/// Farben aus Palette und PetColors: der eingeladene Freund sieht hier zuerst dieselbe Krabbe wie später auf dem Bildschirm.
/// Eine Entscheidung zuerst (Krabbe herunterladen oder schon da), danach nur die Schritte, die dazu passen. Ohne JavaScript steht alles untereinander.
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
          ::selection { background: #a8472a; color: #fff; }
          main { max-width: 26rem; margin: 0 auto; }
          header { display: flex; align-items: flex-end; gap: 15px; padding-bottom: 18px; border-bottom: 3px solid #D8C9BA; }
          header svg { display: block; image-rendering: pixelated; }
          /* ganze Vielfache des Rasters (4 px, auf schmalen Handys 3 px), sonst werden die Pixel ungleich breit */
          .crab { width: 88px; height: 72px; }
          .wordmark { width: 228px; height: 28px; margin-bottom: 8px; }
          @media (max-width: 370px) { .crab { width: 66px; height: 54px; } .wordmark { width: 171px; height: 21px; margin-bottom: 6px; } }
          .pair { display: block; width: 200px; height: 72px; margin: 20px 0; }
          h1 { font-size: 1.6rem; line-height: 1.2; margin: 24px 0 8px; text-wrap: balance; }
          p, li { text-wrap: pretty; }
          .button { display: block; width: 100%; box-sizing: border-box; margin: 12px 0; padding: 12px; border: 2px solid #3A2A22; border-radius: 0; box-shadow: 4px 4px 0 #3A2A224d;
                    background: transparent; color: #3A2A22; font: inherit; font-weight: 600; text-align: center; text-decoration: none; cursor: pointer; }
          .button:hover { background: #F0E6DA; }
          a.button:active, button.button:active { box-shadow: none; transform: translate(4px, 4px); }
          .primary { background: #a8472a; color: #fff; }
          .primary:hover { background: #93391f; }
          a { color: #a8472a; text-underline-offset: 2px; }
          a.button { color: #3A2A22; }
          a.primary { color: #fff; }
          :focus-visible { outline: 3px solid #3A2A22; outline-offset: 3px; }
          button.link { font: inherit; color: #a8472a; background: none; border: 0; padding: 0; text-decoration: underline; text-underline-offset: 2px; cursor: pointer; }
          button.tap { padding: 10px; }
          .note { margin: 4px 0 0; font-size: .9rem; color: #6B5B52; text-align: center; }
          h1:focus { outline: none; } /* bekommt den Fokus nur, damit Screenreader dort weiterlesen */
          ol, ul { padding-left: 1.4em; }
          li { margin: 14px 0; }
          li::marker { font-weight: 700; color: #a8472a; }
          em { font-style: normal; font-weight: 600; }
          /* So sieht das blaue Fenster von Windows aus: wer es wiedererkennt, bricht nicht ab. */
          .blue { display: flex; flex-direction: column; align-items: flex-start; gap: 6px; max-width: 17rem; margin: 10px 0 4px; padding: 12px 14px; background: #0A5A9C; color: #fff; font-size: .8rem; line-height: 1.35; }
          .blue b { font-size: .95rem; font-weight: 600; }
          .blue u { text-underline-offset: 2px; }
          .blue i { align-self: flex-end; padding: 3px 10px; border: 1px solid #fff; font-style: normal; }
          .why { display: block; margin-top: 4px; font-size: .9rem; color: #6B5B52; }
          .status { overflow-wrap: anywhere; user-select: all; }
          .status:empty { display: none; }
          /* html trägt den Schritt: ohne Klasse (kein JavaScript) ist alles zu sehen, "wahl" → "laden" oder "oeffnen", "handy" auf allem ohne Windows */
          .js section { display: none; }
          .wahl .wahl-teil, .laden .laden-teil, .oeffnen .oeffnen-teil, .handy .handy-teil, .handy .handy-kopf { display: block; }
          .handy-teil { display: none; }
          html:not(.js) .js-only { display: none; }
          /* die Krabbe läuft einmal in Pixelschritten herein */
          @media (prefers-reduced-motion: no-preference) { .crab { animation: walk 1.2s steps(10) both; } }
          @keyframes walk { from { transform: translateX(-120px); } }
        </style>
        <script>document.documentElement.className = "js " + (/Windows/.test(navigator.userAgent) ? "wahl" : "handy");</script>
        </head>
        <body>
        <main>
          <header>
            <svg class="crab" aria-hidden="true" viewBox="0 0 22 18" shape-rendering="crispEdges"><path fill="#D97757" d="M2 3h2v1h-2zM18 3h2v1h-2zM2 4h2v1h-2zM18 4h2v1h-2zM2 5h2v1h-2zM18 5h2v1h-2zM2 6h18v1h-18zM4 7h14v1h-14zM4 8h3v1h-3zM8 8h6v1h-6zM15 8h3v1h-3zM4 9h2v1h-2zM7 9h1v1h-1zM9 9h4v1h-4zM14 9h1v1h-1zM16 9h2v1h-2zM6 10h10v1h-10zM4 11h14v1h-14zM4 12h14v1h-14zM5 14h1v1h-1zM7 14h1v1h-1zM14 14h1v1h-1zM16 14h1v1h-1zM5 15h1v1h-1zM7 15h1v1h-1zM14 15h1v1h-1zM16 15h1v1h-1zM5 16h1v1h-1zM7 16h1v1h-1zM14 16h1v1h-1zM16 16h1v1h-1z"/><path fill="#B4583B" d="M4 13h14v1h-14z"/><path fill="#1F1A17" d="M7 8h1v1h-1zM14 8h1v1h-1zM6 9h1v1h-1zM8 9h1v1h-1zM13 9h1v1h-1zM15 9h1v1h-1z"/><path fill="#FF9EB8" d="M4 10h2v1h-2zM16 10h2v1h-2z"/><path fill="#2B1F1A" d="M2 2h2v1h-2zM18 2h2v1h-2zM1 3h1v1h-1zM4 3h1v1h-1zM17 3h1v1h-1zM20 3h1v1h-1zM1 4h1v1h-1zM4 4h1v1h-1zM17 4h1v1h-1zM20 4h1v1h-1zM1 5h1v1h-1zM4 5h14v1h-14zM20 5h1v1h-1zM1 6h1v1h-1zM20 6h1v1h-1zM2 7h2v1h-2zM18 7h2v1h-2zM3 8h1v1h-1zM18 8h1v1h-1zM3 9h1v1h-1zM18 9h1v1h-1zM3 10h1v1h-1zM18 10h1v1h-1zM3 11h1v1h-1zM18 11h1v1h-1zM3 12h1v1h-1zM18 12h1v1h-1zM3 13h1v1h-1zM18 13h1v1h-1zM4 14h1v1h-1zM6 14h1v1h-1zM8 14h6v1h-6zM15 14h1v1h-1zM17 14h1v1h-1zM4 15h1v1h-1zM6 15h1v1h-1zM8 15h1v1h-1zM13 15h1v1h-1zM15 15h1v1h-1zM17 15h1v1h-1zM4 16h1v1h-1zM6 16h1v1h-1zM8 16h1v1h-1zM13 16h1v1h-1zM15 16h1v1h-1zM17 16h1v1h-1zM5 17h1v1h-1zM7 17h1v1h-1zM14 17h1v1h-1zM16 17h1v1h-1z"/></svg>
            <svg class="wordmark" role="img" aria-label="Claude Pet" viewBox="0 0 57 7" shape-rendering="crispEdges"><path fill="#3A2A22" d="M1 0h3v1h-3zM6 0h1v1h-1zM13 0h3v1h-3zM18 0h1v1h-1zM22 0h1v1h-1zM24 0h4v1h-4zM30 0h5v1h-5zM40 0h4v1h-4zM46 0h5v1h-5zM52 0h5v1h-5zM0 1h1v1h-1zM4 1h1v1h-1zM6 1h1v1h-1zM12 1h1v1h-1zM16 1h1v1h-1zM18 1h1v1h-1zM22 1h1v1h-1zM24 1h1v1h-1zM28 1h1v1h-1zM30 1h1v1h-1zM40 1h1v1h-1zM44 1h1v1h-1zM46 1h1v1h-1zM54 1h1v1h-1zM0 2h1v1h-1zM6 2h1v1h-1zM12 2h1v1h-1zM16 2h1v1h-1zM18 2h1v1h-1zM22 2h1v1h-1zM24 2h1v1h-1zM28 2h1v1h-1zM30 2h1v1h-1zM40 2h1v1h-1zM44 2h1v1h-1zM46 2h1v1h-1zM54 2h1v1h-1zM0 3h1v1h-1zM6 3h1v1h-1zM12 3h5v1h-5zM18 3h1v1h-1zM22 3h1v1h-1zM24 3h1v1h-1zM28 3h1v1h-1zM30 3h4v1h-4zM40 3h4v1h-4zM46 3h4v1h-4zM54 3h1v1h-1zM0 4h1v1h-1zM6 4h1v1h-1zM12 4h1v1h-1zM16 4h1v1h-1zM18 4h1v1h-1zM22 4h1v1h-1zM24 4h1v1h-1zM28 4h1v1h-1zM30 4h1v1h-1zM40 4h1v1h-1zM46 4h1v1h-1zM54 4h1v1h-1zM0 5h1v1h-1zM4 5h1v1h-1zM6 5h1v1h-1zM12 5h1v1h-1zM16 5h1v1h-1zM18 5h1v1h-1zM22 5h1v1h-1zM24 5h1v1h-1zM28 5h1v1h-1zM30 5h1v1h-1zM40 5h1v1h-1zM46 5h1v1h-1zM54 5h1v1h-1zM1 6h3v1h-3zM6 6h5v1h-5zM12 6h1v1h-1zM16 6h1v1h-1zM19 6h3v1h-3zM24 6h4v1h-4zM30 6h5v1h-5zM40 6h1v1h-1zM46 6h5v1h-5zM54 6h1v1h-1z"/></svg>
          </header>
          <section class="wahl-teil handy-kopf">
            <h1 tabindex="-1">Du bist in eine Krabben&#8209;Lobby eingeladen</h1>
            <p>Deine Krabbe wohnt unten auf deinem Bildschirm. In der Lobby laufen eure Krabben gegenseitig über eure Bildschirme.</p>
            <svg class="pair" aria-hidden="true" viewBox="0 0 50 18" shape-rendering="crispEdges"><path fill="#2B1F1A" d="M8 1h6v1h-6zM7 2h1v1h-1zM14 2h1v1h-1zM7 3h1v1h-1zM14 3h1v1h-1zM6 4h2v1h-2zM14 4h2v1h-2zM4 5h2v1h-2zM16 5h2v1h-2zM3 6h1v1h-1zM18 6h1v1h-1zM2 7h2v1h-2zM18 7h2v1h-2zM1 8h1v1h-1zM20 8h1v1h-1zM1 9h1v1h-1zM20 9h1v1h-1zM2 10h2v1h-2zM18 10h2v1h-2zM3 11h1v1h-1zM18 11h1v1h-1zM3 12h1v1h-1zM18 12h1v1h-1zM3 13h1v1h-1zM18 13h1v1h-1zM4 14h1v1h-1zM6 14h1v1h-1zM8 14h6v1h-6zM15 14h1v1h-1zM17 14h1v1h-1zM4 15h1v1h-1zM6 15h1v1h-1zM8 15h1v1h-1zM13 15h1v1h-1zM15 15h1v1h-1zM17 15h1v1h-1zM4 16h1v1h-1zM6 16h1v1h-1zM8 16h1v1h-1zM13 16h1v1h-1zM15 16h1v1h-1zM17 16h1v1h-1zM5 17h1v1h-1zM7 17h1v1h-1zM14 17h1v1h-1zM16 17h1v1h-1zM34 1h1v1h-1zM38 1h2v1h-2zM43 1h1v1h-1zM30 2h2v1h-2zM33 2h1v1h-1zM35 2h1v1h-1zM37 2h1v1h-1zM40 2h1v1h-1zM42 2h1v1h-1zM44 2h1v1h-1zM46 2h2v1h-2zM29 3h1v1h-1zM32 3h2v1h-2zM36 3h1v1h-1zM41 3h1v1h-1zM44 3h2v1h-2zM48 3h1v1h-1zM29 4h1v1h-1zM32 4h2v1h-2zM44 4h2v1h-2zM48 4h1v1h-1zM29 5h1v1h-1zM32 5h2v1h-2zM44 5h2v1h-2zM48 5h1v1h-1zM29 6h1v1h-1zM48 6h1v1h-1zM30 7h2v1h-2zM46 7h2v1h-2zM31 8h1v1h-1zM46 8h1v1h-1zM31 9h1v1h-1zM46 9h1v1h-1zM31 10h1v1h-1zM46 10h1v1h-1zM31 11h1v1h-1zM46 11h1v1h-1zM31 12h1v1h-1zM46 12h1v1h-1zM31 13h1v1h-1zM46 13h1v1h-1zM32 14h1v1h-1zM34 14h1v1h-1zM36 14h6v1h-6zM43 14h1v1h-1zM45 14h1v1h-1zM32 15h1v1h-1zM34 15h1v1h-1zM36 15h1v1h-1zM41 15h1v1h-1zM43 15h1v1h-1zM45 15h1v1h-1zM32 16h1v1h-1zM34 16h1v1h-1zM36 16h1v1h-1zM41 16h1v1h-1zM43 16h1v1h-1zM45 16h1v1h-1zM33 17h1v1h-1zM35 17h1v1h-1zM42 17h1v1h-1zM44 17h1v1h-1z"/><path fill="#3A3547" d="M8 2h6v1h-6zM8 3h6v1h-6zM6 5h10v1h-10z"/><path fill="#FF5C82" d="M8 4h6v1h-6z"/><path fill="#D97757" d="M4 6h14v1h-14zM4 7h14v1h-14zM2 8h5v1h-5zM8 8h6v1h-6zM15 8h5v1h-5zM2 9h4v1h-4zM7 9h1v1h-1zM9 9h4v1h-4zM14 9h1v1h-1zM16 9h4v1h-4zM6 10h10v1h-10zM4 11h14v1h-14zM4 12h14v1h-14zM5 14h1v1h-1zM7 14h1v1h-1zM14 14h1v1h-1zM16 14h1v1h-1zM5 15h1v1h-1zM7 15h1v1h-1zM14 15h1v1h-1zM16 15h1v1h-1zM5 16h1v1h-1zM7 16h1v1h-1zM14 16h1v1h-1zM16 16h1v1h-1z"/><path fill="#1F1A17" d="M7 8h1v1h-1zM14 8h1v1h-1zM6 9h1v1h-1zM8 9h1v1h-1zM13 9h1v1h-1zM15 9h1v1h-1zM35 8h1v1h-1zM42 8h1v1h-1zM34 9h1v1h-1zM36 9h1v1h-1zM41 9h1v1h-1zM43 9h1v1h-1z"/><path fill="#FF9EB8" d="M4 10h2v1h-2zM16 10h2v1h-2zM32 10h2v1h-2zM44 10h2v1h-2z"/><path fill="#B4583B" d="M4 13h14v1h-14z"/><path fill="#FFD23F" d="M34 2h1v1h-1zM38 2h2v1h-2zM43 2h1v1h-1zM34 3h2v1h-2zM37 3h4v1h-4zM42 3h2v1h-2zM34 4h2v1h-2zM37 4h4v1h-4zM42 4h2v1h-2z"/><path fill="#5B8DEF" d="M30 3h2v1h-2zM46 3h2v1h-2zM30 4h2v1h-2zM46 4h2v1h-2zM30 5h2v1h-2zM46 5h2v1h-2zM30 6h18v1h-18zM32 7h14v1h-14zM32 8h3v1h-3zM36 8h6v1h-6zM43 8h3v1h-3zM32 9h2v1h-2zM35 9h1v1h-1zM37 9h4v1h-4zM42 9h1v1h-1zM44 9h2v1h-2zM34 10h10v1h-10zM32 11h14v1h-14zM32 12h14v1h-14zM33 14h1v1h-1zM35 14h1v1h-1zM42 14h1v1h-1zM44 14h1v1h-1zM33 15h1v1h-1zM35 15h1v1h-1zM42 15h1v1h-1zM44 15h1v1h-1zM33 16h1v1h-1zM35 16h1v1h-1zM42 16h1v1h-1zM44 16h1v1h-1z"/><path fill="#D42F3C" d="M36 4h1v1h-1zM41 4h1v1h-1z"/><path fill="#A8690F" d="M34 5h10v1h-10z"/><path fill="#3D68C2" d="M32 13h14v1h-14z"/></svg>
          </section>
          <section class="wahl-teil" id="wahl">
            <a class="button primary download" id="get" href="https://github.com/fabianhofstetter/claude-pet/releases/latest/download/ClaudePet.exe">Krabbe herunterladen</a>
            <a class="button open js-only" id="have" href="#">Ich habe sie schon</a>
            <p class="note">Für Windows 10 und 11, kostenlos und ohne Anmeldung</p>
          </section>
          <section class="handy-teil">
            <p><strong>Die Krabbe läuft nur auf Windows-PCs.</strong> Schick dir den Link, zum Beispiel als Mail an dich selbst, und öffne ihn an deinem PC.</p>
            <button type="button" class="button primary" id="send">Link kopieren</button>
            <p class="note status" id="send-status" role="status"></p>
            <p class="note"><button type="button" class="link tap" id="pc">Ich bin schon an einem Windows-PC</button></p>
          </section>
          <section class="laden-teil">
            <h1 tabindex="-1">Gleich geschafft</h1>
            <p class="js-only">Der Download startet nicht? <a class="download" href="https://github.com/fabianhofstetter/claude-pet/releases/latest/download/ClaudePet.exe">Nochmal herunterladen</a></p>
            <ol>
              <li>Warnt dein Browser vor der Datei? Wähl <em>Behalten</em>, oft hinter den drei Punkten.</li>
              <li>Öffne <em>ClaudePet.exe</em> aus deinen Downloads.</li>
              <li>Zeigt Windows ein blaues Fenster? Klick auf <em>Weitere Informationen</em>, dann auf <em>Trotzdem ausführen</em>.
                <span class="blue" aria-hidden="true"><b>Der Computer wurde durch Windows geschützt</b><u>Weitere Informationen</u><i>Trotzdem ausführen</i></span></li>
              <li><span class="js-only">Deine Krabbe fragt dich, ob du beitreten willst. Klick auf <em>Beitreten</em>.</span>
                <noscript>Kopier den Link aus der Adresszeile. Dann Rechtsklick auf die Krabbe, <em>Lobby …</em>, <em>Link einfügen</em>.</noscript></li>
            </ol>
            <p>Die Warnungen kommen, weil die Krabbe ein kleines Freizeitprojekt ohne Signatur ist. Der <a href="https://github.com/fabianhofstetter/claude-pet">Quellcode liegt offen auf GitHub</a>.</p>
            <p>Sie startet nie von selbst. Willst du sie loswerden: Rechtsklick auf die Krabbe, <em>Beenden</em>, dann die Datei löschen. Übrig bleiben nur ihre Einstellungen und der Eintrag, der Einladungslinks öffnet.</p>
            <p class="js-only">Sie läuft schon, fragt aber nicht?</p>
            <a class="button open js-only" href="#">In der Krabbe öffnen</a>
          </section>
          <section class="oeffnen-teil js-only">
            <h1 tabindex="-1">Dein Browser fragt gleich</h1>
            <p>Erlaub ihm, Claude Pet zu öffnen. Deine Krabbe fragt dich dann, ob du beitreten willst: Klick auf <em>Beitreten</em>.</p>
            <p><strong>Nichts passiert?</strong> Starte die Krabbe und versuch es noch einmal.</p>
            <a class="button open" href="#">Nochmal öffnen</a>
            <ul>
              <li><button type="button" class="link" id="copy">Kopier den Link</button>. Dann Rechtsklick auf die Krabbe, <em>Lobby …</em>, <em>Link einfügen</em>. Bist du noch in einer anderen Lobby, verlass sie vorher. <span class="why status" id="copy-status" role="status"></span></li>
              <li>Krabbe nicht mehr da oder sehr alt? <a class="download" href="https://github.com/fabianhofstetter/claude-pet/releases/latest/download/ClaudePet.exe">Lade sie neu herunter</a>.</li>
            </ul>
          </section>
        </main>
        <script>
          const link = location.origin + location.pathname, page = document.documentElement;
          const share = !!navigator.share && page.classList.contains("handy");
          const first = page.className.slice(3);
          // Jeder Schritt ist ein Eintrag im Verlauf: der Zurück-Knopf des Browsers führt zur Auswahl, nicht aus der Einladung.
          function show(step, back) {
            if (!back && page.className !== "js " + step) history.pushState({ step }, "");
            page.className = "js " + step;
            document.querySelector("." + step + "-teil h1")?.focus({ preventScroll: true });
            scrollTo(0, 0);
          }
          onpopstate = e => show(e.state?.step ?? first, true);
          if (history.state?.step) show(history.state.step, true); // neu geladen: derselbe Schritt
          // Wer schon einmal "öffnen" gewählt hat, hat die Krabbe wohl: dann steht das vorn. Wer danach herunterlädt, hatte sich verklickt.
          const known = { get: () => { try { return localStorage.krabbe; } catch { } }, set: () => { try { localStorage.krabbe = 1; } catch { } }, clear: () => { try { delete localStorage.krabbe; } catch { } } };
          document.querySelectorAll(".open").forEach(a => { a.href = "claudepet:" + link; a.onclick = () => { known.set(); show("oeffnen"); }; });
          // Hinter # geht der Link nicht an GitHub, der Browser vermerkt ihn aber an der Datei: so weiß die Krabbe beim ersten Start, wohin (Invite.FromDownload).
          document.querySelectorAll(".download").forEach(a => { a.href += "#" + link; a.onclick = () => { known.clear(); show("laden"); }; });
          const get = document.getElementById("get"), have = document.getElementById("have");
          if (known.get()) {
            get.before(have);
            have.textContent = "In der Krabbe öffnen";
            get.textContent = "Krabbe neu herunterladen";
            have.classList.add("primary");
            get.classList.remove("primary");
          }
          document.getElementById("pc").onclick = () => { show("wahl"); get.focus(); };
          if (share) document.getElementById("send").textContent = "Link teilen";
          async function send(status, useShare) {
            try {
              if (useShare) { await navigator.share({ url: link }); status.textContent = "Geteilt. Öffne den Link jetzt an deinem PC."; return; }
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
