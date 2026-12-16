// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Windows.Controls;
using Lcs.Model;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Zwrotnice sprzężone (np. łącznik): menu PPM węzła rozjazdu – „Sprzęż ze zwrotnicą ▸”, położenia przeciwne, rozłączenie. Para jest
/// w projekcie (<see cref="ObrProject.Sprzezenia"/>, zwrotnice UT), więc obowiązuje na wszystkich obrazach; „Do symulatora…” zapisuje
/// ją w polu „sprz” zwrotnic, a komputer zależności przestawia i utwierdza obie razem.
/// </summary>
public partial class MainWindow
{
    void InitSprzezenia() => View.SprzezeniaNaObrazie = o =>
    {
        var res = new List<(string, string, bool)>();
        if (Doc?.P.Sprzezenia is not { Count: > 0 } lista) return res;
        var wez = o.Wezly.Select(w => (w.Id, Ut: ObrSprzezenia.Klucz(o, w.Id))).Where(x => x.Ut != null).ToList();
        foreach (var s in lista)
            if (wez.FirstOrDefault(x => x.Ut == s.A).Id is string a && wez.FirstOrDefault(x => x.Ut == s.B).Id is string b) res.Add((a, b, s.Odwrotne));
        return res;
    };

    /// <summary>Numer zwrotnicy UT do menu i komunikatów.</summary>
    string NrZwr(string ut) => ObrSprzezenia.Numer(Doc.Ut, ut);

    /// <summary>Pozycje menu PPM węzła rozjazdu dotyczące sprzężenia (pusta lista – węzeł bez przypięcia do UT).</summary>
    List<Control> MenuSprzezenia(string wezel)
    {
        var res = new List<Control>();
        var ut = ObrSprzezenia.Klucz(Obraz, wezel);
        if (ut == null) { res.Add(new MenuItem { Header = "Sprzężenie – najpierw nadaj numer zwrotnicy (E) albo przypnij do UT (F8)", IsEnabled = false }); return res; }
        if (ObrSprzezenia.Dla(Doc.P, ut) is ObrSprzezenie s)
        {
            var nr = NrZwr(ObrSprzezenia.Druga(s, ut));
            res.Add(new MenuItem { Header = $"Sprzężona ze zwrotnicą {nr}" + (s.Odwrotne ? " (położenia przeciwne)" : ""), IsEnabled = false });
            res.Add(Item("Położenia przeciwne („+” jednej to „−” drugiej)", () => OdwrocSprzezenie(wezel), s.Odwrotne));
            res.Add(Item($"Rozłącz sprzężenie z {nr}", () => RozlaczSprzezenie(wezel)));
        }
        // druga zwrotnica: zaznaczony drugi rozjazd albo lista rozjazdów obrazu od najbliższego
        var inne = Obraz.Wezly.Where(w => w.Id != wezel && ObrGraf.RodzajWezla(Obraz, w.Id) == ObrGraf.Rodzaj.Rozjazd)
            .Select(w => (W: w, Ut: ObrSprzezenia.Klucz(Obraz, w.Id))).Where(x => x.Ut != null && x.Ut != ut)
            .GroupBy(x => x.Ut).Select(g => g.First()).ToList();
        if (inne.Count == 0) return res;
        var p0 = Obraz.Wezly.First(w => w.Id == wezel).P;
        var sub = new MenuItem { Header = "Sprzęż ze zwrotnicą" };
        var zazn = View.SelW.Count == 2 && View.SelW.Contains(wezel) ? inne.FirstOrDefault(x => View.SelW.Contains(x.W.Id)) : default;
        if (zazn.W != null) res.Add(Item($"Sprzęż zaznaczone: {NrZwr(ut)} i {NrZwr(zazn.Ut)}", () => Sprzez(wezel, zazn.W.Id)));
        foreach (var x in inne.OrderBy(x => Math.Pow(x.W.P[0] - p0[0], 2) + Math.Pow(x.W.P[1] - p0[1], 2)).Take(12))
        {
            var juz = ObrSprzezenia.Dla(Doc.P, x.Ut) is ObrSprzezenie js ? $" (teraz z {NrZwr(ObrSprzezenia.Druga(js, x.Ut))})" : "";
            sub.Items.Add(Item($"{NrZwr(x.Ut)}{juz}", () => Sprzez(wezel, x.W.Id)));
        }
        res.Add(sub);
        return res;
    }

    /// <summary>Sprzężenie rozjazdów w węzłach <paramref name="wa"/> i <paramref name="wb"/> obrazu (poprzednie pary obu znikają). Błąd albo null.</summary>
    public string Sprzez(string wa, string wb, bool odwrotne = false)
    {
        string a = ObrSprzezenia.Klucz(Obraz, wa), b = ObrSprzezenia.Klucz(Obraz, wb), err = null;
        if (a == null || b == null) err = "zwrotnica bez numeru (E) i bez przypięcia do UT (F8)";
        else Doc.Change($"Sprzężenie zwrotnic {NrZwr(a)} i {NrZwr(b)}", p => err = ObrSprzezenia.Sprzez(p, a, b, odwrotne));
        Message(err != null ? "Sprzężenie: " + err : $"Zwrotnice {NrZwr(a)} i {NrZwr(b)} sprzężone – jedno polecenie przestawia obie, przebieg utwierdza obie");
        View.InvalidateVisual();
        return err;
    }

    public void RozlaczSprzezenie(string wezel)
    {
        var ut = ObrSprzezenia.Klucz(Obraz, wezel);
        if (ObrSprzezenia.Dla(Doc.P, ut) is not ObrSprzezenie s) return;
        var opis = $"{NrZwr(s.A)} i {NrZwr(s.B)}";
        Doc.Change($"Rozłączenie sprzężenia {opis}", p => ObrSprzezenia.Rozlacz(p, ut));
        Message($"Zwrotnice {opis} nie są już sprzężone");
        View.InvalidateVisual();
    }

    public void OdwrocSprzezenie(string wezel)
    {
        var ut = ObrSprzezenia.Klucz(Obraz, wezel);
        if (ObrSprzezenia.Dla(Doc.P, ut) is not ObrSprzezenie s) return;
        var msg = $"Sprzężenie {NrZwr(s.A)} i {NrZwr(s.B)}: " + (s.Odwrotne ? "położenia zgodne" : "położenia przeciwne („+” jednej to „−” drugiej)");
        Doc.Change(s.Odwrotne ? "Sprzężenie – położenia zgodne" : "Sprzężenie – położenia przeciwne", p => { var x = ObrSprzezenia.Dla(p, ut); x.Odwrotne = !x.Odwrotne; });
        Message(msg);
        View.InvalidateVisual();
    }
}
