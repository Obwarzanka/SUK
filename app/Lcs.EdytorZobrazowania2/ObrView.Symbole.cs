// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Lcs.Model;
using LcsWidzew.UI;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Etap E3 (PLAN_EDYTOR_ZOBRAZOWANIA_V2.md § 5 sposób 1, § 8): symbole z palety na torze, w węźle albo wolne, opisy przy elementach.
/// Kształty – wspólny kod pulpitu <see cref="PulpitStyl"/> (ten sam co w symulatorze), w stanie zasadniczym; na torze ukośnym obrócone
/// wzdłuż toru. Opis jedzie z elementem (przesunięcie <see cref="ObrOpis.D"/>), przeciąga się go myszą. Zaznaczenie, cień wstawianego
/// symbolu i ⚠ – tylko w edytorze.
/// </summary>
public partial class ObrView
{
    /// <summary>Rodzaj elementu wstawianego narzędziem Symbol (<see cref="ObrStyl.Paleta"/>).</summary>
    public string SymbolTyp { get; set; }
    /// <summary>Spacja w narzędziu Symbol – następne symbole ostrzem w drugą stronę (domyślnie w stronę środka obrazu).</summary>
    public bool SymbolOdwroc { get; set; }
    /// <summary>Powtórzenie stanu: rodzaj obiektu UT (<see cref="ObrPowtorzenia"/>) i symbol sygnalizatora – podaje okno (zna UT); null – nie wskazano.</summary>
    public Func<string, (string Rodzaj, string Typ, string Styl)?> PowtorzenieInfo { get; set; }
    /// <summary>Nazwa posterunku UT po id (wskaźnik stacji); null – id.</summary>
    public Func<string, string> NazwaPosterunku { get; set; }
    /// <summary>Zaznaczone elementy (id).</summary>
    public readonly HashSet<string> SelEl = new();

    /// <summary>Klik narzędziem Symbol: rodzaj, odcinek / węzeł (null – wolny), położenie T, kierunek, punkt [j.].</summary>
    public event Action<string, string, double, int, int[]> SymbolPlaced;
    /// <summary>Linia narysowana narzędziem Symbol (<see cref="ObrSymbole.Linia"/>): punkty łamanej [j.].</summary>
    public event Action<List<int[]>> LiniaDone;
    /// <summary>Element przeciągnięty: id, nowe T (na torze) albo nowy punkt (wolny).</summary>
    public event Action<string, double, int[]> ElementMoved;
    /// <summary>Symbol przeciągnięty przez podział toru na sąsiednią część: id, odcinek, T, kierunek.</summary>
    public event Action<string, string, double, int> ElementNaInnyOdcinek;
    /// <summary>Opis przeciągnięty: element, numer opisu, nowe przesunięcie [j.].</summary>
    public event Action<string, int, int[]> OpisMoved;
    /// <summary>PPM na elemencie: punkt [j.], element.</summary>
    public event Action<int[], string> ElementMenuAt;

    /// <summary>Okno numeru pociągu / peron – nowy rozmiar po przeciągnięciu uchwytu: id, szerokość i wysokość [j.].</summary>
    public event Action<string, int[]> ElementResized;

    (string Id, Point Start, double T, int[] P)? elDrag;
    (string Id, int Idx, int[] D0, Point Start, int[] D)? opisDrag;
    /// <summary>Przeciąganie uchwytu rozmiaru (prawy dolny róg): element, rozmiar na początku, rozmiar w podglądzie.</summary>
    (string Id, int[] R0, int[] R)? rozmDrag;

    /// <summary>Rozmiar zmieniany uchwytem – prostokąty: okno numeru pociągu (PIP) i peron.</summary>
    static bool MaUchwyt(ObrElement el) => el.Typ is ObrSymbole.PolePip or ObrSymbole.Peron && el.P != null;

    /// <summary>Jedyny zaznaczony prostokąt (okno PIP / peron) z uchwytem rozmiaru pod punktem ekranu (do 7 px od prawego dolnego rogu).</summary>
    public ObrElement HitUchwyt(Point s)
    {
        if (Obraz == null || Czysty || SelEl.Count != 1 || SelW.Count + SelE.Count > 0) return null;
        var el = Obraz.Elementy.FirstOrDefault(e => e.Id == SelEl.First());
        if (el == null || !MaUchwyt(el)) return null;
        var r = ObrSymbole.Rozmiar(el);
        return (ToScreen(el.P[0] + r[0], el.P[1] + r[1]) - s).Length <= 7 ? el : null;
    }

    Typeface Mono => Pulpit.Mono;
    static readonly Brush Ghost = new SolidColorBrush(Color.FromArgb(0x90, 0x9a, 0x9a, 0x9a)), SelSym = new SolidColorBrush(Color.FromRgb(0x00, 0xa0, 0xff));
    static readonly Pen SelSymPen = new(SelSym, 1.5);

    public void Select(IEnumerable<string> wezly, IEnumerable<string> odcinki, IEnumerable<string> elementy)
    {
        SelW.Clear(); SelE.Clear(); SelEl.Clear();
        if (wezly != null) SelW.UnionWith(wezly);
        if (odcinki != null) SelE.UnionWith(odcinki);
        if (elementy != null) SelEl.UnionWith(elementy);
        SelectionChanged?.Invoke(); InvalidateVisual();
    }

    // ------------------------------------------------------------------ trafienia
    /// <summary>Środek opisu na obrazie [j.].</summary>
    /// <param name="idx">Numer opisu (odstępy SBL – numer pola); −1 – szukany w liście opisów.</param>
    public static (double X, double Y)? OpisPkt(ObrObraz o, ObrElement el, ObrOpis d, int idx = -1)
    {
        if (el.Typ == ObrSymbole.Peron && el.P != null) return (el.P[0] + d.D[0], el.P[1] + d.D[1]);
        if (el.Typ == ObrSymbole.OdstepySbl)
        {
            int i = idx >= 0 ? idx : el.Opisy.IndexOf(d);
            return ObrSymbole.SrodekPolaSbl(o, el, i) is var (sx, sy) ? (sx + d.D[0], sy + d.D[1]) : null;
        }
        return ObrSymbole.Pozycja(o, el) is var (x, y, _, _) ? (x + d.D[0], y + d.D[1]) : null;
    }

    /// <summary>Opis pod punktem ekranu (prostokąt napisu z marginesem 3 px).</summary>
    public (ObrElement El, int Idx)? HitOpis(Point s)
    {
        if (Obraz == null) return null;
        var (x, y) = ToImage(s);
        foreach (var el in Obraz.Elementy)
            for (int i = 0; i < el.Opisy.Count; i++)
            {
                var d = el.Opisy[i];
                // napis (także ikona nastawni) – cały element: przeciąganie przesuwa napis, nie jego opis (HitElement)
                if (string.IsNullOrEmpty(d.Tekst) || el.Typ is ObrSymbole.NumerToru or ObrSymbole.Peron or ObrSymbole.Napis || OpisPkt(Obraz, el, d, i) is not var (ox, oy)) continue;
                var ft = Tekst(d.Tekst, RozmiarOpisu(el), Brushes.White);
                if (el.Typ == ObrSymbole.Przejazd) ox += ft.Width / 2;
                if (Math.Abs(x - ox) * Zoom <= ft.Width * Zoom / 2 + 3 && Math.Abs(y - oy) * Zoom <= ft.Height * Zoom / 2 + 3) return (el, i);
            }
        return null;
    }

