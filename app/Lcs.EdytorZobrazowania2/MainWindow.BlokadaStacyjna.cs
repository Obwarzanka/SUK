// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Lcs.Model;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Zakładka „Blokada stacyjna” (Ie-104 § 8 pkt 20, Ie-20 § 19): bloki nakazu, nakazu na Sz i zgody projektowane przez człowieka – oznaczenie,
/// nastawnia dysponująca i wykonawcza (posterunki UT), semafory i końce przebiegów, zwrotnice warunku, dodatkowe zgody, zwrot po wykorzystaniu;
/// ramki na obrazie (stawianie klikiem, przeciąganie, grot, wiersze). Bloki są w projekcie, ramki – w obrazie. Eksport: <see cref="ObrBlokadaStacyjna"/>.
/// </summary>
public partial class MainWindow
{
    public readonly TabItem TabBs = new() { Header = "Blokada stacyjna" };
    public readonly StackPanel BsPanel = new() { Margin = new Thickness(10) };
    /// <summary>Wybrany blok (Id) i przyciski / pola zakładki – także dla testu.</summary>
    public string WybranyBs;
    public readonly Dictionary<string, Button> BsBtns = new();
    public readonly Dictionary<string, Control> BsPola = new();

    void InitBlokadaStacyjna()
    {
        TabBs.Content = new ScrollViewer { Content = BsPanel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Side.Items.Add(TabBs);
        View.EtykietaBs = id => Doc?.P.BlokiStacyjne?.FirstOrDefault(b => b.Id == id)?.Label is { Length: > 0 } l ? l : "?";
        View.RamkaBsPostawiona += (x, y) =>
        {
            if (WybranyBs == null) return;
            var r = new ObrRamkaBs { P = new[] { x, y }, Kier = Blok(WybranyBs)?.Rodzaj == ObrBlokStacyjny.Zgoda ? 1 : -1, Wiersze = { new() { WybranyBs } } };
            Ch("Ramka blokady stacyjnej", o => (o.RamkiBs ??= new()).Add(r));
            View.WybranaRamkaBs = r.Id; Message($"Postawiono ramkę z blokiem {Blok(WybranyBs)?.Label}");
            RefreshBs();
        };
        View.RamkaBsPrzesunieta += (id, x, y) => { Ch("Przesunięcie ramki blokady stacyjnej", o => { if (o.RamkiBs?.FirstOrDefault(r => r.Id == id) is { } r) r.P = new[] { x, y }; }); RefreshBs(); };
        View.RamkaBsWybrana += id =>
        {
            var r = Obraz?.RamkiBs?.FirstOrDefault(x => x.Id == id);
            if (r?.Wiersze.SelectMany(w => w).FirstOrDefault() is string b) WybranyBs = b;
            Side.SelectedItem = TabBs; RefreshBs();
        };
    }

    /// <summary>
    /// Źródło nastawni, semaforów i zwrotnic: UT, a gdy w UT nie ma dwóch posterunków, a zobrazowanie ma mapę gry – posterunki gry
    /// (zakładka Gra) i elementy obrazów z posterunkiem z mapy / stanu przypięć (decyzja właściciela 2026-11-30: „z posterunków gry”).
    /// </summary>
    public ObrBsZrodlo ZrodloBs()
    {
        if (Doc.Ut.Posts.Count < 2 && MapaGry?.Posterunki is { } pg)
            return ObrBsZrodlo.ZGry(Doc.P, pg.Select(x => (x.Kod, x.Nazwa)).ToList(),
                (o, id) => MapaGry.PosterunekEl(o, ObrMapaGry.Elementy, id) ?? StanGry?.Stan(o, ObrMapaGry.Elementy, id)?.Post);
        return ObrBsZrodlo.ZUt(Doc.Ut);
    }

    ObrBlokStacyjny Blok(string id) => Doc?.P.BlokiStacyjne?.FirstOrDefault(b => b.Id == id);
    ObrRamkaBs RamkaWybrana => Obraz?.RamkiBs?.FirstOrDefault(r => r.Id == View.WybranaRamkaBs);

    /// <summary>Zmiana bloku (projekt) z cofaniem.</summary>
    void ChBs(string what, string id, Action<ObrBlokStacyjny> act)
    {
        Doc.Change(what, p => { if (p.BlokiStacyjne?.FirstOrDefault(b => b.Id == id) is { } b) act(b); });
        RefreshBs();
    }

    Button BsBtn(string key, string text, Action act, string tip, bool enabled = true)
    {
        var b = Btn(text, (s, e) => act(), tip); b.Margin = new Thickness(0, 0, 4, 4); b.IsEnabled = enabled;
        BsBtns[key] = b; return b;
    }

    public void RefreshBs()
    {
        BsPanel.Children.Clear(); BsBtns.Clear(); BsPola.Clear();
        if (Doc == null) { BsPanel.Children.Add(Note("Brak otwartego zobrazowania.")); return; }
        var zr = ZrodloBs(); var bloki = Doc.P.BlokiStacyjne ?? new();
        if (WybranyBs != null && bloki.All(b => b.Id != WybranyBs)) WybranyBs = null;
        WybranyBs ??= bloki.FirstOrDefault()?.Id;
        BsPanel.Children.Add(Header("Blokada stacyjna"));
        BsPanel.Children.Add(Note("Ie-104 § 8 pkt 20: nakaz (Dn → On) – nastawnia dysponująca zezwala wykonawczej na przebieg pociągowy; nakaz na Sz (DnSz); " +
                                  "zgoda (Dz → Oz) – wykonawcza zezwala dysponującej. Między dwiema nastawniami dysponującymi tylko zgody (Ie-20 § 19 ust. 2) – „Para zgód”: " +
                                  "zgoda w każdą stronę, czynna wyklucza przeciwną. Ramki – szare strzałki na obrazie."));
        BsPanel.Children.Add(Note(zr.Gra ? "Nastawnie – posterunki gry (zakładka Gra), semafory i zwrotnice – elementy obrazów z numerem; posterunek elementu – z mapy gry albo „Przelicz” (F5). Do SUK – zob_do_suk.py."
                                         : "Nastawnie – posterunki UT, semafory i zwrotnice – z UT. Do SUK – „Do symulatora…”."));
        if (zr.Posty.Count < 2) BsPanel.Children.Add(new TextBlock { Text = zr.Gra ? "Zobrazowanie ma mniej niż dwa posterunki gry – blokada stacyjna wymaga nastawni dysponującej i wykonawczej (dodaj posterunek w zakładce Gra)."
                : "W UT jest mniej niż dwa posterunki – blokada stacyjna wymaga nastawni dysponującej i wykonawczej (dodaj posterunki w edytorze UT albo – przy zobrazowaniu z SimRail – posterunki gry w zakładce Gra).", Foreground = MissFg, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });

        // ---------- lista bloków
        var lista = new ListBox { MaxHeight = 160, Margin = new Thickness(0, 0, 0, 4) };
        foreach (var b in bloki)
        {
            bool para = b.Rodzaj == ObrBlokStacyjny.Zgoda && (b.Przeciwne.Count > 0 || bloki.Any(x => x.Przeciwne.Contains(b.Id)));
            var it = new ListBoxItem { Content = $"{(b.Label.Length > 0 ? b.Label : "(bez oznaczenia)")} – {ObrBlokStacyjny.Rodzaje.FirstOrDefault(r => r.Key == b.Rodzaj).Name}, " +
                (b.Rodzaj == ObrBlokStacyjny.Zgoda ? $"{zr.Kod(b.Wyk)} → {zr.Kod(b.Dysp)}{(para ? ", para ↔" : "")}" : $"{zr.Kod(b.Dysp)} / {zr.Kod(b.Wyk)}"), Tag = b.Id };
            if (ObrBlokadaStacyjna.Uwagi(zr, b, bloki).Count > 0) it.Foreground = MissFg;
            lista.Items.Add(it);
            if (b.Id == WybranyBs) lista.SelectedItem = it;
        }
        lista.SelectionChanged += (s, e) => { if (lista.SelectedItem is ListBoxItem i && (string)i.Tag != WybranyBs) { WybranyBs = (string)i.Tag; RefreshBs(); } };
        BsPola["lista"] = lista;
        BsPanel.Children.Add(lista);
        var bp = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        void Nowy(string rodzaj)
        {
            var b = new ObrBlokStacyjny
            {
                Rodzaj = rodzaj, Label = rodzaj == ObrBlokStacyjny.Zgoda ? "Oz" : rodzaj == ObrBlokStacyjny.NakazSz ? "DnSz" : "Dn",
                Dysp = zr.Posty.ElementAtOrDefault(0).Id, Wyk = zr.Posty.ElementAtOrDefault(1).Id,
            };
            Doc.Change("Nowy blok stacyjny", p => (p.BlokiStacyjne ??= new()).Add(b));
            WybranyBs = b.Id; RefreshBs();
        }
        bp.Children.Add(BsBtn("nakaz", "Nowy nakaz", () => Nowy(ObrBlokStacyjny.Nakaz), "Blok nakazu Dn → On: przebieg pociągowy nastawni wykonawczej dopiero po nakazie"));
        bp.Children.Add(BsBtn("nakazSz", "Nakaz na Sz", () => Nowy(ObrBlokStacyjny.NakazSz), "Blok nakazu na sygnał zastępczy (DnSz)"));
        bp.Children.Add(BsBtn("zgoda", "Nowa zgoda", () => Nowy(ObrBlokStacyjny.Zgoda), "Blok zgody Dz → Oz: przebieg pociągowy nastawni dysponującej dopiero po zgodzie wykonawczej"));
        bp.Children.Add(BsBtn("para", "Para zgód", () =>
        {
            // dwie nastawnie dysponujące (Ie-20 § 19 ust. 2): Dz-Oz w każdą stronę, powiązane jako przeciwne
            string a = zr.Posty.ElementAtOrDefault(0).Id, c = zr.Posty.ElementAtOrDefault(1).Id;
            var z1 = new ObrBlokStacyjny { Rodzaj = ObrBlokStacyjny.Zgoda, Label = "Oz", Dysp = a, Wyk = c };
            var z2 = new ObrBlokStacyjny { Rodzaj = ObrBlokStacyjny.Zgoda, Label = "Oz", Dysp = c, Wyk = a };
            z1.Przeciwne.Add(z2.Id); z2.Przeciwne.Add(z1.Id);
            Doc.Change("Para zgód (dwie nastawnie dysponujące)", p => (p.BlokiStacyjne ??= new()).AddRange(new[] { z1, z2 }));
            WybranyBs = z1.Id; RefreshBs();
        }, "Dwie nastawnie dysponujące (Ie-20 § 19 ust. 2): bloki zgody Dz → Oz w obie strony, wzajemnie się wykluczające"));
        bp.Children.Add(BsBtn("usun", "Usuń blok", () =>
        {
            var id = WybranyBs; if (id == null) return;
            Doc.Change("Usunięcie bloku stacyjnego", p =>
            {
                p.BlokiStacyjne?.RemoveAll(b => b.Id == id);
                foreach (var b in p.BlokiStacyjne ?? new()) { b.WymagaZgody.Remove(id); b.Przeciwne.Remove(id); }
                foreach (var o in p.Obrazy) if (o.RamkiBs != null) { foreach (var r in o.RamkiBs) foreach (var w in r.Wiersze) w.Remove(id); o.RamkiBs.RemoveAll(r => r.Wiersze.All(w => w.Count == 0)); }
                if (p.BlokiStacyjne?.Count == 0) p.BlokiStacyjne = null;
            });
            WybranyBs = null; RefreshBs();
        }, "Usuwa blok i jego nazwę z ramek", WybranyBs != null));
        BsPanel.Children.Add(bp);

        if (Blok(WybranyBs) is ObrBlokStacyjny bs) FormularzBs(zr, bs, bloki);
        RamkiPanel(zr, Blok(WybranyBs));
    }

    void FormularzBs(ObrBsZrodlo zr, ObrBlokStacyjny b, List<ObrBlokStacyjny> bloki)
    {
        var id = b.Id;
        BsPanel.Children.Add(Header($"Blok {b.Label}"));
        // oznaczenie
        BsPanel.Children.Add(new TextBlock { Text = "Oznaczenie (Ie-104: Oz, Dn + tor docelowy / sygnalizator, DnSz + sygnalizator):" });
        var lbl = new TextBox { Text = b.Label, Margin = new Thickness(0, 2, 0, 6) };
        void Lbl() { var t = lbl.Text.Trim(); if (t != b.Label) ChBs("Oznaczenie bloku stacyjnego", id, x => x.Label = t); }
        lbl.LostFocus += (s, e) => Lbl(); lbl.KeyDown += (s, e) => { if (e.Key == Key.Enter) Lbl(); };
        BsPola["label"] = lbl; BsPanel.Children.Add(lbl);
        ComboBox Combo(string key, string opis, IList<(string Key, string Name)> poz, string wart, Action<string> zmiana)
        {
            BsPanel.Children.Add(new TextBlock { Text = opis });
            var c = new ComboBox { Margin = new Thickness(0, 2, 0, 6) };
            foreach (var p in poz) c.Items.Add(p.Name);
            if (poz.Count == 0) { c.Items.Add(new ComboBoxItem { Content = zr.Gra ? "(brak posterunków gry – zakładka Gra)" : "(brak posterunków – edytor UT albo zakładka Gra)", IsEnabled = false }); }
            c.SelectedIndex = poz.ToList().FindIndex(p => p.Key == wart);
            c.SelectionChanged += (s, e) => { if (c.SelectedIndex >= 0 && poz[c.SelectedIndex].Key != wart) zmiana(poz[c.SelectedIndex].Key); };
            BsPola[key] = c; BsPanel.Children.Add(c); return c;
        }
        Combo("rodzaj", "Rodzaj:", ObrBlokStacyjny.Rodzaje, b.Rodzaj, v => ChBs("Rodzaj bloku stacyjnego", id, x => x.Rodzaj = v));
        var posty = zr.Posty;
        if (b.Rodzaj == ObrBlokStacyjny.Zgoda)
        {
            Combo("dysp", "Nastawnia otrzymująca zgodę (Oz) – dysponująca:", posty, b.Dysp, v => ChBs("Nastawnia otrzymująca zgodę", id, x => x.Dysp = v));
            Combo("wyk", "Nastawnia dająca zgodę (Dz) – wykonawcza albo druga dysponująca:", posty, b.Wyk, v => ChBs("Nastawnia dająca zgodę", id, x => x.Wyk = v));
        }
        else
        {
            Combo("dysp", "Nastawnia dysponująca (daje nakaz, otrzymuje zgodę):", posty, b.Dysp, v => ChBs("Nastawnia dysponująca", id, x => x.Dysp = v));
            Combo("wyk", "Nastawnia wykonawcza (otrzymuje nakaz, daje zgodę):", posty, b.Wyk, v => ChBs("Nastawnia wykonawcza", id, x => x.Wyk = v));
        }

        // semafory nastawni, której przebiegi uzależnia blok
        string uzal = b.Uzalezniony;
        var semafory = zr.Semafory;
        // posterunek nieznany (gra bez „Przelicz”) – semafor na liście, żeby dało się go wybrać
        var swoje = semafory.Where(d => uzal == null || d.Post == null || d.Post == uzal).ToList();
        BsPanel.Children.Add(new TextBlock { Text = b.Rodzaj == ObrBlokStacyjny.NakazSz ? "Semafory (sygnał zastępczy po nakazie):" : $"Semafory – początek przebiegu pociągowego nastawni {(b.Rodzaj == ObrBlokStacyjny.Zgoda ? "otrzymującej zgodę" : "wykonawczej")}:", Margin = new Thickness(0, 4, 0, 2) });
        var sp = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        foreach (var d in swoje)
        {
            var cb = new CheckBox { Content = d.Nazwa + (d.Post == null && uzal != null ? " (?)" : ""), IsChecked = b.Sygnaly.Contains(d.Id), Margin = new Thickness(0, 0, 10, 2), Tag = d.Id,
                ToolTip = d.Post == null ? "Posterunek nieznany – zakładka Gra: „Przelicz” (F5) albo wybór posterunku" : null };
            cb.Click += (s, e) => ChBs("Semafory bloku stacyjnego", id, x => { x.Sygnaly.Remove(d.Id); if (cb.IsChecked == true) x.Sygnaly.Add(d.Id); });
            BsPola["syg:" + d.Nazwa] = cb; sp.Children.Add(cb);
        }
        if (swoje.Count == 0) sp.Children.Add(Note("brak semaforów w tym posterunku"));
        BsPanel.Children.Add(sp);
        if (semafory.Count > swoje.Count)
            BsPanel.Children.Add(Note($"Pozostałe semafory ({semafory.Count - swoje.Count}) należą do innych posterunków" + (zr.Gra ? " – posterunek elementu zmienia się w zakładce Gra." : ".")));
        if (b.Rodzaj != ObrBlokStacyjny.NakazSz)
        {
            var ex = new Expander { Header = $"Końce przebiegów ({(b.Konce.Count == 0 ? "każdy" : string.Join(", ", b.Konce.Select(k => zr.Semafor(k)?.Nazwa ?? k)))})", Margin = new Thickness(0, 0, 0, 6) };
            var kp = new WrapPanel();
            foreach (var d in semafory)
            {
                var cb = new CheckBox { Content = d.Nazwa, IsChecked = b.Konce.Contains(d.Id), Margin = new Thickness(0, 0, 10, 2) };
                cb.Click += (s, e) => ChBs("Końce przebiegów bloku stacyjnego", id, x => { x.Konce.Remove(d.Id); if (cb.IsChecked == true) x.Konce.Add(d.Id); });
                kp.Children.Add(cb);
            }
            ex.Content = kp; BsPanel.Children.Add(ex);
        }
        // zwrotnice warunku – nastawni dającej blok
        string daje = b.Rodzaj == ObrBlokStacyjny.Zgoda ? b.Wyk : b.Dysp;
        var zw = zr.Zwrotnice.Where(t => daje == null || t.Post == null || t.Post == daje).ToList();
        var exz = new Expander { Header = $"Zwrotnice warunku ({(b.Zwrotnice.Count == 0 ? "brak" : string.Join(", ", b.Zwrotnice.Select(z => (zr.Zwrotnica(z[..^1])?.Nazwa ?? "?") + z[^1])))})", Margin = new Thickness(0, 0, 0, 6),
            ToolTip = "Ie-20 § 19 ust. 3: warunek dania bloku; do zwrotu bloku zwrotnica zamknięta w tym położeniu" };
        var zp = new StackPanel();
        foreach (var t in zw)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 2) };
            row.Children.Add(new TextBlock { Text = t.Nazwa, MinWidth = 50, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
            var c = new ComboBox { Width = 60 };
            foreach (var x in new[] { "—", "+", "−" }) c.Items.Add(x);
            var cur = b.Zwrotnice.FirstOrDefault(z => z[..^1] == t.Id);
            c.SelectedIndex = cur == null ? 0 : cur[^1] == '+' ? 1 : 2;
            c.SelectionChanged += (s, e) => ChBs("Zwrotnice bloku stacyjnego", id, x => { x.Zwrotnice.RemoveAll(z => z[..^1] == t.Id); if (c.SelectedIndex > 0) x.Zwrotnice.Add(t.Id + (c.SelectedIndex == 1 ? "+" : "-")); });
            BsPola["zw:" + t.Nazwa] = c;
            row.Children.Add(c); zp.Children.Add(row);
        }
        if (zw.Count == 0) zp.Children.Add(Note("brak zwrotnic nastawni dającej blok"));
        exz.Content = zp; BsPanel.Children.Add(exz);
        // dodatkowe zgody (lit. g)
        var zgody = bloki.Where(x => x.Rodzaj == ObrBlokStacyjny.Zgoda && x.Id != id).ToList();
        if (b.Rodzaj != ObrBlokStacyjny.Zgoda && zgody.Count > 0)
        {
            BsPanel.Children.Add(new TextBlock { Text = "Dodatkowa zgoda innej nastawni wykonawczej (Ie-104 pkt 20 ust. 3 lit. g):" });
            var gp = new WrapPanel { Margin = new Thickness(0, 2, 0, 6) };
            foreach (var z in zgody)
            {
                var cb = new CheckBox { Content = z.Label, IsChecked = b.WymagaZgody.Contains(z.Id), Margin = new Thickness(0, 0, 10, 2) };
                cb.Click += (s, e) => ChBs("Dodatkowa zgoda", id, x => { x.WymagaZgody.Remove(z.Id); if (cb.IsChecked == true) x.WymagaZgody.Add(z.Id); });
                gp.Children.Add(cb);
            }
            BsPanel.Children.Add(gp);
        }
        // zgoda przeciwna – dwie nastawnie dysponujące (Ie-20 § 19 ust. 2); relacja symetryczna, wpisywana w obu blokach
        if (b.Rodzaj == ObrBlokStacyjny.Zgoda)
        {
            var przec = bloki.Where(x => x.Rodzaj == ObrBlokStacyjny.Zgoda && x.Id != id && x.Dysp == b.Wyk && x.Wyk == b.Dysp).ToList();
            BsPanel.Children.Add(new TextBlock { Text = "Zgoda przeciwna (dwie nastawnie dysponujące – Ie-20 § 19 ust. 2, czynna zgoda wyklucza przeciwną):", TextWrapping = TextWrapping.Wrap });
            var gp = new WrapPanel { Margin = new Thickness(0, 2, 0, 6) };
            foreach (var z in przec)
            {
                var cb = new CheckBox { Content = $"{z.Label} ({zr.Kod(z.Wyk)} → {zr.Kod(z.Dysp)})", IsChecked = b.Przeciwne.Contains(z.Id) || z.Przeciwne.Contains(id), Margin = new Thickness(0, 0, 10, 2) };
                cb.Click += (s, e) =>
                {
                    bool on = cb.IsChecked == true;
                    Doc.Change("Zgoda przeciwna", p =>
                    {
                        var x = p.BlokiStacyjne?.FirstOrDefault(q => q.Id == id); var y = p.BlokiStacyjne?.FirstOrDefault(q => q.Id == z.Id);
                        if (x == null || y == null) return;
                        x.Przeciwne.Remove(y.Id); y.Przeciwne.Remove(x.Id);
                        if (on) { x.Przeciwne.Add(y.Id); y.Przeciwne.Add(x.Id); }
                    });
                    RefreshBs();
                };
                BsPola["przec:" + z.Id] = cb; gp.Children.Add(cb);
            }
            if (przec.Count == 0) gp.Children.Add(Note("brak zgody w drugą stronę między tymi nastawniami („Para zgód” tworzy obie)"));
            BsPanel.Children.Add(gp);
        }
        Combo("zwrot", "Zwrot po wykorzystaniu:", ObrBlokStacyjny.Zwroty, b.Zwrot, v => ChBs("Zwrot bloku stacyjnego", id, x => x.Zwrot = v));
        foreach (var u in ObrBlokadaStacyjna.Uwagi(zr, b, bloki))
            BsPanel.Children.Add(new TextBlock { Text = "• " + u, Foreground = MissFg, TextWrapping = TextWrapping.Wrap });
    }

