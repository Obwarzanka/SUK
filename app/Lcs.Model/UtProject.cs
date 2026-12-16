// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace Lcs.Model;

/// <summary>
/// Projekt układu torowego (UT): rzeczywista geometria w PUWG 1992 [m], wysokości [m].
/// Zapis w pliku <c>*.ut.json</c>. Kolejne elementy (podkłady, tory, rozjazdy, urządzenia) dochodzą w etapach
/// opisanych w PLAN_EDYTOR_UT.md.
/// </summary>
public class UtProject
{
    /// <summary>Wersja formatu pliku.</summary>
    public int Version { get; set; } = 1;
    /// <summary>Nazwa obszaru (stacja, węzeł, odcinek linii) – wpisuje projektant.</summary>
    public string Name { get; set; } = "Nowy obszar";
    /// <summary>Układ współrzędnych – zawsze PUWG 1992.</summary>
    public string Crs { get; set; } = "EPSG:2180";
    /// <summary>
    /// Skala podłużna arkusza 1:N (Ig-10 § 3: 1:2000, za zgodą 1:4000); poprzeczna = N / 4 (1:500 / 1:1000). Znaki Ig-10 mają wymiary
    /// w mm tego arkusza: 1 mm = N / 4000 m w poprzek osi. Geometria od niej nie zależy.
    /// </summary>
    public int DrawingScale { get; set; } = 2000;
    /// <summary>Uwagi projektanta.</summary>
    public string Notes { get; set; } = "";
    /// <summary>Podkłady od dołu do góry (ortofotomapy, grafiki).</summary>
    public List<UtBackground> Backgrounds { get; set; } = new();
    /// <summary>Tory (osie torów – wieloboki styczne z łukami).</summary>
    public List<UtTrack> Tracks { get; set; } = new();
    /// <summary>Rozjazdy zwyczajne (na torach, po kilometrażu).</summary>
    public List<UtTurnout> Turnouts { get; set; } = new();
    /// <summary>Skrzyżowania torów i rozjazdy krzyżowe.</summary>
    public List<UtCrossing> Crossings { get; set; } = new();
    /// <summary>Urządzenia przytorowe (semafory, tarcze, kozły, wykolejnice, liczniki osi, złącza, ukresy).</summary>
    public List<UtDevice> Devices { get; set; } = new();
    /// <summary>Odcinki kontroli niezajętości: nazwa w miejscu na torze, zasięg z granic (<see cref="Odcinki"/>).</summary>
    public List<UtSection> Sections { get; set; } = new();
    /// <summary>Perony.</summary>
    public List<UtPlatform> Platforms { get; set; } = new();
    /// <summary>Przejazdy kolejowo-drogowe i przejścia w poziomie szyn.</summary>
    public List<UtLevelCrossing> LevelCrossings { get; set; } = new();
    /// <summary>Obiekty inżynieryjne: mosty, wiadukty, tunele, przepusty, przejścia, ściany i mury oporowe (§ 5m).</summary>
    public List<UtObiekt> Obiekty { get; set; } = new();
    /// <summary>Punkty kilometrażu linii kolejowych na torach.</summary>
    public List<UtKmPoint> KmPoints { get; set; } = new();
    /// <summary>Posterunki ruchu (obszary: tory przypisane w <see cref="UtTrack.Post"/>).</summary>
    public List<UtPost> Posts { get; set; } = new();
    /// <summary>Szlaki z blokadą liniową (końce: semafory wjazdowe albo granica obszaru).</summary>
    public List<UtLine> Lines { get; set; } = new();
    /// <summary>
    /// Oś schematu prosta (projekty sprzed 2026-11-02): azymut [°] kierunku, który w widoku Schemat biegnie w prawo; null – brak.
    /// Edytor ustawia teraz oś po torach (<see cref="AxisTrack"/>); ten azymut działa tylko bez niej. Tylko widok.
    /// </summary>
    public double? AxisAz { get; set; }
    /// <summary>Oś schematu po linii: tor wyjściowy łańcucha (<see cref="OsSchematu"/>); null – najdłuższy łańcuch torów. Tylko widok.</summary>
    public string AxisTrack { get; set; }
    /// <summary>Oś schematu odwrócona (↻ 180°): kilometraż osi rośnie w lewo.</summary>
    public bool AxisRev { get; set; }
    /// <summary>Ostatni widok edytora (nie podlega cofaniu).</summary>
    public UtViewState View { get; set; } = new();

    public static readonly int[] DrawingScales = { 2000, 4000 };
    /// <summary>Metry terenu (w poprzek osi) na 1 mm arkusza – wielkość znaków Ig-10.</summary>
    public double MetresPerSheetMm => DrawingScale / 4000.0;

    /// <summary>Oś schematu [rad]: wpisana albo cięciwa najdłuższego toru (zwrócona na wschód); bez torów – wschód.</summary>
    public double SchematAz()
    {
        if (AxisAz is double a) return a * Math.PI / 180;
        UtTrack best = null; double bl = 0;
        foreach (var t in Tracks)
        {
            if (t.Vertices.Count < 2) continue;
            double l = XY.Dist(t.Vertices[0].P, t.Vertices[^1].P);
            if (l > bl) { bl = l; best = t; }
        }
        if (best == null) return Math.PI / 2;
        // Ig-10 § 3 ust. 3: kilometraż rośnie od lewej do prawej – oś w kierunku toru (od początku do końca)
        return Trasa.Az(best.Vertices[0].P, best.Vertices[^1].P);
    }

    /// <summary>Kierunek zwrócony na wschód (składowa Y ≥ 0), w przedziale [0, π).</summary>
    public static double EastFacing(double az)
    {
        az = Math.IEEERemainder(az, 2 * Math.PI); if (az < 0) az += 2 * Math.PI;
        return az >= Math.PI ? az - Math.PI : az;
    }
}

/// <summary>Widok edytora: środek ekranu w PUWG 1992 i rozdzielczość [m na piksel ekranu].</summary>
public class UtViewState
{
    public double X { get; set; } = 470000;
    public double Y { get; set; } = 500000;
    public double Mpp { get; set; } = 1000;
    /// <summary>Widok Schemat (oś poziomo, rozciągnięcie w poprzek) – false: Teren (północ u góry, 1:1).</summary>
    public bool Schemat { get; set; } = true;
    /// <summary>Rozciągnięcie w poprzek osi w widoku Schemat (1, 2, 4).</summary>
    public double Stretch { get; set; } = 4;
    /// <summary>Podkłady widoczne w widoku Schemat.</summary>
    public bool ShowBg { get; set; }
    /// <summary>Warstwy ukryte (klucze <c>Warstwy</c> w edytorze).</summary>
    public List<string> Hidden { get; set; }
}
