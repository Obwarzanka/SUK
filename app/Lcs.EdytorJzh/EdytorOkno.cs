// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Lcs.Jzh;
using Microsoft.Win32;

namespace Lcs.EdytorJzh;

/// <summary>Pozycja palety: szablon kostki albo narzędzie.</summary>
public sealed class Szablon
{
    public string Nazwa, Grupa;
    public Kostka Wzor;
    public string Narzedzie;   // "wybor", "gumka", "odcinek"
    public override string ToString() => Nazwa;
}

/// <summary>
/// Edytor zobrazowania pulpitu JZH-111: siatka kostek, paleta (tory, zwrotnice, sygnalizatory, szlak, kozioł, przyciski rozkazu,
/// lampki, liczniki, napisy), właściwości kostki, pędzel odcinka izolowanego, kontrola i próba na pulpicie.
/// Lewy przycisk – wstaw / zaznacz, prawy – zaznacz, R – obróć, M – odbij, Delete – usuń, Ctrl+Z / Ctrl+Y.
/// </summary>
public sealed class EdytorOkno : Window
{
    public JzhProjekt P { get; private set; }
    public string Sciezka { get; private set; }
    public readonly Plotno Pl = new() { S = 40 };
    public readonly ListBox Paleta = new() { Width = 230 };
    readonly StackPanel wlasciwosci = new() { Margin = new Thickness(8) };
    readonly ListBox problemy = new() { Height = 110, FontFamily = new FontFamily("Consolas"), FontSize = 12 };
    readonly TextBlock stan = new() { Margin = new Thickness(8, 2, 8, 2) };
    readonly TextBox nazwaStacji = new() { Width = 260, Margin = new Thickness(2, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center };
    readonly TextBox kolumny = new() { Width = 40, VerticalContentAlignment = VerticalAlignment.Center }, wiersze = new() { Width = 40, VerticalContentAlignment = VerticalAlignment.Center };
    readonly TextBox pedzel = new() { Width = 70, Margin = new Thickness(2, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "Odcinek izolowany przypisywany pędzlem" };
    readonly CheckBox pokazOdcinki = new() { Content = "Odcinki", IsChecked = true, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 4, 0) };
    readonly Stack<string> cofnij = new(), ponow = new();
    public bool BezPytan;
    bool zmieniony, maluje;
    (int, int)? ostatniaKomorka;
    public string Komunikat { get; private set; }

    public EdytorOkno(string plik)
    {
        Width = 1500; Height = 900;
        UseLayoutRounding = true;

        var pasek = new WrapPanel { Margin = new Thickness(4) };
        Button Btn(string t, Action a, string tip = null)
        {
            var b = new Button { Content = t, Margin = new Thickness(2), Padding = new Thickness(8, 2, 8, 2), ToolTip = tip };
            b.Click += (s, e) => a();
            pasek.Children.Add(b);
            return b;
        }
        Btn("Nowy", Nowy);
        Btn("Otwórz…", Otworz);
        Btn("Zapisz", () => Zapisz(false), "Ctrl+S");
        Btn("Zapisz jako…", () => Zapisz(true));
        Btn("↶ Cofnij", Cofnij, "Ctrl+Z");
        Btn("↷ Ponów", Ponow, "Ctrl+Y");
        Btn("Sprawdź", () => Sprawdz(true), "Kontrola zobrazowania: połączenia torów, odcinki, nazwy");
        Btn("Próba na pulpicie", Proba, "Otwiera pulpit z bieżącym zobrazowaniem (bez zapisu)");
        Btn("Gra…", () => OtworzPrzypisania(), "Przypisania zwrotnic, sygnalizatorów, szlaków i odcinków do obiektów gry SimRail");
        Btn("Blokady…", () => OtworzBlokady(), "Blokady liniowe szlaków: typ, semafor wjazdowy, odstępy, zestaw kostek");
        Btn("Liczniki Sz", () => WstawLicznikiSz(), "Wstawia brakujące liczniki Sz – po jednym dla każdego semafora (propozycja, do przesunięcia)");
        Btn("Przebiegi…", () => OtworzPrzebiegi(), "Tablica przebiegów pociągowych: wszystkie warianty drogi, zaznaczanie wariantu zasadniczego");
        Btn("−", () => Pl.Skala(Pl.S - 4));
        Btn("+", () => Pl.Skala(Pl.S + 4));
        pasek.Children.Add(pokazOdcinki);
        pasek.Children.Add(new TextBlock { Text = "  Stacja:", VerticalAlignment = VerticalAlignment.Center });
        pasek.Children.Add(nazwaStacji);
        pasek.Children.Add(new TextBlock { Text = "Siatka:", VerticalAlignment = VerticalAlignment.Center });
        pasek.Children.Add(kolumny);
        pasek.Children.Add(new TextBlock { Text = " × ", VerticalAlignment = VerticalAlignment.Center });
        pasek.Children.Add(wiersze);
        Btn("Zmień", ZmienRozmiar, "Liczba kolumn i wierszy kostek");
        pasek.Children.Add(new TextBlock { Text = "  Pędzel odcinka:", VerticalAlignment = VerticalAlignment.Center });
        pasek.Children.Add(pedzel);
        nazwaStacji.LostFocus += (s, e) => { if (P != null && P.Nazwa != nazwaStacji.Text) { Zapamietaj(); P.Nazwa = nazwaStacji.Text; Zmiana(); } };
        pokazOdcinki.Checked += (s, e) => { Pl.V.PokazOdcinki = true; Pl.InvalidateVisual(); };
        pokazOdcinki.Unchecked += (s, e) => { Pl.V.PokazOdcinki = false; Pl.InvalidateVisual(); };
        Pl.V.PokazOdcinki = true;

        BudujPalete();
        Paleta.SelectionChanged += (s, e) =>
        {
            Pl.Podglad = null;
            if (Wybrany?.Narzedzie == "kolor") Zaznacz(null); // wybór koloru jest w panelu bez zaznaczenia
            Pl.InvalidateVisual();
        };

        var sv = new ScrollViewer { Content = Pl, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Background = Rysownik.Otoczenie, Padding = new Thickness(10) };
        var prawy = new ScrollViewer { Content = wlasciwosci, Width = 280, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var dol = new DockPanel();
        DockPanel.SetDock(stan, Dock.Top);
        dol.Children.Add(stan);
        dol.Children.Add(problemy);
        problemy.MouseDoubleClick += (s, e) => PokazProblem();

        var dp = new DockPanel();
        DockPanel.SetDock(pasek, Dock.Top);
        DockPanel.SetDock(dol, Dock.Bottom);
        DockPanel.SetDock(Paleta, Dock.Left);
        DockPanel.SetDock(prawy, Dock.Right);
        dp.Children.Add(pasek);
        dp.Children.Add(dol);
        dp.Children.Add(Paleta);
        dp.Children.Add(prawy);
        dp.Children.Add(sv);
        Content = dp;

        Pl.MouseLeftButtonDown += (s, e) => { Pl.CaptureMouse(); maluje = true; ostatniaKomorka = null; Klik(Pl.Komorka(e.GetPosition(Pl)), true); };
        Pl.MouseLeftButtonUp += (s, e) => { maluje = false; Pl.ReleaseMouseCapture(); };
        Pl.MouseMove += (s, e) => Ruch(Pl.Komorka(e.GetPosition(Pl)));
        Pl.MouseLeave += (s, e) => { Pl.Podglad = null; Pl.InvalidateVisual(); };
        Pl.MouseRightButtonDown += (s, e) => { var (x, y) = Pl.Komorka(e.GetPosition(Pl)); Zaznacz(P.Zakrywa(x, y)); };
        PreviewMouseWheel += (s, e) => { if (Keyboard.Modifiers == ModifierKeys.Control) { Pl.Skala(Pl.S + (e.Delta > 0 ? 3 : -3)); e.Handled = true; } };
        PreviewKeyDown += Klawisz;
        Closing += (s, e) =>
        {
            if (!zmieniony || BezPytan) return;
            var r = MessageBox.Show(this, "Zapisać zmiany?", "Edytor JZH-111", MessageBoxButton.YesNoCancel);
            if (r == MessageBoxResult.Cancel) e.Cancel = true;
            else if (r == MessageBoxResult.Yes && !Zapisz(false)) e.Cancel = true;
        };

        if (plik != null && File.Exists(plik))
        {
            try { Ustaw(JzhProjekt.Wczytaj(plik), plik); }
            catch (Exception ex) { MessageBox.Show("Nie można wczytać pliku:\n" + ex.Message, "Edytor JZH-111"); Ustaw(new JzhProjekt(), null); }
        }
        else Ustaw(new JzhProjekt(), null);
        Paleta.SelectedIndex = 0;
    }

    // ───────── paleta ─────────

    static Kostka T(params string[] pary) => new() { Typ = TypKostki.Tor, Pary = pary.ToList() };
    static Kostka Zw(Kier w, Kier p, Kier m) => new() { Typ = TypKostki.Zwrotnica, Wsp = w, Plus = p, Minus = m };
    static Kostka Sg(RodzajSyg r, Kier k) => new() { Typ = TypKostki.Sygnalizator, Rodzaj = r, Pary = { "W-E" }, Kierunek = k, Manewrowy = r == RodzajSyg.SemaforWyjazdowy };
    static Kostka Kon(TypKostki t, Kier k) => new() { Typ = t, Pary = { "W-E" }, Kierunek = k, PrzyciskAdresowy = t == TypKostki.Koziol };

    public const string PaletaPowtarzacz = "Powtarzacz sygnalizatora sąsiada (kliknij tor szlaku)";

    void BudujPalete()
    {
        var lista = new List<Szablon>
        {
            new() { Grupa = "Narzędzia", Nazwa = "Wybór (zaznacz kostkę)", Narzedzie = "wybor" },
            new() { Grupa = "Narzędzia", Nazwa = "Gumka", Narzedzie = "gumka" },
            new() { Grupa = "Narzędzia", Nazwa = "Pędzel odcinka (pole u góry)", Narzedzie = "odcinek" },
            new() { Grupa = "Narzędzia", Nazwa = PaletaKolor, Narzedzie = "kolor" },
            new() { Grupa = "Tory", Nazwa = "Tor poziomy", Wzor = T("W-E") },
            new() { Grupa = "Tory", Nazwa = "Tor pionowy", Wzor = T("N-S") },
            new() { Grupa = "Tory", Nazwa = "Tor ukośny /", Wzor = T("SW-NE") },
            new() { Grupa = "Tory", Nazwa = "Tor ukośny \\", Wzor = T("NW-SE") },
            new() { Grupa = "Tory", Nazwa = "Łuk ← do /", Wzor = T("W-NE") },
            new() { Grupa = "Tory", Nazwa = "Łuk ← do \\", Wzor = T("W-SE") },
            new() { Grupa = "Tory", Nazwa = "Łuk → do \\", Wzor = T("E-NW") },
            new() { Grupa = "Tory", Nazwa = "Łuk → do /", Wzor = T("E-SW") },
            new() { Grupa = "Tory", Nazwa = "Skrzyżowanie – i /", Wzor = T("W-E", "SW-NE") },
            new() { Grupa = "Tory", Nazwa = "Skrzyżowanie – i \\", Wzor = T("W-E", "NW-SE") },
            new() { Grupa = "Tory", Nazwa = "Skrzyżowanie X", Wzor = T("SW-NE", "NW-SE") },
            new() { Grupa = "Zwrotnice (CVL)", Nazwa = "Zwrotnica ostrze ←, minus /", Wzor = Zw(Kier.W, Kier.E, Kier.NE) },
            new() { Grupa = "Zwrotnice (CVL)", Nazwa = "Zwrotnica ostrze ←, minus \\", Wzor = Zw(Kier.W, Kier.E, Kier.SE) },
            new() { Grupa = "Zwrotnice (CVL)", Nazwa = "Zwrotnica ostrze →, minus \\", Wzor = Zw(Kier.E, Kier.W, Kier.NW) },
            new() { Grupa = "Zwrotnice (CVL)", Nazwa = "Zwrotnica ostrze →, minus /", Wzor = Zw(Kier.E, Kier.W, Kier.SW) },
            new() { Grupa = "Zwrotnice (CVL)", Nazwa = "Zwrotnica na ukosie /, minus →", Wzor = Zw(Kier.SW, Kier.NE, Kier.E) },
            new() { Grupa = "Zwrotnice (CVL)", Nazwa = "Zwrotnica na ukosie /, minus ←", Wzor = Zw(Kier.NE, Kier.SW, Kier.W) },
            new() { Grupa = "Sygnalizatory", Nazwa = "Semafor wjazdowy → (HSLF)", Wzor = Sg(RodzajSyg.SemaforWjazdowy, Kier.E) },
            new() { Grupa = "Sygnalizatory", Nazwa = "Semafor wjazdowy ← (HSLF)", Wzor = Sg(RodzajSyg.SemaforWjazdowy, Kier.W) },
            new() { Grupa = "Sygnalizatory", Nazwa = "Semafor wyjazdowy → (HSL)", Wzor = Sg(RodzajSyg.SemaforWyjazdowy, Kier.E) },
            new() { Grupa = "Sygnalizatory", Nazwa = "Semafor wyjazdowy ← (HSL)", Wzor = Sg(RodzajSyg.SemaforWyjazdowy, Kier.W) },
            new() { Grupa = "Sygnalizatory", Nazwa = "Tarcza manewrowa → (DSL)", Wzor = Sg(RodzajSyg.TarczaManewrowa, Kier.E) },
            new() { Grupa = "Sygnalizatory", Nazwa = "Tarcza manewrowa ← (DSL)", Wzor = Sg(RodzajSyg.TarczaManewrowa, Kier.W) },
            new() { Grupa = "Końce toru", Nazwa = "Szlak →", Wzor = Kon(TypKostki.Szlak, Kier.E) },
            new() { Grupa = "Końce toru", Nazwa = "Szlak ←", Wzor = Kon(TypKostki.Szlak, Kier.W) },
            new() { Grupa = "Końce toru", Nazwa = "Kozioł →", Wzor = Kon(TypKostki.Koziol, Kier.E) },
            new() { Grupa = "Końce toru", Nazwa = "Kozioł ←", Wzor = Kon(TypKostki.Koziol, Kier.W) },
        };
        foreach (var (kod, opis) in Rozkazy.Przyciski)
            lista.Add(new() { Grupa = "Przyciski rozkazu", Nazwa = $"{Rozkazy.Napis(kod)} – {opis}", Wzor = new Kostka { Typ = TypKostki.Przycisk, Rozkaz = kod } });
        foreach (var (kod, opis) in Rozkazy.Lampy)
            lista.Add(new() { Grupa = "Lampki i liczniki", Nazwa = $"Lampka {kod}", Wzor = new Kostka { Typ = TypKostki.Lampa, Rozkaz = kod } });
        foreach (var (kod, opis) in Rozkazy.Liczniki)
            lista.Add(new() { Grupa = "Lampki i liczniki", Nazwa = $"Licznik {kod} – {opis}", Wzor = new Kostka { Typ = TypKostki.Licznik, Rozkaz = kod } });
        lista.Add(new() { Grupa = "Lampki i liczniki", Nazwa = "Amperomierz prądu nastawczego", Wzor = new Kostka { Typ = TypKostki.Amperomierz, Szerokosc = 2 } });
        lista.Add(new() { Grupa = "Lampki i liczniki", Nazwa = "Napis", Wzor = new Kostka { Typ = TypKostki.Napis, Tekst = "napis" } });
        lista.Add(new() { Grupa = "Lampki i liczniki", Nazwa = "Peron (prostokąt z podpisem)", Wzor = new Kostka { Typ = TypKostki.Peron, Szerokosc = 4, Tekst = "Peron 1" } });
        lista.Add(new() { Grupa = "Lampki i liczniki", Nazwa = "Rejon manewrowy Rm (przycisk, lampka żółta)", Wzor = new Kostka { Typ = TypKostki.Rejon } });

        lista.Add(new() { Grupa = "Blokada liniowa", Nazwa = PaletaPowtarzacz, Narzedzie = "powtarzacz" });
        foreach (var kier in new[] { Kier.E, Kier.W })
        {
            var strz = Kon(TypKostki.StrzalkiBlokady, kier);
            lista.Add(new() { Grupa = "Blokada liniowa", Nazwa = $"Stan blokady w torze, szlak {(kier == Kier.E ? "→" : "←")}", Wzor = strz });
        }
        foreach (var (kod, opis) in FunkcjeBlokady.Przyciski)
            lista.Add(new() { Grupa = "Blokada liniowa", Nazwa = $"Przycisk {Rozkazy.Napis(kod)} – {opis}", Wzor = new Kostka { Typ = TypKostki.PrzyciskBlokady, Rozkaz = kod, ZLampka = kod == FunkcjeBlokady.Ko } });
        foreach (var (kod, opis) in FunkcjeBlokady.Lampki)
            lista.Add(new() { Grupa = "Blokada liniowa", Nazwa = $"Lampka {kod} – {opis}", Wzor = new Kostka { Typ = TypKostki.LampkaBlokady, Rozkaz = kod, Szczelina = kod is FunkcjeBlokady.Pwl or FunkcjeBlokady.kTor } });

        string grupa = null;
        foreach (var s in lista)
        {
            if (s.Grupa != grupa)
            {
                grupa = s.Grupa;
                Paleta.Items.Add(new ListBoxItem { Content = grupa, IsEnabled = false, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 6, 0, 0) });
            }
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new Image { Source = Ikona(s), Width = 28, Height = 28, Margin = new Thickness(0, 0, 6, 0) });
            sp.Children.Add(new TextBlock { Text = s.Nazwa, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 170 });
            Paleta.Items.Add(new ListBoxItem { Content = sp, Tag = s, ToolTip = s.Nazwa });
        }
    }