    /// <summary>Element pod punktem ekranu: symbol do 10 px od swojego punktu; peron – w prostokącie; napis i numer toru – na napisie.</summary>
    public ObrElement HitElement(Point s)
    {
        if (Obraz == null) return null;
        var (x, y) = ToImage(s);
        ObrElement best = null; double bd = double.MaxValue;
        // promień jak symbol na ekranie (ok. 12 j.), 5…10 px – przy oddaleniu stałe 10 px sięgało 23 j. i zabierało kliki w sąsiednie tory
        double rMax = Math.Clamp(12 * Zoom, 5, 10);
        foreach (var el in Obraz.Elementy.Where(e => e.Typ is not (ObrGraf.Skrzyzowanie or ObrGraf.RozjazdKrzyzowy)))
        {
            if (el.Typ is ObrSymbole.Peron or ObrSymbole.PolePip && el.P != null)
            {
                var r = ObrSymbole.Rozmiar(el);
                if (x >= el.P[0] && x <= el.P[0] + r[0] && y >= el.P[1] && y <= el.P[1] + r[1]) return el;
                continue;
            }
            if (el.Typ == ObrSymbole.Napis)
            {
                // napis i ikona nastawni – w obrysie tekstu / ikony (dowolna wysokość liter)
                if (NapisObrys(Obraz, el) is Rect nr && nr.Contains(x, y)) return el;
                continue;
            }
            if (el.Typ == ObrSymbole.Linia)
            {
                // na dowolnym odcinku łamanej (do 6 px)
                var lp = ObrSymbole.PunktyLinii(el);
                for (int i = 1; i < lp.Count; i++) if (ObrGraf.Rzut(lp[i - 1], lp[i], x, y).Dist * Zoom <= 6) return el;
                continue;
            }
            if (el.Typ == ObrSymbole.OdstepySbl)
            {
                // na kresce dowolnego pola (do 8 px)
                foreach (var (ax, ay, bx, by, _) in ObrSymbole.PolaSbl(Obraz, el))
                    if (ObrGraf.Rzut(new[] { (int)ax, (int)ay }, new[] { (int)bx, (int)by }, x, y).Dist * Zoom <= 8) return el;
                continue;
            }
            if (el.Typ == ObrSymbole.Zwrotnica) continue;             // zwrotnica – przez opis albo węzeł rozjazdu
            // wskaźnik stacji (A / V, StZal, licznik, nazwa posterunku, wzorzec) – w całym narysowanym polu, nie tylko w punkcie zaczepienia
            // (środek A / V wypada w przerwie między przyciskami, nazwa zaczyna się przy punkcie i biegnie w prawo)
            if (el.Typ == ObrSymbole.WskaznikStacji)
            {
                if (Obrys(Obraz, el) is Rect wr && wr.Contains(x, y)) return el;
                continue;
            }
            // strzałka blokady nad torem (MOR-1) – w obrysie strzałki z lampką, nie tylko w punkcie na torze
            if (el.Typ == ObrSymbole.StrzalkaBlokady && Pulpit.StrzalkaNadTorem && Obrys(Obraz, el) is Rect sr && sr.Contains(x, y)) return el;
            if (ObrSymbole.Pozycja(Obraz, el) is not var (ex, ey, _, _)) continue;
            double d = Math.Sqrt((ex - x) * (ex - x) + (ey - y) * (ey - y)) * Zoom;
            if (d <= rMax && d < bd) { bd = d; best = el; }
        }
        return best;
    }

    /// <summary>Element w prostokącie zaznaczenia [j.]: peron i pole PIP – lewy górny róg, reszta – punkt symbolu na torze.</summary>
    bool W(Rect r, ObrElement el)
    {
        if (el.Typ is ObrSymbole.Peron or ObrSymbole.PolePip && el.P != null) return r.Contains(el.P[0], el.P[1]);
        return ObrSymbole.Pozycja(Obraz, el) is var (x, y, _, _) ? r.Contains(x, y) : el.P != null && r.Contains(el.P[0], el.P[1]);
    }

    /// <summary>Wskaż na elemencie albo opisie: zaznaczenie i początek przeciągania; true – obsłużone.</summary>
    bool ElementDown(Point p, bool shift)
    {
        if (!shift && HitUchwyt(p) is ObrElement uel)
        {
            var r0 = ObrSymbole.Rozmiar(uel).ToArray();
            rozmDrag = (uel.Id, r0, r0);
            return true;
        }
        if (HitOpis(p) is var (oel, idx))
        {
            if (!shift && !SelEl.Contains(oel.Id)) Select(null, null, new[] { oel.Id });
            opisDrag = (oel.Id, idx, oel.Opisy[idx].D.ToArray(), p, oel.Opisy[idx].D.ToArray());
            return true;
        }
        var el = HitElement(p);
        if (el == null) return false;
        if (shift) { if (!SelEl.Remove(el.Id)) SelEl.Add(el.Id); SelectionChanged?.Invoke(); InvalidateVisual(); return true; }
        if (!SelEl.Contains(el.Id)) Select(null, null, new[] { el.Id });
        if (ObrSymbole.NaTorze(el.Typ) || ObrSymbole.Wolny(el.Typ)) elDrag = (el.Id, p, el.T, el.P?.ToArray());
        return true;
    }

