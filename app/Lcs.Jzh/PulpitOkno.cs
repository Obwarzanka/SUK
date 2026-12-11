using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Lcs.Jzh;

/// <summary>
/// Okno pulpitu JZH-111 do pracy: przyciski adresowe na kostkach, przyciski rozkazu w grupie, dziennik komunikatów,
/// instruktor pod prawym przyciskiem myszy (zajętości, usterki, pociąg przed sygnalizatorem).
/// Obsługa myszą: przycisk adresowy zostaje „wciśnięty” (jak trzymany), drugi adres – koniec przebiegu, potem przycisk rozkazu.
/// </summary>
public sealed class PulpitOkno : Window
{
    public JzhProjekt P { get; private set; }
    public Zaleznosci Z { get; private set; }
    public readonly Plotno Pl = new();
    public string Sciezka { get; private set; }
    readonly ListBox dziennik = new() { Height = 120, FontFamily = new FontFamily("Consolas"), FontSize = 12 };
    readonly TextBlock stan = new() { Margin = new Thickness(8, 2, 8, 2), FontSize = 13 };
    readonly ComboBox tempo = new() { Width = 70, Margin = new Thickness(4, 0, 8, 0) };
    readonly DispatcherTimer zegar = new() { Interval = TimeSpan.FromMilliseconds(50) };
    readonly Stopwatch czas = Stopwatch.StartNew();
    double ostatni;
    Kostka adres1, adres2;
    double adresOd;
    string trzymany;
    double rozkazDo;
    /// <summary>Testy: bez okien dialogowych, czas sterowany z zewnątrz.</summary>
    public bool BezZegara;

    public PulpitOkno(JzhProjekt p, string sciezka)
    {
        Title = "Pulpit JZH-111";
        Width = 1400; Height = 820;
        Background = Rysownik.Rama;
        Pl.S = 40;
        foreach (var t in new[] { "×1", "×5", "×20" }) tempo.Items.Add(t);
        tempo.SelectedIndex = 0;

        var pasek = new WrapPanel { Margin = new Thickness(4), Background = Brushes.WhiteSmoke };
        Button Btn(string t, Action a, string tip = null)
        {
            var b = new Button { Content = t, Margin = new Thickness(2), Padding = new Thickness(8, 2, 8, 2), ToolTip = tip };
            b.Click += (s, e) => a();
            pasek.Children.Add(b);
            return b;
        }
        Btn("Otwórz…", Otworz, "Wczytaj zobrazowanie (*.jzh.json)");
        Btn("Od nowa", () => Zaladuj(P, Sciezka), "Stan zasadniczy: bez przebiegów, zajętości i usterek");
        Btn("Zwolnij przyciski (Esc)", ZwolnijAdresy);
        Btn("−", () => Pl.Skala(Pl.S - 4), "Pomniejsz (Ctrl + kółko)");
        Btn("+", () => Pl.Skala(Pl.S + 4), "Powiększ (Ctrl + kółko)");
        pasek.Children.Add(new TextBlock { Text = "  Czas:", VerticalAlignment = VerticalAlignment.Center });
        pasek.Children.Add(tempo);
        Btn("Zrzut PNG…", ZrzutPng);
        pasek.Children.Add(new TextBlock
        {
            Text = "Przebieg: przycisk sygnalizatora początkowego → końcowego → P / M.   Zwrotnica: przycisk zwrotnicy → + / −.   Sz: trzymać.   Prawy przycisk myszy: instruktor.",
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), Foreground = Brushes.DimGray
        });

        var sv = new ScrollViewer
        {
            Content = Pl, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Background = Rysownik.Rama, Padding = new Thickness(10)
        };
        var dol = new DockPanel { Background = Brushes.WhiteSmoke };
        DockPanel.SetDock(stan, Dock.Top);
        dol.Children.Add(stan);
        dol.Children.Add(dziennik);

        var dp = new DockPanel();
        DockPanel.SetDock(pasek, Dock.Top);
        DockPanel.SetDock(dol, Dock.Bottom);
        dp.Children.Add(pasek);
        dp.Children.Add(dol);
        dp.Children.Add(sv);
        Content = dp;

