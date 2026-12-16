// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace Lcs.Model;

/// <summary>
/// Styl zobrazowania – zasady bez rysowania (PLAN_EDYTOR_MOR.md § 2a): kierunki torów, siatka, paleta, klocki, miejsca opisów, strefy.
/// Plik zobrazowania mówi, co to jest; styl – jak wygląda. Jeden plik = jeden styl. Kształty i barwy – <c>PulpitStyl</c> (LcsWidzew/UI).
/// Każdy styl w osobnym pliku <c>ObrStyl.*.cs</c> i bez dziedziczenia po innym stylu; wybór stylu – tylko <see cref="Dla"/>.
/// </summary>
public abstract class ObrStyl
{
    /// <summary>Wartość pola <c>wyglad</c> w pliku; null – plik w wersji 2 (bez pola).</summary>
    public abstract string Wyglad { get; }
    /// <summary>Nazwa dla człowieka (tytuł okna, paleta, komunikaty).</summary>
    public abstract string Nazwa { get; }
    /// <summary>Krok siatki nowego zobrazowania [j.].</summary>
    public abstract int Siatka { get; }
    /// <summary>Kierunki torów: najmniejszy krok [j.] w każdą stronę.</summary>
    public abstract IReadOnlyList<(int X, int Y)> Kierunki { get; }
    /// <summary>Kierunki słownie do komunikatów, np. „co 45°”.</summary>
    public abstract string KierunkiOpis { get; }
    /// <summary>Waga kierunku przy wyborze najbliższego myszy (1 – zwykły, mniej – wybierany rzadziej).</summary>
    protected abstract double Waga(int x, int y);
    /// <summary>Kąty słownie do komunikatów „kąty …”, np. „45°”.</summary>
    public abstract string Katy { get; }
    /// <summary>Zwykły skos łącznika: ile j. w poziomie na ile w pionie.</summary>
    public abstract (int X, int Y) Skos { get; }
    /// <summary>Krok rzędnych torów przy siatce <paramref name="g"/> – taki, żeby zwykły skos między rzędami kończył się w siatce.</summary>
    public abstract int SiatkaRzedow(int g);
    /// <summary>Pozycja palety symboli; <see cref="Dzial"/> – nagłówek, od którego zaczyna się nowa grupa (null – ta sama grupa), <see cref="Wlasna"/> – nazwa w tym stylu, gdy inna niż zwykła.</summary>
    public sealed record Pozycja(string Typ, string Klawisz, string Dzial = null, string Wlasna = null) { public string Nazwa => Wlasna ?? ObrSymbole.NazwaTypu(Typ); }
    public abstract IReadOnlyList<Pozycja> Paleta { get; }
    /// <summary>Elementy stylu wstawiane poza paletą symboli (klocki, numer zwrotnicy, skrzyżowania).</summary>
    public abstract IReadOnlyList<string> PozaPaleta { get; }
    /// <summary>Odmiany elementu (<see cref="ObrElement.Styl"/>) i ich nazwy w menu; pierwsza – domyślna, pusta lista – bez odmian.</summary>
    public abstract IReadOnlyList<(string Styl, string Nazwa)> Odmiany(string typ);
    /// <summary>Wysokość liter nowego napisu [j.]; null – <see cref="ObrSymbole.NapisWys"/>.</summary>
    public abstract double? WysNapisu { get; }
    /// <summary>Opisy zwrotnic, sygnalizatorów i wykolejnic idą do symulatora z położeniem z obrazu; false – pulpit stawia je sam.</summary>
    public abstract bool OpisyNaPulpit { get; }
    /// <summary>Przejazdy w odmianach (obsługiwany, SSP, bez zależności) z kilometrem nad linią – rodzaj i km idą do symulatora; false – jeden rodzaj, sam opis.</summary>
    public abstract bool RodzajePrzejazdow { get; }
    /// <summary>Zasięg linii nowego przejazdu w górę i w dół od toru [j.].</summary>
    public abstract int ZasiegPrzejazdu { get; }
    /// <summary>
    /// Klocek „koniec szlaku” [j. od końca toru]: środek strzałki blokady (gdy przy końcu nie ma odstępów SBL), semafor wjazdowy – tyle dalej w stronę stacji,
    /// opis odcinka szlaku (0 – bez opisu).
    /// </summary>
    public abstract (int Strzalka, int Semafor, int OpisOdcinka) KoniecSzlakuOdl { get; }
    /// <summary>
    /// Odstępy SBL: długość pola bez wpisu w <c>Rozm[2]</c> [j.], przerwa między polami [j.] (w długości pola) i czy styl ma kolumnę dalszych pól
    /// przy krawędzi obrazu (wzór GrM); <c>NazwyPol</c> – opisy pól idą na pulpit jako napisy nad polami (MOR: nazwy odcinków), a pulpit nie pisze numerów
    /// semaforów odstępowych; <c>PoleDoSemafora</c> – pole najbliżej stacji ciągnie się bez przerwy do semafora wjazdowego (MOR: strzałka blokady nad nim).
    /// </summary>
    public abstract (int Pole, int Przerwa, bool Kolumna, bool NazwyPol, bool PoleDoSemafora) Sbl { get; }
    /// <summary>Klocek „koniec szlaku” przy końcu toru z odstępami SBL długości <paramref name="dl"/> [j.]: środek strzałki blokady i semafor wjazdowy [j. od końca toru].</summary>
    public abstract (double Strzalka, double Semafor) KoniecPrzyOdstepach(double dl);
    /// <summary>Styl ma ten rodzaj elementu; brak – uwaga F7 i znak błędu na obrazie.</summary>
    public bool Zna(string typ) => Paleta.Any(p => p.Typ == typ) || PozaPaleta.Contains(typ);
    /// <summary>Klocki torów z palety i ich rysunek (<see cref="ObrKlocki"/>).</summary>
    public abstract IReadOnlyList<(string Typ, string Nazwa, string Opis)> Klocki { get; }
    public abstract ObrGraf.Fragment Klocek(string typ, int h, int wariant);
    /// <summary>Miejsca zarezerwowane przez pulpit na nowym obrazie.</summary>
    public abstract List<ObrStrefa> StrefyDomyslne(int szer, int wys);
    /// <summary>Prowadnice rzędów nowego obrazu.</summary>
    public abstract List<int> RzedyDomyslne(int wys);
    /// <summary>Domyślne przesunięcie opisu od elementu [j.].</summary>
    public abstract int[] OpisDomyslny(ObrObraz o, ObrElement el);

