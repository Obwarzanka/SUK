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
        Paleta.SelectionChanged += (s, e) => { Pl.Podglad = null; Pl.InvalidateVisual(); };

        var sv = new ScrollViewer { Content = Pl, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Background = Rysownik.Rama, Padding = new Thickness(10) };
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
        Pl.MouseRightButtonDown += (s, e) => { var (x, y) = Pl.Komorka(e.GetPosition(Pl)); Zaznacz(P.At(x, y)); };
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

    void BudujPalete()
    {
        var lista = new List<Szablon>
        {
            new() { Grupa = "Narzędzia", Nazwa = "Wybór (zaznacz kostkę)", Narzedzie = "wybor" },
            new() { Grupa = "Narzędzia", Nazwa = "Gumka", Narzedzie = "gumka" },
            new() { Grupa = "Narzędzia", Nazwa = "Pędzel odcinka (pole u góry)", Narzedzie = "odcinek" },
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
        lista.Add(new() { Grupa = "Lampki i liczniki", Nazwa = "Napis", Wzor = new Kostka { Typ = TypKostki.Napis, Tekst = "napis" } });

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
            if (s.Wzor != null) Rysownik.RysujKostke(dc, s.Wzor.Kopia(), null, new StanWidoku(), 28);
            else
            {
                dc.DrawRectangle(Rysownik.KostkaTlo, new Pen(Rysownik.KostkaCiemna, 1), new Rect(1, 1, 26, 26));
                var t = s.Narzedzie switch { "gumka" => "✕", "odcinek" => "▭", _ => "➚" };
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
        nazwaStacji.Text = p.Nazwa;
        kolumny.Text = p.Kolumny.ToString();
        wiersze.Text = p.Wiersze.ToString();
        cofnij.Clear();
        ponow.Clear();
        zmieniony = false;
        Pl.InvalidateMeasure();
        Odswiez();
        Sprawdz(false);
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
    }

    void Przywroc(string json)
    {
        var zazn = Pl.V.Zaznaczona;
        P = JzhProjekt.ZJson(json);
        Pl.P = P;
        Pl.V.Zaznaczona = zazn == null ? null : P.At(zazn.X, zazn.Y);
        nazwaStacji.Text = P.Nazwa;
        kolumny.Text = P.Kolumny.ToString();
        wiersze.Text = P.Wiersze.ToString();
        zmieniony = true;
        Pl.InvalidateMeasure();
        Odswiez();
        PokazWlasciwosci();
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
        stan.Text = (z != null ? $"Zaznaczona: [{z.X},{z.Y}] {z.Opis}     " : "") + $"Kostek: {P.Kostki.Count}     {Komunikat}";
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
        if (maluje && Mouse.LeftButton == MouseButtonState.Pressed && ostatniaKomorka != c && (sz?.Narzedzie is "gumka" or "odcinek" || sz?.Wzor?.Typ == TypKostki.Tor))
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
        if (sz == null || sz.Narzedzie == "wybor") { Zaznacz(stara); return; }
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
        }
        if (k.JestTorem && string.IsNullOrEmpty(k.Odcinek)) k.Odcinek = OdcinekSasiada(k);
        if (k.MaPrzyciskAdresowy && string.IsNullOrEmpty(k.Nazwa) && k.Typ == TypKostki.Zwrotnica) k.Nazwa = NastepnyNumer();
        P.Ustaw(k);
        Zmiana();
        if (pierwszy) Zaznacz(k);
    }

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

        if (k.MaPrzyciskAdresowy || k.Typ == TypKostki.Koziol) Pole("Nazwa", k.Nazwa, v => k.Nazwa = v);
        if (k.JestTorem) Pole("Odcinek izolowany", k.Odcinek, v => k.Odcinek = v);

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
                Flaga("wariant zasadniczy: minus (przy kilku drogach przebiegu)", k.ZasadniczoMinus, v => k.ZasadniczoMinus = v);
                var b = new Button { Content = "Zamień plus ↔ minus", Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 2, 6, 2) };
                b.Click += (s, e) => { Zapamietaj(); (k.Plus, k.Minus) = (k.Minus, k.Plus); Zmiana(); };
                wlasciwosci.Children.Add(b);
                Opis($"Ostrze: {k.Wsp.Opis()}, plus: {k.Plus.Opis()}, minus: {k.Minus.Opis()}. Wariant zasadniczy wybierany jest, gdy przebieg może prowadzić przez obie nogi; inny wariant – zwrotnicą zamkniętą rozkazem STOP.");
                break;
            case TypKostki.Szlak:
                Wybor("Wyjazd na szlak w stronę", k.Punkty().Select(p => (p, p.Opis())), k.Kierunek, v => k.Kierunek = v);
                Opis("Przycisk szlaku kończy przebieg wyjazdowy (Zcz na tym przycisku).");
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
            case TypKostki.Licznik:
                Wybor("Licznik", Rozkazy.Liczniki.Select(r => (r.Kod, r.Opis)), k.Rozkaz, v => k.Rozkaz = v);
                Pole("Podpis (puste – domyślny)", k.Tekst, v => k.Tekst = v);
                break;
            case TypKostki.Napis:
                Pole("Tekst", k.Tekst, v => k.Tekst = v);
                break;
            case TypKostki.Tor:
                Opis("Tor: " + string.Join(", ", k.ParyK().Select(p => $"{p.A}–{p.B}")) + ".");
                break;
        }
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
