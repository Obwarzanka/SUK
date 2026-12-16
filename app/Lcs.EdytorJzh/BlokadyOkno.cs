// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Lcs.Jzh;
using F = Lcs.Jzh.FunkcjeBlokady;

namespace Lcs.EdytorJzh;

/// <summary>
/// Blokady liniowe szlaków: typ, semafor wjazdowy, odstępy. Wybiera projektant – program niczego nie zgaduje. „Wstaw zestaw” układa
/// brakujące kostki wybranego typu w wolnym miejscu obok szlaku, do przesunięcia i poprawienia.
/// </summary>
public sealed class BlokadyOkno : Window
{
    readonly EdytorOkno ed;
    readonly ListBox szlaki = new() { Width = 260 };
    readonly StackPanel pola = new() { Margin = new Thickness(10) };
    readonly TextBlock info = new() { Margin = new Thickness(10, 4, 10, 8), TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray };
    bool odswiezanie;

    public BlokadyOkno(EdytorOkno edytor)
    {
        ed = edytor;
        Title = "Blokady liniowe szlaków";
        Width = 760; Height = 620;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var dp = new DockPanel();
        DockPanel.SetDock(info, Dock.Bottom);
        DockPanel.SetDock(szlaki, Dock.Left);
        dp.Children.Add(info);
        dp.Children.Add(szlaki);
        dp.Children.Add(new ScrollViewer { Content = pola, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = dp;
        szlaki.SelectionChanged += (s, e) => { if (!odswiezanie) Pokaz(); };
        ed.ProjektZmieniony += Odswiez;
        Closed += (s, e) => ed.ProjektZmieniony -= Odswiez;
        Odswiez();
    }

    string Wybrany => (szlaki.SelectedItem as ListBoxItem)?.Tag as string;

    public void Odswiez()
    {
        odswiezanie = true;
        var w = Wybrany;
        szlaki.Items.Clear();
        foreach (var k in ed.P.Kostki.Where(k => k.Typ == TypKostki.Szlak && !string.IsNullOrWhiteSpace(k.Nazwa)).OrderBy(k => k.Nazwa, StringComparer.CurrentCultureIgnoreCase))
        {
            var t = ed.P.BlokadaDla(k.Nazwa)?.Typ ?? TypBlokady.Brak;
            szlaki.Items.Add(new ListBoxItem
            {
                Tag = k.Nazwa, IsSelected = k.Nazwa == w, Foreground = t == TypBlokady.Brak ? Brushes.DimGray : Brushes.Black,
                Content = $"{k.Nazwa}{(string.IsNullOrWhiteSpace(k.Tekst) ? "" : $" ({k.Tekst})")} – {(t == TypBlokady.Brak ? "bez blokady" : t)}",
            });
        }
        if (szlaki.SelectedIndex < 0 && szlaki.Items.Count > 0) szlaki.SelectedIndex = 0;
        odswiezanie = false;
        // pole w trakcie pisania zatwierdza się przy wyjściu – przebudowa dopiero potem
        Dispatcher.BeginInvoke(Pokaz);
    }

    void Pokaz()
    {
        pola.Children.Clear();
        if (Wybrany is not { } szlak) { info.Text = "Na pulpicie nie ma szlaku z nazwą."; return; }
        var b = ed.P.BlokadaDla(szlak) ?? new BlokadaSzlaku { Szlak = szlak };

        void Opis(string t) => pola.Children.Add(new TextBlock { Text = t, Margin = new Thickness(0, 6, 0, 1), TextWrapping = TextWrapping.Wrap });
        void Wybor<T>(string opis, IEnumerable<(T W, string O)> lista, T teraz, Action<BlokadaSzlaku, T> ustaw)
        {
            Opis(opis);
            var cb = new ComboBox();
            foreach (var (w, o) in lista) cb.Items.Add(new ComboBoxItem { Content = o, Tag = w, IsSelected = Equals(w, teraz) });
            cb.SelectionChanged += (s, e) => { if ((cb.SelectedItem as ComboBoxItem)?.Tag is T w && !Equals(w, teraz)) ed.ZmienBlokade(szlak, x => ustaw(x, w)); };
            pola.Children.Add(cb);
        }
        void Pole(string opis, string teraz, Action<BlokadaSzlaku, string> ustaw)
        {
            Opis(opis);
            var tb = new TextBox { Text = teraz ?? "" };
            void Zatw()
            {
                var v = tb.Text.Trim();
                if (v == (teraz ?? "")) return;
                teraz = v;
                ed.ZmienBlokade(szlak, x => ustaw(x, v.Length == 0 ? null : v));
            }
            tb.LostFocus += (s, e) => Zatw();
            tb.KeyDown += (s, e) => { if (e.Key == Key.Enter) Zatw(); };
            pola.Children.Add(tb);
        }
        void Flaga(string opis, bool teraz, Action<BlokadaSzlaku, bool> ustaw)
        {
            var c = new CheckBox { Content = new TextBlock { Text = opis, TextWrapping = TextWrapping.Wrap }, IsChecked = teraz, Margin = new Thickness(0, 8, 0, 0) };
            c.Click += (s, e) => ed.ZmienBlokade(szlak, x => ustaw(x, c.IsChecked == true));
            pola.Children.Add(c);
        }

        pola.Children.Add(new TextBlock { Text = $"Szlak {szlak}", FontWeight = FontWeights.Bold, FontSize = 15 });
        Wybor("Typ blokady", Enum.GetValues<TypBlokady>().Select(t => (t, F.Opis(t))), b.Typ, (x, v) => x.Typ = v);
        bool sbl = b.Typ is TypBlokady.Eac or TypBlokady.Sbl1;
        if (b.Typ is not (TypBlokady.Brak or TypBlokady.Jzb111))
        {
            if (b.Typ is TypBlokady.C1 or TypBlokady.Sbl1)
                Wybor("Kierunek (blokada jednokierunkowa)", new[] { (KierBlokady.Brak, "— wybierz —"), (KierBlokady.Wyjazd, "wyjazd z tej stacji"), (KierBlokady.Przyjazd, "przyjazd do tej stacji") }, b.Kierunek, (x, v) => x.Kierunek = v);
            Wybor("Semafor wjazdowy z tego szlaku", ed.P.Kostki.Where(k => k.JestSemaforem && k.Nazwa != null).OrderBy(k => k.Rodzaj).ThenBy(k => k.Nazwa).Select(k => (k.Nazwa, k.Nazwa + (k.Rodzaj == RodzajSyg.SemaforWjazdowy ? " (wjazdowy)" : ""))).Prepend(("", "—")),
                b.SemaforWjazdowy ?? "", (x, v) => x.SemaforWjazdowy = v == "" ? null : v);
            if (!sbl) Pole("Odcinek stwierdzający wjazd (puste – pierwszy za semaforem wjazdowym)", b.OdcinekZaWjazdem, (x, v) => x.OdcinekZaWjazdem = v);
            if (sbl) Pole("Odstępy od stacji w stronę sąsiada (odcinki, po przecinku)", b.Odstepy == null ? null : string.Join(", ", b.Odstepy),
                (x, v) => x.Odstepy = v?.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList());
            Pole("Posterunek sąsiedni (do komunikatów)", b.Sasiad, (x, v) => x.Sasiad = v);
            if (b.Typ == TypBlokady.C) Flaga("na początku pozwolenie jest na tej stacji", b.PozwoleniePocz, (x, v) => x.PozwoleniePocz = v);
            if (b.Typ is TypBlokady.C or TypBlokady.C1) Flaga("blok początkowy samoczynny po zwolnieniu przebiegu wyjazdowego (bez naciskania Po)", b.PoSamoczynne, (x, v) => x.PoSamoczynne = v);
            var zestaw = new Button { Content = "Wstaw zestaw kostek", Margin = new Thickness(0, 14, 0, 0), Padding = new Thickness(8, 3, 8, 3), HorizontalAlignment = HorizontalAlignment.Left };
            zestaw.Click += (s, e) => ed.WstawZestaw(szlak);
            pola.Children.Add(zestaw);
            Opis("Wstawia brakujące przyciski, lampki i liczniki w wolne miejsce obok szlaku i stan blokady w kostkę toru przy szlaku. To propozycja – kostki przesuń, podpisy i kolory ustaw wg planu pulpitu. Całość cofa jedno Ctrl+Z.");
            Opis("Przyciski: " + string.Join(", ", F.DlaTypu(b.Typ).Select(Rozkazy.Napis)) + ". Lampki: " + string.Join(", ", F.LampkiTypu(b.Typ)) + ".");
        }
        info.Text = b.Typ switch
        {
            TypBlokady.Brak => "Bez blokady: sygnał wyjazdowy na szlak nie zależy od niczego poza drogą przebiegu.",
            TypBlokady.Jzb111 => "JZB-111 nie ma jeszcze logiki – szlak działa bez blokady.",
            _ => "Sygnał wyjazdowy na szlak będzie możliwy dopiero przy spełnionych warunkach blokady. Szlak przypisany do gry: stan blokady podaje gra.",
        };
    }
}
