// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Lcs.Powtarzacz;

namespace Lcs.Manipulator;

/// <summary>Okno ze skrzynkami manipulatorów (jedna na przejazd) i dziennikiem obsługi.</summary>
public sealed class MainWindow : Window
{
    static Brush Pedzel(string hex) { var b = (Brush)new BrushConverter().ConvertFromString(hex); b.Freeze(); return b; }
    static readonly Brush Tlo = Pedzel("#20262D"), Panel = Pedzel("#171C22"), Karta = Pedzel("#2B333C"), Tekst = Pedzel("#E2E6EA"), Szary = Pedzel("#A3ADB8"), Ramka = Pedzel("#4A5663");

    sealed class Pole { public Skrzynka S; public SkrzynkaView V; public RogatkaView R; public TextBlock Stan; }

    readonly UstawieniaMr _ust;
    readonly bool _zapis;
    readonly Odbiornik _odb;
    readonly Polecenia _pol;
    readonly WrapPanel _panel = new() { Margin = new Thickness(6) };
    readonly List<Pole> _pola = new();
    readonly ObservableCollection<string> _dziennik = new();
    readonly ListBox _lista = new();
    readonly TextBlock _status = new();
    readonly Stopwatch _zegar = Stopwatch.StartNew();
    double _ostatnio;
    List<Przejazd> _gra = new();

    public IReadOnlyList<Skrzynka> Skrzynki => _pola.Select(p => p.S).ToList();
    public IReadOnlyList<SkrzynkaView> Widoki => _pola.Select(p => p.V).ToList();

