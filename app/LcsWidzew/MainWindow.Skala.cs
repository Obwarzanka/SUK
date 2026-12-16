// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace LcsWidzew;

/// <summary>
/// Skala interfejsu pulpitu – na ekranach 2K/4K przy skalowaniu Windows 100% wszystko było za drobne.
/// Ctrl + / Ctrl − / Ctrl 0 – cały interfejs (przyciski, listy zdarzeń, plan);
/// Ctrl+Shift + / Ctrl+Shift − – tylko opisy na planie. Zapamiętywane w %LOCALAPPDATA%\SUK\pulpit_skala.txt.
/// Wielkość obrazu (przycisk „Obraz” na pasku górnym, prośba właściciela 2026-12-09): dopasowany do okna albo stały stopień
/// 50–175 % wielkości z projektu – 100 % to 1 j. obrazu na 1 piksel monitora, niezależnie od skalowania Windows i skali interfejsu.
/// </summary>
public partial class MainWindow
{
    double skalaUi = 1, skalaTekstu = 1.15;
    /// <summary>Stopnie obrazu od wielkości z projektu (1 – 100 %).</summary>
    static readonly double[] StopnieObrazu = { 0.5, 0.75, 1, 1.25, 1.5, 1.75 };
    /// <summary>Wybrany stopień obrazu; null – dopasowany do okna (jak dotąd).</summary>
    double? skalaObrazu;
    static string PlikSkali => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SUK", "pulpit_skala.txt");

    /// <summary>Domyślna skala wg wysokości ekranu w jednostkach WPF (już po skalowaniu Windows).</summary>
    static double SkalaAuto()
    {
        double h = SystemParameters.PrimaryScreenHeight;
        return h >= 2000 ? 1.75 : h >= 1600 ? 1.5 : h >= 1350 ? 1.25 : 1.0;
    }

    void Skala_Init(object s, EventArgs e)
    {
        skalaUi = SkalaAuto();
        try
        {
            if (File.Exists(PlikSkali))
                foreach (var cz in File.ReadAllText(PlikSkali).Split(';', '\n'))
                {
                    var kv = cz.Split('='); if (kv.Length != 2) continue;
                    if (!double.TryParse(kv[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) continue;
                    if (kv[0].Trim() == "ui") skalaUi = Math.Clamp(v, 0.75, 3);
                    if (kv[0].Trim() == "tekst") skalaTekstu = Math.Clamp(v, 0.6, 2.5);
                    // tryb zrzutu i testy zawsze z dopasowanym obrazem – zrzuty nie zależą od ustawień dyżurnego
                    if (kv[0].Trim() == "obraz" && ShotPath == null) skalaObrazu = StopnieObrazu.Cast<double?>().FirstOrDefault(x => Math.Abs(x.Value - v) < 0.01);
                }
        }
        catch { }
        Panel.StalaSkala = skalaObrazu;
        Panel.SkalaZmieniona += NapisSkaliObrazu;
        UstawSkale(false);
    }

    void UstawSkale(bool zapisz)
    {
        Korzen.LayoutTransform = Math.Abs(skalaUi - 1) < 0.01 ? Transform.Identity : new ScaleTransform(skalaUi, skalaUi);
        Panel.TekstK = skalaTekstu;
        Panel.InvalidateVisual();
        if (!zapisz) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PlikSkali)!);
            Zapisz();
        }
        catch { }
        Hint.Text = $"Skala interfejsu {skalaUi * 100:0}% (Ctrl +/−/0), opisy planu {skalaTekstu * 100:0}% (Ctrl+Shift +/−)";
        Dispatcher.BeginInvoke(() => Panel.OdswiezWidok(), DispatcherPriority.Loaded);   // obraz dopasowany albo w tym samym stopniu po nowej skali
    }

    void Zapisz()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PlikSkali)!);
        File.WriteAllText(PlikSkali, string.Format(CultureInfo.InvariantCulture, "ui={0:0.##};tekst={1:0.##};obraz={2:0.##}", skalaUi, skalaTekstu, skalaObrazu ?? 0));
    }

    /// <summary>Przycisk „Obraz”: lista – dopasowany do okna i stopnie 50–175 %; zaznaczony wybrany.</summary>
    void SkalaObrazu_Click(object s, RoutedEventArgs e)
    {
        MenuSkalaObrazu.Items.Clear();
        MenuItem Poz(string tekst, double? k, string opis)
        {
            var mi = new MenuItem { Header = tekst, IsCheckable = true, IsChecked = skalaObrazu == k, ToolTip = opis };
            mi.Click += (a, b) => WybierzSkaleObrazu(k);
            return mi;
        }
        MenuSkalaObrazu.Items.Add(Poz("Dopasowany do okna", null, "Cała strona w oknie – wielkość zależy od okna i ekranu"));
        MenuSkalaObrazu.Items.Add(new Separator());
        foreach (var k in StopnieObrazu)
            MenuSkalaObrazu.Items.Add(Poz($"{k * 100:0} %", k, k == 1 ? "Wielkość z projektu: 1 jednostka obrazu = 1 piksel monitora" : $"{k * 100:0} % wielkości z projektu"));
        MenuSkalaObrazu.PlacementTarget = mor?.Menu ?? BtnSkalaObrazu;
        MenuSkalaObrazu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        MenuSkalaObrazu.IsOpen = true;
    }

    void WybierzSkaleObrazu(double? k)
    {
        skalaObrazu = k;
        Panel.UstawStalaSkale(k);
        try { Zapisz(); } catch { }
        Hint.Text = k is double kk
            ? $"Obraz {kk * 100:0} % wielkości z projektu" + (Panel.Overview ? " – na obrazach szczegółowych (poglądowy zawsze cały)" : "") + "; przeciąganie LPM – przesuwanie, kółko – doraźnie, zmiana strony wraca do stopnia"
            : "Obraz dopasowany do okna";
    }

    /// <summary>Napis na przycisku: wybrany stopień albo „dopasowany”, a gdy kółko myszy zmieniło widok – bieżący procent.</summary>
    void NapisSkaliObrazu()
    {
        double p = Panel.ProcentEkranu;
        BtnSkalaObrazu.Content = skalaObrazu is double k && !Panel.Overview && Math.Abs(p - k * 100) < 0.5 ? $"Obraz: {k * 100:0} % ▾"
            : skalaObrazu == null && !Panel.Overview ? $"Obraz: dopasowany ({p:0} %) ▾"
            : $"Obraz: {p:0} % ▾";
    }

    void Skala_PreviewKeyDown(object s, KeyEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
        bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        int kier = e.Key is Key.OemPlus or Key.Add ? 1 : e.Key is Key.OemMinus or Key.Subtract ? -1 : e.Key is Key.D0 or Key.NumPad0 ? 0 : 99;
        if (kier == 99) return;
        if (shift)
        {
            if (kier == 0) skalaTekstu = 1.15;
            else skalaTekstu = Math.Round(Math.Clamp(skalaTekstu + kier * 0.1, 0.6, 2.5), 2);
        }
        else
        {
            if (kier == 0) skalaUi = SkalaAuto();
            else skalaUi = Math.Round(Math.Clamp(skalaUi + kier * 0.125, 0.75, 3), 3);
        }
        UstawSkale(true);
        e.Handled = true;
    }
}
