// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using LcsWidzew.Sim;

namespace LcsWidzew.UI;

/// <summary>
/// Obudowa ekranu MOR-1 (PLAN_ZOBRAZOWANIE_MOR.md § 3.2 i 3.3, wzór: zrzuty SPE w zrzuty/wzory): szary pasek u góry, jedno okno
/// „Komunikaty” / „Alarmy” u dołu i menu obiektu przy symbolu. Tylko wygląd – sesję i polecenia obsługuje <c>MainWindow.Obudowa.cs</c>.
/// </summary>
public sealed partial class ObudowaMor1
{
    public static readonly ResourceDictionary Zasoby = new() { Source = new Uri("/LcsWidzew;component/UI/Style/Mor1/ObudowaMor1.xaml", UriKind.Relative) };
    static Brush B(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }
    static readonly Brush TloPaska = (Brush)Zasoby["Mor1.Pasek"], TloKomunikatow = B(190, 191, 209), TloAlarmow = B(0, 0, 101), Czas = B(128, 0, 0), Info = B(0, 255, 0), Pol = B(0, 255, 255),
        Obiekt = B(128, 0, 128), Czerwony = B(255, 0, 0), TytulTekst = B(120, 126, 134);
    static readonly FontFamily Kroj = new("Microsoft Sans Serif, Segoe UI");
    /// <summary>Najwięcej wpisów trzymanych w oknie komunikatów (pełny rejestr zostaje w sesji).</summary>
    const int Najwiecej = 2000;
    /// <summary>Wysokość okna dolnego względem obrazu (na wzorze 281 do 1058 punktów).</summary>
    public const double UdzialOkna = 0.266;

    // ------------------------------------------------------------------ pasek
    public readonly DockPanel Pasek = new() { Height = 28, Background = TloPaska, LastChildFill = false };
    public readonly Button Menu, Sem, Tm, Zwr, Odc, Komunikaty, Alarmy, Exit;
    readonly StackPanel obrazy = new() { Orientation = Orientation.Horizontal };
    readonly TextBlock zegar = new() { Foreground = Brushes.Black, FontFamily = Kroj, FontSize = 12, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };

