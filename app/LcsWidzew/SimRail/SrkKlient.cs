using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using NetMQ;
using NetMQ.Monitoring;
using NetMQ.Sockets;

namespace LcsWidzew.SimRail;

/// <summary>
/// Pulpit zdalny SimRail bez moda w grze: bezpośrednie połączenie z serwerem zależności SRK gry (NetMQ DEALER ↔ ROUTER gry).
/// Serwer SRK otwiera na TCP mod po stronie serwera gry: SimRailLAN ≥ 0.8.21 (<c>[SimRailLAN] SrkAdres</c>, domyślnie
/// tcp://0.0.0.0:51528) albo PortSrk w grze jednoosobowej. Opis protokołu: repozytorium ebis, <c>Protokol-SRK.md</c>.
/// <para>Stany urządzeń (MessagePack <c>ObjectState</c>) trafiają do <see cref="SimRailOdbiornik"/> jako zwykłe obiekty – pulpit
/// zdalny (<see cref="SimRailSession"/>) nie wie, czy dane przyszły od moda SimRailMost, czy z SRK. Polecenia: pojedyncze
/// (<c>[03][02][02][nazwa][Order][numer][posterunek]</c> – jak pulpit EBI gry) i przebiegi (<c>[03][02][0C][początek][Order][numer][koniec]</c>,
/// układ ramek z kodu maszynowego <c>RailNetworking.SendRPCCall</c>, gałąź RouteOrder).</para>
/// <para>Połączenie (0.1.3-srk2, po teście LAN 2026-11-27): SRK milczy, gdy nic się nie zmienia (TrainInfo nie przychodzi
/// co 5 s na serwerze LAN), więc „żyje” = połączenie TCP (monitor NetMQ) + przyjęte powitanie (SceneryAccepted), a nie ruch
/// w ostatnich sekundach – wcześniej klient co 15 s witał się od nowa, a pulpit co chwilę przechodził w „brak danych”.
/// Nazwy: SRK rozróżnia wielkość liter („Nie znaleziono przebiegu: 1803_ko_g10 …”), a mapy SUK z .ebis/zobrazowania mają
/// nazwy małymi literami – właściwą pisownię klient bierze z danych stacji (StationData, kod 39) i z odebranych stanów.</para>
/// <para>Zwolnienia przebiegu (ZD, ZDM…): polecenie pojedyncze na semafor bez posterunku, jak VDReleaseRoute gry.
/// SRK nie sprawdza uprawnień: polecenie przejdzie dla każdego urządzenia na mapie.</para>
/// <para>0.1.5 (Ie-104 / SRK, 2026-12-07): SUK jest tylko interfejsem SRK – po powitaniu typ nastawnicy EBL950 dla każdego
/// posterunku (StationOrder SetInterlockType), tablica przebiegów z wariantami wyłącznie z danych stacji SRK (VD_Data.routes),
/// wariant niezasadniczy w ramce 7 RouteOrder, statusy poleceń 2 → 1/0, komunikaty 35 i stan posterunku 38, przejazdy z pola 19,
/// położenie docelowe przekładanej zwrotnicy z pola 9. Nietestowane w grze: ramka 7, układ ramek 35, typ EBL950 przyjęty przez serwer.</para>
/// <para>Dziennik: %LocalAppData%\SUK\LcsWidzew\srk_klient.log.</para>
/// </summary>
public sealed class SrkKlient : IDisposable
{
    public const string DomyslnyAdres = "tcp://127.0.0.1:51528";
    /// <summary>VDDataWhich.All (-641) – bez Compress, odpowiedź jako zwykły YAML.</summary>
    const int VdAll = -641;
    /// <summary>
    /// Typ nastawnicy (wyliczenie <c>InterlockType</c> z Common.dll gry) wysyłany po powitaniu dla każdego posterunku układu –
    /// SUK steruje stacją jak komputerowe urządzenia EBILock 950. Ramka jak <c>ControlScreenRenderer.SetInterlockType</c> pulpitu EBI
    /// gry (który wysyła „EBI_SR”): <c>[03][02][12 StationOrder][posterunek][01 SetInterlockType][int64 nr][nazwa typu]</c>;
    /// serwer: <c>Enum.TryParse&lt;InterlockType&gt;</c> → „{stacja} - nowy typ nastawnicy”.
    /// </summary>
    public static string TypNastawnicy = "EBL950";

    readonly SimRailOdbiornik odb;
    readonly string adres, nazwaKlienta;
    /// <summary>Posterunki gry układu – jeden albo kilka (pulpit LCS).</summary>
    readonly List<string> stacje;
    readonly HashSet<string> nazwy;
    readonly Func<string, string> rodzajDla, stacjaDla;
    readonly ConcurrentQueue<NetMQMessage> doWyslania = new();
    readonly ConcurrentDictionary<long, TaskCompletionSource<int>> statusy = new();
    /// <summary>nazwa (bez względu na wielkość liter) → pisownia SRK.</summary>
    readonly ConcurrentDictionary<string, string> pisownia = new(StringComparer.OrdinalIgnoreCase);
    readonly int[] licznikKodow = new int[64];
    /// <summary>Bajty odebrane od SRK wg kodu od ostatniego raportu (przepustowość łącza – test 2026-12-07 przez Radmin VPN).</summary>
    readonly long[] bajtyKodow = new long[64];
    DateTime bajtyOd = DateTime.Now;
    Thread watek;
    volatile bool praca, tcp, przyjety, trzebaPowitania, monitorDziala;
    long nrPolecenia = DateTime.UtcNow.Ticks / 10_000;   // numery jak w grze (ms) – unikalne między uruchomieniami
    DateTime ostatni = DateTime.MinValue, czasBaza;
    DateTime lokalBaza;
    double mnoznik = 1;
    bool maCzas;
    int bledyStanu, zajeteWszystkie, zajeteZMapy, stanyWszystkie;
    readonly ConcurrentDictionary<string, string> zajete = new(StringComparer.OrdinalIgnoreCase);   // nazwa → pociągi (wszystkie obiekty SRK, do dziennika)
    /// <summary>Odpytywanie stanów: najwyżej tyle próśb [05] bez odpowiedzi naraz – serwer obsługuje prośby po kolei, więc polecenia
    /// pulpitu (przebieg, zwrotnica) czekają co najwyżej za tyloma (test 2026-12-07: zalew 473 próśb co 10 s → statusy po 17–34 s).</summary>
    const int OdpytujNaraz = 8;
    /// <summary>Najwyżej tyle próśb o stan na sekundę.</summary>
    const double OdpytujNaSekunde = 20;

    public string Adres => adres;
    public long Odebrane { get; private set; }
    public string OstatniBlad { get; private set; } = "";
    /// <summary>Ile nazw z mapy układu ma znaną pisownię SRK (z danych stacji albo stanów).</summary>
    public int ZnanePisownie => nazwy.Count(n => pisownia.ContainsKey(n));
    /// <summary>Połączenie TCP z serwerem SRK i przyjęte powitanie (bez monitora TCP: wiadomość w ostatnich 60 s).</summary>
    public bool Polaczony => praca && (monitorDziala ? tcp && przyjety : (DateTime.Now - ostatni).TotalSeconds < 60);

    /// <param name="nazwy">nazwy obiektów gry z mapy układu – tylko je program zbiera (zmiany przychodzą dla całej mapy)</param>
    /// <param name="rodzajDla">rodzaj obiektu wg układu SUK: zwrotnica / sygnalizator / blokada / wykolejnica / odcinek</param>
    /// <param name="stacje">posterunki gry układu (pobranie danych stacji, filtr pulpitu); pulpit LCS – kilka</param>
    /// <param name="stacjaDla">posterunek obiektu gry (do polecenia i pola Stacja stanu); null/pusty wynik – pierwszy z <paramref name="stacje"/></param>
    public SrkKlient(SimRailOdbiornik odb, string adres, IEnumerable<string> nazwy, Func<string, string> rodzajDla, IEnumerable<string> stacje, Func<string, string> stacjaDla = null)
    {
        this.odb = odb; this.adres = adres.Trim(); this.rodzajDla = rodzajDla; this.stacjaDla = stacjaDla;
        this.stacje = (stacje ?? Enumerable.Empty<string>()).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        this.nazwy = new HashSet<string>(nazwy, StringComparer.OrdinalIgnoreCase);
        // serwer dzieli nazwę klienta po nieznanym separatorze – same litery i cyfry
        nazwaKlienta = "SUK" + new string(Environment.MachineName.Where(char.IsLetterOrDigit).ToArray()) + Environment.ProcessId;
    }

    /// <summary>Posterunek gry obiektu: z układu (kod w identyfikatorze SUK), inaczej pierwszy posterunek układu.</summary>
    string StacjaDla(string nazwaGry)
    {
        string s = null;
        try { s = stacjaDla?.Invoke(nazwaGry); } catch { }
        return !string.IsNullOrEmpty(s) ? s : stacje.FirstOrDefault() ?? "";
    }

    public void Start()
    {
        praca = true;
        Log($"start: {adres}, posterunki „{string.Join("”, „", stacje)}”, nazw z mapy {nazwy.Count}, klient {nazwaKlienta}");
        watek = new Thread(Petla) { IsBackground = true, Name = "SrkKlient" };
        watek.Start();
    }

    public void Dispose() { praca = false; watek?.Join(1500); watek = null; }

    // ------------------------------------------------------------------ dziennik

    static readonly object logBlokada = new();
    static string PlikLogu => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SUK", "LcsWidzew", "srk_klient.log");

