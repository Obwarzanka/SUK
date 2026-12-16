// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Lcs.Model;
using LcsWidzew.UI;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Etap E3 (PLAN_EDYTOR_ZOBRAZOWANIA_V2.md § 5, § 8, § 10): paleta symboli z ikonami rysowanymi kodem pulpitu, klawisze 1…9 (kolejność wg Ie-104,
/// decyzja 2026-10-22), N / O / X – opisy, spacja – obrót, E – opis, menu PPM elementu, właściwości elementu, numer zwrotnicy i „+”.
/// </summary>
public partial class MainWindow
{
    /// <summary>Przyciski palety symboli (rodzaj → przycisk).</summary>
    public readonly Dictionary<string, ToggleButton> SymBtns = new();
    /// <summary>Pole wpisywania opisu na płótnie (plan § 5: „opis pojawia się w miejscu domyślnym, z kursorem do wpisania tekstu”).</summary>
    public readonly TextBox OpisEdit = new() { MinWidth = 60, FontFamily = new FontFamily("Consolas"), FontSize = 13, Visibility = Visibility.Collapsed, Padding = new Thickness(2, 0, 2, 0) };
    readonly Canvas overlay = new() { ClipToBounds = true };
    /// <summary>Edytowany opis: element, numer opisu.</summary>
    (string El, int Idx)? opisFor;
    DateTime opisOd;
    /// <summary>Pole opisu otwarte – klawisze trafiają do niego, nie do skrótów palety.</summary>
    public bool OpisOtwarty => opisFor != null && OpisEdit.Visibility == Visibility.Visible;

    void FokusOpisu()
    {
        if (!OpisOtwarty || OpisEdit.IsKeyboardFocusWithin) return;
        OpisEdit.Focus(); Keyboard.Focus(OpisEdit);
    }

    /// <summary>Płótno z warstwą pola opisu.</summary>
    UIElement BuildCanvas()
    {
        var g = new Grid();
        g.Children.Add(View);
        overlay.Children.Add(OpisEdit);
        g.Children.Add(overlay);
        g.Children.Add(SzkicBar);
        overlay.IsHitTestVisible = true; overlay.Background = null;
        OpisEdit.KeyDown += (s, e) =>
        {
            if (e.Key == Key.Enter) { CommitOpis(); e.Handled = true; }
            else if (e.Key == Key.Escape) { CloseOpis(); e.Handled = true; }
        };
        // fokus zabrany zaraz po otwarciu pola (klik na płótnie, odświeżenie paneli) – pole zostaje otwarte; później utrata fokusu zatwierdza opis
        // (uwaga właściciela 2026-10-22: „numeru toru nie mogę dodać” – pole zatwierdzało się puste, a cyfry działały jak skróty palety)
        OpisEdit.LostKeyboardFocus += (s, e) =>
        {
            if (opisFor == null) return;
            if (e.NewFocus is not TextBox && (DateTime.UtcNow - opisOd).TotalSeconds < 0.6) { Dispatcher.BeginInvoke(DispatcherPriority.Input, FokusOpisu); return; }
            CommitOpis();
        };
        return g;
    }

    void BuildSymbolePalette(StackPanel sp, ObrStyl styl)
    {
        sp.Children.Add(new TextBlock { Text = "Symbole", FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 10, 0, 4) });
        foreach (var poz in styl.Paleta)
        {
            var (typ, nazwa, klawisz) = (poz.Typ, poz.Nazwa, poz.Klawisz);
            if (poz.Dzial != null) sp.Children.Add(new TextBlock { Text = poz.Dzial, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 10, 0, 4) });
            var row = PaletteRow(nazwa, klawisz);
            var ic = new Image { Source = StylRysunku.Dla(styl.Wyglad).Ikona(typ), Width = 30, Height = 18, Margin = new Thickness(0, 0, 6, 0) };
            var grid = new DockPanel(); DockPanel.SetDock(ic, System.Windows.Controls.Dock.Left); grid.Children.Add(ic); grid.Children.Add(row);
            var b = new ToggleButton { Content = grid, Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(4, 2, 6, 2), Margin = new Thickness(0, 1, 0, 1),
                ToolTip = typ == ObrSymbole.Linia ? $"{nazwa} ({klawisz}): klikaj kolejne punkty, koniec – dwuklik, Enter albo PPM; przerywana albo ciągła – Właściwości (np. ramka okręgu)"
                    : typ == ObrSymbole.Chlebek ? $"{nazwa} ({klawisz}): klik na torze albo w dowolnym miejscu, potem opis (np. 300k) i Enter; spacja – półkole pod torem"
                    : $"{nazwa} ({klawisz}): klik na torze – wstawienie" + (ObrSymbole.Kierunkowy(typ) ? "; ostrze w stronę środka obrazu, spacja – odwrotnie" : "") + (ObrSymbole.RolaOpisu(typ) != null ? "; potem wpisz opis i Enter" : "") };
            var t = typ;
            b.Click += (s, e) => SetSymbol(t);
            SymBtns[typ] = b;
            sp.Children.Add(b);
        }
    }

    /// <summary>Klocki szlaku (etap E6): koniec szlaku, odstępy SBL, okno numeru pociągu – klik przy końcu toru szlakowego / w miejscu okna.</summary>
    void BuildKlockiSzlaku(StackPanel sp, ObrStyl styl)
    {
        foreach (var (typ, nazwa, tip) in new[]
        {
            (ObrSymbole.KoniecSzlaku, "koniec szlaku", "Koniec szlaku: klik przy końcu toru szlakowego – strzałka blokady, semafor wjazdowy (gdy go nie ma) i nazwa sąsiedniej stacji (po F8 – z UT); szlak wewnętrzny z obiema stacjami na obrazie – klik na torze szlaku przy stacji (strzałka i semafor, spacja – druga stacja); dalej zwykłe elementy"),
            (ObrSymbole.OdstepySbl, "odstępy SBL", "Odstępy SBL: klik przy końcu toru szlakowego – rząd pól w osi toru i kolumna dalszych pól przy krawędzi (jak GrM); szlak wewnętrzny – klik na torze szlaku, pola idą w stronę stacji (spacja – w drugą); liczba pól i kierunek kolumny – w Właściwościach; po F8 pola dostają odstępy i semafory odstępowe z UT"),
            (ObrSymbole.StrzalkaBlokady, "strzałka blokady", "Sama strzałka blokady: klik na torze szlaku (np. przy drugiej stacji szlaku wewnętrznego); po F8 – szlak z UT"),
            (ObrSymbole.PolePip, "okno numeru pociągu", "Okno numeru pociągu dla szlaku (PIP): klik w miejscu okna; na pulpicie czerwone z numerem odstępu i pociągu, gdy szlak zajęty (tylko posterunek z PIP)"),
        }.Where(k => styl.Zna(k.Item1)))
        {
            var ic = new Image { Source = StylRysunku.Dla(styl.Wyglad).Ikona(typ), Width = 30, Height = 18, Margin = new Thickness(0, 0, 6, 0) };
            var grid = new DockPanel(); DockPanel.SetDock(ic, System.Windows.Controls.Dock.Left); grid.Children.Add(ic); grid.Children.Add(PaletteRow(nazwa, ""));
            var b = new ToggleButton { Content = grid, Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(4, 2, 6, 2), Margin = new Thickness(0, 1, 0, 1), ToolTip = tip };
            var t = typ;
            b.Click += (s, e) => SetSymbol(t);
            SymBtns[typ] = b;
            sp.Children.Add(b);
        }
    }

    /// <summary>
    /// Klocek „koniec szlaku” (decyzja właściciela 2026-10-22): przy końcu toru <paramref name="wezel"/> – strzałka blokady za odstępami (albo 60 j. od końca),
    /// semafor wjazdowy 40 j. dalej w stronę stacji (gdy na tym odcinku nie ma jeszcze semafora wjazdowego), nazwa sąsiedniej stacji pod torem (pusta – F8
    /// wpisze ją z UT). Wynik – zwykłe elementy do edycji.
    /// </summary>
    /// <summary>Wskaźnik stacji: posterunek UT (bez wpisu – pierwszy posterunek obrazu).</summary>
    void WskaznikWlasciwosci(ObrElement el)
    {
        var posty = Doc?.Ut?.Posts.Where(p => Obraz.Posterunki.Contains(p.Id)).ToList() ?? new();
        if (posty.Count == 0) posty = Doc?.Ut?.Posts.ToList() ?? new();
        var cb = new ComboBox { Margin = new Thickness(0, 2, 0, 8) };
        cb.Items.Add("pierwszy posterunek obrazu");
        foreach (var p in posty) cb.Items.Add($"{p.Kod} – {p.Nazwa}");
        cb.SelectedIndex = el.Post == null ? 0 : Math.Max(0, posty.FindIndex(p => p.Id == el.Post) + 1);
        cb.SelectionChanged += (s, e) =>
        {
            var id = cb.SelectedIndex <= 0 ? null : posty[cb.SelectedIndex - 1].Id;
            if (Obraz.Elementy.FirstOrDefault(x => x.Id == el.Id) is ObrElement w && w.Post != id) Ch("Wskaźnik stacji: posterunek", q => q.Elementy.First(x => x.Id == el.Id).Post = id);
        };
        PropPanel.Children.Add(Label("Posterunek (kreska życia, napięcie, przestawianie zwrotnic)")); PropPanel.Children.Add(cb);
        if (el.Styl != ObrSymbole.WskNapiecie) return;
        // A / V: granica zwrotnic przestawianych naraz – po jej osiągnięciu „A max” (A jasnoczerwone, wzór SPE)
        var box = new TextBox { Text = el.Naraz > 0 ? el.Naraz.ToString() : "", Margin = new Thickness(0, 2, 0, 8), ToolTip = "Puste – bez stanu „A max”" };
        void Commit()
        {
            var t = box.Text.Trim();
            int? n = t.Length == 0 ? null : int.TryParse(t, out var v) && v >= 1 && v <= 99 ? v : -1;
            if (n == -1) { Message("Zwrotnic naraz: liczba 1–99 albo puste pole"); return; }
            if (Obraz.Elementy.FirstOrDefault(x => x.Id == el.Id) is ObrElement w && w.Naraz != n) Ch("Wskaźnik A / V: zwrotnic naraz", q => q.Elementy.First(x => x.Id == el.Id).Naraz = n);
        }
        box.LostFocus += (s, e) => Commit();
        box.KeyDown += (s, e) => { if (e.Key == Key.Enter) Commit(); };
        PropPanel.Children.Add(Label("Zwrotnic przestawianych naraz („A max”; puste – bez granicy)")); PropPanel.Children.Add(box);
    }

    public ObrElement KlocekKoniecSzlaku(string wezel, double tNa = 0, int kNa = 1)
    {
        var o = Obraz;
        if (ObrGraf.Odcinek(o, wezel) != null) return KoniecSzlakuNaTorze(wezel, tNa, kNa);
        var w = ObrGraf.Wezel(o, wezel);
        var e = w == null ? null : ObrGraf.Przy(o, wezel).FirstOrDefault();
        if (e == null) { Message("Koniec szlaku: kliknij przy końcu toru"); return null; }
        string semId = null;
        Ch("Klocek: koniec szlaku", q =>
        {
            var qe = ObrGraf.Odcinek(q, e.Id); var qw = ObrGraf.Wezel(q, wezel);
            var (a, b) = ObrGraf.Konce(q, qe);
            double len = Math.Sqrt(Math.Pow(b[0] - a[0], 2) + Math.Pow(b[1] - a[1], 2));
            var od = q.Elementy.FirstOrDefault(x => x.Typ == ObrSymbole.OdstepySbl && x.Na == wezel);
            var odl = q.Styl.KoniecSzlakuOdl;
            var przyOd = od != null ? q.Styl.KoniecPrzyOdstepach((od.Pola ?? 0) * ObrSymbole.DlPolaSbl(q, od)) : ((double, double)?)null;
            double d0 = przyOd?.Item1 ?? odl.Strzalka;
            // położenie T na odcinku w odległości d od końca toru (węzła)
            double T(double d) { double f = Math.Clamp(d / Math.Max(1, len), 0.02, 0.95); return qe.A == wezel ? f : 1 - f; }
            int kierDoStacji = qe.A == wezel ? 1 : -1;
            q.Elementy.Add(new ObrElement { Typ = ObrSymbole.StrzalkaBlokady, Na = qe.Id, T = T(d0), Kier = kierDoStacji });
            if (!q.Elementy.Any(x => x.Typ == ObrSymbole.Semafor && x.Na == qe.Id && ObrSymbole.Wjazdowy(x.Styl)))
            {
                var sem = ObrSymbole.Nowy(q, ObrSymbole.Semafor, qe.Id, T(przyOd?.Item2 ?? d0 + odl.Semafor), kierDoStacji);
                sem.Styl = ObrSymbole.SemWjazdowy;
                sem.Opisy[0].D = ObrSymbole.OpisDomyslny(q, sem);
                semId = sem.Id;
            }
            if (odl.OpisOdcinka > 0 && !q.Elementy.Any(x => x.Typ == ObrSymbole.OpisOdcinka && x.Na == qe.Id))
                ObrSymbole.Nowy(q, ObrSymbole.OpisOdcinka, qe.Id, T(odl.OpisOdcinka), kierDoStacji);      // opis odcinka szlaku (np. it1F) – nazwę wpisuje człowiek
            int ux = Math.Sign(qe.A == wezel ? b[0] - a[0] : a[0] - b[0]);
            var nap = ObrSymbole.Nowy(q, ObrSymbole.Napis, null, 0, 1, new[] { ZobTory.Grid(qw.P[0] + ux * 40, 8), ZobTory.Grid(qw.P[1] + 40, 8) });
            nap.Styl = ZobNapis.Sasiad;
        });
        Message("Koniec szlaku: strzałka blokady" + (semId != null ? ", semafor wjazdowy" : "") + " i nazwa sąsiada (po F8 – z UT)" + (semId != null ? " – wpisz nazwę semafora i Enter" : ""));
        if (semId != null) { View.Select(null, null, new[] { semId }); EdytujOpis(semId); }
        return semId == null ? null : Obraz.Elementy.FirstOrDefault(x => x.Id == semId);
    }

    /// <summary>
    /// Koniec szlaku wewnętrznego, gdy obie stacje są na obrazie (tor szlaku bez końca): strzałka blokady w klikniętym miejscu, semafor wjazdowy 40 j. w stronę
    /// stacji <paramref name="k"/> (gdy do najbliższego rozjazdu nie ma żadnego); bez nazwy sąsiada – druga stacja jest na obrazie.
    /// </summary>
    ObrElement KoniecSzlakuNaTorze(string odc, double t, int k)
    {
        string semId = null;
        Ch("Klocek: koniec szlaku", q =>
        {
            var qe = ObrGraf.Odcinek(q, odc);
            var (a, b) = ObrGraf.Konce(q, qe);
            double len = Math.Max(1, Math.Sqrt(Math.Pow(b[0] - a[0], 2) + Math.Pow(b[1] - a[1], 2)));
            q.Elementy.Add(new ObrElement { Typ = ObrSymbole.StrzalkaBlokady, Na = qe.Id, T = t, Kier = k });
            if (!ObrSymbole.WjazdowyDalej(q, qe, t, k))
            {
                var sem = ObrSymbole.Nowy(q, ObrSymbole.Semafor, qe.Id, Math.Clamp(t + k * q.Styl.KoniecSzlakuOdl.Semafor / len, 0.02, 0.98), k);
                sem.Styl = ObrSymbole.SemWjazdowy;
                sem.Opisy[0].D = ObrSymbole.OpisDomyslny(q, sem);
                semId = sem.Id;
            }
        });
        Message("Koniec szlaku wewnętrznego: strzałka blokady" + (semId != null ? " i semafor wjazdowy – wpisz nazwę semafora i Enter" : " (semafor wjazdowy już jest)") + "; przy drugiej stacji – to samo (spacja zmienia stronę)");
        if (semId != null) { View.Select(null, null, new[] { semId }); EdytujOpis(semId); }
        return semId == null ? null : Obraz.Elementy.FirstOrDefault(x => x.Id == semId);
    }

    /// <summary>Odstępy SBL w środku toru szlaku (szlak wewnętrzny): tor dzieli się w klikniętym punkcie, pola idą w stronę stacji <paramref name="k"/>, bez kolumny.</summary>
    ObrElement OdstepyNaTorze(string odc, int[] p, int k)
    {
        ObrElement el = null;
        Ch("Wstawienie: odstępy SBL", q =>
        {
            var qe = ObrGraf.Odcinek(q, odc);
            int kw = ObrSymbole.KierWezla(q, qe, k);
            var w = ObrGraf.Podziel(q, qe, p);
            if (q.Elementy.Any(x => x.Typ == ObrSymbole.OdstepySbl && x.Na == w.Id)) return;
            el = ObrSymbole.Nowy(q, ObrSymbole.OdstepySbl, w.Id, 0, kw);
            el.Rozm = new[] { 0, -1 };
        });
        if (el == null) { Message("Odstępy SBL już są w tym miejscu"); return null; }
        View.Select(null, null, new[] { el.Id });
        Message("Odstępy SBL na torze szlaku: pola w stronę stacji (spacja – w drugą); liczba pól – we Właściwościach");
        return el;
    }

    public void SetSymbol(string typ)
    {
        if (Obraz != null && !Styl.Zna(typ)) { Message($"Symbol „{ObrSymbole.NazwaTypu(typ)}” nie występuje w stylu {Styl.Nazwa}"); return; }
        View.SymbolTyp = typ; View.SymbolOdwroc = false;
        View.Tool = ObrTool.Symbol;
        // nowe wstawianie – spacja nie obraca symbolu zaznaczonego wcześniej
        View.Select(View.SelW.ToList(), View.SelE.ToList(), null);
        if (typ == ObrSymbole.Linia) { Message("Linia: klikaj kolejne punkty; koniec – dwuklik, Enter albo PPM; Backspace – cofnij punkt; Esc – przerwij"); return; }
        if (typ == ObrSymbole.Chlebek) { Message("Chlebek: klik na torze albo w dowolnym miejscu, potem opis (np. 300k); spacja – półkole pod torem; PPM / Esc – Wskaż"); return; }
        Message($"{ObrSymbole.NazwaTypu(typ)}: " + (ObrSymbole.Wolny(typ) ? "klik w miejscu" : typ == ObrSymbole.Koziol ? "klik przy końcu toru" : "klik na torze")
            + (ObrSymbole.Kierunkowy(typ) ? "; spacja – ostrze w drugą stronę" : "") + "; PPM / Esc – Wskaż");
    }

    void InitSymbole()
    {
        ObrSymbole.PowtorzenieZGry = (ob, el) => MapaGry?.Gra(ob, ObrMapaGry.Elementy, el) is string g && g.Length > 0 && g != ObrMapaGry.Bez;
        View.NazwaPosterunku = id => Doc?.Ut?.Posts.FirstOrDefault(p => p.Id == id) is UtPost up ? (up.Nazwa.Length > 0 ? up.Nazwa : up.Kod) : null;
        View.PowtorzenieInfo = id => ObrPowtorzenia.Rodzaj(Doc?.Ut, id) is string r ? (r, ObrPowtorzenia.Sygnal(Doc.Ut, id)?.Typ, ObrPowtorzenia.Sygnal(Doc.Ut, id)?.Styl) : null;
        View.SymbolPlaced += (typ, na, t, kier, p) =>
        {
            if (typ == ObrSymbole.Koziol && Obraz.Elementy.Any(x => x.Typ == ObrSymbole.Koziol && x.Na == na)) { Message("Kozioł już stoi na tym końcu toru"); return; }
            if (typ == ObrSymbole.KoniecSzlaku) { KlocekKoniecSzlaku(na, t, kier); return; }
            if (typ == ObrSymbole.IkonaNastawni)
            {
                // ikona nastawni = napis w odmianie „nastawnia”: ikona i skrót posterunku w cudzysłowie; wielkość – Właściwości / Ctrl + +/−
                ObrElement nn = null;
                Ch("Wstawienie: ikona nastawni", o => { nn = ObrSymbole.Nowy(o, ObrSymbole.Napis, null, 0, 1, p); nn.Styl = ZobNapis.Nastawnia; });
                View.Select(null, null, new[] { nn.Id });
                EdytujOpis(nn.Id);
                Message("Ikona nastawni: wpisz skrót posterunku (np. KO) i Enter; wielkość – Właściwości albo Ctrl + + / Ctrl + −");
                return;
            }
            if (typ == ObrSymbole.OdstepySbl && ObrGraf.Odcinek(Obraz, na) != null) { OdstepyNaTorze(na, p, kier); return; }
            if (typ == ObrSymbole.OdstepySbl && Obraz.Elementy.Any(x => x.Typ == ObrSymbole.OdstepySbl && x.Na == na)) { Message("Odstępy SBL już są przy tym końcu toru"); return; }
            if (typ == ObrSymbole.PowtorzenieStanu)
            {
                // powtórzenie stanu: najpierw urządzenie (Właściwości), napis podpowiada się z jego nazwy
                ObrElement pw = null;
                Ch("Wstawienie: powtórzenie stanu", o => pw = ObrSymbole.Nowy(o, typ, na, t, kier, na == null ? p : null));
                View.Select(null, null, new[] { pw.Id });
                Message("Powtórzenie stanu: wskaż urządzenie we Właściwościach (np. semafor wjazdowy stacji sąsiedniej); spacja – symbol w drugą stronę");
                return;
            }
            ObrElement el = null;
            Ch($"Wstawienie: {ObrSymbole.NazwaTypu(typ)}", o => el = ObrSymbole.Nowy(o, typ, na, t, kier, p));
            if (el == null) return;
            View.Select(null, null, new[] { el.Id });
            if (ObrSymbole.RolaOpisu(typ) != null) EdytujOpis(el.Id);
            else Message($"Wstawiono: {ObrSymbole.NazwaTypu(typ)}");
        };
        View.LiniaDone += pts =>
        {
            ObrElement ln = null;
            Ch("Wstawienie: linia", o => { ln = ObrSymbole.Nowy(o, ObrSymbole.Linia, null, 0, 1, pts[0]); ObrSymbole.UstawPunktyLinii(ln, pts); });
            View.Select(null, null, new[] { ln.Id });
            Message($"Linia: {pts.Count} punkty; przerywana albo ciągła – Właściwości; następna – klikaj dalej (Esc – Wskaż)");
        };
        View.ElementNaInnyOdcinek += (id, na, t, k) => Ch("Przesunięcie symbolu", o => { var el = o.Elementy.FirstOrDefault(x => x.Id == id); if (el == null || ObrGraf.Odcinek(o, na) == null) return; el.Na = na; el.T = t; el.Kier = k; });
        View.ElementMoved += (id, t, p) => Ch("Przesunięcie symbolu", o => { var el = o.Elementy.FirstOrDefault(x => x.Id == id); if (el == null) return; if (p != null) el.P = p; else el.T = t; });
        View.ElementResized += UstawRozmiar;
        View.OpisMoved += (id, idx, d) => Ch("Przesunięcie opisu", o => { var el = o.Elementy.FirstOrDefault(x => x.Id == id); if (el != null && idx < el.Opisy.Count) el.Opisy[idx].D = d; });
        View.ElementMenuAt += (p, id) =>
        {
            LastMenu = ElementMenu(id);
            if (LastMenu.Items.Count == 0 || NoPrompt) return;
            LastMenu.PlacementTarget = View; LastMenu.IsOpen = true;
        };
        View.ViewChanged += PlaceOpisEdit;
    }

    /// <summary>
    /// Powtórzenie stanu: wybór urządzenia z UT (wszystkie posterunki – także stacja sąsiednia w tym samym projekcie UT). Pusty napis
    /// dostaje nazwę urządzenia.
    /// </summary>
    void PowtorzenieWlasciwosci(ObrElement el)
    {
        var ut = Doc?.Ut;
        var opts = new List<(string Id, string Opis)> { (null, "(nie wskazano)") };
        opts.AddRange(ObrPowtorzenia.Obiekty(ut));
        if (!string.IsNullOrEmpty(el.Powtarza) && !opts.Any(x => x.Id == el.Powtarza)) opts.Add((el.Powtarza, "(usunięte z UT)"));
        PropPanel.Children.Add(Label("Powtarza stan urządzenia"));
        var cb = new ComboBox { Margin = new Thickness(0, 2, 0, 4), IsEditable = true, IsTextSearchEnabled = true,
            ToolTip = "Urządzenie, którego stan pokazuje powtórzenie: sygnalizator (sygnał), zwrotnica (położenie), odcinek i szlak (zajętość), wykolejnica; wpisz początek nazwy, by szukać" };
        foreach (var (_, n) in opts) cb.Items.Add(n);
        cb.SelectedIndex = Math.Max(0, opts.FindIndex(x => x.Id == el.Powtarza));
        cb.SelectionChanged += (s, e) =>
        {
            if (cb.SelectedIndex < 0 || opts[cb.SelectedIndex].Id == el.Powtarza) return;
            var id = opts[cb.SelectedIndex].Id;
            UstawPowtorzenie(el.Id, id);
        };
        PropPanel.Children.Add(cb);
        PropPanel.Children.Add(Note("Na pulpicie symbol urządzenia w barwie jego stanu (sygnalizator – pusty trójkąt jak WJ / WY); nie przyjmuje poleceń. Spacja – w drugą stronę."
            + (MapaGry != null ? " Stacja z gry: zamiast urządzenia z UT wskaż obiekt gry niżej (np. semafor wjazdowy sąsiada) – pulpit zdalny weźmie jego stan i barwę z gry." : "")));
    }

    /// <summary>Powtórzenie stanu: urządzenie UT (null – żadne); pusty napis – nazwa urządzenia.</summary>
    public void UstawPowtorzenie(string elId, string utId)
    {
        Ch("Powtórzenie stanu – urządzenie", q =>
        {
            var e = q.Elementy.First(x => x.Id == elId);
            e.Powtarza = utId;
            if (utId != null && e.Opisy.Count > 0 && string.IsNullOrWhiteSpace(e.Opisy[0].Tekst)) e.Opisy[0].Tekst = ObrPowtorzenia.NapisDomyslny(Doc?.Ut, utId);
        });
        Message(utId == null ? "Powtórzenie stanu bez urządzenia" : $"Powtórzenie stanu: {ObrPowtorzenia.Opis(Doc?.Ut, utId)} (Ctrl+Z cofa)");
    }

    /// <summary>Klawisze symboli (plan § 8): 1…9, N, O, X – symbol z palety, spacja – obrót, E – opis; true – obsłużony.</summary>
    internal bool SymbolKey(Key k)
    {
        var znak = k is >= Key.D1 and <= Key.D9 ? (char)('1' + (k - Key.D1)) : k is >= Key.NumPad1 and <= Key.NumPad9 ? (char)('1' + (k - Key.NumPad1)) : k is >= Key.A and <= Key.Z ? (char)('A' + (k - Key.A)) : '\0';
        if (znak != '\0' && Styl.Paleta.FirstOrDefault(p => p.Klawisz == znak.ToString()) is { } poz) { SetSymbol(poz.Typ); return true; }
        switch (k)
        {
            case Key.Space: Obroc(); return true;
            case Key.E: EdytujZaznaczony(); return true;
        }
        return false;
    }

    /// <summary>
    /// Spacja: w narzędziu Symbol – następne symbole ostrzem w drugą stronę (widać na cieniu pod kursorem); we Wskaż – zaznaczone symbole
    /// (opis w miejscu domyślnym przechodzi na drugą stronę toru).
    /// </summary>
    public void Obroc()
    {
        if (Obraz == null || OdbijKlocek()) return;
        // także strzałka blokady i odstępy SBL w środku toru (strona stacji)
        var ids = View.SelEl.Where(id => Obraz.Elementy.FirstOrDefault(x => x.Id == id) is ObrElement el && (ObrSymbole.Kierunkowy(el.Typ) || el.Typ is ObrSymbole.StrzalkaBlokady or ObrSymbole.Chlebek
            || el.Typ == ObrSymbole.OdstepySbl && el.Na != null && ObrGraf.Przy(Obraz, el.Na).Count == 2)).ToList();
        if (View.Tool == ObrTool.Symbol)
        {
            // narzędzie symbolu: obraca właśnie wstawiony symbol (zaznaczony) i ustawia ten kierunek dla następnych (uwaga właściciela 2026-10-22:
            // „obracanie nie działa” – wcześniej spacja zmieniała tylko następne symbole)
            View.SymbolOdwroc = !View.SymbolOdwroc; View.InvalidateVisual();
            if (ids.Count == 0)
            {
                Message(View.SymbolOdwroc ? "Następne symbole ostrzem od środka obrazu (spacja – z powrotem)" : "Następne symbole ostrzem w stronę środka obrazu");
                return;
            }
        }
        if (ids.Count == 0) { Message("Obrót: zaznacz symbol z kierunkiem (semafor, tarcza, powtarzacz, PK) i naciśnij spację"); return; }
        Ch("Obrót symbolu", o =>
        {
            foreach (var el in o.Elementy.Where(x => ids.Contains(x.Id)))
            {
                var stary = ObrSymbole.OpisDomyslny(o, el);
                el.Kier = -el.Kier;
                var nowy = ObrSymbole.OpisDomyslny(o, el);
                foreach (var d in el.Opisy.Where(d => d.D[0] == stary[0] && d.D[1] == stary[1])) d.D = nowy;
            }
        });
        Message($"Obrócono: {ids.Count}");
    }

    /// <summary>E: opis zaznaczonego elementu; zaznaczony rozjazd bez numeru – nowy numer zwrotnicy.</summary>
    public void EdytujZaznaczony()
    {
        if (Obraz == null) return;
        if (View.SelEl.Count == 1) { EdytujOpis(View.SelEl.First()); return; }
        if (View.SelW.Count == 1 && View.SelE.Count == 0) NumerZwrotnicy(View.SelW.First());
    }

    /// <summary>Numer zwrotnicy w węźle rozjazdu: istniejący – do poprawy, brak – nowy element w miejscu domyślnym (jak na pulpicie).</summary>
    public void NumerZwrotnicy(string wezel)
    {
        if (ObrGraf.RodzajWezla(Obraz, wezel) != ObrGraf.Rodzaj.Rozjazd) { Message("Numer zwrotnicy stawia się w węźle rozjazdu"); return; }
        var el = ObrSymbole.ZwrotnicaW(Obraz, wezel);
        if (el == null) Ch("Numer zwrotnicy", o => el = ObrSymbole.Nowy(o, ObrSymbole.Zwrotnica, wezel, 0, 1));
        View.Select(null, null, new[] { el.Id });
        EdytujOpis(el.Id);
    }

    /// <summary>Pole opisu na płótnie w miejscu opisu (Enter – zapis, Esc – bez zmian).</summary>
    public void EdytujOpis(string id, int idx = 0)
    {
        var el = Obraz?.Elementy.FirstOrDefault(x => x.Id == id);
        if (el == null) return;
        if (el.Opisy.Count == 0)
        {
            Ch("Opis", o => { var e = o.Elementy.First(x => x.Id == id); e.Opisy.Add(new ObrOpis { Rola = ObrSymbole.Nazwa, D = ObrSymbole.OpisDomyslny(o, e) }); });
            el = Obraz.Elementy.First(x => x.Id == id);
        }
        int i = Math.Min(idx, el.Opisy.Count - 1);
        opisFor = (id, i);
        OpisEdit.Text = el.Opisy[i].Tekst;
        OpisEdit.Visibility = Visibility.Visible;
        PlaceOpisEdit();
        Message($"{ObrSymbole.NazwaTypu(el.Typ)}: wpisz {(el.Opisy[i].Rola == ObrSymbole.Nazwa ? "nazwę" : "numer")} i Enter (Esc – bez zmian)");
        opisOd = DateTime.UtcNow;
        OpisEdit.Focus(); OpisEdit.SelectAll();
        // po obsłużeniu kliknięcia (MouseDown płótna, odświeżenie paneli) fokus jeszcze raz w polu
        Dispatcher.BeginInvoke(DispatcherPriority.Input, FokusOpisu);
    }

    void PlaceOpisEdit()
    {
        if (opisFor is not var (id, idx) || Obraz?.Elementy.FirstOrDefault(x => x.Id == id) is not ObrElement el || idx >= el.Opisy.Count) return;
        if (ObrView.OpisPkt(Obraz, el, el.Opisy[idx], idx) is not var (x, y)) return;
        var s = View.ToScreen(x, y);
        Canvas.SetLeft(OpisEdit, s.X - 30); Canvas.SetTop(OpisEdit, s.Y - 11);
    }

    public void CommitOpis()
    {
        if (opisFor is not var (id, idx)) return;
        var t = OpisEdit.Text.Trim();
        CloseOpis();
        Ch("Opis", o => { var el = o.Elementy.FirstOrDefault(x => x.Id == id); if (el != null && idx < el.Opisy.Count) el.Opisy[idx].Tekst = t; });
        Message(t.Length > 0 ? $"Opis „{t}”" : "Opis pusty");
    }

    void CloseOpis()
    {
        opisFor = null; OpisEdit.Visibility = Visibility.Collapsed;
        View.Focus();
    }

    // ------------------------------------------------------------------ menu i właściwości elementu
    public ContextMenu ElementMenu(string id)
    {
        var m = new ContextMenu();
        var el = Obraz?.Elementy.FirstOrDefault(x => x.Id == id);
        if (el == null) return m;
        if (ObrSymbole.Kierunkowy(el.Typ)) m.Items.Add(Item("Obróć (Spacja)", Obroc));
        if (el.Opisy.Count > 0 || ObrSymbole.RolaOpisu(el.Typ) != null) m.Items.Add(Item("Opis… (E)", () => EdytujOpis(id)));
        if (el.Opisy.Count > 0) m.Items.Add(Item("Opis w miejscu domyślnym", () => Ch("Opis w miejscu domyślnym", o => { var e = o.Elementy.First(x => x.Id == id); foreach (var d in e.Opisy) d.D = ObrSymbole.OpisDomyslny(o, e); })));
        foreach (var (styl, nazwa) in Odmiany(el.Typ))
        {
            if (m.Items.Count > 0 && styl == Odmiany(el.Typ)[0].Styl) m.Items.Add(new Separator());
            var s = styl;
            m.Items.Add(Item(nazwa, () => UstawStylEl(id, s), (el.Styl ?? Odmiany(el.Typ)[0].Styl) == s));
        }
        // podział toru w miejscu symbolu (np. izolacja przy semaforze) – PPM na symbolu trafia w symbol, nie w tor, więc „Podziel tor tutaj” nie było jak wybrać
        if (el.Na != null && ObrGraf.Odcinek(Obraz, el.Na) is ObrOdcinek pod)
        {
            var (a, b) = ObrGraf.Konce(Obraz, pod);
            double x = a[0] + (b[0] - a[0]) * el.T, y = a[1] + (b[1] - a[1]) * el.T;
            var q = Styl.NaOdcinku(a, b, x, y, Doc.P.Siatka);
            m.Items.Add(new Separator());
            m.Items.Add(Item("Podziel tor przy symbolu", () => PodzielTor(pod.Id, q)));
        }
        m.Items.Add(new Separator());
        m.Items.Add(Item("Usuń (Del)", DeleteSel));
        return m;
    }

    /// <summary>Odstępy SBL – liczba pól w rzędzie i w kolumnie, kierunek kolumny (opisy pól – wyżej, po kolei od stacji).</summary>
    void OdstepyWlasciwosci(ObrElement el)
    {
        var r = ObrSymbole.Rozmiar(el);
        var sbl = Styl.Sbl;
        PropPanel.Children.Add(Label(sbl.Kolumna ? "Pól w rzędzie, w kolumnie" : "Pól w rzędzie"));
        var box = new TextBox { Text = sbl.Kolumna ? $"{el.Pola ?? 0}, {r[0]}" : $"{el.Pola ?? 0}", Margin = new Thickness(0, 2, 0, 4) };
        void Commit()
        {
            var v = box.Text.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => int.TryParse(x, out var n) ? n : -1).ToArray();
            if (!sbl.Kolumna)
            {
                if (v.Length != 1 || v[0] < 1 || v[0] > 12) { Message("Odstępy SBL: pól w rzędzie 1–12"); return; }
                UstawPolaSbl(el.Id, v[0], null, null); return;
            }
            if (v.Length != 2 || v[0] < 1 || v[0] > 12 || v[1] < 0 || v[1] > 12) { Message("Odstępy SBL: pól w rzędzie 1–12, w kolumnie 0–12"); return; }
            UstawPolaSbl(el.Id, v[0], v[1], null);
        }
        box.LostFocus += (s, e) => Commit();
        box.KeyDown += (s, e) => { if (e.Key == Key.Enter) Commit(); };
        PropPanel.Children.Add(box);
        if (sbl.Kolumna)
        {
            var cb = new ComboBox { Margin = new Thickness(0, 2, 0, 8) };
            cb.Items.Add("kolumna w górę"); cb.Items.Add("kolumna w dół");
            cb.SelectedIndex = r[1] < 0 ? 0 : 1;
            cb.SelectionChanged += (s, e) => UstawPolaSbl(el.Id, null, null, cb.SelectedIndex == 0 ? -1 : 1);
            PropPanel.Children.Add(cb);
        }
        PropPanel.Children.Add(Label($"Długość pola [j.] (domyślnie {sbl.Pole})"));
        int Dl() => Obraz is { } ob ? ObrSymbole.DlPolaSbl(ob, ob.Elementy.FirstOrDefault(x => x.Id == el.Id) ?? el) : sbl.Pole;
        var dlBox = new TextBox { Text = Dl().ToString(), Margin = new Thickness(0, 2, 0, 4),
            ToolTip = $"Długość każdego pola odstępu{(sbl.Kolumna ? " w rzędzie i w kolumnie" : "")} (z przerwą {sbl.Przerwa} j.); Enter – zatwierdź" };
        void CommitDl()
        {
            if (!int.TryParse(dlBox.Text.Trim(), out var d) || d < ObrSymbole.PoleSblMin || d > ObrSymbole.PoleSblMax)
            { Message($"Odstępy SBL: długość pola od {ObrSymbole.PoleSblMin} do {ObrSymbole.PoleSblMax} j."); return; }
            if (d != Dl()) UstawPolaSbl(el.Id, null, null, null, d);
        }
        dlBox.LostFocus += (s, e) => CommitDl();
        dlBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) CommitDl(); };
        PropPanel.Children.Add(dlBox);
        var dr = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        dr.Children.Add(Btn("Krótsze", (s, e) => UstawPolaSbl(el.Id, null, null, null, Math.Max(ObrSymbole.PoleSblMin, Dl() - 4)), "Pola krótsze o 4 j."));
        dr.Children.Add(Btn("Dłuższe", (s, e) => UstawPolaSbl(el.Id, null, null, null, Math.Min(ObrSymbole.PoleSblMax, Dl() + 4)), "Pola dłuższe o 4 j."));
        dr.Children.Add(Btn("Domyślne", (s, e) => UstawPolaSbl(el.Id, null, null, null, sbl.Pole), $"Długość pola {sbl.Pole} j."));
        PropPanel.Children.Add(dr);
    }

    /// <summary>Liczba pól odstępów SBL (rząd, kolumna), kierunek kolumny i długość pola [j.]; opisy pól dopełniane / obcinane.</summary>
    public void UstawPolaSbl(string id, int? rzad, int? kolumna, int? kierunek, int? dlugosc = null) =>
        Ch("Odstępy SBL", q =>
        {
            var e = q.Elementy.FirstOrDefault(x => x.Id == id); if (e == null) return;
            var r = ObrSymbole.Rozmiar(e).ToArray();
            if (rzad is int n) e.Pola = n;
            if (kolumna is int m) r[0] = m;
            if (kierunek is int k) r[1] = k;
            if (dlugosc is int d) r = d == q.Styl.Sbl.Pole ? r.Take(2).ToArray() : new[] { r[0], r[1], d };
            if (!q.Styl.Sbl.Kolumna) r[0] = 0;
            e.Rozm = r;
            int ile = (e.Pola ?? 0) + r[0];
            while (e.Opisy.Count < ile) e.Opisy.Add(new ObrOpis { Rola = ObrSymbole.Numer, Tekst = "", D = ObrSymbole.OpisDomyslny(q, e) });
            if (e.Opisy.Count > ile) e.Opisy.RemoveRange(ile, e.Opisy.Count - ile);
        });

    /// <summary>Odmiany elementu wg stylu zobrazowania.</summary>
    (string Styl, string Nazwa)[] Odmiany(string typ) => Styl.Odmiany(typ).ToArray();

    public void UstawStylEl(string id, string styl) => Ch("Odmiana symbolu", o => { 
        var el = o.Elementy.FirstOrDefault(x => x.Id == id); if (el == null) return;
        // opis w miejscu domyślnym przechodzi na miejsce domyślne nowej odmiany
        bool dom = el.Opisy.Count == 1 && el.Opisy[0].D.SequenceEqual(ObrSymbole.OpisDomyslny(o, el));
        el.Styl = styl;
        if (dom) el.Opisy[0].D = ObrSymbole.OpisDomyslny(o, el);
    });

    /// <summary>Dodatkowe pozycje menu PPM węzła / toru (etap E3): numer zwrotnicy, „+”, wstaw przerwę.</summary>
    void MenuSymbole(ContextMenu m, int[] p, string wezel, string odcinek)
    {
        if (wezel != null && ObrGraf.RodzajWezla(Obraz, wezel) == ObrGraf.Rodzaj.Rozjazd)
        {
            var z = ObrSymbole.ZwrotnicaW(Obraz, wezel);
            m.Items.Insert(0, Item(z == null ? "Numer zwrotnicy… (E)" : $"Numer zwrotnicy {z.Opisy.FirstOrDefault()?.Tekst}… (E)", () => NumerZwrotnicy(wezel)));
            if (z != null)
            {
                m.Items.Insert(1, Item("„+” na wprost", () => UstawStylEl(z.Id, null), z.Styl != ObrSymbole.PlusBok));
                m.Items.Insert(2, Item("„+” na bok", () => UstawStylEl(z.Id, ObrSymbole.PlusBok), z.Styl == ObrSymbole.PlusBok));
            }
            int at = z == null ? 1 : 3;
            m.Items.Insert(at++, new Separator());
            foreach (var c in MenuSprzezenia(wezel)) m.Items.Insert(at++, c);
            m.Items.Insert(at, new Separator());
        }
        if (odcinek != null)
            m.Items.Insert(0, Item("Wstaw przerwę izolacyjną tutaj", () =>
            {
                if (ObrSymbole.NaTorzeW(Obraz, p[0], p[1], 24, Doc.P.Siatka) is var (e, t, _))
                    Ch("Wstawienie: przerwa izolacyjna", o => ObrSymbole.Nowy(o, ObrSymbole.Przerwa, e.Id, t, 1));
            }));
    }

    /// <summary>Nowy rozmiar okna PIP / peronu / zasięgu przejazdu [j.] (peron – opisy wracają na środek).</summary>
    public void UstawRozmiar(string id, int[] v) =>
        Ch("Rozmiar", q =>
        {
            var e = q.Elementy.First(x => x.Id == id); var stary = ObrSymbole.OpisDomyslny(q, e); e.Rozm = v;
            if (e.Typ == ObrSymbole.Peron) foreach (var d in e.Opisy) d.D = ObrSymbole.OpisDomyslny(q, e);
            // przejazd: opis w położeniu domyślnym idzie za końcem linii (styl, w którym położenie zależy od zasięgu)
            if (e.Typ == ObrSymbole.Przejazd) foreach (var d in e.Opisy.Where(d => d.D != null && d.D.SequenceEqual(stary))) d.D = ObrSymbole.OpisDomyslny(q, e);
        });

    /// <summary>Okno PIP / peron mniejsze albo większe o współczynnik (krok co najmniej 2 j., w granicach <see cref="ObrView.MinRozm"/>…<see cref="ObrView.MaxRozm"/>).</summary>
    public void SkalujRozmiar(string id, double k)
    {
        if (Obraz?.Elementy.FirstOrDefault(x => x.Id == id) is ObrElement nap && nap.Typ == ObrSymbole.Napis) { SkalujNapis(nap, k); return; }
        if (Obraz?.Elementy.FirstOrDefault(x => x.Id == id) is ObrElement od && od.Typ == ObrSymbole.OdstepySbl)
        {
            // odstępy SBL: dłuższe / krótsze pola (krok co najmniej 2 j.)
            int d0 = ObrSymbole.DlPolaSbl(Obraz, od), d1 = (int)Math.Round(d0 * k / 2) * 2; if (d1 == d0) d1 += k > 1 ? 2 : -2;
            d1 = Math.Clamp(d1, ObrSymbole.PoleSblMin, ObrSymbole.PoleSblMax);
            if (d1 == d0) { Message(k > 1 ? "Najdłuższe pola" : "Najkrótsze pola"); return; }
            UstawPolaSbl(id, null, null, null, d1); return;
        }
        if (Obraz?.Elementy.FirstOrDefault(x => x.Id == id) is not ObrElement el || el.Typ is not (ObrSymbole.PolePip or ObrSymbole.Peron)) return;
        var r = ObrSymbole.Rozmiar(el);
        int Nowy(int a) { int n = (int)Math.Round(a * k / 2) * 2; if (n == a) n += k > 1 ? 2 : -2; return Math.Clamp(n, ObrView.MinRozm, ObrView.MaxRozm); }
        var v = new[] { Nowy(r[0]), Nowy(r[1]) };
        if (v[0] == r[0] && v[1] == r[1]) { Message(k > 1 ? "Największy rozmiar" : "Najmniejszy rozmiar"); return; }
        UstawRozmiar(id, v);
    }

    /// <summary>Napis / ikona nastawni większe albo mniejsze o współczynnik (krok co najmniej 1 j.).</summary>
    void SkalujNapis(ObrElement el, double k)
    {
        double h = ObrSymbole.WysNapisu(el), n = Math.Round(h * k);
        if (n == h) n += k > 1 ? 1 : -1;
        UstawWysNapisu(el.Id, n);
    }

    /// <summary>Wysokość liter napisu [j.] (nastawnia – skala ikony); 10 – domyślna, bez zapisu w pliku.</summary>
    public void UstawWysNapisu(string id, double h)
    {
        h = Math.Clamp(Math.Round(h, 1), ObrSymbole.NapisWysMin, ObrSymbole.NapisWysMax);
        if (Obraz?.Elementy.FirstOrDefault(x => x.Id == id) is not ObrElement el) return;
        if (ObrSymbole.WysNapisu(el) == h) { if (h >= ObrSymbole.NapisWysMax || h <= ObrSymbole.NapisWysMin) Message(h >= ObrSymbole.NapisWysMax ? "Największa wysokość" : "Najmniejsza wysokość"); return; }
        Ch("Wysokość napisu", q => { var e = q.Elementy.First(x => x.Id == id); e.Wys = h == ObrSymbole.NapisWys ? null : h; });
        Message($"Napis: wysokość {h:0.#} j." + (el.Styl == ZobNapis.Nastawnia ? $" (ikona nastawni w skali {h / ObrSymbole.NapisWys:0.##})" : "") + " (Ctrl+Z cofa)");
    }

    /// <summary>Zakładka Właściwości – zaznaczony element.</summary>
    void ElementWlasciwosci(ObrElement el)
    {
        var o = Obraz;
        PropPanel.Children.Add(Label(char.ToUpper(ObrSymbole.NazwaTypu(el.Typ)[0]) + ObrSymbole.NazwaTypu(el.Typ)[1..]));
        string gdzie = ObrSymbole.Pozycja(o, el) is var (x, y, ux, uy) ? $"({x:0}, {y:0})" + (ObrSymbole.Kierunkowy(el.Typ) ? $", ostrze {(Math.Abs(ux) > 0.5 ? ux > 0 ? "w prawo" : "w lewo" : uy > 0 ? "w dół" : "w górę")}" : "") : "";
        PropPanel.Children.Add(Note(gdzie + (ObrSymbole.NaTorze(el.Typ) && el.Na != null ? " – na torze; przeciągnij, by przesunąć wzdłuż toru" : ObrSymbole.NaTorze(el.Typ) ? " – bez toru (z obrazu z gry); przeciągnij, by przesunąć" : "")));
        for (int i = 0; i < el.Opisy.Count; i++)
        {
            int idx = i; var d = el.Opisy[i];
            PropPanel.Children.Add(Label(d.Rola == ObrSymbole.Nazwa ? "Nazwa" : "Numer / tekst"));
            var box = new TextBox { Text = d.Tekst, Margin = new Thickness(0, 2, 0, 8) };
            void Commit() { var t = box.Text.Trim(); if (Obraz?.Elementy.FirstOrDefault(x => x.Id == el.Id) is ObrElement e && idx < e.Opisy.Count && e.Opisy[idx].Tekst != t) Ch("Opis", q => q.Elementy.First(x => x.Id == el.Id).Opisy[idx].Tekst = t); }
            box.LostFocus += (s, e) => Commit();
            box.KeyDown += (s, e) => { if (e.Key == Key.Enter) Commit(); };
            PropPanel.Children.Add(box);
        }
        var st = Odmiany(el.Typ);
        if (st.Length > 0)
        {
            var cb = new ComboBox { Margin = new Thickness(0, 2, 0, 8) };
            foreach (var (_, n) in st) cb.Items.Add(n);
            cb.SelectedIndex = Math.Max(0, Array.FindIndex(st, z => z.Styl == el.Styl));
            cb.SelectionChanged += (s, e) => { if (cb.SelectedIndex >= 0) UstawStylEl(el.Id, st[cb.SelectedIndex].Styl); };
            PropPanel.Children.Add(Label("Odmiana")); PropPanel.Children.Add(cb);
        }
        if (el.Typ == ObrSymbole.OdstepySbl) OdstepyWlasciwosci(el);
        if (el.Typ == ObrSymbole.WskaznikStacji && el.Styl != ObrSymbole.WskWzorzec) WskaznikWlasciwosci(el);
        if (el.Typ == ObrSymbole.PowtorzenieStanu) PowtorzenieWlasciwosci(el);
        if (el.Typ == ObrSymbole.Napis)
        {
            // wysokość dowolna (prośba właściciela 2026-12-09); nastawnia – ikona i skrót rosną razem
            PropPanel.Children.Add(Label(el.Styl == ZobNapis.Nastawnia ? $"Wielkość – wysokość liter skrótu [j.] ({ObrSymbole.NapisWys:0} = zwykła ikona)" : $"Wysokość liter [j.] (zwykle {ObrSymbole.NapisWys:0})"));
            var hb = new TextBox { Text = ObrSymbole.WysNapisu(el).ToString("0.#", CultureInfo.InvariantCulture), Width = 60, Margin = new Thickness(0, 2, 6, 8) };
            void CommitH()
            {
                if (!double.TryParse(hb.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) || v < ObrSymbole.NapisWysMin || v > ObrSymbole.NapisWysMax)
                { Message($"Wysokość: liczba od {ObrSymbole.NapisWysMin:0} do {ObrSymbole.NapisWysMax:0} j."); return; }
                if (Math.Abs(v - ObrSymbole.WysNapisu(el)) > 1e-9) UstawWysNapisu(el.Id, v);
            }
            hb.LostFocus += (s, e) => CommitH();
            hb.KeyDown += (s, e) => { if (e.Key == Key.Enter) CommitH(); };
            var hr = new WrapPanel();
            hr.Children.Add(hb);
            hr.Children.Add(Btn("Mniejszy", (s, e) => SkalujRozmiar(el.Id, 1 / 1.1), "Zmniejsz o 10 % (Ctrl + −)"));
            hr.Children.Add(Btn("Większy", (s, e) => SkalujRozmiar(el.Id, 1.1), "Powiększ o 10 % (Ctrl + +)"));
            PropPanel.Children.Add(hr);
            PropPanel.Children.Add(Note("Przeciągnij napis myszą (Wskaż), żeby go przesunąć."));
        }
        if (el.Typ is ObrSymbole.Peron or ObrSymbole.Przejazd or ObrSymbole.PolePip)
        {
            var r = ObrSymbole.Rozmiar(el);
            PropPanel.Children.Add(Label(el.Typ == ObrSymbole.Przejazd ? "Zasięg linii w górę, w dół [j.]" : "Szerokość, wysokość [j.]"));
            var box = new TextBox { Text = $"{r[0]}, {r[1]}", Margin = new Thickness(0, 2, 0, 8) };
            void Commit()
            {
                var v = box.Text.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => int.TryParse(x, out var n) ? n : -1).ToArray();
                if (v.Length != 2 || v.Any(x => x < ObrView.MinRozm || x > ObrView.MaxRozm)) { Message($"Dwie liczby od {ObrView.MinRozm} do {ObrView.MaxRozm} j."); return; }
                if (v[0] != r[0] || v[1] != r[1]) UstawRozmiar(el.Id, v);
            }
            box.LostFocus += (s, e) => Commit();
            box.KeyDown += (s, e) => { if (e.Key == Key.Enter) Commit(); };
            PropPanel.Children.Add(box);
            if (el.Typ != ObrSymbole.Przejazd)
            {
                // okno PIP / peron: mniejsze / większe o 10 % w obu kierunkach (proporcje zostają); dokładnie – uchwyt w prawym dolnym rogu
                var rr = new WrapPanel();
                rr.Children.Add(Btn("Mniejsze", (s, e) => SkalujRozmiar(el.Id, 1 / 1.1), "Zmniejsz o 10 % (Ctrl + −); rozmiar dowolny – przeciągnij kwadrat w prawym dolnym rogu"));
                rr.Children.Add(Btn("Większe", (s, e) => SkalujRozmiar(el.Id, 1.1), "Powiększ o 10 % (Ctrl + +); rozmiar dowolny – przeciągnij kwadrat w prawym dolnym rogu"));
                PropPanel.Children.Add(rr);
            }
        }
        var row = new WrapPanel();
        if (ObrSymbole.Kierunkowy(el.Typ)) row.Children.Add(Btn("Obróć", (s, e) => Obroc(), "Ostrze w drugą stronę (Spacja)"));
        if (el.Typ == ObrSymbole.Chlebek) row.Children.Add(Btn("Odwróć", (s, e) => Obroc(), "Półkole na drugą stronę toru (Spacja)"));
        if (el.Typ == ObrSymbole.Linia) PropPanel.Children.Add(Note("Przeciągnij linię myszą (Wskaż), żeby ją przesunąć; kształt – narysuj od nowa (L)."));
        row.Children.Add(Btn("Usuń", (s, e) => DeleteSel(), "Usuń element (Del)"));
        PropPanel.Children.Add(row);
    }
}
