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
        if (ut.Turnouts.FirstOrDefault(t => t.Id == id) is UtTurnout t) return t.Number;
        if (Krzyzowe.Parse(ut, id) is var (c, k)) return Krzyzowe.Numer(c, k);
        return "?";
    }

    /// <summary>Zwrotnica UT przypięta do węzła rozjazdu <paramref name="wezel"/> obrazu (pewnie albo potwierdzona); null – brak.</summary>
    public static string ZwrotnicaUt(ObrObraz o, string wezel) =>
        o.Przypiecia.FirstOrDefault(x => x.El == wezel && x.Stan is ObrPrzypiecie.Pewne or ObrPrzypiecie.Potwierdzone)?.Ut;

    /// <summary>
    /// Nowe sprzężenie A–B (w <see cref="ObrDocument.Change"/>): wcześniejsze sprzężenia obu zwrotnic znikają (zwrotnica ma najwyżej jedną parę).
    /// Zwraca błąd albo null.
    /// </summary>
    public static string Sprzez(ObrProject p, string a, string b, bool odwrotne)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return "zwrotnica nie jest przypięta do UT (F8)";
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