    /// <summary>Przeciąganie elementu albo opisu; true – podgląd się zmienił (kopia obrazu tylko wtedy, nie przy każdym ruchu myszy).</summary>
    bool ElementMove(Point p)
    {
        if ((opisDrag != null || elDrag != null || rozmDrag != null) && !Ruszone(p)) return false;
        bool zmiana = false;
        if (rozmDrag is var (rid, r0, rPrev))
        {
            // prawy dolny róg za kursorem, krok 2 j. (lewy górny róg stoi)
            var (x0, y0) = ToImage(pressAt); var (x1, y1) = ToImage(p);
            var r = new[] { Math.Clamp(r0[0] + (int)Math.Round((x1 - x0) / 2) * 2, MinRozm, MaxRozm), Math.Clamp(r0[1] + (int)Math.Round((y1 - y0) / 2) * 2, MinRozm, MaxRozm) };
            if (r[0] != rPrev[0] || r[1] != rPrev[1])
            {
                rozmDrag = (rid, r0, r);
                preview = Clone(Obraz);
                preview.Elementy.First(e => e.Id == rid).Rozm = r;
                zmiana = true;
            }
        }
        if (opisDrag is var (oid, idx, d0, st, dPrev))
        {
            // opis – krok 2 j. (drobniej niż siatka torów)
            var (x0, y0) = ToImage(st); var (x1, y1) = ToImage(p);
            var d = new[] { d0[0] + (int)Math.Round((x1 - x0) / 2) * 2, d0[1] + (int)Math.Round((y1 - y0) / 2) * 2 };
            if (preview == null || d[0] != dPrev[0] || d[1] != dPrev[1])
            {
                opisDrag = (oid, idx, d0, st, d);
                preview = Clone(Obraz);
                preview.Elementy.First(e => e.Id == oid).Opisy[idx].D = d;
                zmiana = true;
            }
        }
        if (elDrag is var (eid, est, t0, p0) && Obraz.Elementy.FirstOrDefault(e => e.Id == eid) is ObrElement src)
        {
            // nowe położenie liczone na obrazie (tor się nie zmienia), kopia – gdy różne od bieżącego podglądu
            var (x, y) = ToImage(p);
            var cur = preview?.Elementy.FirstOrDefault(e => e.Id == eid);
            if (ObrSymbole.WPunkcie(src) && p0 != null)
            {
                // położenie bezwzględne (nie krok siatki od starego miejsca) – peron i pole PIP między tory, napis na siatkę
                var (sx, sy) = ToImage(est);
                double nx = p0[0] + x - sx, ny = p0[1] + y - sy;
                var np = src.Typ is ObrSymbole.Peron or ObrSymbole.PolePip ? MiejsceProstokata(nx, ny, ObrSymbole.Rozmiar(src), eid)
                    : new[] { ZobTory.Grid(nx, G), ZobTory.Grid(ny, G) };
                if (cur?.P == null || cur.P[0] != np[0] || cur.P[1] != np[1])
                {
                    preview = Clone(Obraz);
                    preview.Elementy.First(e => e.Id == eid).P = np;
                    zmiana = true;
                }
            }
            else if (ObrGraf.Odcinek(Obraz, src.Na) is ObrOdcinek e0)
            {
                // symbol jedzie po swoim torze (punkty siatki na torze), także przez podziały na prostej (uwaga właściciela 2026-12-07:
                // po autopodziale z topologii gry semafor zatrzymywał się na kresce podziału) – przechodzi na sąsiednią część
                ObrOdcinek best = e0; int[] bq = null; double bd = double.MaxValue;
                foreach (var e in ObrGraf.ProstaPrzezPodzialy(Obraz, e0))
                {
                    var (a, b) = ObrGraf.Konce(Obraz, e);
                    var q = Obraz.Styl.NaOdcinku(a, b, x, y, G);
                    double d = Math.Pow(q[0] - x, 2) + Math.Pow(q[1] - y, 2);
                    if (d < bd - 1e-9) { bd = d; best = e; bq = q; }
                }
                var (ba, bb) = ObrGraf.Konce(Obraz, best);
                double len = Math.Sqrt(Math.Pow(bb[0] - ba[0], 2) + Math.Pow(bb[1] - ba[1], 2));
                double t = len < 1e-9 ? 0 : Math.Sqrt(Math.Pow(bq[0] - ba[0], 2) + Math.Pow(bq[1] - ba[1], 2)) / len;
                if (cur == null || Math.Abs(cur.T - t) > 1e-9 || cur.Na != best.Id)
                {
                    preview = Clone(Obraz);
                    var pe = preview.Elementy.First(x2 => x2.Id == eid);
                    // część narysowana w drugą stronę – kierunek symbolu (+1 od A do B) odwrócony, żeby ostrze patrzyło tam, gdzie patrzyło
                    var (a0, b0) = ObrGraf.Konce(Obraz, e0);
                    bool odwr = (long)(b0[0] - a0[0]) * (bb[0] - ba[0]) + (long)(b0[1] - a0[1]) * (bb[1] - ba[1]) < 0;
                    pe.Na = best.Id; pe.T = t; pe.Kier = odwr ? -src.Kier : src.Kier;
                    zmiana = true;
                }
            }
        }
        return zmiana;
    }

    /// <summary>Granice rozmiaru okna PIP / peronu [j.] (jak pole „Szerokość, wysokość” we Właściwościach).</summary>
    public const int MinRozm = 8, MaxRozm = 2000;

    void ElementUp()
    {
        if (rozmDrag is var (rid, r0, r))
        {
            rozmDrag = null; preview = null; ReleaseMouseCapture();
            if (r[0] != r0[0] || r[1] != r0[1]) ElementResized?.Invoke(rid, r);
        }
        if (opisDrag is var (oid, idx, d0, _, d))
        {
            opisDrag = null; preview = null; ReleaseMouseCapture();
            if (d[0] != d0[0] || d[1] != d0[1]) OpisMoved?.Invoke(oid, idx, d);
        }
        if (elDrag is var (eid, _, t0, p0))
        {
            var el = preview?.Elementy.FirstOrDefault(e => e.Id == eid);
            elDrag = null; preview = null; ReleaseMouseCapture();
            if (el == null) return;
            // wolny albo w punkcie bez toru (przejazd z obrazu z gry) – nowy punkt; na torze – nowe T / sąsiednia część toru
            bool wPkt = ObrSymbole.WPunkcie(el) && p0 != null;
            if (wPkt && (el.P[0] != p0[0] || el.P[1] != p0[1])) ElementMoved?.Invoke(eid, 0, el.P);
            else if (!wPkt && Obraz.Elementy.FirstOrDefault(e => e.Id == eid) is { } src && src.Na != el.Na) ElementNaInnyOdcinek?.Invoke(eid, el.Na, el.T, el.Kier);
            else if (!wPkt && Math.Abs(el.T - t0) > 1e-9) ElementMoved?.Invoke(eid, el.T, null);
        }
    }