    static void Log(string s)
    {
        try
        {
            lock (logBlokada)
            {
                var p = PlikLogu;
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                if (File.Exists(p) && new FileInfo(p).Length > 3_000_000) File.Move(p, p + ".stary", true);
                File.AppendAllText(p, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {s}{Environment.NewLine}");
            }
        }
        catch { }
    }

    // ------------------------------------------------------------------ pętla gniazda (NetMQ – tylko w tym wątku)

    void Petla()
    {
        NetMQMonitor monitor = null;
        Task monitorZadanie = null;
        try
        {
            using var s = new DealerSocket();
            s.Options.Linger = TimeSpan.Zero;
            s.Options.ReconnectInterval = TimeSpan.FromSeconds(1);
            s.Options.ReconnectIntervalMax = TimeSpan.FromSeconds(5);
            try
            {
                monitor = new NetMQMonitor(s, $"inproc://srk-mon-{Guid.NewGuid():N}", SocketEvents.Connected | SocketEvents.Disconnected);
                monitor.Connected += (_, e) => { tcp = true; trzebaPowitania = true; Log($"TCP połączono ({e.Address})"); };
                monitor.Disconnected += (_, e) => { tcp = false; przyjety = false; Log($"TCP rozłączono ({e.Address}) – gniazdo łączy się ponownie samo"); };
                monitorZadanie = monitor.StartAsync();
                monitorDziala = true;
            }
            catch (Exception ex) { Log("monitor TCP niedostępny – połączenie oceniane po ruchu: " + ex.Message); monitorDziala = false; }

            s.Connect(adres);
            if (!monitorDziala) trzebaPowitania = true;
            var ostatniePowitanie = DateTime.MinValue;
            var ostatniRaport = DateTime.Now;
            var msg = new NetMQMessage();
            while (praca)
            {
                if (trzebaPowitania) { trzebaPowitania = false; Powitanie(); ostatniePowitanie = DateTime.Now; }
                while (doWyslania.TryDequeue(out var m)) s.SendMultipartMessage(m);
                if (s.TryReceiveMultipartMessage(TimeSpan.FromMilliseconds(30), ref msg))
                {
                    try { Obsluz(msg); } catch (Exception ex) { OstatniBlad = ex.Message; Log("błąd obsługi wiadomości: " + ex.Message); }
                    msg = new NetMQMessage();
                }
                // stany obiektów mapy po kolei, z kontrolą przepływu (OdpytujNaraz / OdpytujNaSekunde). Odpowiedzi (kod 2) napędzają też
                // symbol odświeżania (Ie-104 § 4 ust. 16) – pulpit nie dorabia „życia” sam
                if (Polaczony && przyjety) Odpytuj();
                // bez monitora TCP: dawna reguła (cisza → powitanie), rzadziej
                if (!monitorDziala && !Polaczony && (DateTime.Now - ostatniePowitanie).TotalSeconds > 30) trzebaPowitania = true;
                // połączone, ale powitanie bez odpowiedzi (serwer SRK jeszcze się nie uruchomił) – ponów co 20 s
                if (monitorDziala && tcp && !przyjety && (DateTime.Now - ostatniePowitanie).TotalSeconds > 20) trzebaPowitania = true;
                if ((DateTime.Now - ostatniRaport).TotalSeconds >= 60) { Raport(); ostatniRaport = DateTime.Now; }
            }
        }
        catch (Exception ex) { OstatniBlad = "SRK: " + ex.Message; Log("pętla zakończona błędem: " + ex); praca = false; }
        finally
        {
            try { monitor?.Stop(); } catch { }
            try { monitorZadanie?.Wait(1000); } catch { }
            try { monitor?.Dispose(); } catch { }
            Log("koniec połączenia");
        }
    }

    void Raport()
    {
        var kody = string.Join(" ", Enumerable.Range(0, licznikKodow.Length).Where(k => licznikKodow[k] > 0).Select(k => $"{k}:{licznikKodow[k]}"));
        Log($"stan: tcp {tcp}, powitanie przyjęte {przyjety}, wiadomości {Odebrane} (kody {kody}), obiektów z mapy w odbiorniku {odb.Obiekty().Count}, " +
            $"pisownia SRK znana dla {ZnanePisownie}/{nazwy.Count}, błędy stanów {bledyStanu}, czas gry {CzasGry()}");
        // przepustowość i opóźnienie drogi serwer → pulpit (test 2026-12-07: polecenia wykonane w SRK od razu, wynik na pulpicie po ~30 s)
        var sek = Math.Max(1, (DateTime.Now - bajtyOd).TotalSeconds);
        var bajty = Enumerable.Range(0, bajtyKodow.Length).Where(k => bajtyKodow[k] > 0).OrderByDescending(k => bajtyKodow[k]).ToList();
        string op;
        lock (wToku)
        {
            op = opoznienieLicz > 0 ? $"śr. {opoznienieSuma / opoznienieLicz / 1000:0.0} s, maks. {opoznienieMax / 1000:0.0} s z {opoznienieLicz} odpowiedzi" : "brak odpowiedzi";
            op += $", bez odpowiedzi w 60 s: {utraconeProsby}, czeka {wToku.Count}";
            opoznienieSuma = opoznienieMax = 0; opoznienieLicz = utraconeProsby = 0;
        }
        Log($"łącze SRK → pulpit: {bajty.Sum(k => bajtyKodow[k]) / sek / 1024:0.0} kB/s (" + string.Join(", ", bajty.Select(k => $"kod {k}: {bajtyKodow[k] / sek / 1024:0.0}")) +
            $"); prośba o stan → odpowiedź: {op}");
        Array.Clear(bajtyKodow); bajtyOd = DateTime.Now;
        var zaj = zajete.ToArray();
        Log($"zajętości wg SRK: stanów odebranych {stanyWszystkie}, z bitem Occupied {zajeteWszystkie} (z mapy {zajeteZMapy}); teraz zajęte ({zaj.Length}): " +
            (zaj.Length == 0 ? "brak" : string.Join(", ", zaj.Take(60).Select(z => z.Value.Length > 0 ? $"{z.Key}[{z.Value}]" : z.Key))) +
            $"; zajęte z mapy w odbiorniku: {string.Join(", ", odb.Obiekty().Where(o => o.Zajety).Select(o => o.Nazwa).Take(60))}");
    }

    void Powitanie()
    {
        Log("powitanie → SRK" + (stacje.Count > 0 ? $", dane stacji „{string.Join("”, „", stacje)}”" : "") + $", prośba o stany {nazwy.Count} obiektów");
        lock (daneOd) daneOd.Clear();
        typWyslany = false;
        doWyslania.Enqueue(Wiad(B(0), B(2), Tekst(LokalneIp()), Tekst(nazwaKlienta), B(0)));
        // dane stacji: lista obiektów z pisownią SRK i tablica przebiegów (odpowiedź kodem 39); potem prośby o stany już właściwymi nazwami
        foreach (var st in stacje) doWyslania.Enqueue(Wiad(B(3), B(2), B(0x14), Tekst(st), Int32(VdAll)));
        // stany wszystkich urządzeń naraz (SectionState „*”: 21 + 33 + 38) – także przejazdów i obiektów spoza mapy
        doWyslania.Enqueue(Wiad(B(5), B(2), Tekst("*")));
        lock (wToku) wToku.Clear();
        // zajętości: test LAN 2026-11-27 – po postawieniu pociągu SRK nie przysłał zmiany (kod 21), więc dalej odpytujemy
        // obiekty mapy (Odpytuj), ale po kilka naraz, nie wszystkie naraz (zalew opóźniał polecenia)
    }

    /// <summary>
    /// Prośby [05] o stan obiektów mapy po kolei (obiekty z niedawnym poleceniem – co druga prośba). Najwyżej
    /// <see cref="OdpytujNaraz"/> bez odpowiedzi; miejsce zwalnia dopiero odpowiedź na TĘ prośbę (kod 2 z tą nazwą) albo 60 s ciszy –
    /// przy opóźnionym łączu pulpit nie dokłada próśb. Czas od prośby do odpowiedzi = opóźnienie drogi serwer → pulpit (raport co 60 s).
    /// </summary>
    void Odpytuj()
    {
        if (nazwy.Count == 0) return;
        var teraz = DateTime.Now;
        lock (wToku)
        {
            foreach (var k in wToku.Where(k => (teraz - k.Value).TotalSeconds > 60).Select(k => k.Key).ToList()) { wToku.Remove(k); utraconeProsby++; }
            if (wToku.Count >= OdpytujNaraz || (teraz - ostatniaProsba).TotalSeconds < 1 / OdpytujNaSekunde) return;
            string n = null;
            if ((licznikZycia & 1) == 1)
            {
                var sl = sledzone.Where(k => (teraz - k.Value).TotalSeconds < 15).Select(k => Gra(k.Key)).Where(k => !wToku.ContainsKey(k))
                                 .OrderBy(k => k, StringComparer.Ordinal).ToList();
                if (sl.Count > 0) n = sl[(int)((licznikZycia / 2) % sl.Count)];
            }
            var lista = nazwyLista ??= nazwy.OrderBy(x => x, StringComparer.Ordinal).ToList();
            for (int i = 0; n == null && i < lista.Count; i++)
            {
                var k = Gra(lista[(int)(licznikOdpytan++ % lista.Count)]);
                if (!wToku.ContainsKey(k)) n = k;
            }
            licznikZycia++;
            if (n == null) return;
            wToku[n] = teraz; ostatniaProsba = teraz;
            doWyslania.Enqueue(Wiad(B(5), B(2), Tekst(n)));
        }
    }
    /// <summary>Odpowiedź (kod 2) na prośbę o stan obiektu – zwalnia miejsce i mierzy opóźnienie.</summary>
    void OdpowiedzNaProsbe(string n)
    {
        if (n == null) return;
        lock (wToku)
        {
            if (!wToku.Remove(n, out var t)) return;
            var ms = (DateTime.Now - t).TotalMilliseconds;
            opoznienieSuma += ms; opoznienieLicz++; opoznienieMax = Math.Max(opoznienieMax, ms);
        }
    }
    List<string> nazwyLista;
    long licznikZycia, licznikOdpytan;
    readonly Dictionary<string, DateTime> wToku = new(StringComparer.OrdinalIgnoreCase);
    DateTime ostatniaProsba = DateTime.MinValue;
    double opoznienieSuma, opoznienieMax; int opoznienieLicz, utraconeProsby;
    string nazwaStanu;

    /// <summary>
    /// Typ nastawnicy <see cref="TypNastawnicy"/> dla każdego posterunku układu – zaraz po przyjęciu powitania (jak pulpit EBI
    /// gry przy każdym połączeniu). Wynik (kod 26) – w <see cref="StanTypu"/>, pokazywany jako status obsługi posterunku.
    /// </summary>
    void WyslijTypNastawnicy()
    {
        if (typWyslany || string.IsNullOrEmpty(TypNastawnicy)) return;
        typWyslany = true;
        foreach (var st in stacje)
        {
            stanTypu[st] = "wysłano";
            var id = Interlocked.Increment(ref nrPolecenia);
            poleceniaTypu[id] = st;
            Log($"polecenie nr {id}: SetInterlockType {TypNastawnicy} dla „{st}”");
            doWyslania.Enqueue(Wiad(B(3), B(2), B(0x12), Tekst(st), B(1), Int64(id), Tekst(TypNastawnicy)));
        }
    }
    volatile bool typWyslany;
    readonly ConcurrentDictionary<long, string> poleceniaTypu = new();
    readonly ConcurrentDictionary<string, string> stanTypu = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Wynik ustawienia typu nastawnicy dla posterunku: „wysłano”, „przyjęte”, „wykonane”, „odrzucone”; brak – nie wysłano.</summary>
    public string StanTypu(string posterunek) => stanTypu.TryGetValue(posterunek ?? "", out var s) ? s : null;

    /// <summary>Stan posterunku z SRK (kod 38 StationStatusInfo): usterki stacji (BreakableCode), dwa bajty i YAML.</summary>
    public sealed record StanPosterunku(string Nazwa, int Usterki, int Bajt1, int Bajt2, string Yaml, DateTime Odebrano);
    readonly ConcurrentDictionary<string, StanPosterunku> stanyPosterunkow = new(StringComparer.OrdinalIgnoreCase);
    public StanPosterunku Posterunek(string nazwa) => stanyPosterunkow.TryGetValue(nazwa ?? "", out var s) ? s : null;
    /// <summary>Posterunki układu, dla których przyszły już dane stacji (kod 39).</summary>
    public bool MaDaneStacji(string nazwa) { lock (daneOd) return daneOd.Contains(nazwa ?? ""); }
    public IReadOnlyList<string> Stacje => stacje;

    /// <summary>Nazwa w pisowni SRK (gdy znana), inaczej bez zmian.</summary>
    string Gra(string n)
    {
        if (string.IsNullOrEmpty(n)) return n;
        if (pisownia.TryGetValue(n, out var p)) return p;
        // koniec przebiegu na szlak „<semafor wjazdowy>kps” i blokada „<semafor>bl” – pisownia z semafora (kn_ekps → Kn_Ekps)
        foreach (var k in new[] { "kps", "bl" })
            if (n.Length > k.Length && n.EndsWith(k, StringComparison.OrdinalIgnoreCase) && pisownia.TryGetValue(n[..^k.Length], out var b)) return b + k;
        return n;
    }

    void Obsluz(NetMQMessage m)
    {
        if (m.FrameCount == 0 || m[0].BufferSize != 1) return;
        ostatni = DateTime.Now; Odebrane++;
        int kod = m[0].Buffer[0];
        if (kod < licznikKodow.Length) { licznikKodow[kod]++; long b = 0; for (int i = 0; i < m.FrameCount; i++) b += m[i].BufferSize; bajtyKodow[kod] += b; }
        // każda wiadomość serwera (stan, czas, ping, pociąg…) = dane z nastawnicy – odświeża symbol kontroli łączności pulpitu
        if (przyjety && kod != 7) odb.ZyjeSrk(CzasGry());
        switch (kod)
        {
            case 0:   // serwer prosi o powitanie (nie zna nas – np. po ponownym starcie)
                Log("SRK prosi o powitanie (HandshakeRequest)");
                trzebaPowitania = true; break;
            case 1:   // SceneryAccepted – powitanie przyjęte
                if (!przyjety) Log("powitanie przyjęte (SceneryAccepted)");
                przyjety = true; OstatniBlad = "";
                WyslijTypNastawnicy();
                break;
            case 2:   // SectionStatus – odpowiedź na prośbę o stan
                for (int i = 1; i < m.FrameCount; i++)
                {
                    nazwaStanu = null;
                    try { Stan(m[i].ToByteArray()); }
                    catch (Exception ex) { if (bledyStanu++ < 20) Log($"stan (kod 2, ramka {i}, {m[i].BufferSize} B) nieczytelny: {ex.Message}"); }
                    OdpowiedzNaProsbe(nazwaStanu);
                }
                break;
            case 21:  // SectionStatusMany – zmiany na żywo, po ramce na urządzenie
                for (int i = 1; i < m.FrameCount; i++)
                {
                    try { Stan(m[i].ToByteArray()); }
                    catch (Exception ex) { if (bledyStanu++ < 20) Log($"stan (kod {kod}, ramka {i}, {m[i].BufferSize} B) nieczytelny: {ex.Message}"); }
                }
                break;
            case 6:   // Ping → Pong z tym samym numerem
                if (m.FrameCount > 1) doWyslania.Enqueue(Wiad(B(6), B(1), m[m.FrameCount - 1].ToByteArray()));
                break;
            case 7: OstatniBlad = "SRK odmówił połączenia (ConnectionRefuse)"; Log(OstatniBlad); break;
            case 24:  // TimeParameters: int64 DateTime.ToBinary, double mnożnik czasu (big-endian)
                if (m.FrameCount > 2 && m[1].BufferSize == 8)
                {
                    czasBaza = DateTime.FromBinary(BinaryPrimitives.ReadInt64BigEndian(m[1].Buffer));
                    var mn = m[2].BufferSize == 8 ? BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64BigEndian(m[2].Buffer)) : 1;
                    mnoznik = double.IsFinite(mn) && mn > 0 && mn < 100 ? mn : 1;
                    lokalBaza = DateTime.Now; maCzas = true;
                }
                break;
            case 26:  // OrderExecutionStatus: [stan 1 B][int64 nr] (SRK-komunikacja-pelna.md); dziennik 2026-11-27 – odwrotnie, więc po rozmiarze ramek
                {
                    long id = 0; int st = -1;
                    for (int i = 1; i < m.FrameCount; i++)
                    {
                        var f = m[i];
                        if (f.BufferSize == 8) id = BinaryPrimitives.ReadInt64BigEndian(f.Buffer);
                        else if (f.BufferSize == 1) st = f.Buffer[0];
                        else if (f.BufferSize == 4) st = BinaryPrimitives.ReadInt32BigEndian(f.Buffer);
                    }
                    var opis = OpisStatusu(st);
                    Log($"status polecenia nr {id}: {st} ({opis})");
                    if (poleceniaTypu.TryGetValue(id, out var stTypu))
                    {
                        stanTypu[stTypu] = opis;
                        if (st != 2) { poleceniaTypu.TryRemove(id, out _); Log($"typ nastawnicy {TypNastawnicy} dla „{stTypu}”: {opis}"); }
                    }
                    if (st == 2) { if (statusy.ContainsKey(id)) przyjete[id] = 0; }
                    else if (statusy.TryRemove(id, out var tcs)) tcs.TrySetResult(st);
                    break;
                }
            case 33:  // RouteExecutionStatus – stan realizacji przebiegu (RouteRealizationState); układ ramek nieustalony – do dziennika
                Log("wynik przebiegu (kod 33): " + string.Join(" | ", Enumerable.Range(1, m.FrameCount - 1).Select(i => Ramka(m[i].ToByteArray()))));
                break;
            case 35:  // StatusInfo – komunikat dla dyżurnego (rozprucie, utrata kontroli, żarówki, licznik osi…)
                StatusInfo(m);
                break;
            case 38:  // StationStatusInfo – stan posterunku
                StanStacji(m);
                break;
            case 39:  // StationData – YAML VD_Data (odpowiedź na DownloadStationData)
                DaneStacji(m);
                break;
        }
    }

