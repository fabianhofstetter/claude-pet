namespace ClaudePet.Play;

/// <param name="Riddle">Steht in "So geht's", bis man es gefunden hat.</param>
/// <param name="How">Steht dort danach.</param>
public sealed record Secret(string Key, string Name, string Riddle, string How);

/// <summary>Was man nur durch Bewegen der Krabbe entdeckt. Gefundenes merkt sich <see cref="AppSettings.Found"/>.</summary>
public static class Secrets
{
    public static readonly Secret[] All =
    {
        new("baby", "Nachwuchs", "Ein Panzer hält viel aus. Aber nicht alles, und nicht viermal.", "Viermal hart aufprallen lassen oder anklopfen wie ein Ei, bis der Panzer aufbricht."),
        new("huckepack", "Huckepack", "Von Mamas Kopf aus sieht man am weitesten.", "Ein Baby auf meinem Kopf absetzen."),
        new("turm", "Krabbenturm", "Eins, zwei, drei, hoch hinaus.", "Drei Babys auf meinem Kopf stapeln."),
        new("schuetteln", "Schüttelkrabbe", "Was habe ich bloß alles in den Taschen?", "Hochheben und schnell links und rechts schütteln. Im Dezember schneit es."),
        new("drehwurm", "Drehwurm", "Karussell fahren, bis die Sterne kommen.", "Hochheben und drei schnelle Kreise drehen."),
        new("ballon", "Heißluftkrabbe", "Eine Luftpumpe geht auch immer rauf und runter.", "Hochheben, schnell auf und ab pumpen, loslassen. Ein Klick lässt mich platzen."),
        new("wiegen", "Schlaflied", "Ganz sanft, hin und her, hin und her …", "Hochheben und langsam hin und her wiegen."),
        new("wand", "Wandkrabbe", "Wände sind auch nur Böden, die stehen.", "Weiter oben am seitlichen Bildschirmrand ruhig loslassen."),
        new("fledermaus", "Fledermaus", "Kopfüber sieht alles anders aus.", "Ganz oben am Bildschirmrand ruhig loslassen."),
        new("salto", "Salto", "Mit genug Schwung wird mir ganz anders.", "Richtig schnell werfen."),
        new("flipper", "Flipper", "Links, rechts, und das in einem Flug.", "So werfen, dass ich zweimal an die Seiten pralle."),
        new("fangen", "Luftnummer", "Wer mich zweimal aus der Luft pflückt, will wohl spielen.", "Zweimal nacheinander im Flug fangen, dann loslassen."),
        new("ecken", "Regenbogen", "Vier Ecken hat der Bildschirm. Zeig sie mir alle.", "In einem Zug in alle vier Ecken des Bildschirms ziehen."),
    };
}
