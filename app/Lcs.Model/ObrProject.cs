// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace Lcs.Model;

/// <summary>
/// Zobrazowanie w wersji 2 (PLAN_EDYTOR_ZOBRAZOWANIA_V2.md § 4): obrazy pulpitu jako samodzielny graf rysunku – węzły, odcinki toru,
/// elementy na odcinkach / w węzłach, opisy przy elementach – i osobno przypięcia do UT. Rysuje się bez UT (§ 0 pkt 2), przypina
/// osobnym krokiem. Plik <c>*.zob.json</c> obok projektu UT z <c>"version": 2</c>; UT jest tylko do odczytu.
/// Współrzędne obrazu w jednostkach „j.” (całkowite, krok siatki 8), 1 j. = 1 piksel monitora przy powiększeniu 1.
/// </summary>
public class ObrProject
{
    public const int Wersja = 2;
    /// <summary>Wersja pliku z nazwą stylu (<see cref="Wyglad"/>) – każdy styl oprócz stylu plików wersji 2.</summary>
    public const int WersjaZeStylem = 3;
    public int Version { get; set; } = Wersja;
    /// <summary>Nazwa stylu zobrazowania (<see cref="ObrStyl.Wyglad"/>), jedna dla całego pliku; null – plik wersji 2.</summary>
    public string Wyglad { get; set; }
    /// <summary>Styl tego zobrazowania; nieznany – błąd.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public ObrStyl Styl => ObrStyl.ZPliku(Version, Wyglad);
    /// <summary>Ścieżka projektu UT względem pliku zobrazowania (poza katalogiem – bezwzględna).</summary>
    public string Ut { get; set; } = "";
    /// <summary>Czas zapisu pliku UT, z którym obraz był ostatnio zapisany – przy zmianie UT edytor ostrzega.</summary>
    public DateTime? UtZapis { get; set; }
    /// <summary>Krok przyciągania [j.] (decyzja właściciela 2026-10-17, § 0 pkt 6).</summary>
    public int Siatka { get; set; } = 8;
    public List<ObrObraz> Obrazy { get; set; } = new();
    /// <summary>
    /// Tablica przebiegów projektowana przez człowieka (ROZWOJ.md etap 3, decyzja właściciela 2026-10-26): symulator czyta tylko te przebiegi.
    /// Null – jeszcze nie projektowano (symulator wyznacza przebiegi z topologii jak dotąd).
    /// </summary>
    public List<ObrPrzebieg> Przebiegi { get; set; }
    /// <summary>Blokada stacyjna (Ie-104 § 8 pkt 20) – bloki nakazu i zgody; null – brak.</summary>
    public List<ObrBlokStacyjny> BlokiStacyjne { get; set; }
    /// <summary>Zwrotnice sprzężone – przestawiane razem jednym poleceniem (<see cref="ObrSprzezenie"/>); null – brak.</summary>
    public List<ObrSprzezenie> Sprzezenia { get; set; }
}

/// <summary>
/// Przebieg w tablicy przebiegów: rodzaj, sygnalizator początkowy, koniec i położenia zwrotnic – nazwy jak w pliku symulatora
/// („MT:A”, „MT:1+ MT:2-”, posortowane); droga, odcinki i ochrona boczna wynikają z układu.
/// </summary>
public class ObrPrzebieg
{
    /// <summary>„P” – pociągowy, „M” – manewrowy.</summary>
    public string Typ { get; set; } = "P";
    public string Od { get; set; } = "";
    public string Do { get; set; } = "";
    public string Zwr { get; set; } = "";
    /// <summary>Przebieg zasadniczy dla tej pary początek – koniec (Ie-104: zasadniczy i wariantowe).</summary>
    public bool Zasadniczy { get; set; }
    /// <summary>Prędkość przebiegu pociągowego ustalona przez projektanta [km/h] (40, 50, 60, 70, 80, 100, 120, 130); 0 – z torów i zwrotnic.</summary>
    public int V { get; set; }

    public string Klucz => $"{Typ} {Od}→{Do} [{Zwr}]";
}