    /// <summary>Pisownia nazw z VD_Data („name: 1803_KO_G10”). Po niej prośby o stany jeszcze raz – już nazwami SRK.</summary>
    void DaneStacji(NetMQMessage m)
    {
        if (m.FrameCount < 2) return;
        var surowe = m[1].ToByteArray();
        string yaml;
        try
        {
            if (surowe.Length > 2 && surowe[0] == 0x1f && surowe[1] == 0x8b)
            {
                using var gz = new GZipStream(new MemoryStream(surowe), CompressionMode.Decompress);
                using var r = new StreamReader(gz, Encoding.UTF8); yaml = r.ReadToEnd();
            }
            else yaml = Encoding.UTF8.GetString(surowe);
        }
        catch (Exception ex) { Log("dane stacji nieczytelne: " + ex.Message); return; }
        var st = Regex.Match(yaml, @"^stationName:\s*(.*?)\s*$", RegexOptions.Multiline).Groups[1].Value.Trim('\'', '"');
        if (stacje.Count > 0 && !stacje.Contains(st, StringComparer.OrdinalIgnoreCase))
        { Log($"dane stacji dla „{st}” (oczekiwano „{string.Join("”, „", stacje)}”) – pomijam"); return; }
        // 2026-11-27: kopia danych stacji z SRK do pliku (spis obiektów posterunku – np. czy zwrotnica dorysowana w edytorze w ogóle
        // należy do tego posterunku w SRK)
        try
        {
            var kat = Path.Combine(Path.GetDirectoryName(PlikLogu), "srk_stacje");
            Directory.CreateDirectory(kat);
            var plik = Path.Combine(kat, string.Concat((st.Length > 0 ? st : "bez_nazwy").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)) + ".yaml");
            File.WriteAllText(plik, yaml, Encoding.UTF8);
        }
        catch { }
        try
        {
            var kat = CzytajKatalog(yaml, st);
            katalog[st] = kat;
            wersjaKatalogu++;
            Log($"tablica przebiegów SRK „{st}”: {kat.Count} wpisów (pociągowe {kat.Count(p => p.Rodzaj == "P")}, manewrowe {kat.Count(p => p.Rodzaj == "M")}, " +
                $"inne {kat.Count(p => p.Rodzaj == null)}; zasadnicze {kat.Count(p => p.Domyslny)}, wariantowe {kat.Count(p => !p.Domyslny)})");
        }
        catch (Exception ex) { Log("katalog przebiegów SRK nieczytelny: " + ex.Message); }
        int nowe = 0;
        foreach (Match x in Regex.Matches(yaml, @"^[ \t]*(?:-[ \t]*)?name:[ \t]*(.+?)[ \t]*$", RegexOptions.Multiline))
        {
            var n = x.Groups[1].Value.Trim().Trim('\'', '"');
            if (n.Length == 0) continue;
            wDanychPosterunkow[n] = 0;   // także obiekty spoza mapy SUK (przejazdy) – polecenia z nazwą posterunku
            if (!nazwy.Contains(n)) continue;
            if (!pisownia.TryGetValue(n, out var stara) || stara != n) nowe++;
            pisownia[n] = n;
        }
        int inne = nazwy.Count(n => pisownia.TryGetValue(n, out var p) && p != n);
        Log($"dane stacji „{st}”: {yaml.Length} znaków, pisownia SRK dla {ZnanePisownie}/{nazwy.Count} nazw mapy ({inne} różni się wielkością liter)" +
            (stacje.Count == 0 ? "" : st.Length == 0 ? " – UWAGA: pusta odpowiedź, sprawdź nazwę posterunku w mapie" : ""));
        // po danych wszystkich posterunków: nazwy z mapy, których SRK nie podał w żadnym (obiekt spoza posterunków albo zła nazwa)
        lock (daneOd) { daneOd.Add(st); if (daneOd.Count >= Math.Max(1, stacje.Count)) { var brak = nazwy.Where(n => !pisownia.ContainsKey(n)).OrderBy(n => n).ToList();
            if (brak.Count > 0) Log($"UWAGA: w danych posterunków SRK nie ma {brak.Count} nazw z mapy (polecenia dla nich SRK może pominąć): {string.Join(", ", brak.Take(80))}"); } }
    }
    readonly HashSet<string> daneOd = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Nazwy z mapy, które SRK podał w danych któregoś posterunku (zwrotnice bocznic, np. z_GW_22, bywają poza nimi).</summary>
    readonly ConcurrentDictionary<string, byte> wDanychPosterunkow = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Obiekty, którym niedawno wysłano polecenie – ich stany idą do dziennika przez 15 s (czy SRK przestawił zwrotnicę).</summary>
    readonly ConcurrentDictionary<string, DateTime> sledzone = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Surowe pola położenia zwrotnicy (8 polecone, 9 wizualizacja, 10, 12 iglice) – zmiany do dziennika, wykrywanie przestawiania.</summary>
    readonly ConcurrentDictionary<string, (int polecone, int v, int p10, int iglice)> surowePoprz = new(StringComparer.OrdinalIgnoreCase);

    static string OpisStatusu(int st) => st switch { 2 => "przyjęte", 1 => "wykonane", 0 => "odrzucone", _ => $"stan {st}" };
    readonly ConcurrentDictionary<long, byte> przyjete = new();

    /// <summary>StatusInfoCode (Common.dll) – komunikaty SRK dla dyżurnego (kod 35).</summary>
    static readonly string[] StatusInfoNazwy =
    {
        "polecenie specjalne bez inicjacji", "polecenie specjalne – brak warunków", "KSR: zwrotnica nie jest rozpruta", "rozprucie",
        "rozprucie – utrata kontroli przy zajęciu", "utrata kontroli położenia", "utrata kontroli", "nieoczekiwane wygaszenie sygnału zezwalającego",
        "awaria światła zabraniającego", "awaria światła zezwalającego", "błąd licznika osi", "uszkodzenie żarówki zabraniającej podstawowej",
        "uszkodzenie żarówki zabraniającej zapasowej", "uszkodzenie obu żarówek zabraniających", "uszkodzenie żarówki zezwalającej",
        "uszkodzenie żarówki zezwalającej przy próbie podania", "uszkodzenie żarówki wskaźnika niekrytycznego", "uszkodzenie żarówki wskaźnika krytycznego",
        "uszkodzenie żarówki prędkości", "uszkodzenie żarówki pasa", "nadmiarowe wyświetlenie sygnału", "naprawienie żarówki podstawowej zabraniającej",
        "naprawienie żarówki podstawowej zezwalającej", "naprawienie żarówki zapasowej", "naprawienie obu żarówek", "wykryte cofanie na szlaku",
        "przywrócenie kontroli", "przywrócenie kontroli położenia", "skasowanie rozprucia", "licznik osi sprawny", "utrata kontroli zajętości",
        "przywrócenie kontroli zajętości", "dodany numer pociągu", "odrzucone dodanie numeru pociągu", "uaktualnienie danych pociągu",
        "usunięcie numeru pociągu", "odrzucone usunięcie numeru pociągu", "dodanie wpisu dziennika", "aktualizacja wpisu dziennika",
        "przesunięcie pociągu z wyzwalacza", "brak określenia kolejki docelowej", "zmiana parzystości numeru", "brak potwierdzenia telegramu",
    };
    /// <summary>Komunikaty 35, które są usterką / stanem awaryjnym (Ie-104: alarm), a nie zwykłym zdarzeniem.</summary>
    static readonly HashSet<int> StatusInfoAlarm = new() { 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 25, 30 };

    /// <summary>
    /// Kod 35 StatusInfo: <c>[StatusInfoCode][posterunek][YAML][…]</c> (SRK-komunikacja-pelna.md; ramki po kodzie nienagrane – układ
    /// przypuszczalny, dlatego kod liczbowy szukany po rozmiarze ramki, a teksty zbierane wszystkie). Komunikat idzie do zdarzeń pulpitu.
    /// </summary>
    void StatusInfo(NetMQMessage m)
    {
        int kod = -1; var teksty = new List<string>();
        for (int i = 1; i < m.FrameCount; i++)
        {
            var b = m[i].ToByteArray();
            if (kod < 0 && b.Length is 1 or 4) { kod = b.Length == 1 ? b[0] : BinaryPrimitives.ReadInt32BigEndian(b); continue; }
            teksty.Add(Ramka(b).Replace("\r", "").Trim());
        }
        var nazwa = kod >= 0 && kod < StatusInfoNazwy.Length ? StatusInfoNazwy[kod] : $"komunikat {kod}";
        var post = teksty.FirstOrDefault(t => t.Length > 0 && !t.Contains('\n') && !t.Contains(':')) ?? "";
        var reszta = string.Join("; ", teksty.Where(t => t != post && t.Length > 0).Select(t => t.Replace("\n", ", ")));
        Log($"komunikat SRK (35): {kod} {nazwa}, posterunek „{post}”{(reszta.Length > 0 ? ": " + reszta : "")}");
        if (stacje.Count > 0 && post.Length > 0 && !stacje.Contains(post, StringComparer.OrdinalIgnoreCase)) return;   // komunikat innego posterunku
        odb.DodajKomunikatSrk(new SimRailOdbiornik.KomunikatSrk(DateTime.Now, CzasGry(), kod, nazwa, post, reszta, StatusInfoAlarm.Contains(kod)));
    }

    /// <summary>Kod 38 StationStatusInfo: nazwa, int32 BreakableCode, bajt, bajt, YAML (Name, SpecialOrder, RadioStop, StoppedAllSignals…).</summary>
    void StanStacji(NetMQMessage m)
    {
        if (m.FrameCount < 2) return;
        var nazwa = Encoding.UTF8.GetString(m[1].ToByteArray());
        int usterki = m.FrameCount > 2 && m[2].BufferSize == 4 ? BinaryPrimitives.ReadInt32BigEndian(m[2].Buffer) : -1;
        int b1 = m.FrameCount > 3 && m[3].BufferSize == 1 ? m[3].Buffer[0] : -1;
        int b2 = m.FrameCount > 4 && m[4].BufferSize == 1 ? m[4].Buffer[0] : -1;
        var yaml = m.FrameCount > 5 ? Encoding.UTF8.GetString(m[5].ToByteArray()) : "";
        var nowy = new StanPosterunku(nazwa, usterki, b1, b2, yaml, DateTime.Now);
        if (!stanyPosterunkow.TryGetValue(nazwa, out var stary) || stary.Usterki != usterki || stary.Bajt1 != b1 || stary.Bajt2 != b2 || stary.Yaml != yaml)
            if (stacje.Count == 0 || stacje.Contains(nazwa, StringComparer.OrdinalIgnoreCase))
                Log($"stan posterunku „{nazwa}” (38): usterki {usterki}, bajty {b1}/{b2}, {yaml.Replace("\r", "").Replace("\n", " ")}");
        stanyPosterunkow[nazwa] = nowy;
    }

    string CzasGry() => maCzas ? (czasBaza + TimeSpan.FromTicks((long)((DateTime.Now - lokalBaza).Ticks * mnoznik))).ToString("yyyy-MM-dd HH:mm:ss") : "";

    // ------------------------------------------------------------------ stan urządzenia

    static readonly (int Bit, string Nazwa)[] BasicFlagi = { (1, "Unknown"), (2, "Occupied"), (4, "Local"), (8, "Broken"), (16, "NoControl"), (32, "WaitingForFirstTrain"), (64, "SkippingInsulatedCircuit"), (128, "CounterResetRequest") };
    static readonly (int Bit, string Nazwa)[] RouteFlagi = { (1, "ChoosedRoute"), (2, "ConfirmedInRoute"), (4, "ConfirmingRoute"), (8, "Confirmed"), (16, "TimeRelease"), (32, "TrainRoute"), (64, "ShuntingRoute"), (128, "Signal"), (256, "SubsidiarySignal"), (512, "SelfActive"), (1024, "NoLights"), (2048, "SelfRepeat"), (4096, "AutomaticRouteSet"), (8192, "BuildingRoute") };
    static readonly (int Bit, string Nazwa)[] BlockFlagi = { (1, "NoPositionControl"), (2, "Broken"), (4, "PointLock"), (8, "Stopped"), (16, "GlobalStopped"), (32, "WithoutOccupancyControl"), (64, "Overlap"), (128, "FlankProtection"), (256, "IndividualClose") };

    static string Flagi(int v, (int Bit, string Nazwa)[] t) => string.Join(", ", t.Where(f => (v & f.Bit) != 0).Select(f => f.Nazwa));

    /// <summary>ObjectState (tablica 20 pól): 0 name, 1 basicState, 2 routeState, 3 blockingState, 4 lineBlockState, 6 deviceState,
    /// 8 switchPosition, 9 switchPositionVisualization, 12 switchBladePosition, 17 trains.</summary>
    void Stan(byte[] dane)
    {
        if (dane.Length == 0 || MsgPack.Czytaj(dane) is not object[] a || a.Length < 18 || a[0] is not string n) return;
        nazwaStanu = n;
        stanyWszystkie++;
        // dziennik zajętości – wszystkie obiekty SRK, także spoza mapy (czy SRK w ogóle zna zajętość pociągów na serwerze LAN)
        bool zajety = (I(a[1]) & 2) != 0;
        var poc = a[17] is object[] lp0 ? string.Join(",", lp0.Select(x => x?.ToString()).Where(x => !string.IsNullOrEmpty(x))) : "";
        if (zajety)
        {
            zajeteWszystkie++; if (nazwy.Contains(n)) zajeteZMapy++;
            if (!zajete.ContainsKey(n)) Log($"zajęcie wg SRK: {n}{(poc.Length > 0 ? $" – pociąg {poc}" : "")}{(nazwy.Contains(n) ? "" : " (spoza mapy SUK)")}");
            zajete[n] = poc;
        }
        else if (zajete.TryRemove(n, out _)) Log($"zwolnienie wg SRK: {n}");
        stanPrzebiegu[n] = I(a[2]);   // także odcinki spoza mapy – do wyszukania przebiegu nastawionego w grze (zwolnienia)
        // przejazd (CrossingStateStruct, pole 19: [V tu, V dalej, sygnały, rogatki wjazdowe, wyjazdowe, stan ogólny, tory wyłączone]) –
        // przejazdy nie są w mapie nazw SUK (pulpit dobiera je po kilometrze z nazwy), więc idą do odbiornika wszystkie
        if (a.Length > 19 && a[19] is object[] cs && cs.Length >= 6 && (I(cs[2]) | I(cs[3]) | I(cs[4]) | I(cs[5])) != 0)
        {
            odb.WstrzyknijSrk(new SimRailOdbiornik.Obiekt(n, "przejazd", (I(a[1]) & 2) != 0, Flagi(I(a[1]), BasicFlagi), Flagi(I(a[2]), RouteFlagi), Flagi(I(a[3]), BlockFlagi),
                                                          "", poc, I(a[2]), I(a[3]), -1, I(cs[5]), Stacja: StacjaDla(n),
                                                          SzczegolyPrzejazdu: $"s={I(cs[2])};wj={I(cs[3])};wy={I(cs[4])};c={((I(a[2]) & (2 | 8)) != 0 ? 1 : 0)}",
                                                          Bs: I(a[1]), Dev: I(a[6])), CzasGry());
            if (nazwy.Contains(n)) pisownia[n] = n;
            return;
        }
        if (!nazwy.Contains(n)) return;
        pisownia[n] = n;   // pisownia SRK z samego stanu
        int basic = I(a[1]), route = I(a[2]), block = I(a[3]), lb = I(a[4]);
        var rodzaj = rodzajDla(n) ?? "odcinek";
        string zw = "", cel = "", ostatnie = "";
        if (rodzaj is "zwrotnica" or "wykolejnica")
        {
            int v = I(a[9]), iglice = I(a[12]), polecone = I(a[8]);
            // faza przestawiania wg srk_klient.log (Koluszki, 2026-12-07 06:38–06:47, z1991, z1999, z2177): w ruchu SRK podaje
            // polecone 0 i iglice 0, wizualizację = położenie docelowe, pole 10 = dotychczasowe; po ok. 1,5–2,5 s polecone i iglice
            // = nowe położenie, a wizualizacja wraca do 0 (w spoczynku zawsze 0). Wcześniej (rano 7.12) przyjąłem odwrotnie
            // – pulpit pokazywał w ruchu od razu nowe położenie, a „NoDir” dopiero po dojściu iglic.
            var surowe = (polecone, v, I(a[10]), iglice);
            if (!surowePoprz.TryGetValue(n, out var sp) || sp != surowe)
            {
                if (sp != default) Log($"zwrotnica {n}: polecone {polecone}, wizualizacja {v}, pole10 {surowe.Item3}, iglice {iglice}");
                surowePoprz[n] = surowe;
            }
            bool wRuchu = polecone == 0 && iglice == 0 && v is 3 or 4;
            // zwrotnica nigdy nie przestawiana: 8, 9 i 12 = 0, położenie tylko w polu 10 (switchPositionLastKnown) – test 2026-12-07,
            // bez tego pulpit pokazywał brak kontroli (miganie), choć SRK zna położenie
            int p10 = I(a[10]);
            int p = wRuchu ? 0 : polecone is 3 or 4 ? polecone : iglice is 3 or 4 ? iglice : v is 3 or 4 ? v : p10 is 3 or 4 ? p10 : 0;
            zw = p == 3 ? "Plus" : p == 4 ? "Minus" : "NoDir";
            // w ruchu SRK podaje położenie docelowe (wizualizacja) i dotychczasowe (pole 10 switchPositionLastKnown) – pulpit
            // rysuje przekładanie z tych danych, nie zgaduje celu
            cel = wRuchu ? (v == 3 ? "Plus" : "Minus") : "";
            int ost = I(a[10]);
            ostatnie = ost == 3 ? "Plus" : ost == 4 ? "Minus" : "";
        }
        var pociagi = a[17] is object[] lp ? string.Join(",", lp.Select(x => x?.ToString()).Where(x => !string.IsNullOrEmpty(x))) : "";
        if (sledzone.TryGetValue(n, out var od) && (DateTime.Now - od).TotalSeconds < 15)
            Log($"stan po poleceniu: {n} ({rodzaj}){(zw.Length > 0 ? $" położenie {zw} (polecone {I(a[8])}, wizualizacja {I(a[9])}, iglice {I(a[12])})" : "")}" +
                $", podstawowy [{Flagi(basic, BasicFlagi)}], przebieg [{Flagi(route, RouteFlagi)}], blokowanie [{Flagi(block, BlockFlagi)}]");
        odb.WstrzyknijSrk(new SimRailOdbiornik.Obiekt(n, rodzaj, (basic & 2) != 0, Flagi(basic, BasicFlagi), Flagi(route, RouteFlagi), Flagi(block, BlockFlagi),
                                                      zw, pociagi, route, block, rodzaj == "blokada" ? lb : -1, -1, Stacja: StacjaDla(n),
                                                      Bs: basic, Dev: I(a[6]), Cel: cel, Ostatnie: ostatnie, SpecInit: I(a[7])), CzasGry());
    }

    static int I(object o) => o switch { null => 0, bool b => b ? 1 : 0, string => 0, object[] => 0, Dictionary<object, object> => 0, byte[] => 0, _ => Convert.ToInt32(o) };

    // ------------------------------------------------------------------ polecenia

    static readonly Dictionary<string, byte> Ordery = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Close"] = 1, ["RevokeClose"] = 2, ["Plus"] = 3, ["Minus"] = 4, ["PlusDespiteOccupiedCircuit"] = 5, ["MinusDespiteOccupiedCircuit"] = 6,
        ["SkippingOccupiedCircuitInit"] = 7, ["SkippingOccupiedCircuitConfirm"] = 8, ["SkippingOcupiedCircuitCancel"] = 9,
        ["RemoveBrokenSwitchAlertInit"] = 10, ["RemoveBrokenSwitchAlertConfirm"] = 11, ["RemoveNoDirectionControlAlert"] = 12,
        ["Stop"] = 13, ["RevokeStop"] = 14, ["LocalControl"] = 15, ["RevokeLocalControl"] = 16, ["GlobalStop"] = 17,
        ["RevokeGlobalStopInit"] = 18, ["RevokeGlobalStopConfirm"] = 19, ["RevokeGlobalStopWithoutConfirmation"] = 20,
        ["TrainRoute"] = 21, ["ShuntingRoute"] = 22, ["StopSignal"] = 23, ["SubsidiarySignalInit"] = 24, ["SubsidiarySignalConfirm"] = 25,
        ["SubsidiarySignalWithW24Init"] = 26, ["SubsidiarySignalWithW24Confirm"] = 27, ["RevokeSubsidiarySignal"] = 28,
        ["ForceReleaseTrainRoute"] = 29, ["ForceReleaseShuntingRoute"] = 30, ["ForceInstantRouteReleaseInit"] = 31, ["ForceInstantRouteReleaseConfirm"] = 32,
        ["ForceReleaseRestOfRouteInit"] = 33, ["ForceReleaseRestOfRouteConfirm"] = 34, ["TimeRouteReleaseInit"] = 35, ["TimeRouteReleaseConfirm"] = 36,
        ["SelfControl"] = 37, ["RevokeSelfControl"] = 38, ["ChooseBlockDirection"] = 39, ["RevokeChooseBlockDirection"] = 40, ["BlockDirectionApproval"] = 41,
        ["StartingBlock"] = 42, ["EndindgBlock"] = 43, ["ReleaseBlockDirection"] = 44, ["ChangeBlockDirection"] = 45, ["BlockDirectionChangePermission"] = 46,
        ["RevokeChangeBlockDirection"] = 47, ["OppositeDirectionDeparture"] = 48, ["RevokeOppositeDirectionDeparture"] = 49,
        ["ManualStartingBlockInit"] = 50, ["ManualStartingBlockConfirm"] = 51, ["ManualEndingBlockInit"] = 52, ["ManualEndingBlockConfirm"] = 53,
        ["ManualTrainTailInit"] = 54, ["ManualTrainTailConfirm"] = 55, ["EmergencyBlockDirectionChangeInit"] = 56, ["EmergencyBlockDirectionChangeConfirm"] = 57,
        ["ResetMoreBlockRequestsInit"] = 58, ["ResetMoreBlocksRequestConfirm"] = 59, ["ResetMoreBlocksApprovalInit"] = 60, ["ResetMoreBlocksApprovalConfirm"] = 61,
        ["EmergencyChooseBlockDirectionInit"] = 62, ["EmergencyChooseBlockDirectionConfirm"] = 63, ["EmergencyBlockDirectionApprovalInit"] = 64,
        ["EmergencyBlockDirectionApprovalConfirm"] = 65, ["EmergencyReleaseBlockDirectionInit"] = 66, ["EmergencyReleaseBlockDirectionConfirm"] = 67,
        ["EmergencyBlockUnblockInit"] = 68, ["EmergencyBlockUnblockConfirm"] = 69, ["ResetOneBlock"] = 70, ["AxleCounterResetInit"] = 71, ["AxleCounterResetConfirm"] = 72,
        ["RevokeSpecialInit"] = 73, ["OpenCrossing"] = 74, ["CloseCrossing"] = 75, ["EmergencyCloseCrossing"] = 76, ["SwitchOffTOP"] = 77,
        ["ManualReleaseCrossingRouteConfirmation"] = 78, ["ManualCloseInPlus"] = 79, ["ManualCloseInMinus"] = 80, ["RevokeManualClose"] = 81,
        ["OppositeDirRide"] = 82, ["RevokeOppositeDirRide"] = 83, ["LineBlockInExitDir"] = 84, ["LineBlockInEntryDir"] = 85, ["SubsidiarySignalWithRoute"] = 86,
        ["MechanicalCloseInPlus"] = 87, ["MechanicalCloseInMinus"] = 88, ["RevokeMechanicalClose"] = 89, ["ReserveTrainRoute"] = 90, ["ReserveShuntRoute"] = 91,
        ["ReleaseRouteReservation"] = 92, ["CloseEntryBarriers"] = 93, ["CloseExitBarriers"] = 94, ["OpenEntryBarriers"] = 95, ["OpenExitBarriers"] = 96,
        ["StopBarriersSwitching"] = 97, ["ConfirmSpecialInit"] = 98, ["PlusDespiteOccupiedCircuitInit"] = 99, ["MinusDespiteOccupiedCircuitInit"] = 100,
        ["AutomaticRouteSetting"] = 101, ["RevokeAutomaticRouteSetting"] = 102, ["RevokeSpeiclaInitSecond"] = 103, ["SetOverlap"] = 104,
        ["SetFlankProtection"] = 105, ["ReleaseOverlap"] = 106, ["ReleaseFlankProtection"] = 107, ["ManualReleaseSectionWhenInTimeRelease"] = 108,
        ["ManualReleaseSection"] = 109, ["ResetAxleCounterOnLineTrack"] = 110, ["ResetAxleCounterOnLineTrackRequest"] = 111, ["SelfControlInternal"] = 112,
        ["SetRoute"] = 113, ["ForbiddenEntryIntoTunel"] = 114, ["RevokeForbiddenEntryIntoTunel"] = 115, ["SkipProtection"] = 116,
        ["ChooseRoute"] = 117, ["RevokeChooseRoute"] = 118, ["RouteWillBeSet"] = 119,
    };

    /// <summary>Polecenie w postaci protokołu moda SimRailMost (pola „kod”, „nazwa”, „order”…) → ramki SRK.</summary>
    public (bool Ok, string Msg) Polecenie(Dictionary<string, object> pola)
    {
        if (!praca) return (false, "Brak połączenia z serwerem SRK" + (OstatniBlad.Length > 0 ? $" ({OstatniBlad})" : ""));
        if (!Polaczony) return (false, $"Serwer SRK {adres} nie odpowiada ({(tcp ? "powitanie nieprzyjęte" : "brak połączenia TCP")}) – polecenie niewysłane");
        string P(string k) => pola.TryGetValue(k, out var v) ? v?.ToString() ?? "" : "";
        var kod = P("kod");
        double zwloka = pola.TryGetValue("zwloka", out var z) && z != null ? Convert.ToDouble(z) : 0;
        switch (kod)
        {
            case "IndividualOrder":
                return Pojedyncze(Gra(P("nazwa")), P("order"), P("potem"), zwloka);
            case "RouteOrder":
                {
                    var zw = pola.TryGetValue("zwrotnice", out var lz) && lz is IEnumerable<string> l ? l : Enumerable.Empty<string>();
                    var rodzaj = P("rodzaj") == "M" ? "M" : "P";
                    var wariant = Wariant(P("wariant"), Gra(P("start")), Gra(P("koniec")), rodzaj, zw.Select(z => { var q = z.Split('='); return q.Length == 2 ? Gra(q[0]) + "=" + q[1] : z; }));
                    return Przebieg(Gra(P("start")), Gra(P("koniec")), rodzaj == "M" ? "ShuntingRoute" : "TrainRoute", null, 0, wariant);
                }
            case "RouteSpecial":   // przypuszczenie: zwolnienia tą samą ramką co przebieg (początek, Order, koniec)
                return Zwolnienie(Gra(P("start")), Gra(P("koniec")), P("rodzaj"), P("order"), P("potem"), zwloka);
            case "RouteCatalog":
                return KatalogDoPliku();
            case "StationOrder":
                return Stacyjne(P("posterunek"), P("order"), P("argument"));
            default:
                return (false, $"SRK: polecenie {kod} nieobsługiwane");
        }
    }

    (bool, string) Pojedyncze(string nazwa, string order, string potem, double zwloka)
    {
        if (!Ordery.TryGetValue(order, out var o)) return (false, $"SRK: nieznane polecenie gry {order}");
        var stacja = StacjaDla(nazwa);
        // 2026-11-27: zwrotnice bocznic GW (GW_21, z_GW_22, GW_23) są w SRK, ale poza danymi każdego posterunku – polecenie z nazwą
        // posterunku (jak pulpit EBI) nic nie daje. Dla takich obiektów ramka bez posterunku, jak Networking.SendDevideOrder
        // (i przypuszczalnie VDSetSwitchPosition trybu deweloperskiego) – przypuszczenie, że serwer szuka wtedy urządzenia po nazwie.
        bool bezPosterunku = daneOd.Count > 0 && !wDanychPosterunkow.ContainsKey(nazwa);
        byte[][] Ramki(byte ord) => bezPosterunku ? new[] { B(3), B(2), B(2), Tekst(nazwa), B(ord), NR }
                                                  : new[] { B(3), B(2), B(2), Tekst(nazwa), B(ord), NR, Tekst(stacja) };
        var gdzie = bezPosterunku ? "bez posterunku – obiekt spoza danych posterunków SRK" : stacja;
        // diagnostyka: stan obiektu z SRK zaraz po poleceniu i po 2 i 6 s (przestawienie zwrotnicy trwa kilka sekund)
        sledzone[nazwa] = DateTime.Now;
        foreach (var ms in new[] { 300, 2000, 6000 })
            _ = Task.Delay(ms).ContinueWith(_ => doWyslania.Enqueue(Wiad(B(5), B(2), Tekst(nazwa))));
        var w = Wyslij(Ramki(o), $"{order} {nazwa} ({gdzie})");
        if (w.Ok && !string.IsNullOrEmpty(potem) && Ordery.TryGetValue(potem, out var o2))
            _ = Task.Delay(TimeSpan.FromSeconds(zwloka)).ContinueWith(_ => Wyslij(Ramki(o2), $"{potem} {nazwa} ({gdzie})", czekaj: false));
        return w;
    }

    /// <summary>StationOrder (Common.dll) – polecenia dla całego posterunku (RPC 18).</summary>
    static readonly Dictionary<string, byte> PoleceniaStacji = new(StringComparer.OrdinalIgnoreCase)
    {
        ["SetInterlockType"] = 1, ["ResetInterlock"] = 2, ["ResetAllAxleCountersInit"] = 3, ["ResetAllAxleCountersConfirm"] = 4, ["VoltageOff"] = 5, ["VoltageOn"] = 6,
        ["SteeringOff"] = 7, ["SteeringOn"] = 8, ["ResetSpecialOrder"] = 9, ["DeleteWaitingForFirstRideFlag"] = 10, ["SetGlobalBrake"] = 11, ["UnsetGlobalBrake"] = 12,
        ["SwitchInterlock"] = 13, ["RestartBothInterlocks"] = 14, ["SetSemaphorGlobalStop"] = 15, ["UnsetSemaphorGlobalStop"] = 16, ["SetSwitchesGlobalStop"] = 17,
        ["UnsetSwitchesGlobalStop"] = 18, ["UnsetSwitchesGlobalStopInit"] = 19, ["UnsetSwitchesGlobalStopConfirm"] = 20, ["StationHeadOrder"] = 21,
        ["ResetStationToDefaults"] = 22, ["SetTunelClose"] = 23, ["UnsetTunelClose"] = 24, ["RestoreDevicesWorkAbility"] = 25, ["RouteOrder"] = 26,
        ["DisconnectFromRBC"] = 27, ["ConnectToRBC"] = 28, ["AxleCounterOrder"] = 29, ["SetSemaphorStopSignal"] = 30, ["SetAutomaticRouteSetting"] = 31,
        ["UnsetAutomaticRouteSetting"] = 32, ["ANPRJAreaOrder"] = 33,
    };

    /// <summary>
    /// Polecenie posterunku: <c>[03][02][12][posterunek][StationOrder][int64 nr]</c> (+ argument tekstowy, jak typ nastawnicy).
    /// Pusty posterunek – wszystkie posterunki układu, po kolei.
    /// </summary>
    (bool, string) Stacyjne(string posterunek, string order, string argument)
    {
        if (!PoleceniaStacji.TryGetValue(order ?? "", out var o)) return (false, $"SRK: nieznane polecenie posterunku {order}");
        var lista = string.IsNullOrEmpty(posterunek) ? stacje : new List<string> { posterunek };
        if (lista.Count == 0) return (false, "SRK: brak posterunku polecenia");
        bool ok = true; var wyn = new List<string>();
        foreach (var st in lista)
        {
            var ramki = new List<byte[]> { B(3), B(2), B(0x12), Tekst(st), B(o), NR };
            if (!string.IsNullOrEmpty(argument)) ramki.Add(Tekst(argument));
            var w = Wyslij(ramki.ToArray(), $"{order} posterunek „{st}”");
            ok &= w.Ok; wyn.Add(w.Msg);
        }
        return (ok, string.Join("; ", wyn));
    }

    (bool, string) Przebieg(string start, string koniec, string order, string potem, double zwloka, PrzebiegSrk wariant = null)
    {
        if (string.IsNullOrEmpty(koniec)) return (false, "SRK: przebieg bez końca (wyjazd na szlak, koniec nieznany) – jeszcze nieobsługiwany, podaj semafor końcowy");
        if (!Ordery.TryGetValue(order, out var o)) return (false, $"SRK: nieznane polecenie gry {order}");
        // wariant spoza zasadniczego: ramka 7 = YAML List<PrzebiegPojedynczySRK> tego wpisu tablicy SRK (serwer: wybrany wariant zamiast
        // domyślnego – z typów ramki w NetworkSerwer, nie z testu); zasadniczy – bez ramki 7, jak pulpit EBI gry
        var ramki = new List<byte[]> { B(3), B(2), B(0x0C), Tekst(start), B(o), NR, Tekst(koniec) };
        var opis = $"{order} {start} → {koniec}";
        if (wariant != null && !wariant.Domyslny && wariant.Yaml.Length > 0)
        {
            ramki.Add(Tekst(wariant.Yaml));
            opis += $", wariant {wariant.Id} [{string.Join(" ", wariant.Zwrotnice ?? new())}]";
        }
        else if (wariant != null) opis += $", wariant zasadniczy {wariant.Id}";
        var w = Wyslij(ramki.ToArray(), opis);
        if (w.Ok && !string.IsNullOrEmpty(potem) && Ordery.TryGetValue(potem, out var o2))
            _ = Task.Delay(TimeSpan.FromSeconds(zwloka)).ContinueWith(_ => Wyslij(new[] { B(3), B(2), B(0x0C), Tekst(start), B(o2), NR, Tekst(koniec) }, $"{potem} {start} → {koniec}", czekaj: false));
        return w;
    }

    /// <summary>
    /// Zwolnienia przebiegu i odwołanie polecenia specjalnego (ZD, ZDM, ZDP, ZDPP, ZCZ, OPS) – to, co dla SRK robił mod SimRailMost:
    /// „ForceRelease” (ZD) → ForceReleaseTrainRoute / ForceReleaseShuntingRoute wg rodzaju przebiegu, a koniec nieznany (przebieg
    /// nastawiony w grze albo nie z tego pulpitu) – z katalogu przebiegów SRK (dane stacji): przebieg od tego semafora, którego
    /// elementy SRK pokazuje jako nastawione.
    /// </summary>
    (bool, string) Zwolnienie(string start, string koniec, string rodzaj, string order, string potem, double zwloka)
    {
        if (string.IsNullOrEmpty(start)) return (false, "SRK: brak semafora początkowego przebiegu");
        if (!Ordery.ContainsKey(order) && order != "ForceRelease") return (false, $"SRK: nieznane polecenie gry {order}");
        // 2026-12-07: ramka przebiegu [03][02][0C][początek][Order][numer][koniec] z ForceRelease… – SRK jej nie wykonywał (test
        // w Koluszkach). Gra (LuaStaticMappings.VDReleaseRoute, okno F9 SimRailLAN – zwalnia od razu) wysyła polecenie pojedyncze
        // na semafor początkowy, bez końca i bez posterunku: [03][02][02][semafor][Order][numer], Order 29 ForceReleaseTrainRoute
        // albo 30 ForceReleaseShuntingRoute (wg rodzaju przebiegu) – odczytane z kodu gry (Cpp2IL, ISIL). Ta sama postać dla
        // pozostałych poleceń przebiegowych (ZDP / ZDPP, ZCZ, OPS) – przypuszczenie.
        if (rodzaj is not ("P" or "M")) rodzaj = RodzajZSygnalu(start);
        if (rodzaj is not ("P" or "M") && string.IsNullOrEmpty(koniec)) rodzaj = NastawionyOd(start, null).Rodzaj;
        if (order == "ForceRelease") order = rodzaj == "M" ? "ForceReleaseShuntingRoute" : "ForceReleaseTrainRoute";
        var o = Ordery[order];
        byte[][] Ramki(byte ord) => new[] { B(3), B(2), B(2), Tekst(start), B(ord), NR };
        var w = Wyslij(Ramki(o), $"{order} {start} (zwolnienie – polecenie na semafor, jak VDReleaseRoute)");
        if (w.Ok && !string.IsNullOrEmpty(potem) && Ordery.TryGetValue(potem, out var o2))
            _ = Task.Delay(TimeSpan.FromSeconds(zwloka)).ContinueWith(_ => Wyslij(Ramki(o2), $"{potem} {start} (zwolnienie – polecenie na semafor)", czekaj: false));
        return w;
    }

    /// <summary>Rodzaj przebiegu od semafora wg jego stanu w SRK (flagi TrainRoute / ShuntingRoute); null – nieznany.</summary>
    string RodzajZSygnalu(string start)
    {
        if (!stanPrzebiegu.TryGetValue(start, out var r)) return null;
        return (r & 64) != 0 ? "M" : (r & 32) != 0 ? "P" : null;
    }

    /// <summary>Przebieg z katalogu SRK od <paramref name="start"/>, którego elementy mają flagi Confirmed / ConfirmedInRoute (największy udział).</summary>
    (string Koniec, string Rodzaj, string Opis) NastawionyOd(string start, string rodzaj)
    {
        var kandydaci = katalog.Values.SelectMany(l => l)
            .Where(p => string.Equals(p.Start, start, StringComparison.OrdinalIgnoreCase) && p.Rodzaj != null && (rodzaj == null || p.Rodzaj == rodzaj)).ToList();
        if (kandydaci.Count == 0)
            return (null, null, katalog.IsEmpty ? $"SRK: brak katalogu przebiegów (dane stacji nieodebrane) – podaj semafor końcowy przebiegu od {start}"
                                                : $"SRK: w katalogu nie ma przebiegu{(rodzaj == "M" ? " manewrowego" : rodzaj == "P" ? " pociągowego" : "")} od {start} – podaj semafor końcowy");
        var ocena = kandydaci.Select(p =>
        {
            var el = p.Elementy.Where(e => !string.Equals(e, p.Start, StringComparison.OrdinalIgnoreCase) && !string.Equals(e, p.Koniec, StringComparison.OrdinalIgnoreCase)).ToList();
            int n = el.Count(e => stanPrzebiegu.TryGetValue(e, out var r) && (r & (2 | 8)) != 0);
            return (p, n, udzial: el.Count == 0 ? 0 : (double)n / el.Count);
        }).Where(x => x.n > 0).OrderByDescending(x => x.udzial).ThenByDescending(x => x.n).ToList();
        if (ocena.Count == 0) return (null, null, $"SRK: od {start} nie widać nastawionego przebiegu (brak elementów w przebiegu) – podaj semafor końcowy");
        var b = ocena[0];
        return (b.p.Koniec, b.p.Rodzaj, $"{start} → {b.p.Koniec} ({(b.p.Rodzaj == "M" ? "manewrowy" : "pociągowy")}, {b.n} elementów w przebiegu)");
    }

    /// <summary>
    /// Przebieg z tablicy SRK (dane stacji, sekcja „routes”: semafor → lista <c>PrzebiegSRK</c>): jeden wpis = jeden wariant pary
    /// semaforów. Rodzaj P / M (null – inny, np. SygnałZastępczy), <c>default</c> – wariant zasadniczy, Id – <c>id</c> pierwszego
    /// <c>PrzebiegPojedynczySRK</c>, zwrotnice („z1985=Plus”), elementy, i <see cref="Yaml"/> – lista <c>routes</c> tego wpisu jako
    /// samodzielny YAML (aliasy rozwinięte) do ramki 7 RouteOrder (wybór wariantu).
    /// </summary>
    sealed record PrzebiegSrk(string Start, string Koniec, string Rodzaj, List<string> Elementy, string Typ = "", bool Domyslny = false, string Id = "",
                              List<string> Zwrotnice = null, string Yaml = "", string Posterunek = "");
    /// <summary>Katalog przebiegów SRK: posterunek → przebiegi (z danych stacji).</summary>
    readonly ConcurrentDictionary<string, List<PrzebiegSrk>> katalog = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Stan przebiegowy (pole 2 ObjectState) wszystkich obiektów SRK, także spoza mapy SUK (odcinki przebiegu).</summary>
    readonly ConcurrentDictionary<string, int> stanPrzebiegu = new(StringComparer.OrdinalIgnoreCase);

    static int Wciecie(string l) { int k = 0; while (k < l.Length && l[k] == ' ') k++; return k; }
    static string Wartosc(string v) => v.Trim().Trim('\'', '"');

    /// <summary>
    /// Tablica przebiegów z VD_Data (wyjście YamlDotNet serwera): <c>routes:</c> → <c>  semafor:</c> → <c>  - type/start/end/routes/default</c>
    /// (wpis <c>PrzebiegSRK</c>, wcięcie 2) → <c>    routes:</c> → <c>    - id:…</c> (<c>PrzebiegPojedynczySRK</c>, pola z wcięciem 6).
    /// Kotwice YAML (<c>&amp;oN</c>) są wspólne dla całego dokumentu – lista wariantu wysyłana osobno ma aliasy (<c>*oN</c>) rozwinięte.
    /// </summary>
    static List<PrzebiegSrk> CzytajKatalog(string yaml, string posterunek = "")
    {
        var wynik = new List<PrzebiegSrk>();
        var linie = yaml.Replace("\r", "").Split('\n');
        var kotwice = Kotwice(linie);
        int i = Array.FindIndex(linie, l => l.TrimEnd() == "routes:");
        if (i < 0) return wynik;
        int koniecSekcji = i + 1;
        while (koniecSekcji < linie.Length && (linie[koniecSekcji].Length == 0 || char.IsWhiteSpace(linie[koniecSekcji][0]))) koniecSekcji++;
        for (int j = i + 1; j < koniecSekcji; j++)
        {
            if (!linie[j].StartsWith("  - ") ) continue;
            // wpis PrzebiegSRK: od „  - ” do następnego „  - ” albo klucza semafora („  nazwa:”)
            int k = j + 1;
            while (k < koniecSekcji && Wciecie(linie[k]) > 2 || k < koniecSekcji && linie[k].Length == 0) k++;
            string typ = "", start = "", koniec = ""; bool domyslny = false;
            int rOd = -1, rDo = -1;
            for (int q = j; q < k; q++)
            {
                var l = q == j ? "    " + linie[q][4..] : linie[q];
                if (Wciecie(l) != 4) continue;
                var m = Regex.Match(l, @"^    (type|start|end|default|routes):\s*(.*)$");
                if (!m.Success) continue;
                var v = Wartosc(m.Groups[2].Value);
                switch (m.Groups[1].Value)
                {
                    case "type": typ = v; break;
                    case "start": start = v; break;
                    case "end": koniec = v; break;
                    case "default": domyslny = v.Equals("true", StringComparison.OrdinalIgnoreCase); break;
                    case "routes":
                        rOd = q + 1; rDo = rOd;
                        while (rDo < k && (Wciecie(linie[rDo]) > 4 || linie[rDo].StartsWith("    - ") || linie[rDo].Length == 0)) rDo++;
                        break;
                }
            }
            j = k - 1;
            if (start.Length == 0 || koniec.Length == 0) continue;
            var blok = rOd >= 0 ? linie[rOd..rDo].Where(l => l.Length > 0).Select(l => l.Length >= 4 ? l[4..] : l.TrimStart()).ToList() : new List<string>();
            var id = blok.Select(l => Regex.Match(l, @"^- id:\s*(\S+)")).FirstOrDefault(x => x.Success)?.Groups[1].Value ?? "";
            var zw = new List<string>(); var el = new List<string>();
            for (int q = 0; q < blok.Count; q++)
            {
                var mk = Regex.Match(blok[q], @"^  (switches|includedElements):\s*$");
                if (!mk.Success) continue;
                for (q++; q < blok.Count && blok[q].StartsWith("  - "); q++)
                {
                    var t = blok[q][4..];
                    if (mk.Groups[1].Value == "includedElements") { el.Add(Wartosc(t)); continue; }
                    var mz = Regex.Match(t, @"^(.+?):\s*(\S+)\s*$");
                    if (mz.Success) zw.Add($"{Wartosc(mz.Groups[1].Value)}={(mz.Groups[2].Value.Equals("Plus", StringComparison.OrdinalIgnoreCase) ? "Plus" : "Minus")}");
                }
                q--;
            }
            var rodzaj = typ switch { "Pociągowy" => "P", "Manewrowy" => "M", _ => null };
            wynik.Add(new PrzebiegSrk(start, koniec, rodzaj, el, typ, domyslny, id, zw, RozwinAliasy(blok, kotwice), posterunek));
        }
        return wynik;
    }

    /// <summary>Kotwice YAML dokumentu: „&amp;oN” → węzeł (linie głębiej wcięte pod kotwicą, z usuniętym wspólnym wcięciem).</summary>
    static Dictionary<string, List<string>> Kotwice(string[] linie)
    {
        var k = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        for (int i = 0; i < linie.Length; i++)
        {
            var m = Regex.Match(linie[i], @"^( *)(?:- |[^:]+:\s*)&(\S+)\s*$");
            if (!m.Success) continue;
            int baza = m.Groups[1].Length;
            var blok = new List<string>();
            for (int j = i + 1; j < linie.Length && linie[j].Length > 0 && (Wciecie(linie[j]) > baza || linie[j].StartsWith(new string(' ', baza) + "- ") && !linie[i].TrimStart().StartsWith("- ")); j++)
                blok.Add(linie[j]);
            if (blok.Count == 0) continue;
            int min = blok.Min(Wciecie);
            k[m.Groups[2].Value] = blok.Select(l => l[min..]).ToList();
        }
        return k;
    }

    /// <summary>Lista wariantu jako samodzielny YAML: aliasy „- *oN” / „klucz: *oN” zastąpione treścią kotwicy (kotwice „&amp;oN” usunięte).</summary>
    static string RozwinAliasy(List<string> blok, Dictionary<string, List<string>> kotwice)
    {
        var sb = new StringBuilder();
        foreach (var l0 in blok)
        {
            var l = Regex.Replace(l0, @"(^ *- |: *)&\S+\s*$", "$1").TrimEnd();
            var ma = Regex.Match(l, @"^( *)(- |[^:]+: *)\*(\S+)\s*$");
            if (ma.Success && kotwice.TryGetValue(ma.Groups[3].Value, out var w))
            {
                var wc = ma.Groups[1].Value;
                if (ma.Groups[2].Value == "- ")
                {
                    sb.Append(wc).Append("- ").Append(w[0]).Append('\n');
                    foreach (var x in w.Skip(1)) sb.Append(wc).Append("  ").Append(x).Append('\n');
                }
                else
                {
                    sb.Append(wc).Append(ma.Groups[2].Value.TrimEnd()).Append('\n');
                    foreach (var x in w) sb.Append(wc).Append("  ").Append(x).Append('\n');
                }
                continue;
            }
            sb.Append(l).Append('\n');
        }
        return sb.ToString();
    }

    /// <summary>Wersja tablicy przebiegów SRK – rośnie przy każdych nowych danych stacji (pulpit przelicza wtedy swoją tablicę).</summary>
    public int WersjaKatalogu => wersjaKatalogu;
    volatile int wersjaKatalogu;

    /// <summary>
    /// Tablica przebiegów SRK dla pulpitu (polecenie „RouteCatalog”) – plik JSON w formacie katalogu moda SimRailMost
    /// (<c>przebiegi: [{start, koniec, typ, id, zw, domyslny, posterunek}]</c>), odpowiedź = ścieżka pliku. Tylko przebiegi
    /// pociągowe i manewrowe; dopiero gdy przyszły dane wszystkich posterunków układu.
    /// </summary>
    (bool, string) KatalogDoPliku()
    {
        lock (daneOd) if (daneOd.Count < Math.Max(1, stacje.Count)) return (false, $"SRK: tablica przebiegów jeszcze nieodebrana ({daneOd.Count}/{Math.Max(1, stacje.Count)} posterunków)");
        var przebiegi = katalog.Values.SelectMany(l => l).Where(p => p.Rodzaj != null)
            .Select(p => new Dictionary<string, object>
            {
                ["start"] = p.Start, ["koniec"] = p.Koniec, ["typ"] = p.Rodzaj, ["id"] = p.Id, ["zw"] = p.Zwrotnice ?? new List<string>(),
                ["domyslny"] = p.Domyslny, ["posterunek"] = p.Posterunek, ["typSrk"] = p.Typ,
            }).ToList();
        var plik = Path.Combine(Path.GetDirectoryName(PlikLogu), "srk_stacje", "tablica_przebiegow_srk.json");
        Directory.CreateDirectory(Path.GetDirectoryName(plik));
        File.WriteAllText(plik, System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object> { ["zrodlo"] = "SRK " + adres, ["wersja"] = wersjaKatalogu, ["przebiegi"] = przebiegi },
                                                                          new System.Text.Json.JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        return (true, plik);
    }

    /// <summary>Wariant z tablicy SRK: po Id, a bez Id – po początku, końcu, rodzaju i zestawie położeń zwrotnic.</summary>
    PrzebiegSrk Wariant(string id, string start, string koniec, string rodzaj, IEnumerable<string> zwrotnice)
    {
        var wszystkie = katalog.Values.SelectMany(l => l).ToList();
        if (!string.IsNullOrEmpty(id)) return wszystkie.FirstOrDefault(p => p.Id == id);
        var zw = new HashSet<string>(zwrotnice ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        if (zw.Count == 0) return null;
        return wszystkie.FirstOrDefault(p => string.Equals(p.Start, start, StringComparison.OrdinalIgnoreCase) && string.Equals(p.Koniec, koniec, StringComparison.OrdinalIgnoreCase)
                                             && p.Rodzaj == rodzaj && zw.SetEquals(p.Zwrotnice ?? new()));
    }

    /// <summary>Znacznik ramki numeru polecenia (porównanie referencji).</summary>
    static readonly byte[] NR = new byte[0];

    /// <summary>Ramka <see cref="NR"/> = miejsce na numer polecenia (int64 BE). Czeka do 2 s na OrderExecutionStatus.</summary>
    (bool Ok, string Msg) Wyslij(byte[][] ramki, string opis, bool czekaj = true)
    {
        var id = Interlocked.Increment(ref nrPolecenia);
        var gotowa = new NetMQMessage();
        foreach (var f in ramki) gotowa.Append(ReferenceEquals(f, NR) ? Int64(id) : f);
        var tcs = new TaskCompletionSource<int>();
        statusy[id] = tcs;
        Log($"polecenie nr {id}: {opis}");
        doWyslania.Enqueue(gotowa);
        if (!czekaj) return (true, "");
        // OrderExecutionStatus: 2 przyjęte, potem 1 wykonane / 0 odrzucone. Wynik końcowy bywa później niż 2 s (przestawienie
        // zwrotnic) albo wcale – wtedy pulpit pokazuje tylko to, co SRK potwierdził, a stan urządzeń i tak idzie ze stanów obiektów
        if (tcs.Task.Wait(TimeSpan.FromSeconds(2)))
        {
            przyjete.TryRemove(id, out _);
            var st = tcs.Task.Result;
            return (st != 0, $"SRK: {opis} – {OpisStatusu(st)} (nr {id})");
        }
        statusy.TryRemove(id, out _);
        if (przyjete.TryRemove(id, out _)) return (true, $"SRK: {opis} – przyjęte, wynik w stanach urządzeń (nr {id})");
        return (true, $"SRK: {opis} – wysłano, SRK nie potwierdził przyjęcia (nr {id})" + (Polaczony ? "" : "; serwer SRK nie odpowiada"));
    }

    // ------------------------------------------------------------------ ramki

    static NetMQMessage Wiad(params byte[][] ramki)
    {
        var m = new NetMQMessage();
        foreach (var r in ramki) m.Append(r);
        return m;
    }
    static byte[] B(byte b) => new[] { b };
    static byte[] Tekst(string s) => Encoding.UTF8.GetBytes(s ?? "");
    static byte[] Int64(long v) { var b = new byte[8]; BinaryPrimitives.WriteInt64BigEndian(b, v); return b; }
    static byte[] Int32(int v) { var b = new byte[4]; BinaryPrimitives.WriteInt32BigEndian(b, v); return b; }
    /// <summary>Ramka do dziennika: tekst, liczba albo MessagePack.</summary>
    static string Ramka(byte[] b)
    {
        if (b.Length is 1 or 4 or 8) return Liczba(b);
        if (b.Length > 0 && b.All(c => c >= 32 || c == 9)) return Encoding.UTF8.GetString(b);
        try { return Pokaz(MsgPack.Czytaj(b)); } catch { return BitConverter.ToString(b.Take(48).ToArray()); }
    }
    static string Pokaz(object o) => o switch { null => "nil", object[] a => "[" + string.Join(", ", a.Select(Pokaz)) + "]", Dictionary<object, object> d => "{" + string.Join(", ", d.Select(kv => Pokaz(kv.Key) + ": " + Pokaz(kv.Value))) + "}", byte[] bb => $"bin{bb.Length}", _ => o.ToString() };
    static string Liczba(byte[] b) => b.Length switch { 1 => b[0].ToString(), 4 => BinaryPrimitives.ReadInt32BigEndian(b).ToString(), 8 => BinaryPrimitives.ReadInt64BigEndian(b).ToString(), _ => BitConverter.ToString(b) };

    static string LokalneIp()
    {
        try { return Dns.GetHostAddresses(Dns.GetHostName()).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork)?.ToString() ?? "127.0.0.1"; }
        catch { return "127.0.0.1"; }
    }
}

