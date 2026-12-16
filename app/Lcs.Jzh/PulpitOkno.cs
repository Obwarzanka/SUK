// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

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
    readonly TextBlock stan = new() { Margin = new Thickness(8, 2, 8, 2), FontSize = 13, TextWrapping = TextWrapping.Wrap };
    readonly ComboBox tempo = new() { Width = 70, Margin = new Thickness(4, 0, 8, 0) };
    readonly DispatcherTimer zegar = new() { Interval = TimeSpan.FromMilliseconds(50) };
    readonly Stopwatch czas = Stopwatch.StartNew();
    double ostatni;
    Kostka adres1, adres2;
    double adresOd;
    string trzymany;
    double rozkazDo;
    readonly CheckBox dzwonek = new() { Content = "Dzwonek", IsChecked = true, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0), ToolTip = "Dzwonek blokady: żądanie kierunku, zmiana stanu bloków" };
    double dzwonilO = -10;
    /// <summary>Testy: bez okien dialogowych, czas sterowany z zewnątrz.</summary>
    public bool BezZegara;

    public PulpitOkno(JzhProjekt p, string sciezka)
    {
        Title = "Pulpit JZH-111";
        Width = 1400; Height = 820;
        Background = Rysownik.Otoczenie;
        Pl.S = DomyslnaKostka;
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
        Btn("Moduły", () => PokazModuly(), "Schemat modułów JZH-111 i ich działanie na bieżąco");
        Btn("Gra", PrzelaczGre, "Połączenie z grą SimRail przez mod SimRailMost (zależności liczy pulpit JZH)");
        Btn("Sekcje w grze…", SekcjeWGrze, "Zwalnianie odcinkowe za pociągiem także w grze – tylko własny serwer albo gra jednoosobowa");
        pasek.Children.Add(dzwonek);
        pasek.Children.Add(new TextBlock
        {
            Text = "Przebieg: przycisk sygnalizatora początkowego → końcowego → P / M.   Zwrotnica: przycisk zwrotnicy → + / −.   Rejon: Rm → Ln / Zw.   Sz: trzymać.   Blokada: przycisk własny (Po, Ko…) albo szlak → Wbl / Pzk / Zwbl.   Prawy przycisk myszy: instruktor.",
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), Foreground = Brushes.DimGray
        });

        var sv = new ScrollViewer
        {
            Content = Pl, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Background = Rysownik.Otoczenie, Padding = new Thickness(10)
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
        SourceInitialized += (s, e) =>
        {
            if (BezZegara) return;
            WindowState = WindowState.Maximized;
            if (ZapamietanaKostka() is { } k) Pl.Skala(k);
        };
        Loaded += (s, e) => { if (!BezZegara) zegar.Start(); };
        Closed += (s, e) => { zegar.Stop(); ZapamietajKostke(); gra?.Dispose(); most?.Dispose(); };

        Zaladuj(p, sciezka);
    }

    /// <summary>Bok kostki w pikselach przy pierwszym uruchomieniu; potem obowiązuje powiększenie z ostatniego zamknięcia.</summary>
    const double DomyslnaKostka = 56;
    static string PlikWidoku => Path.Combine(AppContext.BaseDirectory, "widok_pulpitu.txt");

    static double? ZapamietanaKostka()
    {
        try { return File.Exists(PlikWidoku) && int.TryParse(File.ReadAllText(PlikWidoku), out int k) ? k : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    void ZapamietajKostke()
    {
        if (BezZegara) return;
        try { File.WriteAllText(PlikWidoku, $"{(int)Pl.S}"); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    ModulyOkno moduly;

    /// <summary>Okno podglądu modułów (jedno na pulpit).</summary>
    public ModulyOkno PokazModuly()
    {
        if (moduly == null)
        {
            moduly = new ModulyOkno();
            if (IsVisible) moduly.Owner = this;
            if (BezZegara) { moduly.WindowStartupLocation = WindowStartupLocation.Manual; moduly.Left = -20000; moduly.ShowActivated = false; moduly.ShowInTaskbar = false; }
            moduly.Closed += (s, e) => moduly = null;
            moduly.Ustaw(P, Z);
            moduly.Show();
        }
        if (moduly.WindowState == WindowState.Minimized) moduly.WindowState = WindowState.Normal;
        if (!BezZegara) moduly.Activate();
        Odswiez();
        return moduly;
    }

    MostGry most;
    PolaczenieGry gra;

    static string PlikPrzebiegow => Path.Combine(AppContext.BaseDirectory, "przebiegi_gry.json");
    static string PlikDziennika => Path.Combine(AppContext.BaseDirectory, "dziennik_pulpitu.log");

    /// <summary>Komunikaty pulpitu także do pliku – do sprawdzenia, co się działo; bez połączenia z grą z dopiskiem „[bez gry]”.</summary>
    void DoPliku(Komunikat m)
    {
        if (BezZegara) return;
        try
        {
            if (File.Exists(PlikDziennika) && new FileInfo(PlikDziennika).Length > 2_000_000) File.Move(PlikDziennika, PlikDziennika + ".stary", true);
            File.AppendAllText(PlikDziennika, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {(m.Alarm ? "!" : " ")} {(most == null ? "[bez gry] " : "")}{m.Tekst}{Environment.NewLine}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Stacja przypisana do gry – bez połączenia pasek stanu przypomina, że rozkazy do niej nie idą.</summary>
    bool MaObiektyGry => P?.Kostki.Any(k => k.ObiektGry != null) == true;

    void PrzelaczGre()
    {
        if (most != null) { gra?.Dispose(); gra = null; most.Dispose(); most = null; Z.Komunikuj("Gra: rozłączono."); Odswiez(); return; }
        try { most = new MostGry(); most.Start(); }
        catch (Exception ex) { most = null; MessageBox.Show(this, "Nie można nasłuchiwać stanów gry (UDP 47130):\n" + ex.Message, "Pulpit JZH-111"); return; }
        gra = new PolaczenieGry(Z, most) { PlikPrzebiegow = PlikPrzebiegow };
        Z.Komunikuj("Gra: połączenie przez mod SimRailMost – czekam na dane.");
        Odswiez();
    }

    /// <summary>Typ nastawnicy posterunku w SRK własnego serwera: zwalnianie odcinkowe albo powrót do typu Domino.</summary>
    void SekcjeWGrze()
    {
        var adres = new TextBox { Text = TypSrk.ZapamietanyAdres(), Margin = new Thickness(0, 2, 0, 8) };
        var post = new TextBox { Text = most?.Stacja is { Length: > 0 } st ? st : P.Nazwa, Margin = new Thickness(0, 2, 0, 8) };
        var wynik = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
        var wlacz = new Button { Content = "Włącz zwalnianie odcinkowe", Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 6, 0) };
        var cofnij = new Button { Content = "Przywróć Domino", Padding = new Thickness(8, 3, 8, 3) };
        var przyciski = new StackPanel { Orientation = Orientation.Horizontal };
        przyciski.Children.Add(wlacz); przyciski.Children.Add(cofnij);
        var sp = new StackPanel { Margin = new Thickness(12) };
        sp.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8),
            Text = "Tylko własny serwer (SimRailLAN) albo gra jednoosobowa z otwartym portem SRK. Zmiana dotyczy całego posterunku, dla wszystkich graczy. " +
                   "Włączaj po wejściu na posterunek i przed nastawieniem przebiegów – pulpit Domino gry przy wejściu ustawia swój typ od nowa."
        });
        sp.Children.Add(new TextBlock { Text = "Adres serwera SRK:" }); sp.Children.Add(adres);
        sp.Children.Add(new TextBlock { Text = "Posterunek w grze:" }); sp.Children.Add(post);
        sp.Children.Add(przyciski); sp.Children.Add(wynik);
        var okno = new Window { Title = "Zwalnianie odcinkowe w grze", Content = sp, Width = 460, SizeToContent = SizeToContent.Height, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize };
        async void Wyslij(string typ, string opis)
        {
            string a = TypSrk.PelnyAdres(adres.Text), p = post.Text.Trim();
            wlacz.IsEnabled = cofnij.IsEnabled = false;
            wynik.Text = "Łączę z serwerem SRK…";
            var (ok, msg) = await Task.Run(() => TypSrk.Ustaw(a, p, typ));
            if (ok) TypSrk.Zapamietaj(a);
            wynik.Text = $"{opis}: {msg}.";
            Z.Komunikuj($"Gra, posterunek {p} – {opis}: {msg}.", !ok);
            wlacz.IsEnabled = cofnij.IsEnabled = true;
        }
        wlacz.Click += (s, e) => Wyslij(TypSrk.Odcinkowe, "zwalnianie odcinkowe");
        cofnij.Click += (s, e) => Wyslij(TypSrk.Domino, "typ Domino");
        okno.ShowDialog();
    }

    public void Zaladuj(JzhProjekt p, string sciezka)
    {
        gra?.Dispose(); gra = null;
        P = p;
        Sciezka = sciezka;
        Z = new Zaleznosci(p);
        Z.NowyKomunikat += m =>
        {
            var it = new ListBoxItem { Content = $"{Zegarek(m.Czas)}  {m.Tekst}", Foreground = m.Alarm ? Brushes.Firebrick : Brushes.Black };
            dziennik.Items.Insert(0, it);
            DoPliku(m);
            if (dziennik.Items.Count > 300) dziennik.Items.RemoveAt(dziennik.Items.Count - 1);
        };
        Z.Dzwonek += () =>
        {
            double t = czas.Elapsed.TotalSeconds;
            if (BezZegara || dzwonek.IsChecked != true || t - dzwonilO < 1) return;
            dzwonilO = t;
            System.Media.SystemSounds.Asterisk.Play();
        };
        dziennik.Items.Clear();
        Pl.P = p;
        Pl.Z = Z;
        if (most != null) gra = new PolaczenieGry(Z, most) { PlikPrzebiegow = PlikPrzebiegow };
        moduly?.Ustaw(p, Z);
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
        gra?.PrzedKrokiem();
        Z.Tick(dt * Tempo);
        gra?.PoKroku();
        Pl.V.Faza = t % 1.0 < 0.5;
        if (adres1 != null && t - adresOd > 15) ZwolnijAdresy();
        if (blokadaWcisnieta != null && t > rozkazDo) { Pl.V.Wcisniete.Remove(blokadaWcisnieta); blokadaWcisnieta = null; }
        if (trzymany == null && Pl.V.Rozkaz != null && t > rozkazDo) Pl.V.Rozkaz = null;
        Odswiez();
    }

    public void Odswiez()
    {
        Pl.InvalidateVisual();
        moduly?.Odswiez(adres1, adres2);
        var wc = adres1 == null ? "—" : adres1.Opis + (adres2 != null ? " → " + adres2.Opis : "");
        var prz = Z.Przebiegi.Count == 0 ? "brak" : string.Join(";  ", Z.Przebiegi.Select(r => r.Opis + (r.Stan == StanPrzebiegu.Nastawianie ? " (nastawianie)" : r.Zcz >= 0 ? $" (Zcz {r.Zcz:0} s)" : r.Samoczynny ? " (S)" : "")));
        var blokady = Z.Blokady.Values.Where(b => !b.ZGry).ToList();
        stan.Text = $"Czas {Zegarek(Z.Teraz)}     Wciśnięte: {wc}     Przebiegi: {prz}" + (gra != null ? "     " + gra.Stan + (gra.StanBlokad is { Length: > 0 } bl ? "     Szlaki: " + bl : "") : MaObiektyGry ? "     Gra: NIEPOŁĄCZONA – rozkazy nie idą do gry (przycisk „Gra”)" : "")
            + (blokady.Count > 0 ? "     Blokady: " + string.Join(";  ", blokady.Select(b => $"{b.Szlak.Nazwa} – {b.Opis}")) : "");
    }

    // ───────── obsługa myszą ─────────

    void LewyWcisniety(object s, MouseButtonEventArgs e)
    {
        var (x, y) = Pl.Komorka(e.GetPosition(Pl));
        if (P.At(x, y) is { } k) Klik(k);
    }

    /// <summary>Wciśnięcie przycisku na kostce (lewy przycisk myszy).</summary>
    public void Klik(Kostka k)
    {
        if (k.MaPrzyciskAdresowy) Adres(k);
        else if (k.Typ == TypKostki.StrzalkiBlokady && k.PrzyciskAdresowy)
        {
            // przycisk między strzałkami to przycisk adresowy szlaku
            if (P.Kostki.FirstOrDefault(x => x.Typ == TypKostki.Szlak && string.Equals(x.Nazwa, k.Szlak, StringComparison.OrdinalIgnoreCase)) is { } szl) Adres(szl);
        }
        else if (k.Typ == TypKostki.PrzyciskBlokady) PrzyciskBlokady(k);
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

    /// <summary>Własny przycisk blokady szlaku – działa sam, bez przycisku adresowego.</summary>
    public string PrzyciskBlokady(Kostka k)
    {
        Pl.V.Wcisniete.Add(k);
        blokadaWcisnieta = k;
        rozkazDo = czas.Elapsed.TotalSeconds + 0.3;
        return Plomba(k.Rozkaz, k.Szlak) ? Z.PolecenieBlokady(k.Szlak, k.Rozkaz) : null;
    }
    Kostka blokadaWcisnieta;

    /// <summary>Przycisk plombowany (awaryjna zmiana kierunku) – pytanie przed zerwaniem plomby.</summary>
    bool Plomba(string funkcja, string szlak) => funkcja != FunkcjeBlokady.Aw || BezZegara ||
        MessageBox.Show(this, $"Szlak {szlak}: przycisk {funkcja} jest plombowany.\n\nAwaryjnie zmienić kierunek blokady?", "Pulpit JZH-111", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;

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
        if (r == Rozkazy.DN)
        {
            Pl.V.Noc = !Pl.V.Noc;
            return null;
        }
        Pl.V.Rozkaz = r;
        rozkazDo = czas.Elapsed.TotalSeconds + 0.3;
        if (r is Rozkazy.Sz or Rozkazy.NSz)
        {
            trzymany = r;
            return Z.Wykonaj(r, adres1);
        }
        if (r == FunkcjeBlokady.Aw && adres1?.Typ == TypKostki.Szlak && !Plomba(r, adres1.Nazwa)) { ZwolnijAdresy(); return null; }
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
        Menu(P.At(x, y)).IsOpen = true;
        e.Handled = true;
    }

    /// <summary>Menu instruktora dla kostki (null – puste pole).</summary>
    public ContextMenu Menu(Kostka k)
    {
        var menu = new ContextMenu();
        void Poz(string t, Action a, bool wlaczona = true)
        {
            var mi = new MenuItem { Header = t, IsEnabled = wlaczona };
            mi.Click += (o, ev) => { a(); Odswiez(); };
            menu.Items.Add(mi);
        }
        menu.Items.Add(new MenuItem { Header = "Instruktor" + (k != null && k.JestTorem ? $" – {k.Opis}" : ""), IsEnabled = false, FontWeight = FontWeights.Bold });
        var odcinkiKostki = k?.DwaOdcinki == true ? new[] { k.Odcinek, k.Odcinek2 }.Distinct() : new[] { k?.Odcinek };
        foreach (var o in odcinkiKostki.Select(n => n != null && Z.Odcinki.TryGetValue(n, out var x) ? x : null).Where(x => x != null)) 
        {
            Poz(o.Tabor ? $"Zwolnij odcinek {o.Nazwa}" : $"Zajmij odcinek {o.Nazwa}", () => Z.UstawZajetosc(o, !o.Tabor));
            // liczniki osi – odstępy szlaku, dla którego jest na pulpicie przycisk Zer
            if (o.Blokada is { ZGry: false } sbl && P.Kostki.Any(x => x.Rozkaz == FunkcjeBlokady.Zer && (x.Typ == TypKostki.Przycisk || x.Typ == TypKostki.PrzyciskBlokady && string.Equals(x.Szlak, sbl.Szlak.Nazwa, StringComparison.OrdinalIgnoreCase))))
            {
                if (o.Licznik == StanLicznika.Oczekuje) Poz($"Pierwszy przejazd po zerowaniu: odcinek {o.Nazwa}", () => Z.PierwszyPrzejazd(o));
                else Poz($"Usterka: błąd licznika osi odcinka {o.Nazwa}", () => Z.UstawBladLicznika(o), o.Licznik == StanLicznika.Sprawny);
            }
        }
        if (k?.Typ == TypKostki.Zwrotnica)
        {
            var zw = Z.Zwrotnice[k];
            Poz("Rozpruj zwrotnicę", () => Z.Rozpruj(zw), !zw.Rozpruta);
            Poz("Doprowadź iglice (po rozpruciu)", () => Z.DoprowadzIglice(zw), zw.Rozpruta && !zw.IglicePrzywrocone);
            Poz(zw.BrakKontroli ? "Przywróć kontrolę położenia" : "Usterka: brak kontroli położenia", () => Z.UstawBrakKontroli(zw, !zw.BrakKontroli));
            Poz(zw.Uziemienie ? "Usuń zwarcie doziemne" : "Usterka: zwarcie doziemne", () => Z.UstawUziemienie(zw, !zw.Uziemienie));
            Poz($"Obsługa lokalna: przestaw na miejscu na {(zw.Pol == Pol.Plus ? "−" : "+")}", () => Z.PrzestawLokalnie(zw), zw.Lokalna && zw.Cel == null);
        }
        if (k?.Typ == TypKostki.Sygnalizator)
        {
            var sg = Z.Sygnalizatory[k];
            Poz(sg.ZarowkaStoj ? "Wymień żarówkę światła Stój" : "Usterka: przepalona żarówka światła Stój", () => Z.UstawZarowke(sg, !sg.ZarowkaStoj));
            Poz($"Pociąg / manewr przed {k.Nazwa} (rusza na sygnał zezwalający)", () => Z.PociagPrzed(k));
        }
        foreach (var p in k?.Powtarzacze ?? new())
        {
            bool swieci = Z.SygnalySasiada.Contains(p);
            if (gra?.PowtarzaczZGry(p) == true) Poz($"Sygnalizator sąsiada {p.Nazwa}: {(swieci ? "sygnał zezwalający" : "Stój")} – podaje gra", () => { }, false);
            else Poz($"Sygnalizator sąsiada {p.Nazwa}: {(swieci ? "Stój" : "sygnał zezwalający")}", () => { if (!Z.SygnalySasiada.Remove(p)) Z.SygnalySasiada.Add(p); });
        }
        if (gra != null && PolaczenieGry.NazwaBlokady(k) != null)
        {
            var g = gra;
            menu.Items.Add(new Separator());
            menu.Items.Add(new MenuItem { Header = g.Blokada(k) is { } b ? $"Gra – {PolaczenieGry.OpisBlokady(b.Lb)}" : "Gra nie podaje stanu blokady", IsEnabled = false });
            foreach (var (przycisk, opis, order, potem) in PolaczenieGry.PoleceniaBlokady) Poz($"{przycisk} – {opis}", () => g.PolecenieBlokady(k, przycisk, order, potem));
        }
        if (Z.Blokada(k?.JestBlokada == true ? k.Szlak : k?.Typ == TypKostki.Szlak ? k.Nazwa : null) is { } blok)
        {
            menu.Items.Add(new Separator());
            menu.Items.Add(new MenuItem { Header = $"Blokada szlaku {blok.Szlak.Nazwa}" + (blok.ZGry ? " – prowadzi gra" : $": {blok.Opis}"), IsEnabled = false, FontWeight = FontWeights.Bold });
            if (FunkcjeBlokady.DlaTypu(blok.B.Typ).Contains(FunkcjeBlokady.oWbl)) Poz("Wyciągnij przycisk Wbl (odwołanie)", () => Z.PolecenieBlokady(blok.Szlak.Nazwa, FunkcjeBlokady.oWbl));
            Poz("Pociąg ze szlaku (od sąsiada do semafora wjazdowego)", () => blok.PociagOdSasiada());
            if (!blok.ZGry)
            {
                var kto = string.IsNullOrWhiteSpace(blok.B.Sasiad) ? "Sąsiad" : blok.B.Sasiad;
                foreach (var f in blok.PoleceniaSasiada) Poz($"{kto}: {f} – {FunkcjeBlokady.Przyciski.First(x => x.Kod == f).Opis}", () => blok.Sasiedni(f));
                Poz(blok.SasiadSamoczynny ? "Sąsiad odpowiada sam – wyłącz" : "Sąsiad odpowiada sam – włącz", () => blok.SasiadSamoczynny = !blok.SasiadSamoczynny);
                if (blok is not BlokadaSbl) Poz(blok.UsterkaWjazdu ? "Usuń usterkę: wjazd znów stwierdzany" : "Usterka: wjazd pociągu nie zostaje stwierdzony", () => blok.UsterkaWjazdu = !blok.UsterkaWjazdu);
            }
        }
        menu.Items.Add(new Separator());
        Poz("Usuń pociągi instruktora", () => { Z.Pociagi.Clear(); foreach (var b in Z.Blokady.Values) b.UsunPociagi(); }, Z.Pociagi.Count > 0 || Z.Blokady.Values.Any(b => b.PociagNaSzlaku));
        Poz("Zwolnij wszystkie odcinki", () => { foreach (var od in Z.Odcinki.Values) od.Zajety = false; });
        return menu;
    }
}