        Pl.MouseLeftButtonDown += LewyWcisniety;
        Pl.MouseLeftButtonUp += (s, e) => PuscRozkaz();
        Pl.LostMouseCapture += (s, e) => PuscRozkaz();
        Pl.MouseRightButtonUp += Instruktor;
        PreviewMouseWheel += (s, e) =>
        {
            if (Keyboard.Modifiers != ModifierKeys.Control) return;
            Pl.Skala(Pl.S + (e.Delta > 0 ? 3 : -3));
            e.Handled = true;
        };
        KeyDown += (s, e) => { if (e.Key == Key.Escape) ZwolnijAdresy(); };
        zegar.Tick += (s, e) => Krok();
        Loaded += (s, e) => { if (!BezZegara) zegar.Start(); };
        Closed += (s, e) => zegar.Stop();

        Zaladuj(p, sciezka);
    }

    public void Zaladuj(JzhProjekt p, string sciezka)
    {
        P = p;
        Sciezka = sciezka;
        Z = new Zaleznosci(p);
        Z.NowyKomunikat += m =>
        {
            var it = new ListBoxItem { Content = $"{Zegarek(m.Czas)}  {m.Tekst}", Foreground = m.Alarm ? Brushes.Firebrick : Brushes.Black };
            dziennik.Items.Insert(0, it);
            if (dziennik.Items.Count > 300) dziennik.Items.RemoveAt(dziennik.Items.Count - 1);
        };
        dziennik.Items.Clear();
        Pl.P = p;
        Pl.Z = Z;
        ZwolnijAdresy();
        Pl.InvalidateMeasure();
        Pl.InvalidateVisual();
        Title = $"Pulpit JZH-111 – {p.Nazwa}" + (sciezka != null ? $" ({Path.GetFileName(sciezka)})" : "");
        var bledy = new Uklad(p).Sprawdz().Where(t => t.StartsWith("błąd")).ToList();
        if (bledy.Count > 0)
            dziennik.Items.Insert(0, new ListBoxItem { Content = $"Zobrazowanie ma {bledy.Count} błędów (EdytorJZH → Sprawdź), np. {bledy[0]}", Foreground = Brushes.Firebrick });
        Odswiez();
    }

    static string Zegarek(double s) => TimeSpan.FromSeconds(s).ToString(@"hh\:mm\:ss");

    void Otworz()
    {
        var d = new OpenFileDialog { Filter = "Pulpit JZH-111 (*.jzh.json)|*.jzh.json|JSON (*.json)|*.json" };
        if (d.ShowDialog(this) != true) return;
        try { Zaladuj(JzhProjekt.Wczytaj(d.FileName), d.FileName); }
        catch (Exception ex) { MessageBox.Show(this, "Nie można wczytać pliku:\n" + ex.Message, "Pulpit JZH-111"); }
    }

    void ZrzutPng()
    {
        var d = new SaveFileDialog { Filter = "PNG (*.png)|*.png", FileName = "pulpit_jzh.png" };
        if (d.ShowDialog(this) == true) Pl.ZapiszPng(d.FileName);
    }

    double Tempo => tempo.SelectedIndex switch { 1 => 5, 2 => 20, _ => 1 };

    void Krok()
    {
        double t = czas.Elapsed.TotalSeconds, dt = Math.Min(0.5, t - ostatni);
        ostatni = t;
        Z.Tick(dt * Tempo);
        Pl.V.Faza = t % 1.0 < 0.5;
        if (adres1 != null && t - adresOd > 15) ZwolnijAdresy();
        if (trzymany == null && Pl.V.Rozkaz != null && t > rozkazDo) Pl.V.Rozkaz = null;
        Odswiez();
    }

    public void Odswiez()
    {
        Pl.InvalidateVisual();
        var wc = adres1 == null ? "—" : adres1.Opis + (adres2 != null ? " → " + adres2.Opis : "");
        var prz = Z.Przebiegi.Count == 0 ? "brak" : string.Join(";  ", Z.Przebiegi.Select(r => r.Opis + (r.Stan == StanPrzebiegu.Nastawianie ? " (nastawianie)" : r.Zcz >= 0 ? $" (Zcz {r.Zcz:0} s)" : r.Samoczynny ? " (S)" : "")));
        stan.Text = $"Czas {Zegarek(Z.Teraz)}     Wciśnięte: {wc}     Przebiegi: {prz}";
    }

    // ───────── obsługa myszą ─────────

    void LewyWcisniety(object s, MouseButtonEventArgs e)
    {
        var (x, y) = Pl.Komorka(e.GetPosition(Pl));
        var k = P.At(x, y);
        if (k == null) return;
        if (k.MaPrzyciskAdresowy) Adres(k);
        else if (k.Typ == TypKostki.Przycisk)
        {
            if (k.Rozkaz is Rozkazy.Sz or Rozkazy.NSz) Pl.CaptureMouse();
            Rozkaz(k.Rozkaz);
        }
        Odswiez();
    }

    /// <summary>Przycisk adresowy: pierwszy – obiekt / początek, drugi – koniec przebiegu; ponowne kliknięcie pierwszego zwalnia.</summary>
    public void Adres(Kostka k)
    {
        if (adres1 == k) { ZwolnijAdresy(); return; }
        if (adres1 == null) adres1 = k;
        else adres2 = k;
        adresOd = czas.Elapsed.TotalSeconds;
        Pl.V.Wcisniete.Clear();
        Pl.V.Wcisniete.Add(adres1);
        if (adres2 != null) Pl.V.Wcisniete.Add(adres2);
    }

    public void ZwolnijAdresy()
    {
        adres1 = adres2 = null;
        Pl.V.Wcisniete.Clear();
    }

    /// <summary>Przycisk rozkazu (z wciśniętymi adresami).</summary>
    public string Rozkaz(string r)
    {
        if (r == Rozkazy.PZ)
        {
            Pl.V.Podswietlenie = !Pl.V.Podswietlenie;
            return null;
        }
        Pl.V.Rozkaz = r;
        rozkazDo = czas.Elapsed.TotalSeconds + 0.3;
        if (r is Rozkazy.Sz or Rozkazy.NSz)
        {
            trzymany = r;
            return Z.Wykonaj(r, adres1);
        }
        var msg = Z.Wykonaj(r, adres1, adres2);
        if (r == Rozkazy.IZ) adres2 = null; // adres zwrotnicy dalej trzymany – teraz + albo −
        else ZwolnijAdresy();
        return msg;
    }

    public void PuscRozkaz()
    {
        if (trzymany == null) return;
        trzymany = null;
        Pl.V.Rozkaz = null;
        Z.SzWylacz();
        ZwolnijAdresy();
        if (Pl.IsMouseCaptured) Pl.ReleaseMouseCapture();
        Odswiez();
    }

    // ───────── instruktor ─────────

    void Instruktor(object s, MouseButtonEventArgs e)
    {
        var (x, y) = Pl.Komorka(e.GetPosition(Pl));
        var k = P.At(x, y);
        var menu = new ContextMenu();
        void Poz(string t, Action a, bool wlaczona = true)
        {
            var mi = new MenuItem { Header = t, IsEnabled = wlaczona };
            mi.Click += (o, ev) => { a(); Odswiez(); };
            menu.Items.Add(mi);
        }
        menu.Items.Add(new MenuItem { Header = "Instruktor" + (k != null && k.JestTorem ? $" – {k.Opis}" : ""), IsEnabled = false, FontWeight = FontWeights.Bold });
        var o = Z.Odc(k);
        if (o != null) Poz(o.Zajety ? $"Zwolnij odcinek {o.Nazwa}" : $"Zajmij odcinek {o.Nazwa}", () => Z.UstawZajetosc(o, !o.Zajety));
        if (k?.Typ == TypKostki.Zwrotnica)
        {
            var zw = Z.Zwrotnice[k];
            Poz("Rozpruj zwrotnicę", () => Z.Rozpruj(zw), !zw.Rozpruta);
            Poz("Doprowadź iglice (po rozpruciu)", () => Z.DoprowadzIglice(zw), zw.Rozpruta && !zw.IglicePrzywrocone);
            Poz(zw.BrakKontroli ? "Przywróć kontrolę położenia" : "Usterka: brak kontroli położenia", () => Z.UstawBrakKontroli(zw, !zw.BrakKontroli));
            Poz(zw.Uziemienie ? "Usuń zwarcie doziemne" : "Usterka: zwarcie doziemne", () => Z.UstawUziemienie(zw, !zw.Uziemienie));
        }
        if (k?.Typ == TypKostki.Sygnalizator)
        {
            var sg = Z.Sygnalizatory[k];
            Poz(sg.ZarowkaStoj ? "Wymień żarówkę światła Stój" : "Usterka: przepalona żarówka światła Stój", () => Z.UstawZarowke(sg, !sg.ZarowkaStoj));
            Poz($"Pociąg / manewr przed {k.Nazwa} (rusza na sygnał zezwalający)", () => Z.PociagPrzed(k));
        }
        menu.Items.Add(new Separator());
        Poz("Usuń pociągi instruktora", () => Z.Pociagi.Clear(), Z.Pociagi.Count > 0);
        Poz("Zwolnij wszystkie odcinki", () => { foreach (var od in Z.Odcinki.Values) od.Zajety = false; });
        menu.IsOpen = true;
        e.Handled = true;
    }
}