    public MainWindow(UstawieniaMr ust, bool zapis, int port, int portPolecen)
    {
        _ust = ust; _zapis = zapis;
        _odb = new Odbiornik(port); _pol = new Polecenia(portPolecen);
        Title = "Manipulator rogatek – przejazdy obsługiwane (kat. A)";
        Width = 1120; Height = 800; MinWidth = 400; MinHeight = 420; Background = Tlo; Foreground = Tekst;

        var gora = new DockPanel { Background = Panel };
        var bDodaj = Przycisk("Dodaj przejazd…", () => Edytuj(null)); bDodaj.Margin = new Thickness(10);
        DockPanel.SetDock(bDodaj, Dock.Left); gora.Children.Add(bDodaj);
        _status.Foreground = Szary; _status.VerticalAlignment = VerticalAlignment.Center; _status.TextWrapping = TextWrapping.Wrap; _status.Margin = new Thickness(6, 4, 10, 4);
        gora.Children.Add(_status);

        _lista.ItemsSource = _dziennik; _lista.Height = 130; _lista.Background = Panel; _lista.Foreground = Tekst; _lista.BorderThickness = new Thickness(0);
        _lista.FontFamily = new FontFamily("Consolas"); _lista.FontSize = 12;
        var root = new DockPanel { Background = Tlo };
        DockPanel.SetDock(gora, Dock.Top); DockPanel.SetDock(_lista, Dock.Bottom);
        root.Children.Add(gora); root.Children.Add(_lista);
        root.Children.Add(new ScrollViewer { Content = _panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = root;
        foreach (var k in _ust.Skrzynki) _pola.Add(Nowe(k));
        Uloz();
        if (_odb.Blad != null) Wpis("", _odb.Blad, true);

        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        t.Tick += (_, _) => Odswiez();
        t.Start();
        Closed += (_, _) => { t.Stop(); _odb.Dispose(); _pol.Dispose(); Zapisz(); };
    }

    static Button Przycisk(string t, Action a)
    {
        var b = new Button { Content = t, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0), Background = Karta, Foreground = Tekst, BorderBrush = Ramka };
        b.Click += (_, _) => a(); return b;
    }
    void Zapisz() { if (_zapis) _ust.Zapisz(); }

    Pole Nowe(Konfiguracja k)
    {
        var s = new Skrzynka(k) { Wyslij = _pol.Wyslij };
        s.Wpis = (t, w) => Wpis(s.Opis, t, w);
        var v = new SkrzynkaView(s); v.Zmieniono += Zapisz;
        return new Pole { S = s, V = v, R = new RogatkaView(s), Stan = new TextBlock { Foreground = Tekst, FontSize = 14, TextWrapping = TextWrapping.Wrap, MinHeight = 22, Margin = new Thickness(0, 4, 0, 8) } };
    }

    void Uloz()
    {
        foreach (var b in _panel.Children.OfType<Border>()) (b.Child as StackPanel)?.Children.Clear();
        _panel.Children.Clear();
        foreach (var p in _pola)
        {
            var st = new StackPanel { Width = SkrzynkaView.Szer };
            st.Children.Add(new TextBlock { Text = p.S.Opis, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Tekst, TextTrimming = TextTrimming.CharacterEllipsis });
            st.Children.Add(new TextBlock { Text = p.S.K.ZGry ? "SimRail: " + p.S.K.Gra : "symulacja", Foreground = Szary, FontSize = 12, Margin = new Thickness(0, 0, 0, 8) });
            st.Children.Add(p.V); st.Children.Add(p.R); st.Children.Add(p.Stan);
            var rzad = new StackPanel { Orientation = Orientation.Horizontal };
            rzad.Children.Add(Przycisk("Ustaw…", () => Edytuj(p)));
            rzad.Children.Add(Przycisk("Załóż plomby", () => { p.S.ZalozPlomby(); Zapisz(); }));
            if (!p.S.K.ZGry) { Button u = null; u = Przycisk("Usterki ▾", () => MenuUsterek(p, u)); rzad.Children.Add(u); }
            st.Children.Add(rzad);
            _panel.Children.Add(new Border { Child = st, Background = Karta, BorderBrush = Ramka, BorderThickness = new Thickness(1), Padding = new Thickness(12), Margin = new Thickness(6) });
        }
        if (_pola.Count == 0) _panel.Children.Add(new TextBlock { Text = "Brak manipulatorów – „Dodaj przejazd…”.", Foreground = Szary, Margin = new Thickness(12) });
    }

    void MenuUsterek(Pole p, Button b)
    {
        var m = new ContextMenu { PlacementTarget = b };
        void Poz(string t, bool jest, Action<bool> ustaw)
        {
            var i = new MenuItem { Header = t, IsCheckable = true, IsChecked = jest };
            i.Click += (_, _) => { ustaw(i.IsChecked); p.S.Wpis($"instruktor: {t} – {(i.IsChecked ? "jest" : "usunięte")}", true); };
            m.Items.Add(i);
        }
        Poz("zanik sieci 230 V", p.S.BrakSieci, x => p.S.BrakSieci = x);
        Poz("usterka sterowania (Z i O nie działają)", p.S.UsterkaSterowania, x => p.S.UsterkaSterowania = x);
        if (p.S.K.Kontrola) Poz("usterka obwodu awaryjnego Az", p.S.UsterkaAz, x => p.S.UsterkaAz = x);
        for (int i = 0; i < p.S.K.Sygnalizatory; i++)
        {
            int nr = i;
            Poz($"przepalona żarówka sygnalizatora S{nr + 1}", p.S.Przepalone.Contains(nr), x => { if (x) p.S.Przepalone.Add(nr); else p.S.Przepalone.Remove(nr); });
        }
        m.IsOpen = true;
    }

    void Edytuj(Pole p)
    {
        var d = new UstawOkno(p?.S.K, _gra) { Owner = this };
        if (d.ShowDialog() != true) return;
        int i = p == null ? _pola.Count : _pola.IndexOf(p);
        if (p != null) { _pola.RemoveAt(i); _ust.Skrzynki.Remove(p.S.K); }
        if (!d.Usun) { _pola.Insert(i, Nowe(d.Wynik)); _ust.Skrzynki.Insert(i, d.Wynik); }
        Uloz(); Zapisz();
    }

    void Odswiez()
    {
        double teraz = _zegar.Elapsed.TotalSeconds, dt = Math.Min(teraz - _ostatnio, 1);
        _ostatnio = teraz;
        bool miga = teraz % 1 < 0.5;      // 60 / min (karta UP-1)
        _gra = _odb.Migawka();
        foreach (var p in _pola)
        {
            if (p.S.K.ZGry)
            {
                var g = _gra.FirstOrDefault(x => string.Equals(x.Nazwa, p.S.K.Gra, StringComparison.OrdinalIgnoreCase));
                p.S.StanZGry(g, g == null || (DateTime.Now - g.Odebrano).TotalSeconds > 5);
            }
            p.S.Krok(dt);
            p.V.Miga = p.R.Miga = miga; p.V.InvalidateVisual(); p.R.InvalidateVisual();
            p.Stan.Text = p.S.Stan;
        }
        bool jest = (DateTime.Now - _odb.Ostatni).TotalSeconds < 5;
        _status.Text = _odb.Blad ?? (jest ? $"SimRail: {(_odb.Posterunek.Length > 0 ? _odb.Posterunek : "połączono")}, przejazdów: {_gra.Count}{(_odb.PrzezDrugiProgram ? " (stan przez Powtarzacz)" : "")}"
            : "Bez gry – działają przejazdy w trybie symulacji. Przejazdy z gry czekają na mod SimRailMost.");
    }

    void Wpis(string kto, string tekst, bool wazne)
    {
        var w = $"{DateTime.Now:HH:mm:ss}  {(wazne ? "!" : " ")} {(kto.Length > 0 ? kto + ": " : "")}{tekst}";
        _dziennik.Add(w);
        while (_dziennik.Count > 500) _dziennik.RemoveAt(0);
        _lista.ScrollIntoView(w);
        if (!_zapis) return;
        try { Directory.CreateDirectory(UstawieniaMr.Katalog); File.AppendAllText(Path.Combine(UstawieniaMr.Katalog, $"dziennik_{DateTime.Now:yyyyMMdd}.log"), $"{DateTime.Now:yyyy-MM-dd} {w}{Environment.NewLine}"); } catch { }
    }
}

/// <summary>Ustawienia jednego manipulatora.</summary>
public sealed class UstawOkno : Window
{
    public Konfiguracja Wynik { get; private set; }
    public bool Usun { get; private set; }