    // ------------------------------------------------------------------ wstawianie
    /// <summary>Miejsce wstawianego symbolu pod kursorem: odcinek / węzeł / punkt wolny; null – symbol na torze poza torem.</summary>
    public (string Na, double T, int Kier, int[] P)? MiejsceSymbolu(Point s)
    {
        if (Obraz == null || SymbolTyp == null) return null;
        var (x, y) = ToImage(s);
        double tol = Math.Max(12, 16 / Zoom);
        // powtórzenie stanu: na torze (jak WJ / WY na pulpicie z gry), poza torem – w dowolnym punkcie
        if (SymbolTyp == ObrSymbole.PowtorzenieStanu && ObrSymbole.NaTorzeW(Obraz, x, y, tol, G) is var (pe, pt, pp))
            return (pe.Id, pt, ObrSymbole.KierDomyslny(Obraz, pe, pp[0], pp[1], SymbolOdwroc), null);
        // chlebek: na torze – w punkcie toru, poza torem – w punkcie siatki; spacja – półkole pod torem
        if (SymbolTyp == ObrSymbole.Chlebek)
            return (null, 0, SymbolOdwroc ? -1 : 1, ObrSymbole.NaTorzeW(Obraz, x, y, tol, G) is var (_, _, cp) ? cp : new[] { ZobTory.Grid(x, G), ZobTory.Grid(y, G) });
        if (ObrSymbole.Wolny(SymbolTyp))
        {
            if (SymbolTyp is ObrSymbole.Peron or ObrSymbole.PolePip)
            {
                // kursor w środku prostokąta
                var r = ObrSymbole.Rozmiar(new ObrElement { Typ = SymbolTyp });
                return (null, 0, 1, MiejsceProstokata(x - r[0] / 2.0, y - r[1] / 2.0, r, null));
            }
            return (null, 0, SymbolTyp == ObrSymbole.PowtorzenieStanu && SymbolOdwroc ? -1 : 1, new[] { ZobTory.Grid(x, G), ZobTory.Grid(y, G) });
        }
        if (SymbolTyp is ObrSymbole.Koziol or ObrSymbole.OdstepySbl or ObrSymbole.KoniecSzlaku)
        {
            var (w, dw) = Obraz.Wezly.Where(n => ObrGraf.Przy(Obraz, n.Id).Count == 1).Select(n => (n, d: Math.Sqrt(Math.Pow(n.P[0] - x, 2) + Math.Pow(n.P[1] - y, 2))))
                .Where(z => z.d <= tol * 2).OrderBy(z => z.d).FirstOrDefault();
            var nt = SymbolTyp == ObrSymbole.Koziol ? null : ObrSymbole.NaTorzeW(Obraz, x, y, tol, G);
            // koniec toru – chyba że kliknięto bliżej na innym torze (np. tor szlaku bez końca obok końców innych torów)
            bool innyTor = nt is var (e0, _, p0) && e0.A != w?.Id && e0.B != w?.Id && Math.Sqrt(Math.Pow(p0[0] - x, 2) + Math.Pow(p0[1] - y, 2)) < dw;
            if (w != null && !innyTor) return (w.Id, 0, 1, w.P);
            // szlak wewnętrzny (obie stacje na obrazie, tor bez końca): w dowolnym miejscu toru, strona stacji – sama, spacja – odwrotnie
            if (nt is not var (es, ts, ps)) return null;
            return (es.Id, ts, ObrSymbole.StronaStacji(Obraz, es, ts, SymbolOdwroc), ps);
        }
        if (ObrSymbole.NaTorzeW(Obraz, x, y, tol, G) is not var (e, t, p)) return null;
        return (e.Id, t, ObrSymbole.Kierunkowy(SymbolTyp) ? ObrSymbole.KierDomyslny(Obraz, e, p[0], p[1], SymbolOdwroc)
            : SymbolTyp == ObrSymbole.StrzalkaBlokady ? ObrSymbole.StronaStacji(Obraz, e, t, SymbolOdwroc) : 1, p);
    }

    /// <summary>
    /// Lewy górny róg peronu / pola PIP [j.] z przyciąganiem (uwaga właściciela 2026-10-26: przyciąganie peronów słabe).
    /// W pionie: na środku między najbliższym torem poziomym nad i pod prostokątem (tory nachodzące na niego w poziomie),
    /// gdy odstęp torów mieści prostokąt i jest najwyżej 4 razy wyższy; inaczej siatka. W poziomie: lewa albo prawa krawędź
    /// do węzła albo symbolu tych torów albo do krawędzi innego peronu / pola (do 12 px); inaczej siatka.
    /// </summary>
    /// <param name="x">Lewy górny róg bez przyciągania [j.].</param>
    /// <param name="bez">Przeciągany element – pomijany przy krawędziach.</param>
    public int[] MiejsceProstokata(double x, double y, int[] r, string bez)
    {
        int w = r[0], h = r[1];
        int gx = ZobTory.Grid(x, G), gy = ZobTory.Grid(y, G);
        if (Obraz == null) return new[] { gx, gy };
        double cy = y + h / 2.0;
        // tory poziome nachodzące na prostokąt w poziomie: y, x od, x do
        var tory = Obraz.Odcinki.Select(e => ObrGraf.Konce(Obraz, e)).Where(k => k.Item1 != null && k.Item2 != null && k.Item1[1] == k.Item2[1])
            .Select(k => (Y: k.Item1[1], X0: Math.Min(k.Item1[0], k.Item2[0]), X1: Math.Max(k.Item1[0], k.Item2[0])))
            .Where(t => t.X1 > x && t.X0 < x + w).ToList();
        var nad = tory.Where(t => t.Y <= cy).OrderByDescending(t => t.Y).Cast<(int Y, int X0, int X1)?>().FirstOrDefault();
        var pod = tory.Where(t => t.Y >= cy).OrderBy(t => t.Y).Cast<(int Y, int X0, int X1)?>().FirstOrDefault();
        int py = gy;
        if (nad is var (ya, _, _) && pod is var (yb, _, _) && yb - ya >= h && yb - ya <= 4 * h)
            py = (int)Math.Round((ya + yb - h) / 2.0);
        // krawędzie w poziomie: węzły i symbole torów nad i pod, krawędzie innych prostokątów
        var xs = new List<double>();
        foreach (var t in new[] { nad, pod }) if (t is var (ty, x0, x1)) { xs.Add(x0); xs.Add(x1); }
        double y0 = nad?.Y ?? py, y1 = pod?.Y ?? py + h;
        foreach (var el in Obraz.Elementy.Where(e => e.Id != bez))
        {
            if (el.Typ is ObrSymbole.Peron or ObrSymbole.PolePip && el.P != null) { var rr = ObrSymbole.Rozmiar(el); xs.Add(el.P[0]); xs.Add(el.P[0] + rr[0]); }
            else if (ObrSymbole.NaTorze(el.Typ) && ObrSymbole.Pozycja(Obraz, el) is var (ex, ey, _, _) && ey >= y0 - 1 && ey <= y1 + 1) xs.Add(ex);
        }
        double tol = Math.Max(4, 12 / Zoom), bd = tol; int px = gx;
        foreach (var c in xs)
        {
            if (Math.Abs(c - x) < bd) { bd = Math.Abs(c - x); px = (int)Math.Round(c); }
            if (Math.Abs(c - (x + w)) < bd) { bd = Math.Abs(c - (x + w)); px = (int)Math.Round(c) - w; }
        }
        return new[] { px, py };
    }

