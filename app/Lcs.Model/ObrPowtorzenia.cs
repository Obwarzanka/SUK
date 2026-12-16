// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace Lcs.Model;

/// <summary>
/// Powtórzenie stanu urządzenia na pulpicie (prośba właściciela 2026-12-09): w dowolnym miejscu obrazu symbol, który pokazuje stan
/// wskazanego obiektu UT – np. semafora wjazdowego stacji sąsiedniej albo jej semafora wyjazdowego w naszym kierunku, zwrotnicy,
/// odcinka, wykolejnicy czy szlaku. Powtórzenie nie jest urządzeniem (nie stoi na torze, nie przyjmuje poleceń) – tylko pokazuje stan.
/// Element obrazu <see cref="ObrSymbole.PowtorzenieStanu"/>, obiekt w <see cref="ObrElement.Powtarza"/> (wybiera człowiek we Właściwościach),
/// w pliku symulatora – <c>display.repeaters</c> (<c>kind</c>, <c>obj</c> – nazwa obiektu w symulatorze).
/// </summary>
public static class ObrPowtorzenia
{
    /// <summary>Rodzaje powtarzanych obiektów (klucz <c>kind</c> w pliku symulatora).</summary>
    public const string Sygnalizator = "signal", Zwrotnica = "switch", Odcinek = "section", Szlak = "block", Wykolejnica = "derailer";

    /// <summary>Rodzaj obiektu UT do powtórzenia; null – nie da się go powtórzyć (albo usunięty z UT).</summary>
    public static string Rodzaj(UtProject ut, string id)
    {
        if (ut == null || string.IsNullOrEmpty(id)) return null;
        if (ut.Devices.FirstOrDefault(d => d.Id == id) is UtDevice d)
            return d.Kind is UtDevice.Semafor or UtDevice.TarczaMan or UtDevice.TarczaOstrz ? Sygnalizator : d.Kind == UtDevice.Wykolejnica ? Wykolejnica : null;
        if (ut.Turnouts.Any(z => z.Id == id)) return Zwrotnica;
        if (ut.Sections.Any(s => s.Id == id)) return Odcinek;
        if (ut.Lines.Any(l => l.Id == id)) return Szlak;
        return null;
    }

    /// <summary>Symbol sygnalizatora do powtórzenia (semafor, wjazdowy, tarcza, powtarzacz, PK) – jak przy symbolu na torze.</summary>
    public static (string Typ, string Styl)? Sygnal(UtProject ut, string id) => ut?.Devices.FirstOrDefault(d => d.Id == id) is UtDevice d ? ObrSymbole.ZUt(d) : null;

    /// <summary>Opis obiektu na liście wyboru: posterunek, rodzaj i nazwa (np. „KO – semafor A”).</summary>
    public static string Opis(UtProject ut, string id)
    {
        if (ut == null || string.IsNullOrEmpty(id)) return "(nie wskazano)";
        string tor = ut.Devices.FirstOrDefault(d => d.Id == id)?.Track ?? ut.Turnouts.FirstOrDefault(z => z.Id == id)?.Track ?? ut.Sections.FirstOrDefault(s => s.Id == id)?.Track;
        var post = tor != null ? Posterunki.Of(ut, tor)?.Kod : null;
        var nazwa = ut.Sections.FirstOrDefault(s => s.Id == id) is UtSection sc ? $"odcinek {(sc.Name.Length > 0 ? sc.Name : "(bez nazwy)")}"
            : ut.Lines.FirstOrDefault(l => l.Id == id) is UtLine l ? $"szlak {(l.Numer.Length > 0 ? l.Numer : "(bez numeru)")}" + (l.Nazwa?.Length > 0 ? $" ({l.Nazwa})" : "")
            : ZobSymbole.Nazwa(ut, id);
        return (post != null ? post + " – " : "") + nazwa;
    }

    /// <summary>Domyślny napis powtórzenia: nazwa obiektu (semafor – nazwa, zwrotnica – numer, odcinek – nazwa, szlak – numer).</summary>
    public static string NapisDomyslny(UtProject ut, string id) =>
        ut?.Devices.FirstOrDefault(d => d.Id == id)?.Name ?? ut?.Turnouts.FirstOrDefault(z => z.Id == id)?.Number
        ?? ut?.Sections.FirstOrDefault(s => s.Id == id)?.Name ?? ut?.Lines.FirstOrDefault(l => l.Id == id)?.Numer ?? "";

    /// <summary>Obiekty UT, które można powtórzyć – posortowane po posterunku i opisie (lista we Właściwościach).</summary>
    public static List<(string Id, string Opis)> Obiekty(UtProject ut)
    {
        var ids = new List<string>();
        if (ut == null) return new();
        ids.AddRange(ut.Devices.Where(d => Rodzaj(ut, d.Id) != null && d.Name.Length > 0).Select(d => d.Id));
        ids.AddRange(ut.Turnouts.Where(z => z.Number.Length > 0).Select(z => z.Id));
        ids.AddRange(ut.Sections.Where(s => s.Name.Length > 0).Select(s => s.Id));
        ids.AddRange(ut.Lines.Where(l => l.Numer.Length > 0).Select(l => l.Id));
        return ids.Select(id => (id, Opis(ut, id))).OrderBy(x => x.Item2, StringComparer.CurrentCulture).ToList();
    }
}