/// <summary>Minimalny dekoder MessagePack (tylko odczyt): tablice → object[], mapy → Dictionary, liczby, teksty, bool, nil, bin.</summary>
static class MsgPack
{
    public static object Czytaj(byte[] d) { int i = 0; return Element(d, ref i); }

    static object Element(byte[] d, ref int i)
    {
        byte b = d[i++];
        if (b <= 0x7f) return (int)b;
        if (b >= 0xe0) return (int)(sbyte)b;
        if ((b & 0xf0) == 0x80) return Mapa(d, ref i, b & 0x0f);
        if ((b & 0xf0) == 0x90) return Tablica(d, ref i, b & 0x0f);
        if ((b & 0xe0) == 0xa0) return Str(d, ref i, b & 0x1f);
        switch (b)
        {
            case 0xc0: return null;
            case 0xc2: return false;
            case 0xc3: return true;
            case 0xc4: return Bin(d, ref i, d[i++]);
            case 0xc5: { int n = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(i)); i += 2; return Bin(d, ref i, n); }
            case 0xc6: { int n = (int)BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(i)); i += 4; return Bin(d, ref i, n); }
            case 0xca: { var v = BinaryPrimitives.ReadSingleBigEndian(d.AsSpan(i)); i += 4; return (double)v; }
            case 0xcb: { var v = BinaryPrimitives.ReadDoubleBigEndian(d.AsSpan(i)); i += 8; return v; }
            case 0xcc: return (int)d[i++];
            case 0xcd: { int v = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(i)); i += 2; return v; }
            case 0xce: { long v = BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(i)); i += 4; return v; }
            case 0xcf: { var v = (long)BinaryPrimitives.ReadUInt64BigEndian(d.AsSpan(i)); i += 8; return v; }
            case 0xd0: return (int)(sbyte)d[i++];
            case 0xd1: { int v = BinaryPrimitives.ReadInt16BigEndian(d.AsSpan(i)); i += 2; return v; }
            case 0xd2: { int v = BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(i)); i += 4; return v; }
            case 0xd3: { long v = BinaryPrimitives.ReadInt64BigEndian(d.AsSpan(i)); i += 8; return v; }
            case 0xd9: return Str(d, ref i, d[i++]);
            case 0xda: { int n = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(i)); i += 2; return Str(d, ref i, n); }
            case 0xdb: { int n = (int)BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(i)); i += 4; return Str(d, ref i, n); }
            case 0xdc: { int n = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(i)); i += 2; return Tablica(d, ref i, n); }
            case 0xdd: { int n = (int)BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(i)); i += 4; return Tablica(d, ref i, n); }
            case 0xde: { int n = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(i)); i += 2; return Mapa(d, ref i, n); }
            case 0xdf: { int n = (int)BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(i)); i += 4; return Mapa(d, ref i, n); }
            case 0xd4: i += 2; return null;   // fixext – nieużywane w ObjectState
            case 0xd5: i += 3; return null;
            case 0xd6: i += 5; return null;
            case 0xd7: i += 9; return null;
            case 0xd8: i += 17; return null;
            case 0xc7: { int n = d[i]; i += 2 + n; return null; }   // ext 8/16/32 – pomijane
            case 0xc8: { int n = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(i)); i += 3 + n; return null; }
            case 0xc9: { int n = (int)BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(i)); i += 5 + n; return null; }
            default: throw new System.IO.InvalidDataException($"MessagePack: nieobsługiwany bajt 0x{b:X2}");
        }
    }

    static object[] Tablica(byte[] d, ref int i, int n) { var a = new object[n]; for (int k = 0; k < n; k++) a[k] = Element(d, ref i); return a; }
    static Dictionary<object, object> Mapa(byte[] d, ref int i, int n)
    {
        var m = new Dictionary<object, object>();
        for (int k = 0; k < n; k++) { var kl = Element(d, ref i) ?? ""; m[kl] = Element(d, ref i); }
        return m;
    }
    static string Str(byte[] d, ref int i, int n) { var s = Encoding.UTF8.GetString(d, i, n); i += n; return s; }
    static byte[] Bin(byte[] d, ref int i, int n) { var b = d.AsSpan(i, n).ToArray(); i += n; return b; }
}