    void RamkiPanel(ObrBsZrodlo zr, ObrBlokStacyjny bs)
    {
        var o = Obraz; if (o == null) return;
        BsPanel.Children.Add(Header("Ramki na tym obrazie"));
        BsPanel.Children.Add(Note("„Postaw ramkę” i klik na obrazie – ramka z wybranym blokiem. Klik w ramkę – wybór, przeciągnięcie – przesunięcie. " +
                                  "W jednej ramce bloki jednego rodzaju (Ie-104: Oz | Dn… wyjazdu | Dn… wjazdu)."));
        var r = RamkaWybrana;
        var bp = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        bp.Children.Add(BsBtn("postaw", "Postaw ramkę", () => { View.StawianieRamkiBs = true; Message("Kliknij na obrazie lewy górny róg ramki"); }, "Następny klik na obrazie stawia ramkę z wybranym blokiem", bs != null));
        bool wRamce = r != null && bs != null && r.Wiersze.Any(w => w.Contains(bs.Id));
        bp.Children.Add(BsBtn("dodaj", "Dodaj blok do ramki", () => Ch("Blok w ramce", x => { if (x.RamkiBs?.FirstOrDefault(q => q.Id == r.Id) is { } q) { if (q.Wiersze.Count == 0) q.Wiersze.Add(new()); q.Wiersze[^1].Add(bs.Id); } }),
            "Wybrany blok na końcu ostatniego wiersza wybranej ramki", r != null && bs != null && !wRamce));
        bp.Children.Add(BsBtn("wiersz", "Nowy wiersz", () => Ch("Wiersz ramki", x => { if (x.RamkiBs?.FirstOrDefault(q => q.Id == r.Id) is { } q) q.Wiersze.Add(new() { bs.Id }); }),
            "Wybrany blok w nowym wierszu ramki (Ie-104 pkt 20 ust. 3 lit. e)", r != null && bs != null && !wRamce && r.Wiersze.Count < 2));
        bp.Children.Add(BsBtn("wyjmij", "Wyjmij blok", () => Ch("Blok poza ramką", x => { if (x.RamkiBs?.FirstOrDefault(q => q.Id == r.Id) is { } q) { foreach (var w in q.Wiersze) w.Remove(bs.Id); q.Wiersze.RemoveAll(w => w.Count == 0); if (q.Wiersze.Count == 0) x.RamkiBs.Remove(q); } }),
            "Wybrany blok poza ramką (pusta ramka znika)", wRamce));
        bp.Children.Add(BsBtn("grot", "Grot ↔", () => Ch("Zwrot ramki", x => { if (x.RamkiBs?.FirstOrDefault(q => q.Id == r.Id) is { } q) q.Kier = -q.Kier; }),
            "Ie-104 pkt 20 ust. 1 lit. b: grot w kierunku, dla którego otrzymywana jest zgoda lub wydawany jest nakaz", r != null));
        bp.Children.Add(BsBtn("usunRamke", "Usuń ramkę", () => { Ch("Usunięcie ramki", x => x.RamkiBs?.RemoveAll(q => q.Id == r.Id)); View.WybranaRamkaBs = null; }, "Usuwa wybraną ramkę (bloki zostają)", r != null));
        BsPanel.Children.Add(bp);
        if (r != null)
        {
            BsPanel.Children.Add(new TextBlock { Text = $"Wybrana ramka: {string.Join(" | ", r.Wiersze.Select(w => string.Join(" ", w.Select(View.EtykietaBs))))}, ({r.P[0]}, {r.P[1]}), grot {(r.Kier > 0 ? "w prawo" : "w lewo")}", TextWrapping = TextWrapping.Wrap });
            BsPanel.Children.Add(new TextBlock { Text = "Obraz posterunku (lit. c – ramka także w nastawni wykonawczej):", Margin = new Thickness(0, 4, 0, 0) });
            var poz = new List<(string Key, string Name)> { (null, "każdy obraz z tym miejscem") };
            poz.AddRange(zr.Posty);
            var c = new ComboBox { Margin = new Thickness(0, 2, 0, 6) };
            foreach (var p in poz) c.Items.Add(p.Name);
            c.SelectedIndex = Math.Max(0, poz.FindIndex(p => p.Key == r.Post));
            c.SelectionChanged += (s, e) => { var v = poz[Math.Max(0, c.SelectedIndex)].Key; if (v != r.Post) Ch("Posterunek ramki", x => { if (x.RamkiBs?.FirstOrDefault(q => q.Id == r.Id) is { } q) q.Post = v; }); };
            BsPola["ramkaPost"] = c; BsPanel.Children.Add(c);
        }
        int n = o.RamkiBs?.Count ?? 0;
        BsPanel.Children.Add(Note(n == 0 ? "Na tym obrazie nie ma ramek." : $"Ramek na tym obrazie: {n}."));
        View.InvalidateVisual();
    }
}
