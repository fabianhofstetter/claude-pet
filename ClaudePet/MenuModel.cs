namespace ClaudePet;

/// <summary>
/// Ein Eintrag der Menüs der Krabbe. Das Rechtsklick-Menü (WPF) und das Menü des Taskleisten-Symbols (WinForms) bauen
/// beide aus derselben Liste: so gibt es nichts, was nur mit der Maus erreichbar wäre.
/// </summary>
public sealed record MenuEntry
{
    /// <summary>"_" vor einem Buchstaben macht ihn zur Zugriffstaste (WPF-Schreibweise, das Tray-Menü setzt sie um). Je Menüebene nur einmal vergeben.</summary>
    public string Header { get; init; } = "";
    public bool IsSeparator { get; init; }

    /// <summary>Beschriftung eines Abschnitts (nicht anklickbar), z. B. "Größe" über den drei Größen.</summary>
    public bool IsHeading { get; init; }
    public bool Enabled { get; init; } = true;

    /// <summary>null = kein Häkchen; sonst der aktuelle Zustand eines Schalters.</summary>
    public bool? Checked { get; init; }

    /// <summary>Einfachauswahl (z. B. die Größe): statt eines Häkchens ein Punkt.</summary>
    public bool IsRadio { get; init; }

    /// <summary>Wird bei einem Schalter mit dem neuen Zustand aufgerufen.</summary>
    public Action<bool>? OnToggle { get; init; }

    public Action? OnClick { get; init; }
    public IReadOnlyList<MenuEntry>? Children { get; init; }

    public static MenuEntry Separator() => new() { IsSeparator = true };
    public static MenuEntry Heading(string header) => new() { Header = header, IsHeading = true, Enabled = false };
    public static MenuEntry Item(string header, Action onClick, bool enabled = true) => new() { Header = header, OnClick = onClick, Enabled = enabled };
    public static MenuEntry Toggle(string header, bool isOn, Action<bool> onToggle, bool enabled = true) =>
        new() { Header = header, Checked = isOn, OnToggle = onToggle, Enabled = enabled };
    public static MenuEntry Radio(string header, bool isOn, Action<bool> onToggle) =>
        new() { Header = header, Checked = isOn, OnToggle = onToggle, IsRadio = true };
    public static MenuEntry Group(string header, params MenuEntry[] children) => new() { Header = header, Children = children };
}
