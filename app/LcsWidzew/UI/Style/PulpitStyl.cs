// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Windows;
using System.Windows.Media;

namespace LcsWidzew.UI;

/// <summary>Rodzaj symbolu na torze – do przerwy w torze, ramek i opisu (<see cref="PulpitStyl.PrzerwaZnaku"/>, <see cref="PulpitStyl.OpisZnaku"/>).</summary>
public enum Znak { Semafor, SemaforPociagowy, Wjazdowy, Tarcza, Powtarzacz, Pk, Wykolejnica, KoniecToru }

/// <summary>Stan wskaźnika stacji: nazwa posterunku, takt kreski życia (−1 – stoi, brak danych), napięcie nastawcze, przestawianie zwrotnicy, licznik poleceń specjalnych.</summary>
/// <param name="PrzestawianieMax">przestawia się najwięcej zwrotnic naraz, ile posterunek dopuszcza („A max”)</param>
public readonly record struct StanWskaznika(string Nazwa, int Takt, bool Napiecie, bool Przestawianie, int Licznik, bool PrzestawianieMax = false);

/// <summary>Rodzaje obudowy ekranu pulpitu.</summary>
public enum ObudowaPulpitu { EbiScreen, Mor1 }

/// <summary>
/// Styl zobrazowania – rysowanie (PLAN_EDYTOR_MOR.md § 2a): barwy, czcionki i kształty symboli, wspólne dla pulpitu (<see cref="PanelView"/>)
/// i edytora zobrazowania. Zasady bez rysowania (paleta, kierunki torów) – <c>ObrStyl</c> w Lcs.Model, ta sama nazwa <see cref="Wyglad"/>.
/// Każdy styl w osobnym pliku <c>PulpitStyl.*.cs</c> i bez dziedziczenia po innym stylu; tu nie ma kształtów domyślnych. Wybór – tylko <see cref="Dla"/>.
/// </summary>
public abstract class PulpitStyl
{
    /// <summary>Nazwa stylu z pliku zobrazowania / sekcji „display” układu; null – bez wpisu.</summary>
    public abstract string Wyglad { get; }

    /// <summary>Obudowa ekranu pulpitu dla tego stylu: pasek, okno komunikatów, miejsce poleceń (MainWindow.Obudowa.cs).</summary>
    public abstract ObudowaPulpitu Obudowa { get; }

    static readonly PulpitStyl[] wszystkie = { new PulpitStylEbiScreen(), new PulpitStylMor1() };
    /// <summary>Styl o nazwie z pliku; nieznany – błąd, nigdy inny styl w zastępstwie.</summary>
    public static PulpitStyl Dla(string wyglad) => Array.Find(wszystkie, s => s.Wyglad == wyglad)
        ?? throw new InvalidDataException($"Nieznany styl zobrazowania „{wyglad}” – układ wymaga nowszej wersji programu");

    /// <summary>Widoczny znak błędu: symbol, którego styl nie zna (zamiast kształtu z innego stylu).</summary>
    public static void Nieznany(DrawingContext dc, double x, double y)
    {
        var p = new Pen(Brushes.Red, 2);
        dc.DrawRectangle(null, p, new Rect(x - 8, y - 8, 16, 16)); dc.DrawLine(p, new Point(x - 8, y - 8), new Point(x + 8, y + 8)); dc.DrawLine(p, new Point(x - 8, y + 8), new Point(x + 8, y - 8));
    }

