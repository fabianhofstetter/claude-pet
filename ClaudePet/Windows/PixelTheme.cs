using System.Windows;
using System.Windows.Markup;

namespace ClaudePet.Windows;

/// <summary>
/// Gemeinsame Optik für Lobby- und Hilfe-Fenster: eckig, 2 px Tintenrand, Pixel-Häkchen und -Pfeile wie die Krabbe selbst.
/// Statt der Windows-Standardvorlagen (blauer Hover, runde Kringel) – die machten weiße Schrift beim Überfahren unlesbar.
/// Farben: Ink #3A2A22 (12,8:1 auf Creme), Akzent #B4583B (4,8:1 mit weißer Schrift), Hinweistext #6B5B52 (6,1:1).
/// </summary>
public static class PixelTheme
{
    public static void Apply(FrameworkElement owner)
    {
        string xaml = Palette.HighContrast ? HighContrastXaml() : Xaml;
        if (PixelType.Factor != 1)
        {
            // Schriftgröße der Vorlagen (14 px) folgt der Windows-Einstellung "Textgröße".
            string size = PixelType.Body.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            xaml = xaml.Replace("Property=\"FontSize\" Value=\"14\"", $"Property=\"FontSize\" Value=\"{size}\"")
                       .Replace("FontSize=\"14\"", $"FontSize=\"{size}\"");

            // Kästchen, Farbfelder, Pfeile und Häkchen wachsen mit: bei 200 % Schrift blieben sie sonst winzig neben dem Text.
            // Pixel-Bilder in ganzen Einheiten (unit), Flächen und Breiten gerundet (S).
            string S(double v) => Math.Round(v * PixelType.Factor).ToString(System.Globalization.CultureInfo.InvariantCulture);
            double unit = Math.Max(1, Math.Round(2 * PixelType.Factor));
            string N(double v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture);
            xaml = xaml.Replace("<Grid Width=\"22\" Height=\"22\"", $"<Grid Width=\"{S(22)}\" Height=\"{S(22)}\"")
                       .Replace("<Grid Width=\"40\" Height=\"40\"", $"<Grid Width=\"{S(40)}\" Height=\"{S(40)}\"")
                       .Replace("<Grid Width=\"16\" Height=\"16\"", $"<Grid Width=\"{S(16)}\" Height=\"{S(16)}\"")
                       .Replace("Margin=\"6,6,6,14\"", $"Margin=\"6,6,6,{S(14)}\"") // Platz fürs Häkchen unter dem Zubehör-Bild
                       .Replace("ScaleX=\"2\" ScaleY=\"2\"", $"ScaleX=\"{N(unit)}\" ScaleY=\"{N(unit)}\"")
                       .Replace("Property=\"Width\" Value=\"14\"", $"Property=\"Width\" Value=\"{S(14)}\"")
                       .Replace("Property=\"MinWidth\" Value=\"200\"", $"Property=\"MinWidth\" Value=\"{S(200)}\"")
                       .Replace("ColumnDefinition Width=\"28\"", $"ColumnDefinition Width=\"{S(28)}\"")
                       .Replace("Width=\"14\" Height=\"10\" Stretch", $"Width=\"{N(7 * unit)}\" Height=\"{N(5 * unit)}\" Stretch")
                       .Replace("Width=\"8\" Height=\"8\" Stretch", $"Width=\"{N(8 * Math.Max(1, Math.Round(PixelType.Factor)))}\" Height=\"{N(8 * Math.Max(1, Math.Round(PixelType.Factor)))}\" Stretch")
                       .Replace("Width=\"8\" Height=\"14\" Stretch", $"Width=\"{N(4 * unit)}\" Height=\"{N(7 * unit)}\" Stretch");
        }
        owner.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(xaml));
    }

    /// <summary>
    /// Kontrastmodus: dieselben Formen, aber mit den Systemfarben der Person statt der Krabbenfarben.
    /// Weiß ist in der Vorlage mal Fläche, mal Schrift auf der Akzentfarbe: erst die Schrift tauschen, dann den Rest.
    /// </summary>
    private static string HighContrastXaml()
    {
        string window = Palette.HexOf(SystemColors.WindowColor), text = Palette.HexOf(SystemColors.WindowTextColor);
        string highlight = Palette.HexOf(SystemColors.HighlightColor), onHighlight = Palette.HexOf(SystemColors.HighlightTextColor);
        return Xaml
            .Replace("Property=\"Foreground\" Value=\"White\"", $"Property=\"Foreground\" Value=\"{onHighlight}\"")
            .Replace("Property=\"SelectionTextBrush\" Value=\"#3A2A22\"", $"Property=\"SelectionTextBrush\" Value=\"{onHighlight}\"")
            .Replace("Property=\"SelectionOpacity\" Value=\"0.35\"", "Property=\"SelectionOpacity\" Value=\"1\"") // Kontrastmodus: Systemfarben, deckend
            .Replace("\"White\"", $"\"{window}\"")
            .Replace("#3A2A22", text).Replace("#6B5B52", text)
            .Replace("#FAF7F2", window).Replace("#F1E4D7", window)
            .Replace("#D8C9BA", text).Replace("#8C7A6E", text)
            .Replace("#B4583B", highlight)
            .Replace("#7A6B62", Palette.HexOf(SystemColors.GrayTextColor)); // Ausgegrautes im Menü
    }

    // Häkchen (7x5) und Dreiecke sind unten als Rechtecke aus ganzen Einheiten gezeichnet, ohne Kantenglättung bleiben sie scharf.
    private const string Xaml = """
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">

  <!-- Fokusrahmen als Pixel-Ring: 2 px Akzent, Ecken um ein Raster-Pixel gestuft wie bei Knöpfen und Feldern.
       Vier Balken, jeder um 2 px eingerückt, dazu ein Punkt je Ecke; innen bleibt er durchsichtig. -->
  <ControlTemplate x:Key="PixelRing" TargetType="ContentControl">
    <Grid SnapsToDevicePixels="True">
      <Rectangle Fill="#B4583B" Height="2" Margin="2,0" VerticalAlignment="Top"/>
      <Rectangle Fill="#B4583B" Height="2" Margin="2,0" VerticalAlignment="Bottom"/>
      <Rectangle Fill="#B4583B" Width="2" Margin="0,2" HorizontalAlignment="Left"/>
      <Rectangle Fill="#B4583B" Width="2" Margin="0,2" HorizontalAlignment="Right"/>
      <Rectangle Fill="#B4583B" Width="2" Height="2" Margin="2" HorizontalAlignment="Left" VerticalAlignment="Top"/>
      <Rectangle Fill="#B4583B" Width="2" Height="2" Margin="2" HorizontalAlignment="Right" VerticalAlignment="Top"/>
      <Rectangle Fill="#B4583B" Width="2" Height="2" Margin="2" HorizontalAlignment="Left" VerticalAlignment="Bottom"/>
      <Rectangle Fill="#B4583B" Width="2" Height="2" Margin="2" HorizontalAlignment="Right" VerticalAlignment="Bottom"/>
    </Grid>
  </ControlTemplate>

  <!-- Fokusrahmen: 2 px Akzent mit 4 px Abstand. Als FocusVisualStyle zeichnet WPF ihn nur, wenn der Fokus per Tastatur kam,
       nicht nach jedem Mausklick (ein Trigger auf IsKeyboardFocused ließ ihn an jedem angeklickten Knopf stehen). -->
  <Style x:Key="PixelFocus">
    <Setter Property="Control.Template">
      <Setter.Value>
        <ControlTemplate>
          <ContentControl Template="{StaticResource PixelRing}" Margin="-4" Focusable="False" IsHitTestVisible="False"/>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Schaltfläche wie eine Spieltaste: 2 px Tintenrand mit gestuften Ecken, steht auf einem harten 2-px-Schatten und sinkt beim Drücken
       hinein. Hover und Druck dunkeln eine Deckschicht ab, so bleibt jede Schriftfarbe lesbar. Gesperrt liegt sie flach (kein Schatten). -->
  <Style TargetType="Button">
    <Setter Property="Background" Value="White"/>
    <Setter Property="Foreground" Value="#3A2A22"/>
    <Setter Property="BorderBrush" Value="#3A2A22"/>
    <Setter Property="Padding" Value="14,7"/>
    <Setter Property="FontSize" Value="14"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="FocusVisualStyle" Value="{StaticResource PixelFocus}"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="Button">
          <Grid SnapsToDevicePixels="True">
            <Grid x:Name="Shadow" Margin="2,2,0,0">
              <Rectangle Fill="#3A2A22" Margin="2,0"/>
              <Rectangle Fill="#3A2A22" Margin="0,2"/>
            </Grid>
            <Grid x:Name="Face" Margin="0,0,2,2">
              <Rectangle Fill="{TemplateBinding BorderBrush}" Margin="2,0"/>
              <Rectangle Fill="{TemplateBinding BorderBrush}" Margin="0,2"/>
              <Rectangle Fill="{TemplateBinding Background}" Margin="2"/>
              <Rectangle x:Name="Overlay" Fill="#3A2A22" Opacity="0" Margin="2"/>
              <Rectangle Fill="{TemplateBinding BorderBrush}" Width="2" Height="2" Margin="2" HorizontalAlignment="Left" VerticalAlignment="Top"/>
              <Rectangle Fill="{TemplateBinding BorderBrush}" Width="2" Height="2" Margin="2" HorizontalAlignment="Right" VerticalAlignment="Top"/>
              <Rectangle Fill="{TemplateBinding BorderBrush}" Width="2" Height="2" Margin="2" HorizontalAlignment="Left" VerticalAlignment="Bottom"/>
              <Rectangle Fill="{TemplateBinding BorderBrush}" Width="2" Height="2" Margin="2" HorizontalAlignment="Right" VerticalAlignment="Bottom"/>
              <Border Margin="2" Padding="{TemplateBinding Padding}">
                <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center" RecognizesAccessKey="True"/>
              </Border>
            </Grid>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Overlay" Property="Opacity" Value="0.12"/></Trigger>
            <Trigger Property="IsPressed" Value="True">
              <Setter TargetName="Overlay" Property="Opacity" Value="0.24"/>
              <Setter TargetName="Face" Property="Margin" Value="2,2,0,0"/>
              <Setter TargetName="Shadow" Property="Visibility" Value="Hidden"/>
            </Trigger>
            <Trigger Property="IsEnabled" Value="False">
              <Setter TargetName="Face" Property="Opacity" Value="0.5"/>
              <Setter TargetName="Shadow" Property="Visibility" Value="Hidden"/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key="PrimaryButton" TargetType="Button" BasedOn="{StaticResource {x:Type Button}}">
    <Setter Property="Background" Value="#B4583B"/>
    <Setter Property="Foreground" Value="White"/>
    <Setter Property="FontWeight" Value="SemiBold"/>
  </Style>

  <!-- Leiser Knopf für Nebensachen: unterstrichene Tinte ohne Rahmen und Schatten, damit neben der Hauptaktion nicht alles gleich laut ist.
       Hover und Druck dunkeln wie beim großen Knopf eine Deckschicht ab, der Tastaturring ist derselbe. -->
  <Style x:Key="QuietButton" TargetType="Button">
    <Setter Property="Foreground" Value="#3A2A22"/>
    <Setter Property="Padding" Value="6,4"/>
    <Setter Property="FontSize" Value="14"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="FocusVisualStyle" Value="{StaticResource PixelFocus}"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="Button">
          <Grid Background="Transparent" SnapsToDevicePixels="True">
            <Rectangle x:Name="Overlay" Fill="#3A2A22" Opacity="0"/>
            <Border Padding="{TemplateBinding Padding}">
              <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center" RecognizesAccessKey="True">
                <ContentPresenter.Resources>
                  <Style TargetType="TextBlock"><Setter Property="TextDecorations" Value="Underline"/></Style>
                </ContentPresenter.Resources>
              </ContentPresenter>
            </Border>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Overlay" Property="Opacity" Value="0.12"/></Trigger>
            <Trigger Property="IsPressed" Value="True"><Setter TargetName="Overlay" Property="Opacity" Value="0.24"/></Trigger>
            <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.5"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Schließen in der Titelleiste (siehe PixelChrome): Pixel-X, beim Überfahren invertiert wie die Markierung im Menü -->
  <Style x:Key="PixelCaptionButton" TargetType="Button">
    <Setter Property="IsTabStop" Value="False"/>
    <Setter Property="Cursor" Value="Arrow"/>
    <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="Button">
          <Grid x:Name="Bd" Background="#FAF7F2" SnapsToDevicePixels="True">
            <Path x:Name="X" Fill="#3A2A22" Stretch="None" RenderOptions.EdgeMode="Aliased" HorizontalAlignment="Center" VerticalAlignment="Center"
                  Data="M0,0h1v1h-1z M6,0h1v1h-1z M1,1h1v1h-1z M5,1h1v1h-1z M2,2h1v1h-1z M4,2h1v1h-1z M3,3h1v1h-1z M2,4h1v1h-1z M4,4h1v1h-1z M1,5h1v1h-1z M5,5h1v1h-1z M0,6h1v1h-1z M6,6h1v1h-1z">
              <!-- Tag trägt die ganze Pixelgröße des X (2 bei normaler Textgröße, mehr bei größerer): sie wächst mit der Leiste -->
              <Path.LayoutTransform>
                <ScaleTransform ScaleX="{Binding Tag, RelativeSource={RelativeSource TemplatedParent}}" ScaleY="{Binding Tag, RelativeSource={RelativeSource TemplatedParent}}"/>
              </Path.LayoutTransform>
            </Path>
          </Grid>
          <ControlTemplate.Triggers>
            <!-- Derselbe Knopf als Minimieren: ein Strich statt des X (Content="min"). -->
            <Trigger Property="Content" Value="min">
              <Setter TargetName="X" Property="Data" Value="M0,5h7v1h-7z M0,0h0v0h0z M7,6h0v0h0z"/>
            </Trigger>
            <Trigger Property="IsMouseOver" Value="True">
              <Setter TargetName="Bd" Property="Background" Value="#3A2A22"/>
              <Setter TargetName="X" Property="Fill" Value="#FAF7F2"/>
            </Trigger>
            <Trigger Property="IsPressed" Value="True">
              <Setter TargetName="Bd" Property="Background" Value="#6B5B52"/>
              <Setter TargetName="X" Property="Fill" Value="#FAF7F2"/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Eingabefeld -->
  <Style TargetType="TextBox">
    <Setter Property="Background" Value="White"/>
    <Setter Property="Foreground" Value="#3A2A22"/>
    <Setter Property="BorderBrush" Value="#3A2A22"/>
    <Setter Property="BorderThickness" Value="2"/>
    <Setter Property="Padding" Value="6,4"/>
    <Setter Property="FontSize" Value="14"/>
    <Setter Property="CaretBrush" Value="#3A2A22"/>
    <!-- Markierung durchscheinend, Schrift bleibt Tinte (ca. 9:1): SelectionTextBrush wirkt in dieser Vorlage nicht, eine deckende Markierung machte den Text unsichtbar. -->
    <Setter Property="SelectionBrush" Value="#B4583B"/>
    <Setter Property="SelectionTextBrush" Value="#3A2A22"/>
    <Setter Property="SelectionOpacity" Value="0.35"/>
    <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="TextBox">
          <Grid SnapsToDevicePixels="True">
            <!-- Rahmen mit denselben gestuften Ecken wie Knöpfe und Menü -->
            <Grid x:Name="Bd">
              <Rectangle Fill="{TemplateBinding BorderBrush}" Margin="2,0"/>
              <Rectangle Fill="{TemplateBinding BorderBrush}" Margin="0,2"/>
              <Rectangle Fill="{TemplateBinding Background}" Margin="2"/>
              <Rectangle Fill="{TemplateBinding BorderBrush}" Width="2" Height="2" Margin="2" HorizontalAlignment="Left" VerticalAlignment="Top"/>
              <Rectangle Fill="{TemplateBinding BorderBrush}" Width="2" Height="2" Margin="2" HorizontalAlignment="Right" VerticalAlignment="Top"/>
              <Rectangle Fill="{TemplateBinding BorderBrush}" Width="2" Height="2" Margin="2" HorizontalAlignment="Left" VerticalAlignment="Bottom"/>
              <Rectangle Fill="{TemplateBinding BorderBrush}" Width="2" Height="2" Margin="2" HorizontalAlignment="Right" VerticalAlignment="Bottom"/>
              <Border Margin="2" Padding="{TemplateBinding Padding}">
                <ScrollViewer x:Name="PART_ContentHost" VerticalAlignment="Center"/>
              </Border>
            </Grid>
            <ContentControl x:Name="Focus" Template="{StaticResource PixelRing}" Margin="-4" Visibility="Collapsed" IsHitTestVisible="False" Focusable="False"/>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property="IsKeyboardFocusWithin" Value="True"><Setter TargetName="Focus" Property="Visibility" Value="Visible"/></Trigger>
            <Trigger Property="IsEnabled" Value="False"><Setter TargetName="Bd" Property="Opacity" Value="0.5"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Kontrollkästchen mit Pixel-Häkchen -->
  <Style TargetType="CheckBox">
    <Setter Property="Foreground" Value="#3A2A22"/>
    <Setter Property="FontSize" Value="14"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="FocusVisualStyle" Value="{StaticResource PixelFocus}"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="CheckBox">
          <Grid Background="Transparent" SnapsToDevicePixels="True">
            <Grid.ColumnDefinitions>
              <ColumnDefinition Width="Auto"/>
              <ColumnDefinition Width="*"/>
            </Grid.ColumnDefinitions>
            <Grid Width="22" Height="22" VerticalAlignment="Top" Margin="0,0,10,0">
              <Rectangle Fill="#3A2A22" Margin="2,0"/>
              <Rectangle Fill="#3A2A22" Margin="0,2"/>
              <Rectangle x:Name="Box" Fill="White" Margin="2"/>
              <Rectangle Fill="#3A2A22" Width="2" Height="2" Margin="2" HorizontalAlignment="Left" VerticalAlignment="Top"/>
              <Rectangle Fill="#3A2A22" Width="2" Height="2" Margin="2" HorizontalAlignment="Right" VerticalAlignment="Top"/>
              <Rectangle Fill="#3A2A22" Width="2" Height="2" Margin="2" HorizontalAlignment="Left" VerticalAlignment="Bottom"/>
              <Rectangle Fill="#3A2A22" Width="2" Height="2" Margin="2" HorizontalAlignment="Right" VerticalAlignment="Bottom"/>
              <Path x:Name="Check" Visibility="Collapsed" Fill="#B4583B" Stretch="Uniform" Margin="3" RenderOptions.EdgeMode="Aliased"
                    Data="M6,0h1v1h-1z M5,1h2v1h-2z M0,2h1v1h-1z M4,2h2v1h-2z M0,3h2v1h-2z M3,3h2v1h-2z M1,4h3v1h-3z"/>
            </Grid>
            <ContentPresenter Grid.Column="1" VerticalAlignment="Top" Margin="0,1,0,0" RecognizesAccessKey="True"/>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property="IsChecked" Value="True"><Setter TargetName="Check" Property="Visibility" Value="Visible"/></Trigger>
            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Box" Property="Fill" Value="#F1E4D7"/></Trigger>
            <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.5"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Verweis im Fließtext: Akzentfarbe, unterstrichen. Mit der Tastatur markiert wird er invertiert wie ein Menüeintrag (Tinte mit Cremeschrift). -->
  <Style TargetType="Hyperlink">
    <Setter Property="Foreground" Value="#B4583B"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
    <Style.Triggers>
      <Trigger Property="IsMouseOver" Value="True"><Setter Property="Foreground" Value="#3A2A22"/></Trigger>
      <Trigger Property="IsKeyboardFocused" Value="True">
        <Setter Property="Background" Value="#3A2A22"/>
        <Setter Property="Foreground" Value="#FAF7F2"/>
      </Trigger>
    </Style.Triggers>
  </Style>

  <!-- Scrollleiste (erscheint nur, wenn ein Fenster höher wäre als die Arbeitsfläche): schmal, Tintenstrich auf Creme, ohne Pfeilknöpfe -->
  <Style x:Key="PixelScrollPage" TargetType="RepeatButton">
    <Setter Property="Focusable" Value="False"/>
    <Setter Property="IsTabStop" Value="False"/>
    <Setter Property="Template">
      <Setter.Value><ControlTemplate TargetType="RepeatButton"><Border Background="Transparent"/></ControlTemplate></Setter.Value>
    </Setter>
  </Style>
  <Style x:Key="PixelScrollThumb" TargetType="Thumb">
    <Setter Property="Template">
      <Setter.Value><ControlTemplate TargetType="Thumb"><Border Background="#8C7A6E" Margin="3,0"/></ControlTemplate></Setter.Value>
    </Setter>
  </Style>
  <Style TargetType="ScrollBar">
    <Setter Property="Width" Value="14"/>
    <Setter Property="Background" Value="#F1E4D7"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="ScrollBar">
          <Border Background="{TemplateBinding Background}" BorderBrush="#3A2A22" BorderThickness="2,0,0,0">
            <Track x:Name="PART_Track" IsDirectionReversed="True">
              <Track.DecreaseRepeatButton><RepeatButton Style="{StaticResource PixelScrollPage}" Command="ScrollBar.PageUpCommand"/></Track.DecreaseRepeatButton>
              <Track.IncreaseRepeatButton><RepeatButton Style="{StaticResource PixelScrollPage}" Command="ScrollBar.PageDownCommand"/></Track.IncreaseRepeatButton>
              <Track.Thumb><Thumb Style="{StaticResource PixelScrollThumb}"/></Track.Thumb>
            </Track>
          </Border>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Farbfeld: Radiogruppe (Pfeiltasten wechseln), Auswahl = Ring + Häkchen, nicht nur ein Farbrand -->
  <Style x:Key="Swatch" TargetType="RadioButton">
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="FocusVisualStyle" Value="{StaticResource PixelFocus}"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="RadioButton">
          <Grid Width="40" Height="40" Background="Transparent" SnapsToDevicePixels="True">
            <Border x:Name="Ring" BorderBrush="#3A2A22" BorderThickness="2" Visibility="Collapsed"/>
            <Border x:Name="Sw" Margin="5" Background="{TemplateBinding Background}" BorderBrush="#3A2A22" BorderThickness="2">
              <Border x:Name="Hover" Background="White" Opacity="0"/>
            </Border>
            <Path x:Name="Check" Visibility="Collapsed" Fill="#3A2A22" Stretch="Uniform" Margin="11,13" RenderOptions.EdgeMode="Aliased"
                  Data="M6,0h1v1h-1z M5,1h2v1h-2z M0,2h1v1h-1z M4,2h2v1h-2z M0,3h2v1h-2z M3,3h2v1h-2z M1,4h3v1h-3z"/>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property="IsChecked" Value="True">
              <Setter TargetName="Ring" Property="Visibility" Value="Visible"/>
              <Setter TargetName="Check" Property="Visibility" Value="Visible"/>
            </Trigger>
            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Hover" Property="Opacity" Value="0.28"/></Trigger>
            <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.45"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Auswahl mit Bild (Zubehör): Rahmen um die gewählte, das Häkchen in der Ecke neben dem Bild statt darüber. -->
  <Style x:Key="PictureChoice" TargetType="RadioButton">
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="FocusVisualStyle" Value="{StaticResource PixelFocus}"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="RadioButton">
          <Grid Background="Transparent" SnapsToDevicePixels="True">
            <Rectangle x:Name="Overlay" Fill="#3A2A22" Opacity="0"/>
            <Border x:Name="Ring" BorderBrush="#3A2A22" BorderThickness="2" Visibility="Collapsed"/>
            <ContentPresenter Margin="6,6,6,14" HorizontalAlignment="Center" VerticalAlignment="Center"/>
            <Path x:Name="Check" Visibility="Collapsed" Width="14" Height="10" Stretch="Uniform" HorizontalAlignment="Right" VerticalAlignment="Bottom"
                  Margin="0,0,4,4" Fill="#3A2A22" RenderOptions.EdgeMode="Aliased"
                  Data="M6,0h1v1h-1z M5,1h2v1h-2z M0,2h1v1h-1z M4,2h2v1h-2z M0,3h2v1h-2z M3,3h2v1h-2z M1,4h3v1h-3z"/>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property="IsChecked" Value="True">
              <Setter TargetName="Ring" Property="Visibility" Value="Visible"/>
              <Setter TargetName="Check" Property="Visibility" Value="Visible"/>
            </Trigger>
            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Overlay" Property="Opacity" Value="0.08"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Aufklappbereich mit Pixel-Dreieck -->
  <Style TargetType="Expander">
    <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="Expander">
          <StackPanel>
            <ToggleButton x:Name="Head" Cursor="Hand" Background="Transparent" FocusVisualStyle="{StaticResource PixelFocus}"
                          IsChecked="{Binding IsExpanded, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}"
                          AutomationProperties.Name="{Binding Header, RelativeSource={RelativeSource TemplatedParent}}">
              <ToggleButton.Template>
                <ControlTemplate TargetType="ToggleButton">
                  <Grid Background="Transparent" SnapsToDevicePixels="True">
                    <StackPanel Orientation="Horizontal" Margin="0,4">
                      <Grid Width="16" Height="16" VerticalAlignment="Center">
                        <Path x:Name="Right" Fill="#6B5B52" Stretch="None" RenderOptions.EdgeMode="Aliased" HorizontalAlignment="Left" VerticalAlignment="Center"
                              Data="M0,0h1v1h-1z M0,1h2v1h-2z M0,2h3v1h-3z M0,3h4v1h-4z M0,4h3v1h-3z M0,5h2v1h-2z M0,6h1v1h-1z">
                          <Path.LayoutTransform><ScaleTransform ScaleX="2" ScaleY="2"/></Path.LayoutTransform>
                        </Path>
                        <Path x:Name="Down" Visibility="Collapsed" Fill="#6B5B52" Stretch="None" RenderOptions.EdgeMode="Aliased" HorizontalAlignment="Left" VerticalAlignment="Center"
                              Data="M0,0h7v1h-7z M1,1h5v1h-5z M2,2h3v1h-3z M3,3h1v1h-1z">
                          <Path.LayoutTransform><ScaleTransform ScaleX="2" ScaleY="2"/></Path.LayoutTransform>
                        </Path>
                      </Grid>
                      <TextBlock Text="{Binding Header, RelativeSource={RelativeSource AncestorType=Expander}}" Foreground="#6B5B52"
                                 FontSize="14" FontWeight="SemiBold" VerticalAlignment="Center" Margin="8,0,0,0"/>
                    </StackPanel>
                  </Grid>
                  <ControlTemplate.Triggers>
                    <Trigger Property="IsChecked" Value="True">
                      <Setter TargetName="Right" Property="Visibility" Value="Collapsed"/>
                      <Setter TargetName="Down" Property="Visibility" Value="Visible"/>
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </ToggleButton.Template>
            </ToggleButton>
            <ContentPresenter x:Name="Body" Visibility="Collapsed" Margin="24,2,0,0"/>
          </StackPanel>
          <ControlTemplate.Triggers>
            <Trigger Property="IsExpanded" Value="True"><Setter TargetName="Body" Property="Visibility" Value="Visible"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Menü-Tafel wie ein Spielmenü: 2 px Tintenrand, Ecken um ein Raster-Pixel gestuft (außen ausgespart, innen gefüllt),
       darunter ein harter Schatten ohne Unschärfe, 4 px versetzt, wie ihn ein Sprite wirft. Braucht ein Popup mit AllowsTransparency. -->
  <ControlTemplate x:Key="PixelPanel" TargetType="ContentControl">
    <Grid SnapsToDevicePixels="True">
      <Grid Margin="4,4,0,0" Opacity="0.3">
        <Rectangle Fill="#3A2A22" Margin="2,0"/>
        <Rectangle Fill="#3A2A22" Margin="0,2"/>
      </Grid>
      <Grid Margin="0,0,4,4">
        <Rectangle Fill="#3A2A22" Margin="2,0"/>
        <Rectangle Fill="#3A2A22" Margin="0,2"/>
        <Rectangle Fill="#FAF7F2" Margin="2"/>
        <Rectangle Fill="#3A2A22" Width="2" Height="2" Margin="2" HorizontalAlignment="Left" VerticalAlignment="Top"/>
        <Rectangle Fill="#3A2A22" Width="2" Height="2" Margin="2" HorizontalAlignment="Right" VerticalAlignment="Top"/>
        <Rectangle Fill="#3A2A22" Width="2" Height="2" Margin="2" HorizontalAlignment="Left" VerticalAlignment="Bottom"/>
        <Rectangle Fill="#3A2A22" Width="2" Height="2" Margin="2" HorizontalAlignment="Right" VerticalAlignment="Bottom"/>
        <ContentPresenter Margin="6"/>
      </Grid>
    </Grid>
  </ControlTemplate>

  <!-- Menü: Pixel-Tafel auf Creme. Markiert (Maus oder Tastatur) wird ein Terrakotta-Balken mit weißer Schrift (4,8:1). -->
  <Style TargetType="ContextMenu">
    <Setter Property="MinWidth" Value="200"/>
    <Setter Property="FontSize" Value="14"/>
    <Setter Property="Foreground" Value="#3A2A22"/>
    <Setter Property="HasDropShadow" Value="False"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="ContextMenu">
          <ContentControl Template="{StaticResource PixelPanel}" Focusable="False">
            <ItemsPresenter KeyboardNavigation.DirectionalNavigation="Cycle" Grid.IsSharedSizeScope="True"/>
          </ContentControl>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Trennlinie aus 2-px-Punkten statt eines durchgezogenen Strichs -->
  <Style x:Key="{x:Static MenuItem.SeparatorStyleKey}" TargetType="Separator">
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="Separator">
          <Rectangle Height="2" Margin="6,6" SnapsToDevicePixels="True" RenderOptions.EdgeMode="Aliased">
            <Rectangle.Fill>
              <DrawingBrush TileMode="Tile" Viewport="0,0,4,2" ViewportUnits="Absolute" Viewbox="0,0,4,2" ViewboxUnits="Absolute">
                <DrawingBrush.Drawing><GeometryDrawing Brush="#6B5B52" Geometry="M0,0h2v2h-2z"/></DrawingBrush.Drawing>
              </DrawingBrush>
            </Rectangle.Fill>
          </Rectangle>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType="MenuItem">
    <Setter Property="Foreground" Value="#3A2A22"/>
    <Setter Property="FontSize" Value="14"/>
    <Setter Property="Cursor" Value="Arrow"/>
    <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="MenuItem">
          <Grid x:Name="Root" SnapsToDevicePixels="True">
            <Border x:Name="Bd" Background="Transparent" Padding="4,7,14,7">
              <Grid>
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width="28"/>
                  <ColumnDefinition Width="*"/>
                  <ColumnDefinition Width="Auto"/>
                </Grid.ColumnDefinitions>
                <Path x:Name="Check" Visibility="Collapsed" Width="14" Height="10" Stretch="Uniform" HorizontalAlignment="Left" Margin="6,0,0,0"
                      VerticalAlignment="Center" RenderOptions.EdgeMode="Aliased" Fill="{TemplateBinding Foreground}"
                      Data="M6,0h1v1h-1z M5,1h2v1h-2z M0,2h1v1h-1z M4,2h2v1h-2z M0,3h2v1h-2z M3,3h2v1h-2z M1,4h3v1h-3z"/>
                <Path x:Name="Dot" Visibility="Collapsed" Width="8" Height="8" Stretch="Uniform" HorizontalAlignment="Left" Margin="9,0,0,0"
                      VerticalAlignment="Center" RenderOptions.EdgeMode="Aliased" Fill="{TemplateBinding Foreground}"
                      Data="M2,0h4v1h-4z M1,1h6v1h-6z M0,2h8v4h-8z M1,6h6v1h-6z M2,7h4v1h-4z"/>
                <ContentPresenter Grid.Column="1" ContentSource="Header" RecognizesAccessKey="True" VerticalAlignment="Center"/>
                <Path x:Name="Arrow" Grid.Column="2" Visibility="Collapsed" Width="8" Height="14" Stretch="Uniform" Margin="24,0,0,0"
                      VerticalAlignment="Center" RenderOptions.EdgeMode="Aliased" Fill="{TemplateBinding Foreground}"
                      Data="M0,0h1v1h-1z M0,1h2v1h-2z M0,2h3v1h-3z M0,3h4v1h-4z M0,4h3v1h-3z M0,5h2v1h-2z M0,6h1v1h-1z"/>
              </Grid>
            </Border>
            <!-- Untermenü legt seinen linken Rand auf den rechten des Hauptmenüs, die erste Zeile auf die geöffnete -->
            <Popup x:Name="PART_Popup" Placement="Right" HorizontalOffset="4" VerticalOffset="-8" Focusable="False" AllowsTransparency="True"
                   PopupAnimation="None" IsOpen="{Binding IsSubmenuOpen, RelativeSource={RelativeSource TemplatedParent}}">
              <ContentControl Template="{StaticResource PixelPanel}" Focusable="False">
                <ItemsPresenter KeyboardNavigation.DirectionalNavigation="Cycle" Grid.IsSharedSizeScope="True"/>
              </ContentControl>
            </Popup>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property="Role" Value="SubmenuHeader"><Setter TargetName="Arrow" Property="Visibility" Value="Visible"/></Trigger>
            <Trigger Property="IsChecked" Value="True"><Setter TargetName="Check" Property="Visibility" Value="Visible"/></Trigger>
            <!-- Einfachauswahl (Größe): ein Punkt statt des Häkchens -->
            <MultiTrigger>
              <MultiTrigger.Conditions>
                <Condition Property="IsChecked" Value="True"/>
                <Condition Property="Tag" Value="radio"/>
              </MultiTrigger.Conditions>
              <Setter TargetName="Check" Property="Visibility" Value="Collapsed"/>
              <Setter TargetName="Dot" Property="Visibility" Value="Visible"/>
            </MultiTrigger>
            <Trigger Property="IsHighlighted" Value="True">
              <Setter TargetName="Bd" Property="Background" Value="#B4583B"/>
              <Setter Property="Foreground" Value="White"/>
            </Trigger>
            <!-- Ausgegraut wie im Tray-Menü: eigene Farbe (4,8:1) statt halber Deckkraft, der Grund in der Beschriftung bleibt lesbar -->
            <Trigger Property="IsEnabled" Value="False"><Setter Property="Foreground" Value="#7A6B62"/></Trigger>
            <!-- Abschnittsbeschriftung: gesperrt, aber voll lesbar (6,1:1), nicht auf halbe Deckkraft gedimmt -->
            <Trigger Property="Tag" Value="heading">
              <Setter Property="Foreground" Value="#6B5B52"/>
              <Setter Property="FontWeight" Value="SemiBold"/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
</ResourceDictionary>
""";
}
