// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace Lcs.Model;

/// <summary>
/// Para zwrotnic sprzężonych (np. łącznik): jedno polecenie przestawia obie, przebieg utwierdza obie, a położenie jednej wynika z drugiej.
/// A, B – zwrotnice UT: id rozjazdu albo koniec rozjazdu krzyżowego (<see cref="Krzyzowe.Id"/>). Odwrotne – „+” jednej to „−” drugiej
/// (domyślnie obie w tym samym położeniu). Sprzężenie projektuje człowiek w edytorze zobrazowania; symulator dostaje je w polu „sprz” zwrotnicy.
/// </summary>
public class ObrSprzezenie
{
    public string A { get; set; } = "";
    public string B { get; set; } = "";
    public bool Odwrotne { get; set; }
}

public static class ObrSprzezenia
{
    /// <summary>Sprzężenie, w którym jest zwrotnica UT <paramref name="ut"/>; null – brak.</summary>
    public static ObrSprzezenie Dla(ObrProject p, string ut) => ut == null ? null : p.Sprzezenia?.FirstOrDefault(s => s.A == ut || s.B == ut);

    /// <summary>Druga zwrotnica sprzężenia.</summary>
    public static string Druga(ObrSprzezenie s, string ut) => s.A == ut ? s.B : s.A;

    /// <summary>Numer zwrotnicy UT do opisów (rozjazd albo koniec rozjazdu krzyżowego); „?” – brak w UT.</summary>
    public static string Numer(UtProject ut, string id)
    {
        if (id?.StartsWith(PrefiksNumeru) == true) return id[PrefiksNumeru.Length..];
        if (ut.Turnouts.FirstOrDefault(t => t.Id == id) is UtTurnout t) return t.Number;
        if (Krzyzowe.Parse(ut, id) is var (c, k)) return Krzyzowe.Numer(c, k);
        return "?";
    }

    /// <summary>Zwrotnica UT przypięta do węzła rozjazdu <paramref name="wezel"/> obrazu (pewnie albo potwierdzona); null – brak.</summary>
    public static string ZwrotnicaUt(ObrObraz o, string wezel) =>
        o.Przypiecia.FirstOrDefault(x => x.El == wezel && x.Stan is ObrPrzypiecie.Pewne or ObrPrzypiecie.Potwierdzone)?.Ut;

    /// <summary>Przedrostek klucza zwrotnicy bez UT (zobrazowanie SimRail): „nr:” + numer zwrotnicy z obrazu.</summary>
    public const string PrefiksNumeru = "nr:";

    /// <summary>
    /// Klucz zwrotnicy do sprzężenia: zwrotnica UT przypięta do węzła, a bez przypięcia „nr:numer” z numeru zwrotnicy na obrazie
    /// (zobrazowanie SimRail bez UT – zob_do_suk.py łączy po numerze). Null – węzeł bez przypięcia i bez numeru.
    /// </summary>
    public static string Klucz(ObrObraz o, string wezel)
    {
        if (ZwrotnicaUt(o, wezel) is string ut) return ut;
        var nr = ObrSymbole.ZwrotnicaW(o, wezel)?.Opisy.FirstOrDefault()?.Tekst?.Trim();
        return string.IsNullOrEmpty(nr) ? null : PrefiksNumeru + nr;
    }

    /// <summary>
    /// Nowe sprzężenie A–B (w <see cref="ObrDocument.Change"/>): wcześniejsze sprzężenia obu zwrotnic znikają (zwrotnica ma najwyżej jedną parę).
    /// Zwraca błąd albo null.
    /// </summary>
    public static string Sprzez(ObrProject p, string a, string b, bool odwrotne)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return "zwrotnica bez numeru i bez przypięcia do UT (F8)";
        if (a == b) return "to ta sama zwrotnica";
        Rozlacz(p, a); Rozlacz(p, b);
        (p.Sprzezenia ??= new()).Add(new ObrSprzezenie { A = a, B = b, Odwrotne = odwrotne });
        return null;
    }

    /// <summary>Usunięcie sprzężenia zwrotnicy UT <paramref name="ut"/> (w <see cref="ObrDocument.Change"/>).</summary>
    public static void Rozlacz(ObrProject p, string ut)
    {
        p.Sprzezenia?.RemoveAll(s => s.A == ut || s.B == ut);
        if (p.Sprzezenia?.Count == 0) p.Sprzezenia = null;
    }
}
