// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace Lcs.Model;

/// <summary>
/// Zobrazowanie obszaru (PLAN_EDYTOR_ZOBRAZOWANIA.md § 2): obrazy pulpitu wg Ie-104 narysowane przez człowieka, każdy element
/// przypięty do obiektu UT przez jego <c>Id</c>. Plik <c>*.zob.json</c> obok projektu UT; UT jest tylko do odczytu.
/// Współrzędne obrazu w jednostkach „j.” (całkowite, krok siatki 8), 1 j. = 1 piksel monitora przy powiększeniu 1.
/// </summary>
public class ZobProject
{
    public int Version { get; set; } = 1;
    /// <summary>Ścieżka projektu UT względem pliku zobrazowania (poza katalogiem – bezwzględna).</summary>
    public string Ut { get; set; } = "";
    /// <summary>Czas zapisu pliku UT, z którym obraz był ostatnio zapisany – przy zmianie UT edytor ostrzega.</summary>
    public DateTime? UtZapis { get; set; }
    /// <summary>Krok przyciągania [j.].</summary>
    public int Siatka { get; set; } = 8;
    /// <summary>Nazwa stylu z edytora wersji 2 (<see cref="ObrProject.Wyglad"/>) – do sekcji „display” symulatora; null – bez wpisu.</summary>
    public string Wyglad { get; set; }
    /// <summary>Położenie opisów urządzeń idzie do symulatora (<see cref="ObrStyl.OpisyNaPulpit"/>); tylko w pamięci.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool OpisyNaPulpit { get; set; }
    /// <summary>Rodzaj i km przejazdów idą do symulatora (<see cref="ObrStyl.RodzajePrzejazdow"/>); tylko w pamięci.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool RodzajePrzejazdow { get; set; }
    public List<ZobObraz> Obrazy { get; set; } = new();
    /// <summary>Blokada stacyjna (nowy edytor, z <see cref="ObrProject.BlokiStacyjne"/>); null – brak.</summary>
    public List<ObrBlokStacyjny> BlokiStacyjne { get; set; }
    /// <summary>Zwrotnice sprzężone (z <see cref="ObrProject.Sprzezenia"/>); null – brak.</summary>
    public List<ObrSprzezenie> Sprzezenia { get; set; }
}