    // ---- barwy ----
    public abstract Brush Bg { get; }
    public abstract Brush Grey { get; }
    public abstract Brush SwLabel { get; }
    public abstract Brush PlatformLine { get; }
    public abstract Brush SigName { get; }
    public abstract Brush TmName { get; }
    public abstract Brush CrossPink { get; }
    public abstract Brush Label { get; }
    public abstract Brush White { get; }
    public abstract Brush Dim2 { get; }
    public abstract Brush BgSz { get; }
    public abstract Brush Red { get; }
    public abstract Brush Green { get; }
    public abstract Brush Yellow { get; }
    public abstract Brush Magenta { get; }
    public abstract Brush DarkRed { get; }
    public abstract Brush Cyan { get; }
    public abstract Brush PaleCyan { get; }
    public abstract Brush Brown { get; }
    public abstract Brush Szary { get; }
    public abstract Brush Azure { get; }
    public abstract Brush Orange { get; }
    public abstract Brush Dim { get; }
    public abstract Brush SetFrame { get; }
    /// <summary>Ramka obiektu, którego menu jest otwarte, i początku przebiegu: barwa, grubość, zaokrąglenie.</summary>
    public virtual Brush RamkaObiektu => SetFrame;
    /// <summary>Ramka zaznaczonej zwrotnicy wg stylu; null – kształt EbiScreen.</summary>
    public virtual Rect? RamkaZwrotnicy(double x, double y, bool minusWDol, bool minusWPrawo) => null;
    public virtual double GruboscRamki => 2;
    public virtual double RogRamki => 3;
    public abstract Brush TargetSym { get; }
    public abstract Brush PolePociagu { get; }

    // ---- czcionki ----
    public abstract Typeface Mono { get; }
    public abstract Typeface MonoB { get; }
    public abstract Typeface BlokadaFont { get; }
    /// <summary>Litery rosną tylko z obrazem (siatka znaków, MOR-1) – bez powiększania opisów do okna i bez skali opisów dyżurnego.</summary>
    public virtual bool LiteryZObrazem => false;
    /// <summary>Po wybraniu początku przebiegu możliwe końce są oznaczone na obrazie (EbiScreen); MOR-1 – bez oznaczeń, jak w SPE.</summary>
    public virtual bool OznaczaCele => true;
    /// <summary>Po wskazaniu końca planowaną drogę pokazują turkusowe linie przerywane po obu stronach toru (MOR-1, wzór SPE); EbiScreen – nie.</summary>
    public virtual bool DrogaPlanowana => false;