    // ------------------------------------------------------------------ okno dolne
    public readonly DockPanel Okno = new();
    readonly TextBlock tytul = new() { Foreground = TytulTekst, FontFamily = Kroj, FontSize = 11, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly ListBox lista;
    readonly ObservableCollection<EventRecord> komunikaty = new(), alarmy = new();
    public bool WidacAlarmy { get; private set; } = true;
    /// <summary>Podwójne kliknięcie alarmu – potwierdzenie.</summary>
    public event Action<EventRecord> AlarmKliknietyDwaRazy;

    // ------------------------------------------------------------------ menu obiektu
    public readonly Canvas Warstwa = new();
    readonly Border menuOb;
    readonly StackPanel przyciski = new();
    /// <summary>Ramka w miejscu kliknięcia – dla obiektów bez własnej ramki na obrazie (odcinek, wykolejnica, blokada).</summary>
    readonly Border ramka = new() { Width = 33, Height = 17, BorderBrush = B(255, 0, 255), BorderThickness = new Thickness(1), IsHitTestVisible = false, Visibility = Visibility.Collapsed };
    string podpis;
    public event Action<PolecenieBtn> Polecenie;
    public event Action MenuZamkniete;

    public ObudowaMor1()
    {
        // „01” jest na wzorze; jego znaczenie nie jest znane (PLAN_ZOBRAZOWANIE_MOR.md § 7 pyt. 4)
        Pasek.Children.Add(new TextBlock { Text = "01", Foreground = Brushes.Black, FontFamily = new FontFamily("Consolas"), FontWeight = FontWeights.Bold, FontSize = 11, Margin = new Thickness(2, 1, 4, 0), VerticalAlignment = VerticalAlignment.Top });
        Button P(string t, string opis, double lewy, double szer)
        {
            var b = new Button { Content = t, Style = (Style)Zasoby["Mor1.Przycisk"], ToolTip = opis, Margin = new Thickness(lewy, 1, 0, 2), MinWidth = szer };
            Pasek.Children.Add(b); return b;
        }
        Menu = P("Menu", "Okna programu, logowanie, wielkość obrazu", 4, 44);
        Sem = P("Sem", "Opisy semaforów – pokaż / schowaj", 2, 36); Tm = P("Tm", "Opisy tarcz manewrowych – pokaż / schowaj", 0, 36);
        Zwr = P("Zwr", "Numery zwrotnic i wykolejnic – pokaż / schowaj", 0, 36); Odc = P("Odc", "Opisy odcinków – pokaż / schowaj", 0, 36);
        Komunikaty = P("Komunikaty", "Okno u dołu: komunikaty", 2, 70); Alarmy = P("Alarmy", "Okno u dołu: alarmy", 0, 69);
        Pasek.Children.Add(obrazy);
        DockPanel.SetDock(zegar, Dock.Right); Pasek.Children.Add(zegar);
        Exit = P("Exit", "Zamknięcie pulpitu", 0, 36); DockPanel.SetDock(Exit, Dock.Right);

        var gora = new LinearGradientBrush(Color.FromRgb(0xbc, 0xcf, 0xdf), Color.FromRgb(0xda, 0xe4, 0xee), 90); gora.Freeze();
        var belka = new Border { Height = 30, Background = gora, Child = tytul };
        DockPanel.SetDock(belka, Dock.Top); Okno.Children.Add(belka);
        lista = new ListBox { BorderThickness = new Thickness(0), Padding = new Thickness(0), FontFamily = Kroj, FontSize = 11, ItemContainerStyle = (Style)Zasoby["Mor1.Wiersz"] };
        ScrollViewer.SetVerticalScrollBarVisibility(lista, ScrollBarVisibility.Visible); ScrollViewer.SetHorizontalScrollBarVisibility(lista, ScrollBarVisibility.Disabled);
        lista.MouseDoubleClick += (s, e) => { if (WidacAlarmy && lista.SelectedItem is EventRecord a) AlarmKliknietyDwaRazy?.Invoke(a); };
        Okno.Children.Add(lista);

        var zamknij = new Button { Content = "x", Style = (Style)Zasoby["Mor1.Polecenie"], Background = B(200, 70, 70), Foreground = Brushes.White, Width = 20, Height = 18, Margin = new Thickness(0, 0, 1, 0) };
        zamknij.Click += (s, e) => MenuZamkniete?.Invoke();
        var gl = new DockPanel { Height = 29, Background = B(0xef, 0xf4, 0xf8) };
        DockPanel.SetDock(zamknij, Dock.Right); gl.LastChildFill = false; gl.Children.Add(zamknij);
        var sp = new StackPanel(); sp.Children.Add(gl); sp.Children.Add(przyciski);
        menuOb = new Border { Background = B(0xf0, 0xf0, 0xf0), BorderBrush = B(0xa0, 0xa0, 0xa0), BorderThickness = new Thickness(1), MinWidth = 62, Child = sp, Visibility = Visibility.Collapsed };
        // klik w menu nie przechodzi na obraz
        menuOb.MouseDown += (s, e) => e.Handled = true; menuOb.MouseUp += (s, e) => e.Handled = true;
        Warstwa.Children.Add(ramka); Warstwa.Children.Add(menuOb);
        PotwierdzenieUtworz();

        Komunikaty.Click += (s, e) => Pokaz(false); Alarmy.Click += (s, e) => Pokaz(true);
        Pokaz(true);
    }

    /// <summary>Przyciski obrazów na pasku; „OV” – obraz poglądowy.</summary>
    public void Obrazy(IEnumerable<(string Id, string Nazwa, ContextMenu Menu)> strony, Action<string> klik)
    {
        obrazy.Children.Clear();
        foreach (var (id, nazwa, menu) in strony)
        {
            var b = new Button { Content = nazwa, DataContext = id, Style = (Style)Zasoby["Mor1.Przycisk"], Margin = new Thickness(0, 1, 0, 2), MinWidth = 75, ContextMenu = menu };
            b.Click += (s, e) => klik(id);
            obrazy.Children.Add(b);
        }
    }

    public void Zegar(string t) { if (zegar.Text != t) zegar.Text = t; }

    // ------------------------------------------------------------------ komunikaty i alarmy
    public void Pokaz(bool alarm)
    {
        WidacAlarmy = alarm;
        lista.Background = alarm ? TloAlarmow : TloKomunikatow;
        lista.ItemTemplate = alarm ? SzablonAlarmu : SzablonKomunikatu;
        lista.ItemsSource = alarm ? alarmy : komunikaty;
        Tytul();
        NaKoniec();
    }

    void Tytul() => tytul.Text = WidacAlarmy ? $"Alarmy   Liczba alarmów: {alarmy.Count}   w tym niepotwierdzonych: {alarmy.Count(a => !a.Ack)}" : "Komunikaty";

    public void UstawKomunikaty(IEnumerable<EventRecord> wpisy)
    {
        komunikaty.Clear(); foreach (var x in wpisy.TakeLast(Najwiecej)) komunikaty.Add(x);
        NaKoniec();
    }
    /// <summary>Nowy komunikat na dole listy; przewinięcie tylko wtedy, gdy dyżurny nie przegląda starszych.</summary>
    public void Dodaj(EventRecord e)
    {
        bool naDole = Przewijanie() is not { } s || s.VerticalOffset >= s.ScrollableHeight - 1;
        komunikaty.Add(e); if (komunikaty.Count > Najwiecej) komunikaty.RemoveAt(0);
        if (naDole) NaKoniec();
    }
    /// <summary>Potwierdzony alarm bez trwającej przyczyny znika z okna (zostaje w rejestrze).</summary>
    static bool Skonczony(EventRecord a) => a.Ack && !a.Active;
    public bool SaSkonczone => alarmy.Any(Skonczony);
    public void UstawAlarmy(IEnumerable<EventRecord> wpisy)
    {
        alarmy.Clear(); foreach (var x in wpisy.Where(a => !Skonczony(a))) alarmy.Add(x);
        Tytul();
    }
    void NaKoniec()
    {
        if (WidacAlarmy || komunikaty.Count == 0) return;
        lista.Dispatcher.BeginInvoke(() => { if (!WidacAlarmy && komunikaty.Count > 0) lista.ScrollIntoView(komunikaty[^1]); }, DispatcherPriority.Loaded);
    }
    ScrollViewer Przewijanie() => VisualTreeHelper.GetChildrenCount(lista) > 0 && VisualTreeHelper.GetChild(lista, 0) is Decorator d ? d.Child as ScrollViewer : null;

    /// <summary>Niepotwierdzony alarm przy otwartych komunikatach – przycisk „Alarmy” miga na czerwono.</summary>
    public void Miganie(int niepotwierdzone)
    {
        bool on = !WidacAlarmy && niepotwierdzone > 0 && (Environment.TickCount64 / 500) % 2 == 0;
        Alarmy.Background = on ? Czerwony : TloPaska; Alarmy.Foreground = on ? Brushes.White : Brushes.Black;
    }

    static readonly DataTemplate SzablonKomunikatu = Szablon(typeof(WierszKomunikatu)), SzablonAlarmu = Szablon(typeof(WierszAlarmu));
    static DataTemplate Szablon(Type t) { var d = new DataTemplate { VisualTree = new FrameworkElementFactory(t) }; d.Seal(); return d; }

    static string GdzieCo(EventRecord e) => string.Join(".", new[] { e.Stacja, e.Obiekt }.Where(x => !string.IsNullOrEmpty(x)));

    /// <summary>Komunikat: czas bordowy, rodzaj INFO / POL, obiekt fioletowy, treść czarna.</summary>
    sealed class WierszKomunikatu : TextBlock
    {
        public WierszKomunikatu()
        {
            Margin = new Thickness(2, 0, 2, 0); Height = 16; TextTrimming = TextTrimming.CharacterEllipsis;
            DataContextChanged += (s, a) =>
            {
                Inlines.Clear(); if (DataContext is not EventRecord e) return;
                bool odrz = e.Kategoria == "Odrzucone", pol = e.Kategoria == "Polecenie";
                Inlines.Add(new Run(e.Czas + " ") { Foreground = Czas });
                Inlines.Add(new Run(odrz ? "ALRO " : pol ? "POL " : "INFO ") { Foreground = odrz ? Czerwony : pol ? Pol : Info });
                var g = GdzieCo(e); if (g != "") Inlines.Add(new Run(g + " ") { Foreground = Obiekt });
                Inlines.Add(new Run((e.Kategoria == "Odrzucone" ? "Polecenie odrzucone: " : "") + e.Zdarzenie) { Foreground = Brushes.Black });
            };
        }
    }

    /// <summary>Alarm: niepotwierdzony – biały na czerwonym, potwierdzony trwający – czerwony na granacie.</summary>
    sealed class WierszAlarmu : TextBlock
    {
        public WierszAlarmu()
        {
            Padding = new Thickness(2, 0, 12, 0); Height = 16; FontWeight = FontWeights.Bold; HorizontalAlignment = HorizontalAlignment.Left; TextTrimming = TextTrimming.CharacterEllipsis;
            DataContextChanged += (s, a) =>
            {
                if (DataContext is not EventRecord e) { Text = ""; return; }
                var g = GdzieCo(e);
                Text = $"{e.Czas} {(g != "" ? g + " " : "")}{e.Zdarzenie}";
                Background = e.Ack ? Brushes.Transparent : Czerwony;
                Foreground = !e.Ack ? Brushes.White : Czerwony;
                ToolTip = e.Ack ? null : "Podwójne kliknięcie – potwierdzenie alarmu";
            };
        }
    }

    // ------------------------------------------------------------------ potwierdzenie polecenia specjalnego
    /// <summary>
    /// Małe okno przy obiekcie zamiast okna EbiScreen (wzór: SPE, Zrodla/SPE_notatki.md § 8): tytuł „posterunek_obiekt : kod” i
    /// „Wykonaj” czynne po czasie z Ie-104 § 11 ust. 13; „x” wycofuje polecenie. Na wzorze nie ma uwag ani ponownego wpisania adresu; odrzucenie trafia do komunikatów.
    /// </summary>
    readonly Border potw = new() { Background = B(0xf0, 0xf0, 0xf0), BorderBrush = B(0xa0, 0xa0, 0xa0), BorderThickness = new Thickness(1), MinWidth = 70, Visibility = Visibility.Collapsed };
    readonly TextBlock potwTytul = new() { FontFamily = Kroj, FontSize = 11, Foreground = Brushes.Black, Margin = new Thickness(5, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly Button potwWykonaj = new() { Content = "Wykonaj" };
    string potwKlucz;
    /// <summary>Czy okno potwierdzenia jest na ekranie, i dla jakiego polecenia.</summary>
    public string Potwierdzane => potw.Visibility == Visibility.Visible ? potwKlucz : null;
    public event Action Wykonaj, Wycofaj;
    /// <summary>Tryb zrzutu: kliknięcie „x” i „Wykonaj” w oknie potwierdzenia.</summary>
    public void KliknijX() => Wycofaj?.Invoke();
    public void KliknijWykonaj() { if (potwWykonaj.IsEnabled) Wykonaj?.Invoke(); }

    void PotwierdzenieUtworz()
    {
        var x = new Button { Content = "x", Style = (Style)Zasoby["Mor1.Polecenie"], Background = B(200, 70, 70), Foreground = Brushes.White, Width = 20, Height = 18, Margin = new Thickness(0, 0, 1, 0), ToolTip = "Wycofanie polecenia" };
        x.Click += (s, e) => Wycofaj?.Invoke();
        var gl = new DockPanel { Height = 24, Background = B(0xef, 0xf4, 0xf8) };
        DockPanel.SetDock(x, Dock.Right); gl.Children.Add(x); gl.Children.Add(potwTytul);
        potwWykonaj.Style = (Style)Zasoby["Mor1.Polecenie"];
        potwWykonaj.HorizontalAlignment = HorizontalAlignment.Center; potwWykonaj.Margin = new Thickness(4, 1, 4, 3); potwWykonaj.BorderThickness = new Thickness(1);
        potwWykonaj.Click += (s, e) => Wykonaj?.Invoke();
        var sp = new StackPanel(); sp.Children.Add(gl); sp.Children.Add(potwPrzeszkody); sp.Children.Add(potwWykonaj);
        potw.Child = sp;
        potw.MouseDown += (s, e) => e.Handled = true; potw.MouseUp += (s, e) => e.Handled = true;
        Warstwa.Children.Add(potw);
    }

    /// <summary>Okno potwierdzenia przy punkcie <paramref name="p"/>; <paramref name="klucz"/> – polecenie (to samo nie przebudowuje okna).</summary>
    public void Potwierdzenie(string klucz, string tytul, Point p, double szer, double wys, string przycisk = "Wykonaj")
    {
        if (klucz != potwKlucz || potw.Visibility != Visibility.Visible)
        {
            potwKlucz = klucz; potwTytul.Text = tytul; potwWykonaj.Content = przycisk;
            potw.Visibility = Visibility.Visible;
        }
        potw.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(potw, Math.Max(0, Math.Min(p.X + 14, szer - potw.DesiredSize.Width)));
        Canvas.SetTop(potw, Math.Max(0, Math.Min(p.Y + 14, wys - potw.DesiredSize.Height)));
    }
    /// <summary>„Wykonaj” czynne albo nie; podpowiedź mówi, ile zostało czasu.</summary>
    public void PotwierdzenieCzas(bool czynne, string podpowiedz) { potwCzynne = czynne; potwWykonaj.IsEnabled = czynne && Zaznaczone; potwWykonaj.ToolTip = Zaznaczone ? podpowiedz : "Zaznacz wszystkie przeszkody"; }
    public void PotwierdzenieUkryj() { potw.Visibility = Visibility.Collapsed; potwKlucz = null; potwPrzeszkody.Children.Clear(); }

    /// <summary>
    /// Przeszkody na drodze jazdy na sygnał zastępczy (wzór SPE): każda z polem do zaznaczenia; „Wykonaj” czynne dopiero, gdy zaznaczono
    /// wszystkie (dyżurny stwierdził, że droga jest wolna i właściwie ułożona). Pusta lista – napis „brak przeszkód”.
    /// </summary>
    public void Przeszkody(IReadOnlyList<string> lista)
    {
        potwPrzeszkody.Children.Clear();
        if (lista.Count == 0) potwPrzeszkody.Children.Add(new TextBlock { Text = "brak przeszkód", FontFamily = Kroj, FontSize = 11, Foreground = Brushes.Black, Margin = new Thickness(5, 2, 5, 2) });
        foreach (var t in lista)
        {
            var c = new CheckBox { Content = new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap, MaxWidth = 300 }, FontFamily = Kroj, FontSize = 11, Margin = new Thickness(5, 2, 5, 2) };
            c.Checked += (s, e) => PotwierdzenieCzas(potwCzynne, potwWykonaj.ToolTip as string);
            c.Unchecked += (s, e) => PotwierdzenieCzas(potwCzynne, potwWykonaj.ToolTip as string);
            potwPrzeszkody.Children.Add(c);
        }
        PotwierdzenieCzas(potwCzynne, potwWykonaj.ToolTip as string);
    }
    readonly StackPanel potwPrzeszkody = new();
    bool potwCzynne;
    bool Zaznaczone => potwPrzeszkody.Children.OfType<CheckBox>().All(c => c.IsChecked == true);

    // ------------------------------------------------------------------ menu obiektu
    /// <summary>
    /// Menu przy punkcie <paramref name="p"/> obrazu, w całości na obrazie. Wzór SPE: menu przylega do prawego dolnego rogu ramki obiektu –
    /// przy zwrotnicy i wskaźniku stacji 8 j. w prawo i 2 w dół (<paramref name="ramkaZwrotnicy"/>), przy torze 16 w prawo i 1 w dół; pozostałe – 14 i 14 od symbolu.
    /// </summary>
    public void UstawMenu(Point p, double szer, double wys, bool zRamka, double skala = 1, Rect? ramkaZwrotnicy = null)
    {
        ramka.Width = 33 * skala; ramka.Height = 17 * skala;
        ramka.Visibility = zRamka ? Visibility.Visible : Visibility.Collapsed;
        Canvas.SetLeft(ramka, p.X - ramka.Width / 2); Canvas.SetTop(ramka, p.Y - ramka.Height / 2);
        var m = ramkaZwrotnicy is Rect r ? new Point(r.Right + 8 * skala, r.Bottom + 2 * skala)
              : zRamka ? new Point(p.X + ramka.Width / 2 + 16 * skala, p.Y + ramka.Height / 2 + 1 * skala)
              : new Point(p.X + 14, p.Y + 14);
        menuOb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(menuOb, Math.Max(0, Math.Min(m.X, szer - menuOb.DesiredSize.Width)));
        Canvas.SetTop(menuOb, Math.Max(0, Math.Min(m.Y, wys - menuOb.DesiredSize.Height)));
    }

    /// <summary>Polecenia wymagające potwierdzenia (nie specjalne) – w menu fioletowe, okno z „Potwierdź” (wzór SPE: oStop, Zrodla/SPE_notatki.md § 8).</summary>
    public static readonly HashSet<string> Potwierdzane2 = new() { "oStop" };
    static readonly Brush Fioletowy = B(128, 0, 128);
    /// <summary>Polecenia obiektu: niedostępne szare, specjalne czerwone, z potwierdzeniem fioletowe; pusta lista – menu schowane. Wynik: czy menu się przebudowało.</summary>
    public bool Polecenia(string obiekt, IReadOnlyList<PolecenieBtn> polecenia, Func<PolecenieBtn, string> napis)
    {
        if (string.IsNullOrEmpty(obiekt) || polecenia.Count == 0) { podpis = null; menuOb.Visibility = ramka.Visibility = Visibility.Collapsed; return false; }
        var sig = obiekt + "|" + string.Join(";", polecenia.Select(x => x.Label + x.Line + x.Enabled + x.Init));
        if (sig == podpis) return false;
        podpis = sig; przyciski.Children.Clear();
        foreach (var p in polecenia)
        {
            var b = new Button { Content = napis(p), Style = (Style)Zasoby["Mor1.Polecenie"], IsEnabled = p.Enabled, ToolTip = p.Tip };
            if (p.Init && p.Enabled) b.Foreground = Czerwony;
            else if (p.Enabled && Potwierdzane2.Contains(napis(p))) b.Foreground = Fioletowy;
            b.Click += (s, e) => Polecenie?.Invoke(p);
            przyciski.Children.Add(b);
        }
        menuOb.Visibility = Visibility.Visible;
        return true;
    }
}