/// <summary>Obraz pulpitu: szczegółowy (posterunek, Ie-104 § 5) albo poglądowy (obszar, § 6).</summary>
public class ZobObraz
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Nazwa { get; set; } = "";
    public string Rodzaj { get; set; } = Szczegolowy;
    /// <summary>Posterunki z UT pokazane na obrazie (id <see cref="UtPost"/>; Ie-104 § 5 ust. 1).</summary>
    public List<string> Posterunki { get; set; } = new();
    /// <summary>Wymiary obrazu [j.] (decyzja właściciela 2026-10-17: 1920 × 1080).</summary>
    public int Szer { get; set; } = 1920;
    public int Wys { get; set; } = 1080;
    /// <summary>
    /// Opisy odcinków na pulpicie (decyzja właściciela 2026-10-19, plan § 10 pkt 2): <see cref="OpisNaZadanie"/> – na żądanie dyżurnego
    /// (Ie-104 § 5 ust. 2), <see cref="OpisZawsze"/> – stale, <see cref="OpisNie"/> – bez opisów.
    /// </summary>
    public string OpisyOdcinkow { get; set; } = OpisNaZadanie;
    public const string OpisNaZadanie = "nazadanie", OpisZawsze = "zawsze", OpisNie = "nie";
    public static readonly (string Key, string Name)[] OpisyRodzaje = { (OpisNaZadanie, "na żądanie dyżurnego (Ie-104)"), (OpisZawsze, "zawsze"), (OpisNie, "nie pokazuj") };

    /// <summary>Wycinki obrazu z edytora wersji 2 (<see cref="ObrObraz.Wycinki"/>) – kilka zakładek pulpitu z jednego rysunku; null – brak.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<ObrWycinek> Wycinki { get; set; }
    /// <summary>Środek napisu nazwy stacji [j.] (<see cref="ObrObraz.NapisStacji"/>); null – domyślnie na środku u góry.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int[] NapisStacji { get; set; }
    public List<ZobTor> Tory { get; set; } = new();
    public List<ZobSymbol> Zwrotnice { get; set; } = new();
    public List<ZobSymbol> Sygnalizatory { get; set; } = new();
    public List<ZobSymbol> Wykolejnice { get; set; } = new();
    public List<ZobSymbol> Kozly { get; set; } = new();
    /// <summary>Przerwy izolacyjne – licznik osi / złącze UT, punkt na torze obrazu.</summary>
    public List<ZobSymbol> Przerwy { get; set; } = new();
    /// <summary>Opisy odcinków – odcinek UT, <see cref="ZobSymbol.P"/> = środek opisu (nie na torze).</summary>
    public List<ZobSymbol> Odcinki { get; set; } = new();
    public List<ZobSymbol> NumeryTorow { get; set; } = new();
    public List<ZobPeron> Perony { get; set; } = new();
    public List<ZobSymbol> Przejazdy { get; set; } = new();
    public List<ZobSymbol> Szlaki { get; set; } = new();
    public List<ZobNapis> Napisy { get; set; } = new();
    /// <summary>Linie bez znaczenia ruchowego (ramki okręgów, podziały) – element <see cref="ObrSymbole.Linia"/>.</summary>
    public List<ZobLinia> Linie { get; set; } = new();
    /// <summary>Chlebki – półkola z turkusowym opisem (<see cref="ObrSymbole.Chlebek"/>).</summary>
    public List<ZobChlebek> Chlebki { get; set; } = new();
    /// <summary>
    /// Okna numeru pociągu dla szlaku (nowy edytor, etap E6; stary edytor ich nie rysuje): <see cref="ZobSymbol.Ut"/> – szlak UT, <see cref="ZobSymbol.P"/> –
    /// lewy górny róg, <see cref="ZobSymbol.Zasieg"/> – szerokość i wysokość [j.]; null – brak (plik starego edytora bez zmian).
    /// </summary>
    public List<ZobSymbol> PolaPip { get; set; }
    /// <summary>Ramki blokady stacyjnej (nowy edytor); null – brak.</summary>
    public List<ObrRamkaBs> RamkiBs { get; set; }
    /// <summary>
    /// Powtórzenia stanu urządzeń (nowy edytor, <see cref="ObrPowtorzenia"/>): <see cref="ZobSymbol.Ut"/> – obiekt UT, <see cref="ZobSymbol.P"/> – środek symbolu,
    /// <see cref="ZobSymbol.Opis"/> – środek napisu, <see cref="ZobSymbol.Tekst"/> – napis; null – brak.
    /// </summary>
    public List<ZobSymbol> Powtorzenia { get; set; }
    /// <summary>Wskaźniki stacji (<see cref="ObrSymbole.WskaznikStacji"/>): <see cref="ZobSymbol.Ut"/> – posterunek UT, <see cref="ZobSymbol.Tekst"/> – odmiana; null – brak.</summary>
    public List<ZobSymbol> Wskazniki { get; set; }

    /// <summary>
    /// Kopia obrazu z całą treścią (narysowaną przez człowieka) – nowe <c>Id</c> obrazu, torów obrazu i napisów; przypięcia do UT bez zmian.
    /// </summary>
    public ZobObraz Kopia(string nazwa)
    {
        var k = System.Text.Json.JsonSerializer.Deserialize<ZobObraz>(System.Text.Json.JsonSerializer.Serialize(this, UtDocument.Json), UtDocument.Json);
        k.Id = Guid.NewGuid().ToString("N")[..8];
        k.Nazwa = nazwa;
        foreach (var t in k.Tory) t.Id = Guid.NewGuid().ToString("N")[..8];
        foreach (var n in k.Napisy) n.Id = Guid.NewGuid().ToString("N")[..8];
        return k;
    }

    public const string Szczegolowy = "szczegolowy", Pogladowy = "pogladowy";
    public static readonly (string Key, string Name)[] Rodzaje = { (Szczegolowy, "szczegółowy (posterunek)"), (Pogladowy, "poglądowy (obszar)") };
    public static string RodzajName(string r) => Rodzaje.FirstOrDefault(x => x.Key == r).Name ?? r;
}

/// <summary>Kawałek toru UT (tor, km od–do) na obrazie.</summary>
public class ZobUtTor
{
    public string Tor { get; set; }
    public double S0 { get; set; }
    public double S1 { get; set; }
}

