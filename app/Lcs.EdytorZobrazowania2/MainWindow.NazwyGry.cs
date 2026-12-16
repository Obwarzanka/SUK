// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using Lcs.Model;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Nazwy odcinków stacyjnych z ID gry (polecenie właściciela 2026-12-15: „bez skrótów typu Lc_Itz”, pisownia wg wzoru Będzina: JTZ, it2854): opis odcinka
/// (element „opis odcinka”) dostaje nazwę z <see cref="ObrMapaGry.NazwaOdcinka"/>. Przy przypięciu odcinków toru – opis na tych
/// odcinkach (pusty albo z poprzedniego przypięcia); w stylu z opisami na pulpicie (MOR-1) brakujący opis powstaje sam.
/// „Nazwy odcinków z gry” – to samo dla wszystkich odcinków obrazu z obiektem gry. Pola odstępów SBL mają własne nazwy (MainWindow.PolaSbl.cs).
/// </summary>
public partial class MainWindow
{
    /// <summary>Obiekt gry odcinka rysunku: z mapy albo wyliczony przez konwerter; null – brak / „bez obiektu gry”.</summary>
    string GraOdcinka(ObrObraz o, string e)
    {
        var g = MapaGry?.Gra(o.Id, ObrMapaGry.Odcinki, e) ?? StanGry?.Stan(o.Id, ObrMapaGry.Odcinki, e)?.Gra;
        return string.IsNullOrWhiteSpace(g) || g == ObrMapaGry.Bez ? null : g;
    }

    /// <summary>Odcinki rysunku pod odstępami SBL i izolacje pól – te nazywa się jako pola.</summary>
    HashSet<string> PodSbl(ObrObraz o, out HashSet<string> graPol)
    {
        graPol = new(StringComparer.OrdinalIgnoreCase);
        var e = new HashSet<string>();
        foreach (var el in o.Elementy.Where(x => x.Typ == ObrSymbole.OdstepySbl))
        {
            if (el.Na != null) e.Add(el.Na);
            if (MapaGry != null) foreach (var g in MapaGry.Pola(o.Id, el.Id)) if (g.Length > 0) graPol.Add(g);
        }
        return e;
    }

    static double Dlugosc(ObrObraz o, ObrOdcinek e)
    {
        var (a, b) = ObrGraf.Konce(o, e);
        var p = new List<int[]> { a }; p.AddRange(e.Pkt); p.Add(b);
        return p.Zip(p.Skip(1)).Sum(q => Math.Sqrt(Math.Pow(q.Second[0] - q.First[0], 2) + Math.Pow(q.Second[1] - q.First[1], 2)));
    }

    /// <summary>
    /// Nazwy z gry dla odcinków <paramref name="ids"/> (null – wszystkie odcinki obrazu z obiektem gry). <paramref name="stare"/> – obiekty gry
    /// przed przypięciem (opis z poprzedniego przypięcia można zastąpić); <paramref name="sila"/> – zastąp też opisy wpisane ręcznie.
    /// Zwraca (zmienione, nowe opisy).
    /// </summary>
    public (int Zm, int Nowe) NazwyOdcinkowZGry(IEnumerable<string> ids = null, Dictionary<string, string> stare = null, bool sila = false)
    {
        var o = Obraz; if (o == null || MapaGry == null) return (0, 0);
        var sbl = PodSbl(o, out var graPol);
        var grupy = (ids ?? o.Odcinki.Select(e => e.Id)).Distinct()
            .Where(e => !sbl.Contains(e) && ObrGraf.Odcinek(o, e) != null)
            .Select(e => (e, g: GraOdcinka(o, e))).Where(x => x.g != null && !graPol.Contains(x.g) && ObrMapaGry.NazwaOdcinka(x.g) != null)
            .GroupBy(x => x.g, StringComparer.OrdinalIgnoreCase).ToList();
        if (grupy.Count == 0) return (0, 0);
        // cały odcinek gry na obrazie (także odcinki rysunku spoza wyboru) – czy ma już opis
        var wszystkie = o.Odcinki.Select(e => e.Id).Where(e => !sbl.Contains(e)).GroupBy(e => GraOdcinka(o, e) ?? "", StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.ToList(), StringComparer.OrdinalIgnoreCase);
        var zmiany = new List<(string El, string Tekst)>(); var nowe = new List<(string Na, string Tekst)>();
        foreach (var gr in grupy)
        {
            var n = ObrMapaGry.NazwaOdcinka(gr.Key);
            var calosc = wszystkie.GetValueOrDefault(gr.Key) ?? gr.Select(x => x.e).ToList();
            var opisy = o.Elementy.Where(x => x.Typ == ObrSymbole.OpisOdcinka && calosc.Contains(x.Na)).ToList();
            foreach (var el in opisy)
            {
                var t = el.Opisy.FirstOrDefault()?.Tekst ?? "";
                if (t == n) continue;
                var poprz = gr.Select(x => stare?.GetValueOrDefault(x.e)).Where(s => s != null).ToArray();
                if (sila || OpisZGry(t, poprz.Append(gr.Key).ToArray())) zmiany.Add((el.Id, n));
            }
            if (opisy.Count == 0 && o.Styl.OpisyNaPulpit && o.Styl.Zna(ObrSymbole.OpisOdcinka))
                nowe.Add((calosc.Select(e => ObrGraf.Odcinek(o, e)).Where(e => e != null).OrderByDescending(e => Dlugosc(o, e)).First().Id, n));
        }
        if (zmiany.Count + nowe.Count == 0) return (0, 0);
        Ch(ids == null ? "Nazwy odcinków z gry" : "Nazwa odcinka z gry", q =>
        {
            foreach (var (id, t) in zmiany) if (q.Elementy.FirstOrDefault(x => x.Id == id) is { } el && el.Opisy.Count > 0) el.Opisy[0].Tekst = t;
            foreach (var (na, t) in nowe) ObrSymbole.Nowy(q, ObrSymbole.OpisOdcinka, na, 0.5, 1).Opisy[0].Tekst = t;
        });
        return (zmiany.Count, nowe.Count);
    }

    /// <summary>Przycisk „Nazwy odcinków z gry” (zakładka Gra).</summary>
    public void NazwyOdcinkowZGryPrzycisk()
    {
        var (zm, nw) = NazwyOdcinkowZGry(sila: true);
        Message(zm + nw == 0 ? "Nazwy odcinków z gry: bez zmian" : $"Nazwy odcinków z gry: zmienione {zm}, nowe opisy {nw}");
        if (Side.SelectedItem == TabGra || graZbudowana) RefreshGra();
    }
}