    /// <summary>Wersja pliku: 2 – bez pola <c>wyglad</c>, 3 – z polem (starszy edytor odmawia otwarcia, zamiast zgubić styl przy zapisie).</summary>
    public int Wersja => Wyglad == null ? ObrProject.Wersja : ObrProject.WersjaZeStylem;

    // ---- wybór stylu ----
    static readonly ObrStyl[] wszystkie = { new ObrStylEbiScreen(), new ObrStylMor1() };
    public static IReadOnlyList<ObrStyl> Wszystkie => wszystkie;
    /// <summary>Styl nowego zobrazowania i okna bez otwartego pliku.</summary>
    public static ObrStyl Nowego => wszystkie[0];
    /// <summary>Styl z pliku; nieznany – błąd, nigdy inny styl w zastępstwie.</summary>
    public static ObrStyl Dla(string wyglad) => wszystkie.FirstOrDefault(s => s.Wyglad == wyglad)
        ?? throw new InvalidDataException($"Nieznany styl zobrazowania „{wyglad}” – plik wymaga nowszej wersji programu");
    /// <summary>Styl pliku o wersji <paramref name="wersja"/> z polem <paramref name="wyglad"/>; niezgodność wersji i pola – błąd.</summary>
    public static ObrStyl ZPliku(int wersja, string wyglad)
    {
        if (wersja == ObrProject.WersjaZeStylem && string.IsNullOrEmpty(wyglad)) throw new InvalidDataException("Plik zobrazowania w wersji 3 nie ma nazwy stylu (pole „wyglad”)");
        var s = Dla(wyglad);
        if (wersja != s.Wersja) throw new InvalidDataException($"Styl „{s.Nazwa}” nie pasuje do wersji pliku zobrazowania ({wersja})");
        return s;
    }

