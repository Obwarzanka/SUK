// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Windows.Threading;
using LcsWidzew.Model;
using LcsWidzew.Net;
using LcsWidzew.Sim;

namespace LcsWidzew.SimRail;

/// <summary>
/// Pulpit zdalny SimRail (etap 3 integracji): stanowisko SUK bez własnego komputera zależności. Zależności liczy serwer gry,
/// SUK jest tylko pulpitem – jak stanowisko sieciowe (<see cref="RemoteSession"/>), ale źródłem meldunków jest gra:
/// <list type="bullet">
/// <item>meldunki (<see cref="Indication"/>) budowane ze stanów moda SimRailMost (UDP 47130) przez mapę nazw
///       <c>&lt;układ&gt;.simrail.json</c> (nazwa SimRail → odcinek / zwrotnica / sygnalizator SUK);</item>
/// <item>polecenia z pulpitu (Exec) tłumaczone na polecenia gry i wysyłane do moda (UDP 47131) – na razie pojedyncze:
///       Plus, Minus, Stop, oStop, Stój; przebiegi dopiero po podsłuchu prawdziwego polecenia pulpitu gry.</item>
/// </list>
/// </summary>
public sealed class SimRailSession : ILcsSession, IDisposable
{
    /// <summary>Pulpit zdalny działa (okno „SimRail” nie zatrzymuje wtedy wspólnego odbioru).</summary>
    public static bool Aktywna { get; private set; }

    readonly Dispatcher ui;
    readonly SimRailOdbiornik odb = SimRailOdbiornik.Wspolny;
    readonly Station uklad;
    readonly Dictionary<string, List<string>> doSimRail = new(StringComparer.Ordinal);   // id SUK → nazwy SimRail
    /// <summary>
    /// Nazwa SimRail → id SUK. Nazwy gry bez względu na wielkość liter (jak w SRK), a jeden obiekt gry może mieć kilka obiektów SUK:
    /// semafor wjazdowy stacji i jego powtarzacz WJ na pulpicie sąsiedniej stacji tego samego LCS (gra pisze go małymi literami:
    /// „924_G_S” → GA:S, „924_g_s” → KO:WJ). Wcześniej drugi wpis nadpisywał pierwszy i semafor zostawał bez danych (biały).
    /// </summary>
    readonly Dictionary<string, List<(string Nazwa, string Id)>> doSuk = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Wszystkie obiekty SUK obiektu gry.</summary>
    IEnumerable<string> SukWszystkie(string n) => n != null && doSuk.TryGetValue(n, out var l) ? l.Select(x => x.Id) : Enumerable.Empty<string>();
    /// <summary>Jeden obiekt SUK obiektu gry – najpierw wpis mapy o tej samej pisowni; null – brak w mapie.</summary>
    string SukJeden(string n) => n != null && doSuk.TryGetValue(n, out var l) ? (l.FirstOrDefault(x => x.Nazwa == n).Id ?? l[0].Id) : null;
    readonly Dictionary<string, bool> poprzZaj = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Zwrotnice gry, które choć raz podały położenie (Wprost/Bok). Tylko dla nich „NoDir” znaczy przekładanie –
    /// pulpit Domino podaje zawsze NoDir i jego zwrotnice nie migałyby bez końca.</summary>
    readonly HashSet<string> zwrZPolozeniem = new(StringComparer.OrdinalIgnoreCase);
    long seq; long nrZdarzenia;
    SimRailMapa posterunkiUkladu = new();
    bool obcyPosterunek;
    User user;

    public Simulator Sim => null;
    public bool IsHost => false;
    public string DeskId => "simrail";
    public string DeskName => "Pulpit zdalny SimRail";
    public Station L { get; }
    public Dictionary<string, List<RouteDef>> RouteTable { get; }
    public Indication Last { get; private set; }
    public List<EventRecord> Events { get; } = new();
    public List<EventRecord> Alarms { get; } = new();

    public event Action<EventRecord> EventAdded, AlarmAdded;
    public event Action AlarmsChanged, Beep, SpecialExecuted, PendingExpired;
    public event Action<string> Disconnected;
    public event Action Reset;

    public SimRailSession(Station uklad, Dispatcher ui, int port = SimRailOdbiornik.DomyslnyPort)
    {
        this.uklad = uklad; this.ui = ui; L = uklad.View;
        // tablica przebiegów układu – do wyboru początku i końca na pulpicie (wysyłanie przebiegów do gry jeszcze nieobsługiwane)
        // mod i serwer SRK – ta sama zasada (2026-12-08): tablica SUK, uzupełniona i przycięta katalogiem przebiegów gry (ScalKatalog)
        try { simTablicy = new Simulator(uklad); RouteTable = simTablicy.RouteTable; } catch { RouteTable = new(); }
        var mapa = SimRailMapa.Wczytaj(SimRailMapa.PlikDla(uklad.SourcePath));
        foreach (var (sr, suk) in mapa.Pary)
        {
            if (!doSuk.TryGetValue(sr, out var ids)) doSuk[sr] = ids = new();
            if (!ids.Any(x => x.Id == suk)) ids.Add((sr, suk));
            if (!doSimRail.TryGetValue(suk, out var l)) doSimRail[suk] = l = new();
            l.Add(sr);
        }
        if (mapa.Mapa.Count == 0) throw new InvalidOperationException($"Brak mapy nazw SimRail → SUK ({SimRailMapa.PlikDla(uklad.SourcePath)}). Wypełnij ją w oknie „SimRail”.");
        // układ przypisany do innego posterunku niż ten w grze – nie pokazuj obcych stanów (te same nazwy obiektów mogą się powtarzać)
        var stGry0 = odb.PosterunkiGry();
        if (mapa.Posterunki.Count > 0 && stGry0.Count > 0 && !mapa.ObejmujeKtorys(stGry0))
            throw new InvalidOperationException($"W grze jest posterunek „{string.Join(", ", stGry0)}”, a ten układ obsługuje: {string.Join(", ", mapa.Posterunki)}. Uruchom układ tego posterunku.");
        posterunkiUkladu = mapa;
        // katalog przebiegów gry zapamiętany przy poprzednim połączeniu (<układ>.przebiegi_gry.json): przebiegi, których SUK sam nie wyliczy
        // (np. R1 → S3, U1 → P1 – koniec na semaforze przeciwnego kierunku), są od razu, także gdy gra jest w menu; świeży katalog z gry zastępuje go
        // pulpit Domino: mod nie ma katalogu przebiegów (pulpit Domino nie pobiera tablicy przebiegów posterunku) – tablica z zapisanych
        // danych stacji SRK posterunków układu, a bez nich – zapamiętany katalog; poza tablicą przebieg z samego początku i końca
        if (odb.Srk == null && mapa.Domino && KatalogDominoZSrk()) { }
        else if (odb.Srk == null && KatalogZapamietany() is string kz && File.Exists(kz))
            try { ScalKatalog(File.ReadAllText(kz), kz, zPamieci: true); } catch (Exception ex) { Zdarz("Zdarzenie", "", "Zapamiętany katalog przebiegów gry – błąd: " + ex.Message); }
        if (!odb.Dziala)
            try { odb.Start(port); }
            catch (System.Net.Sockets.SocketException ex) when (ex.SocketErrorCode == System.Net.Sockets.SocketError.AddressAlreadyInUse) { throw new PortModaZajety(port, ex); }
        Aktywna = true;
        Zdarz("Zdarzenie", "", odb.Srk != null ? $"Pulpit zdalny SimRail: stany i polecenia bezpośrednio z serwera SRK gry ({odb.Srk.Adres}, zależności liczy gra)"
                                               : "Pulpit zdalny SimRail: stany i polecenia przez mod SimRailMost (zależności liczy gra)"
                                                 + (posterunkiUkladu.Domino ? " – nakładka na pulpit Domino" : ""));
    }

    /// <summary>Port stanów moda zajęty – działa już inny SUK (albo Powtarzacz…). Przez serwer SRK może działać kilka SUK naraz.</summary>
    public sealed class PortModaZajety(int port, Exception ex) : Exception(
        $"Port moda SimRailMost (UDP {port}) zajmuje już inny program, np. drugi SUK. Mod obsługuje tylko jeden pulpit; kilka SUK naraz działa przez serwer SRK gry (SimRailLAN).", ex);

    public void Dispose() { Aktywna = false; }

    // ------------------------------------------------------------------ meldunki z gry

    public Indication Receive()
    {
        var wiek = odb.OstatniPakiet == default ? double.MaxValue : (DateTime.Now - odb.OstatniPakiet).TotalSeconds;
        // serwer SRK milczy, gdy nic się nie zmienia – przy żywym połączeniu (TCP + przyjęte powitanie) cisza nie jest brakiem danych;
        // dawniej pulpit co chwilę bielał, gdy odpytywanie stanów stało (2026-12-08)
        bool srkZyje = odb.Srk != null && odb.Srk.Polaczony && odb.OstatniPakiet != default;
        if (wiek > 10 && !srkZyje) return Last = KzLink.NoData(L, Last);
        // gracz przeszedł w grze na inny posterunek – brak danych zamiast stanów obcej stacji
        var stGryL = odb.PosterunkiGry();
        var stGry = string.Join(", ", stGryL);
        bool obcy = posterunkiUkladu.Posterunki.Count > 0 && stGryL.Count > 0 && !posterunkiUkladu.ObejmujeKtorys(stGryL);
        if (obcy != obcyPosterunek)
        {
            obcyPosterunek = obcy;
            Zdarz(obcy ? "Alarm" : "Zdarzenie", "", obcy ? $"W grze posterunek „{stGry}” – nie należy do tego układu ({string.Join(", ", posterunkiUkladu.Posterunki)}); stany wstrzymane"
                                                      : $"W grze znów posterunek tego układu („{stGry}”)");
        }
        if (obcy) return Last = KzLink.NoData(L, Last);
        PobierzKatalog();
        var I = new Indication { Seq = ++seq, User = user, Clock = Zegar(odb.CzasGry) };
        bool srk = odb.Srk != null;
        // symbol kontroli łączności (Ie-104 § 4 ust. 16): element odświeżania zmienia się tylko przy nowych danych z nastawnicy
        if (odb.OstatniPakiet != ostatniPakiet && (DateTime.Now - zmianaZycia).TotalSeconds >= 1) { ostatniPakiet = odb.OstatniPakiet; zycie++; zmianaZycia = DateTime.Now; }
        I.Zycie = zycie;
        // zasilanie: gra nie podaje napięcia nastawczego ani zasilań – sieć i UPS załączone, napięcie nastawcze trzyma SUK (NN / oNN)
        I.Power = new PowerInd { Mains = true, Ups = true, NN = napiecieNastawcze };
        I.T =TimeSpan.TryParse(I.Clock, out var ts) ? ts.TotalSeconds : 0;
        foreach (var k in L.Sections.Keys) I.Secs[k] = new SecInd();
        foreach (var k in L.Switches.Keys) I.Sws[k] = new SwInd { Pos = Last?.Sws.GetValueOrDefault(k)?.Pos ?? "+" };
        foreach (var k in L.Signals.Keys) I.Sigs[k] = new SigInd { Aspect = Aspect.Stop };
        // powtórzenia stanu obiektów gry spoza układu („gra:ID”, np. semafor wjazdowy stacji sąsiedniej) – bez danych, póki gra ich nie poda
        foreach (var r in L.Repeaters.Where(r => r.Kind == "signal" && !L.Signals.ContainsKey(r.Obj))) I.Sigs[r.Obj] = new SigInd { Aspect = Aspect.Stop, NoData = true };
        foreach (var k in L.Derailers.Keys) I.Ders[k] = new DerInd { On = true };
        foreach (var k in L.Blocks.Keys) I.Blocks[k] = new BlockInd();
        foreach (var p in L.Posts.Keys) I.Control[p] = DeskId;
        I.Desks.Add(new DeskInd { Id = DeskId, Name = DeskName, User = user?.Name });

        // mod ≥ 0.10.2 podaje posterunek obiektu – obiekty posterunków spoza układu pomijane (starszy mod: pusty, bez filtra)
        var wPrzebiegu = new Dictionary<string, (string Typ, bool Czasowe)>(StringComparer.Ordinal);
        // serwer SRK: obiekt przypięty w mapie bierze się bez względu na stację gry – A, G, H Andrzejowa (2422_LA_…) mają w SRK stację
        // „Łódź Andrzejów”, powtarzacze Żabieńca na obrazie ŁK – „Łódź Żabieniec”; spoza posterunków układu zostawały białe
        // mod tak samo (Łazy Łc MOR 16.12.2026: 611, 613…, 656, 657 bez stanu, ich pary ze stanem – „nie pojawiał się stan przełożonych rozjazdów”)
        var obiekty = odb.Obiekty().Where(o => o.Stacja.Length == 0 || posterunkiUkladu.Posterunki.Count == 0 || posterunkiUkladu.Obejmuje(o.Stacja)
                                               || doSuk.ContainsKey(o.Nazwa)).ToList();
        var zeStanem = new HashSet<string>(StringComparer.Ordinal);
        foreach (var o in obiekty)
        foreach (var id in SukWszystkie(o.Nazwa))
        {
            zeStanem.Add(id);
            // serwer SRK: flagi BasicState / BlockingState / BreakableCode wprost (Ie-104 § 8 pkt 1, 8, 9)
            bool sb = srk && o.Bs >= 0;
            bool nieznany = sb && (o.Bs & 1) != 0;                                              // Unknown – brak aktualnych danych
            bool usterka = sb && (o.Bs & (8 | 16)) != 0 || srk && o.Dev > 0 && (o.Dev & UsterkiSrk.OdcinekUszkodzony) != 0;   // Broken, NoControl; BreakableCode
            bool zerowanie = sb && (o.Bs & 128) != 0;                                            // CounterResetRequest
            bool pierwszy = sb && (o.Bs & 32) != 0;                                              // WaitingForFirstTrain
            bool lokalny = sb && (o.Bs & 4) != 0;                                                // Local
            bool bezKontroliZaj = srk && (o.Bln >= 0 && (o.Bln & 32) != 0 || o.Dev > 0 && (o.Dev & 2) != 0);   // WithoutOccupancyControl
            // stany liczbowo (mod ≥ 0.9) – nazwy wyliczeń gry mają polskie aliasy; starszy mod – po tekście
            // przebieg na pulpicie dopiero, gdy gra go potwierdzi (Confirmed / ConfirmedInRoute) – samo wybranie
            // albo budowanie przebiegu (ChoosedRoute, BuildingRoute) nie jest jeszcze przebiegiem ustawionym w grze
            bool potw = o.Pn >= 0 ? (o.Pn & (RsConfirmed | RsConfirmedInRoute)) != 0 : o.Przebieg.Contains("Confirmed");
            bool pociagowy = potw && (o.Pn >= 0 ? (o.Pn & RsTrainRoute) != 0 : o.Przebieg.Contains("TrainRoute"));
            bool manewrowy = potw && (o.Pn >= 0 ? (o.Pn & RsShuntingRoute) != 0 : o.Przebieg.Contains("ShuntingRoute"));
            bool sygnal = o.Pn >= 0 ? (o.Pn & RsSignal) != 0 : o.Przebieg.Contains("Signal");
            bool zastepczy = o.Pn >= 0 ? (o.Pn & RsSubsidiary) != 0 : o.Przebieg.Contains("SubsidiarySignal");
            bool czasowe = o.Pn >= 0 ? (o.Pn & RsTimeRelease) != 0 : o.Przebieg.Contains("TimeRelease");
            bool zastopowany = o.Bln >= 0 ? (o.Bln & (BsStopped | BsGlobalStopped)) != 0 : o.Blokada.Contains("Stopped") || o.Blokada.Contains("Zastopowanie");
            bool zamkniety = o.Bln >= 0 && (o.Bln & BsIndividualClose) != 0 || o.Blokada.Contains("IndividualClose");
            // droga ochronna za semaforem końcowym i ochrona boczna przebiegu – w grze bity BlockingState (Overlap, FlankProtection)
            bool ochronna = o.Bln >= 0 ? (o.Bln & BsOverlap) != 0 : o.Blokada.Contains("Overlap") || o.Blokada.Contains("DrogaOchronna");
            bool boczna = o.Bln >= 0 ? (o.Bln & BsFlankProtection) != 0 : o.Blokada.Contains("FlankProtection") || o.Blokada.Contains("OchronaBoczna");
            // przebieg w trakcie nastawiania w SRK (wybrany / budowany / potwierdzany, jeszcze nieutwierdzony) – zaznaczanie
            // (markowanie) elementów przez system zależnościowy: linie nad i pod odcinkiem, zielone / żółte (Ie-104 § 8 pkt 1 ust. 2 lit. m)
            // mod podaje te same bity RouteState (pole „pn”) – zaznaczanie w obu trybach (2026-12-08)
            string znacz = !potw && o.Pn >= 0 && (o.Pn & (RsChoosed | RsConfirming | RsBuilding)) != 0 ? ((o.Pn & RsShuntingRoute) != 0 ? "M" : "P") : null;
            if (I.Secs.TryGetValue(id, out var s))
            {
                if (nieznany) s.NoData = true;
                s.Fault = Wyzsza(s.Fault, usterka ? "usterka" : zerowanie ? "reset" : pierwszy ? "await" : null);
                s.Mark ??= znacz;
                s.BezKontroli |= bezKontroliZaj;
                if (srk) s.Usterka ??= UsterkiSrk.Opis(o.Dev);
                s.TrainOcc |= o.Zajety;
                if (pociagowy) { s.LockType = "train"; s.Lock = "simrail"; }
                else if (manewrowy && s.LockType == null) { s.LockType = "shunt"; s.Lock = "simrail"; }
                if (ochronna && s.LockType == null) { s.LockType = "overlap"; s.Lock = "simrail"; }
                if (czasowe) s.TimeRel = 0;
                s.Closed |= zamkniety;
                // numery pociągów z gry; gdzie je pokazać (tory stacyjne, odstępy) – decyduje pulpit (Station.Pip)
                if (o.Pociagi.Length > 0) I.Windows[id] = o.Pociagi.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
            }
            if (o.Rodzaj == "zwrotnica" && I.Sws.TryGetValue(id, out var w) && L.Switches.TryGetValue(id, out var sw))
            {
                // położenie: „Wprost/Straight” = tor prosty; „+” to położenie zasadnicze (prosto, chyba że zasadniczo na „−”)
                zwrSurowe[id] = $"{o.Nazwa}={o.Zwrotnica}";
                bool prosto = o.Zwrotnica is "Wprost" or "Straight";
                bool bok = o.Zwrotnica is "Bok" or "Side";
                if (prosto || bok) { w.Pos = prosto ^ sw.BasicMinus ? "+" : "-"; zwrZPolozeniem.Add(o.Nazwa); }
                // „NoDir” u zwrotnicy, która miała już położenie = iglice w drodze (gra nie podaje celu – przeciwne do dotychczasowego);
                // pulpit rysuje przekładanie (iglica odcięta od obu odgałęzień), początek z poprzedniego meldunku
                // serwer SRK bezpośrednio (SrkKlient): położenie jako polecenie gry – „+” SUK = Plus gry (jak w WyslijPrzebieg)
                else if (o.Zwrotnica is "Plus" or "Minus") { w.Pos = o.Zwrotnica == "Plus" ? "+" : "-"; zwrZPolozeniem.Add(o.Nazwa); }
                // pulpit Domino: mod podaje położenie z serwera (Plus / Minus), a „NoDir” tylko wtedy, gdy serwer go nie ma – w trakcie
                // przekładania (diag_droga Będzina 15.12.2026: 36ab, 37 Plus → NoDir → Minus), więc NoDir znaczy przekładanie jak w EBI
                else if (o.Zwrotnica is "NoDir" && zwrZPolozeniem.Contains(o.Nazwa))
                    w.Moving = Last?.Sws.GetValueOrDefault(id)?.Moving ?? new MoveInd { Target = w.Pos == "+" ? "-" : "+", Started = I.T };
                w.Rozpr = o.Zwrotnica is "Rozprucie" or "Broken";
                if (srk) ZwrotnicaZSrk(I, id, w, o, nieznany, lokalny);
                w.Stopped = zastopowany;
                if (pociagowy || manewrowy || ochronna) w.Lock = "simrail";
                w.Flank = boczna;
                if (!srk) w.NoCtrl = o.Basic.Contains("NoControl") || o.Basic.Contains("BrakKontroli");
                // zajętość i przebieg zwrotnicy z gry barwią jej odcinek na pulpicie
                if (sw.Sec != null && I.Secs.TryGetValue(sw.Sec, out var ss))
                {
                    ss.TrainOcc |= o.Zajety;
                    ss.Closed |= zamkniety;
                    ss.Mark ??= znacz;
                    if (srk)
                    {
                        zeStanem.Add(sw.Sec);
                        ss.Usterka ??= UsterkiSrk.Opis(o.Dev & (UsterkiSrk.OdcinekUszkodzony | UsterkiSrk.BrakKontroliZaj));
                        ss.BezKontroli |= bezKontroliZaj;
                        ss.Fault = Wyzsza(ss.Fault, usterka ? "usterka" : zerowanie ? "reset" : pierwszy ? "await" : null);
                    }
                    if (pociagowy) { ss.LockType = "train"; ss.Lock = "simrail"; }
                    else if (manewrowy && ss.LockType == null) { ss.LockType = "shunt"; ss.Lock = "simrail"; }
                    if (ochronna && ss.LockType == null) { ss.LockType = "overlap"; ss.Lock = "simrail"; }
                }
            }
            if (I.Ders.TryGetValue(id, out var d))
            {
                d.Flank = boczna; if (pociagowy || manewrowy || ochronna) d.Lock = "simrail";
                if (srk) WykolejnicaZSrk(d, o, nieznany, lokalny, zastopowany);
            }
            // pulpit Domino w grze (np. Łazy Łc): semafory przychodzą z rodzajem „inny” – liczy się przypięcie do sygnalizatora
            if (o.Rodzaj is "sygnalizator" or "inny" or "" && I.Sigs.TryGetValue(id, out var g))
            {
                g.NoData = false;      // powtórzenie „gra:ID” – gra podała stan
                if (pociagowy || manewrowy) wPrzebiegu[id] = (pociagowy ? "P" : "M", czasowe);
                if (zastepczy) g.Aspect = Aspect.Sz;
                else if (sygnal) g.Aspect = manewrowy && !pociagowy ? Aspect.Shunt : Aspect.Train;
                g.Closed = zastopowany;
                g.Flank = boczna;
                if (srk)
                {
                    g.NoData |= nieznany;
                    g.Local = lokalny;
                    // uszkodzona żarówka światła zabraniającego (BreakableCode BrokenProhibitingLight) – czerwony migający (Ie-104 § 8 pkt 3 lit. g)
                    if (o.Dev > 0 && (o.Dev & 16) != 0) { g.LampFault = true; g.FailAlarm = true; }
                    // Ie-104 § 9: system sygnalizatora uszkodzony – ramka czerwona, ograniczone działanie (żarówka światła zezwalającego) – żółta
                    g.Usterka = UsterkiSrk.Opis(o.Dev); g.Uszkodzony = o.Dev > 0 && (o.Dev & UsterkiSrk.SygnalizatorUszkodzony) != 0;
                }
                g.Setting = znacz != null;
                // mod ≥ 0.12.3: barwa symbolu w grze – powtarzacz sąsiedniej stacji (WJ / WY) gra barwi na zielono bez bitu Signal;
                // tak samo semafor, który w grze jest sygnałem sąsiedniego posterunku (np. wjazdowy posterunku sterowanego z innej
                // nastawni) – sygnał zezwalający tylko w barwie, bez bitu Signal
                if (!sygnal && !zastepczy && Zielona(o.BarwaSygnalu)) g.Aspect = Aspect.Train;
                if (L.Signals.TryGetValue(id, out var sd) && sd.Type is "to" or "sp" || id.StartsWith(RepeaterDef.Gra, StringComparison.Ordinal))
                {
                    // pulpit rysuje powtarzacz w barwie z gry (szary / czerwony – przebieg do powtarzacza bez sygnału / zielony)
                    if (o.BarwaSygnalu is { Length: 6 }) g.BarwaGry = o.BarwaSygnalu;
                }
            }
        }
        BlokadyZGry(I, obiekty);
        PrzejazdyZGry(I, obiekty);
        if (srk) { BrakDanychSrk(I, zeStanem); UsterkiZSrk(I, obiekty); }
        foreach (var k in odb.PobierzKomunikaty())
        {
            // komunikat o urządzeniu: oznaczenie obiektu z pulpitu (np. „it15”), a bez obiektu na pulpicie – nazwa z gry
            var idK = SukJeden(k.Obiekt);
            var ob = idK != null ? Station.Lbl(idK) : k.Obiekt.Length > 0 ? k.Obiekt : k.Posterunek;
            var post = k.Posterunek.Length > 0 && k.Obiekt.Length > 0 ? $" ({k.Posterunek})" : "";
            Zdarz(k.Alarm ? "Alarm" : "Zdarzenie", ob, $"SRK: {k.Nazwa}{(idK == null && k.Obiekt.Length > 0 ? $" – {k.Obiekt}" : "")}{post}{(k.Tresc.Length > 0 ? " – " + k.Tresc : "")}");
        }
        foreach (var h in odb.PobierzHistorie())
        {
            bool odrz = (h.S1 + " " + h.S2).Contains("odrzuc", StringComparison.OrdinalIgnoreCase) || (h.S1 + " " + h.S2).Contains("reject", StringComparison.OrdinalIgnoreCase);
            Zdarz(odrz ? "Odrzucone" : "Zdarzenie", h.Polecenie, $"gra – historia poleceń: {h.Polecenie} | {h.S1} | {h.S2}");
        }
        // ten sam obiekt gry narysowany na dwóch obrazach („X~2” bez własnego ID gry) – stan jak X
        foreach (var k in I.Sws.Keys.Where(k => k.Contains('~') && !doSimRail.ContainsKey(k)).ToList()) if (I.Sws.TryGetValue(Baza(k), out var w0)) I.Sws[k] = w0;
        foreach (var k in I.Sigs.Keys.Where(k => k.Contains('~') && !doSimRail.ContainsKey(k)).ToList()) if (I.Sigs.TryGetValue(Baza(k), out var g0)) I.Sigs[k] = g0;
        foreach (var k in I.Ders.Keys.Where(k => k.Contains('~') && !doSimRail.ContainsKey(k)).ToList()) if (I.Ders.TryGetValue(Baza(k), out var d0)) I.Ders[k] = d0;
        if (posterunkiUkladu.Domino) DominoPrzebiegiZSuk(I, wPrzebiegu);
        DrogaZGry(I, wPrzebiegu);
        PrzebiegiOdSemaforow(I, wPrzebiegu);
        if (pending != null) { pending.NotBefore = I.T + DoWykonania; pending.Until = I.T + DoKonca; }
        if (pending != null && DoKonca <= 0) { Zdarz("Polecenie", Station.Lbl(pending.Arg), $"Upłynął czas na wykonanie polecenia specjalnego {pending.Line}"); pending = null; }
        I.Pending = pending;
        I.LicznikSpecjalnych = licznikSpecjalnych;
        DominoCzekaj(I);
        if (posterunkiUkladu.Domino) DominoZaznaczanie(I, wPrzebiegu);
        foreach (var o in obiekty)
        {
            if (poprzZaj.TryGetValue(o.Nazwa, out var b) && b != o.Zajety && SukWszystkie(o.Nazwa).FirstOrDefault(L.Sections.ContainsKey) is string id)
                Zdarz("Zdarzenie", Station.Lbl(id), (o.Zajety ? "zajęcie odcinka" : "zwolnienie odcinka") + (o.Pociagi.Length > 0 ? $" – pociąg {o.Pociagi}" : ""));
            poprzZaj[o.Nazwa] = o.Zajety;
        }
        return Last = I;
    }