    // ---- wymiary i kształty ----
    /// <summary>
    /// Grubość toru w stanie zasadniczym [j.]: jak w EbiScreen – GrM ok. 7 px przy odstępie torów 128 px na ekranie 2560 px, po przeliczeniu
    /// na jednostki obrazu gry (szer. 1920) ok. 5,3 j. (było 4,6 – uwaga właściciela 2026-12-08: „tory za cienkie”). Pulpit przy pomniejszeniu
    /// pogrubia tor, żeby na ekranie nie był cieńszy niż <c>PanelView.MinTorPx</c>.
    /// </summary>
    public abstract double Tor { get; }
    /// <summary>Grubość toru przerywanego (bez kontroli) w stanie zasadniczym i przy grubości toru <paramref name="g"/> [j.]; wzór kresek w grubościach linii.</summary>
    public abstract double TorPrzerywany { get; }
    public abstract double TorBezKontroli(double g);
    public abstract DashStyle KreskiBezKontroli { get; }
    /// <summary>Połowa przerwy między odcinkami na prostej [j.].</summary>
    public abstract double PolStyku { get; }
    /// <summary>Przerwa na torze od strony iglicy w trakcie przestawiania [j.].</summary>
    public abstract double PrzerwaIglicy { get; }
    /// <summary>Stałe przerwy w osi rozjazdu, rysowane na torach; <paramref name="ramiona"/> – pierwszy prosty kawałek każdego ramienia od węzła.</summary>
    public abstract void PrzerwyRozjazdu(DrawingContext dc, Point wezel, IEnumerable<Vector> ramiona, Brush bg, double g);
    /// <summary>Długość toru rozjazdu w barwie stanu zwrotnicy (brak kontroli, rozprucie…) [j.]; 0 – kwadrat w węźle.</summary>
    public abstract double StanNaTorze { get; }
    /// <summary>Styl ma już rysunek blokad, okien numerów, powtórzeń i symbolu kontrolnego; false – w ich miejscu <see cref="Nieznany"/>.</summary>
    public abstract bool OknaPociagow { get; }
    /// <summary>Obiekt polecenia specjalnego: pomarańczowy cały odcinek i tło numeru zwrotnicy (EbiScreen) albo tylko pole pod symbolem (MOR-1, wzór SPE).</summary>
    public virtual bool PolecenieNaTorze => true;
    /// <summary>Turkusowy prostokąt na zwrotnicy wskazanej jako punkt pośredni przebiegu wariantowego (EbiScreen); MOR-1 bez niego.</summary>
    public virtual bool ZnacznikWariantu => true;
    /// <summary>Semafor, od którego przebieg byłby sprzeczny z ułożonym (pierwszy odcinek przed nim w przebiegu lub drodze ochronnej) – ciemnoczerwony (MOR-1, wzór SPE); EbiScreen – bez zmian.</summary>
    public virtual bool SprzecznyCiemnoczerwony => false;
    /// <summary>Połowa przerwy w torze pod symbolem [j.]; 0 – tor ciągły.</summary>
    public abstract double PrzerwaZnaku(Znak z);
    /// <summary>Pole sygnalizatora: podświetlenie celu i polecenia, ramki wyboru.</summary>
    public abstract Rect PoleZnaku(double cx, double cy, double d, Znak z);
    // ---- opisy ----
    public abstract double RozmiarZwrotnicy { get; }
    public abstract double RozmiarToru { get; }
    public abstract double RozmiarOdcinka { get; }
    public abstract Brush NumerZwrotnicy { get; }
    /// <summary>Opis symbolu bez położenia z edytora: przesunięcie środka [j.] (<paramref name="d"/> – zwrot ostrza) i wysokość liter.</summary>
    public abstract Vector OpisZnaku(Znak z, double d);
    public abstract double RozmiarZnaku(Znak z);
    /// <summary>Opis końca przebiegu (PK): tekst i barwa przy symbolu w barwie <paramref name="symbol"/>.</summary>
    public abstract string TekstPk(string nazwa);
    public abstract Brush BarwaOpisuPk(Brush symbol);
    /// <summary>Barwa symbolu PK w stanie zasadniczym.</summary>
    public abstract Brush BarwaPk { get; }
    /// <summary>Środek napisu peronu i wysokość liter; wysokość liter opisu chlebka; barwa napisu dowolnego.</summary>
    public abstract Point OpisPeronu(Rect r, string odmiana);
    public abstract double RozmiarPeronu { get; }
    public abstract double RozmiarChlebka { get; }
    public abstract Brush BarwaNapisu { get; }
    /// <summary>„+” przy numerze zwrotnicy od strony położenia zasadniczego.</summary>
    public abstract bool PlusPrzyNumerze { get; }
    /// <summary>Napis z nazwą stacji: tekst, wysokość liter, barwa; wiersz „Dyżurny ruchu” – wysokość liter, 0 – bez wiersza.</summary>
    public abstract string NazwaObrazu(string nazwa);
    public abstract double RozmiarNazwy { get; }
    public abstract Brush BarwaNazwy { get; }
    public abstract double RozmiarDyzurnego { get; }
    /// <summary>Semafor: pełny trójkąt; z funkcją tarczy manewrowej (sygnały Ms2) – otwarty grot za nim (Ie-104, symbol 52.6).</summary>
    public abstract void Semafor(DrawingContext dc, double cx, double cy, double d, Brush c, bool manewrowy);
    /// <summary>
    /// Semafor wjazdowy: pełny trójkąt i przerwa w torze pod trójkątem końca przebiegu wyjazdowego (rysowanym osobno – <see cref="KoniecWyjazdu"/>);
    /// <paramref name="koniec"/> = false – semafor bez końca przebiegu wyjazdowego (decyzja właściciela 2026-10-22: do wyboru przy semaforze), bez przerwy.
    /// </summary>
    public abstract void Wjazdowy(DrawingContext dc, double cx, double cy, double d, Brush c, Brush bg, bool koniec = true);
    /// <summary>Nad szlakiem SBL numery semaforów odstępowych (EbiScreen); false – nazwy pól są napisami z obrazu (MOR).</summary>
    public abstract bool NumeryOdstepowych { get; }
    /// <summary>Za semaforem wjazdowym stoi osobny znak końca przebiegu wyjazdowego (<see cref="KoniecWyjazdu"/>).</summary>
    public abstract bool ZnakKoncaWyjazdu { get; }
    /// <summary>Funkcja końca przebiegu wyjazdowego (Ie-104 § 8 pkt 3 lit. f) – mały trójkąt za semaforem wjazdowym, skierowany w stronę szlaku.</summary>
    public abstract void KoniecWyjazdu(DrawingContext dc, double cx, double cy, double d, Brush c);
    /// <summary>Tarcza manewrowa: pojedynczy otwarty grot.</summary>
    public abstract void Tarcza(DrawingContext dc, double cx, double cy, double d, Brush c);
    /// <summary>Powtarzacz: semafora (<paramref name="sp"/> – trójkąt obrysowany) albo tarcza ostrzegawcza (grot z kropką).</summary>
    public abstract void Powtarzacz(DrawingContext dc, double cx, double cy, double d, Brush c, bool sp);
    /// <summary>PK – punkt końcowy przebiegu; <paramref name="strona"/> – strona opisu: +1 pod torem, −1 nad torem (znak obok toru stoi między torem a opisem).</summary>
    public abstract void Pk(DrawingContext dc, double cx, double cy, double d, Brush c, double strona);
    /// <summary>Kozioł oporowy: nawias zamykający koniec toru, otwarty w stronę toru (<paramref name="od"/> – na zewnątrz toru);
    /// <paramref name="bezKontroli"/> – tor bez kontroli niezajętości.</summary>
    public abstract void Koziol(DrawingContext dc, double x, double y, int od, Brush c, bool bezKontroli);
    /// <summary>Koniec toru będący końcem przebiegu manewrowego: kreska końca toru i znak (<paramref name="znak"/>; null – sama kreska).</summary>
    public abstract void ZnacznikKonca(DrawingContext dc, double x, double y, int od, Brush tor, Brush znak);
    /// <summary>Wykolejnica: prostokąt w poprzek toru.</summary>
    public abstract void Wykolejnica(DrawingContext dc, double x, double y, Brush c);
    /// <summary>Przerwa izolacyjna w torze (jak przerwa między odcinkami na pulpicie – 1,8 j. z każdej strony styku).</summary>
    public abstract void Przerwa(DrawingContext dc, double x, double y, Brush bg);
    /// <summary>Odmiany przejazdu (pole „kind”; „Y” – obsługiwany): z samoczynną sygnalizacją, bez zależności.</summary>
    public const string PrzejazdSsp = "ssp", PrzejazdBezZal = "bz";
    /// <summary>Oznaczenie końca linii przejazdu: „Y” – rozwidlenie, „T” – poprzeczka.</summary>
    public abstract void KoniecPrzejazdu(DrawingContext dc, double x, double y, int side, string kind = "Y", Brush barwa = null);
    /// <summary>Linia przejazdu w poprzek torów z oznaczeniami końców (od <paramref name="y0"/> do <paramref name="y1"/>).</summary>
    /// <param name="konce">Barwa oznaczeń końców (rogatek), gdy inna niż linii – np. żółta przy utwierdzeniu w przebiegu (Ie-104 § 13 „3a”).</param>
    /// <param name="tory">Rzędne torów przecinanych przez linię (przerwy w linii w stylach, które je mają); null – bez przerw.</param>
    public abstract void Przejazd(DrawingContext dc, double x, double y0, double y1, string kind = "Y", Brush barwa = null, Brush konce = null, IReadOnlyList<double> tory = null);
    /// <summary>Barwa linii przejazdu wg stanu ze źródła: <paramref name="znany"/> – przejazd ma stan w symulatorze, <paramref name="stan"/> null – brak danych.</summary>
    public abstract Brush BarwaPrzejazdu(string rodzaj, string stan, bool znany, bool miga);
    /// <summary>Napisy przy przejeździe (nazwa, kilometr): punkt, wysokość liter, środkiem (false – od lewej).</summary>
    public abstract IReadOnlyList<(string Tekst, Point P, double Rozm, bool Srodek)> NapisyPrzejazdu(double x, double y0, string nazwa, string km, string rodzaj);
    /// <summary>Barwa napisów przejazdu; <paramref name="linia"/> – barwa linii.</summary>
    public abstract Brush BarwaNapisuPrzejazdu(bool znany, Brush linia);
    /// <summary>
    /// Ikona nastawni nad punktem napisu (<paramref name="x"/>, <paramref name="y"/> – środek skrótu posterunku) w skali <paramref name="k"/>
    /// (1 – 22 × 15 j. jak dotąd); skrót w cudzysłowie rysuje wywołujący, środek 3·k j. pod punktem.
    /// </summary>
    public abstract void Nastawnia(DrawingContext dc, double x, double y, double k, Brush c);
    /// <summary>Obrys ikony nastawni ze skrótem (zaznaczenie, trafienie) – <paramref name="szer"/> – szerokość skrótu [j.].</summary>
    public abstract Rect NastawniaObrys(double x, double y, double k, double szer);
    /// <summary>Pod ikoną nastawni jest skrót posterunku w cudzysłowie.</summary>
    public abstract bool SkrotNastawni { get; }
    /// <summary>Odmiany wskaźnika stacji (bez wpisu – nazwa stacji z kreską życia).</summary>
    public const string WskNapiecie = "napiecie", WskStZal = "stzal", WskLicznik = "licznik", WskWzorzec = "rgb";
    /// <summary>Wskaźnik stacji ze środkiem w (<paramref name="x"/>, <paramref name="y"/>); napisy rysuje <paramref name="tekst"/> (tekst, punkt, wysokość, barwa, środkiem).</summary>
    public abstract void WskaznikStacji(DrawingContext dc, string rodzaj, double x, double y, StanWskaznika s, Action<string, Point, double, Brush, bool> tekst);
    /// <summary>Obrys wskaźnika stacji (zaznaczenie, trafienie).</summary>
    public abstract Rect PoleWskaznika(string rodzaj, double x, double y, string nazwa);
    /// <summary>
    /// Chlebek (edytor zobrazowania, wzór „300k”): półkole z podstawą tuż nad punktem toru (<paramref name="dir"/> −1 – pod torem);
    /// opis (turkusowy, <see cref="TmName"/>) rysuje wywołujący.
    /// </summary>
    public abstract void Chlebek(DrawingContext dc, double x, double y, int dir, Brush c);
    /// <summary>Pióro linii bez znaczenia ruchowego (ramka okręgu): przerywana albo ciągła, jasnoszara.</summary>
    public abstract Pen PioroLinii(bool przerywana, Brush c = null);
    /// <summary>Odmiany peronu w pliku: krawędź u góry (bez wpisu), u dołu, z obu stron.</summary>
    public const string PeronDol = "dol", PeronObie = "obie";
    /// <summary>Peron (napis rysuje wywołujący); <paramref name="odmiana"/> – null, <see cref="PeronDol"/>, <see cref="PeronObie"/>; styl bez odmian ją pomija.</summary>
    public abstract void Peron(DrawingContext dc, Rect r, string odmiana);
    /// <summary>Grot strzałki blokady liniowej (Ie-104 § 8 pkt 17): ostrze w <paramref name="tip"/>, oś <paramref name="u"/>, zwrot <paramref name="toward"/> (±1).</summary>
    public abstract void GrotBlokady(DrawingContext dc, Point tip, Vector u, double toward, Brush c);
    /// <summary>
    /// Strzałka blokady w stanie neutralnym (szara dwustronna) ze środkiem w <paramref name="srodek"/> – jak na pulpicie: wycięcie toru od 18 j.
    /// przed do 18 j. za środkiem, trzon ±7 j., groty ±16 j. (PanelView: d0..d1 = 14..46 od granicy, środek 30 j.).
    /// </summary>
    public abstract void StrzalkaNeutralna(DrawingContext dc, Point srodek, Vector u, Brush c, Brush bg);
    /// <summary>Strzałka blokady nad torem – rysuje ją <see cref="StrzalkaBlokady"/>; false – w osi toru za semaforem wjazdowym, z oznaczeniem szlaku i lampkami (PanelView).</summary>
    public abstract bool StrzalkaNadTorem { get; }
    /// <summary>
    /// Strzałka blokady: <paramref name="srodek"/> – punkt toru 30 j. od granicy szlaku, <paramref name="u"/> – oś toru na zewnątrz stacji,
    /// <paramref name="zwrot"/> +1 – wzdłuż <paramref name="u"/>, −1 – przeciwnie, 0 – brak kierunku (dwustronna); barwy grota i trzonu.
    /// </summary>
    public abstract void StrzalkaBlokady(DrawingContext dc, Point srodek, Vector u, int zwrot, Brush grot, Brush trzon);
    /// <summary>Obszar strzałki blokady z punktem toru <paramref name="srodek"/> (trafienie, ramka polecenia, usterka).</summary>
    public abstract Rect PoleStrzalki(Point srodek);
    /// <summary>Tło pod numerem toru w przerwie linii.</summary>
    public abstract Rect PoleNumeruToru(double x, double y, string tekst);
    /// <summary>Odległość cięcia nieczynnego ramienia od osi toru [j.] przy grubości <paramref name="g"/>: pół grubości toru i przerwa ok. 1,7 grubości (GrM: 3 + 10 px przy torze 6 px).</summary>
    public abstract double CiecieOdst(double g);
    /// <summary>Wysokość stopki 45° na końcu uciętego ramienia [j.] przy grubości <paramref name="g"/> (GrM: ok. 5 px przy torze 6 px).</summary>
    public abstract double Stopka(double g);
    /// <summary>
    /// Przedłużenie końca toru [j.] w węźle bez przerwy, gdy tor skręca. Oba tory przedłużone tak (płaski koniec) schodzą się w ostry
    /// narożnik – fazka 45° jak w EbiScreen, nie zaokrąglenie. Kierunki – od węzła w głąb każdego toru.
    /// </summary>
    public abstract double Naroznik(Vector odWezla, Vector sasiadOdWezla, double grubosc);
    /// <summary>
    /// Nieczynne ramię rozjazdu wychodzące ukosem – jak w EbiScreen: ucięte poziomo w odległości <see cref="CiecieOdst"/> od osi toru,
    /// z krótką stopką 45° skierowaną do rozjazdu. <paramref name="odWezla"/> – łamana ramienia od węzła rozjazdu [j.].
    /// Wynik: pas do wycięcia z rysunku ramienia, a gdy cięcie wypada na pionie (krótki ukos) – stopka do dorysowania (ta sama barwa
    /// i grubość) z własnym pasem. null – ramię wychodzi poziomo albo jest za krótkie (wtedy zwykła przerwa wzdłuż toru).
    /// </summary>
    public abstract (Rect Pas, List<Point> Stopka, Rect PasStopki)? Ciecie(IList<Point> odWezla, double odst, double g);
    /// <summary>
    /// Odległość cięcia dla ramienia o zasięgu w pionie <paramref name="zasieg"/> [j.] uciętego na <paramref name="ciec"/> końcach: przy torach
    /// blisko siebie (np. 2 kroki siatki) przerwa maleje, żeby z ramienia został widoczny kawałek ukosu – inaczej łącznik znika.
    /// </summary>
    public abstract double OdstCiecia(double zasieg, int ciec, double g);
}