/// <summary>Obraz pulpitu: szczegółowy (posterunek, Ie-104 § 5) albo poglądowy (obszar, § 6).</summary>
public class ObrObraz
{
    public string Id { get; set; } = ObrId.Nowy();
    public string Nazwa { get; set; } = "";
    /// <summary><see cref="ZobObraz.Szczegolowy"/> albo <see cref="ZobObraz.Pogladowy"/> – te same rodzaje co w wersji 1.</summary>
    public string Rodzaj { get; set; } = ZobObraz.Szczegolowy;
    /// <summary>Posterunki z UT pokazane na obrazie (id <see cref="UtPost"/>; Ie-104 § 5 ust. 1).</summary>
    public List<string> Posterunki { get; set; } = new();
    /// <summary>Wymiary obrazu [j.] (decyzja właściciela 2026-10-17: 1920 × 1080).</summary>
    public int Szer { get; set; } = 1920;
    public int Wys { get; set; } = 1080;
    /// <summary>
    /// Środek napisu z nazwą stacji na pulpicie [j.] (nad nim wiersz „Dyżurny ruchu”); null – domyślnie na środku obrazu,
    /// y = <see cref="NapisStacjiY"/> (uwaga właściciela 2026-12-08: napis nachodził na tory).
    /// </summary>
    public int[] NapisStacji { get; set; }
    public const int NapisStacjiY = 118;
    /// <summary>Obraz rośnie sam w prawo i w dół, gdy rysunek wychodzi poza jego krawędź (opcja w zakładce Obraz).</summary>
    public bool AutoRozmiar { get; set; }
    /// <summary>Środek napisu nazwy stacji [j.] – ustawiony albo domyślny.</summary>
    public (int X, int Y) NapisStacjiP => NapisStacji is { Length: 2 } p ? (p[0], p[1]) : (Szer / 2, NapisStacjiY);
    /// <summary>Opisy odcinków na pulpicie – jak <see cref="ZobObraz.OpisyOdcinkow"/>.</summary>
    public string OpisyOdcinkow { get; set; } = ZobObraz.OpisNaZadanie;
    /// <summary>Prowadnice rzędów torów – rzędne y [j.], rosnąco (§ 2: tory w równych rzędach). Tylko w edytorze, nie na pulpicie.</summary>
    public List<int> Rzedy { get; set; } = new();
    /// <summary>Miejsca zarezerwowane przez pulpit (panel poleceń, zegar…) – tory nie powinny na nie wchodzić (§ 2, ramy ekranu).</summary>
    public List<ObrStrefa> Strefy { get; set; } = new();
    public List<ObrWezel> Wezly { get; set; } = new();
    public List<ObrOdcinek> Odcinki { get; set; } = new();
    public List<ObrElement> Elementy { get; set; } = new();
    /// <summary>Przypięcia elementów rysunku do UT – oddzielone od rysunku (§ 4: zmiana rysunku nie gubi przypięć).</summary>
    public List<ObrPrzypiecie> Przypiecia { get; set; } = new();
    /// <summary>Ramki blokady stacyjnej na tym obrazie; null – brak.</summary>
    public List<ObrRamkaBs> RamkiBs { get; set; }
    /// <summary>
    /// Wycinki obrazu – podział stacji na kilka obrazów pulpitu jak w EbiScreen (decyzja właściciela 2026-12-07): rysunek jeden,
    /// każdy wycinek to zakres w poziomie [j.] i osobna zakładka na pulpicie; tory przecięte granicą są w całości na obu wycinkach,
    /// zwrotnica czy semafor na dwóch wycinkach to ten sam obiekt. Null albo pusta – cały obraz jedną zakładką.
    /// </summary>
    public List<ObrWycinek> Wycinki { get; set; }
    /// <summary>Szkic na życzenie (plan § 7, etap E7) – propozycja z UT na osobnej warstwie, nie jest częścią obrazu do „Przyjmij”; null – brak.</summary>
    public ObrGraf.Fragment Szkic { get; set; }

    /// <summary>Styl zobrazowania, do którego należy obraz (nie w pliku obrazu – styl jest jeden dla całego pliku).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public ObrStyl Styl { get => styl ?? throw new InvalidOperationException($"Obraz „{Nazwa}” bez stylu zobrazowania"); set => styl = value; }
    ObrStyl styl;
    /// <summary>Głęboka kopia obrazu w tym samym stylu.</summary>
    public ObrObraz Kopia()
    {
        var k = System.Text.Json.JsonSerializer.Deserialize<ObrObraz>(System.Text.Json.JsonSerializer.Serialize(this, UtDocument.Json), UtDocument.Json);
        k.styl = styl;
        return k;
    }

    /// <summary>
    /// Ślad zmian grafu w bieżącej operacji (nie w pliku): podział odcinka (Z → nowa część Nowy) i połączenie (Znika włączony w Zostaje).
    /// Edytor po zmianie przenosi po nim rzeczy trzymane po id odcinka poza obrazem (mapa obiektów gry) i czyści listy.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore] public List<(string Z, string Nowy)> Podzialy { get; } = new();
    [System.Text.Json.Serialization.JsonIgnore] public List<(string Zostaje, string Znika)> Polaczenia { get; } = new();
}