    /// <summary>
    /// Gra podaje przebieg tylko per odcinek. W odcinku zwrotnicowym (grupa rozjazdów) pulpit barwiłby wtedy wszystkie tory,
    /// także odgałęzienia, którymi przebieg nie biegnie (np. 23 → C106 przy przebiegu przez 20). Droga: tory utwierdzonych
    /// odcinków połączone przez czynne odgałęzienia zwrotnic; zostają części sięgające innego utwierdzonego odcinka. Odcinek,
    /// z którego nic nie zostało (przebieg w jednym odcinku, położenie jeszcze nieznane) – cały, jak dawniej.
    /// Wynik jako przebieg „simrail” w meldunku – pulpit rysuje wtedy tylko jego tory (pozostałe tory odcinka szare).
    /// </summary>
    void DrogaZGry(Indication I, Dictionary<string, (string Typ, bool Czasowe)> wPrzebiegu)
    {
        diagKotwice.Clear();
        // PLAN_DROGA_PRZEBIEGU.md, B1–B5: droga z aktywnego wariantu (nastawiony z SUK albo rozpoznany po utwierdzonych obwodach
        // i położeniach zwrotnic); dla odcinków utwierdzonych, których żaden wariant nie objął – dawna heurystyka (rezerwa z licznikiem)
        var (zWariantow, ochronnaW, pokryte) = DrogaZWariantow(I, wPrzebiegu);
        ZaznaczanieZWariantow(I);
        var wReszta = wPrzebiegu.Where(kv => !aktywne.ContainsKey(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
        var droga = DrogaHeurystyka(I, wReszta, pokryte);
        // w posterunku, którego drogę objął wariant, a bez innego przebiegu od semafora – reszta utwierdzonych obwodów to ochrona
        // boczna (Koluszki, łącznik 67a → 67b), nie droga (B3); droga ochronna z bitu gry zostaje
        string PostToru(string e) => L.Nodes.TryGetValue(L.Edges[e].A, out var n) ? n.Post ?? "" : "";
        var postyW = zWariantow.Select(PostToru).ToHashSet();
        var postyReszty = wReszta.Keys.Where(L.Signals.ContainsKey).Select(k => L.Signals[k].Post ?? "").ToHashSet();
        droga = droga?.Where(e => !postyW.Contains(PostToru(e)) || postyReszty.Contains(PostToru(e))
                                  || I.Secs.TryGetValue(L.Edges[e].Sec ?? "", out var se) && se.LockType == "overlap").ToList();
        if (droga is { Count: > 0 })
        {
            DrogiHeurystyka++;
            diagKotwice.Add($"drogi odtworzone heurystyką (meldunków): {DrogiHeurystyka}; tory: {string.Join(" ", droga.Take(30))}");
        }
        var wszystkie = zWariantow.Concat(droga ?? new()).Distinct().ToList();
        if (wszystkie.Count > 0 || ochronnaW.Count > 0)
            I.Routes["simrail"] = new RouteInd { Start = "", End = "", Type = "P", State = "set", Edges = wszystkie, OverlapEdges = ochronnaW };
        // zajętość: tak samo tory połączone z zajętymi sąsiadami (iz20/23: pociąg C104 → 20 nie barwi 23 → C106); odcinek
        // samotny (pociąg w całości w nim) – cały, chyba że styka się z drogą zajętości, a odgałęzienie zwrotnicy jest nieczynne
        var zaj = Polaczone(I, s => s.TrainOcc, bezDrogiTylkoGdyPusta: false);
        if (zaj != null) I.Routes[ZajetoscKlucz] = new RouteInd { Start = "", End = "", Type = "Z", State = "set", Edges = zaj };
    }

    // ------------------------------------------------------------------ droga z wariantu (B1–B4)

    /// <summary>Aktywne warianty od semaforów: semafor SUK → przebiegi tablicy (kilka – niejednoznaczne, rysowana część wspólna) i źródło.</summary>
    Dictionary<string, (List<RouteDef> Rds, string Zrodlo)> aktywne = new(StringComparer.Ordinal);
    /// <summary>Liczba meldunków, w których część drogi przebiegu odtworzono heurystyką (B5: cel – 0 na wszystkich stacjach).</summary>
    public long DrogiHeurystyka { get; private set; }

    bool MaObwodGry(string sec) => sec != null && (doSimRail.ContainsKey(sec) || doSimRail.ContainsKey(Baza(sec)));

    /// <summary>
    /// Tory drogi wariantu w stanie <paramref name="stan"/> (utwierdzone / zaznaczane): tory odcinków w tym stanie, a tory odcinków bez
    /// obwodu gry (mosty) – gdy leżą między takimi torami. <paramref name="ogon"/> – po wjeździe (gra zgasiła przebieg semafora):
    /// tylko ciągła końcówka drogi, bo gra zwalnia obwody od początku; koniec drogi niezwolniony – inaczej droga już nie istnieje.
    /// </summary>
    List<string> ToryWariantu(Indication I, DrogaWariantu dw, Func<SecInd, bool> stan, bool ogon)
    {
        var e = dw.Droga.Edges;
        var t = new int[e.Count];
        for (int i = 0; i < e.Count; i++)
        {
            var sec = L.Edges[e[i]].Sec;
            t[i] = !MaObwodGry(sec) ? -1 : I.Secs.TryGetValue(sec, out var si) && stan(si) ? 1 : 0;
        }
        // mosty: w stanie, gdy najbliższe tory z obwodem po obu stronach są w stanie (na końcach drogi – ten jeden)
        for (int i = 0; i < e.Count; i++)
        {
            if (t[i] != -1) continue;
            int j = i; while (j < e.Count && t[j] == -1) j++;
            int przed = i > 0 ? t[i - 1] : -1, za = j < e.Count ? t[j] : -1;
            int w = (przed == 1 || przed == -1) && (za == 1 || za == -1) && (przed == 1 || za == 1) ? 2 : 0;
            for (int k = i; k < j; k++) t[k] = w;
            i = j - 1;
        }
        var wynik = new List<string>();
        if (!ogon) { for (int i = 0; i < e.Count; i++) if (t[i] >= 1) wynik.Add(e[i]); return wynik; }
        for (int i = e.Count - 1; i >= 0 && t[i] >= 1; i--) wynik.Add(e[i]);
        return wynik;
    }

    /// <summary>Położenie zwrotnicy do porównań: cel przekładania albo położenie; null – brak danych.</summary>
    string PolozenieZw(Indication I, string num) => I.Sws.TryGetValue(num, out var w) && !w.NoData ? w.Moving?.Target ?? w.Pos : null;

    /// <summary>B1 pkt 3: wariant pasuje do stanu z gry – jego obwody są w stanie <paramref name="stan"/>, a zwrotnice (cel albo położenie) zgodne.</summary>
    bool Pasuje(Indication I, DrogaWariantu dw, Func<SecInd, bool> stan)
    {
        int zObwodem = 0;
        foreach (var sec in dw.Droga.Secs)
        {
            if (!MaObwodGry(sec)) continue;
            zObwodem++;
            if (!I.Secs.TryGetValue(sec, out var si) || !stan(si)) return false;
        }
        if (zObwodem == 0) return false;
        foreach (var (num, pos) in dw.Droga.Sw) if (PolozenieZw(I, num) is string p && p != pos) return false;
        return true;
    }

    /// <summary>Warianty od semafora <paramref name="sg"/> pasujące do stanu – po jednym na drogę na rysunku.</summary>
    List<RouteDef> PasujaceWarianty(Indication I, string sg, string typ, Func<SecInd, bool> stan) =>
        (RouteTable.GetValueOrDefault(sg) ?? new()).Where(r => (typ == null || r.Type == typ) && drogiWariantow.TryGetValue(r, out var dw) && Pasuje(I, dw, stan))
            .GroupBy(r => string.Join(" ", drogiWariantow[r].Droga.Edges)).Select(g => g.First()).ToList();

    /// <summary>Tory do rysowania wpisu: przy kilku wariantach – część wspólna.</summary>
    List<string> ToryWpisu(Indication I, List<RouteDef> rds, Func<SecInd, bool> stan, bool ogon)
    {
        List<string> w = null;
        foreach (var r in rds)
        {
            var t = ToryWariantu(I, drogiWariantow[r], stan, ogon);
            w = w == null ? t : w.Intersect(t).ToList();
        }
        return w ?? new();
    }

    static bool Utwierdzony(SecInd s) => s.Lock == "simrail" && s.LockType != "overlap";

    /// <summary>B1–B3: drogi aktywnych wariantów (tory), ich drogi ochronne i odcinki objęte (do wyłączenia z heurystyki).</summary>
    (List<string> Tory, List<string> Ochronna, HashSet<SecInd> Pokryte) DrogaZWariantow(Indication I, Dictionary<string, (string Typ, bool Czasowe)> wPrzebiegu)
    {
        var nowe = new Dictionary<string, (List<RouteDef> Rds, string Zrodlo)>(StringComparer.Ordinal);
        foreach (var (sg, (typ, _)) in wPrzebiegu)
        {
            if (!L.Signals.ContainsKey(sg)) continue;
            // B1 pkt 2: przebieg nastawiony z SUK – wiadomo, który wariant wysłano
            if (nastawioneZSuk.TryGetValue(sg, out var z) && z.Rd != null && z.Typ == typ && drogiWariantow.ContainsKey(z.Rd)) { nowe[sg] = (new() { z.Rd }, "z SUK"); continue; }
            // B1 pkt 3: rozpoznanie po utwierdzonych obwodach i położeniach zwrotnic
            var pas = PasujaceWarianty(I, sg, typ, Utwierdzony);
            if (pas.Count > 0) { nowe[sg] = (pas, pas.Count == 1 ? "rozpoznany" : $"niejednoznaczny ({pas.Count} drogi)"); continue; }
            // gra zwolniła już część obwodów, a semafor ma jeszcze przebieg – wariant z poprzedniego meldunku
            if (aktywne.TryGetValue(sg, out var stary)) nowe[sg] = stary;
        }
        // B2: po wjeździe gra gasi bit przebiegu semafora (Koluszki J3), a obwody zwalnia po kolei – wariant żyje, dopóki koniec drogi jest utwierdzony
        foreach (var (sg, a) in aktywne)
            if (!nowe.ContainsKey(sg) && !wPrzebiegu.ContainsKey(sg) && ToryWpisu(I, a.Rds, Utwierdzony, ogon: true).Count > 0)
                nowe[sg] = (a.Rds, a.Zrodlo.EndsWith(", po wjeździe") ? a.Zrodlo : a.Zrodlo + ", po wjeździe");
        aktywne = nowe;
        var tory = new HashSet<string>(StringComparer.Ordinal); var ochronna = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (sg, a) in aktywne)
        {
            bool ogon = !wPrzebiegu.ContainsKey(sg);
            var t = ToryWpisu(I, a.Rds, Utwierdzony, ogon);
            tory.UnionWith(t);
            // B3: droga ochronna z wariantu (obwody overlap) – od końca drogi wg położeń zwrotnic
            if (a.Rds.Count == 1 && drogiWariantow[a.Rds[0]] is { OchronnaSecs.Count: > 0 } dw && t.Count > 0 && L.Signals.TryGetValue(sg, out var sd))
                ochronna.UnionWith(DrogaPrzebiegu.DalejWgPolozen(L, dw.EndNode, sd.Dir, dw.Droga.Edges[^1], n => PolozenieZw(I, n), dw.OchronnaSecs.ToHashSet(StringComparer.Ordinal)));
            var r0 = a.Rds[0];
            diagKotwice.Add($"wariant {Station.Lbl(sg)} → {Station.Lbl(r0.End)} [{r0.SwText}] ({a.Zrodlo}): {t.Count} torów z {drogiWariantow[r0].Droga.Edges.Count}");
        }
        var pokryte = new HashSet<SecInd>(ReferenceEqualityComparer.Instance);
        foreach (var e in tory.Concat(ochronna)) if (L.Edges[e].Sec is string sec && I.Secs.TryGetValue(sec, out var si)) pokryte.Add(si);
        return (tory.ToList(), ochronna.ToList(), pokryte);
    }

    /// <summary>Klucz w <see cref="Indication.Routes"/> z torami zaznaczanymi wg wariantu (pulpit: PanelView.ZnaczenieSimRail).</summary>
    public const string ZnaczenieKlucz = "simrail-znacz";

    /// <summary>
    /// Zaznaczanie (Ie-104 § 8 pkt 1 ust. 2 lit. m) z drogi wariantu: przebieg nastawiany z SUK – wysłany wariant; nastawiany w grze –
    /// warianty od semafora w trakcie nastawiania, których obwody są zaznaczane (albo już utwierdzone), a zwrotnice zgodne z celem
    /// przekładania (Żabieniec 33/34). Odcinki zaznaczane spoza wariantów – pulpit jak dawniej (heurystyka w PanelView).
    /// </summary>
    void ZaznaczanieZWariantow(Indication I)
    {
        static bool Znacz(SecInd s) => s.Mark != null;
        static bool ZnaczAlboUtw(SecInd s) => s.Mark != null || s.Lock == "simrail";
        if (!I.Secs.Values.Any(Znacz)) return;
        var tory = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (sg, g) in I.Sigs)
        {
            if (!g.Setting || !L.Signals.ContainsKey(sg)) continue;
            List<RouteDef> rds = null;
            if (nastawioneZSuk.TryGetValue(sg, out var z) && z.Rd != null && drogiWariantow.ContainsKey(z.Rd) && I.T - z.Od < 60) rds = new() { z.Rd };
            else { var pas = PasujaceWarianty(I, sg, z.Rd != null ? z.Typ : null, ZnaczAlboUtw); if (pas.Count > 0) rds = pas; }
            if (rds == null) continue;
            tory.UnionWith(ToryWpisu(I, rds, Znacz, ogon: false));
        }
        if (tory.Count > 0) I.Routes[ZnaczenieKlucz] = new RouteInd { Start = "", End = "", Type = "P", State = "setting", Edges = tory.ToList() };
    }

    /// <summary>
    /// Rezerwa (B5) – dawne odtwarzanie drogi z utwierdzonych obwodów dla odcinków, których nie objął żaden wariant: union-find po
    /// torach, cięcia przy semaforach, kotwice. Do usunięcia, gdy licznik <see cref="DrogiHeurystyka"/> będzie 0 na wszystkich stacjach (D7).
    /// </summary>
    List<string> DrogaHeurystyka(Indication I, Dictionary<string, (string Typ, bool Czasowe)> wPrzebiegu, HashSet<SecInd> pokryte)
    {
        // gra utwierdza cały obwód, także jego część za semaforem: przy wyjeździe od K1 – cały tor stacyjny (obwód, na którym
        // stoi semafor), przy wjeździe do E6 – tor za E6 aż do zwrotnicy. Droga nie przechodzi więc przez węzeł semafora
        // początkowego od strony toru dojazdowego ani przez węzeł semafora końcowego (koniec znany z przebiegu nastawionego
        // z SUK) na tor przed nim
        var ciecia = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        void Tnij(SignalDef sd, string tor)
        {
            if (sd?.Node == null || tor == null) return;
            var w = sd.Node.EndsWith("_r", StringComparison.Ordinal) && L.Nodes.ContainsKey(sd.Node[..^2]) ? sd.Node[..^2] : sd.Node;   // jak Wezel w Polaczone
            if (!ciecia.TryGetValue(w, out var c)) ciecia[w] = c = new();
            c.Add(tor);
        }
        // kotwice: tor za semaforem z przebiegiem (także „X~2” na innym obrazie) – droga to części, w których przebieg się zaczyna
        // (albo z drogą ochronną); część złożona z obcych kawałków dwóch utwierdzonych obwodów (łącznik między rkp 41 a 40,
        // którym nie biegnie żaden z dwóch przebiegów) nie jest drogą
        var kotwice = new HashSet<string>(StringComparer.Ordinal);
        foreach (var sd in L.Signals.Values.Where(x => wPrzebiegu.ContainsKey(x.Name) || wPrzebiegu.ContainsKey(Baza(x.Name))))
        {
            Tnij(sd, sd.Approach);
            var ks = Kotwice(I, sd).ToList();
            foreach (var k in ks) kotwice.Add(k);
            diagKotwice.Add($"{sd.Name}: za semaforem {sd.Ahead ?? "-"}, kotwica {(ks.Count > 0 ? ks[0] : "brak (tor nieutwierdzony)")}");
            semPoWjezdzie[sd.Name] = sd;
        }
        // po wjeździe pociągu gra gasi bit przebiegu semafora początkowego (Koluszki J3, 2026-12-07: od 10:02:15 bez przebiegu,
        // tory drogi nadal utwierdzone), a droga traciła kotwicę – przy innym przebiegu w tym samym posterunku znikała cała.
        // Kotwicą jest więc też każdy tor drogi z poprzedniego meldunku, który jest nadal utwierdzony (droga zwalnia się tylko
        // tak, jak gra zwalnia obwody), a cięcie przy semaforze zostaje, dopóki tor przed nim albo za nim jest utwierdzony
        bool Utw(string e) => e != null && L.Edges.TryGetValue(e, out var ed) && I.Secs.TryGetValue(ed.Sec ?? "", out var s) && s.Lock == "simrail";
        foreach (var (nazwa, sd) in semPoWjezdzie.ToList())
        {
            if (wPrzebiegu.ContainsKey(nazwa) || wPrzebiegu.ContainsKey(Baza(nazwa))) continue;
            if (!Utw(sd.Approach) && !Utw(sd.Ahead)) { semPoWjezdzie.Remove(nazwa); continue; }
            Tnij(sd, sd.Approach);
            diagKotwice.Add($"{nazwa}: po wjeździe (gra zgasiła przebieg), droga z poprzedniego meldunku");
        }
        foreach (var t in poprzDroga) if (Utw(t)) kotwice.Add(t);
        foreach (var (sg, z) in nastawioneZSuk)
            if (wPrzebiegu.ContainsKey(sg) && z.Koniec != null && !wPrzebiegu.ContainsKey(Baza(z.Koniec)) && L.Signals.TryGetValue(z.Koniec, out var kd)) Tnij(kd, kd.Ahead);
        // przebieg: odcinek oderwany od drogi (np. iz9/13 – w układzie tylko tor 13 → C102, a gra utwierdza go za zwrotnicę 9
        // przy przebiegu C103 → A) nie jest drogą; cały odcinek tylko, gdy przebieg nie ma żadnej drogi wieloodcinkowej
        var droga = Polaczone(I, s => s.Lock == "simrail" && !pokryte.Contains(s), bezDrogiTylkoGdyPusta: true, ciecia, kotwice.Count > 0 ? kotwice : null);
        poprzDroga.Clear();
        if (droga != null) poprzDroga.UnionWith(droga);
        return droga;
    }