    void SymbolClick(Point p, int clicks = 1)
    {
        if (SymbolTyp == ObrSymbole.Linia)
        {
            // linia: kolejne punkty siatki; koniec – dwuklik, Enter albo PPM; Backspace – cofnij punkt; Esc – przerwij
            if (clicks >= 2) { FinishLinia(); return; }
            var (gx, gy) = Snap(p);
            if (Draft.Count > 0 && Draft[^1][0] == gx && Draft[^1][1] == gy) return;
            Draft.Add(new[] { gx, gy });
            Info?.Invoke(Draft.Count == 1 ? "Linia: klikaj kolejne punkty; koniec – dwuklik, Enter albo PPM; Backspace – cofnij punkt; Esc – przerwij" : $"Linia: {Draft.Count} punkty");
            InvalidateVisual();
            return;
        }
        if (MiejsceSymbolu(p) is var (na, t, kier, pt)) SymbolPlaced?.Invoke(SymbolTyp, na, t, kier, pt);
        else Info?.Invoke(SymbolTyp == ObrSymbole.Koziol ? "Kozioł: kliknij przy końcu toru" : $"{ObrSymbole.NazwaTypu(SymbolTyp)}: kliknij na torze");
    }

    /// <summary>Koniec rysowania linii: co najmniej dwa punkty – nowy element.</summary>
    public void FinishLinia()
    {
        if (Draft.Count < 2) { Info?.Invoke("Linia: potrzebne co najmniej dwa punkty"); return; }
        var pts = Draft.Select(q => new[] { q[0], q[1] }).ToList();
        Draft.Clear(); InvalidateVisual();
        LiniaDone?.Invoke(pts);
    }