    public UstawOkno(Konfiguracja k, List<Przejazd> gra)
    {
        var pl = CultureInfo.GetCultureInfo("pl-PL");
        bool nowy = k == null; k ??= new Konfiguracja();
        Title = nowy ? "Nowy manipulator" : "Ustawienia manipulatora"; Width = 440; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var st = new StackPanel { Margin = new Thickness(14) };
        T Pole<T>(string opis, T c) where T : FrameworkElement
        {
            var d = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var l = new TextBlock { Text = opis, Width = 190, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(l, Dock.Left); d.Children.Add(l); d.Children.Add(c); st.Children.Add(d); return c;
        }
        var nazwa = Pole("Opis (km, droga)", new TextBox { Text = k.Nazwa });
        var cbGra = Pole("Przejazd w SimRail", new ComboBox { IsEditable = true, ToolTip = "Puste – symulacja bez gry. Lista: przejazdy z pulpitu gry, które przyjmują polecenia." });
        foreach (var p in gra.Where(p => p.NaPulpicie && !p.Uzk).OrderBy(p => p.Linia).ThenBy(p => p.Km)) cbGra.Items.Add(p.Nazwa);
        cbGra.Text = k.Gra;
        var grupy = Pole("Pary napędów", new ComboBox { ItemsSource = new[] { 1, 2 }, SelectedItem = k.Grupy });
        var sygn = Pole("Sygnalizatory drogowe", new ComboBox { ItemsSource = new[] { 0, 2, 3, 4 }, SelectedItem = k.Sygnalizatory });
        var kontr = new CheckBox { Content = "lampki położenia i sieci, przełącznik Az", IsChecked = k.Kontrola, Margin = new Thickness(0, 0, 0, 8) }; st.Children.Add(kontr);
        var ostrz = Pole("Ostrzeganie wstępne [s], 0–30", new TextBox { Text = k.Ostrzeganie.ToString("0.#", pl) });
        var zam = Pole("Opuszczanie drągów [s]", new TextBox { Text = k.Zamykanie.ToString("0.#", pl) });
        var otw = Pole("Podnoszenie drągów [s]", new TextBox { Text = k.Otwieranie.ToString("0.#", pl) });
        var blad = new TextBlock { Foreground = Brushes.Firebrick, TextWrapping = TextWrapping.Wrap }; st.Children.Add(blad);
        void Dostepne()
        {
            bool g = cbGra.Text.Trim().Length > 0;
            grupy.IsEnabled = ostrz.IsEnabled = zam.IsEnabled = otw.IsEnabled = !g;   // w grze jedno polecenie na przejazd, czasy liczy gra
        }
        cbGra.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler((_, _) => Dostepne())); Dostepne();

        var rzad = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        Button B(string t, RoutedEventHandler h) { var b = new Button { Content = t, MinWidth = 80, Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(6, 0, 0, 0) }; b.Click += h; rzad.Children.Add(b); return b; }
        if (!nowy) B("Usuń", (_, _) => { if (MessageBox.Show(this, "Usunąć ten manipulator z okna?", Title, MessageBoxButton.YesNo) == MessageBoxResult.Yes) { Usun = true; DialogResult = true; } });
        B("Anuluj", (_, _) => DialogResult = false).IsCancel = true;
        B("Zapisz", (_, _) =>
        {
            bool L(TextBox t, double min, double max, out double v) => double.TryParse(t.Text.Trim().Replace('.', ','), NumberStyles.Float, pl, out v) && v >= min && v <= max;
            if (!L(ostrz, 0, 30, out var o) | !L(zam, 1, 60, out var z) | !L(otw, 1, 60, out var w)) { blad.Text = "Ostrzeganie: 0–30 s, opuszczanie i podnoszenie: 1–60 s."; return; }
            if (nazwa.Text.Trim().Length == 0 && cbGra.Text.Trim().Length == 0) { blad.Text = "Podaj opis albo przejazd w SimRail."; return; }
            Wynik = new Konfiguracja
            {
                Nazwa = nazwa.Text.Trim(), Gra = cbGra.Text.Trim(), Grupy = (int)grupy.SelectedItem, Sygnalizatory = (int)sygn.SelectedItem, Kontrola = kontr.IsChecked == true,
                Ostrzeganie = o, Zamykanie = z, Otwieranie = w, ZerwaneAz = k.ZerwaneAz.ToList(), ZerwanaGsWs = k.ZerwanaGsWs,
            };
            Wynik.Popraw(); DialogResult = true;
        }).IsDefault = true;
        st.Children.Add(rzad); Content = st;
    }
}