    /// <summary>
    /// Kotwica drogi semafora z przebiegiem: tor za nim (<see cref="SignalDef.Ahead"/>), a gdy gra go nie utwierdza (Słotwiny B,
    /// 2026-12-07: izolacja itb przy semaforze wjazdowym) – pierwszy utwierdzony tor dalej w kierunku jazdy, idąc po torach
    /// nieutwierdzonych bez zwrotnic (najwyżej 6 torów). Bez tego przebieg całego posterunku znikał z pulpitu.
    /// </summary>
    IEnumerable<string> Kotwice(Indication I, SignalDef sd)
    {
        if (sd.Ahead == null || !L.Edges.ContainsKey(sd.Ahead)) yield break;
        bool Utw(string e) => L.Edges.TryGetValue(e, out var ed) && I.Secs.TryGetValue(ed.Sec ?? "", out var s) && s.Lock == "simrail";
        string tor = sd.Ahead, od = sd.Node;
        for (int i = 0; i < 6 && tor != null; i++)
        {
            if (Utw(tor)) { yield return tor; yield break; }
            var e = L.Edges[tor];
            var dalej = e.A == od || e.A == od + "_r" || od == e.A + "_r" ? e.B : e.A;
            if (!L.Nodes.TryGetValue(dalej, out var n) || n.Switch != null) yield break;
            var nast = n.Edges.Concat(L.Nodes.TryGetValue(dalej + "_r", out var nr) ? nr.Edges : Enumerable.Empty<string>()).Where(x => x != tor).Distinct().ToList();
            if (nast.Count != 1) yield break;
            od = dalej; tor = nast[0];
        }
    }

    // ------------------------------------------------------------------ diagnostyka drogi (tymczasowa)
    readonly Dictionary<string, string> zwrSurowe = new(StringComparer.Ordinal);
    /// <summary>Semafory z przebiegiem z gry i ich kotwice drogi (do diag_droga.txt).</summary>
    readonly List<string> diagKotwice = new();
    /// <summary>Tory drogi przebiegu z poprzedniego meldunku (kotwice drogi po wjeździe pociągu).</summary>
    readonly HashSet<string> poprzDroga = new(StringComparer.Ordinal);
    /// <summary>Semafory, przy których gra pokazała przebieg – cięcie drogi zostaje po zgaszeniu przebiegu przez wjazd pociągu.</summary>
    readonly Dictionary<string, SignalDef> semPoWjezdzie = new(StringComparer.Ordinal);
    string diagOstatni;

    /// <summary>
    /// Zrzut do diag_droga_&lt;układ&gt;.txt (obok programu) przy każdej zmianie: zwrotnice stykające się z drogą przebiegu z gry – położenie
    /// z gry (surowe) i w SUK, iglica / odgałęzienia z odcinkiem i rolą (U – utwierdzony z gry, M – most, m – most obcięty, · – nic)
    /// oraz część (korzeń), do której trafił tor. Do wyjaśnienia przerw w drodze (Koluszki 97 → 127).
    /// </summary>
    void DiagDrogi(Indication I, HashSet<string> wybrane, HashSet<string> mosty, HashSet<string> most, Func<string, string> korzen)
    {
        try
        {
            string Rola(string e) => e == null ? "-" : wybrane.Contains(e) ? "U" : most.Contains(e) ? "M" : mosty.Contains(e) ? "m" : "·";
            string Tor(string e)
            {
                if (e == null || !L.Edges.TryGetValue(e, out var ed)) return "-";
                var s = I.Secs.GetValueOrDefault(ed.Sec ?? "");
                string k = wybrane.Contains(e) || mosty.Contains(e) ? korzen(e) : "";
                return $"{e}[{ed.Sec}|{Rola(e)}|lock={s?.Lock ?? "-"}/{s?.LockType ?? "-"} zaj={s?.TrainOcc} gra={(doSimRail.ContainsKey(ed.Sec ?? "") ? "tak" : "nie")}|r={k}]";
            }
            var sb = new System.Text.StringBuilder();
            foreach (var k in diagKotwice) sb.AppendLine("semafor z przebiegiem " + k);
            var zbior = wybrane.Concat(mosty).ToHashSet();
            foreach (var sw in L.Switches.Values.OrderBy(x => x.Label))
            {
                if (!new[] { sw.Tip, sw.Plus, sw.Minus }.Any(e => e != null && zbior.Contains(e))) continue;
                var w = I.Sws.GetValueOrDefault(sw.Num);
                var surowe = zwrSurowe.GetValueOrDefault(sw.Num);
                if (surowe == null && NazwaGry(sw.Num, "zwrotnica") is string ngd)
                    surowe = odb.Obiekty().FirstOrDefault(o => string.Equals(o.Nazwa, ngd, StringComparison.OrdinalIgnoreCase)) is { } od
                        ? $"brak(odrzucony: {od.Nazwa}={od.Zwrotnica} st={od.Stacja})" : $"brak(gra nie podała {ngd})";
                sb.AppendLine($"zwr {sw.Label} ({sw.Num}) gra={surowe ?? "brak"} suk={w?.Pos} ruch={(w?.Moving != null)} bezKontr={w?.NoCtrl} zas-={sw.BasicMinus}");
                sb.AppendLine($"    iglica {Tor(sw.Tip)}");
                sb.AppendLine($"    plus   {Tor(sw.Plus)}");
                sb.AppendLine($"    minus  {Tor(sw.Minus)}");
            }
            var tekst = sb.ToString();
            if (tekst == diagOstatni) return;
            diagOstatni = tekst;
            var plik = Path.Combine(AppContext.BaseDirectory, $"diag_droga_{SrkPolaczenie.ZnakUkladu}.txt");
            if (File.Exists(plik) && new FileInfo(plik).Length > 4_000_000) File.Delete(plik);
            File.AppendAllText(plik, $"===== {DateTime.Now:HH:mm:ss} czas gry {I.Clock}\n{tekst}\n");
        }
        catch { }
    }

    /// <summary>Klucz w <see cref="Indication.Routes"/> z torami zajętymi (pulpit barwi zajętość tylko na nich).</summary>
    public const string ZajetoscKlucz = "simrail-zajetosc";

    List<string> Polaczone(Indication I, Func<SecInd, bool> wybrany, bool bezDrogiTylkoGdyPusta,
                             Dictionary<string, HashSet<string>> ciecia = null, HashSet<string> kotwice = null)
    {
        var tory = L.Edges.Values.Where(e => I.Secs.TryGetValue(e.Sec ?? "", out var s) && wybrany(s)).Select(e => e.Id).ToList();
        if (tory.Count == 0) return null;
        var wybrane = new HashSet<string>(tory);
        // mosty: tory odcinków bez obwodu gry (np. _a73eae2c między it103 a it103a przy E103) – gra nigdy ich nie utwierdza ani
        // nie zajmuje, więc bez nich droga rwałaby się na nich; łączą części, a na pulpicie są barwione, gdy leżą między nimi
        // Także tory odcinków z obiektem gry, który niczego nie melduje (Koluszki l1_kol_iz127/129: rysunek toru między 97 a
        // zwrotnicą 127, niewybieralny, gra nie utwierdza go ani nie zajmuje – obwód to t39653 i zwrotnice 127/129) – ale tylko
        // tor wolny, bez utwierdzenia, bez semafora na końcach (wolny odcinek między dwoma przebiegami nie staje się drogą)
        bool Martwy(Edge e) => I.Secs.TryGetValue(e.Sec, out var s) && s.Lock == null && !s.TrainOcc && s.Fault == null
                               && L.Nodes.TryGetValue(e.A, out var na) && na.Signals.Count == 0 && L.Nodes.TryGetValue(e.B, out var nb) && nb.Signals.Count == 0;
        var mosty = L.Edges.Values.Where(e => !wybrane.Contains(e.Id) && !string.IsNullOrEmpty(e.Sec) && (!doSimRail.ContainsKey(e.Sec) || Martwy(e))).Select(e => e.Id).ToHashSet();
        var zbior = new HashSet<string>(wybrane.Concat(mosty));
        var rodzic = zbior.ToDictionary(t => t, t => t);
        string Korzen(string t) { while (rodzic[t] != t) t = rodzic[t] = rodzic[rodzic[t]]; return t; }
        // tor rozcięty w narożniku przez zob_do_suk.py (węzeł „X_r” w tym samym punkcie co „X”, np. Koluszki 4s przy IISpG4,
        // 3s przy IISpS3) – dla drogi i zajętości to jeden węzeł
        string Wezel(string id) => id.EndsWith("_r", StringComparison.Ordinal) && L.Nodes.ContainsKey(id[..^2]) ? id[..^2] : id;
        IEnumerable<string> TorWezla(string id) => L.Nodes.TryGetValue(id, out var nd) ? nd.Edges.Concat(L.Nodes.TryGetValue(id + "_r", out var nr) ? nr.Edges : Enumerable.Empty<string>()) : Enumerable.Empty<string>();
        foreach (var n in L.Nodes.Values)
        {
            if (Wezel(n.Id) != n.Id) continue;
            var przy = TorWezla(n.Id).Where(zbior.Contains).Distinct().ToList();
            if (przy.Count < 2) continue;
            SwitchDef sw = n.Switch != null ? L.Switches.GetValueOrDefault(n.Switch) : null;
            string czynne = sw == null ? null : (I.Sws.GetValueOrDefault(sw.Num)?.Pos ?? "+") == "+" ? sw.Plus : sw.Minus;
            for (int i = 0; i < przy.Count; i++)
                for (int j = i + 1; j < przy.Count; j++)
                {
                    string a = przy[i], b = przy[j];
                    // w zwrotnicy: ostrze łączy się tylko z czynnym odgałęzieniem, odgałęzienia ze sobą – nigdy
                    if (sw != null)
                    {
                        bool zwA = a == sw.Tip || a == sw.Plus || a == sw.Minus, zwB = b == sw.Tip || b == sw.Plus || b == sw.Minus;
                        if (zwA && zwB && !(a == sw.Tip && b == czynne || b == sw.Tip && a == czynne)) continue;
                    }
                    // semafor początkowy / końcowy przebiegu – tor za nim nie łączy się z drogą
                    if (ciecia != null && ciecia.TryGetValue(n.Id, out var cn) && (cn.Contains(a) || cn.Contains(b))) continue;
                    rodzic[Korzen(a)] = Korzen(b);
                }
        }
        // most zostaje tylko między torami: oba końce stykają się z innym torem tej samej części (obcinanie „wiszących” mostów)
        var most = new HashSet<string>(mosty);
        for (bool zmiana = true; zmiana;)
        {
            zmiana = false;
            foreach (var m in most.ToList())
            {
                var e = L.Edges[m];
                bool Styk(string wezel) => TorWezla(Wezel(wezel)).Any(x => x != m && (wybrane.Contains(x) || most.Contains(x)) && Korzen(x) == Korzen(m));
                if (!Styk(e.A) || !Styk(e.B)) { most.Remove(m); zmiana = true; }
            }
        }
        var odcinkiCzesci = tory.GroupBy(Korzen).ToDictionary(g => g.Key, g => g.Select(t => L.Edges[t].Sec).Distinct().Count());
        // z kotwicami (semafory z przebiegiem znane): część drogi = część z torem za takim semaforem albo z drogą ochronną
        // (gra: BlockingState Overlap), także jednoodcinkowa; bez kotwic – jak dawniej, części z co najmniej dwoma odcinkami
        var zakotwiczone = kotwice == null ? null
            : tory.Where(t => kotwice.Contains(t) || I.Secs.GetValueOrDefault(L.Edges[t].Sec ?? "")?.LockType == "overlap").Concat(most.Where(kotwice.Contains)).Select(Korzen).ToHashSet();
        // kotwice tylko w posterunku, w którym któraś jest: przebieg w innym posterunku bez kotwicy (semafor bez bitów przebiegu
        // w grze, tor za nim nieutwierdzony) – jak dawniej, części z co najmniej dwoma odcinkami (Słotwiny B → J przy przebiegu
        // w Żakowicach Południowych: cała droga Słotwin znikała)
        string PostCzesci(string korzen) => L.Nodes.TryGetValue(L.Edges[korzen].A, out var nd) ? nd.Post ?? "" : "";
        var postyZKotwica = zakotwiczone?.Select(PostCzesci).ToHashSet();
        // pulpit Domino: semafory nie podają bitów przebiegu, więc przebieg nastawiony w grze nie ma kotwicy – część z co najmniej
        // dwoma odcinkami jest drogą także w posterunku z kotwicą (inaczej przebieg migał, gdy kotwica innego przebiegu
        // pojawiała się i znikała; Łazy Łc Z → S6, 2026-12-11)
        bool Droga(string korzen) => zakotwiczone != null && postyZKotwica.Contains(PostCzesci(korzen))
                                     ? zakotwiczone.Contains(korzen) || posterunkiUkladu.Domino && odcinkiCzesci.TryGetValue(korzen, out var kd) && kd >= 2
                                     : odcinkiCzesci.TryGetValue(korzen, out var k) && k >= 2;
        var droga = tory.Where(t => Droga(Korzen(t))).ToList();
        if (bezDrogiTylkoGdyPusta) DiagDrogi(I, wybrane, mosty, most, Korzen);
        droga.AddRange(most.Where(m => odcinkiCzesci.ContainsKey(Korzen(m)) && Droga(Korzen(m))));
        var zDroga = droga.Select(t => L.Edges[t].Sec).ToHashSet();
        var postyDrogi = droga.Select(PostCzesci).ToHashSet();
        var wezlyDrogi = droga.SelectMany(t => new[] { Wezel(L.Edges[t].A), Wezel(L.Edges[t].B) }).ToHashSet();
        foreach (var grupa in tory.Where(t => !zDroga.Contains(L.Edges[t].Sec)).GroupBy(Korzen))
        {
            if (bezDrogiTylkoGdyPusta && postyDrogi.Contains(PostCzesci(grupa.Key))) continue;
            // odgałęzienie przy drodze (wspólny węzeł, ale zwrotnica w nim nie prowadzi na ten tor) – nie zajęte
            if (!bezDrogiTylkoGdyPusta && grupa.Any(t => wezlyDrogi.Contains(Wezel(L.Edges[t].A)) || wezlyDrogi.Contains(Wezel(L.Edges[t].B)))) continue;
            droga.AddRange(grupa);
        }
        return droga;
    }

    /// <summary>
    /// Przebiegi od semaforów (do przycisków ZD / ZDP / ZCZ / ZDM w panelu): semafor, przy którym gra pokazuje przebieg pociągowy
    /// albo manewrowy. Koniec – z ostatniego przebiegu nastawionego z SUK od tego semafora; przebieg nastawiony w grze ma koniec nieznany (null).
    /// </summary>
    void PrzebiegiOdSemaforow(Indication I, Dictionary<string, (string Typ, bool Czasowe)> wPrzebiegu)
    {
        // wpis znika, gdy semafor nie ma już przebiegu (po 30 s od wysłania – gra buduje przebieg chwilę)
        foreach (var k in nastawioneZSuk.Where(x => !wPrzebiegu.ContainsKey(x.Key) && I.T - x.Value.Od > 30).Select(x => x.Key).ToList()) nastawioneZSuk.Remove(k);
        foreach (var (sg, (typ, czasowe)) in wPrzebiegu)
        {
            var z = nastawioneZSuk.GetValueOrDefault(sg);
            I.Routes["simrail:" + sg] = new RouteInd { Start = sg, End = z.Typ == typ ? z.Koniec : null, Type = typ, State = "set", TimeRel = czasowe };
        }
    }

    // ------------------------------------------------------------------ serwer SRK bezpośrednio: stany wprost z SRK (Ie-104)
    DateTime ostatniPakiet, zmianaZycia; long zycie;

    /// <summary>Usterka ma pierwszeństwo przed zerowaniem i oczekiwaniem na pierwszy przejazd (Ie-104 § 8 pkt 1 ust. 2 lit. b–d).</summary>
    static string Wyzsza(string a, string b)
    {
        static int P(string f) => f switch { "usterka" => 4, "reset" => 3, "await" => 2, "occ" => 1, _ => 0 };
        return P(b) > P(a) ? b : a;
    }

    /// <summary>
    /// Zwrotnica ze stanu SRK, bez domysłów: położenie końcowe – z pola 8/12; przekładanie – cel z pola 9 (wizualizacja), początek
    /// z pola 10 (ostatnie znane położenie); położenie nieznane bez przekładania – niespodziewany brak kontroli położenia (biały
    /// migający, Ie-104 § 8 pkt 8 ust. 2 lit. a); BlockingState NoPositionControl – brak kontroli; Broken – rozprucie (przypuszczenie,
    /// nazwa flagi); Local – nastawianie miejscowe (turkusowy).
    /// </summary>
    void ZwrotnicaZSrk(Indication I, string id, SwInd w, SimRailOdbiornik.Obiekt o, bool nieznany, bool lokalny)
    {
        w.Moving = null; w.NoCtrl = false;
        if (nieznany) { w.NoData = true; return; }
        static string Suk(string p) => p == "Plus" ? "+" : p == "Minus" ? "-" : null;
        if (Suk(o.Zwrotnica) is string poz) w.Pos = poz;
        else if (Suk(o.Cel) is string cel)
        {
            if (Suk(o.Ostatnie) is string od) w.Pos = od;
            var pop = Last?.Sws.GetValueOrDefault(id)?.Moving;
            w.Moving = pop != null && pop.Target == cel ? pop : new MoveInd { Target = cel, Started = I.T };
        }
        else w.NoCtrl = true;
        if (w.Moving == null && o.Bln >= 0 && (o.Bln & 1) != 0) w.NoCtrl = true;
        // usterka odbierająca kontrolę położenia – SRK zeruje położenie, a samo ostatnie znane (pole 10) wyglądałoby na zwykły stan
        if (o.Dev > 0 && (o.Dev & UsterkiSrk.BezPolozenia) != 0) { w.NoCtrl = true; w.Moving = null; }
        w.Usterka = UsterkiSrk.Opis(o.Dev); w.Uszkodzony = o.Dev > 0 && (o.Dev & (UsterkiSrk.BezPolozenia | UsterkiSrk.Naped)) != 0;
        w.Rozpr = o.Bln >= 0 && (o.Bln & 2) != 0;
        w.Local = lokalny;
    }

    /// <summary>Wykolejnica ze stanu SRK: „Plus” – założona (położenie zasadnicze, przypuszczenie), przekładanie, brak kontroli, rozprucie.</summary>
    static void WykolejnicaZSrk(DerInd d, SimRailOdbiornik.Obiekt o, bool nieznany, bool lokalny, bool zastopowana)
    {
        d.NoData = nieznany; d.Local = lokalny; d.Stopped = zastopowana;
        d.MovingTo = null; d.NoCtrl = false;
        if (o.Zwrotnica is "Plus" or "Minus") d.On = o.Zwrotnica == "Plus";
        else if (o.Cel is "Plus" or "Minus") d.MovingTo = o.Cel == "Plus";
        else d.NoCtrl = true;
        if (o.Dev > 0 && (o.Dev & UsterkiSrk.BezPolozenia) != 0) { d.NoCtrl = true; d.MovingTo = null; }
        d.Usterka = UsterkiSrk.Opis(o.Dev); d.Uszkodzony = o.Dev > 0 && (o.Dev & (UsterkiSrk.BezPolozenia | UsterkiSrk.Naped)) != 0;
        d.Rozpr = o.Bln >= 0 && (o.Bln & 2) != 0;
    }

    /// <summary>
    /// Obiekty pulpitu, o których SRK nic nie podał – brak aktualnych danych (biały, Ie-104 § 4 ust. 11 pkt 5). Odcinki: tylko te
    /// z obiektem SRK w mapie (tory bez obwodu w grze łączą obwody – barwi je droga / zajętość). Przejazdy bez stanu – biały.
    /// Status obsługi posterunku: dopóki nie przyszły dane wszystkich posterunków układu – informacja niekompletna (biały, § 8 pkt 26).
    /// </summary>
    void BrakDanychSrk(Indication I, HashSet<string> zeStanem)
    {
        bool Ma(string k) => zeStanem.Contains(k) || zeStanem.Contains(Baza(k));
        foreach (var (k, s) in I.Secs) if (!Ma(k) && (doSimRail.ContainsKey(k) || doSimRail.ContainsKey(Baza(k)))) s.NoData = true;
        foreach (var (k, w) in I.Sws) if (!Ma(k)) { w.NoData = true; w.Moving = null; }
        foreach (var (k, g) in I.Sigs) if (!Ma(k) && L.Signals.TryGetValue(k, out var sd) && sd.Type is not ("odstepowy" or "pk" or "to" or "sp")) g.NoData = true;
        foreach (var (k, d) in I.Ders) if (!Ma(k)) d.NoData = true;
        foreach (var c in L.Crossings) if (c.Name != null && !I.Crossings.ContainsKey(c.Name)) I.Crossings[c.Name] = new CrossInd { Stan = null, Info = "brak danych z SRK" };
        var srkK = odb.Srk;
        if (srkK != null && srkK.Stacje.Any(st => !srkK.MaDaneStacji(st))) I.PostyBezDanych = L.Posts.Keys.ToList();
    }

    /// <summary>Usterki urządzeń i posterunków z poprzedniego meldunku – wpis w Zdarzeniach tylko przy zmianie.</summary>
    readonly Dictionary<string, int> usterkiUrz = new(StringComparer.OrdinalIgnoreCase), usterkiPost = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Stany awaryjne posterunków (kod 38) na pulpit i usterki do Zdarzeń: wystąpienie – Alarm, ustąpienie – Zdarzenie. Posterunek SRK ↔
    /// posterunek układu po nazwie (<see cref="SimRailMapa.Klucz"/>); układ jednego posterunku – każdy posterunek SRK układu.
    /// </summary>
    void UsterkiZSrk(Indication I, List<SimRailOdbiornik.Obiekt> obiekty)
    {
        void Zmiana(Dictionary<string, int> znane, string klucz, int teraz, string ob, string co)
        {
            int bylo = znane.GetValueOrDefault(klucz);
            if (bylo == teraz) return;
            znane[klucz] = teraz;
            if (UsterkiSrk.Opis(teraz & ~bylo) is string nowe) Zdarz("Alarm", ob, $"{co}: {nowe}");
            if (UsterkiSrk.Opis(bylo & ~teraz) is string dawne) Zdarz("Zdarzenie", ob, $"{co} – ustąpiła: {dawne}");
        }
        foreach (var st in odb.Srk.Stacje)
        {
            if (odb.Srk.Posterunek(st) is not { Usterki: >= 0 } sp) continue;
            Zmiana(usterkiPost, st, UsterkiSrk.Znane(sp.Usterki), st, "usterka posterunku");
            var p = L.Posts.Count == 1 ? L.Posts.Keys.First() : L.Posts.FirstOrDefault(kv => SimRailMapa.Klucz(kv.Value) == SimRailMapa.Klucz(st)).Key;
            if (p == null || UsterkiSrk.Posterunek(sp.Usterki) is not { } pi) continue;
            if (I.Posty.TryGetValue(p, out var juz))
            {
                juz.BrakPolecen |= pi.BrakPolecen; juz.Napisy = juz.Napisy.Union(pi.Napisy).ToList(); juz.Opis = $"{juz.Opis}; {st}: {pi.Opis}";
            }
            else I.Posty[p] = pi;
        }
        foreach (var o in obiekty)
        {
            if (o.Dev < 0) continue;
            Zmiana(usterkiUrz, o.Nazwa, UsterkiSrk.Znane(o.Dev & ~UsterkiSrk.ZPosterunku), SukJeden(o.Nazwa) is string id ? Station.Lbl(id) : o.Nazwa, "usterka urządzenia");
        }
    }