/// <summary>Tor obrazu: łamana [j.] przypięta do kawałka toru UT (nie łączy dwóch torów UT).</summary>
public class ZobTor
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public ZobUtTor Ut { get; set; } = new();
    public List<int[]> Pkt { get; set; } = new();
    /// <summary>Kawałek bez kontroli niezajętości – linia przerywana (Ie-104 § 8 ust. 1; oznacza człowiek – plan § 10 pkt 3).</summary>
    public bool BezKontroli { get; set; }
}

/// <summary>
/// Symbol w punkcie obrazu przypięty do obiektu UT: zwrotnica, sygnalizator, wykolejnica, kozioł, przerwa izolacyjna, numer toru,
/// przejazd, strzałka blokady szlaku, opis odcinka (<see cref="ZobRodzaj"/>).
/// </summary>
public class ZobSymbol
{
    public string Ut { get; set; }
    public int[] P { get; set; }
    /// <summary>Strona opisu (−1 / +1); 0 – domyślna.</summary>
    public int Strona { get; set; }
    /// <summary>Miejsce opisu [j.]; null – domyślne.</summary>
    public int[] Opis { get; set; }
    /// <summary>Szlak: indeks końca szlaku UT (0 / 1), przy którym stoi strzałka blokady.</summary>
    public int? Koniec { get; set; }
    /// <summary>Przejazd: zasięg linii przejazdu od punktu na torze [j.] – w górę i w dół; null – 28 / 28.</summary>
    public int[] Zasieg { get; set; }
    /// <summary>Semafor wjazdowy bez trójkąta końca przebiegu wyjazdowego (nowy edytor, odmiana semafora); null – zwykły.</summary>
    public bool? BezKonca { get; set; }
    /// <summary>Semafor wjazdowy niewidoczny na pulpicie – tylko trójkąt końca przebiegu wyjazdowego (blokada bez semafora); null – zwykły.</summary>
    public bool? BezSymbolu { get; set; }
    /// <summary>Powtórzenie stanu: napis pod symbolem; <see cref="Strona"/> – zwrot symbolu sygnalizatora (−1 w lewo); null – inne symbole.</summary>
    public string Tekst { get; set; }
    /// <summary>Wskaźnik A / V: najwięcej zwrotnic przestawianych naraz (stan „A max”); null – bez granicy.</summary>
    public int? Naraz { get; set; }
}

/// <summary>Peron – prostokąt [x, y, szer, wys] w j. (jak na pulpicie: podwójna ramka z numerem).</summary>
public class ZobPeron
{
    public string Ut { get; set; }
    public int[] Prost { get; set; }
    /// <summary>Odmiana peronu (<see cref="ObrSymbole.PeronDol"/>, <see cref="ObrSymbole.PeronObie"/>); null – zwykły.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string Odmiana { get; set; }
}

/// <summary>Linia bez znaczenia ruchowego: łamana [j.], przerywana albo ciągła.</summary>
public class ZobLinia
{
    public List<int[]> Pkt { get; set; } = new();
    public bool Przerywana { get; set; } = true;
}

/// <summary>Chlebek: półkole w punkcie <see cref="P"/> (Kier +1 – nad, −1 – pod), opis turkusowy w punkcie <see cref="Op"/>.</summary>
public class ZobChlebek
{
    public int[] P { get; set; }
    public int Kier { get; set; } = 1;
    public string Tekst { get; set; } = "";
    public int[] Op { get; set; }
}

/// <summary>Napis bez znaczenia ruchowego: nazwa posterunku sąsiedniego, oznaczenie nastawni, dowolny tekst.</summary>
public class ZobNapis
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Tekst { get; set; } = "";
    /// <summary>Środek napisu [j.].</summary>
    public int[] P { get; set; }
    public string Rodzaj { get; set; } = Dowolny;
    /// <summary>Wysokość liter [j.] (null – 10); nastawnia – skala ikony i skrótu <c>Wys / 10</c>.</summary>
    public double? Wys { get; set; }

    public const string Sasiad = "sasiad", Nastawnia = "nastawnia", Dowolny = "dowolny";
    public static readonly (string Key, string Name)[] Rodzaje =
    {
        (Sasiad, "nazwa posterunku sąsiedniego (szary, Ie-104 § 4 ust. 14)"), (Nastawnia, "nastawnia – ikona i skrót w cudzysłowie"), (Dowolny, "dowolny (szary)"),
    };
}