/// <summary>Wycinek obrazu (zakładka pulpitu): ramka od <see cref="X0"/> do <see cref="X1"/> [j.] na całej wysokości obrazu.</summary>
public class ObrWycinek
{
    public string Id { get; set; } = ObrId.Nowy();
    public string Nazwa { get; set; } = "";
    public int X0 { get; set; }
    public int X1 { get; set; }
}

/// <summary>Prostokąt zarezerwowany przez pulpit [x, y, szer, wys] w j.</summary>
public class ObrStrefa
{
    public string Rodzaj { get; set; } = Polecenia;
    public int[] Prost { get; set; } = { 0, 0, 0, 0 };

    public const string Polecenia = "polecenia", Zegar = "zegar", Inna = "inna";
    public static readonly (string Key, string Name)[] Rodzaje = { (Polecenia, "panel Polecenia / Historia"), (Zegar, "zegar i serwery"), (Inna, "inna") };
    public static string RodzajName(string r) => Rodzaje.FirstOrDefault(x => x.Key == r).Name ?? r;

    /// <summary>
    /// Strefy za zmienionymi wymiarami obrazu (prośba właściciela 2026-12-16: „pola aby automatycznie się dostosowywało”): strefa od krawędzi
    /// do krawędzi (np. pasy MOR-1 na całą szerokość) rozciąga się razem z obrazem, przyklejona do prawej / dolnej krawędzi – przesuwa się za nią.
    /// <paramref name="szer0"/>, <paramref name="wys0"/> – wymiary przed zmianą.
    /// </summary>
    public static void Dopasuj(ObrObraz o, int szer0, int wys0)
    {
        if (o.Szer == szer0 && o.Wys == wys0) return;
        foreach (var s in o.Strefy.Where(x => x.Prost is { Length: 4 }))
        {
            var p = s.Prost;
            Os(ref p[0], ref p[2], szer0, o.Szer);
            Os(ref p[1], ref p[3], wys0, o.Wys);
        }
        static void Os(ref int a, ref int d, int stary, int nowy)
        {
            if (stary == nowy) return;
            bool pocz = a <= 0, kon = a + d >= stary;
            if (pocz && kon) { a = 0; d = nowy; }
            else if (kon) a = Math.Max(0, nowy - d);
            if (a + d > nowy) d = Math.Max(0, nowy - a);
        }
    }
}

/// <summary>Węzeł grafu rysunku – punkt siatki [j.]; rozjazd = węzeł z trzema odcinkami (§ 3 wariant A).</summary>
public class ObrWezel
{
    public string Id { get; set; } = ObrId.Nowy();
    public int[] P { get; set; } = { 0, 0 };
    /// <summary>
    /// Kawałki torów UT poza obrazem zebrane w tym punkcie (koniec toru przy krawędzi obrazu – np. dalszy ciąg szlaku do drugiej stacji obszaru):
    /// na pulpicie te km są w tym punkcie (jak łamana zerowej długości w obrazie starego edytora). Null – brak.
    /// </summary>
    public List<ZobUtTor> Poza { get; set; }
}

/// <summary>Odcinek toru między dwoma węzłami, z załamaniami <see cref="Pkt"/> po drodze (kierunki 0° / 45° / 90°).</summary>
public class ObrOdcinek
{
    public string Id { get; set; } = ObrId.Nowy();
    public string A { get; set; }
    public string B { get; set; }
    /// <summary>Załamania między węzłami A i B [j.].</summary>
    public List<int[]> Pkt { get; set; } = new();
    public string Styl { get; set; } = Ciagly;

    /// <summary>Ciągły; bez kontroli niezajętości – przerywany (Ie-104 § 8 ust. 1); rozebrany.</summary>
    public const string Ciagly = "ciagly", BezKontroli = "bezKontroli", Rozebrany = "rozebrany";
}