    /// <summary>Polecenie specjalne zainicjowane z tego pulpitu (ZDP, SZI) – w meldunku jako Pending, wykonanie po 5 s (ZDPP / SZ / NSZ), OPS – odwołanie.</summary>
    PendingInd pending;
    /// <summary>
    /// Czas polecenia specjalnego liczony zegarem komputera, nie zegarem gry: czas gry przychodzi tylko z pakietami,
    /// a serwer SRK milczy, gdy nic się nie zmienia – wtedy 5 s rozciągało się do kilkunastu (2026-12-16).
    /// </summary>
    readonly System.Diagnostics.Stopwatch zegarLok = System.Diagnostics.Stopwatch.StartNew();
    double pendingOdLok;
    double Lok => zegarLok.Elapsed.TotalSeconds;
    double DoWykonania => pending == null ? 0 : Math.Max(0, pendingOdLok + ZwlokaWykonania - Lok);
    double DoKonca => pending == null ? 0 : Math.Max(0, pendingOdLok + 60 - Lok);
    /// <summary>Semafor SUK → koniec (id SUK) i rodzaj ostatniego przebiegu nastawionego z pulpitu SUK.</summary>
    readonly Dictionary<string, (string Koniec, string Typ, double Od, RouteDef Rd)> nastawioneZSuk = new(StringComparer.Ordinal);
    /// <summary>Semafory, których przebieg wysłany z SUK gra już utwierdziła – po jego zwolnieniu droga nie jest znowu zaznaczana jako ustawiana.</summary>
    readonly HashSet<string> utwierdzoneZSuk = new(StringComparer.Ordinal);
    double Teraz => Last?.T ?? 0;

    /// <summary>Barwa „rrggbb” z pulpitu gry jest zielona (zieleń przeważa, np. 00cc7f).</summary>
    static bool Zielona(string b) => b is { Length: 6 } && int.TryParse(b, System.Globalization.NumberStyles.HexNumber, null, out var v)
                                     && (v >> 8 & 0xff) >= 0x80 && (v >> 16 & 0xff) < 0x60;

    static string Zegar(string czasGry) => czasGry != null && czasGry.Length >= 19 ? czasGry[11..19] : "--:--:--";

    // wartości wyliczeń gry (Il2Cpp.RouteState, BlockingState, LineBlockState, TrafficControl.CrossingState)
    const int RsChoosed = 1, RsConfirming = 4, RsBuilding = 8192;
    const int RsConfirmedInRoute = 2, RsConfirmed = 8, RsTimeRelease = 16, RsTrainRoute = 32, RsShuntingRoute = 64, RsSignal = 128, RsSubsidiary = 256;
    const int BsStopped = 8, BsGlobalStopped = 16, BsOverlap = 64, BsFlankProtection = 128, BsIndividualClose = 256;
    const int LbArrivalRequest = 1, LbDepartureRequest = 2, LbArrivalApproved = 4, LbDepartureApproved = 8, LbDepartureSignal = 16,
              LbTrainOnRoute = 32, LbReleasing = 2048, LbBroken = 65536, LbChanging = 131072, LbPermissionGranted = 262144;
    // dalsze flagi LineBlockState (wartości z wyliczenia gry, PROMPT_BLOKADA_TYPU_C.md) – znaczenie dla blokady półsamoczynnej
    // (typ C, Eap) NIESPRAWDZONE NA ŻYWEJ GRZE; SUK pokazuje je w opisie stanu i w Zdarzeniach
    const int LbArrivalConfirmedManually = 64, LbArrivalSignal = 128, LbTrainArrivalConfirmed = 256, LbNeighbourDepartureSignal = 8192,
              LbNeighbourArrivalSignal = 16384, LbMoreBlocksOccupied = 1048576, LbIncomingBlockOccupied = 2097152, LbOneBlockZeroed = 4194304,
              LbReadyToTrainDeparture = 33554432;
    const int CsUnknown = 1, CsOpen = 2, CsSwitch = 4, CsClose = 8, CsHold = 32, CsBroken = 128;

    // ------------------------------------------------------------------ blokady liniowe z gry

    readonly Dictionary<string, string> blokadaGry = new(StringComparer.Ordinal);
    readonly Dictionary<string, string> przejazdGry = new(StringComparer.Ordinal);
    readonly Dictionary<string, int> stanBlokady = new(StringComparer.Ordinal);
    readonly Dictionary<string, string> dzBlokady = new(StringComparer.Ordinal);

    /// <summary>
    /// Nazwa blokady w grze dla szlaku SUK: wpis mapy wprost na szlak albo nazwa semafora wyjazdowego na szlak z przyrostkiem „bl”
    /// (SimRail: semafor „1803_ko_a” → blokada „1803_ko_abl”; szlak SUK „szA”, na pulpicie gry „2R”).
    /// </summary>
    string BlokadaGry(BlockDef b, ICollection<string> nazwyBlokad)
    {
        if (blokadaGry.TryGetValue(b.Id, out var n)) return n;
        n = doSimRail.GetValueOrDefault(b.Id)?.FirstOrDefault(nazwyBlokad.Contains);
        foreach (var en in b.Ends)
        {
            if (n != null) break;
            if (en.EntrySig == null || !doSimRail.TryGetValue(en.EntrySig, out var sygn)) continue;
            n = sygn.Select(x => x + "bl").FirstOrDefault(nazwyBlokad.Contains);
        }
        if (n != null) blokadaGry[b.Id] = n;
        return n;
    }

    /// <summary>
    /// Blokada gry przy końcu e szlaku: semafor wjazdowy tego końca + „bl”. Szlak wewnętrzny (obie stacje na jednym obrazie,
    /// Andrzejów – Gałkówek) ma w grze osobną blokadę przy każdej stacji (2422_LA_Gbl i 924_G_Bbl); szlak zwykły – jak <see cref="BlokadaGry"/>.
    /// </summary>
    string BlokadaGryKonca(BlockDef b, int e, ICollection<string> nazwyBlokad)
    {
        if (!b.Internal || b.Ends.Count < 2 || e < 0 || e >= b.Ends.Count) return BlokadaGry(b, nazwyBlokad);
        var klucz = b.Id + "#" + e;
        if (blokadaGry.TryGetValue(klucz, out var n)) return n;
        var en = b.Ends[e];
        n = en.EntrySig != null && doSimRail.TryGetValue(en.EntrySig, out var sygn) ? sygn.Select(x => x + "bl").FirstOrDefault(nazwyBlokad.Contains) : null;
        if (n != null) blokadaGry[klucz] = n;
        return n;
    }

    /// <summary>
    /// Stan blokady z gry (LineBlockState) na meldunek szlaku: kierunek z „DepartureApproved” (WYJAZD) / „ArrivalApproved” (PRZYJAZD),
    /// żądanie z „DepartureRequest” (nasze) / „ArrivalRequest” (od sąsiada), pociąg na szlaku, zwalnianie kierunku.
    /// </summary>
    void BlokadyZGry(Indication I, List<SimRailOdbiornik.Obiekt> obiekty)
    {
        var blokady = new Dictionary<string, SimRailOdbiornik.Obiekt>(StringComparer.OrdinalIgnoreCase);
        foreach (var o in obiekty) if (o.Lb >= 0) blokady[o.Nazwa] = o;
        var nazwy = new HashSet<string>(blokady.Keys, StringComparer.OrdinalIgnoreCase);
        foreach (var b in L.Blocks.Values)
        {
            if (b.Ends.Count == 0 || !I.Blocks.TryGetValue(b.Id, out var bi)) continue;
            // szlak wewnętrzny: stan z blokady gry przy końcu 0, a bez niej – przy końcu 1 (każda widzi szlak od swojej stacji)
            int e = 0; string ng = null; SimRailOdbiornik.Obiekt o = null;
            for (int k = 0; k < (b.Internal ? Math.Min(2, b.Ends.Count) : 1) && o == null; k++)
                if ((ng = BlokadaGryKonca(b, k, nazwy)) != null && blokady.TryGetValue(ng, out o)) e = k;
            // gra nie podała stanu blokady tego szlaku – „brak danych” (biała strzałka), a nie stan neutralny z zieloną kreską
            // (Łazy Łc 2026-12-11: LC_Ybl, LC_Zbl, LC_W1bl … bez stanu wyglądały jak blokady w stanie zasadniczym)
            if (o == null)
            {
                if (!b.NoBlock) { bi.NoData = true; bi.Info = $"gra: brak stanu blokady {BlokadaGryOczekiwana(b) ?? "(brak semafora wjazdowego w mapie)"}"; }
                continue;
            }
            int lb = o.Lb, outw = b.Ends[e].Outward, inny = b.Ends.Count > 1 ? 1 - e : 1;
            if (o.GrotBlokady is int grot)
            {
                // mod ≥ 0.9.4: grot strzałki na pulpicie gry (+1 w prawo / −1 w lewo). Rysunek Koluszek pochodzi z pulpitu gry,
                // więc strzałka SUK ma wskazywać tę samą stronę: grot na zewnątrz stacji (VOut) = kierunek WYJAZD.
                int vout = b.Ends[e].VOut != 0 ? b.Ends[e].VOut : outw;
                bi.Dir = grot == 0 ? 0 : grot == vout ? outw : -outw;
                // miganie grota – żądanie / zmiana / zwalnianie kierunku
                bi.Req = o.MigaBlokada && bi.Dir != 0 ? new ReqInd { EndIdx = bi.Dir == outw ? e : inny } : null;
            }
            else
            {
                bi.Dir = (lb & (LbDepartureApproved | LbDepartureSignal)) != 0 ? outw : (lb & LbArrivalApproved) != 0 ? -outw : 0;
                bi.Req = (lb & LbDepartureRequest) != 0 ? new ReqInd { EndIdx = e } : (lb & LbArrivalRequest) != 0 ? new ReqInd { EndIdx = inny } : null;
            }
            bi.TrainOn = (lb & LbTrainOnRoute) != 0;
            bi.WyjazdSasiada = (lb & LbNeighbourDepartureSignal) != 0;     // gasi lampkę TOR (właściciel 2026-12-16)
            // mod ≥ 0.11.3: barwy grota i trzonu z pulpitu gry („… grot=e50000 trzon=e50000”); grot migający – ostatni widoczny
            var mg = System.Text.RegularExpressions.Regex.Match(o.WidokBlokady, @"grot=(\S+) trzon=(\S+)");
            if (mg.Success)
            {
                string g = mg.Groups[1].Value, t = mg.Groups[2].Value;
                if (g != "-") grotBlokady[b.Id] = g;
                bi.GrotGry = g != "-" ? g : bi.Dir != 0 ? grotBlokady.GetValueOrDefault(b.Id) : null;
                bi.TrzonGry = t != "-" ? t : null;
            }
            // pulpit Domino (i serwer SRK): gra nie podaje barw strzałki, tylko bity stanu. Pociąg na szlaku – strzałka czerwona,
            // jak na pulpicie gry (Łazy Łc 3CB 16.12.2026: lb ArrivalApproved + TrainOnRoute, w grze grot czerwony, w SUK był żółty)
            else if (bi.Dir != 0 && (lb & LbTrainOnRoute) != 0) bi.GrotGry = bi.TrzonGry = "e50000";
            if ((lb & LbReleasing) != 0) bi.ReleaseUntil = I.T + 1;
            if (b.TypC) PolsamoczynnaZGry(b, bi, lb, outw, e);      // tylko typ C – Eap (pol) bez zmian, barwy jak w grze
            bi.Info = $"gra {ng}: {OpisBlokady(lb)}{(o.WidokBlokady.Length > 0 ? $", strzałka w grze {o.WidokBlokady}" : "")}";
            if (odb.Srk != null) { bi.Usterka = UsterkiSrk.Opis(o.Dev); bi.BezStanu = o.Dev > 0 && (o.Dev & UsterkiSrk.BlokadaBezStanu) != 0; }
            if (stanBlokady.TryGetValue(b.Id, out var poprz) && poprz != lb) Zdarz("Zdarzenie", b.Label ?? b.Id, $"blokada liniowa (gra): {OpisBlokady(lb)}");
            stanBlokady[b.Id] = lb;
            // dziennik moda: każda zmiana stanu blokady z gry z tym, co pokazuje SUK (porównanie z pulpitem gry)
            var opisDz = $"{ng} lb={lb} [{OpisBlokady(lb)}] widok=„{o.WidokBlokady}” grot={o.GrotBlokady?.ToString() ?? "-"} miga={o.MigaBlokada} → SUK dir={bi.Dir} req={bi.Req?.EndIdx.ToString() ?? "-"} pwl={bi.Pwl[e]} ko={bi.KoReady[e]} czeka={bi.AwaitEnd?.ToString() ?? "-"} typ={b.Type}";
            if (odb.Srk == null && dzBlokady.GetValueOrDefault(b.Id) != opisDz) { dzBlokady[b.Id] = opisDz; SimRailOdbiornik.LogModa("blokada " + opisDz); }
        }
    }

    readonly Dictionary<string, string> grotBlokady = new(StringComparer.Ordinal);

    /// <summary>Nazwa blokady gry, której stanu pulpit oczekuje dla szlaku (do opisu braku danych).</summary>
    string BlokadaGryOczekiwana(BlockDef b)
    {
        if (blokadaGry.TryGetValue(b.Id, out var n)) return n;
        if (doSimRail.GetValueOrDefault(b.Id)?.FirstOrDefault() is { } m) return m;
        foreach (var en in b.Ends)
            if (en.EntrySig != null && doSimRail.TryGetValue(en.EntrySig, out var sygn) && sygn.Count > 0) return sygn[0] + "bl";
        return null;
    }

    /// <summary>
    /// Blokada typu C z gry – koniec 0 to ta stacja. HIPOTEZY do sprawdzenia na żywej grze (Łazy, tory 4 i 6):
    /// Pwl – „DepartureSignal” (sygnał zezwalający na wyjazd, do bloku początkowego); dKo – „ArrivalConfirmedManually”;
    /// Ko możliwy – „TrainArrivalConfirmed”; wykorzystany kierunek (blok początkowy zablokowany, czeka na Ko) – strzałka w grze
    /// czerwona w całości (Ie-104 § 8 pkt 19: czerwony / czerwony), „TrainOnRoute” albo jedna z dwóch flag wyżej.
    /// Gra sama decyduje o poleceniach – te meldunki służą tylko do zobrazowania.
    /// </summary>
    static void PolsamoczynnaZGry(BlockDef b, BlockInd bi, int lb, int outw, int e = 0)
    {
        bi.Pwl[e] = (lb & LbDepartureSignal) != 0;
        bi.DKo[e] = (lb & LbArrivalConfirmedManually) != 0;
        bi.KoReady[e] = (lb & LbTrainArrivalConfirmed) != 0;
        bool czerwona = bi.GrotGry == "e50000" && bi.TrzonGry == "e50000";
        if (bi.KoReady[e] || bi.DKo[e]) bi.AwaitEnd = e;
        else if (czerwona || (lb & LbTrainOnRoute) != 0) bi.AwaitEnd = bi.Dir == outw ? (b.Ends.Count > 1 ? 1 - e : -1) : bi.Dir == -outw ? e : null;
        else bi.AwaitEnd = null;
    }

    static string OpisBlokady(int lb)
    {
        if (lb == 0) return "stan zasadniczy";
        var n = new List<string>();
        void F(int bit, string t) { if ((lb & bit) != 0) n.Add(t); }
        F(LbDepartureApproved, "kierunek WYJAZD"); F(LbArrivalApproved, "kierunek PRZYJAZD"); F(LbDepartureRequest, "nasze żądanie kierunku");
        F(LbArrivalRequest, "żądanie kierunku od sąsiada"); F(LbDepartureSignal, "sygnał wyjazdowy"); F(LbTrainOnRoute, "pociąg na szlaku");
        F(LbReleasing, "zwalnianie kierunku"); F(LbChanging, "zmiana kierunku"); F(LbPermissionGranted, "pozwolenie udzielone"); F(LbBroken, "USZKODZENIE");
        F(LbArrivalConfirmedManually, "przyjazd potwierdzony ręcznie (dKo?)"); F(LbArrivalSignal, "sygnał wjazdowy"); F(LbTrainArrivalConfirmed, "przyjazd pociągu stwierdzony (Ko?)");
        F(LbNeighbourDepartureSignal, "sygnał wyjazdowy u sąsiada"); F(LbNeighbourArrivalSignal, "sygnał wjazdowy u sąsiada"); F(LbMoreBlocksOccupied, "zajęte odstępy");
        F(LbIncomingBlockOccupied, "zajęty odstęp przed stacją"); F(LbOneBlockZeroed, "odstęp wyzerowany"); F(LbReadyToTrainDeparture, "gotowa do wyprawienia pociągu");
        return n.Count > 0 ? string.Join(", ", n) + $" ({lb})" : $"stan {lb}";
    }

    // ------------------------------------------------------------------ przejazdy z gry

    /// <summary>Przejazd z rysunku (nazwa = kilometr, np. „103.742”) ↔ przejazd w grze („l1_103.742_a”): najbliższy kilometr (≤ 0,5 km).</summary>
    string PrzejazdGry(CrossingDef c, List<SimRailOdbiornik.Obiekt> przejazdy)
    {
        if (c.Name == null) return null;
        if (przejazdGry.TryGetValue(c.Name, out var n)) return n;
        // jawna nazwa z układu (plan przejazdów P1) – bez zgadywania po kilometrze
        if (!string.IsNullOrEmpty(c.Game) && przejazdy.FirstOrDefault(o => string.Equals(o.Nazwa, c.Game, StringComparison.OrdinalIgnoreCase)) is { } jawny)
            return przejazdGry[c.Name] = jawny.Nazwa;
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        if (!double.TryParse(c.Name.Replace(',', '.'), System.Globalization.NumberStyles.Float, ci, out var km)) return null;
        static double Km(string nazwa, IFormatProvider ci)
        {
            var m = System.Text.RegularExpressions.Regex.Match(nazwa, @"(\d+\.\d+)");
            return m.Success ? double.Parse(m.Value, ci) : double.NaN;
        }
        var best = przejazdy.Select(o => (o.Nazwa, d: Math.Abs(Km(o.Nazwa, ci) - km))).Where(x => x.d <= 0.5).OrderBy(x => x.d).FirstOrDefault();
        if (best.Nazwa != null) przejazdGry[c.Name] = best.Nazwa;
        return best.Nazwa;
    }

    void PrzejazdyZGry(Indication I, List<SimRailOdbiornik.Obiekt> obiekty)
    {
        // stan liczbowy (Pz > 0) albo – mod ≥ 0.9.3 – sam podgląd barw symbolu przejazdu w grze (stan „nieznany”, polecenia dostępne)
        var przejazdy = obiekty.Where(o => o.Pz > 0 || o.WidokPrzejazdu.Length > 0).ToList();
        if (przejazdy.Count == 0) return;
        foreach (var c in L.Crossings)
        {
            var ng = PrzejazdGry(c, przejazdy); if (ng == null) continue;
            var o = przejazdy.FirstOrDefault(x => string.Equals(x.Nazwa, ng, StringComparison.OrdinalIgnoreCase)); if (o == null) continue;
            int pz = o.Pz;
            if (pz <= 0)
            {
                I.Crossings[c.Name] = new CrossInd { Stan = "nieznany", Info = $"gra {ng}: {o.WidokPrzejazdu}" };
                if (widokPrzejazdu.TryGetValue(c.Name, out var pw) && pw != o.WidokPrzejazdu) Zdarz("Zdarzenie", "przejazd " + c.Name, $"przejazd (gra) – symbol: {o.WidokPrzejazdu}");
                widokPrzejazdu[c.Name] = o.WidokPrzejazdu;
                continue;
            }
            string stan = (pz & CsBroken) != 0 ? "uszkodzony"
                        : (pz & CsSwitch) != 0 ? ((pz & CsClose) != 0 ? "otwieranie" : "zamykanie")
                        : (pz & (CsClose | CsHold)) != 0 ? "zamkniety"
                        : (pz & CsOpen) != 0 ? "otwarty" : null;
            var ind = new CrossInd { Stan = stan, Info = $"gra {ng}: {OpisPrzejazdu(pz)}" };
            SzczegolyZGry(ind, o);
            I.Crossings[c.Name] = ind;
            if (stanPrzejazdu.TryGetValue(c.Name, out var poprz) && poprz != pz) Zdarz("Zdarzenie", "przejazd " + c.Name, $"przejazd (gra): {OpisPrzejazdu(pz)}");
            stanPrzejazdu[c.Name] = pz;
        }
    }
    readonly Dictionary<string, int> stanPrzejazdu = new(StringComparer.Ordinal);
    readonly Dictionary<string, string> widokPrzejazdu = new(StringComparer.Ordinal);