    static ImageSource Ikona(Szablon s)
    {
        var dg = new DrawingGroup();
        using (var dc = dg.Open())
        {
            if (s.Wzor != null)
            {
                var w = s.Wzor.Kopia();
                if (w.Typ == TypKostki.Amperomierz) w.Szerokosc = 1;
                Rysownik.RysujKostke(dc, w, null, new StanWidoku(), 28);
            }
            else
            {
                dc.DrawRectangle(Rysownik.KostkaTlo, new Pen(Rysownik.KostkaCiemna, 1), new Rect(1, 1, 26, 26));
                var t = s.Narzedzie switch { "gumka" => "✕", "odcinek" => "▭", "powtarzacz" => "⊢●", "kolor" => "■", _ => "➚" };
                var ft = new FormattedText(t, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI Symbol"), 16, Brushes.Black, 1.0);
                dc.DrawText(ft, new Point(14 - ft.Width / 2, 14 - ft.Height / 2));
            }
        }
        dg.Freeze();
        return new DrawingImage(dg);
    }

    Szablon Wybrany => (Paleta.SelectedItem as ListBoxItem)?.Tag as Szablon;

    /// <summary>Wybór pozycji palety po nazwie (testy).</summary>
    public bool WybierzPalete(string nazwa)
    {
        foreach (ListBoxItem it in Paleta.Items)
            if (it.Tag is Szablon s && s.Nazwa == nazwa) { Paleta.SelectedItem = it; return true; }
        return false;
    }

    // ───────── dokument, cofanie ─────────

    void Ustaw(JzhProjekt p, string sciezka)
    {
        P = p;
        Sciezka = sciezka;
        Pl.P = p;
        Pl.V.Zaznaczona = null;
        Pl.V.Droga = null;
        nazwaStacji.Text = p.Nazwa;
        kolumny.Text = p.Kolumny.ToString();
        wiersze.Text = p.Wiersze.ToString();
        cofnij.Clear();
        ponow.Clear();
        zmieniony = false;
        Pl.InvalidateMeasure();
        Odswiez();
        Sprawdz(false);
        ProjektZmieniony?.Invoke();
    }

    /// <summary>Testy: podstawia projekt bez pliku.</summary>
    internal void WczytajDoTestu(JzhProjekt p) => Ustaw(p, Sciezka);

    // ───────── tablica przebiegów pociągowych ─────────

    PrzebiegiOkno przebiegi;

    public PrzebiegiOkno OtworzPrzebiegi(bool pokaz = true)
    {
        if (przebiegi == null)
        {
            przebiegi = new PrzebiegiOkno(this);
            if (pokaz) przebiegi.Owner = this;
            przebiegi.Closed += (s, e) => przebiegi = null;
        }
        if (pokaz) { przebiegi.Show(); przebiegi.Activate(); }
        return przebiegi;
    }

    /// <summary>Wariant zasadniczy przebiegu pociągowego; null – bez wpisu (wg ustawień zwrotnic).</summary>
    public void UstawWariant(string pocz, string koniec, IReadOnlyCollection<string> zwrotnice)
    {
        Zapamietaj();
        P.UstawWariant(pocz, koniec, zwrotnice);
        Zmiana();
        Info(zwrotnice == null ? $"Przebieg {pocz} – {koniec}: wariant zasadniczy wg ustawień zwrotnic." : $"Przebieg {pocz} – {koniec}: wariant zasadniczy {string.Join(" ", zwrotnice)}.");
    }

    /// <summary>Podświetla na pulpicie drogę wybraną w tablicy przebiegów (null – gasi).</summary>
    public void PokazDroge(IReadOnlyList<Krok> droga) { Pl.V.Droga = droga; Pl.InvalidateVisual(); }

    // ───────── blokady liniowe ─────────

    BlokadyOkno blokady;
    /// <summary>Szlak, którego kostki blokady były ostatnio wstawiane albo ustawiane – domyślny dla następnych.</summary>
    string szlakBlokady;

    public BlokadyOkno OtworzBlokady(bool pokaz = true)
    {
        if (blokady == null)
        {
            blokady = new BlokadyOkno(this);
            if (pokaz) blokady.Owner = this;
            blokady.Closed += (s, e) => blokady = null;
        }
        if (pokaz) { blokady.Show(); blokady.Activate(); }
        return blokady;
    }

    /// <summary>Zmiana ustawień blokady szlaku (wpis powstaje przy pierwszej zmianie, znika przy typie Brak).</summary>
    public void ZmienBlokade(string szlak, Action<BlokadaSzlaku> zmien)
    {
        Zapamietaj();
        P.Blokady ??= new();
        var b = P.BlokadaDla(szlak);
        if (b == null) P.Blokady.Add(b = new BlokadaSzlaku { Szlak = szlak });
        zmien(b);
        if (b.Typ == TypBlokady.Brak) P.Blokady.Remove(b);
        if (P.Blokady.Count == 0) P.Blokady = null;
        szlakBlokady = szlak;
        Zmiana();
        PokazWlasciwosci();
    }

    /// <summary>
    /// Wstawia brakujące kostki blokady szlaku: przyciski, lampki i liczniki w najbliższe wolne pole, stan blokady – w prostą kostkę toru
    /// przy szlaku. Zwraca liczbę wstawionych kostek (jedna zmiana do cofnięcia).
    /// </summary>
    public int WstawZestaw(string szlak)
    {
        var b = P.BlokadaDla(szlak);
        var sz = P.Kostki.FirstOrDefault(k => k.Typ == TypKostki.Szlak && string.Equals(k.Nazwa, szlak, StringComparison.OrdinalIgnoreCase));
        if (b == null || sz == null) { Info($"Szlak {szlak} nie ma blokady."); return 0; }
        bool Ten(Kostka k) => string.Equals(k.Szlak, szlak, StringComparison.OrdinalIgnoreCase);
        Kostka Prz(string f, bool lampka = false) => P.Kostki.Any(k => k.Typ == TypKostki.PrzyciskBlokady && k.Rozkaz == f && Ten(k) || k.Typ == TypKostki.Przycisk && k.Rozkaz == f) ? null
            : new() { Typ = TypKostki.PrzyciskBlokady, Rozkaz = f, Szlak = sz.Nazwa, ZLampka = lampka };
        Kostka Lam(string f) => P.Kostki.Any(k => k.Typ == TypKostki.LampkaBlokady && k.Rozkaz == f && Ten(k)) ? null : new() { Typ = TypKostki.LampkaBlokady, Rozkaz = f, Szlak = sz.Nazwa, Szczelina = true };
        Kostka Lic(string f) => P.Kostki.Any(k => k.Typ == TypKostki.Licznik && k.Rozkaz == f && string.Equals(k.Nazwa, szlak, StringComparison.OrdinalIgnoreCase)) ? null : new() { Typ = TypKostki.Licznik, Rozkaz = f, Nazwa = sz.Nazwa };
        const string Po = FunkcjeBlokady.Po, Ko = FunkcjeBlokady.Ko, Poz = FunkcjeBlokady.Poz, dPo = FunkcjeBlokady.dPo, dKo = FunkcjeBlokady.dKo, Pwl = FunkcjeBlokady.Pwl;
        // dwa rzędy: u góry przyciski doraźne z licznikami, na dole przyciski zwykłe (wzór: rysunki blokad BSK)
        var rzedy = b.Typ switch
        {
            TypBlokady.C => new[] { new[] { Prz(dPo), Lic(dPo), Prz(dKo, true), Lic(dKo) }, new[] { Prz(Po), Lam(Pwl), Prz(Poz), Prz(Ko, true) } },
            TypBlokady.C1 => b.Kierunek == KierBlokady.Przyjazd ? new[] { new[] { Prz(dKo, true), Lic(dKo) }, new[] { Prz(Ko, true) } } : new[] { new[] { Prz(dPo), Lic(dPo) }, new[] { Prz(Po), Lam(Pwl) } },
            TypBlokady.Eap => new[] { new[] { Prz(dPo), Lic(dPo), Prz(dKo, true), Lic(dKo) }, new[] { Prz(FunkcjeBlokady.Wbl, true), Prz(Poz, true), Prz(Ko, true) } },
            TypBlokady.Eac => new[] { new[] { Prz(FunkcjeBlokady.Zwbl, true), Lic(FunkcjeBlokady.Zwbl), Prz(FunkcjeBlokady.Aw), Lic(FunkcjeBlokady.Aw) }, new[] { Prz(FunkcjeBlokady.Wbl, true), Prz(FunkcjeBlokady.Pzk, true), Prz(FunkcjeBlokady.Stop), Lam(FunkcjeBlokady.kTor) } },
            TypBlokady.Sbl1 => new[] { new[] { Prz(FunkcjeBlokady.Stop), Prz(FunkcjeBlokady.Wbl) }, new[] { Lam(FunkcjeBlokady.kTor) } },
            _ => Array.Empty<Kostka[]>(),
        };
        rzedy = rzedy.Select(r => r.Where(k => k != null).ToArray()).Where(r => r.Length > 0).ToArray();

        (int X, int Y)? miejsce = null;
        if (rzedy.Length > 0)
        {
            int w = rzedy.Max(r => r.Length), h = rzedy.Length;
            // perony zajmują kilka kostek
            var zajete = P.Kostki.SelectMany(k => k.Pola()).ToHashSet();
            miejsce = (from y in Enumerable.Range(0, Math.Max(0, P.Wiersze - h + 1)) from x in Enumerable.Range(0, Math.Max(0, P.Kolumny - w + 1))
                       where Enumerable.Range(0, w).All(i => Enumerable.Range(0, h).All(j => !zajete.Contains((x + i, y + j))))
                       orderby Math.Abs(x + (w - 1) / 2.0 - sz.X) + 1.5 * Math.Abs(y + (h - 1) / 2.0 - sz.Y) select ((int, int)?)(x, y)).FirstOrDefault();
            if (miejsce == null) { Info($"Brak wolnego pola {w} × {h} kostek – powiększ siatkę."); return 0; }
        }
        // kostka stanu: prosty tor bez podpisu najbliżej szlaku (do pierwszej zwrotnicy albo sygnalizatora)
        Kostka tor = null;
        if (!P.Kostki.Any(k => k.Typ == TypKostki.StrzalkiBlokady && Ten(k)))
        {
            var u = new Uklad(P);
            for (var n = u.Sasiad(sz, sz.Tyl); n is { } nn && nn.K.Typ == TypKostki.Tor; n = u.Sasiad(nn.K, Uklad.Wyjscia(nn.K, nn.Wej).First()))
            {
                var k = nn.K;
                if (k.Pary.Count != 1 || k.DwaOdcinki || k.KoniecToru != null || !string.IsNullOrWhiteSpace(k.Tekst) || !k.Punkty().All(p => Math.Abs(p.Dy()) == 0)) continue;
                tor = new Kostka { X = k.X, Y = k.Y, Typ = TypKostki.StrzalkiBlokady, Pary = new(k.Pary), Odcinek = k.Odcinek, Kierunek = nn.Wej, Szlak = sz.Nazwa, Powtarzacze = k.Kopia().Powtarzacze };
                break;
            }
        }
        if (miejsce == null && tor == null) { Info($"Szlak {szlak}: wszystkie kostki blokady już są."); return 0; }
        Zapamietaj();
        int ile = 0;
        for (int j = 0; j < rzedy.Length; j++)
            for (int i = 0; i < rzedy[j].Length; i++, ile++)
            {
                (rzedy[j][i].X, rzedy[j][i].Y) = (miejsce.Value.X + i, miejsce.Value.Y + j);
                P.Ustaw(rzedy[j][i]);
            }
        if (tor != null) { P.Ustaw(tor); ile++; }
        szlakBlokady = sz.Nazwa;
        Zmiana();
        Info($"Szlak {szlak}: wstawione kostki blokady ({ile}){(tor == null ? ", bez kostki stanu w torze" : "")} – propozycja, przesuń i popraw podpisy.");
        return ile;
    }

    /// <summary>
    /// Wstawia brakujące liczniki Sz – po jednym dla każdego semafora, w wolne pola (najlepiej jeden zwarty blok). Zwraca ich liczbę.
    /// </summary>
    public int WstawLicznikiSz()
    {
        var braki = new Uklad(P).SemaforyBezLicznika().OrderBy(n => n.TrimEnd("0123456789".ToCharArray()), StringComparer.OrdinalIgnoreCase)
            .ThenBy(n => int.TryParse(new string(n.Where(char.IsDigit).ToArray()), out var i) ? i : 0).ToList();
        if (braki.Count == 0) { Info("Każdy semafor ma już licznik Sz."); return 0; }
        var zajete = P.Kostki.SelectMany(k => k.Pola()).ToHashSet();
        bool Wolne(int x, int y, int w, int h) => x + w <= P.Kolumny && y + h <= P.Wiersze && Enumerable.Range(0, w).All(i => Enumerable.Range(0, h).All(j => !zajete.Contains((x + i, y + j))));
        List<(int X, int Y)> pola = null;
        // najmniej rzędów, jak najwyżej na pulpicie
        for (int h = 1; h <= Math.Min(6, P.Wiersze) && pola == null; h++)
        {
            int w = (braki.Count + h - 1) / h;
            for (int y = 0; y + h <= P.Wiersze && pola == null; y++)
                for (int x = 0; x + w <= P.Kolumny && pola == null; x++)
                    if (Wolne(x, y, w, h)) pola = Enumerable.Range(0, braki.Count).Select(i => (x + i % w, y + i / w)).ToList();
        }
        // bez zwartego bloku – wolne pola po kolei od góry
        pola ??= (from y in Enumerable.Range(0, P.Wiersze) from x in Enumerable.Range(0, P.Kolumny) where !zajete.Contains((x, y)) select (x, y)).Take(braki.Count).ToList();
        if (pola.Count < braki.Count) { Info($"Brak miejsca na {braki.Count} liczników – powiększ siatkę."); return 0; }
        Zapamietaj();
        for (int i = 0; i < braki.Count; i++) P.Ustaw(new Kostka { X = pola[i].X, Y = pola[i].Y, Typ = TypKostki.Licznik, Rozkaz = Rozkazy.Sz, Nazwa = braki[i] });
        Zmiana();
        Info($"Wstawione liczniki Sz: {braki.Count} – propozycja miejsca, przesuń według potrzeby.");
        return braki.Count;
    }

    /// <summary>Nowa nazwa szlaku albo semafora – także w ustawieniach blokad, kostkach blokady i licznikach.</summary>
    public void ZmienNazwe(Kostka k, string nowa)
    {
        var stara = k.Nazwa;
        k.Nazwa = nowa;
        if (string.IsNullOrWhiteSpace(stara) || string.IsNullOrWhiteSpace(nowa) || P.Kostki.Any(x => x.Typ == k.Typ && string.Equals(x.Nazwa, stara, StringComparison.OrdinalIgnoreCase))) return;
        bool Ta(string n) => string.Equals(n, stara, StringComparison.OrdinalIgnoreCase);
        if (k.JestSemaforem) foreach (var x in P.Kostki.Where(x => x.Typ == TypKostki.Licznik && x.Rozkaz == Rozkazy.Sz && Ta(x.Nazwa))) x.Nazwa = nowa;
        if (k.JestSemaforem) foreach (var b in (P.Blokady ?? new()).Where(b => Ta(b.SemaforWjazdowy))) b.SemaforWjazdowy = nowa;
        if (k.Typ == TypKostki.Zwrotnica)
        {
            P.ZmienZwrotniceWariantow(stara, nowa, false);
            foreach (var x in P.Kostki.Where(x => x.Typ == TypKostki.Zwrotnica && x != k && Ta(x.Sprzezona))) x.Sprzezona = nowa;
        }
        else foreach (var w in P.WariantyZasadnicze ?? new())
        {
            if (Ta(w.Pocz)) w.Pocz = nowa;
            if (Ta(w.Koniec)) w.Koniec = nowa;
        }
        if (k.Typ != TypKostki.Szlak) return;
        foreach (var b in (P.Blokady ?? new()).Where(b => Ta(b.Szlak))) b.Szlak = nowa;
        foreach (var x in P.Kostki.Where(x => x.JestBlokada && Ta(x.Szlak))) x.Szlak = nowa;
        foreach (var x in P.Kostki.Where(x => x.Typ == TypKostki.Licznik && FunkcjeBlokady.ZLicznikiem.Contains(x.Rozkaz) && Ta(x.Nazwa))) x.Nazwa = nowa;
    }

    // ───────── przypisania do gry ─────────

    /// <summary>Projekt wczytany albo zmieniony (także cofnij / ponów).</summary>
    public event Action ProjektZmieniony;
    /// <summary>Nazwy obiektów gry wybranego posterunku (z okna przypisań) – do wyboru w polach właściwości.</summary>
    public IReadOnlyCollection<ObiektListyGry> NazwyGry = Array.Empty<ObiektListyGry>();
    PrzypisaniaOkno przypisania;

    public PrzypisaniaOkno OtworzPrzypisania(bool pokaz = true)
    {
        if (przypisania == null)
        {
            przypisania = new PrzypisaniaOkno(this);
            if (pokaz) przypisania.Owner = this;
            przypisania.Closed += (s, e) => przypisania = null;
        }
        if (pokaz) { przypisania.Show(); przypisania.Activate(); }
        return przypisania;
    }

    public void UstawObiektGry(WierszGry w, string nazwa) => UstawObiektyGry(new[] { (w, nazwa) });

    /// <summary>Wpisuje przypisania jako jedną zmianę (jedno cofnięcie).</summary>
    public void UstawObiektyGry(IReadOnlyCollection<(WierszGry W, string Nazwa)> lista)
    {
        Zapamietaj();
        foreach (var (w, n) in lista) PrzypisaniaGry.Ustaw(P, w, n);
        Zmiana();
        PokazWlasciwosci();
        Info($"Przypisania do gry: zmienione {lista.Count}.");
    }

    void Zapamietaj()
    {
        cofnij.Push(P.DoJson());
        ponow.Clear();
    }

    void Zmiana()
    {
        zmieniony = true;
        Odswiez();
        ProjektZmieniony?.Invoke();
    }

    void Przywroc(string json)
    {
        var zazn = Pl.V.Zaznaczona;
        P = JzhProjekt.ZJson(json);
        Pl.P = P;
        Pl.V.Droga = null;
        Pl.V.Zaznaczona = zazn == null ? null : P.At(zazn.X, zazn.Y);
        nazwaStacji.Text = P.Nazwa;
        kolumny.Text = P.Kolumny.ToString();
        wiersze.Text = P.Wiersze.ToString();
        zmieniony = true;
        Pl.InvalidateMeasure();
        Odswiez();
        PokazWlasciwosci();
        ProjektZmieniony?.Invoke();
    }

    public void Cofnij()
    {
        if (cofnij.Count == 0) return;
        ponow.Push(P.DoJson());
        Przywroc(cofnij.Pop());
    }

    public void Ponow()
    {
        if (ponow.Count == 0) return;
        cofnij.Push(P.DoJson());
        Przywroc(ponow.Pop());
    }

    void Odswiez()
    {
        Title = $"Edytor zobrazowania JZH-111 – {P.Nazwa}" + (Sciezka != null ? $" ({Path.GetFileName(Sciezka)})" : " (nowy)") + (zmieniony ? " *" : "");
        Pl.InvalidateVisual();
        var z = Pl.V.Zaznaczona;
        stan.Text = (z != null ? $"Zaznaczona: [{z.X},{z.Y}] (na ramie: kolumna {z.X + 1:00}, wiersz {P.Wiersze - z.Y:00}) {z.Opis}     " : "") + $"Kostek: {P.Kostki.Count}     {Komunikat}";
    }

    void Info(string t) { Komunikat = t; Odswiez(); }

    void Nowy()
    {
        if (zmieniony && !BezPytan && MessageBox.Show(this, "Porzucić niezapisane zmiany?", "Edytor JZH-111", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        Ustaw(new JzhProjekt(), null);
    }

    void Otworz()
    {
        if (zmieniony && MessageBox.Show(this, "Porzucić niezapisane zmiany?", "Edytor JZH-111", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        var d = new OpenFileDialog { Filter = "Pulpit JZH-111 (*.jzh.json)|*.jzh.json|JSON (*.json)|*.json" };
        if (d.ShowDialog(this) != true) return;
        try { Ustaw(JzhProjekt.Wczytaj(d.FileName), d.FileName); }
        catch (Exception ex) { MessageBox.Show(this, "Nie można wczytać pliku:\n" + ex.Message, "Edytor JZH-111"); }
    }

    public bool Zapisz(bool jako, string sciezka = null)
    {
        sciezka ??= jako ? null : Sciezka;
        if (sciezka == null)
        {
            var d = new SaveFileDialog { Filter = "Pulpit JZH-111 (*.jzh.json)|*.jzh.json", FileName = (P.Nazwa ?? "stacja") + ".jzh.json" };
            if (d.ShowDialog(this) != true) return false;
            sciezka = d.FileName;
        }
        try
        {
            P.Zapisz(sciezka);
            Sciezka = sciezka;
            zmieniony = false;
            Info($"Zapisano {Path.GetFileName(sciezka)}.");
            return true;
        }
        catch (Exception ex)
        {
            if (!BezPytan) MessageBox.Show(this, "Nie można zapisać:\n" + ex.Message, "Edytor JZH-111");
            return false;
        }
    }

    void ZmienRozmiar()
    {
        if (!int.TryParse(kolumny.Text, out var k) || !int.TryParse(wiersze.Text, out var w) || k < 4 || w < 4 || k > 300 || w > 200)
        {
            Info("Rozmiar siatki: kolumny 4–300, wiersze 4–200.");
            return;
        }
        Zapamietaj();
        P.Kolumny = k;
        P.Wiersze = w;
        int poza = P.Kostki.Count(o => o.X >= k || o.Y >= w);
        Pl.InvalidateMeasure();
        Zmiana();
        Info(poza > 0 ? $"Uwaga: {poza} kostek poza siatką (zostają w pliku, Sprawdź je pokaże)." : $"Siatka {k} × {w}.");
    }

    public List<string> Sprawdz(bool pokaz)
    {
        var w = new Uklad(P).Sprawdz();
        if (P.WariantyZasadnicze != null) w.AddRange(new Zaleznosci(P).SprawdzWarianty());
        problemy.Items.Clear();
        foreach (var t in w)
            problemy.Items.Add(new ListBoxItem { Content = t, Foreground = t.StartsWith("błąd") ? Brushes.Firebrick : Brushes.DarkGoldenrod });
        if (w.Count == 0) problemy.Items.Add(new ListBoxItem { Content = "Kontrola: bez błędów i uwag.", Foreground = Brushes.DarkGreen });
        if (pokaz) Info($"Kontrola: błędów {w.Count(t => t.StartsWith("błąd"))}, uwag {w.Count(t => t.StartsWith("uwaga"))}. Dwuklik na wierszu – pokaż kostkę.");
        return w;
    }

    void PokazProblem()
    {
        if ((problemy.SelectedItem as ListBoxItem)?.Content is not string t) return;
        int a = t.IndexOf('['), b = t.IndexOf(']');
        if (a < 0 || b < a) return;
        var cz = t[(a + 1)..b].Split(',');
        if (cz.Length == 2 && int.TryParse(cz[0], out var x) && int.TryParse(cz[1], out var y)) Zaznacz(P.At(x, y));
    }

    void Proba()
    {
        var bledy = Sprawdz(true).Count(t => t.StartsWith("błąd"));
        if (bledy > 0 && !BezPytan && MessageBox.Show(this, $"Zobrazowanie ma {bledy} błędów (lista na dole). Uruchomić mimo to?", "Edytor JZH-111", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        var okno = new PulpitOkno(JzhProjekt.ZJson(P.DoJson()), Sciezka) { Owner = this };
        okno.Show();
    }

    // ───────── mysz i klawisze ─────────

    void Ruch((int X, int Y) c)
    {
        var sz = Wybrany;
        if (sz?.Wzor != null && W(c))
        {
            var k = sz.Wzor.Kopia();
            k.X = c.X; k.Y = c.Y;
            if (Pl.Podglad == null || Pl.Podglad.X != k.X || Pl.Podglad.Y != k.Y || Pl.Podglad.Typ != k.Typ) { Pl.Podglad = k; Pl.InvalidateVisual(); }
        }
        else if (Pl.Podglad != null) { Pl.Podglad = null; Pl.InvalidateVisual(); }
        if (maluje && Mouse.LeftButton == MouseButtonState.Pressed && ostatniaKomorka != c && (sz?.Narzedzie is "gumka" or "odcinek" or "kolor" || sz?.Wzor?.Typ == TypKostki.Tor))
            Klik(c, false);
    }

    bool W((int X, int Y) c) => c.X >= 0 && c.Y >= 0 && c.X < P.Kolumny && c.Y < P.Wiersze;

    /// <summary>Kliknięcie lewym przyciskiem w komórkę: wstawienie szablonu, gumka, pędzel albo zaznaczenie.</summary>
    public void Klik((int X, int Y) c, bool pierwszy)
    {
        if (!W(c)) return;
        ostatniaKomorka = c;
        var sz = Wybrany;
        var stara = P.At(c.X, c.Y);
        if (sz == null || sz.Narzedzie == "wybor") { Zaznacz(P.Zakrywa(c.X, c.Y)); return; }
        if (sz.Narzedzie == "kolor")
        {
            if (P.KolorKostki(c.X, c.Y) != PedzelKoloru) UstawKolorKostki(c.X, c.Y, PedzelKoloru);
            return;
        }
        if (sz.Narzedzie == "gumka")
        {
            if (stara == null) return;
            Zapamietaj();
            P.Usun(c.X, c.Y);
            if (Pl.V.Zaznaczona == stara) Zaznacz(null);
            Zmiana();
            return;
        }
        if (sz.Narzedzie == "odcinek")
        {
            var n = pedzel.Text.Trim();
            if (stara == null || !stara.JestTorem) return;
            if (n.Length == 0) { Info("Wpisz nazwę odcinka w polu „Pędzel odcinka”."); return; }
            if (stara.Odcinek == n) return;
            Zapamietaj();
            stara.Odcinek = n;
            Zmiana();
            if (Pl.V.Zaznaczona == stara) PokazWlasciwosci();
            return;
        }
        if (sz.Narzedzie == "powtarzacz")
        {
            if (stara?.MiejsceNaPowtarzacz != true) { Info("Powtarzacz sąsiada wstaw przy prostej kostce toru albo stanu blokady."); return; }
            // najpierw kierunek na szlak, drugie kliknięcie – kierunek przeciwny
            var wolne = stara.Punkty().OrderByDescending(p => stara.Typ == TypKostki.StrzalkiBlokady && p == stara.Kierunek).Where(p => stara.Powtarzacz(p) == null).ToList();
            if (wolne.Count > 0) { Zapamietaj(); stara.UstawPowtarzacz(wolne[0], "?"); Zmiana(); Info($"Powtarzacz – jazda w stronę: {wolne[0].Opis()}. Nazwę i obiekt gry wpisz we właściwościach."); }
            Zaznacz(stara);
            return;
        }
        var k = sz.Wzor.Kopia();
        k.X = c.X; k.Y = c.Y;
        // ta sama kostka z palety na tym samym miejscu – tylko zaznaczenie
        if (stara != null && stara.Typ == k.Typ && stara.Pary.SequenceEqual(k.Pary) && stara.Wsp == k.Wsp && stara.Plus == k.Plus && stara.Minus == k.Minus && stara.Kierunek == k.Kierunek && stara.Rozkaz == k.Rozkaz)
        {
            if (pierwszy) Zaznacz(stara);
            return;
        }
        Zapamietaj();
        if (stara != null)
        {
            // zachowaj opis obiektu przy podmianie kształtu
            k.Nazwa ??= stara.Nazwa;
            k.Odcinek ??= stara.Odcinek;
            if (stara.JestBlokada) k.Szlak ??= stara.Szlak;
            if (k.MiejsceNaPowtarzacz && stara.Powtarzacze?.All(p => k.Punkty().Contains(p.Kierunek)) == true) k.Powtarzacze = stara.Kopia().Powtarzacze;
        }
        if (k.JestBlokada) k.Szlak ??= szlakBlokady ?? (P.Blokady is { Count: 1 } ? P.Blokady[0].Szlak : null);
        if (k.JestTorem && string.IsNullOrEmpty(k.Odcinek)) k.Odcinek = OdcinekSasiada(k);
        if (k.MaPrzyciskAdresowy && string.IsNullOrEmpty(k.Nazwa) && k.Typ == TypKostki.Zwrotnica) k.Nazwa = NastepnyNumer();
        P.Ustaw(k);
        Zmiana();
        if (pierwszy) Zaznacz(k);
    }

    static List<string> Lista(string v) =>
        v == null ? null : v.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList() is { Count: > 0 } l ? l : null;

    string OdcinekSasiada(Kostka k)
    {
        var u = new Uklad(P);
        foreach (var p in k.Punkty())
        {
            var n = u.At(k.X + p.Dx(), k.Y + p.Dy());
            if (n != null && n.JestTorem && !string.IsNullOrEmpty(n.Odcinek) && n.Punkty().Contains(p.Przeciwny())) return n.Odcinek;
        }
        return pedzel.Text.Trim().Length > 0 ? pedzel.Text.Trim() : null;
    }

    string NastepnyNumer()
    {
        int n = 1;
        var zajete = P.Kostki.Where(k => k.Typ == TypKostki.Zwrotnica).Select(k => k.Nazwa).ToHashSet();
        while (zajete.Contains(n.ToString())) n++;
        return n.ToString();
    }

    void Klawisz(object s, KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is TextBox) return;
        bool ctrl = Keyboard.Modifiers == ModifierKeys.Control;
        if (ctrl && e.Key == Key.Z) { Cofnij(); e.Handled = true; }
        else if (ctrl && e.Key == Key.Y) { Ponow(); e.Handled = true; }
        else if (ctrl && e.Key == Key.S) { Zapisz(false); e.Handled = true; }
        else if (e.Key == Key.R) { Przeksztalc(Kierunki.Obrot); e.Handled = true; }
        else if (e.Key == Key.M) { Przeksztalc(Kierunki.Odbicie); e.Handled = true; }
        else if (e.Key == Key.Delete && Pl.V.Zaznaczona != null)
        {
            Zapamietaj();
            P.Kostki.Remove(Pl.V.Zaznaczona);
            Zaznacz(null);
            Zmiana();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape) { Paleta.SelectedIndex = 1; Zaznacz(null); }
    }

    /// <summary>Obrót / odbicie: zaznaczonej kostki, a bez zaznaczenia – szablonu w palecie (do następnego wstawienia).</summary>
    public void Przeksztalc(Func<Kier, Kier> f)
    {
        var k = Pl.V.Zaznaczona;
        if (k != null)
        {
            if (!k.JestTorem) return;
            Zapamietaj();
            k.Przeksztalc(f);
            Zmiana();
            PokazWlasciwosci();
        }
        else if (Wybrany?.Wzor != null)
        {
            Wybrany.Wzor.Przeksztalc(f);
            Pl.Podglad = null;
            Pl.InvalidateVisual();
        }
    }

    // ───────── właściwości ─────────

    public void Zaznacz(Kostka k)
    {
        Pl.V.Zaznaczona = k;
        Odswiez();
        PokazWlasciwosci();
    }

    /// <summary>Wybór koloru przycisku: paleta (kliknięcie próbki) i pole #RRGGBB. Każdy przycisk ma własny kolor.</summary>
    public void UstawKolorPrzycisku(Kostka k, string hex) { Zapamietaj(); k.KolorPrzycisku = hex; Zmiana(); }

    void KolorPrzycisku(Kostka k)
    {
        wlasciwosci.Children.Add(new TextBlock { Text = "Kolor przycisku", Margin = new Thickness(0, 8, 0, 2) });
        var wyt = k.Typ == TypKostki.Przycisk ? Rozkazy.KolorWgWytycznych(k.Rozkaz) : null;
        wlasciwosci.Children.Add(new TextBlock
        {
            Text = wyt is { } w ? $"Wytyczne: {w.Opis}." : "Wytyczne (Ie-10) nie podają koloru tego przycisku – ustala projektant.",
            Foreground = wyt != null ? Brushes.DarkGreen : Brushes.DimGray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4)
        });
        Probki(Rysownik.KoloryPrzyciskow, k.KolorPrzycisku, "#RRGGBB, puste – wg wytycznych, a gdy ich brak – czarny", "Domyślny", v => UstawKolorPrzycisku(k, v));
    }

    /// <summary>Próbki kolorów, pole #RRGGBB i przycisk kasujący własny kolor.</summary>
    void Probki((string Hex, string Nazwa)[] kolory, string biezacy, string podpowiedz, string bezKoloru, Action<string> ustaw)
    {
        var probki = new WrapPanel();
        var hex = new TextBox { Text = biezacy ?? "", Width = 80, ToolTip = podpowiedz };
        void Ustaw(string v)
        {
            v = string.IsNullOrWhiteSpace(v) ? null : v.Trim().ToUpperInvariant();
            if (v != null)
            {
                if (!v.StartsWith('#')) v = "#" + v;
                try { ColorConverter.ConvertFromString(v); } catch (FormatException) { Info($"Zły kolor: {v} (podaj #RRGGBB)."); return; }
            }
            if (v == biezacy) return;
            biezacy = v;
            ustaw(v);
            Dispatcher.BeginInvoke(PokazWlasciwosci);
        }
        foreach (var (h, nazwa) in kolory)
        {
            bool zazn = string.Equals(h, biezacy, StringComparison.OrdinalIgnoreCase);
            var b = new Button
            {
                Width = 22, Height = 22, Margin = new Thickness(0, 0, 4, 4), ToolTip = nazwa,
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(h)),
                BorderBrush = zazn ? Brushes.Gold : Brushes.Gray, BorderThickness = new Thickness(zazn ? 3 : 1),
            };
            b.Click += (s, e) => Ustaw(h);
            probki.Children.Add(b);
        }
        wlasciwosci.Children.Add(probki);
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(hex);
        hex.LostFocus += (s, e) => Ustaw(hex.Text);
        hex.KeyDown += (s, e) => { if (e.Key == Key.Enter) Ustaw(hex.Text); };
        var dom = new Button { Content = bezKoloru, Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(6, 0, 6, 0) };
        dom.Click += (s, e) => Ustaw(null);
        sp.Children.Add(dom);
        wlasciwosci.Children.Add(sp);
    }

    /// <summary>Kolor pędzla kostek; null – przywraca kolor całego pulpitu.</summary>
    public string PedzelKoloru = "#8BA578";
    public const string PaletaKolor = "Pędzel koloru kostki (kolor po prawej)";
    /// <summary>Zmiana kolorów albo zabrudzenia szczelin, z cofaniem.</summary>
    public void UstawSzczeliny(Action<JzhProjekt> zmien) { Zapamietaj(); zmien(P); Zmiana(); }
    public void UstawKolorPulpitu(string hex) { Zapamietaj(); P.KolorPulpitu = hex; Zmiana(); }
    public void UstawKolorKostki(int x, int y, string hex) { Zapamietaj(); P.UstawKolorKostki(x, y, hex); Zmiana(); }

    void PokazWlasciwosci()
    {
        wlasciwosci.Children.Clear();
        var k = Pl.V.Zaznaczona;
        void Naglowek(string t) => wlasciwosci.Children.Add(new TextBlock { Text = t, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 8, 0, 2), TextWrapping = TextWrapping.Wrap });
        void Opis(string t) => wlasciwosci.Children.Add(new TextBlock { Text = t, Foreground = Brushes.DimGray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) });
        if (k == null)
        {
            Naglowek("Właściwości");
            Opis("Zaznacz kostkę (narzędzie Wybór albo prawy przycisk myszy).\n\nLewy przycisk – wstaw kostkę z palety (tory można malować przeciągając).\nR – obróć o 90°, M – odbij lustrzanie (zaznaczoną kostkę albo szablon w palecie).\nDelete – usuń, Ctrl+Z / Ctrl+Y – cofnij / ponów.\n\nKażdy tor należy do odcinka izolowanego (pędzel odcinka). Sygnalizator leży w odcinku przed nim (od strony dojazdu).");
            Naglowek("Kolor całego pulpitu");
            Probki(Rysownik.KoloryKostek, P?.KolorPulpitu, "#RRGGBB, puste – domyślny jasny", "Domyślny", UstawKolorPulpitu);
            Naglowek("Pędzel koloru kostki");
            Opis("Wybierz kolor, potem w palecie narzędzie „Pędzel koloru kostki” i maluj kostki, także puste. „Jak pulpit” – pędzel kasuje własny kolor kostki.");
            Probki(Rysownik.KoloryKostek, PedzelKoloru, "#RRGGBB, puste – jak cały pulpit", "Jak pulpit", v => PedzelKoloru = v);
            if (P == null) return;
            Naglowek("Szczeliny – zgaszona");
            Probki(Rysownik.SzczelinyZgaszone, P.SzczelinaZgaszona, "#RRGGBB, puste – domyślna", "Domyślna", v => UstawSzczeliny(p => p.SzczelinaZgaszona = v));
            Naglowek("Szczeliny – biała (przebieg)");
            Probki(Rysownik.SzczelinyBiale, P.SzczelinaBiala, "#RRGGBB, puste – domyślna", "Domyślna", v => UstawSzczeliny(p => p.SzczelinaBiala = v));
            Naglowek("Szczeliny – czerwona (zajętość)");
            Probki(Rysownik.SzczelinyCzerwone, P.SzczelinaCzerwona, "#RRGGBB, puste – domyślna", "Domyślna", v => UstawSzczeliny(p => p.SzczelinaCzerwona = v));
            Naglowek("Zabrudzenie szczelin");
            var brud = new ComboBox { HorizontalAlignment = HorizontalAlignment.Left, Width = 120 };
            foreach (var t in new[] { "brak", "lekkie", "średnie", "mocne" }) brud.Items.Add(t);
            brud.SelectedIndex = Math.Clamp(P.ZabrudzenieSzczelin, 0, 3);
            brud.SelectionChanged += (s, e) => { if (brud.SelectedIndex != P.ZabrudzenieSzczelin) UstawSzczeliny(p => p.ZabrudzenieSzczelin = brud.SelectedIndex); };
            wlasciwosci.Children.Add(brud);
            Opis("Kolory zapalonych szczelin widać w „Próba na pulpicie”.");
            return;
        }
        Naglowek($"Kostka [{k.X},{k.Y}] – {k.Opis}");

        void Pole(string etykieta, string wartosc, Action<string> ustaw)
        {
            wlasciwosci.Children.Add(new TextBlock { Text = etykieta, Margin = new Thickness(0, 4, 0, 0) });
            var tb = new TextBox { Text = wartosc ?? "" };
            void Zatwierdz()
            {
                var v = tb.Text.Trim();
                if (v == (wartosc ?? "")) return;
                Zapamietaj();
                ustaw(v.Length == 0 ? null : v);
                wartosc = v;
                Zmiana();
            }
            tb.LostFocus += (s, e) => Zatwierdz();
            tb.KeyDown += (s, e) => { if (e.Key == Key.Enter) Zatwierdz(); };
            wlasciwosci.Children.Add(tb);
        }
        void Wybor<T>(string etykieta, IEnumerable<(T Wart, string Opis)> opcje, T biezaca, Action<T> ustaw)
        {
            wlasciwosci.Children.Add(new TextBlock { Text = etykieta, Margin = new Thickness(0, 4, 0, 0) });
            var cb = new ComboBox();
            foreach (var (w, o) in opcje) cb.Items.Add(new ComboBoxItem { Content = o, Tag = w, IsSelected = Equals(w, biezaca) });
            cb.SelectionChanged += (s, e) =>
            {
                if ((cb.SelectedItem as ComboBoxItem)?.Tag is not T w || Equals(w, biezaca)) return;
                Zapamietaj();
                ustaw(w);
                biezaca = w;
                Zmiana();
            };
            wlasciwosci.Children.Add(cb);
        }
        void Flaga(string etykieta, bool wart, Action<bool> ustaw)
        {
            var c = new CheckBox { Content = new TextBlock { Text = etykieta, TextWrapping = TextWrapping.Wrap }, IsChecked = wart, Margin = new Thickness(0, 6, 0, 0) };
            c.Click += (s, e) => { Zapamietaj(); ustaw(c.IsChecked == true); Zmiana(); };
            wlasciwosci.Children.Add(c);
        }

        if (k.MaPrzyciskAdresowy || k.Typ == TypKostki.Koziol) Pole("Nazwa", k.Nazwa, v => ZmienNazwe(k, v));
        if (k.JestTorem) Pole("Odcinek izolowany", k.Odcinek, v => k.Odcinek = v);
        if (k.Typ == TypKostki.Tor && k.Pary.Count == 2) Pole($"Odcinek drugiego toru {k.Pary[1]} (puste – ten sam)", k.Odcinek2, v => k.Odcinek2 = v);
        if (k.Typ == TypKostki.Tor && k.Pary.Count == 1 && k.ParyK().FirstOrDefault() is var (_, koniecB)) Pole($"Drugi odstęp blokady w tej kostce, od strony: {koniecB.Opis()} (puste – jeden odcinek)", k.Odcinek2, v => k.Odcinek2 = v);
        if (k.Typ is TypKostki.Tor or TypKostki.Zwrotnica)
            Wybor("Wolny koniec toru (wykolejnica, żeberko)", k.Punkty().Select(p => (p.ToString(), p.Opis())).Prepend(("", "brak")), k.KoniecToru?.ToString() ?? "",
                v => k.KoniecToru = v == "" ? null : Enum.Parse<Kier>(v));

        // pole z listą nazw z gry (lista: przycisk „Gra…”); można też wpisać ręcznie
        void PoleGry(string etykieta, string wartosc, RodzajGry rodzaj, Action<string> ustaw)
        {
            wlasciwosci.Children.Add(new TextBlock { Text = etykieta, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap });
            var cb = new ComboBox { IsEditable = true, IsTextSearchEnabled = false };
            foreach (var n in NazwyGry.Where(o => o.Rodzaj == rodzaj).Select(o => o.Nazwa).OrderBy(n => n, StringComparer.OrdinalIgnoreCase)) cb.Items.Add(n);
            cb.Text = wartosc ?? "";
            void Zatwierdz()
            {
                var v = cb.Text.Trim();
                if (v == (wartosc ?? "") || !P.Kostki.Contains(k)) return;
                Zapamietaj();
                wartosc = v;
                ustaw(v.Length == 0 ? null : v);
                Zmiana();
            }
            cb.LostKeyboardFocus += (s, e) => { if (!cb.IsKeyboardFocusWithin && !cb.IsDropDownOpen) Zatwierdz(); };
            cb.DropDownClosed += (s, e) => Dispatcher.BeginInvoke(Zatwierdz);
            cb.KeyDown += (s, e) => { if (e.Key == Key.Enter) Zatwierdz(); };
            wlasciwosci.Children.Add(cb);
        }
        if (k.Typ is TypKostki.Zwrotnica or TypKostki.Sygnalizator or TypKostki.Szlak)
            PoleGry(k.Typ == TypKostki.Szlak ? "Obiekt gry – koniec przebiegu (…kps)" : "Obiekt gry SimRail", k.ObiektGry,
                k.Typ switch { TypKostki.Zwrotnica => RodzajGry.Zwrotnica, TypKostki.Sygnalizator => RodzajGry.Sygnalizator, _ => RodzajGry.KoniecSzlaku }, v => k.ObiektGry = v);
        if (k.Typ == TypKostki.Zwrotnica) Flaga("w grze plus i minus odwrotnie niż na pulpicie", k.GraOdwrotnie, v => k.GraOdwrotnie = v);
        if (k.JestTorem && k.Odcinek is { Length: > 0 } odc)
            PoleGry($"Obwody gry odcinka {odc} (kilka – po przecinku)", P.OdcinkiGry != null && P.OdcinkiGry.TryGetValue(odc, out var og) ? og : null, RodzajGry.Obwod,
                v => PrzypisaniaGry.UstawOdcinek(P, odc, v));

        if (k.MiejsceNaPowtarzacz)
            foreach (var kier in k.Punkty())
            {
                Pole($"Powtarzacz sygnalizatora sąsiada, jazda w stronę: {kier.Opis()} (nazwa; puste – brak)", k.Powtarzacz(kier)?.Nazwa, v => { k.UstawPowtarzacz(kier, v); Dispatcher.BeginInvoke(PokazWlasciwosci); });
                if (k.Powtarzacz(kier) is { } pw) PoleGry($"Sygnalizator {pw.Nazwa} w grze SimRail", pw.ObiektGry, RodzajGry.Sygnalizator, v => pw.ObiektGry = v);
            }

        switch (k.Typ)
        {
            case TypKostki.Sygnalizator:
                Wybor("Rodzaj (moduł)", new[] { (RodzajSyg.SemaforWjazdowy, "semafor wjazdowy (HSLF)"), (RodzajSyg.SemaforWyjazdowy, "semafor wyjazdowy / drogowskazowy (HSL)"), (RodzajSyg.TarczaManewrowa, "tarcza manewrowa (DSL)") }, k.Rodzaj, v => k.Rodzaj = v);
                Wybor("Dotyczy jazdy w stronę", k.Punkty().Select(p => (p, p.Opis())), k.Kierunek, v => k.Kierunek = v);
                if (k.JestSemaforem)
                {
                    Flaga("sygnał manewrowy na semaforze", k.Manewrowy, v => k.Manewrowy = v);
                    Flaga("wskaźnik W24 (sygnał zastępczy NSz)", k.W24, v => k.W24 = v);
                }
                Opis("Sygnalizator należy do odcinka po stronie dojazdu. Lampka powtarzacza stoi po prawej stronie toru w kierunku jazdy.");
                break;
            case TypKostki.Zwrotnica:
                Flaga("wariant zasadniczy: minus (gdy tablica „Przebiegi…” nie stanowi inaczej)", k.ZasadniczoMinus, v => k.ZasadniczoMinus = v);
                var b = new Button { Content = "Zamień plus ↔ minus", Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 2, 6, 2) };
                b.Click += (s, e) => { Zapamietaj(); (k.Plus, k.Minus) = (k.Minus, k.Plus); if (k.Nazwa != null) P.ZmienZwrotniceWariantow(k.Nazwa, k.Nazwa, true); Zmiana(); };
                wlasciwosci.Children.Add(b);
                Pole("Sprzężona ze zwrotnicą (numer; wpis także u drugiej)", k.Sprzezona, v =>
                {
                    var stara = P.Kostki.FirstOrDefault(o => o.Typ == TypKostki.Zwrotnica && o != k && string.Equals(o.Nazwa, k.Sprzezona, StringComparison.OrdinalIgnoreCase));
                    if (stara != null && string.Equals(stara.Sprzezona, k.Nazwa, StringComparison.OrdinalIgnoreCase)) { stara.Sprzezona = null; stara.SprzezonaOdwrotnie = false; }
                    k.Sprzezona = string.IsNullOrWhiteSpace(v) ? null : v.Trim();
                    var q = P.Kostki.FirstOrDefault(o => o.Typ == TypKostki.Zwrotnica && o != k && string.Equals(o.Nazwa, k.Sprzezona, StringComparison.OrdinalIgnoreCase));
                    if (q != null) { q.Sprzezona = k.Nazwa; q.SprzezonaOdwrotnie = k.SprzezonaOdwrotnie; }
                });
                if (!string.IsNullOrWhiteSpace(k.Sprzezona))
                    Flaga("sprzężona w położeniu przeciwnym (ta „+” – tamta „−”)", k.SprzezonaOdwrotnie, v =>
                    {
                        k.SprzezonaOdwrotnie = v;
                        if (P.Kostki.FirstOrDefault(o => o.Typ == TypKostki.Zwrotnica && o != k && string.Equals(o.Nazwa, k.Sprzezona, StringComparison.OrdinalIgnoreCase)) is { } q) q.SprzezonaOdwrotnie = v;
                    });
                Opis($"Ostrze: {k.Wsp.Opis()}, plus: {k.Plus.Opis()}, minus: {k.Minus.Opis()}. Wariant zasadniczy wybierany jest, gdy przebieg może prowadzić przez obie nogi; inny wariant – zwrotnicą zamkniętą rozkazem STOP.");
                break;
            case TypKostki.Szlak:
                Wybor("Wyjazd na szlak w stronę", k.Punkty().Select(p => (p, p.Opis())), k.Kierunek, v => k.Kierunek = v);
                Pole("Kierunek szlaku (podpis, np. stacja sąsiednia)", k.Tekst, v => k.Tekst = v);
                Opis("Przycisk szlaku kończy przebieg wyjazdowy (Zcz na tym przycisku).");
                Opis($"Blokada: {FunkcjeBlokady.Opis(P.BlokadaDla(k.Nazwa)?.Typ ?? TypBlokady.Brak)}. Zmiana – przycisk „Blokady…” u góry.");
                break;
            case TypKostki.Koziol:
                Wybor("Kozioł od strony", k.Punkty().Select(p => (p, p.Opis())), k.Kierunek, v => k.Kierunek = v);
                Flaga("przycisk adresowy (koniec przebiegu manewrowego)", k.PrzyciskAdresowy, v => k.PrzyciskAdresowy = v);
                break;
            case TypKostki.Przycisk:
                Wybor("Rozkaz", Rozkazy.Przyciski.Select(r => (r.Kod, $"{Rozkazy.Napis(r.Kod)} – {r.Opis}")), k.Rozkaz, v => k.Rozkaz = v);
                break;
            case TypKostki.Lampa:
                Wybor("Funkcja", Rozkazy.Lampy.Select(r => (r.Kod, r.Opis)), k.Rozkaz, v => k.Rozkaz = v);
                Pole("Podpis (puste – domyślny)", k.Tekst, v => k.Tekst = v);
                break;
            case TypKostki.PrzyciskBlokady:
            case TypKostki.LampkaBlokady:
            case TypKostki.StrzalkiBlokady:
            {
                Wybor("Szlak", (P.Blokady ?? new()).Select(b => (b.Szlak, $"{b.Szlak} – {b.Typ}")).Prepend(("", "— wybierz —")), k.Szlak ?? "", v => { k.Szlak = v == "" ? null : v; szlakBlokady = k.Szlak; });
                var typ = P.BlokadaDla(k.Szlak)?.Typ;
                if (k.Typ == TypKostki.StrzalkiBlokady)
                {
                    Wybor("Szlak leży w stronę", k.Punkty().Select(p => (p, p.Opis())), k.Kierunek, v => k.Kierunek = v);
                    Flaga("przycisk adresowy szlaku między strzałkami", k.PrzyciskAdresowy, v => k.PrzyciskAdresowy = v);
                    Pole("Podpis nad torem", k.Tekst, v => k.Tekst = v);
                    Opis("Typ C: trzy szczeliny bloków – Po nad torem, Poz w torze, Ko pod torem. Eap i blokady samoczynne: strzałki na szlak i ze szlaku; Eap bez przycisku – między nimi szczelina Pwl.");
                    break;
                }
                bool prz = k.Typ == TypKostki.PrzyciskBlokady;
                var wszystkie = prz ? FunkcjeBlokady.Przyciski : FunkcjeBlokady.Lampki;
                var dobre = typ == null ? null : prz ? FunkcjeBlokady.DlaTypu(typ.Value) : FunkcjeBlokady.LampkiTypu(typ.Value);
                Wybor("Funkcja", wszystkie.Where(f => dobre == null || dobre.Contains(f.Kod) || f.Kod == k.Rozkaz).Select(f => (f.Kod, $"{Rozkazy.Napis(f.Kod)} – {f.Opis}")), k.Rozkaz, v => k.Rozkaz = v);
                if (prz) Flaga("lampka obok przycisku", k.ZLampka, v => k.ZLampka = v); else Flaga("szczelina zamiast lampki", k.Szczelina, v => k.Szczelina = v);
                Pole("Podpis (puste – funkcja i szlak)", k.Tekst, v => k.Tekst = v);
                break;
            }
            case TypKostki.Licznik:
                Wybor("Licznik", Rozkazy.Liczniki.Select(r => (r.Kod, r.Opis)), k.Rozkaz, v => k.Rozkaz = v);
                if (k.Rozkaz == Rozkazy.Sz) Pole("Semafor (licznik jednego semafora; puste – wszystkie)", k.Nazwa, v => k.Nazwa = v);
                if (FunkcjeBlokady.ZLicznikiem.Contains(k.Rozkaz)) Pole("Szlak", k.Nazwa, v => k.Nazwa = v);
                Pole("Podpis (puste – domyślny)", k.Tekst, v => k.Tekst = v);
                break;
            case TypKostki.Napis:
                Pole("Tekst", k.Tekst, v => k.Tekst = v);
                break;
            case TypKostki.Peron:
                Pole("Podpis", k.Tekst, v => k.Tekst = v);
                Pole("Szerokość (kostek)", k.Szerokosc.ToString(), v => k.Szerokosc = int.TryParse(v, out var n) ? Math.Clamp(n, 1, 100) : 1);
                break;
            case TypKostki.Amperomierz:
                Pole("Bok (kostek)", k.Szerokosc.ToString(), v => k.Szerokosc = int.TryParse(v, out var n) ? Math.Clamp(n, 1, 6) : 2);
                Pole("Podpis (puste – bez podpisu)", k.Tekst, v => k.Tekst = v);
                Opis("Prąd nastawczy zwrotnic: wychyla się, gdy pracuje napęd, po przełożeniu wraca na 0. Kostka to lewe górne pole.");
                break;
            case TypKostki.Rejon:
                Pole("Zwrotnice w rejonie (np. 3, 4)", k.RejonZwrotnice == null ? null : string.Join(", ", k.RejonZwrotnice), v => k.RejonZwrotnice = Lista(v));
                Pole("Zwrotnice graniczne w położeniu ochronnym (np. 5+, 1-)", k.RejonOchrona == null ? null : string.Join(", ", k.RejonOchrona), v => k.RejonOchrona = Lista(v));
                Opis("Przekazanie rejonu do obsługi lokalnej: przycisk rejonu + Ln (zwrotnice graniczne muszą stać w położeniu ochronnym i zostają w nim utwierdzone), odwołanie: przycisk rejonu + Zw. Lampka żółta – rejon w obsłudze lokalnej.");
                break;
            case TypKostki.Tor:
                Pole("Podpis nad torem (numer toru, nazwa odcinka)", k.Tekst, v => k.Tekst = v);
                Opis("Tor: " + string.Join(", ", k.ParyK().Select(p => $"{p.A}–{p.B}")) + ".");
                break;
        }
        if (k.MaPrzycisk) KolorPrzycisku(k);
        wlasciwosci.Children.Add(new TextBlock { Text = "Kolor kostki", Margin = new Thickness(0, 8, 0, 2) });
        Probki(Rysownik.KoloryKostek, P.KolorKostki(k.X, k.Y), "#RRGGBB, puste – jak cały pulpit", "Jak pulpit", v => UstawKolorKostki(k.X, k.Y, v));
        if (k.JestTorem)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            Button B(string t, Action a) { var b = new Button { Content = t, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(6, 2, 6, 2) }; b.Click += (s, e) => a(); sp.Children.Add(b); return b; }
            B("Obróć (R)", () => Przeksztalc(Kierunki.Obrot));
            B("Odbij (M)", () => Przeksztalc(Kierunki.Odbicie));
            wlasciwosci.Children.Add(sp);
        }
        var usun = new Button { Content = "Usuń kostkę (Delete)", Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 2, 6, 2) };
        usun.Click += (s, e) => { Zapamietaj(); P.Kostki.Remove(k); Zaznacz(null); Zmiana(); };
        wlasciwosci.Children.Add(usun);
    }
}