    /// <summary>Powód odmowy przeniesienia rysunku ze stylu <paramref name="zrodlo"/> do <paramref name="cel"/>; null – ten sam styl.</summary>
    public static string Odmowa(string co, ObrStyl zrodlo, ObrStyl cel) =>
        ReferenceEquals(zrodlo, cel) ? null : $"{co} jest w stylu {zrodlo?.Nazwa ?? "nieznanym"}, a to zobrazowanie – {cel?.Nazwa ?? "nieznanym"}. Stylów nie można mieszać.";

    // ---- geometria z kierunków stylu ----
    /// <summary>Krok kierunku od (0, 0) do (dx, dy); null – nie jest to kierunek stylu.</summary>
    (int X, int Y)? KrokDokladny(int dx, int dy)
    {
        foreach (var k in Kierunki)
            if ((long)k.X * dy == (long)k.Y * dx && (long)k.X * dx + (long)k.Y * dy > 0) return k;
        return null;
    }
    /// <summary>Krok kierunku od (0, 0) do (dx, dy); spoza kierunków stylu – same znaki.</summary>
    public (int X, int Y) Krok(int dx, int dy) => KrokDokladny(dx, dy) ?? (Math.Sign(dx), Math.Sign(dy));

    /// <summary>Odcinek leży w jednym z kierunków stylu (albo ma zerową długość).</summary>
    public bool Osiowy(int[] a, int[] b) => a[0] == b[0] && a[1] == b[1] || KrokDokladny(b[0] - a[0], b[1] - a[1]) != null;

    /// <summary>
    /// Następny punkt pióra od <paramref name="prev"/> (plan § 5): kierunek stylu najbliższy myszy, długość do siatki; koniec ukosu albo pionu
    /// przykleja się do prowadnicy rzędu bliższej niż <paramref name="tol"/> j. (rzędy torów § 2).
    /// </summary>
    public int[] Kierunek(int[] prev, double x, double y, int g, IList<int> rzedy = null, double tol = 0)
    {
        double dx = x - prev[0], dy = y - prev[1];
        if (Math.Abs(dx) < 1e-9 && Math.Abs(dy) < 1e-9) return new[] { prev[0], prev[1] };
        var (ux, uy) = Kierunki.MaxBy(k => (dx * k.X + dy * k.Y) / Math.Sqrt(k.X * k.X + k.Y * k.Y) * Waga(k.X, k.Y));
        int n = Math.Max(0, ZobTory.Grid((dx * ux + dy * uy) / (ux * ux + uy * uy), g));
        if (uy != 0 && rzedy != null)
        {
            // prowadnica najbliższa końcowi – koniec dokładnie na niej (gdy po drodze w tę stronę)
            int ey = prev[1] + uy * n;
            var r = rzedy.Where(ry => Math.Abs(ry - ey) <= tol && Math.Sign(ry - prev[1]) == Math.Sign(uy) && (ry - prev[1]) % uy == 0)
                .OrderBy(ry => Math.Abs(ry - ey)).Cast<int?>().FirstOrDefault();
            if (r is int ry2) n = (ry2 - prev[1]) / uy;
        }
        return new[] { prev[0] + ux * n, prev[1] + uy * n };
    }

    /// <summary>Punkt siatki na odcinku najbliższy (x, y) – na ukosie w punktach, gdzie x i y są w siatce.</summary>
    public int[] NaOdcinku(int[] a, int[] b, double x, double y, int g)
    {
        var rr = ObrGraf.Rzut(a, b, x, y);
        if (KrokDokladny(b[0] - a[0], b[1] - a[1]) is not var (ux, uy)) return new[] { (int)Math.Round(rr.X), (int)Math.Round(rr.Y) };
        int len = ux != 0 ? (b[0] - a[0]) / ux : (b[1] - a[1]) / uy;
        // na torze poziomym / pionowym – rzędna siatki; na ukosie od węzła w siatce też wychodzi siatka
        int k = uy == 0 ? (ZobTory.Grid(rr.X, g) - a[0]) / ux : ux == 0 ? (ZobTory.Grid(rr.Y, g) - a[1]) / uy : ZobTory.Grid(rr.T * len, g);
        k = Math.Clamp(k, 0, len);
        return new[] { a[0] + ux * k, a[1] + uy * k };
    }
}
