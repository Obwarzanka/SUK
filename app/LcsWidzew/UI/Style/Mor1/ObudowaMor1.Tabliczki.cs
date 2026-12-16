// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LcsWidzew.UI;

/// <summary>
/// Tabliczki MOR (polecenie właściciela 2026-12-16): żółte pole z napisem, które dyżurny kładzie na obrazie z `Menu` → „Tabliczka…”,
/// np. „Trakcja elektryczna zabroniona”, „Telefoniczne zapowiadanie”, „WK 101”. Tabliczkę przeciąga się myszą; kliknięcie zwija ją
/// do małego pola z wykrzyknikiem, kolejne rozwija. Prawy przycisk – zmiana napisu albo zdjęcie. Położenie jest w jednostkach
/// rysunku, więc tabliczka trzyma się toru przy przesuwaniu i powiększaniu widoku. Tylko oznaczenie dla dyżurnego – bez skutku w zależnościach.
/// Zapis (osobno dla każdego pliku układu) – MainWindow.Obudowa.cs, %LocalAppData%\SUK\LcsWidzew\tabliczki.
/// </summary>
public sealed partial class ObudowaMor1
{
    static readonly Brush TabliczkaTlo = B(255, 255, 0), TabliczkaTekst = B(0, 0, 0);
    /// <summary>Napisy podpowiadane w oknie nowej tabliczki (z zrzutów właściciela).</summary>
    public static readonly string[] NapisyTabliczek = { "Trakcja elektryczna zabroniona", "Telefoniczne zapowiadanie" };

    sealed class Tabliczka
    {
        public string Napis = "";
        public Point Rys;
        public bool Zwinieta;
        public Border Pole;
    }

    readonly List<Tabliczka> tabliczki = new();
    Func<Point, Point?> naEkran;
    Func<Point, Point> naRysunek;

    /// <summary>Przeliczanie rysunek ↔ ekran obrazu (PanelView.NaEkran / NaRysunek).</summary>
    public void TabliczkiWidok(Func<Point, Point?> ekran, Func<Point, Point> rysunek) { naEkran = ekran; naRysunek = rysunek; }

    public int LiczbaTabliczek => tabliczki.Count;
    /// <summary>Tabliczka dodana, przesunięta, zwinięta, rozwinięta, zmieniona albo zdjęta – do zapisu.</summary>
    public event Action TabliczkiZmienione;

    /// <summary>Tabliczki do zapisu: napis, punkt rysunku, zwinięta.</summary>
    public List<(string Napis, double X, double Y, bool Zwinieta)> StanTabliczek() => tabliczki.Select(t => (t.Napis, t.Rys.X, t.Rys.Y, t.Zwinieta)).ToList();

    /// <summary>Zastępuje tabliczki zapisanymi (bez zdarzenia zmiany).</summary>
    public void WczytajTabliczki(IEnumerable<(string Napis, double X, double Y, bool Zwinieta)> stan)
    {
        foreach (var t in tabliczki) Warstwa.Children.Remove(t.Pole);
        tabliczki.Clear();
        foreach (var s in stan) if (!string.IsNullOrWhiteSpace(s.Napis)) Utworz(s.Napis, new Point(s.X, s.Y), s.Zwinieta);
        PolozTabliczki();
    }

    /// <summary>Nowa tabliczka ze środkiem w punkcie ekranu <paramref name="ekran"/>.</summary>
    public void DodajTabliczke(string napis, Point ekran, bool zwinieta = false)
    {
        if (naRysunek == null || string.IsNullOrWhiteSpace(napis)) return;
        Utworz(napis, naRysunek(ekran), zwinieta);
        PolozTabliczki(); TabliczkiZmienione?.Invoke();
    }

    void Utworz(string napis, Point rys, bool zwinieta)
    {
        var t = new Tabliczka { Napis = napis.Trim(), Rys = rys, Zwinieta = zwinieta };
        t.Pole = new Border { Background = TabliczkaTlo, BorderBrush = TabliczkaTekst, BorderThickness = new Thickness(1), Cursor = Cursors.Hand };
        Wyglad(t); Zdarzenia(t);
        tabliczki.Add(t);
        Warstwa.Children.Insert(0, t.Pole);   // pod menu obiektu i oknem potwierdzenia
    }