/// <summary>
/// Element rysunku: symbol na odcinku (<see cref="Na"/> = odcinek, <see cref="T"/> 0–1) albo w węźle, albo wolny w punkcie <see cref="P"/>
/// (kolumna PIP, napis). Typy dochodzą w etapach E3 / E6 (§ 10).
/// </summary>
public class ObrElement
{
    public string Id { get; set; } = ObrId.Nowy();
    public string Typ { get; set; } = "";
    /// <summary>Id odcinka albo węzła; null – element wolny w punkcie <see cref="P"/>.</summary>
    public string Na { get; set; }
    /// <summary>Położenie na odcinku – część jego długości od węzła A (przesunięcie węzła przesuwa symbol).</summary>
    public double T { get; set; }
    /// <summary>Kierunek symbolu: +1 – od A do B, −1 – od B do A.</summary>
    public int Kier { get; set; } = 1;
    /// <summary>Punkt elementu wolnego [j.] (peron – lewy górny róg, napis – środek).</summary>
    public int[] P { get; set; }
    /// <summary>Rozmiar [j.]: peron – szerokość, wysokość; przejazd – zasięg linii w górę i w dół od toru.</summary>
    public int[] Rozm { get; set; }
    public string Tekst { get; set; }
    public string Styl { get; set; }
    /// <summary>Liczba pól (rząd odstępów SBL, kolumna PIP).</summary>
    public int? Pola { get; set; }
    /// <summary>Części klocka (koniec szlaku: strzałka, semafor wjazdowy, nazwa sąsiada).</summary>
    public List<string> Czesci { get; set; }
    /// <summary>
    /// Napis: wysokość liter [j.] (null – <see cref="ObrSymbole.NapisWys"/>); nastawnia – ikona i skrót w skali <c>Wys / NapisWys</c>
    /// (prośba właściciela 2026-12-09: tekst dowolnej wysokości, ikona nastawni w dowolnej wielkości).
    /// </summary>
    public double? Wys { get; set; }
    /// <summary>Powtórzenie stanu (<see cref="ObrSymbole.PowtorzenieStanu"/>): id obiektu UT, którego stan pokazuje; null – nie wskazano.</summary>
    public string Powtarza { get; set; }
    /// <summary>Wskaźnik stacji (<see cref="ObrSymbole.WskaznikStacji"/>): id posterunku UT; null – pierwszy posterunek obrazu.</summary>
    public string Post { get; set; }
    /// <summary>Wskaźnik A / V: najwięcej zwrotnic przestawianych naraz, ile posterunek dopuszcza (osiągnięte – „A max”); null – bez granicy.</summary>
    public int? Naraz { get; set; }
    /// <summary>Linia (<see cref="ObrSymbole.Linia"/>): kolejne punkty łamanej względem <see cref="P"/> [j.] (pierwszy – [0, 0]).</summary>
    public List<int[]> Pkt { get; set; }
    public List<ObrOpis> Opisy { get; set; } = new();
}

/// <summary>Opis przypięty do elementu (nazwa, numer…) – <see cref="D"/> = przesunięcie względem elementu [j.], jedzie z nim.</summary>
public class ObrOpis
{
    public string Rola { get; set; } = "";
    public string Tekst { get; set; } = "";
    public int[] D { get; set; } = { 0, 0 };
}

/// <summary>
/// Przypięcie elementu rysunku do UT (§ 4, § 6). <see cref="Ut"/> – id obiektu UT, dla odcinka toru – kawałek toru UT
/// (<see cref="ZobUtTor"/>); <see cref="Kandydaci"/> – przy stanie „do wyjaśnienia”.
/// </summary>
public class ObrPrzypiecie
{
    /// <summary>Element rysunku: odcinek toru, węzeł rozjazdu albo element (symbol, opis).</summary>
    public string El { get; set; }
    public string Ut { get; set; }
    /// <summary>Odcinek toru: tor UT, <see cref="ZobUtTor.S0"/> – km w węźle A odcinka, <see cref="ZobUtTor.S1"/> – km w węźle B (może być malejący).</summary>
    public ZobUtTor Tor { get; set; }
    /// <summary>Odcinek toru: długość toru UT [m] przy wyznaczaniu km (F8); inna niż teraz – UT zmieniony, km nieaktualne. Null – plik sprzed 2026-10-26.</summary>
    public double? DlToru { get; set; }
    public string Stan { get; set; } = DoWyjasnienia;
    public List<string> Kandydaci { get; set; }
    /// <summary>Dlaczego „do wyjaśnienia” (np. „2 kandydaci”, „brak w UT”, „kolejność różna niż w UT”).</summary>
    public string Powod { get; set; }

    public const string Pewne = "pewne", Potwierdzone = "potwierdzone", DoWyjasnienia = "doWyjasnienia", Brak = "brak";
}

public static class ObrId
{
    public static string Nowy() => Guid.NewGuid().ToString("N")[..8];
}
