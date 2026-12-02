using System.Windows.Controls;
using ClaudePet.Sprites;

namespace ClaudePet.Windows;

/// <summary>Baut aus der Menü-Liste (<see cref="MenuEntry"/>) WPF-Einträge; die Vorlage dazu steht in <see cref="PixelTheme"/>.</summary>
public static class PixelMenu
{
    public static void Fill(ItemCollection target, IReadOnlyList<MenuEntry> entries)
    {
        foreach (var e in entries)
        {
            if (e.IsSeparator) { target.Add(new Separator()); continue; }

            var item = new MenuItem { Header = e.Header, IsEnabled = e.Enabled };
            if (e.IsHeading)
            {
                item.Tag = "heading"; // lesbar statt blass wie ein gesperrter Eintrag
                // Abschnittstitel in der Pixelschrift der Fenstertitel; der Klartext bleibt Name für Screenreader.
                var title = PixelFont.Create(e.Header, Palette.Hint, PixelType.Unit(2));
                title.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
                item.Header = title;
                System.Windows.Automation.AutomationProperties.SetName(item, e.Header);
            }
            if (e.Children != null) PixelMenu.Fill(item.Items, e.Children);
            else if (e.Checked is bool on)
            {
                item.IsCheckable = true;
                if (e.IsRadio) item.Tag = "radio";
                item.IsChecked = on;
                item.Click += (_, _) => e.OnToggle?.Invoke(item.IsChecked);
            }
            else item.Click += (_, _) => e.OnClick?.Invoke();
            target.Add(item);
        }
    }
}