    void Wyglad(Tabliczka t)
    {
        if (t.Zwinieta)
        {
            t.Pole.Padding = new Thickness(0); t.Pole.Width = 11; t.Pole.Height = 15;
            t.Pole.Child = new TextBlock { Text = "!", Foreground = TabliczkaTekst, FontFamily = Kroj, FontWeight = FontWeights.Bold, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            t.Pole.ToolTip = t.Napis;
        }
        else
        {
            t.Pole.Padding = new Thickness(8, 3, 8, 4); t.Pole.Width = t.Pole.Height = double.NaN;
            t.Pole.Child = new TextBlock { Text = t.Napis, Foreground = TabliczkaTekst, FontFamily = Kroj, FontSize = 12, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 150 };
            t.Pole.ToolTip = "Przeciągnij, aby przesunąć; kliknij, aby zwinąć; prawy przycisk – zmiana napisu, zdjęcie";
        }
    }

    void Zdarzenia(Tabliczka t)
    {
        Point? start = null; Point srodekStart = default; bool ciagnie = false;
        t.Pole.MouseLeftButtonDown += (s, e) =>
        {
            start = e.GetPosition(Warstwa); srodekStart = naEkran?.Invoke(t.Rys) ?? start.Value; ciagnie = false;
            t.Pole.CaptureMouse(); e.Handled = true;
        };
        t.Pole.MouseMove += (s, e) =>
        {
            if (start is not Point p0 || naRysunek == null) return;
            var d = e.GetPosition(Warstwa) - p0;
            if (!ciagnie && Math.Abs(d.X) + Math.Abs(d.Y) < 4) return;
            ciagnie = true; t.Rys = naRysunek(srodekStart + d); PolozTabliczki();
        };
        t.Pole.MouseLeftButtonUp += (s, e) =>
        {
            if (start == null) return;
            start = null; t.Pole.ReleaseMouseCapture(); e.Handled = true;
            if (!ciagnie) { t.Zwinieta = !t.Zwinieta; Wyglad(t); PolozTabliczki(); }
            TabliczkiZmienione?.Invoke();
        };
        t.Pole.MouseRightButtonDown += (s, e) => e.Handled = true;
        t.Pole.MouseRightButtonUp += (s, e) =>
        {
            e.Handled = true;
            var m = new ContextMenu { Style = (Style)Zasoby["Mor1.Menu"] };
            m.Resources[typeof(MenuItem)] = Zasoby["Mor1.PozycjaMenu"];
            var zmien = new MenuItem { Header = "Zmień napis…" };
            zmien.Click += (_, _) =>
            {
                var n = ZapytajNapis(Window.GetWindow(Warstwa), t.Napis);
                if (!string.IsNullOrWhiteSpace(n)) { t.Napis = n.Trim(); Wyglad(t); PolozTabliczki(); TabliczkiZmienione?.Invoke(); }
            };
            var zdejmij = new MenuItem { Header = "Zdejmij tabliczkę" };
            zdejmij.Click += (_, _) => { tabliczki.Remove(t); Warstwa.Children.Remove(t.Pole); TabliczkiZmienione?.Invoke(); };
            m.Items.Add(zmien); m.Items.Add(zdejmij);
            m.PlacementTarget = t.Pole; m.IsOpen = true;
        };
    }

    /// <summary>Ustawia tabliczki nad obrazem (po każdym przerysowaniu); tabliczki spoza bieżącego obrazu są schowane.</summary>
    public void PolozTabliczki()
    {
        if (naEkran == null) return;
        foreach (var t in tabliczki)
        {
            if (naEkran(t.Rys) is not Point p) { t.Pole.Visibility = Visibility.Collapsed; continue; }
            t.Pole.Visibility = Visibility.Visible;
            t.Pole.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var w = t.Pole.DesiredSize;
            double x = Math.Round(p.X - w.Width / 2), y = Math.Round(p.Y - w.Height / 2);
            if (Canvas.GetLeft(t.Pole) != x) Canvas.SetLeft(t.Pole, x);
            if (Canvas.GetTop(t.Pole) != y) Canvas.SetTop(t.Pole, y);
        }
    }

    /// <summary>Okno napisu tabliczki (jasne, jak menu MOR); null – rezygnacja.</summary>
    public static string ZapytajNapis(Window wlasciciel, string poczatek = "")
    {
        var pole = new ComboBox { IsEditable = true, Text = poczatek, MinWidth = 260, Margin = new Thickness(0, 4, 0, 8), FontFamily = Kroj, FontSize = 12 };
        foreach (var n in NapisyTabliczek) pole.Items.Add(n);
        var ok = new Button { Content = "Połóż", IsDefault = true, MinWidth = 70, Margin = new Thickness(0, 0, 6, 0) };
        var anuluj = new Button { Content = "Anuluj", IsCancel = true, MinWidth = 70 };
        var dol = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        dol.Children.Add(ok); dol.Children.Add(anuluj);
        var sp = new StackPanel { Margin = new Thickness(10) };
        sp.Children.Add(new TextBlock { Text = "Napis na tabliczce:", FontFamily = Kroj, FontSize = 12 });
        sp.Children.Add(pole); sp.Children.Add(dol);
        var o = new Window
        {
            Title = "Tabliczka", Content = sp, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = wlasciciel != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            Owner = wlasciciel, ShowInTaskbar = false, Background = B(0xf0, 0xf0, 0xf0)
        };
        ok.Click += (s, e) => o.DialogResult = true;
        o.Loaded += (s, e) => pole.Focus();
        return o.ShowDialog() == true ? pole.Text : null;
    }
}