    /// <summary>
    /// Plan przejazdów P2: szczegóły z moda ≥ 0.12 („pzd”) i z nazwy obiektu gry. Gra (P0, 2026-11-21) w stanie ogólnym nie ustawia
    /// Switch – ruch rogatek widać tylko w stanach rogatek wjazdowych / wyjazdowych, więc „zamykanie / otwieranie” liczy się stąd.
    /// </summary>
    /// <remarks>Powtarzacz (UZK) to osobny program (Lcs.Powtarzacz, decyzja właściciela 2026-11-22) – tu tylko barwy symbolu.</remarks>
    static void SzczegolyZGry(CrossInd ind, SimRailOdbiornik.Obiekt o)
    {
        if (string.IsNullOrEmpty(o.SzczegolyPrzejazdu)) return;
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var para in o.SzczegolyPrzejazdu.Split(';'))
        {
            var i = para.IndexOf('='); if (i > 0) d[para[..i]] = para[(i + 1)..];
        }
        int N(string k) => d.TryGetValue(k, out var v) && int.TryParse(v, out var x) ? x : -1;
        bool T(string k) => d.TryGetValue(k, out var v) && v == "1";
        static string Rog(int s) => s <= 0 ? null : (s & CsBroken) != 0 ? "uszkodzony" : (s & CsSwitch) != 0 ? "w ruchu" : (s & (CsClose | CsHold)) != 0 ? "zamkniety" : (s & CsOpen) != 0 ? "otwarty" : null;
        int s = N("s"), wj = N("wj"), wy = N("wy");
        ind.RogWj = Rog(wj); ind.RogWy = Rog(wy);
        ind.Ostrzeganie = s > 0 && (s & (CsClose | CsSwitch)) != 0;
        ind.Utwierdzony = T("c");
        static bool Ma(int st, int bit) => st > 0 && (st & bit) != 0;
        if (ind.Stan == "uszkodzony") { }
        else if (Ma(s, CsBroken) || Ma(wj, CsBroken) || Ma(wy, CsBroken)) ind.Stan = "uszkodzony";
        // ruch rogatek: przy zamykaniu stan ogólny już „Close”, przy otwieraniu już „Open”
        else if (Ma(wj, CsSwitch) || Ma(wy, CsSwitch)) ind.Stan = ind.Stan == "zamkniety" ? "zamykanie" : "otwieranie";
        // sygnały zamknięte, rogatki jeszcze otwarte – czas ostrzegania przed opuszczeniem rogatek
        else if (ind.Stan == "zamkniety" && ind.RogWj == "otwarty" && ind.RogWy == "otwarty") ind.Stan = "zamykanie";
        ind.Info += $"; sygnały {Rog(s) ?? "?"}, rogatki wj {ind.RogWj ?? "?"} / wy {ind.RogWy ?? "?"}"
                  + (ind.Utwierdzony ? ", utwierdzony w przebiegu" : "");
    }

    static string OpisPrzejazdu(int pz)
    {
        var n = new List<string>();
        void F(int bit, string t) { if ((pz & bit) != 0) n.Add(t); }
        F(CsOpen, "otwarty"); F(CsSwitch, "przestawianie rogatek"); F(CsClose, "zamknięty"); F(CsHold, "podtrzymanie zamknięcia"); F(CsBroken, "USZKODZENIE"); F(CsUnknown, "stan nieznany");
        return n.Count > 0 ? string.Join(", ", n) + $" ({pz})" : $"stan {pz}";
    }


    /// <summary>
    /// Nazwa SimRail dla obiektu SUK. Jeden identyfikator SUK może mieć kilka nazw z gry (np. zwrotnica 59 i tarcza 59 → „KO:59”
    /// w różnych słownikach układu) – wybór wg rodzaju obiektu ze stanów gry, a bez stanów wg przedrostka (zwrotnice „z…”).
    /// </summary>
    // ------------------------------------------------------------------ katalog przebiegów gry
    /// <summary>Przebiegi dopisane z katalogu gry: Id RouteDef → nazwy gry (początek, koniec, zwrotnice „z1985=Plus”) do wysłania bez tłumaczenia.</summary>
    readonly Dictionary<string, (string Start, string Koniec, List<string> Zw, string Wariant)> zKatalogu = new(StringComparer.Ordinal);
    /// <summary>Przebieg tablicy SUK zgodny z wariantem gry (te same położenia zwrotnic) → klucz w <see cref="zKatalogu"/>; przebiegi SUK nie mają Id.</summary>
    readonly Dictionary<RouteDef, string> dopasowane = new(ReferenceEqualityComparer.Instance);
    /// <summary>Wariant gry przebiegu (dopisany z katalogu albo przebieg SUK dopasowany do katalogu) – nazwy gry i id wariantu SRK.</summary>
    bool WariantGry(RouteDef rd, out (string Start, string Koniec, List<string> Zw, string Wariant) pg)
    {
        pg = default;
        if (rd == null) return false;
        return zKatalogu.TryGetValue(rd.Id ?? "", out pg) || dopasowane.TryGetValue(rd, out var k) && zKatalogu.TryGetValue(k, out pg);
    }
    DateTime katalogProba; bool katalogGotowy; volatile bool katalogTrwa;
    /// <summary>Serwer SRK: wersja tablicy przebiegów SRK wczytana do <see cref="RouteTable"/> (−1 – jeszcze żadna).</summary>
    int wersjaScalona = -1;

    /// <summary>
    /// Tablica przebiegów pulpitu zdalnego uzupełniana z katalogu gry (mod: „RouteCatalog”). Tablica z zobrazowania (Simulator)
    /// bywa niepełna – odtworzona topologia gubi połączenia; gra jest źródłem prawdy, więc przebieg, który gra ma, a SUK nie,
    /// dopisujemy. Próba co 15 s do skutku (katalog jest dopiero, gdy pulpit gry pobierze przebiegi posterunku).
    /// </summary>
    void PobierzKatalog()
    {
        var srk = odb.Srk;
        if (katalogTrwa) return;
        // SRK: tablica przebiegów z danych stacji – wczytywana ponownie przy każdej nowej wersji (np. po ponownym połączeniu)
        if (srk != null) { if (srk.WersjaKatalogu == wersjaScalona || (DateTime.Now - katalogProba).TotalSeconds < 3) return; }
        // pulpit Domino: mod nie ma katalogu przebiegów (Domino go nie pobiera) – nie pytamy co 15 s, tablica z danych SRK (KatalogDominoZSrk)
        else if (katalogGotowy || posterunkiUkladu.Domino || (DateTime.Now - katalogProba).TotalSeconds < 15) return;
        katalogProba = DateTime.Now; katalogTrwa = true;
        int wersja = srk?.WersjaKatalogu ?? 0;
        Task.Run(() =>
        {
            try
            {
                var (ok, msg) = odb.WyslijKatalogPrzebiegow();
                if (!ok || !File.Exists(msg)) return;
                var tekst = File.ReadAllText(msg);
                ui.BeginInvoke(() =>
                {
                    try { ScalKatalog(tekst, msg); if (srk != null) wersjaScalona = wersja; }
                    catch (Exception ex) { Zdarz("Zdarzenie", "", "Katalog przebiegów gry – błąd: " + ex.Message); }
                });
            }
            catch { }
            finally { katalogTrwa = false; }
        });
    }

    /// <summary>
    /// Pulpit Domino: semafor nie podaje bitów przebiegu (RouteState) – przebieg nastawiony z SUK trzyma się, dopóki gra utwierdza
    /// tor za semaforem (<see cref="Kotwice"/>). Bez tego po 30 s znikał wpis przebiegu (ZD, koniec), a droga traciła kotwicę
    /// i migała na pulpicie (Łazy Łc Z → S6, 2026-12-11: iz612/613, iz650/651, iz652 utwierdzone, semafor Z bez przebiegu).
    /// </summary>
    void DominoPrzebiegiZSuk(Indication I, Dictionary<string, (string Typ, bool Czasowe)> wPrzebiegu)
    {
        foreach (var (sg, z) in nastawioneZSuk.ToList())
        {
            if (wPrzebiegu.ContainsKey(sg) || !L.Signals.TryGetValue(sg, out var sd)) continue;
            if (Kotwice(I, sd).Any()) { wPrzebiegu[sg] = (z.Typ, false); nastawioneZSuk[sg] = z with { Od = I.T }; }
        }
    }

    /// <summary>
    /// Pulpit Domino: gra nie podaje bitów nastawiania przebiegu (RouteState), więc nie ma zaznaczania (Ie-104 § 8 pkt 1 ust. 2 lit. m).
    /// Przebieg z tablicy wysłany z SUK – od polecenia (także w czasie układania zwrotnic) do utwierdzenia w grze, najdłużej 30 s
    /// od wysłania – zaznaczana jest droga wysłanego wariantu: zielone linie wokół toru (pociągowy), żółte (manewrowy).
    /// </summary>
    void DominoZaznaczanie(Indication I, Dictionary<string, (string Typ, bool Czasowe)> wPrzebiegu)
    {
        var wpisy = new List<(string Sg, RouteDef Rd, string Typ)>();
        if (dominoCzeka is { Rd: not null } cz) wpisy.Add((cz.Start.Name, cz.Rd, cz.Rodzaj));
        foreach (var (sg, z) in nastawioneZSuk)
        {
            // utwierdzony w grze – zaznaczanie skończone; po przejeździe i zwolnieniu nie wraca (uwaga właściciela 2026-12-15: „zostaje”)
            if (wPrzebiegu.ContainsKey(sg)) { utwierdzoneZSuk.Add(sg); continue; }
            if (z.Rd != null && !utwierdzoneZSuk.Contains(sg) && I.T - z.Od < 30 && !wpisy.Any(w => w.Sg == sg)) wpisy.Add((sg, z.Rd, z.Typ));
        }
        if (wpisy.Count == 0) return;
        var tory = I.Routes.TryGetValue(ZnaczenieKlucz, out var r0) ? r0.Edges.ToHashSet(StringComparer.Ordinal) : new HashSet<string>(StringComparer.Ordinal);
        foreach (var (sg, rd, typ) in wpisy)
        {
            if (!drogiWariantow.TryGetValue(rd, out var dw)) continue;
            if (I.Sigs.TryGetValue(sg, out var g)) g.Setting = true;
            foreach (var e in dw.Droga.Edges)
            {
                if (L.Edges[e].Sec is not string sec || !I.Secs.TryGetValue(sec, out var s) || s.Lock != null) continue;
                s.Mark ??= typ == "M" ? "M" : "P";
                tory.Add(e);
            }
        }
        if (tory.Count > 0) I.Routes[ZnaczenieKlucz] = new RouteInd { Start = "", End = "", Type = "P", State = "setting", Edges = tory.ToList() };
    }

    /// <summary>Układ jest nakładką na pulpit Domino gry (edytor zobrazowania, zakładka Gra – „pulpit gry: Domino”).</summary>
    public bool Domino => posterunkiUkladu.Domino;

    /// <summary>Sygnalizator SUK ma obiekt gry w mapie (Domino: początek / koniec przebiegu to przycisk tego semafora).</summary>
    public bool SygnalWGrze(string id) => id != null && L.Signals.ContainsKey(id) && NazwaGry(id, "sygnalizator") != null;

    /// <summary>
    /// Pulpit Domino: tablica przebiegów z zapisanych danych stacji SRK posterunków układu
    /// (<c>%LOCALAPPDATA%\SUK\LcsWidzew\srk_stacje\&lt;posterunek&gt;.yaml</c> – zapisuje je połączenie z serwerem SRK gry).
    /// Mod na Domino nie poda katalogu przebiegów, więc to jedyne źródło wariantów gry. False – brak danych.
    /// </summary>
    bool KatalogDominoZSrk()
    {
        if (posterunkiUkladu.Posterunki.Count == 0) return false;
        try
        {
            var w = WariantGryDane.WczytajSrk(posterunkiUkladu.Posterunki);
            if (w.Count == 0) return false;
            var przebiegi = w.Select(p => new Dictionary<string, object>
            {
                ["id"] = p.Id, ["typ"] = p.Typ, ["start"] = p.Start, ["koniec"] = p.Koniec, ["posterunek"] = p.Posterunek, ["domyslny"] = p.Domyslny,
                ["zw"] = p.Zw, ["obwody"] = p.Obwody, ["elementy"] = p.Elementy, ["ochronna"] = p.Ochronna, ["boczna"] = p.Boczna,
                ["dlugosc"] = Math.Round(p.Dlugosc, 1), ["predkosc"] = p.Predkosc,
            }).ToList();
            var json = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object> { ["v"] = 1, ["zrodlo"] = "dane stacji SRK (pulpit Domino)", ["przebiegi"] = przebiegi },
                new System.Text.Json.JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
            ScalKatalog(json, KatalogZapamietany() ?? Path.Combine(WariantGryDane.KatalogSrk, "domino.przebiegi_gry.json"));
            Zdarz("Zdarzenie", "", $"Pulpit Domino: tablica przebiegów z zapisanych danych stacji SRK ({string.Join(", ", posterunkiUkladu.Posterunki)}) – {w.Count} wariantów; " +
                                   "poza tablicą przebieg z samego początku i końca (drogę wybiera gra)");
            return true;
        }
        catch (Exception ex) { Zdarz("Zdarzenie", "", "Pulpit Domino: tablica przebiegów z danych SRK – błąd: " + ex.Message); return false; }
    }

    /// <summary>Plik zapamiętanego katalogu przebiegów gry obok układu: „koluszki_zob.json” → „koluszki_zob.przebiegi_gry.json”.</summary>
    string KatalogZapamietany() => string.IsNullOrEmpty(uklad.SourcePath) ? null : Path.ChangeExtension(uklad.SourcePath, null) + ".przebiegi_gry.json";

    /// <summary>
    /// Szlak, na który wyprowadza droga od semafora <paramref name="start"/> (w kierunku jego obowiązywania) przy położeniach zwrotnic
    /// <paramref name="sw"/> – (szlak, węzeł granicy). Zwrotnica „na ostrze” bez położenia w <paramref name="sw"/> – obie gałęzie;
    /// wynik tylko, gdy wszystkie drogi kończą się na tym samym szlaku. Semafory po drodze nie przerywają drogi (koniec „…kps” jest za nimi).
    /// </summary>
    public static (string Blok, string Wezel)? SzlakZDrogi(Station L, string start, List<(string Num, string Pos)> sw)
    {
        if (!L.Signals.TryGetValue(start, out var sd) || sd.Node == null || !L.Nodes.ContainsKey(sd.Node)) return null;
        int dir = sd.Dir;
        var pol = sw.GroupBy(x => x.Num).ToDictionary(g => g.Key, g => g.First().Pos);
        var wyniki = new HashSet<(string, string)>(); int kroki = 0;
        void Idz(string nid, string from, int glebokosc)
        {
            if (glebokosc > 300 || ++kroki > 5000 || wyniki.Count > 1) return;
            var n = L.Nodes[nid]; var dalej = new List<string>();
            if (n.Switch != null && L.Switches.TryGetValue(n.Switch, out var zw))
            {
                if (zw.TipDir == dir) { if (from != zw.Tip) dalej.Add(zw.Tip); }
                else if (pol.TryGetValue(zw.Num, out var p)) dalej.Add(p == "+" ? zw.Plus : zw.Minus);
                else { dalej.Add(zw.Plus); dalej.Add(zw.Minus); }
            }
            else
            {
                dalej.AddRange(n.Edges.Where(e => e != from && L.Edges.ContainsKey(e) && L.EdgeDir(e, nid) == dir));
                if (dalej.Count > 1 && from != null && n.Edges.Count > 3 && L.Straight(nid, from, dalej) is string st) dalej = new() { st };
            }
            foreach (var eid in dalej)
            {
                if (eid == null || !L.Edges.TryGetValue(eid, out var ed) || ed.Dismantled) continue;
                var nn = L.Other(eid, nid);
                if (L.Boundaries.TryGetValue(nn, out var sz)) { wyniki.Add((sz, nn)); continue; }
                if (L.TrackEnds.ContainsKey(nn) || L.FarEnds.ContainsKey(nn)) continue;
                Idz(nn, eid, glebokosc + 1);
            }
        }
        Idz(sd.Node, null, 0);
        return wyniki.Count == 1 ? wyniki.First() : null;
    }

    void ScalKatalog(string json, string plik, bool zPamieci = false)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        bool srk = odb.Srk != null;
        // ponowne scalenie (świeży katalog po zapamiętanym, nowa wersja danych SRK): bez podwójnych przebiegów „gra:”
        // mod i SRK – ta sama zasada (2026-12-08): tablica SUK + brakujące z gry, bez wariantów SUK, których gra nie zna
        foreach (var lista in RouteTable.Values) lista.RemoveAll(r => (r.Id ?? "").StartsWith("gra:"));
        zKatalogu.Clear(); dopasowane.Clear();
        var kolejnoscGry = new Dictionary<string, int>(StringComparer.Ordinal); int nrGry = 0;
        var domyslne = new HashSet<string>(StringComparer.Ordinal);
        if (!srk && !zPamieci && KatalogZapamietany() is string kz)
            try { File.WriteAllText(kz, json); } catch { }
        var k = doc.RootElement;
        var aliasy = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        if (k.TryGetProperty("aliasy", out var al))
            foreach (var p in al.EnumerateObject()) aliasy[p.Name] = p.Value.EnumerateArray().Select(x => x.GetString()).Where(x => x != null).ToList();
        string Suk(string n)
        {
            if (string.IsNullOrEmpty(n)) return null;
            if (SukJeden(n) is string id) return id;
            foreach (var a in aliasy.GetValueOrDefault(n) ?? new()) if (SukJeden(a) is string ida) return ida;
            return null;
        }
        int wszystkie = 0, dodane = 0; var bezMapy = new SortedSet<string>(StringComparer.Ordinal); var raport = new List<string>();
        var wariantyGry = new Dictionary<(string, string, string), HashSet<string>>(); var niepelne = new HashSet<(string, string, string)>();
        static string Kanon(IEnumerable<(string Num, string Pos)> sw) => string.Join(" ", sw.Select(q => q.Num + q.Pos).OrderBy(x => x, StringComparer.Ordinal));
        var nowe = new List<RouteDef>();
        // drogi wariantów (PLAN_DROGA_PRZEBIEGU.md, D3): katalog SRK podaje obwody wariantu; katalog moda – uzupełniany z zapisanych
        // danych stacji SRK; każdy wariant kładziony na rysunek raz (DrogaPrzebiegu) i sprawdzany z obwodami gry
        var warianty = k.GetProperty("przebiegi").EnumerateArray().Select(WariantGryDane.Z).ToList();
        int uzupelnione = srk ? 0 : WariantGryDane.UzupelnijZSrk(warianty, posterunkiUkladu.Posterunki);
        var obwodyGry = warianty.SelectMany(w => w.Obwody.Concat(w.Ochronna)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Func<string, bool> czyObwod = obwodyGry.Count > 0 ? obwodyGry.Contains : null;
        IEnumerable<string> Gry(string id) => id != null && doSimRail.TryGetValue(id, out var l) ? l : Enumerable.Empty<string>();
        drogiWariantow.Clear();
        var drogiRaport = new List<DrogaWariantu>();
        // pary (początek, rodzaj, koniec, zwrotnice) z wariantem zgodnym z grą – przebieg SUK dostaje ten wariant, a nie niezgodny bliźniak
        var zgodnePary = new HashSet<(string, string, string, string)>();
        var polozone = new List<(WariantGryDane W, DrogaWariantu D)>();
        foreach (var w in warianty)
        {
            var s0 = Suk(w.Start); if (s0 == null || !L.Signals.ContainsKey(s0)) continue;   // inny posterunek albo semafor bez mapy
            var dw = DrogaPrzebiegu.Poloz(L, w, Suk, Gry, s0, czyObwod);
            polozone.Add((w, dw));
            if (dw.Status == "zgodny") zgodnePary.Add((s0, w.Typ, dw.End, Kanon(dw.Sw)));
        }
        foreach (var (w, dw0) in polozone)
        {
            var gStart = w.Start; var gKoniec = w.Koniec; var typ = w.Typ;
            var s = dw0.Start;
            wszystkie++;
            drogiRaport.Add(dw0);
            var zwGry = w.Zw;
            var sw = dw0.Sw; bool pelne = dw0.ZwPelne;
            if (dw0.End == null) { bezMapy.Add($"{typ} {Station.Lbl(s)} → {gKoniec} (koniec bez semafora ani szlaku w mapie)"); continue; }
            string e = dw0.End, rodzajKonca = dw0.EndKind, wezel = dw0.EndNode;
            // warianty gry tej pary (położenia zwrotnic) – do odrzucenia wariantów SUK, których gra nie zna; para ze zwrotnicą bez mapy – bez odrzucania
            var kan = Kanon(sw);
            if (!wariantyGry.TryGetValue((s, typ, e), out var wg)) wariantyGry[(s, typ, e)] = wg = new(StringComparer.Ordinal);
            wg.Add(kan);
            if (!pelne || zwGry.Any(z => !z.Contains('='))) niepelne.Add((s, typ, e));
            bool domyslnyGry = w.Domyslny;
            bool blizniakZgodny = dw0.Status != "zgodny" && zgodnePary.Contains((s, typ, e, kan));
            int nrTego = nrGry++;
            // ten semafor na każdym obrazie pulpitu („X~2” – ten sam obiekt gry)
            foreach (var st in L.Signals.Keys.Where(x => x == s || Baza(x) == s).ToList())
            {
                var dw = st == s ? dw0 : DrogaPrzebiegu.Poloz(L, w, Suk, Gry, st, czyObwod);
                var lista = RouteTable.GetValueOrDefault(st);
                var klucz = $"gra:{w.Id}:{st}";
                // przebieg SUK z tymi samymi położeniami zwrotnic – zostaje (z zależnościami SUK), do gry idzie jako ten wariant gry;
                // dwa warianty gry o tych samych zwrotnicach na rysunku – przebieg SUK bierze ten zgodny z obwodami gry (A4)
                var suk = blizniakZgodny ? null : lista?.FirstOrDefault(x => !(x.Id ?? "").StartsWith("gra:") && x.Type == typ && x.End == e && Kanon(x.Sw) == kan && !dopasowane.ContainsKey(x));
                if (suk != null)
                {
                    dopasowane[suk] = klucz;
                    zKatalogu[klucz] = (gStart, gKoniec, zwGry, srk ? w.Id : null);
                    kolejnoscGry[klucz] = nrTego;
                    if (domyslnyGry) domyslne.Add(klucz);
                    if (dw.Polozony) drogiWariantow[suk] = dw;
                    continue;
                }
                // ten sam przebieg już jest (gra podaje go kilka razy); SRK – każdy wariant tablicy osobno (rozróżnia je id, nie tylko zwrotnice)
                if (!srk && lista != null && lista.Any(x => x.Type == typ && x.End == e && Kanon(x.Sw) == kan)) continue;
                if (lista == null) RouteTable[st] = lista = new();
                var rd = new RouteDef
                {
                    Id = klucz, Start = st, End = e, EndKind = rodzajKonca, Type = typ, EndNode = dw.EndNode ?? wezel, Sw = sw,
                    Minus = sw.Count(x => x.Item2 == "-"), Variant = lista.Count(x => x.Type == typ && x.End == e),
                };
                // droga wariantu na rysunku: tory, odcinki, wykolejnice, ochrona boczna (jak KZ), droga ochronna z gry, prędkość z gry
                if (dw.Polozony) { UzupelnijDroge(rd, dw); drogiWariantow[rd] = dw; }
                lista.Add(rd); nowe.Add(rd);
                zKatalogu[rd.Id] = (gStart, gKoniec, zwGry, srk ? w.Id : null);
                kolejnoscGry[rd.Id] = nrTego;
                if (domyslnyGry) domyslne.Add(rd.Id);
                if (st == s) { dodane++; raport.Add($"{typ} {Station.Lbl(s)} → {Station.Lbl(e)}  [{string.Join(" ", zwGry)}]{(pelne ? "" : " (część zwrotnic bez mapy)")}{(dw.Polozony ? "" : " – bez drogi: " + dw.Opis)}"); }
            }
        }
        // warianty SUK, których gra nie ma (para jest w grze, położenia zwrotnic inne) – gra by je odrzuciła; z tablicy pulpitu zdalnego znikają
        int usuniete = 0;
        foreach (var (st, lista) in RouteTable)
            usuniete += lista.RemoveAll(r =>
            {
                if ((r.Id ?? "").StartsWith("gra:") || dopasowane.ContainsKey(r)) return false;
                var key = (Baza(st), r.Type, r.End);
                if (!wariantyGry.TryGetValue(key, out var wg) || niepelne.Contains(key) || wg.Contains(Kanon(r.Sw))) return false;
                raport.Add($"usunięty (gra nie ma tego wariantu): {r.Type} {Station.Lbl(st)} → {Station.Lbl(r.End)}  [{r.SwText}]");
                return true;
            });
        // numery wariantów (mod i SRK tak samo, 2026-12-08): wariant zasadniczy gry (Route.Default; mod ≥ 0.12.10 „domyslny”) pierwszy,
        // potem kolejność tablicy gry; para bez znanego zasadniczego (starszy mod) – reguła SUK: najmniej zwrotnic na „−”, potem najkrótszy
        string KluczGry(RouteDef r) => (r.Id ?? "").StartsWith("gra:") ? r.Id : dopasowane.GetValueOrDefault(r);
        foreach (var lista in RouteTable.Values)
        {
            foreach (var g in lista.GroupBy(r => (r.Type, r.End)).Where(g => g.Any(r => KluczGry(r) != null)))
            {
                int v = 0;
                var regulaSuk = g.OrderBy(r => r.Minus).ThenBy(r => r.Sw.Count).ThenBy(r => Kanon(r.Sw), StringComparer.Ordinal);
                var kolej = g.Any(r => KluczGry(r) is string kg && domyslne.Contains(kg))
                    ? g.OrderBy(r => KluczGry(r) is string kg && domyslne.Contains(kg) ? 0 : 1)
                       .ThenBy(r => KluczGry(r) is string kg2 && kolejnoscGry.TryGetValue(kg2, out var n) ? n : int.MaxValue)
                       .ThenBy(r => r.Minus).ThenBy(r => r.Sw.Count).ThenBy(r => Kanon(r.Sw), StringComparer.Ordinal)
                    : regulaSuk;
                foreach (var r in kolej.ToList()) r.Variant = v++;
            }
            var uporz = lista.OrderBy(r => r.Type).ThenBy(r => r.End, StringComparer.Ordinal).ThenBy(r => r.Variant).ToList();
            lista.Clear(); lista.AddRange(uporz);
        }
        if (usuniete > 0) Zdarz("Zdarzenie", "", $"Katalog przebiegów gry: {usuniete} wariantów SUK, których gra nie ma, usunięto z tablicy pulpitu");
        if (zPamieci)
        {
            // świeży katalog z gry i tak zostanie pobrany (katalogGotowy bez zmian) – tu tylko meldunek
            Zdarz("Zdarzenie", "", $"Zapamiętany katalog przebiegów gry ({File.GetLastWriteTime(plik):yyyy-MM-dd HH:mm}): dopisano {dodane} przebiegów; świeży katalog – po połączeniu z grą");
            return;
        }
        ZapiszRaportDrog(drogiRaport, uzupelnione);
        katalogGotowy = true;
        try
        {
            File.WriteAllLines(Path.ChangeExtension(plik, ".dodane.txt"),
                new[] { $"Katalog gry: {wszystkie} przebiegów od semaforów tego pulpitu; dopisano do tablicy SUK {dodane} brakujących.", "" }
                .Concat(raport.OrderBy(x => x, StringComparer.Ordinal)).Append("").Append("Pominięte:").Concat(bezMapy));
        }
        catch { }
        Zdarz("Zdarzenie", "", $"Drogi przebiegów gry: zgodne z grą {drogiRaport.Count(d => d.Status == "zgodny")} z {drogiRaport.Count}, niezgodne {drogiRaport.Count(d => d.Status == "niezgodny")}, " +
                               $"niekładalne {drogiRaport.Count(d => d.Status == "niekładalny")}, bez obwodów {drogiRaport.Count(d => d.Status == "bez obwodów")} – raport: {PlikRaportuDrog()}");
        Zdarz("Zdarzenie", "", $"Katalog przebiegów gry{(srk ? " (SRK)" : "")}: {wszystkie} przebiegów, {dopasowane.Count} zgodnych z tablicą SUK, dopisano {dodane} brakujących, zasadniczych z gry {domyslne.Count}" +
                               (bezMapy.Count > 0 ? $", pominięto {bezMapy.Count} (koniec bez mapy)" : "") + $" – lista: {Path.ChangeExtension(plik, ".dodane.txt")}");
    }

    /// <summary>Symulator tablicy przebiegów SUK (do ochrony bocznej i prędkości przebiegów „gra:”).</summary>
    readonly Simulator simTablicy;
    /// <summary>Droga wariantu gry na rysunku (A2) dla przebiegu tablicy – dopisanego z katalogu albo przebiegu SUK dopasowanego do wariantu.</summary>
    readonly Dictionary<RouteDef, DrogaWariantu> drogiWariantow = new(ReferenceEqualityComparer.Instance);

    /// <summary>Przebieg „gra:” z drogą jak przebieg SUK: tory, odcinki, wykolejnice, ochrona boczna (reguła KZ), droga ochronna (z gry, inaczej
    /// pierwszy odcinek za semaforem końcowym), prędkość (z gry, inaczej z torów i zwrotnic).</summary>
    void UzupelnijDroge(RouteDef rd, DrogaWariantu dw)
    {
        rd.Edges = new List<string>(dw.Droga.Edges);
        rd.Secs = new List<string>(dw.Droga.Secs);
        rd.Ders = L.Derailers.Values.Where(d => rd.Secs.Contains(d.Sec)).Select(d => d.Name).ToList();
        bool tenSamRysunek = simTablicy != null && ReferenceEquals(simTablicy.L, L);
        if (tenSamRysunek) try { rd.Flank = simTablicy.Kz.FlankFor(rd); } catch { }
        rd.Overlap = dw.OchronnaSecs.FirstOrDefault();
        if (rd.Overlap == null && rd.Type == "P" && rd.EndKind == "sig" && tenSamRysunek && rd.EndNode != null && rd.Edges.Count > 0)
        {
            var nx = simTablicy.Forward(rd.EndNode, L.Signals[rd.Start].Dir, rd.Edges[^1]);
            if (nx.Count > 0) rd.Overlap = L.Edges[nx[0].Edge].Sec;
        }
        rd.VCalc = dw.W.Predkosc > 0 ? dw.W.Predkosc : tenSamRysunek ? simTablicy.Kz.RouteSpeed(rd) : 0;
    }

    string PlikRaportuDrog() => string.IsNullOrEmpty(uklad.SourcePath) ? Path.Combine(AppContext.BaseDirectory, "drogi_gry.txt") : Path.ChangeExtension(uklad.SourcePath, null) + ".drogi_gry.txt";

    /// <summary>Raport dróg wariantów gry (A5): liczby zgodnych, niezgodnych i niekładalnych, a dla każdego problemu – miejsce.</summary>
    void ZapiszRaportDrog(List<DrogaWariantu> drogi, int uzupelnione)
    {
        try
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Drogi przebiegów gry – {Path.GetFileName(uklad.SourcePath)}, {DateTime.Now:yyyy-MM-dd HH:mm}");
            if (uzupelnione > 0) sb.AppendLine($"Katalog moda: drogę {uzupelnione} wariantów uzupełniono z zapisanych danych stacji SRK");
            sb.AppendLine($"Wariantów od semaforów pulpitu: {drogi.Count}");
            foreach (var g in drogi.GroupBy(d => d.Status).OrderBy(g => g.Key)) sb.AppendLine($"  {g.Key}: {g.Count()}");
            foreach (var status in new[] { "niezgodny", "niekładalny", "bez obwodów" })
            {
                sb.AppendLine(); sb.AppendLine($"=== {status} ===");
                foreach (var d in drogi.Where(d => d.Status == status).OrderBy(d => d.W.Start).ThenBy(d => d.W.Koniec))
                    sb.AppendLine($"{d.W.Typ} {d.W.Start} → {d.W.Koniec} [{string.Join(" ", d.W.Zw)}] id {d.W.Id}: {d.Opis}");
            }
            File.WriteAllText(PlikRaportuDrog(), sb.ToString());
        }
        catch { }
    }

    string NazwaGry(string id, string rodzaj)
    {
        if (!doSimRail.ContainsKey(id)) id = Baza(id);   // „X~2” – ten sam obiekt gry co X (drugi obraz)
        if (!doSimRail.TryGetValue(id, out var l) || l.Count == 0) return null;
        if (l.Count == 1) return l[0];
        var rodzaje = odb.Obiekty().ToDictionary(o => o.Nazwa, o => o.Rodzaj, StringComparer.OrdinalIgnoreCase);
        var r = l.FirstOrDefault(n => rodzaje.TryGetValue(n, out var rr) && rr == rodzaj);
        if (r != null) return r;
        // „z1991” i „z_GW_1” (LCS_CMK: GW:1 to zwrotnica z_GW_1 i tarcza GW_Tm1, Ps:2 – z_Ps_2 i Ps_Tm2)
        bool Zwr(string n) => n.StartsWith("z", StringComparison.OrdinalIgnoreCase) && n.Length > 1 && (char.IsDigit(n[1]) || n[1] == '_');
        return rodzaj == "zwrotnica" ? l.FirstOrDefault(Zwr) ?? l[0] : l.FirstOrDefault(n => !Zwr(n)) ?? l[0];
    }
    /// <summary>Ten sam obiekt gry na drugim obrazie pulpitu ma w SUK nazwę z „~2” (zob_do_suk.py) – baza bez przyrostka.</summary>
    static string Baza(string id) { var i = id?.IndexOf('~') ?? -1; return i > 0 ? id[..i] : id; }
    string RodzajSuk(string id) => L.Switches.ContainsKey(id) ? "zwrotnica" : L.Signals.ContainsKey(id) ? "sygnalizator"
                                 : L.Derailers.ContainsKey(id) ? "wykolejnica" : "odcinek";

    // ------------------------------------------------------------------ polecenia do gry

    static readonly Dictionary<string, string> NaGre = new()
    {
        ["PLUS"] = "Plus", ["MINUS"] = "Minus", ["STOP"] = "Stop", ["OSTOP"] = "RevokeStop", ["STOJ"] = "StopSignal",
        ["ZMK"] = "Close", ["OZMK"] = "RevokeClose",
    };

    /// <summary>
    /// Polecenia specjalne dwuetapowe (inicjacja i potwierdzenie – potwierdzenie wysyła mod po <see cref="ZwlokaSpecjalnego"/> s).
    /// Napisy historii w grze: PLUSBZ / MINBZ, KSR → KSRP, ZLO → ZLOP. Potwierdzenie BZ (PlusDespiteOccupiedCircuit) przyjęte
    /// z wyliczenia Order gry – bez podsłuchu pulpitu gry.
    /// </summary>
    static readonly Dictionary<string, (string Init, string Potw)> SpecjalneNaGre = new()
    {
        ["PLUSBZ"] = ("PlusDespiteOccupiedCircuitInit", "PlusDespiteOccupiedCircuit"),
        ["MINBZ"] = ("MinusDespiteOccupiedCircuitInit", "MinusDespiteOccupiedCircuit"),
        ["KSR"] = ("RemoveBrokenSwitchAlertInit", "RemoveBrokenSwitchAlertConfirm"),
        ["ZEROLO"] = ("AxleCounterResetInit", "AxleCounterResetConfirm"),
    };

    /// <summary>Gra przyjmuje potwierdzenie polecenia specjalnego nie wcześniej niż 5 s po inicjacji; mod wysyła je po tylu sekundach (ok. 5 s – polecenie właściciela 2026-12-16).</summary>
    const double ZwlokaSpecjalnego = 5.5;
    /// <summary>
    /// Czas od SZI / ZDP do czynnego wykonania na pulpicie: 5 s z Ie-104 § 11 ust. 13, liczone zegarem komputera (<see cref="zegarLok"/>).
    /// Dawniej „+ 5” liczone od zegara gry dawało po 4–5 s rzeczywistych (meldunek z czasem gry bywa spóźniony) i gra odrzucała wykonanie;
    /// 5,2 s rzeczywistych daje w zegarze gry (pełne sekundy) różnicę co najmniej 5 s.
    /// </summary>
    const double ZwlokaWykonania = 5.2;

    /// <summary>Polecenia przejazdu (spoza słownika poleceń LCS – tylko pulpit zdalny SimRail): ZAMK – zamknięcie, OTW – otwarcie.</summary>
    static readonly Dictionary<string, string> PrzejazdNaGre = new() { ["ZAMK"] = "CloseCrossing", ["OTW"] = "OpenCrossing", ["AZAMK"] = "EmergencyCloseCrossing" };

    // ------------------------------------------------------------------ pulpit LCS: obiekt z wyświetlanego obrazu
    // Przyciski pulpitu wysyłają sam napis obiektu („T SZ”). W LCS z kilku stacji ten sam napis jest na kilku stacjach
    // (semafor T w Górze Włodowskiej i w Psarach) – najpierw obiekt z posterunków wyświetlanego obrazu; na obrazie
    // poglądowym przy kilku stacjach polecenie jest odrzucane (wcześniej szło do pierwszej stacji układu).
    HashSet<string> postyStrony = new();
    /// <summary>
    /// Posterunek, którego obraz jest wyświetlany (nazwa strony = nazwa posterunku, np. „Gałkówek”, „Koluszki 1”). Strona obejmuje też
    /// posterunki sąsiadów (powtarzacze WJ / WY na obrazie Gałkówka: ŻP, KO, LW, ŁOŁ2) – „H” z obrazu Gałkówka trafiało w H Żakowic.
    /// </summary>
    string postStrony;
    string niejednoznaczne;

    T Wybierz<T>(IEnumerable<T> zbior, Func<T, string> post, Func<T, bool> pasuje, string ozn) where T : class
    {
        var l = zbior.Where(pasuje).ToList();
        if (l.Count <= 1) return l.FirstOrDefault();
        if (postStrony != null && l.FirstOrDefault(x => post(x) == postStrony) is { } glowny) return glowny;
        var naStronie = l.Where(x => postyStrony.Contains(post(x) ?? "")).ToList();
        if (naStronie.Select(x => post(x) ?? "").Distinct().Count() == 1) return naStronie[0];
        if (naStronie.Count > 1) l = naStronie;
        var posty = l.Select(x => post(x) ?? "").Distinct().ToList();
        if (posty.Count < 2) return l[0];
        niejednoznaczne = $"„{ozn}” jest na kilku stacjach ({string.Join(", ", posty.Select(p => L.Posts.GetValueOrDefault(p) ?? p))}) – " +
                          $"przejdź na obraz stacji albo wpisz z kodem, np. {posty[0]}:{ozn}";
        return null;
    }

    /// <summary>Oznaczenie z pulpitu = opis, pełna nazwa („PS:T”) albo nazwa bez kodu („T”, „WJ~2”).</summary>
    static bool Oznacza(string f, string label, string name) =>
        SystemNadrzedny.Fold(label ?? "") == f || SystemNadrzedny.Fold(name ?? "") == f || SystemNadrzedny.Fold(Station.Lbl(name) ?? "") == f;

    SignalDef Sygnal(string ozn) => WybierzWgNazwy(L.Signals.Values, x => x.Post, x => x.Name, x => x.Label, ozn);

    /// <summary>
    /// Obiekt po oznaczeniu z pulpitu, jak <see cref="SystemNadrzedny.Resolve"/>: najpierw pełna nazwa („GA:4~2”), potem nazwa bez kodu
    /// („4”, „4~2”), dopiero na końcu opis. Ten sam opis mogą mieć dwa obiekty jednego posterunku – np. na obrazie Gałkówka zwrotnica 4
    /// stacji (GA:4, z1871) i zwrotnica 4 Łodzi Andrzejów (GA:4~2, z1848); wybór po samym opisie trafiał w pierwszą z nich.
    /// </summary>
    T WybierzWgNazwy<T>(IEnumerable<T> zbior, Func<T, string> post, Func<T, string> nazwa, Func<T, string> opis, string ozn) where T : class
    {
        var f = SystemNadrzedny.Fold(ozn ?? "");
        var l = zbior.ToList();
        return l.FirstOrDefault(x => SystemNadrzedny.Fold(nazwa(x) ?? "") == f)
            ?? Wybierz(l, post, x => SystemNadrzedny.Fold(Station.Lbl(nazwa(x)) ?? "") == f, ozn)
            ?? Wybierz(l, post, x => SystemNadrzedny.Fold(opis(x) ?? "") == f, ozn);
    }

    public CmdResult Exec(string line)
    {
        niejednoznaczne = null;
        var r = ExecWew(line);
        if (!r.Ok && niejednoznaczne != null) r = new CmdResult(false, $"{r.Msg} – {niejednoznaczne}");
        if (r.Ok) PoliczSpecjalne(line);
        return r;
    }

    /// <summary>
    /// Napięcie nastawcze pulpitu nad grą. Gra go nie zna, więc trzyma je SUK: oNN odłącza od razu, NN to polecenie specjalne
    /// (inicjacja, potwierdzenie po 5 s – Ie-104 § 11 ust. 13). Przy odłączonym napięciu SUK nie wysyła do gry poleceń
    /// przestawienia zwrotnic (Plus, Minus, PlusBZ, MinBZ); przebiegi idą dalej – gra przestawia zwrotnice w przebiegu sama.
    /// </summary>
    bool napiecieNastawcze = true;

    CmdResult NapiecieNastawczePolecenie(List<string> t)
    {
        int ik = SystemNadrzedny.IndeksKodu(t, L);
        var kod = ik < 0 ? null : SystemNadrzedny.KodPolecenia(t[ik]);
        switch (kod)
        {
            case "ONN":
                if (!napiecieNastawcze) return new(false, "Napięcie nastawcze jest odłączone");
                napiecieNastawcze = false;
                if (pending?.Code == "NN") pending = null;
                Zdarz("Polecenie", "", "oNN – napięcie nastawcze odłączone (stan w SUK, gra go nie zna)");
                return new(true, "napięcie nastawcze odłączone");
            case "NN":
                if (napiecieNastawcze) return new(false, "Napięcie nastawcze jest załączone");
                if (pending != null) return new(false, $"Czeka inne polecenie specjalne: {pending.Line}");
                pending = new PendingInd { Code = "NN", Arg = "NN", Line = "NN", Desc = "załączenie napięcia nastawczego – inicjalizacja", NotBefore = Teraz + ZwlokaWykonania, Until = Teraz + 60 };
                pendingOdLok = Lok;
                Zdarz("Polecenie", "", "NN – inicjalizacja załączenia napięcia nastawczego");
                return new(true, "NN zainicjowane – potwierdź po 5 s");
            case "OPS" when pending?.Code == "NN":
                pending = null;
                Zdarz("Polecenie", "", "OPS – odwołano NN");
                return new(true, "odwołano polecenie specjalne NN");
            case "PLUS" or "MINUS" or "PLUSBZ" or "MINBZ" when !napiecieNastawcze:
                return new(false, "Napięcie nastawcze odłączone – zwrotnicy nie można przestawić (załącz NN)");
        }
        return null;
    }

    /// <summary>Potwierdzenie NN: załącza napięcie nastawcze nie wcześniej niż 5 s po inicjacji.</summary>
    CmdResult PotwierdzNN()
    {
        if (DoWykonania > 0) return new(false, $"Wykonanie możliwe po upływie 5 s od inicjalizacji (Ie-104 § 11 ust. 13) – jeszcze {Math.Ceiling(DoWykonania):0} s");
        pending = null; napiecieNastawcze = true; licznikSpecjalnych++;
        Zdarz("Polecenie", "", "NN – napięcie nastawcze załączone");
        return new(true, "napięcie nastawcze załączone");
    }

    /// <summary>Licznik wykonanych poleceń specjalnych (wskaźnik na obrazie MOR-1) – jak <see cref="SystemNadrzedny.LicznikSpecjalnych"/>.</summary>
    int licznikSpecjalnych;
    /// <summary>Liczy wykonanie polecenia specjalnego przyjęte przez grę; sama inicjacja (SZI, ZDP) się nie liczy – liczy się jej wykonanie (SZ, ZDPP).</summary>
    void PoliczSpecjalne(string line)
    {
        var t = (line ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        int ik = SystemNadrzedny.IndeksKodu(t, L);
        if (ik < 0) return;
        var kod = SystemNadrzedny.KodPolecenia(t[ik]);
        if (kod is null or "SZI" or "ZDP" or "NN") return;   // NN liczy się przy potwierdzeniu (Confirm)
        if (SystemNadrzedny.Codes.TryGetValue(kod, out var ci) && ci.Special) licznikSpecjalnych++;
    }

    CmdResult ExecWew(string line)
    {
        var t = (line ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (t.Count == 1 && SystemNadrzedny.Fold(t[0]) == "KW") { foreach (var a in Alarms) a.Ack = true; return new CmdResult(true, "Alarmy potwierdzone"); }
        if (NapiecieNastawczePolecenie(t) is CmdResult rn) return rn;
        var kp = t.Select(x => SystemNadrzedny.Fold(x)).LastOrDefault(PrzejazdNaGre.ContainsKey);
        if (kp != null) return Przejazd(t.Where(x => !PrzejazdNaGre.ContainsKey(SystemNadrzedny.Fold(x))).ToList(), kp);
        int ik = SystemNadrzedny.IndeksKodu(t, L);
        if (ik < 0) return new CmdResult(false, "Nieznane polecenie");
        var kod = SystemNadrzedny.KodPolecenia(t[ik]);
        var obiekty = t.Where((x, i) => i != ik).ToList();
        if (SystemNadrzedny.Fold(t[ik]) == "STW") return WszystkieStoj();
        if (kod is "POCIAG" or "MANEWR") return Przebieg(obiekty, kod == "POCIAG" ? "P" : "M");
        if (kod is "SSS" or "OSSS" or "ZSS" or "OZSS") return Stacyjne(kod);
        if (kod is "WBL" or "OWBL" or "PZK" or "POZ" or "ZWBL" or "AZK" or "ZKB" or "OZKB" or "PZM" or "BKON" or "PO" or "DKO" or "DPO" or "NO" or "ONO" or "NP" or "ONP" || (kod is "STOP" or "OSTOP" && obiekty.Any(o => L.Blocks.ContainsKey(o))))
            return Blokada(obiekty, kod);
        if (kod is "SZ" or "SZI" or "NSZ" or "OSZ") return SygnalZastepczy(obiekty, kod, line);
        // Domino: inicjacja SZ jest tylko w SUK (SygnalZastepczy), więc OPS odwołuje ją bez wysyłania do gry
        if (posterunkiUkladu.Domino && kod == "OPS" && pending?.Code == "SZI")
        {
            var pl = pending.Line; var pa = Station.Lbl(pending.Arg); pending = null;
            Zdarz("Polecenie", pa,"OPS – odwołano inicjację SZ (pulpit Domino: inicjacja tylko w SUK, do gry nic nie poszło)");
            return new CmdResult(true, "odwołano polecenie specjalne " + pl);
        }
        // nakładka na pulpit Domino (edytor zobrazowania, zakładka Gra): Domino nie ma tych poleceń – odmowa od razu, bez wysyłania do moda
        if (posterunkiUkladu.Domino && kod is "ZDP" or "ZDPP" or "ZCZ" or "OZCZ" or "OPS" or "ZRP")
            return new CmdResult(false, $"Pulpit Domino nie ma polecenia {kod} (jest ZD, ZDM, przebiegi, zwrotnice, sygnał zastępczy)");
        if (kod is "ZD" or "ZDM" or "ZDP" or "ZDPP" or "ZCZ" or "OZCZ" or "OPS") return ZwolnieniePrzebiegu(obiekty, kod, line);
        string order, potem = null;
        if (SpecjalneNaGre.TryGetValue(kod, out var sp)) (order, potem) = sp;
        else if (!NaGre.TryGetValue(kod, out order))
            return new CmdResult(false, $"Pulpit zdalny SimRail: polecenie {kod} jeszcze nieobsługiwane (Plus, Minus, PlusBZ, MinBZ, KSR, ZeroLO, Stop, oStop, Stój, ZMK, oZMK, Pociąg, Manewr, ZD, ZDM, ZDP, ZDPP, ZCZ, OPS, SZ, SZI, NSZ, oSZ, blokada: Wbl, oWbl, Pzk, Zwbl, AZK, ZKB, oZKB, PZM, przejazd: ZAMK, OTW).");
        if (obiekty.Count == 0) return new CmdResult(false, "Brak obiektu polecenia");
        var wyniki = new List<string>(); bool wszystkieOk = true;
        // zwrotnice sprzężone (pole „sprz” z edytora zobrazowania): gra ich nie sprzęga – SUK wysyła polecenie do obu
        var wyslane = new HashSet<string>();
        var cele = new List<(string Ob, string Id, string Kod, string Order, string Potem)>();
        foreach (var ob in obiekty)
        {
            var id = Znajdz(ob, kod);
            cele.Add((ob, id, kod, order, potem));
            if (id != null && L.Switches.TryGetValue(id, out var sd) && sd.Sprz is string sb && L.Switches.TryGetValue(sb, out var sdb)
                && kod is "PLUS" or "MINUS" or "PLUSBZ" or "MINBZ" or "ZMK" or "OZMK" or "STOP" or "OSTOP")
            {
                var k2 = sd.SprzOdwr ? kod switch { "PLUS" => "MINUS", "MINUS" => "PLUS", "PLUSBZ" => "MINBZ", "MINBZ" => "PLUSBZ", _ => kod } : kod;
                string o2 = null, p2 = null;
                if (SpecjalneNaGre.TryGetValue(k2, out var sp2)) (o2, p2) = sp2; else o2 = NaGre[k2];
                cele.Add((sdb.Label + " (sprzężona)", sb, k2, o2, p2));
            }
        }
        foreach (var (ob, id, kodC, orderC, potemC) in cele)
        {
            if (id == null) { wszystkieOk = false; wyniki.Add($"{ob}: nie ma takiego obiektu na pulpicie"); continue; }
            if (!wyslane.Add(id)) continue;
            var ng = NazwaGry(id, RodzajSuk(id));
            if (ng == null) { wszystkieOk = false; wyniki.Add($"{ob}: brak w mapie SimRail"); continue; }
            // „Stój” na semaforze z sygnałem zastępczym: StopSignal gry SZ nie gasi – odwołanie SZ (jak w STW)
            var orderW = kodC == "STOJ" && Last?.Sigs.GetValueOrDefault(id)?.Aspect == Aspect.Sz ? "RevokeSubsidiarySignal" : orderC;
            var (ok, msg) = potemC != null ? odb.WyslijPolecenie(ng, orderW, potemC, ZwlokaSpecjalnego) : odb.WyslijPolecenie(ng, orderW);
            if (ok && potemC != null) msg += $" – potwierdzenie za {ZwlokaSpecjalnego:0} s";
            wszystkieOk &= ok; wyniki.Add($"{ob}: {msg}");
            Zdarz("Polecenie", ob, $"{kodC} → gra: {(ok ? "wysłano" : "odrzucono")} ({msg})");
        }
        return new CmdResult(wszystkieOk, string.Join("; ", wyniki));
    }

    /// <summary>
    /// STW (StZal → Stój): „Stój” na każdym sygnalizatorze stacji (bez odstępowych) bieżącej strony, który w grze wyświetla
    /// sygnał zezwalający (StopSignal) albo zastępczy (RevokeSubsidiarySignal). Bez strony – na całym układzie.
    /// </summary>
    CmdResult WszystkieStoj()
    {
        var wyniki = new List<string>(); bool wszystkieOk = true; int ile = 0;
        foreach (var s in L.Signals.Values)
        {
            if (s.Type == "odstepowy" || postyStrony.Count > 0 && !postyStrony.Contains(s.Post ?? "")) continue;
            var a = Last?.Sigs.GetValueOrDefault(s.Name)?.Aspect;
            if (a is not (Aspect.Train or Aspect.Shunt or Aspect.Sz)) continue;
            var ng = NazwaGry(s.Name, "sygnalizator"); if (ng == null) continue;
            var (ok, msg) = odb.WyslijPolecenie(ng, a == Aspect.Sz ? "RevokeSubsidiarySignal" : "StopSignal");
            ile++; wszystkieOk &= ok; if (!ok) wyniki.Add($"{s.Label}: {msg}");
            Zdarz("Polecenie", s.Label, $"STW ({(a == Aspect.Sz ? "oSZ" : "Stój")}) → gra: {(ok ? "wysłano" : "odrzucono")} ({msg})");
        }
        if (ile == 0) return new CmdResult(false, "Żaden sygnalizator stacji nie wyświetla sygnału zezwalającego ani zastępczego");
        return new CmdResult(wszystkieOk, wszystkieOk ? $"„Stój” wysłano do {ile} sygnalizatorów" : string.Join("; ", wyniki));
    }

    /// <summary>
    /// Sygnał zastępczy w grze (polecenie specjalne – potwierdzenie polecenia daje pulpit SUK): SZ – inicjacja i po 1,5 s
    /// potwierdzenie (SubsidiarySignalInit / Confirm), NSZ – to samo z W24, SZI – sama inicjacja, oSZ – odwołanie.
    /// </summary>
    CmdResult SygnalZastepczy(List<string> obiekty, string kod, string line)
    {
        if (obiekty.Count == 0) return new CmdResult(false, "Brak sygnalizatora w poleceniu");
        var wyniki = new List<string>(); bool wszystkieOk = true;
        foreach (var ob in obiekty)
        {
            var sg = Sygnal(ob);
            if (sg == null) { wszystkieOk = false; wyniki.Add($"{ob}: nie ma takiego sygnalizatora"); continue; }
            var ng = NazwaGry(sg.Name, "sygnalizator");
            if (ng == null) { wszystkieOk = false; wyniki.Add($"{ob}: brak w mapie SimRail"); continue; }
            // SZ po SZI z tego pulpitu: gra ma już inicjację – samo potwierdzenie (nie wcześniej niż po 5 s, Ie-104 § 11 ust. 13)
            bool poSzi = pending?.Code == "SZI" && pending.Arg == sg.Name;
            if (poSzi && kod is "SZ" or "NSZ" && DoWykonania > 0)
            { wszystkieOk = false; wyniki.Add($"{ob}: wykonanie możliwe po upływie 5 s od SZI – jeszcze {Math.Ceiling(DoWykonania):0} s"); continue; }
            // Domino: pulpit gry nie ma inicjacji SZ (wysyła samo potwierdzenie). Inicjacja wysłana do gry zostawała w niej
            // po rezygnacji (OPS na Domino nie ma) i kolejne polecenia nie przechodziły – SZI zostaje więc tylko w SUK,
            // a gra dostaje SZ dopiero przy wykonaniu
            if (kod == "SZI" && posterunkiUkladu.Domino)
            {
                pending = new PendingInd { Code = "SZI", Arg = sg.Name, Line = line, Desc = "sygnał zastępczy – inicjalizacja", Targets = { ng }, NotBefore = Teraz + ZwlokaWykonania, Until = Teraz + 60 };
                pendingOdLok = Lok;
                wyniki.Add($"{ob}: zainicjowano w SUK (pulpit Domino – gra dostanie SZ przy wykonaniu)");
                Zdarz("Polecenie", ob, "SZI – inicjacja tylko w SUK (pulpit Domino)");
                continue;
            }
            var (ok, msg) = kod switch
            {
                "SZ" when poSzi => odb.WyslijPolecenie(ng, "SubsidiarySignalConfirm"),
                "SZ" => odb.WyslijPolecenie(ng, "SubsidiarySignalInit", "SubsidiarySignalConfirm", ZwlokaSpecjalnego),
                "NSZ" => odb.WyslijPolecenie(ng, "SubsidiarySignalWithW24Init", "SubsidiarySignalWithW24Confirm", ZwlokaSpecjalnego),
                "SZI" => odb.WyslijPolecenie(ng, "SubsidiarySignalInit"),
                _ => odb.WyslijPolecenie(ng, "RevokeSubsidiarySignal"),
            };
            if (ok && kod == "SZI") pending = new PendingInd { Code = "SZI", Arg = sg.Name, Line = line, Desc = "sygnał zastępczy – inicjalizacja", Targets = { ng }, NotBefore = Teraz + ZwlokaWykonania, Until = Teraz + 60 };
            if (ok && kod == "SZI") pendingOdLok = Lok;
            else if (poSzi && kod is "SZ" or "NSZ") pending = null;   // odrzucone potwierdzenie gra kasuje razem z inicjacją – SZ trzeba podać od nowa
            wszystkieOk &= ok; wyniki.Add($"{ob}: {msg}");
            Zdarz("Polecenie", ob, $"{kod} → gra: {(ok ? "wysłano" : "odrzucono")} ({msg})");
        }
        return new CmdResult(wszystkieOk, string.Join("; ", wyniki));
    }

    /// <summary>
    /// Zwolnienia przebiegów i odwołanie polecenia specjalnego jak w ISDR (mod ≥ 0.11, „RouteSpecial”): ZD – zwolnienie doraźne
    /// (gra wybiera pociągowy / manewrowy i sama liczy zwłokę), ZDM – manewrowy, ZDP – inicjalizacja zwolnienia natychmiastowego,
    /// ZDPP – wykonanie po 5 s, ZCZ – zwolnienie czasowe (inicjacja i potwierdzenie), OPS – odwołanie zainicjowanego polecenia.
    /// Pierwszy obiekt – semafor początkowy, ostatni (opcjonalnie) – koniec przebiegu; bez końca – koniec przebiegu nastawionego
    /// z SUK od tego semafora, a gdy go nie ma – mod szuka przebiegu nastawionego w grze. Zależności i zwłoki sprawdza gra.
    /// </summary>
    CmdResult ZwolnieniePrzebiegu(List<string> obiekty, string kod, string line)
    {
        if (kod == "OZCZ") return new CmdResult(false, "Pulpit zdalny SimRail: gra nie ma polecenia przerwania zwolnienia czasowego (oZCZ)");
        if (kod == "OPS" && obiekty.Count == 0 && pending != null) obiekty = new() { Station.Lbl(pending.Arg) };
        if (obiekty.Count == 0) return new CmdResult(false, "Brak sygnalizatora w poleceniu");
        string Fold(string s) => SystemNadrzedny.Fold(s ?? "");
        var start = Sygnal(obiekty[0]);
        if (start == null) return new CmdResult(false, $"{obiekty[0]}: nie ma takiego sygnalizatora");
        var sStart = NazwaGry(start.Name, "sygnalizator");
        if (sStart == null) return new CmdResult(false, $"{start.Label}: brak w mapie SimRail");
        bool mojePending = pending != null && pending.Arg == start.Name;

        // OPS polecenia specjalnego na samym semaforze (SZI) – odwołanie na obiekcie
        if (kod == "OPS" && (mojePending && pending.Code == "SZI" || !mojePending && obiekty.Count < 2 && !nastawioneZSuk.ContainsKey(start.Name)))
        {
            var (ok0, msg0) = odb.WyslijPolecenie(sStart, "RevokeSpecialInit");
            if (ok0 && mojePending) pending = null;
            Zdarz("Polecenie", start.Label, $"OPS → gra: {(ok0 ? "wysłano" : "odrzucono")} ({msg0})");
            return new CmdResult(ok0, msg0);
        }

        // koniec przebiegu: wskazany, z inicjalizacji ZDP, z ostatniego przebiegu z SUK albo nieznany (mod szuka w grze)
        string koniecSuk = null, koniecGry = null, rodzaj = null;
        if (obiekty.Count >= 2)
        {
            var fk = Fold(obiekty[^1]);
            var rd = RouteTable.GetValueOrDefault(start.Name, new())
                .FirstOrDefault(r => Fold(Station.Lbl(r.End)) == fk || Fold(r.End) == fk || (L.Signals.TryGetValue(r.End ?? "", out var es) && Fold(es.Label) == fk));
            koniecSuk = rd?.End ?? Sygnal(obiekty[^1])?.Name;
            if (koniecSuk == null) return new CmdResult(false, $"{obiekty[^1]}: nie ma takiego końca przebiegu od {start.Label}");
        }
        else if (mojePending && pending.Code == "ZDP" && pending.Targets.Count >= 3)
        { koniecGry = pending.Targets[1]; rodzaj = pending.Targets[2]; }
        else if (nastawioneZSuk.TryGetValue(start.Name, out var ns)) { koniecSuk = ns.Koniec; rodzaj = ns.Typ; }
        if (koniecGry == null && koniecSuk != null)
        {
            var rd = RouteTable.GetValueOrDefault(start.Name, new()).FirstOrDefault(r => r.End == koniecSuk && WariantGry(r, out _));
            koniecGry = rd != null && WariantGry(rd, out var pgz) ? pgz.Koniec : L.Signals.ContainsKey(koniecSuk) ? NazwaGry(koniecSuk, "sygnalizator") ?? "" : "";
        }
        koniecGry ??= "";
        rodzaj = kod switch { "ZDM" => "M", "ZDP" or "ZDPP" or "ZCZ" => "P", _ => rodzaj ?? Last?.Routes.GetValueOrDefault("simrail:" + start.Name)?.Type ?? "" };

        if (kod == "ZDPP")
        {
            if (!mojePending || pending.Code != "ZDP") return new CmdResult(false, "Najpierw zainicjuj zwolnienie doraźne (ZDP), wykonanie ZDPP po 5 s");
            if (DoWykonania > 0) return new CmdResult(false, $"Wykonanie możliwe po upływie 5 s od inicjalizacji (Ie-104 § 11 ust. 13) – jeszcze {Math.Ceiling(DoWykonania):0} s");
        }
        if (kod == "ZDP" && pending != null) return new CmdResult(false, $"Zainicjowano już polecenie specjalne {pending.Line} – wykonaj je albo odwołaj (OPS)");

        var (ok, msg) = kod switch
        {
            "ZD" => odb.WyslijSpecjalnePrzebiegu(sStart, koniecGry, rodzaj, "ForceRelease"),
            "ZDM" => odb.WyslijSpecjalnePrzebiegu(sStart, koniecGry, rodzaj, "ForceReleaseShuntingRoute"),
            "ZDP" => odb.WyslijSpecjalnePrzebiegu(sStart, koniecGry, rodzaj, "ForceInstantRouteReleaseInit"),
            "ZDPP" => odb.WyslijSpecjalnePrzebiegu(sStart, koniecGry, rodzaj, "ForceInstantRouteReleaseConfirm"),
            "ZCZ" => odb.WyslijSpecjalnePrzebiegu(sStart, koniecGry, rodzaj, "TimeRouteReleaseInit", "TimeRouteReleaseConfirm", 1.5),
            _ => odb.WyslijSpecjalnePrzebiegu(sStart, koniecGry, rodzaj, "RevokeSpecialInit"),
        };
        if (ok && kod == "ZDP")
            pending = new PendingInd { Code = "ZDP", Arg = start.Name, Line = line, Desc = "zwolnienie doraźne przebiegu – inicjalizacja",
                                       Targets = { sStart, koniecGry, rodzaj }, NotBefore = Teraz + ZwlokaWykonania, Until = Teraz + 60 };
        if (ok && kod == "ZDP") pendingOdLok = Lok;
        else if (ok && kod is "ZDPP" or "OPS" && mojePending) pending = null;
        Zdarz("Polecenie", start.Label, $"{kod} {start.Label}{(koniecSuk != null ? " → " + Station.Lbl(koniecSuk) : "")} → gra: {(ok ? "wysłano" : "odrzucono")} ({msg})");
        return new CmdResult(ok, msg);
    }

    /// <summary>
    /// Polecenia dodatkowe całego posterunku (serwer SRK, StationOrder): SSS / oSSS – zastopowanie wszystkich sygnalizatorów,
    /// ZSS / oZSS – wszystkich zwrotnic; dla wszystkich posterunków układu. Wynik widać w stanach urządzeń z SRK.
    /// </summary>
    CmdResult Stacyjne(string kod)
    {
        var order = kod switch { "SSS" => "SetSemaphorGlobalStop", "OSSS" => "UnsetSemaphorGlobalStop", "ZSS" => "SetSwitchesGlobalStop", _ => "UnsetSwitchesGlobalStop" };
        var (ok, msg) = odb.WyslijStacyjne(null, order);
        Zdarz("Polecenie", "", $"{kod} → SRK: {(ok ? "wysłano" : "odrzucono")} ({msg})");
        return new CmdResult(ok, msg);
    }

    /// <summary>Zamknięcie / otwarcie przejazdu w grze (obiekt – nazwa przejazdu z rysunku, np. „103.742”).</summary>
    CmdResult Przejazd(List<string> obiekty, string kod)
    {
        if (obiekty.Count == 0) return new CmdResult(false, "Brak przejazdu w poleceniu");
        var przejazdy = odb.Obiekty().Where(o => o.Pz >= 0 || o.Rodzaj == "przejazd").ToList();
        var wyniki = new List<string>(); bool wszystkieOk = true;
        foreach (var ob in obiekty)
        {
            var c = L.Crossings.FirstOrDefault(x => x.Name == ob || SystemNadrzedny.Fold(x.Name ?? "") == SystemNadrzedny.Fold(ob));
            var ng = c != null ? PrzejazdGry(c, przejazdy) : null;
            if (ng == null) { wszystkieOk = false; wyniki.Add($"przejazd {ob}: {(c == null ? "nie ma go na pulpicie" : "brak w stanach z gry")}"); continue; }
            var (ok, msg) = odb.WyslijPolecenie(ng, PrzejazdNaGre[kod]);
            wszystkieOk &= ok; wyniki.Add($"przejazd {ob}: {msg}");
            Zdarz("Polecenie", "przejazd " + ob, $"{kod} → gra: {(ok ? "wysłano" : "odrzucono")} ({msg})");
        }
        return new CmdResult(wszystkieOk, string.Join("; ", wyniki));
    }

    /// <summary>
    /// Blokada liniowa w grze: Wbl – wybór kierunku WYJAZD (ChooseBlockDirection, a przy kierunku PRZYJAZD – zmiana kierunku
    /// ChangeBlockDirection), oWbl – odwołanie, Pzk – pozwolenie (BlockDirectionApproval), Zwbl – zwolnienie kierunku,
    /// AZK – awaryjna zmiana kierunku (inicjacja + potwierdzenie; potwierdzenie polecenia specjalnego daje pulpit SUK).
    /// Ko (BKON) – blok końcowy (EndindgBlock), Po – blok początkowy (StartingBlock), dKo / dPo – doraźne (Manual…Init + Confirm).
    /// Które polecenia przyjmie dana blokada (SHL, Eac, Eap) – decyduje serwer gry; wynik widać po stanie blokady.
    /// </summary>
    CmdResult Blokada(List<string> obiekty, string kod)
    {
        var id = obiekty.FirstOrDefault(L.Blocks.ContainsKey)
                 ?? obiekty.Select(o => Wybierz(L.Blocks.Values, x => x.Ends.FirstOrDefault()?.Post ?? Station.PostOf(x.Id),
                                                x => Oznacza(SystemNadrzedny.Fold(o), x.Label, x.Id), o)).FirstOrDefault(x => x != null)?.Id;
        if (id == null) return new CmdResult(false, "Brak szlaku w poleceniu");
        var b = L.Blocks[id];
        var nazwy = odb.Obiekty().Where(o => o.Lb >= 0 || o.Rodzaj == "blokada" || o.Nazwa.EndsWith("bl", StringComparison.OrdinalIgnoreCase)).Select(o => o.Nazwa).ToList();
        var bi = Last?.Blocks.GetValueOrDefault(id);
        // szlak wewnętrzny: polecenie do blokady gry przy końcu wskazanym stroną („E” / „W” z menu), bez strony – Zwbl przy końcu
        // z kierunkiem WYJAZD, inne przy końcu 0
        int e = 0;
        if (b.Internal && b.Ends.Count > 1)
        {
            var strona = obiekty.Select(x => x.Trim().ToUpperInvariant()).FirstOrDefault(x => x is "E" or "W");
            int ei = strona != null ? b.Ends.FindIndex(x => x.Outward == (strona == "E" ? 1 : -1))
                     : kod == "ZWBL" && bi != null && bi.Dir != 0 ? b.Ends.FindIndex(x => x.Outward == bi.Dir) : -1;
            if (ei >= 0) e = ei;
        }
        var ng = BlokadaGryKonca(b, e, new HashSet<string>(nazwy, StringComparer.OrdinalIgnoreCase));
        if (ng == null) return new CmdResult(false, $"Szlak {id}: brak blokady w stanach z gry{(b.Internal ? $" (koniec {Station.Lbl(b.Ends[e].EntrySig)})" : "")}");
        int outw = b.Ends.Count > 0 ? b.Ends[e].Outward : 1;
        bool przyjazd = bi != null && bi.Dir == -outw;
        string[] polecenia = kod switch
        {
            "WBL" => new[] { przyjazd ? "ChangeBlockDirection" : "ChooseBlockDirection" },
            "OWBL" => new[] { przyjazd ? "RevokeChangeBlockDirection" : "RevokeChooseBlockDirection" },
            "PZK" or "POZ" => new[] { "BlockDirectionApproval" },
            "ZWBL" => new[] { "ReleaseBlockDirection" },
            "AZK" => new[] { "EmergencyBlockDirectionChangeInit", "EmergencyBlockDirectionChangeConfirm" },
            "ZKB" => new[] { "ChangeBlockDirection" },
            "OZKB" => new[] { "RevokeChangeBlockDirection" },
            "PZM" => new[] { "BlockDirectionChangePermission" },
            // pulpit Domino: jazda po torze lewym – NO (wyjazd), NP (przyjazd); obiekt w grze przyjęty jak przy kierunku blokady – nie sprawdzono w grze
            "NO" => new[] { "OppositeDirectionDeparture" },
            "ONO" => new[] { "RevokeOppositeDirectionDeparture" },
            "NP" => new[] { "OppositeDirRide" },
            "ONP" => new[] { "RevokeOppositeDirRide" },
            "STOP" => new[] { "Stop" },
            "OSTOP" => new[] { "RevokeStop" },
            // blokada półsamoczynna (PBL, np. typ C / Eap): blok końcowy i początkowy; doraźne – polecenie specjalne gry (inicjacja + potwierdzenie)
            "BKON" => new[] { "EndindgBlock" },          // tak (z literówką) nazywa się w wyliczeniu Order gry
            "PO" => new[] { "StartingBlock" },
            "DKO" => new[] { "ManualEndingBlockInit", "ManualEndingBlockConfirm" },
            "DPO" => new[] { "ManualStartingBlockInit", "ManualStartingBlockConfirm" },
            _ => Array.Empty<string>(),
        };
        if (polecenia.Length == 0) return new CmdResult(false, $"Polecenie {kod} dla blokady nieobsługiwane");
        var wyniki = new List<string>(); bool wszystkieOk = true;
        // polecenie specjalne gry (dPo, dKo, AZK): potwierdzenie po zwłoce, jak SZ i NSZ – wysłane od razu po inicjacji gra
        // je pomijała, dPo nie działało (właściciel 2026-12-16, MOR-1 Łazy Łc)
        if (polecenia.Length == 2 && polecenia[0].EndsWith("Init") && polecenia[1].EndsWith("Confirm"))
        {
            var (ok, msg) = odb.WyslijPolecenie(ng, polecenia[0], polecenia[1], ZwlokaSpecjalnego);
            wszystkieOk = ok; wyniki.Add(msg);
        }
        else foreach (var pol in polecenia)
        {
            var (ok, msg) = odb.WyslijPolecenie(ng, pol);
            wszystkieOk &= ok; wyniki.Add(msg);
            if (!ok) break;
        }
        var opis = string.Join("; ", wyniki);
        Zdarz("Polecenie", b.Label ?? id, $"{kod} → gra: {(wszystkieOk ? "wysłano" : "odrzucono")} ({opis})");
        return new CmdResult(wszystkieOk, $"szlak {id}{(b.Internal ? $" ({ng})" : "")}: {opis}");
    }

    /// <summary>
    /// Przebieg: pierwszy obiekt – sygnalizator początkowy, ostatni – koniec (sygnalizator / koniec szlaku), środkowe – zwrotnice
    /// wariantu. Droga (zwrotnice) z tablicy przebiegów układu SUK, wysyłka do gry z położeniami zwrotnic w nazwach SimRail;
    /// mod wybiera z katalogu gry przebieg o tym początku, końcu i zwrotnicach.
    /// </summary>
    CmdResult Przebieg(List<string> obiekty, string rodzaj)
    {
        if (obiekty.Count < 2) return new CmdResult(false, "Przebieg: podaj początek i koniec");
        string Fold(string s) => SystemNadrzedny.Fold(s ?? "");
        var start = Sygnal(obiekty[0]);
        if (start == null) return new CmdResult(false, $"{obiekty[0]}: nie ma takiego sygnalizatora");
        var fk = Fold(obiekty[^1]);
        // zwrotnice wariantu – najpierw z posterunku semafora początkowego (LCS: te same numery na kilku stacjach). Pulpit podaje
        // punkt z położeniem, które odróżnia wariant od zasadniczego („2-”, MainWindow.ViaFor) – 2026-12-08 „2-” nie pasowało do
        // żadnej zwrotnicy, punkt po cichu odpadał i szedł wariant zasadniczy (C103 → szA~ŻP~2 przez 2 w Koluszkach)
        var para = RouteTable.GetValueOrDefault(start.Name, new())
            .Where(r => r.Type == rodzaj && (Fold(Station.Lbl(r.End)) == fk || Fold(r.End) == fk ||
                                             (L.Signals.TryGetValue(r.End ?? "", out var es) && Fold(es.Label) == fk))).ToList();
        // zwrotnica punktu – najpierw spośród zwrotnic przebiegów tej pary (pulpit liczy punkt z nich; początek bywa w innym
        // posterunku niż zwrotnica – 2026-12-08 „ŻP:A~2 1- E103”: 1 Koluszek, a szukane było 1 Żakowic → „brak przebiegu”)
        var zwPary = para.SelectMany(r => r.Sw.Select(s => s.Num)).Distinct().ToList();
        var przez = new List<(string Num, string Pos)>();
        foreach (var o0 in obiekty.Skip(1).Take(obiekty.Count - 2))
        {
            var o = o0; string pos = null;
            if (o.Length > 1 && (o[^1] == '+' || o[^1] == '-')) { pos = o[^1].ToString(); o = o[..^1]; }
            var zPary = zwPary.Where(n => Fold(n) == Fold(o)).ToList();
            if (zPary.Count == 0) zPary = zwPary.Where(n => Fold(Station.Lbl(n)) == Fold(o) || L.Switches.TryGetValue(n, out var d) && Oznacza(Fold(o), d.Label, n)).ToList();
            var num = zPary.Count == 1 ? zPary[0]
                : (L.Switches.Values.FirstOrDefault(x => Fold(x.Num) == Fold(o))
                   ?? L.Switches.Values.FirstOrDefault(x => x.Post == start.Post && Fold(Station.Lbl(x.Num)) == Fold(o))
                   ?? L.Switches.Values.FirstOrDefault(x => x.Post == start.Post && Oznacza(Fold(o), x.Label, x.Num))
                   ?? L.Switches.Values.FirstOrDefault(x => Oznacza(Fold(o), x.Label, x.Num)))?.Num;
            if (num == null) return new CmdResult(false, $"Przebieg: {o0} – nie ma takiej zwrotnicy");
            przez.Add((num, pos));
        }
        var kand = para.Where(r => przez.All(p => r.Sw.Any(s => s.Num == p.Num && (p.Pos == null || s.Pos == p.Pos))))
            .OrderBy(r => r.Variant).ToList();
        if (kand.Count == 0 && posterunkiUkladu.Domino) return PrzebiegDomino(start, obiekty, rodzaj);
        if (kand.Count == 0) return new CmdResult(false, $"Brak przebiegu {(rodzaj == "P" ? "pociągowego" : "manewrowego")} {obiekty[0]} → {obiekty[^1]} w tablicy przebiegów");
        var rd = kand[0];
        // pulpit Domino: gra przy przycisku przebiegu nie przekłada zwrotnic – najpierw zwrotnice wariantu, przebieg po ich ułożeniu
        if (posterunkiUkladu.Domino) return PrzebiegDominoZTablicy(start, rd, rodzaj, obiekty);
        if (WariantGry(rd, out var pg))
        {
            // przebieg z katalogu gry (brak go w tablicy odtworzonej z zobrazowania) – do gry dokładnie jej nazwy i zwrotnice
            var (ok1, msg1) = odb.WyslijPrzebieg(pg.Start, pg.Koniec, rodzaj, pg.Zw, wariant: pg.Wariant);
            if (ok1) { nastawioneZSuk[start.Name] = (rd.End, rodzaj, Teraz, rd); utwierdzoneZSuk.Remove(start.Name); }
            Zdarz("Polecenie", start.Label, $"{(rodzaj == "P" ? "POCIĄG" : "MANEWR")} {obiekty[0]} → {obiekty[^1]} (z katalogu gry) → gra: {(ok1 ? "wysłano" : "odrzucono")} ({msg1})");
            return new CmdResult(ok1, msg1);
        }
        var sStart = NazwaGry(start.Name, "sygnalizator");   // alias „~2” → ten sam semafor gry
        if (sStart == null) return new CmdResult(false, $"{start.Label}: brak w mapie SimRail");
        // wyjazd na szlak: koniec w grze = „<semafor wjazdowy toru szlaku na tej stacji>kps” (Ps_A → Ps_Akps, jak w katalogu
        // przebiegów gry); bez semafora wjazdowego w mapie – koniec nieznany (mod wybiera po zwrotnicach, SRK odrzuci)
        string koniecSr = rd.End != null && L.Signals.ContainsKey(rd.End) ? NazwaGry(rd.End, "sygnalizator") ?? "" : KoniecNaSzlak(rd.End, start);
        var zw = new List<string>();
        foreach (var (num, pos) in rd.Sw)
        {
            var sn = NazwaGry(num, "zwrotnica");
            if (sn == null) return new CmdResult(false, $"zwrotnica {Station.Lbl(num)}: brak w mapie SimRail");
            zw.Add($"{sn}={(pos == "+" ? "Plus" : "Minus")}");
        }
        var (ok, msg) = odb.WyslijPrzebieg(sStart, koniecSr, rodzaj, zw);
        if (ok) { nastawioneZSuk[start.Name] = (rd.End, rodzaj, Teraz, rd); utwierdzoneZSuk.Remove(start.Name); }
        Zdarz("Polecenie", start.Label, $"{(rodzaj == "P" ? "POCIĄG" : "MANEWR")} {obiekty[0]} → {obiekty[^1]} → gra: {(ok ? "wysłano" : "odrzucono")} ({msg})");
        return new CmdResult(ok, msg);
    }

    /// <summary>Przebieg Domino czekający na ułożenie zwrotnic (przyciski początku i końca – dopiero gdy zwrotnice są w położeniu wariantu).</summary>
    sealed class DominoCzeka
    {
        public SignalDef Start; public RouteDef Rd; public string Rodzaj, SStart, SKoniec, Opis;
        public List<(string Num, string Pos)> Sw = new();
        public DateTime Od, Ulozone, Do;
    }
    DominoCzeka dominoCzeka;

    /// <summary>
    /// Pulpit Domino, przebieg z tablicy: w grze przycisk przebiegu na Domino nie przekłada zwrotnic (uwaga właściciela 2026-12-11),
    /// więc SUK najpierw przestawia zwrotnice wariantu, których położenie się nie zgadza (polecenie zwrotnicy jak z pulpitu),
    /// a przyciski początku i końca wysyła dopiero po ich ułożeniu (<see cref="DominoCzekaj"/>, do 30 s).
    /// </summary>
    CmdResult PrzebiegDominoZTablicy(SignalDef start, RouteDef rd, string rodzaj, List<string> obiekty)
    {
        string sStart, sKoniec; var doGry = new List<(string Nazwa, string Order)>();
        if (WariantGry(rd, out var pg))
        {
            sStart = pg.Start; sKoniec = pg.Koniec;
            foreach (var z in pg.Zw) { var i = z.IndexOf('='); if (i > 0) doGry.Add((z[..i], z[(i + 1)..])); }
        }
        else
        {
            sStart = NazwaGry(start.Name, "sygnalizator");
            if (sStart == null) return new CmdResult(false, $"{start.Label}: brak w mapie SimRail");
            sKoniec = rd.End != null && L.Signals.ContainsKey(rd.End) ? NazwaGry(rd.End, "sygnalizator") ?? "" : KoniecNaSzlak(rd.End, start);
            foreach (var (num, pos) in rd.Sw)
            {
                var sn = NazwaGry(num, "zwrotnica");
                if (sn == null) return new CmdResult(false, $"zwrotnica {Station.Lbl(num)}: brak w mapie SimRail");
                doGry.Add((sn, pos == "+" ? "Plus" : "Minus"));
            }
        }
        if (string.IsNullOrEmpty(sKoniec)) return new CmdResult(false, $"Przebieg {obiekty[0]} → {obiekty[^1]}: koniec bez obiektu gry w mapie");
        var opis = $"{(rodzaj == "P" ? "POCIĄG" : "MANEWR")} {obiekty[0]} → {obiekty[^1]}";
        if (dominoCzeka != null) Zdarz("Polecenie", dominoCzeka.Start.Label, $"{dominoCzeka.Opis}: zastąpiony nowym poleceniem przebiegu – niewysłany");
        // zwrotnice w złym położeniu (albo nieznanym) – polecenie Plus / Minus do gry
        var zle = new List<string>();
        var sukGry = rd.Sw.GroupBy(x => NazwaGry(x.Num, "zwrotnica") ?? x.Num, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        foreach (var (nazwa, order) in doGry)
        {
            if (sukGry.TryGetValue(nazwa, out var q) && Last?.Sws.GetValueOrDefault(q.Num) is { } wi && wi.Pos == q.Pos && wi.Moving == null) continue;
            var (okz, msgz) = odb.WyslijPolecenie(nazwa, order);
            if (!okz)
            {
                Zdarz("Polecenie", start.Label, $"{opis} (Domino): zwrotnica {nazwa} {order} – odrzucono ({msgz}); przebieg niewysłany");
                return new CmdResult(false, $"zwrotnica {nazwa} {order}: {msgz}");
            }
            zle.Add(sukGry.TryGetValue(nazwa, out var q2) ? Station.Lbl(q2.Num) + q2.Pos : $"{nazwa} {order}");
        }
        var cz = new DominoCzeka { Start = start, Rd = rd, Rodzaj = rodzaj, SStart = sStart, SKoniec = sKoniec, Opis = opis, Sw = rd.Sw.ToList(), Od = DateTime.Now, Do = DateTime.Now.AddSeconds(30) };
        if (zle.Count == 0) return WyslijDomino(cz, "zwrotnice już w położeniu wariantu");
        dominoCzeka = cz;
        Zdarz("Polecenie", start.Label, $"{opis} (Domino): przestawiam zwrotnice {string.Join(", ", zle)} – przyciski przebiegu po ich ułożeniu");
        return new CmdResult(true, $"Domino: przestawiam zwrotnice {string.Join(", ", zle)}; przebieg po ich ułożeniu (do 30 s)");
    }

    CmdResult WyslijDomino(DominoCzeka cz, string uwaga)
    {
        var (ok, msg) = odb.WyslijPrzebieg(cz.SStart, cz.SKoniec, cz.Rodzaj, new List<string>());
        if (ok) { nastawioneZSuk[cz.Start.Name] = (cz.Rd.End, cz.Rodzaj, Teraz, cz.Rd); utwierdzoneZSuk.Remove(cz.Start.Name); }
        Zdarz("Polecenie", cz.Start.Label, $"{cz.Opis} (Domino, {uwaga}) → gra: {(ok ? "wysłano" : "odrzucono")} ({msg})");
        return new CmdResult(ok, msg);
    }

    /// <summary>Co meldunek: przebieg Domino czekający na zwrotnice – wysłany, gdy wszystkie są w położeniu wariantu od 2 s
    /// (i nie wcześniej niż 4 s po poleceniach – gra może podawać położenie zadane przed końcem przekładania); po 30 s – rezygnacja.</summary>
    void DominoCzekaj(Indication I)
    {
        var cz = dominoCzeka; if (cz == null) return;
        var teraz = DateTime.Now;
        bool ulozone = cz.Sw.All(q => I.Sws.GetValueOrDefault(q.Num) is { } w && w.Pos == q.Pos && w.Moving == null && !w.Rozpr);
        if (!ulozone) cz.Ulozone = default;
        else if (cz.Ulozone == default) cz.Ulozone = teraz;
        if (ulozone && (teraz - cz.Ulozone).TotalSeconds >= 2 && (teraz - cz.Od).TotalSeconds >= 4)
        {
            dominoCzeka = null;
            var r = WyslijDomino(cz, "zwrotnice ułożone");
            if (!r.Ok) Zdarz("Alarm", cz.Start.Label, $"{cz.Opis}: gra nie przyjęła przycisków przebiegu ({r.Msg})");
            return;
        }
        if (teraz > cz.Do)
        {
            dominoCzeka = null;
            var nie = cz.Sw.Where(q => I.Sws.GetValueOrDefault(q.Num)?.Pos != q.Pos).Select(q => Station.Lbl(q.Num) + q.Pos);
            Zdarz("Alarm", cz.Start.Label, $"{cz.Opis} (Domino): zwrotnice nie ułożyły się w 30 s ({string.Join(", ", nie)}) – przebieg niewysłany");
        }
    }

    /// <summary>
    /// Pulpit Domino, przebieg spoza tablicy: jak na pulpicie gry – przycisk początku i przycisk końca (mod, <c>PoleceniaDomino.cs</c>);
    /// zwrotnic SUK nie zna, więc ich nie przekłada – dyżurny układa je sam (gra na Domino nie przekłada ich przy przebiegu).
    /// Koniec: semafor albo szlak (semafor wjazdowy toru szlaku + „kps” – mod naciska przycisk semafora wjazdowego). Punkty pośrednie pomijane.
    /// </summary>
    CmdResult PrzebiegDomino(SignalDef start, List<string> obiekty, string rodzaj)
    {
        string Fold(string s) => SystemNadrzedny.Fold(s ?? "");
        var sStart = NazwaGry(start.Name, "sygnalizator");
        if (sStart == null) return new CmdResult(false, $"{start.Label}: brak w mapie SimRail");
        var ko = obiekty[^1]; var fk = Fold(ko);
        string koniecSuk, koniecSr;
        if (Sygnal(ko) is SignalDef ks && ks.Name != start.Name)
        {
            koniecSuk = ks.Name; koniecSr = NazwaGry(ks.Name, "sygnalizator");
            if (koniecSr == null) return new CmdResult(false, $"{ks.Label}: brak w mapie SimRail");
        }
        else if (L.Blocks.Values.FirstOrDefault(b => Fold(b.Id) == fk || Fold(Station.Lbl(b.Id)) == fk || Fold(b.Label) == fk) is BlockDef bl)
        {
            koniecSuk = bl.Id; koniecSr = KoniecNaSzlak(bl.Id, start);
            if (koniecSr == "") return new CmdResult(false, $"szlak {bl.Label ?? bl.Id}: brak semafora wjazdowego w mapie SimRail");
        }
        else return new CmdResult(false, $"Przebieg: {ko} – nie ma takiego semafora ani szlaku");
        var (ok, msg) = odb.WyslijPrzebieg(sStart, koniecSr, rodzaj, new List<string>());
        if (ok) { nastawioneZSuk[start.Name] = (koniecSuk, rodzaj, Teraz, null); utwierdzoneZSuk.Remove(start.Name); }
        var przez = obiekty.Count > 2 ? " (punkty pośrednie pominięte – na Domino drogę wybiera gra)" : "";
        Zdarz("Polecenie", start.Label, $"{(rodzaj == "P" ? "POCIĄG" : "MANEWR")} {obiekty[0]} → {ko} (Domino, poza tablicą przebiegów){przez} → gra: {(ok ? "wysłano" : "odrzucono")} ({msg})");
        return new CmdResult(ok, msg + przez);
    }

    /// <summary>Koniec przebiegu na szlak w grze: semafor wjazdowy końca szlaku po stronie posterunku semafora początkowego + „kps”.</summary>
    string KoniecNaSzlak(string szlak, SignalDef start)
    {
        if (szlak == null || !L.Blocks.TryGetValue(szlak, out var b)) return "";
        var en = b.Ends.FirstOrDefault(x => !string.IsNullOrEmpty(x.EntrySig) && x.Post == start.Post)
                 ?? b.Ends.FirstOrDefault(x => !string.IsNullOrEmpty(x.EntrySig));
        var wj = en == null ? null : NazwaGry(en.EntrySig, "sygnalizator");
        return wj == null ? "" : wj + "kps";
    }

    /// <summary>Obiekt po oznaczeniu z pulpitu: zwrotnica / wykolejnica dla Plus/Minus, sygnalizator dla Stój, oba dla Stop, odcinek dla ZMK.</summary>
    string Znajdz(string ozn, string kod)
    {
        var f = SystemNadrzedny.Fold(ozn);
        // ZMK / oZMK / ZeroLO na zwrotnicy – do zwrotnicy gry (pulpit gry: „ZMK ko102”); na torze – odcinek
        if (kod is "ZMK" or "OZMK" or "ZEROLO")
            return WybierzWgNazwy(L.Switches.Values, x => x.Post, x => x.Num, x => x.Label, ozn)?.Num
                ?? Wybierz(L.Sections.Keys, Station.PostOf, k => SystemNadrzedny.Fold(Station.Lbl(k)) == f || SystemNadrzedny.Fold(k) == f
                                                               || SystemNadrzedny.Fold(Station.Lbl(k)) == "IT" + f, ozn);
        if (kod != "STOJ")
        {
            var sw = WybierzWgNazwy(L.Switches.Values, x => x.Post, x => x.Num, x => x.Label, ozn); if (sw != null) return sw.Num;
            var de = WybierzWgNazwy(L.Derailers.Values, x => x.Post, x => x.Name, x => x.Label, ozn); if (de != null) return de.Name;
        }
        if (kod is "STOJ" or "STOP" or "OSTOP")
        {
            var sg = Sygnal(ozn); if (sg != null) return sg.Name;
        }
        return null;
    }

    void Zdarz(string kat, string obiekt, string tekst)
    {
        var e = new EventRecord { Id = ++nrZdarzenia, Czas = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), Obszar = L.Name ?? "SimRail", Stacja = "SimRail",
                                  TypObiektu = "SimRail", Obiekt = obiekt, Kategoria = kat, Zdarzenie = tekst, Operator = user?.Name ?? "", Zrodlo = "SimRail" };
        void Dodaj() { Events.Add(e); EventAdded?.Invoke(e); }
        if (ui.CheckAccess()) Dodaj(); else ui.BeginInvoke(Dodaj);
    }

    // ------------------------------------------------------------------ reszta stanowiska – bez komputera zależności
    /// <summary>Okno potwierdzenia polecenia specjalnego wpisanego w polu polecenia (ZDP, SZI): wykonanie – ZDPP albo SZ.</summary>
    public CmdResult Confirm(string typed)
    {
        var p = pending; if (p == null) return new(false, "Brak polecenia do potwierdzenia");
        if (p.Code == "NN") return PotwierdzNN();
        var lbl = Station.Lbl(p.Arg);
        var tf = SystemNadrzedny.Fold((typed ?? "").Trim());
        if (tf != SystemNadrzedny.Fold(lbl) && tf != SystemNadrzedny.Fold(p.Arg ?? "") && tf != SystemNadrzedny.Fold(L.Signals.TryGetValue(p.Arg ?? "", out var sg) ? sg.Label ?? "#" : "#"))
            return new(false, $"Wpisany adres nie zgadza się z adresem polecenia ({lbl})");
        return Exec($"{lbl} {(p.Code == "ZDP" ? "ZDPP" : "SZ")}");
    }
    /// <summary>
    /// Rezygnacja z polecenia specjalnego: OPS do gry, a u nas polecenie znika zawsze – także gdy gra OPS nie przyjęła
    /// (jej inicjacja i tak wygasa), inaczej okno potwierdzenia wracałoby przy każdym meldunku i nie dałoby się go zamknąć.
    /// </summary>
    public void Cancel()
    {
        var p = pending; if (p == null) return;
        if (p.Code == "NN") { pending = null; Zdarz("Polecenie", "", "Wycofano polecenie specjalne: NN"); return; }
        Exec($"{Station.Lbl(p.Arg)} OPS");
        if (pending == p) { pending = null; Zdarz("Polecenie", Station.Lbl(p.Arg), $"Wycofano polecenie specjalne: {p.Line}"); }
    }
    /// <summary>Alarm pulpitu nad grą (lista alarmów, dźwięk) – np. przerwane albo odrzucone polecenie; po potwierdzeniu znika, bo przyczyna nie trwa.</summary>
    public void Alarm(string tekst, string obiekt = "")
    {
        var e = new EventRecord { Id = ++nrZdarzenia, Czas = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), Obszar = L.Name ?? "SimRail", Stacja = "SimRail",
                                  TypObiektu = "Polecenie", Obiekt = obiekt, Kategoria = "Alarm", Zdarzenie = tekst, Operator = user?.Name ?? "", Zrodlo = "SimRail" };
        void Dodaj() { Alarms.Add(e); Events.Add(e); EventAdded?.Invoke(e); AlarmAdded?.Invoke(e); Beep?.Invoke(); }
        if (ui.CheckAccess()) Dodaj(); else ui.BeginInvoke(Dodaj);
    }
    public void AckAlarm(long id) { }
    public void Login(User u) => user = u;
    public void SetPage(string page)
    {
        var pd = L.Pages.FirstOrDefault(p => p.Id == page);
        postyStrony = pd?.Posts.ToHashSet() ?? new HashSet<string>();
        var nazwa = SystemNadrzedny.Fold(pd?.Name ?? "");
        postStrony = pd == null ? null : pd.Posts.Count == 1 ? pd.Posts[0]
            : pd.Posts.FirstOrDefault(p => SystemNadrzedny.Fold(L.Posts.GetValueOrDefault(p) ?? p) == nazwa)
              ?? pd.Posts.FirstOrDefault(p => nazwa.Length > 0 && nazwa.StartsWith(SystemNadrzedny.Fold(L.Posts.GetValueOrDefault(p) ?? p)));
    }
    public string RequestControl(string post) => null;
    public void ReleaseControl(string post) { }
    public void AnswerControl(string post, bool yes) { }
    public void Phone(string toDesk, string text) { }
    public List<PlanRow> GetPlan() => new();
    public ScoreData GetScore() => new() { Stats = new() };
    public BookData GetBook() => new();
    public void AddBook(string text, string auto) { }
    public EdrData GetEdr() => null;
    public CmdResult EdrCmd(EdrPolecenie p) => new(false, "EDR niedostępny w trybie pulpitu zdalnego SimRail");

    void Nieuzywane() { AlarmAdded?.Invoke(null); AlarmsChanged?.Invoke(); Beep?.Invoke(); SpecialExecuted?.Invoke(); PendingExpired?.Invoke(); Disconnected?.Invoke(null); Reset?.Invoke(); }
}