    // ------------------------------------------------------------------ rysowanie
    FormattedText Tekst(string s, double size, Brush b) => new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Mono, size, b, 1.0);

    double RozmiarOpisu(string typ) => Rys.RozmiarOpisu(typ);

    /// <summary>Wysokość opisu elementu – napis: dowolna (<see cref="ObrElement.Wys"/>), ikona nastawni: skrót w skali ikony.</summary>
    double RozmiarOpisu(ObrElement el) => el.Typ == ObrSymbole.Napis ? ObrSymbole.WysNapisu(el) : RozmiarOpisu(el.Typ);

    static bool JestNastawnia(ObrElement el) => el.Typ == ObrSymbole.Napis && el.Styl == ZobNapis.Nastawnia;

    /// <summary>Tekst napisu jak na pulpicie: nastawnia – skrót w cudzysłowie.</summary>
    static string TekstNapisu(ObrElement el, string t) => JestNastawnia(el) && !string.IsNullOrEmpty(t) ? "„" + t + "”" : t;

    /// <summary>Obrys napisu [j.]: tekst w swojej wysokości; nastawnia – ikona ze skrótem (pusty skrót – sama ikona; pusty napis – ramka 20 × 12).</summary>
    public Rect? NapisObrys(ObrObraz o, ObrElement el)
    {
        if (el.Typ != ObrSymbole.Napis || el.P == null) return null;
        var d = el.Opisy.FirstOrDefault() ?? new ObrOpis();
        if (OpisPkt(o, el, d) is not var (x, y)) return null;
        double h = ObrSymbole.WysNapisu(el);
        if (JestNastawnia(el))
        {
            double k = h / ObrSymbole.NapisWys;
            double w = string.IsNullOrEmpty(d.Tekst) ? 0 : Tekst(TekstNapisu(el, d.Tekst), h, Brushes.White).Width;
            return Pulpit.NastawniaObrys(x, y, k, w);
        }
        if (string.IsNullOrEmpty(d.Tekst)) return new Rect(x - 10, y - 6, 20, 12);
        var ft = Tekst(d.Tekst, h, Brushes.White);
        return new Rect(x - ft.Width / 2 - 3, y - ft.Height / 2 - 2, ft.Width + 6, ft.Height + 4);
    }

    Brush BarwaOpisu(string typ) => Rys.BarwaOpisu(typ);

    /// <param name="odLewej">Punkt to lewy brzeg napisu (opis przejazdu – jak na pulpicie), inaczej środek.</param>
    void TekstW(DrawingContext dc, string s, double x, double y, double size, Brush b, bool odLewej = false)
    {
        if (string.IsNullOrEmpty(s)) return;
        var ft = Tekst(s, size, b);
        dc.DrawText(ft, new Point(odLewej ? x : x - ft.Width / 2, y - ft.Height / 2));
    }

    /// <summary>Symbole i opisy obrazu w jednostkach obrazu (transformacja powiększenia), kod kształtów – <see cref="PulpitStyl"/>.</summary>
    void DrawSymbole(DrawingContext dc, ObrObraz o)
    {
        dc.PushTransform(new MatrixTransform(Zoom, 0, 0, Zoom, Off.X, Off.Y));
        try
        {
            foreach (var el in o.Elementy.Where(e => e.Typ is not (ObrGraf.Skrzyzowanie or ObrGraf.RozjazdKrzyzowy)))
                Symbol(dc, o, el, Pulpit.Grey);
            foreach (var el in o.Elementy) Opisy(dc, o, el);
            if (!Czysty && preview == null)
                foreach (var el in o.Elementy.Where(e => SelEl.Contains(e.Id)))
                {
                    var r = Obrys(o, el);
                    if (r != null) dc.DrawRoundedRectangle(null, new Pen(SelSym, 1.5 / Zoom), r.Value, 3, 3);
                }
            // uchwyt rozmiaru jedynego zaznaczonego okna PIP / peronu – kwadrat w prawym dolnym rogu (także w czasie przeciągania)
            if (!Czysty && SelEl.Count == 1 && SelW.Count + SelE.Count == 0 && o.Elementy.FirstOrDefault(e => e.Id == SelEl.First()) is ObrElement uel && MaUchwyt(uel))
            {
                var ur = ObrSymbole.Rozmiar(uel); double h = 5 / Zoom;
                dc.DrawRectangle(Brushes.White, new Pen(SelSym, 1.5 / Zoom), new Rect(uel.P[0] + ur[0] - h, uel.P[1] + ur[1] - h, 2 * h, 2 * h));
            }
        }
        finally { dc.Pop(); }
    }

    /// <summary>Cień symbolu pod kursorem (narzędzie Symbol) – nakładka rysowana przy każdym ruchu myszy.</summary>
    void DrawSymbolCien(DrawingContext dc, ObrObraz o)
    {
        if (Czysty || Tool != ObrTool.Symbol || SymbolTyp == null || SymbolTyp == ObrSymbole.Linia || hoverScreen is not Point hs || MiejsceSymbolu(hs) is not var (na, t, kier, pt)) return;
        dc.PushTransform(new MatrixTransform(Zoom, 0, 0, Zoom, Off.X, Off.Y));
        try
        {
            {
                var g = new ObrObraz { Styl = o.Styl, Wezly = o.Wezly, Odcinki = o.Odcinki, Szer = o.Szer, Wys = o.Wys };
                var ghost = new ObrElement { Typ = SymbolTyp, Na = na, T = t, Kier = kier, P = pt, Styl = SymbolTyp == ObrSymbole.Semafor ? ObrSymbole.SemManewrowy : SymbolTyp == ObrSymbole.Powtarzacz ? ObrSymbole.PowtSemafora : null };
                if (SymbolTyp == ObrSymbole.IkonaNastawni) { ghost.Typ = ObrSymbole.Napis; ghost.Styl = ZobNapis.Nastawnia; ghost.Opisy.Add(new ObrOpis()); }
                if (SymbolTyp is ObrSymbole.Peron or ObrSymbole.Przejazd or ObrSymbole.PolePip) ghost.Rozm = ObrSymbole.Rozmiar(new ObrElement { Typ = SymbolTyp });
                if (SymbolTyp == ObrSymbole.OdstepySbl) { ghost.Pola = 4; ghost.Rozm = new[] { o.Styl.Sbl.Kolumna && ObrGraf.Wezel(o, na) != null ? 3 : 0, -1 }; }
                g.Elementy.Add(ghost);
                if (SymbolTyp is ObrSymbole.NumerToru or ObrSymbole.Napis or ObrSymbole.OpisOdcinka) { var q = ObrSymbole.Pozycja(g, ghost).Value; dc.DrawRectangle(null, new Pen(Ghost, 1), new Rect(q.X - 10, q.Y - 6, 20, 12)); }
                else Symbol(dc, g, ghost, Ghost);
            }
        }
        finally { dc.Pop(); }
    }

    /// <summary>Prostokąt zaznaczenia elementu [j.].</summary>
    Rect? Obrys(ObrObraz o, ObrElement el)
    {
        if (el.Typ is ObrSymbole.Peron or ObrSymbole.PolePip && el.P != null) { var r = ObrSymbole.Rozmiar(el); return new Rect(el.P[0] - 3, el.P[1] - 3, r[0] + 6, r[1] + 6); }
        if (el.Typ == ObrSymbole.OdstepySbl && ObrSymbole.PolaSbl(o, el) is { Count: > 0 } pl)
        {
            double x0 = pl.Min(q => Math.Min(q.Ax, q.Bx)), x1 = pl.Max(q => Math.Max(q.Ax, q.Bx)), y0 = pl.Min(q => Math.Min(q.Ay, q.By)), y1 = pl.Max(q => Math.Max(q.Ay, q.By));
            return new Rect(x0 - 4, y0 - 18, x1 - x0 + 8, y1 - y0 + 24);
        }
        if (el.Typ == ObrSymbole.Zwrotnica && el.Opisy.Count > 0 && OpisPkt(o, el, el.Opisy[0]) is var (zx, zy)) return new Rect(zx - 12, zy - 8, 24, 16);
        if (el.Typ == ObrSymbole.WskaznikStacji && el.P != null) return Pulpit.PoleWskaznika(el.Styl, el.P[0], el.P[1], NazwaWskaznika(o, el));
        if (el.Typ == ObrSymbole.StrzalkaBlokady && Pulpit.StrzalkaNadTorem && ObrSymbole.Pozycja(o, el) is var (sx, sy, _, _)) { var sr = Pulpit.PoleStrzalki(new Point(sx, sy)); sr.Inflate(2, 2); return sr; }
        if (el.Typ == ObrSymbole.Napis && NapisObrys(o, el) is Rect nr) { nr.Inflate(2, 2); return nr; }
        if (el.Typ == ObrSymbole.Linia && ObrSymbole.PunktyLinii(el) is { Count: >= 2 } lp)
        {
            double x0 = lp.Min(q => q[0]), x1 = lp.Max(q => q[0]), y0 = lp.Min(q => q[1]), y1 = lp.Max(q => q[1]);
            return new Rect(x0 - 4, y0 - 4, x1 - x0 + 8, y1 - y0 + 8);
        }
        if (ObrSymbole.Pozycja(o, el) is not var (x, y, _, _)) return null;
        return new Rect(x - 14, y - 12, 28, 24);
    }

    /// <summary>
    /// Powtórzenie stanu urządzenia w stanie zasadniczym – jak na pulpicie (PanelView.DrawRepeater): sygnalizator – pusty trójkąt (jak WJ / WY z gry),
    /// inne – symbol obiektu; nie wskazano urządzenia – „?”.
    /// </summary>
    void Powtorzenie(DrawingContext dc, ObrElement el, Brush c)
    {
        if (ObrSymbole.Pozycja(Obraz ?? new ObrObraz(), el) is not var (x, y, ux, _)) return;
        int d = ux < 0 ? -1 : 1;
        var info = PowtorzenieInfo?.Invoke(el.Powtarza);
        // stacja z gry: przypięte do obiektu gry (rodzaj „syg”) – pusty trójkąt jak powtórzenie sygnalizatora
        if (info == null && string.IsNullOrEmpty(el.Powtarza) && Obraz != null && ObrSymbole.PowtorzenieZGry?.Invoke(Obraz.Id, el.Id) == true)
            info = (ObrPowtorzenia.Sygnalizator, null, null);
        if (el.Na != null && c != Ghost) dc.DrawRectangle(Pulpit.Bg, null, new Rect(x - 9, y - 4, 18, 8));     // przerwa w torze pod symbolem
        var bg = Pulpit.Bg;
        void Znak(string t, double size)
        {
            var ft = new FormattedText(t, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Mono, size, c, 1.0);
            dc.DrawText(ft, new Point(x - ft.Width / 2, y - ft.Height / 2));
        }
        switch (info?.Rodzaj)
        {
            case ObrPowtorzenia.Sygnalizator:
                {
                    // jak powtarzacze WJ / WY na pulpicie z gry (Łazy): pusty trójkąt, bez względu na rodzaj sygnalizatora
                    Pulpit.Powtarzacz(dc, x, y, d, c, true);
                    break;
                }
            case ObrPowtorzenia.Zwrotnica: Znak("+", 13); break;
            case ObrPowtorzenia.Wykolejnica: Pulpit.Wykolejnica(dc, x, y, c); break;
            case ObrPowtorzenia.Odcinek: case ObrPowtorzenia.Szlak: dc.DrawLine(new Pen(c, Pulpit.Tor), new Point(x - 11, y), new Point(x + 11, y)); break;
            default: Znak("?", 11); break;
        }
    }

    /// <summary>Nazwa posterunku wskaźnika stacji (bez wpisu – pierwszy posterunek obrazu).</summary>
    string NazwaWskaznika(ObrObraz o, ObrElement el)
    {
        var id = el.Post ?? o.Posterunki.FirstOrDefault();
        return id == null ? "posterunek?" : NazwaPosterunku?.Invoke(id) ?? id;
    }

    /// <summary>Rzędne torów poziomych obrazu przecinanych w <paramref name="x"/> między <paramref name="y0"/> a <paramref name="y1"/> (przerwy w linii przejazdu).</summary>
    static List<double> ToryW(ObrObraz o, double x, double y0, double y1)
    {
        var r = new List<double>();
        foreach (var e in o.Odcinki)
        {
            var (a, b) = ObrGraf.Konce(o, e);
            if (a == null || b == null) continue;
            var pk = new List<int[]> { a }; pk.AddRange(e.Pkt); pk.Add(b);
            for (int i = 0; i + 1 < pk.Count; i++)
                if (pk[i][1] == pk[i + 1][1] && Math.Min(pk[i][0], pk[i + 1][0]) <= x && Math.Max(pk[i][0], pk[i + 1][0]) >= x && pk[i][1] > y0 && pk[i][1] < y1 && !r.Contains(pk[i][1])) r.Add(pk[i][1]);
        }
        return r;
    }

    /// <summary>Kształt elementu w barwie stanu zasadniczego (cień – <paramref name="c"/> półprzezroczysty).</summary>
    void Symbol(DrawingContext dc, ObrObraz o, ObrElement el, Brush c)
    {
        if (el.Typ == ObrSymbole.WskaznikStacji)
        {
            // wskaźnik stacji w stanie zasadniczym: kreska życia stoi, napięcie nastawcze załączone, licznik 0 – ten sam kod co na pulpicie
            if (el.P == null) return;
            if (c == Ghost) { dc.DrawRectangle(null, new Pen(Ghost, 1), Pulpit.PoleWskaznika(el.Styl, el.P[0], el.P[1], NazwaWskaznika(o, el))); return; }
            Pulpit.WskaznikStacji(dc, el.Styl, el.P[0], el.P[1], new StanWskaznika(NazwaWskaznika(o, el), 0, true, false, 0), (t, p, h, b, sr) => TekstW(dc, t, p.X, p.Y, h, b, !sr));
            return;
        }
        if (el.Typ == ObrSymbole.StrzalkaBlokady && Pulpit.StrzalkaNadTorem)
        {
            // strzałka nad torem (MOR): poza obrotem toru – zawsze pozioma, bez kierunku (szara, dwustronna)
            if (ObrSymbole.Pozycja(o, el) is var (sx, sy, sux, suy)) Pulpit.StrzalkaBlokady(dc, new Point(sx, sy), new Vector(sux, suy), 0, c, c);
            return;
        }
        if (el.Typ == ObrSymbole.PolePip)
        {
            // okno numeru pociągu w stanie zasadniczym (szlak wolny): szare pole z białą ramką (wzór GrM; na pulpicie – PanelView.DrawTrainField)
            if (el.P == null) return;
            var r = ObrSymbole.Rozmiar(el);
            if (c == Ghost) dc.DrawRectangle(null, new Pen(Ghost, 1.2), new Rect(el.P[0], el.P[1], r[0], r[1]));
            else dc.DrawRectangle(Pulpit.PolePociagu, new Pen(Pulpit.White, 1.2), new Rect(el.P[0], el.P[1], r[0], r[1]));
            return;
        }
        if (el.Typ == ObrSymbole.OdstepySbl)
        {
            // odstępy SBL: wycięcie toru szlakowego pod rzędem, kreski pól jak tor (szare) – w rzędzie i w kolumnie
            var pola = ObrSymbole.PolaSbl(o, el);
            if (pola.Count == 0 || ObrSymbole.Pozycja(o, el) is not var (ex, ey, eux, euy)) return;
            int n = el.Pola ?? 0;
            // wycięcie do końca rzędu i 2 j. dalej; MOR-1: pole najbliżej stacji dochodzi do toru przed semaforem bez przerwy (wzór Będzina)
            var sbl = o.Styl.Sbl;
            double dlr = n * ObrSymbole.DlPolaSbl(o, el), pz = sbl.PoleDoSemafora ? 0 : 2;
            if (n > 0 && c != Ghost) dc.DrawLine(new Pen(Pulpit.Bg, 8), new Point(ex - eux * 2, ey - euy * 2), new Point(ex + eux * (dlr + pz), ey + euy * (dlr + pz)));
            var pen = new Pen(c, Pulpit.Tor) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
            for (int i = 0; i < pola.Count; i++)
            {
                var (ax, ay, bx, by, kol) = pola[i];
                if (i == 0 && !kol && sbl.PoleDoSemafora && n > 0) { bx = ex + eux * (dlr + 0.5); by = ey + euy * (dlr + 0.5); }
                dc.DrawLine(pen, new Point(ax, ay), new Point(bx, by));
            }
            return;
        }
        if (el.Typ == ObrSymbole.Peron)
        {
            if (el.P == null) return;
            var r = ObrSymbole.Rozmiar(el);
            if (c == Ghost) dc.DrawRectangle(null, new Pen(Ghost, 1.4), new Rect(el.P[0], el.P[1], r[0], r[1]));
            else Pulpit.Peron(dc, new Rect(el.P[0], el.P[1], r[0], r[1]), el.Styl);
            return;
        }
        if (JestNastawnia(el))
        {
            // ikona nastawni nad skrótem (skala = wysokość liter / 10) – ten sam kod co na pulpicie
            var nd = el.Opisy.FirstOrDefault() ?? new ObrOpis();
            if (OpisPkt(o, el, nd) is var (nx, ny)) Pulpit.Nastawnia(dc, nx, ny, ObrSymbole.WysNapisu(el) / ObrSymbole.NapisWys, c == Ghost ? Ghost : Pulpit.Dim2);
            return;
        }
        if (el.Typ == ObrSymbole.PowtorzenieStanu) { Powtorzenie(dc, el, c); return; }
        if (el.Typ == ObrSymbole.Linia)
        {
            var lp = ObrSymbole.PunktyLinii(el).Select(q => new Point(q[0], q[1])).ToList();
            PulpitGeometria.Linia(dc, lp, Pulpit.PioroLinii(el.Styl != ObrSymbole.LiniaCiagla, c == Ghost ? Ghost : null));
            return;
        }
        if (el.Typ == ObrSymbole.Chlebek)
        {
            if (el.P != null) Pulpit.Chlebek(dc, el.P[0], el.P[1], el.Kier < 0 ? -1 : 1, c == Ghost ? Ghost : Pulpit.Label);
            return;
        }
        if (ObrSymbole.Pozycja(o, el) is not var (x, y, ux, uy)) return;
        var bg = Pulpit.Bg;
        double ang = Math.Atan2(uy, ux) * 180 / Math.PI;
        dc.PushTransform(new RotateTransform(ang, x, y));
        try
        {
            switch (el.Typ)
            {
                case ObrSymbole.Semafor:
                    if (el.Styl == ObrSymbole.SemWjazdowyUkryty)
                    {
                        // blokada bez semafora wjazdowego: na pulpicie tylko trójkąt końca przebiegu; semafor blado – tylko w edytorze, do zaznaczania
                        var blady = c.Clone(); blady.Opacity = 0.25; blady.Freeze();
                        Pulpit.Wjazdowy(dc, x, y, 1, blady, bg, true); Pulpit.KoniecWyjazdu(dc, x, y, 1, c);
                        break;
                    }
                    Rys.Wytnij(dc, el, x, y);
                    if (el.Styl == ObrSymbole.SemWjazdowy) { Pulpit.Wjazdowy(dc, x, y, 1, c, bg); Pulpit.KoniecWyjazdu(dc, x, y, 1, c); }
                    else if (el.Styl == ObrSymbole.SemWjazdowyBez) Pulpit.Wjazdowy(dc, x, y, 1, c, bg, false);
                    else Pulpit.Semafor(dc, x, y, 1, c, el.Styl != ObrSymbole.SemPociagowy);
                    break;
                case ObrSymbole.Tarcza: Rys.Wytnij(dc, el, x, y); Pulpit.Tarcza(dc, x, y, 1, c); break;
                case ObrSymbole.Powtarzacz: Rys.Wytnij(dc, el, x, y); Pulpit.Powtarzacz(dc, x, y, 1, c, el.Styl != ObrSymbole.PowtTarcza); break;
                case ObrSymbole.Pk:
                    {
                        // strona opisu w układzie obróconym wzdłuż ostrza
                        var od = (opisDrag is var (oid, _, _, _, dd) && oid == el.Id ? dd : el.Opisy.FirstOrDefault()?.D) ?? ObrSymbole.OpisDomyslny(o, el);
                        Rys.Wytnij(dc, el, x, y); Pulpit.Pk(dc, x, y, 1, c == Ghost ? c : Pulpit.BarwaPk, od[1] * ux - od[0] * uy < 0 ? -1 : 1); break;
                    }
                case ObrSymbole.Przerwa: Pulpit.Przerwa(dc, x, y, c == Ghost ? Ghost : bg); break;
                case ObrSymbole.Wykolejnica: Rys.Wytnij(dc, el, x, y); Pulpit.Wykolejnica(dc, x, y, c); break;
                case ObrSymbole.Koziol: Pulpit.Koziol(dc, x, y, 1, c, ObrGraf.Przy(o, el.Na).FirstOrDefault()?.Styl == ObrOdcinek.BezKontroli); break;
                case ObrSymbole.StrzalkaBlokady: case ObrSymbole.KoniecSzlaku: Pulpit.StrzalkaNeutralna(dc, new Point(x, y), new Vector(1, 0), c, bg); break;
                case ObrSymbole.Przejazd:
                    {
                        var r = ObrSymbole.Rozmiar(el);
                        if (c == Ghost) dc.DrawLine(new Pen(Ghost, 3), new Point(x, y - r[0]), new Point(x, y + r[1]));
                        else
                        {
                            // tory przecinane przez linię (przerwy w stylach, które je mają) – w układzie obróconym; tor ukośny lub pionowy – bez przerw
                            List<double> tory = null;
                            if (Math.Abs(uy) < 1e-6) { int sg = ux < 0 ? -1 : 1; tory = ToryW(o, x, Math.Min(y - sg * r[0], y + sg * r[1]), Math.Max(y - sg * r[0], y + sg * r[1])).Select(t => y + sg * (t - y)).ToList(); }
                            Pulpit.Przejazd(dc, x, y - r[0], y + r[1], el.Styl ?? "Y", null, null, tory);
                        }
                        break;
                    }
                // sam opis albo węzeł torów – bez kształtu
                case ObrSymbole.NumerToru: case ObrSymbole.OpisOdcinka: case ObrSymbole.Napis: case ObrSymbole.Zwrotnica: case ObrGraf.Skrzyzowanie: case ObrGraf.RozjazdKrzyzowy: break;
                default: PulpitStyl.Nieznany(dc, x, y); break;
            }
        }
        finally { dc.Pop(); }
        if (el.Typ == ObrSymbole.NumerToru && el.Opisy.FirstOrDefault() is ObrOpis nt && !string.IsNullOrEmpty(nt.Tekst))
        {
            // niewidoczny – w edytorze ramka przerywana, na pulpicie i w PNG nic
            if (ObrSymbole.Ukryty(el)) { if (!Czysty) dc.DrawRectangle(null, new Pen(Ghost, 0.8) { DashStyle = DashStyles.Dash }, Pulpit.PoleNumeruToru(x + nt.D[0], y + nt.D[1], nt.Tekst)); }
            else dc.DrawRectangle(bg, null, Pulpit.PoleNumeruToru(x + nt.D[0], y + nt.D[1], nt.Tekst));
        }
    }

    /// <summary>Opisy elementu; zwrotnica – numer z „+” po stronie położenia zasadniczego (PanelView).</summary>
    void Opisy(DrawingContext dc, ObrObraz o, ObrElement el)
    {
        for (int i = 0; i < el.Opisy.Count; i++)
        {
            var d = el.Opisy[i];
            if (opisDrag is var (oid, idx, _, _, dd) && oid == el.Id && idx == i && preview == null) d = new ObrOpis { Rola = d.Rola, Tekst = d.Tekst, D = dd };
            if (OpisPkt(o, el, d, i) is not var (x, y)) continue;
            if (string.IsNullOrEmpty(d.Tekst))
            {
                // pusty opis – miejsce widać tylko w edytorze
                if (!Czysty && el.Typ is not (ObrSymbole.Peron or ObrSymbole.Napis)) dc.DrawRectangle(null, new Pen(Ghost, 0.8) { DashStyle = DashStyles.Dot }, new Rect(x - 6, y - 5, 12, 10));
                continue;
            }
            if (ObrSymbole.Ukryty(el)) { if (!Czysty) TekstW(dc, d.Tekst, x, y, RozmiarOpisu(el.Typ), Ghost); continue; }
            if (el.Typ == ObrSymbole.Napis)
            {
                // napis dowolnej wysokości; nastawnia – skrót w cudzysłowie 3·k j. pod punktem (jak pulpit)
                double h = RozmiarOpisu(el);
                if (JestNastawnia(el) && !Pulpit.SkrotNastawni) { if (!Czysty) TekstW(dc, d.Tekst, x, y + 22 * h / ObrSymbole.NapisWys, h * 0.7, Ghost); continue; }     // skrót bez napisu na pulpicie – w edytorze blado pod ikoną
                TekstW(dc, TekstNapisu(el, d.Tekst), x, JestNastawnia(el) ? y + 3 * h / ObrSymbole.NapisWys : y, h, BarwaOpisu(el.Typ));
                continue;
            }
            TekstW(dc, d.Tekst, x, y, RozmiarOpisu(el.Typ), BarwaOpisu(el.Typ), el.Typ == ObrSymbole.Przejazd && Rys.OpisPrzejazduOdLewej);
            if (el.Typ == ObrSymbole.Zwrotnica && i == 0 && Pulpit.PlusPrzyNumerze)
            {
                var plus = ObrSymbole.OdcinekPlus(o, el.Na, el.Styl == ObrSymbole.PlusBok);
                int pd = plus != null ? ObrGraf.Kier(o, plus, el.Na).X : 0;
                if (pd == 0) pd = -(ObrSymbole.Iglica(o, el.Na)?.X ?? 1);
                TekstW(dc, "+", x + pd * (5 + d.Tekst.Length * 3.2), y - 2, 8, Pulpit.White);
            }
        }
    }
}
