// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Collections.Concurrent;

namespace Lcs.Jzh;

/// <summary>
/// Pulpit JZH-111 na grze SimRail (decyzja właściciela 2026-12-11: zależności liczy pulpit JZH, łącze – tylko mod SimRailMost).
/// Gra jest „polem”: podaje zajętość obwodów torowych i położenie zwrotnic, a pulpit wysyła do niej to, co nastawiły jego
/// zależności:
/// <list type="bullet">
/// <item>zwrotnica – Plus / Minus w chwili rozpoczęcia przekładania; przekładanie kończy meldunek gry (nie czas);</item>
/// <item>sygnał zezwalający – przebieg do gry (RouteOrder) od semafora początkowego do końcowego (przebieg złożony – po odcinku
///       między kolejnymi sygnalizatorami), ze zwrotnicami ułożonymi przez JZH; sygnał Stój przed wjazdem pociągu – StopSignal;</item>
/// <item>przebieg zwolniony rozkazem (Zw od razu, Zcz po 120 s) – zwolnienie w grze (ForceRelease / ForceReleaseShuntingRoute);</item>
/// <item>STOP / Zw sygnalizatora i zwrotnicy – Stop / RevokeStop; Sz / NSz – sygnał zastępczy gry, puszczenie – odwołanie.</item>
/// </list>
/// Sygnałów zezwalających gra nie poda bez własnego przebiegu w SRK – dlatego przebieg idzie do gry; gdy go odrzuci, pulpit
/// zgłasza niezgodność (JZH pokazuje sygnał zezwalający, gra – Stój). Obiekty bez przypisania (<see cref="Kostka.ObiektGry"/>,
/// <see cref="JzhProjekt.OdcinkiGry"/>) działają jak bez gry (czas przekładania, zajętość od instruktora).
/// </summary>
public sealed class PolaczenieGry : IDisposable
{
    const int RsConfirmedInRoute = 2, RsConfirmed = 8, RsSignal = 128, RsSubsidiary = 256;
    /// <summary>Zwrotnica bez meldunku położenia docelowego po tylu sekundach – alarm, przekładanie przerwane.</summary>
    public const double LimitPrzekladania = 15;
    /// <summary>Po tylu sekundach od wysłania przebiegu sprawdzana jest zgodność sygnału w grze.</summary>
    const double LimitSygnalu = 8;
    /// <summary>Dane z gry starsze niż tyle sekund nie są przenoszone na pulpit.</summary>
    const double Swiezosc = 15;

    public readonly Zaleznosci Z;
    public readonly MostGry M;
    readonly ConcurrentQueue<(string Tekst, bool Alarm)> wiadomosci = new();
    readonly Dictionary<OdcinekStan, string[]> obwody = new();
    readonly Dictionary<ZwrotnicaStan, DateTime> ruchOd = new();
    readonly Dictionary<SygnalizatorStan, (Syg Sygnal, bool Sz, bool Zamk)> poprzSyg = new();
    readonly Dictionary<ZwrotnicaStan, bool> poprzZamk = new();
    readonly Dictionary<ZwrotnicaStan, bool> poprzNoCtrl = new();
    /// <summary>Odcinek przebiegu czekający na wysłanie do gry.</summary>
    sealed record DoWyslania(PrzebiegStan R, Kostka A, Kostka B, List<(Kostka Zw, Pol P)> Zw);
    readonly List<DoWyslania> kolejka = new();
    readonly Dictionary<ZwrotnicaStan, DateTime> rozkazZwr = new(), ulozona = new();
    readonly Dictionary<string, int> poprzBlok = new();
    DateTime ostatniPrzebieg = DateTime.MinValue;
    /// <summary>Zegar (testy podstawiają własny).</summary>
    public Func<DateTime> Teraz = () => DateTime.Now;
    /// <summary>
    /// Pulpit Domino gry: przebieg to przycisk początku, a po 1 s przycisk końca (mod). Następny przebieg dopiero po tylu sekundach,
    /// inaczej przyciski dwóch przebiegów się mieszają.
    /// </summary>
    const double OdstepPrzebiegow = 2.5;
    /// <summary>Gra podaje zadane położenie zwrotnicy jeszcze przed końcem przekładania – przebieg nie wcześniej niż tyle s po rozkazie i po meldunku.</summary>
    const double PoRozkazie = 4, PoUlozeniu = 2;
    sealed class Wyslany { public List<(string S, string K, string R)> Odcinki = new(); public DateTime Kiedy; public bool Sprawdzony; public HashSet<ZwrotnicaStan> Oddane = new(); }
    readonly Dictionary<PrzebiegStan, Wyslany> wyslane = new();

    public PolaczenieGry(Zaleznosci z, MostGry m)
    {
        Z = z; M = m;
        foreach (var (odc, lista) in z.P.OdcinkiGry ?? new())
            if (z.Odcinki.TryGetValue(odc, out var o))
                obwody[o] = lista.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        z.PolozenieZGry = ZGry;
        z.ZajetoscNieznana = BezZajetosci;
        z.UtwierdzonaPozaPulpitem = UtwierdzonaWGrze;
        z.ZwalnianaWGrze = Zwalniana;
        z.ZwrotnicaRusza += Rusza;
        PrzejmijBlokady();
        powtarzacze = z.P.Kostki.SelectMany(k => k.Powtarzacze ?? new()).Where(p => p.ObiektGry != null).ToList();
        foreach (var s in z.Sygnalizatory.Values) poprzSyg[s] = (s.Sygnal, s.Sz, s.Zamkniety);
        foreach (var w in z.Zwrotnice.Values) { poprzZamk[w] = w.Zamknieta; poprzNoCtrl[w] = false; }
        sprzedPolaczenia = z.Przebiegi.ToList();
    }

    public void Dispose()
    {
        Z.ZwrotnicaRusza -= Rusza;
        OddajBlokady();
        foreach (var p in powtZGry) Z.SygnalySasiada.Remove(p);
        if (Z.PolozenieZGry == ZGry) Z.PolozenieZGry = null;
        if (Z.ZajetoscNieznana == BezZajetosci) Z.ZajetoscNieznana = null;
        if (Z.UtwierdzonaPozaPulpitem == UtwierdzonaWGrze) Z.UtwierdzonaPozaPulpitem = null;
        if (Z.ZwalnianaWGrze == Zwalniana) Z.ZwalnianaWGrze = null;
    }

    // ───────── przebiegi po ponownym uruchomieniu pulpitu ─────────

    /// <summary>Plik z przebiegami wysłanymi do gry; null – bez zapamiętywania.</summary>
    public string PlikPrzebiegow;
    /// <summary>Migawka moda przychodzi w częściach co 2 s – odtwarzanie dopiero, gdy na pewno jest cała.</summary>
    const double CzekajNaMigawke = 5;
    DateTime? daneOd;
    bool odtworzone;
    string zapisane = "";
    DateTime zapisaneO = DateTime.MinValue;

    bool? Utwierdzona(ZwrotnicaStan z) => M[z.K.ObiektGry] is { Pn: >= 0 } g ? (g.Pn & (RsConfirmedInRoute | RsConfirmed)) != 0 : null;

    /// <summary>
    /// Przebiegi nastawione z pulpitu przed jego zamknięciem albo rozłączeniem z grą: gra dalej je trzyma, więc wracają na pulpit
    /// (bez ponownego wysyłania). O tym, czy przebieg jeszcze jest, decyduje utwierdzenie zwrotnic i sygnał w grze.
    /// </summary>
    void OdtworzPrzebiegi()
    {
        if (odtworzone || PlikPrzebiegow == null) return;
        daneOd ??= Teraz();
        if ((Teraz() - daneOd.Value).TotalSeconds < CzekajNaMigawke) return;
        odtworzone = true;
        foreach (var s in PamiecPrzebiegow.Wczytaj(PlikPrzebiegow, Z.P.Nazwa, Teraz()))
        {
            var nazwa = $"{s.Pocz} – {s.Koniec}";
            var w = new Wyslany { Kiedy = Teraz(), Sprawdzony = true, Odcinki = s.Gra.Select(x => (x[0], x[1], x[2])).ToList() };
            // pulpit był tylko rozłączony z grą – przebieg został
            if (Z.Przebiegi.FirstOrDefault(x => x.Pocz.Nazwa == s.Pocz && x.Koniec.Nazwa == s.Koniec && x.Manewrowy == s.Manewrowy) is { } jest) { wyslane.TryAdd(jest, w); continue; }
            if (!GraTrzyma(s)) { Z.Komunikuj($"Gra: przebiegu {nazwa} gra już nie trzyma – nie odtworzony."); continue; }
            if (Z.Odtworz(s) is not { } r) { Z.Komunikuj($"Gra: przebieg {nazwa} jest w grze, ale nie udało się go odtworzyć na pulpicie.", true); continue; }
            wyslane[r] = w;
            NadrobPrzejazd(r);
            foreach (var (sg, _, _) in r.Sygnaly) poprzSyg[sg] = (sg.Sygnal, sg.Sz, sg.Zamkniety);
            Z.Komunikuj($"Gra: przebieg {r.Opis} odtworzony (nastawiony przed ponownym połączeniem).");
        }
    }

    /// <summary>
    /// Gra trzyma zapisany przebieg: zwrotnice utwierdzone od pierwszej niezwolnionej do końca drogi, wszystkie w jego położeniach. Sama
    /// jedna zgodna zwrotnica nie wystarcza – może leżeć w innym przebiegu gry. Przebieg, w który pociąg jeszcze nie wjechał,
    /// musi też mieć stan przebiegu na sygnalizatorze początkowym.
    /// </summary>
    bool GraTrzyma(ZapisPrzebiegu s)
    {
        const int przebieg = RsConfirmedInRoute | RsConfirmed | RsSignal;
        var start = Z.Obiekt(s.Pocz) is { } p && M[p.ObiektGry] is { Pn: >= 0 } g ? g : null;
        var znane = s.Zwr.Select(x => (Z: Z.Zwrotnice.Values.FirstOrDefault(z => z.Nazwa == x.Key), Plus: x.Value))
            .Where(x => x.Z != null && Utwierdzona(x.Z) != null).ToList();
        if (znane.Count == 0) return start != null && (start.Pn & przebieg) != 0;
        var reszta = znane.SkipWhile(x => Utwierdzona(x.Z) != true).ToList();
        if (reszta.Count == 0 || reszta.Any(x => Utwierdzona(x.Z) != true || PolZGry(x.Z.K, M[x.Z.K.ObiektGry].Zwrotnica) != (x.Plus ? Pol.Plus : Pol.Minus))) return false;
        bool wjazd = s.Wykorzystany || reszta.Count < znane.Count || znane.Any(x => x.Z.Odc?.Zajety == true);
        return wjazd || start == null || (start.Pn & przebieg) != 0;
    }

    /// <summary>Przebiegi nastawione na pulpicie, zanim połączył się z grą.</summary>
    List<PrzebiegStan> sprzedPolaczenia;

    /// <summary>Przebieg nastawiony przed połączeniem i nieznany grze: pulpit go nie wysyła (sytuacja w grze mogła się zmienić), tylko zgłasza.</summary>
    void ZglosNiewyslane()
    {
        if (sprzedPolaczenia == null || PlikPrzebiegow != null && !odtworzone) return;
        foreach (var r in sprzedPolaczenia.Where(r => Z.Przebiegi.Contains(r) && !wyslane.ContainsKey(r)))
            Z.Komunikuj($"Gra: przebieg {r.Opis} nastawiono przed włączeniem „Gra” – gra go nie dostała. Zwolnij go i nastaw ponownie.", true);
        sprzedPolaczenia = null;
    }

    readonly Dictionary<SygnalizatorStan, (DateTime Od, bool Zgloszony)> obce = new();
    /// <summary>Tyle sekund sygnał zezwalający w grze bez przebiegu na pulpicie, zanim pulpit to zgłosi (gra gasi go z opóźnieniem).</summary>
    const double CzasObcego = 5;

    /// <summary>Przebieg tylko w grze: sygnał zezwalający na sygnalizatorze, od którego pulpit nie ma przebiegu. Pulpit go tylko zgłasza.</summary>
    void ZglosObcePrzebiegi()
    {
        if (PlikPrzebiegow != null && !odtworzone) return;
        foreach (var s in Z.Sygnalizatory.Values)
        {
            if (M[s.K.ObiektGry] is not { Pn: > 0 } g || (g.Pn & RsSignal) == 0 || Z.Przebiegi.Any(r => r.Sygnaly.Any(x => x.S == s))) { obce.Remove(s); continue; }
            if (!obce.TryGetValue(s, out var o)) { obce[s] = (Teraz(), false); continue; }
            if (o.Zgloszony || (Teraz() - o.Od).TotalSeconds < CzasObcego) continue;
            obce[s] = (o.Od, true);
            Z.Komunikuj($"Gra: {s.K.Opis} ma w grze sygnał zezwalający, a pulpit nie ma przebiegu od {s.Nazwa} – zbędny przebieg zwolnij w grze.", true);
        }
    }

    /// <summary>Pociąg wjechał w przebieg, gdy pulpit nie pracował: sekcje zwolnione w grze i zajęte uznaje się za przejechane.</summary>
    void NadrobPrzejazd(PrzebiegStan r)
    {
        int minione = -1;
        for (int i = 0; i < r.Odcinki.Count; i++)
        {
            var u = r.Zwr.Where(x => x.Z.Odc == r.Odcinki[i]).Select(x => Utwierdzona(x.Z)).Where(x => x != null).ToList();
            if (u.Any(x => x == true)) break;
            if (u.Count > 0) minione = i;   // gra zwolniła już tę zwrotnicę za pociągiem
        }
        if (!r.Manewrowy) for (int i = minione + 1; i < r.Odcinki.Count; i++) if (r.Odcinki[i].Zajety) minione = i;
        if (minione < 0) return;
        for (int i = 0; i <= minione; i++) r.Przejechany[i] = true;
        r.Wykorzystany = true;
        foreach (var (s, od, _) in r.Sygnaly) if (od <= minione && !s.Sz) s.Sygnal = Syg.Stoj;
    }

    void ZapamietajPrzebiegi()
    {
        if (PlikPrzebiegow == null || !odtworzone) return;
        var l = wyslane.Where(x => Z.Przebiegi.Contains(x.Key) && x.Key.Stan == StanPrzebiegu.Utwierdzony && x.Value.Odcinki.Count > 0).Select(x => new ZapisPrzebiegu
        {
            Pocz = x.Key.Pocz.Nazwa, Koniec = x.Key.Koniec.Nazwa, Manewrowy = x.Key.Manewrowy,
            Zwr = x.Key.Zwr.Where(z => z.Z.Nazwa != null).GroupBy(z => z.Z.Nazwa).ToDictionary(g => g.Key, g => g.First().P == Pol.Plus),
            Ochr = x.Key.Ochr.Select(o => new ZapisOchrony { Z = o.Z.Nazwa, Plus = o.P == Pol.Plus, Dla = o.Dla.Nazwa }).ToList(),
            Zwolniony = x.Key.Zwolniony, Przejechany = x.Key.Przejechany, Samoczynny = x.Key.Samoczynny, Otwarty = x.Key.Otwarty, Wykorzystany = x.Key.Wykorzystany,
            Zcz = x.Key.Zcz < 0 ? -1 : Math.Ceiling(x.Key.Zcz),
            Sygnaly = x.Key.Sygnaly.Select(s => s.S.Sygnal is Syg.Pociagowy or Syg.Manewrowy).ToArray(),
            Gra = x.Value.Odcinki.Select(o => new[] { o.S, o.K, o.R }).ToList(),
        }).ToList();
        var klucz = System.Text.Json.JsonSerializer.Serialize(l);
        // bez zmian – raz na 10 s, żeby było wiadomo, do kiedy pulpit pracował
        if (klucz == zapisane && (l.Count == 0 || (Teraz() - zapisaneO).TotalSeconds < 10)) return;
        zapisane = klucz;
        zapisaneO = Teraz();
        PamiecPrzebiegow.Zapisz(PlikPrzebiegow, Z.P.Nazwa, Teraz(), l);
    }

    bool Swieze => M.Dziala && (DateTime.Now - M.OstatniPakiet).TotalSeconds < Swiezosc;

    /// <summary>Zwrotnica, której położenie podaje gra.</summary>
    bool ZGry(ZwrotnicaStan z) => Swieze && M[z.K.ObiektGry] != null;

    /// <summary>Zwrotnica utwierdzona w grze (RouteState). Zależności pytają o nią tylko, gdy nie leży w przebiegu tego pulpitu.</summary>
    bool UtwierdzonaWGrze(ZwrotnicaStan z) => Swieze && M[z.K.ObiektGry] is { Pn: > 0 } g && (g.Pn & (RsConfirmedInRoute | RsConfirmed)) != 0;

    /// <summary>
    /// Zwrotnice zwolnione na pulpicie, których gra jeszcze nie zwolniła: przebieg, od kiedy, i od kiedy liczy się limit. Typ nastawnicy
    /// „PulpitKostkowy” (Domino) zwalnia w grze cały przebieg naraz, po przejeździe – limit biegnie więc dopiero od rozwiązania
    /// całego przebiegu na pulpicie.
    /// </summary>
    readonly Dictionary<ZwrotnicaStan, (PrzebiegStan R, DateTime Od, DateTime Limit)> zwalniane = new();
    /// <summary>Tyle sekund po rozwiązaniu przebiegu pulpit czeka, aż gra zwolni zwrotnicę; potem alarm i zwrotnica liczy się jak w obcym przebiegu.</summary>
    public const double LimitZwalniania = 30;
    /// <summary>Opóźnienie gry, od którego trafia ono do dziennika.</summary>
    const double OpoznienieDoDziennika = 5;

    bool Zwalniana(ZwrotnicaStan z) => zwalniane.ContainsKey(z) && UtwierdzonaWGrze(z);

    /// <summary>Zwrotnice, które przebieg właśnie oddał (zwalnianie sekcyjne, Zw, Zcz), a gra je jeszcze trzyma.</summary>
    void PoZwolnieniu(PrzebiegStan r, Wyslany w)
    {
        foreach (var (z, _) in r.Zwr)
            if (z.Przebieg != r && w.Oddane.Add(z) && UtwierdzonaWGrze(z)) zwalniane[z] = (r, Teraz(), Teraz());
    }

    void SprawdzZwalniane()
    {
        foreach (var (z, (r, od, limit)) in zwalniane.ToList())
        {
            var s = (Teraz() - od).TotalSeconds;
            if (!UtwierdzonaWGrze(z))
            {
                zwalniane.Remove(z);
                if (s >= OpoznienieDoDziennika) Z.Komunikuj($"Gra: zwrotnica {z.Nazwa} zwolniona w grze {s:0} s po zwolnieniu na pulpicie.");
            }
            else if (Z.Przebiegi.Contains(r)) zwalniane[z] = (r, od, Teraz());
            else if ((Teraz() - limit).TotalSeconds > LimitZwalniania)
            {
                zwalniane.Remove(z);
                Z.Komunikuj($"Gra: zwrotnica {z.Nazwa} zwolniona na pulpicie, a gra trzyma ją dalej {LimitZwalniania:0} s po rozwiązaniu przebiegu – zwolnij przebieg w grze.", true);
            }
        }
    }

    /// <summary>Odcinek, którego zajętości gra nie podaje: bez obwodów i bez przypisanej zwrotnicy (albo gra ich nie zgłasza).</summary>
    bool BezZajetosci(OdcinekStan o) => Swieze && !o.Zajety
        && !(obwody.TryGetValue(o, out var ob) && ob.Any(n => M[n] != null))
        && !Z.Zwrotnice.Values.Any(z => z.Odc == o && M[z.K.ObiektGry] != null);

    /// <summary>Opis stanu łącza do paska pulpitu.</summary>
    public string Stan
    {
        get
        {
            if (!M.Dziala) return "Gra: wyłączona";
            if (M.Pakiety == 0) return "Gra: czekam na dane z moda SimRailMost (UDP 47130)…";
            var s = (DateTime.Now - M.OstatniPakiet).TotalSeconds;
            return $"Gra: {(M.Stacja.Length > 0 ? M.Stacja : "?")}, " + (s < Swiezosc ? "dane bieżące" : $"brak danych od {s:0} s") +
                   $", przypisane: {PrzypisaneOpis()}";
        }
    }

    string PrzypisaneOpis()
    {
        int zw = Z.Zwrotnice.Keys.Count(k => k.ObiektGry != null), sg = Z.Sygnalizatory.Keys.Count(k => k.ObiektGry != null);
        return $"zwrotnice {zw}/{Z.Zwrotnice.Count}, sygnalizatory {sg}/{Z.Sygnalizatory.Count}, odcinki {obwody.Count}/{Z.Odcinki.Count}";
    }

    // ───────── położenie zwrotnicy: rysunek JZH ↔ gra ─────────

    /// <summary>Gałąź „plus” rysunku leży na prostej (naprzeciw ostrza); bez prostej gałęzi – plus.</summary>
    static bool PlusProsto(Kostka k) => k.Plus == k.Wsp.Przeciwny() || k.Minus != k.Wsp.Przeciwny();

    /// <summary>
    /// Położenie zwrotnicy z gry: „Wprost” / „Bok” (geometria – gałąź prosta rysunku), „Plus” / „Minus” (polecenie gry –
    /// plus JZH, chyba że <see cref="Kostka.GraOdwrotnie"/>); null – brak położenia (przekładanie, brak danych).
    /// </summary>
    public static Pol? PolZGry(Kostka k, string zw)
    {
        if (zw is "Wprost" or "Straight") return PlusProsto(k) ? Pol.Plus : Pol.Minus;
        if (zw is "Bok" or "Side") return PlusProsto(k) ? Pol.Minus : Pol.Plus;
        if (zw is "Plus" or "Minus") return (zw == "Plus") ^ k.GraOdwrotnie ? Pol.Plus : Pol.Minus;
        return null;
    }

    /// <summary>Polecenie gry dla położenia JZH.</summary>
    public static string OrderDla(Kostka k, Pol p) => (p == Pol.Plus) ^ k.GraOdwrotnie ? "Plus" : "Minus";

    void Rusza(ZwrotnicaStan z, Pol p)
    {
        var n = z.K.ObiektGry;
        if (n == null || !M.Dziala) return;
        ruchOd[z] = rozkazZwr[z] = Teraz();
        ulozona.Remove(z);
        var order = OrderDla(z.K, p);
        Wyslij(M.Pojedyncze(n, order), $"zwrotnica {z.Nazwa} → {order} ({n})", tylkoBlad: true);
    }

    void Wyslij(Task<(bool Ok, string Msg)> t, string opis, bool tylkoBlad = false)
    {
        t.ContinueWith(w =>
        {
            var (ok, msg) = w.IsCompletedSuccessfully ? w.Result : (false, w.Exception?.GetBaseException().Message ?? "błąd");
            if (!ok || !tylkoBlad) wiadomosci.Enqueue(($"Gra: {opis} – {(ok ? "przyjęte" : "odrzucone")}{(string.IsNullOrEmpty(msg) ? "" : $" ({msg})")}", !ok));
        });
    }

    // ───────── gra → pulpit (przed krokiem zależności) ─────────

    /// <summary>Przenosi stany z gry na pulpit: zajętość odcinków, położenie i usterki zwrotnic. Wołać przed <see cref="Zaleznosci.Tick"/>.</summary>
    public void PrzedKrokiem()
    {
        while (wiadomosci.TryDequeue(out var w)) Z.Komunikuj(w.Tekst, w.Alarm);
        PowtarzaczeSasiadow();
        if (!Swieze) return;

        // zajętość: obwody torowe odcinka i zwrotnice odcinka (gra podaje zajętość także na zwrotnicy)
        var zwrOdc = Z.Zwrotnice.Values.Where(z => z.Odc != null && z.K.ObiektGry != null).ToLookup(z => z.Odc);
        foreach (var o in Z.Odcinki.Values)
        {
            bool znany = false, zaj = false;
            if (obwody.TryGetValue(o, out var ob))
                foreach (var n in ob) if (M[n] is { } g) { znany = true; zaj |= g.Zajety; }
            foreach (var z in zwrOdc[o])
                if (M[z.K.ObiektGry] is { } g) { znany = true; zaj |= g.Zajety; }
            if (znany) o.Zajety = zaj;
        }

        foreach (var z in Z.Zwrotnice.Values)
        {
            if (M[z.K.ObiektGry] is not { } g) continue;
            if (g.Zwrotnica is "Rozprucie" or "Broken") { if (!z.Rozpruta) Z.Rozpruj(z); continue; }
            bool noCtrl = g.Basic.Contains("NoControl") || g.Basic.Contains("BrakKontroli");
            if (noCtrl != poprzNoCtrl[z]) { poprzNoCtrl[z] = noCtrl; Z.UstawBrakKontroli(z, noCtrl); }
            var p = PolZGry(z.K, g.Zwrotnica);
            if (p != null)
            {
                if (z.Cel != null)
                {
                    if (p == z.Cel) { z.Pol = p.Value; z.Cel = null; ruchOd.Remove(z); ulozona[z] = Teraz(); }
                }
                else if (z.Pol != p && !z.Rozpruta)
                {
                    z.Pol = p.Value;
                    Z.Komunikuj($"Gra: zwrotnica {z.Nazwa} w położeniu {Zaleznosci.Zn(p.Value)} (przestawiona poza pulpitem).");
                }
            }
            if (z.Cel != null && ruchOd.TryGetValue(z, out var od) && (Teraz() - od).TotalSeconds > LimitPrzekladania)
            {
                ruchOd.Remove(z);
                z.Cel = null;
                Z.Komunikuj($"Gra: zwrotnica {z.Nazwa} ({z.K.ObiektGry}) nie doszła do położenia w {LimitPrzekladania:0} s – zostaje {Zaleznosci.Zn(z.Pol)}{(g.Pn > 0 && (g.Pn & (RsConfirmedInRoute | RsConfirmed)) != 0 ? "; w grze jest utwierdzona w przebiegu" : "")}.", true);
            }
        }
        SprawdzZwalniane();
        OdtworzPrzebiegi();
        ZglosNiewyslane();
        ZglosObcePrzebiegi();
        NoweBlokady();
    }

    // ───────── powtarzacze sygnalizatorów sąsiada ─────────

    readonly List<PowtarzaczSasiada> powtarzacze;
    /// <summary>Powtarzacze, których stan podaje teraz gra.</summary>
    readonly HashSet<PowtarzaczSasiada> powtZGry = new();
    DateTime? powtOd;
    bool powtZgloszone;

    /// <summary>Stan powtarzacza podaje gra (instruktor go nie zmienia).</summary>
    public bool PowtarzaczZGry(PowtarzaczSasiada p) => powtZGry.Contains(p);

    /// <summary>Sygnał zezwalający na sygnalizatorze sąsiada – powtarzacz świeci. Bez bieżących danych gaśnie.</summary>
    void PowtarzaczeSasiadow()
    {
        if (powtarzacze.Count == 0) return;
        bool swieze = Swieze;
        foreach (var p in powtarzacze)
        {
            if (!swieze || M[p.ObiektGry] is not { } g) { if (powtZGry.Remove(p)) Z.SygnalySasiada.Remove(p); continue; }
            powtZGry.Add(p);
            if (g.Pn >= 0 ? (g.Pn & RsSignal) != 0 : g.Przebieg.Contains("Signal")) Z.SygnalySasiada.Add(p); else Z.SygnalySasiada.Remove(p);
        }
        if (!swieze || powtZgloszone) return;
        powtOd ??= Teraz();
        if ((Teraz() - powtOd.Value).TotalSeconds < CzekajNaMigawke) return;
        powtZgloszone = true;
        var brak = powtarzacze.Where(p => !powtZGry.Contains(p)).Select(p => p.Nazwa).ToList();
        if (brak.Count > 0) Z.Komunikuj($"Gra nie podaje stanu sygnalizatorów sąsiada: {string.Join(", ", brak)} – te powtarzacze zostają ciemne.");
    }

    // ───────── pulpit → gra (po kroku zależności) ─────────

    /// <summary>Wysyła do gry zmiany sygnalizatorów, zamknięć i przebiegów. Wołać po <see cref="Zaleznosci.Tick"/> i po rozkazie.</summary>
    public void PoKroku()
    {
        if (!M.Dziala) return;
        foreach (var w in Z.Zwrotnice.Values)
        {
            if (w.Zamknieta == poprzZamk[w]) continue;
            poprzZamk[w] = w.Zamknieta;
            if (w.K.ObiektGry != null) Wyslij(M.Pojedyncze(w.K.ObiektGry, w.Zamknieta ? "Stop" : "RevokeStop"), $"zwrotnica {w.Nazwa} {(w.Zamknieta ? "STOP" : "Zw")}");
        }

        var podane = Z.Sygnalizatory.Values.Where(s => s.Sygnal is Syg.Pociagowy or Syg.Manewrowy && poprzSyg[s].Sygnal is not (Syg.Pociagowy or Syg.Manewrowy)).ToHashSet();
        foreach (var s in Z.Sygnalizatory.Values)
        {
            var (syg, sz, zamk) = poprzSyg[s];
            poprzSyg[s] = (s.Sygnal, s.Sz, s.Zamkniety);
            var n = s.K.ObiektGry;
            if (n == null) continue;
            if (s.Zamkniety != zamk) Wyslij(M.Pojedyncze(n, s.Zamkniety ? "Stop" : "RevokeStop"), $"{s.K.Opis} {(s.Zamkniety ? "STOP" : "Zw")}");
            if (s.Sz != sz)
            {
                if (s.Sz) Wyslij(s.SzW24 ? M.Pojedyncze(n, "SubsidiarySignalWithW24Init", "SubsidiarySignalWithW24Confirm", 1.5)
                                     : M.Pojedyncze(n, "SubsidiarySignalInit", "SubsidiarySignalConfirm", 1.5), $"{s.K.Opis} {(s.SzW24 ? "NSz" : "Sz")}");
                else Wyslij(M.Pojedyncze(n, "RevokeSubsidiarySignal"), $"{s.K.Opis} – koniec sygnału zastępczego", tylkoBlad: true);
                continue;
            }
            if (s.Sz) continue;
            bool byl = syg is Syg.Pociagowy or Syg.Manewrowy, jest = s.Sygnal is Syg.Pociagowy or Syg.Manewrowy;
            var r = Z.Przebiegi.FirstOrDefault(x => x.Sygnaly.Count > 0 && x.Sygnaly[0].S == s);
            if (!byl && jest && r != null) WyslijPrzebieg(r);
            // sygnalizator pośredni otwarty ponownie (Zw po STOP) – do gry tylko jego odcinek przebiegu
            else if (!byl && jest && Z.Przebiegi.FirstOrDefault(x => x.Sygnaly.Any(g => g.S == s)) is { } zl && wyslane.ContainsKey(zl) && !podane.Contains(zl.Sygnaly[0].S))
                WyslijPrzebieg(zl, s.K);
            // Stój nie z powodu wjazdu pociągu (Zcz, STOP, utrata kontroli) – także na sygnalizatorze pośrednim przebiegu złożonego
            else if (byl && !jest && Z.Przebiegi.Any(x => (x.Manewrowy || s.K.JestSemaforem) && x.Sygnaly.Any(g => g.S == s && g.Od < x.Odcinki.Count && !x.Odcinki[g.Od].Zajety && !x.Przejechany[g.Od])))
                Wyslij(M.Pojedyncze(n, "StopSignal"), $"{s.K.Opis} – sygnał Stój");
        }

        WyslijZKolejki();

        // przebiegi zwolnione rozkazem (Zw, Zcz) – zwolnienie w grze; po przejeździe gra zwalnia je sama
        foreach (var (r, w) in wyslane.ToList())
        {
            PoZwolnieniu(r, w);
            if (Z.Przebiegi.Contains(r))
            {
                if (!w.Sprawdzony && !kolejka.Any(x => x.R == r) && (Teraz() - w.Kiedy).TotalSeconds > LimitSygnalu) { w.Sprawdzony = true; SprawdzSygnal(r, w); }
                continue;
            }
            wyslane.Remove(r);
            kolejka.RemoveAll(x => x.R == r);
            if (!r.ZwolnionyRozkazem) continue;
            foreach (var (st, ko, rodz) in w.Odcinki)
                Wyslij(M.SpecjalnePrzebiegu(st, ko, rodz, rodz == "M" ? "ForceReleaseShuntingRoute" : "ForceRelease"), $"zwolnienie przebiegu {st} → {(ko.Length > 0 ? ko : "?")}");
        }
        ZapamietajPrzebiegi();
    }

    void SprawdzSygnal(PrzebiegStan r, Wyslany w)
    {
        var s = r.Sygnaly[0].S;
        // sygnał manewrowy na pulpicie świeci jeszcze po wjeździe taboru na pierwszy odcinek
        if (s.Sygnal == Syg.Stoj || r.Wykorzystany || M[s.K.ObiektGry] is not { } g) return;
        bool wGrze = g.Pn >= 0 ? (g.Pn & (RsSignal | RsSubsidiary)) != 0 : g.Przebieg.Contains("Signal");
        if (!wGrze) Z.Komunikuj($"Gra: {s.K.Opis} – na pulpicie sygnał zezwalający, w grze Stój (przebieg {r.Opis} nie nastawił się w grze).", true);
    }

    /// <summary>
    /// Odcinki przebiegu do gry: między kolejnymi sygnalizatorami przebiegu (przebieg złożony), ostatni – do końca. Przebieg pociągowy
    /// dzielą tylko semafory – tarcza manewrowa po drodze nie kończy w grze przebiegu pociągowego (gra odrzuca taki koniec).
    /// </summary>
    public static List<(Kostka Start, Kostka Koniec, List<(Kostka Zw, Pol P)> Zw)> Odcinki(Zaleznosci z, PrzebiegStan r)
    {
        int Idx(Kostka k) => r.Droga.FindIndex(kr => kr.K == k);
        var punkty = r.Sygnaly.Select(x => x.S.K).Where(k => k != r.Koniec && (r.Manewrowy || k.JestSemaforem)).Distinct().Where(k => Idx(k) >= 0).OrderBy(Idx).ToList();
        if (punkty.Count == 0 || punkty[0] != r.Pocz) punkty.Insert(0, r.Pocz);
        punkty.Add(r.Koniec);
        var wynik = new List<(Kostka, Kostka, List<(Kostka, Pol)>)>();
        for (int i = 0; i + 1 < punkty.Count; i++)
        {
            int a = Math.Max(0, Idx(punkty[i])), b = Idx(punkty[i + 1]);
            if (b < 0) b = r.Droga.Count - 1;
            var zw = new List<(Kostka, Pol)>();
            for (int j = a; j <= b; j++)
            {
                var k = r.Droga[j].K;
                if (k.Typ != TypKostki.Zwrotnica || !z.Zwrotnice.TryGetValue(k, out var zs)) continue;
                var w = r.Zwr.FirstOrDefault(x => x.Z == zs);
                if (w.Z != null) zw.Add((k, w.P));
            }
            wynik.Add((punkty[i], punkty[i + 1], zw));
        }
        return wynik;
    }

    void WyslijPrzebieg(PrzebiegStan r, Kostka tylkoOd = null)
    {
        if (tylkoOd == null) wyslane[r] = new Wyslany { Kiedy = Teraz() };
        kolejka.RemoveAll(x => x.R == r && (tylkoOd == null || x.A == tylkoOd));
        foreach (var (a, b, zw) in Odcinki(Z, r))
        {
            if (tylkoOd != null && a != tylkoOd) continue;
            if (a.ObiektGry == null) { Z.Komunikuj($"Gra: {a.Opis} bez obiektu gry – przebieg {a.Nazwa} → {b.Nazwa} nie wysłany.", true); continue; }
            kolejka.Add(new(r, a, b, zw));
        }
    }

    /// <summary>Zwrotnice drogi przestawione z pulpitu doszły już w grze do końca.</summary>
    bool Ulozone(DoWyslania d) => d.Zw.All(x => !Z.Zwrotnice.TryGetValue(x.Zw, out var z) || !Zwalniana(z) &&
        (!rozkazZwr.TryGetValue(z, out var rk) || (Teraz() - rk).TotalSeconds >= PoRozkazie) &&
        (!ulozona.TryGetValue(z, out var ul) || (Teraz() - ul).TotalSeconds >= PoUlozeniu));

    /// <summary>Wysyła do gry jeden odcinek przebiegu z kolejki (odstęp między przebiegami, zwrotnice ułożone).</summary>
    void WyslijZKolejki()
    {
        // przebieg rozwiązany albo sygnał już zgaszony – niewysłany nie idzie do gry (ponowne otwarcie wstawia go znowu)
        kolejka.RemoveAll(x => !Z.Przebiegi.Contains(x.R) || !wyslane.ContainsKey(x.R) || Z.Sygnalizatory[x.A].Sygnal is not (Syg.Pociagowy or Syg.Manewrowy));
        if ((Teraz() - ostatniPrzebieg).TotalSeconds < OdstepPrzebiegow) return;
        if (kolejka.FirstOrDefault(Ulozone) is not { } d) return;
        kolejka.Remove(d);
        ostatniPrzebieg = Teraz();
        var (r, a, b, zw) = d;
        var w = wyslane[r];
        w.Kiedy = Teraz();
        w.Sprawdzony = false;
        var rodz = r.Manewrowy ? "M" : "P";
        {
            if (b.Typ == TypKostki.Szlak && Blokada(b) is { } bl && !r.Manewrowy && (bl.Lb & LbWyjazd) == 0)
                Z.Komunikuj($"Gra: szlak {b.Nazwa} – {OpisBlokady(bl.Lb)}. Bez kierunku WYJAZD gra może nie podać sygnału (prawy przycisk na szlaku → Wbl).", true);
            var brak = zw.Where(x => x.Zw.ObiektGry == null).Select(x => x.Zw.Nazwa).ToList();
            if (brak.Count > 0) Z.Komunikuj($"Gra: zwrotnice bez obiektu gry ({string.Join(", ", brak)}) – gra wybierze wariant sama.");
            var lista = zw.Where(x => x.Zw.ObiektGry != null).Select(x => $"{x.Zw.ObiektGry}={OrderDla(x.Zw, x.P)}").ToList();
            var ko = b.ObiektGry ?? "";
            if (!w.Odcinki.Contains((a.ObiektGry, ko, rodz))) w.Odcinki.Add((a.ObiektGry, ko, rodz));
            Wyslij(M.Przebieg(a.ObiektGry, ko, rodz, lista), $"przebieg {(r.Manewrowy ? "manewrowy" : "pociągowy")} {a.Nazwa} → {b.Nazwa} ({a.ObiektGry} → {(ko.Length > 0 ? ko : "koniec wg zwrotnic")})");
        }
    }

    // ───────── blokady liniowe gry ─────────

    const int LbZadaniePrzyjazdu = 1, LbZadanieWyjazdu = 2, LbPrzyjazd = 4, LbWyjazd = 8, LbPociag = 32, LbZwalnianie = 2048, LbUszkodzona = 65536, LbZmiana = 131072;

    /// <summary>Polecenia blokady – takie, jakie wysyłają przyciski pulpitu gry. Które przyjmie dana blokada, decyduje gra.</summary>
    public static readonly (string Przycisk, string Opis, string Order, string Potem)[] PoleceniaBlokady =
    {
        ("Wbl", "włączenie blokady – żądanie kierunku WYJAZD", "ChooseBlockDirection", null),
        ("oWbl", "odwołanie żądania", "RevokeChooseBlockDirection", null),
        ("Poz", "pozwolenie dla sąsiada (kierunek PRZYJAZD)", "BlockDirectionApproval", null),
        ("Zwbl", "zwolnienie blokady", "ReleaseBlockDirection", null),
        ("Po", "blok początkowy (blokada półsamoczynna)", "StartingBlock", null),
        ("Ko", "blok końcowy (blokada półsamoczynna)", "EndindgBlock", null),
        ("dPo", "doraźny blok początkowy (po wyjeździe na Sz lub rozkaz)", "ManualStartingBlockInit", "ManualStartingBlockConfirm"),
        ("dKo", "doraźny blok końcowy (wjazd na Sz lub rozkaz)", "ManualEndingBlockInit", "ManualEndingBlockConfirm"),
        ("Aw", "awaryjna zmiana kierunku", "EmergencyBlockDirectionChangeInit", "EmergencyBlockDirectionChangeConfirm"),
        ("STOP", "zamknięcie toru szlakowego", "Stop", null),
        ("oSTOP", "odwołanie zamknięcia toru szlakowego", "RevokeStop", null),
    };

    /// <summary>
    /// Szlak z blokadą w projekcie i w grze: stan i polecenia prowadzi gra, własna logika blokady stoi. Typ na pulpicie ustala projektant –
    /// gdy gra ma inny, przycisk, którego nie zna, odrzuci.
    /// </summary>
    void PrzejmijBlokady()
    {
        foreach (var b in Z.Blokady.Values.Where(b => NazwaBlokady(b.Szlak) != null))
        {
            b.GraLb = () => Blokada(b.Szlak)?.Lb;
            b.GraPolecenie = f => PrzyciskBlokady(b, f);
        }
    }

    void OddajBlokady() { foreach (var b in Z.Blokady.Values) { b.GraLb = null; b.GraPolecenie = null; } }

    /// <summary>Zerowanie liczników osi w grze: obwody odstępów szlaku (ZeroLO – potwierdzenie gra przyjmuje po co najmniej 5 s). Na uruchomionej grze nie sprawdzone.</summary>
    string ZerujLiczniki(BlokadaStan b)
    {
        var ob = b.Odstepy.SelectMany(o => obwody.TryGetValue(o, out var n) ? n : Array.Empty<string>()).Distinct().ToList();
        if (ob.Count == 0) { var t = $"Szlak {b.Szlak.Nazwa}: Zer – odstępy nie mają przypisanych obwodów gry."; Z.Komunikuj(t, true); return t; }
        foreach (var n in ob) Wyslij(M.Pojedyncze(n, "AxleCounterResetInit", "AxleCounterResetConfirm", 6), $"szlak {b.Szlak.Nazwa} Zer ({n})");
        var kl = Rozkazy.KluczLicznika(FunkcjeBlokady.Zer, b.Szlak.Nazwa);
        Z.Liczniki[kl] = Z.Liczniki.GetValueOrDefault(kl) + 1;
        return $"Szlak {b.Szlak.Nazwa}: Zer – polecenie do gry.";
    }

    string PrzyciskBlokady(BlokadaStan b, string f)
    {
        if (f == FunkcjeBlokady.Zer) return ZerujLiczniki(b);
        // przy kierunku PRZYJAZD Wbl to w grze zmiana kierunku (jak w pulpicie LCS); Pzk i Poz to jedno polecenie
        bool przyjazd = Blokada(b.Szlak) is { } o && (o.Lb & LbPrzyjazd) != 0;
        var (order, potem) = f switch
        {
            FunkcjeBlokady.Wbl when przyjazd => ("ChangeBlockDirection", null),
            FunkcjeBlokady.oWbl when przyjazd => ("RevokeChangeBlockDirection", null),
            _ => PoleceniaBlokady.Where(x => x.Przycisk == (f == FunkcjeBlokady.Pzk ? "Poz" : f == FunkcjeBlokady.Stop ? "STOP" : f)).Select(x => (x.Order, x.Potem)).First(),
        };
        if (f is FunkcjeBlokady.dPo or FunkcjeBlokady.dKo or FunkcjeBlokady.Zwbl or FunkcjeBlokady.Aw)
        {
            var kl = Rozkazy.KluczLicznika(f, b.Szlak.Nazwa);
            Z.Liczniki[kl] = Z.Liczniki.GetValueOrDefault(kl) + 1;
        }
        PolecenieBlokady(b.Szlak, f, order, potem);
        return $"Szlak {b.Szlak.Nazwa}: {f} – polecenie do gry.";
    }

    /// <summary>Nazwa blokady szlaku w grze: semafor wjazdowy toru + „bl” (obiekt szlaku to ten semafor + „kps”).</summary>
    public static string NazwaBlokady(Kostka szlak) =>
        szlak?.Typ == TypKostki.Szlak && szlak.ObiektGry is { Length: > 3 } n && n.EndsWith("kps", StringComparison.OrdinalIgnoreCase) ? n[..^3] + "bl" : null;

    /// <summary>Blokada szlaku z gry; null – gra jej nie podaje.</summary>
    public MostGry.Obiekt Blokada(Kostka szlak) => Swieze && M[NazwaBlokady(szlak)] is { Lb: >= 0 } o ? o : null;

    public static string OpisBlokady(int lb)
    {
        var l = new List<string>();
        void F(int bit, string t) { if ((lb & bit) != 0) l.Add(t); }
        F(LbUszkodzona, "USZKODZENIE"); F(LbWyjazd, "kierunek WYJAZD"); F(LbPrzyjazd, "kierunek PRZYJAZD");
        F(LbZadanieWyjazdu, "nasze żądanie kierunku"); F(LbZadaniePrzyjazdu, "sąsiad żąda kierunku (Poz)"); F(LbPociag, "pociąg na szlaku");
        F(LbZwalnianie, "zwalnianie"); F(LbZmiana, "zmiana kierunku");
        return l.Count > 0 ? "blokada: " + string.Join(", ", l) : "blokada bez kierunku";
    }

    /// <summary>Stan blokad w jednym wierszu: → wyjazd, ← przyjazd, ● pociąg na szlaku, ? żądanie.</summary>
    public string StanBlokad => string.Join("   ", Z.P.Kostki.Where(k => k.Typ == TypKostki.Szlak).Select(k => (k.Nazwa, B: Blokada(k))).Where(x => x.B != null)
        .Select(x => x.Nazwa + " " + ((x.B.Lb & LbWyjazd) != 0 ? "→" : (x.B.Lb & LbPrzyjazd) != 0 ? "←" : "–") + ((x.B.Lb & LbPociag) != 0 ? "●" : "") + ((x.B.Lb & (LbZadaniePrzyjazdu | LbZadanieWyjazdu)) != 0 ? "?" : "")));

    public void PolecenieBlokady(Kostka szlak, string przycisk, string order, string potem = null)
    {
        if (NazwaBlokady(szlak) is { } n) Wyslij(potem == null ? M.Pojedyncze(n, order) : M.Pojedyncze(n, order, potem, 1.5), $"szlak {szlak.Nazwa} {przycisk} ({n})");
    }

    /// <summary>Nowe żądanie kierunku od sąsiada – komunikat na pulpicie.</summary>
    void NoweBlokady()
    {
        foreach (var k in Z.P.Kostki.Where(k => k.Typ == TypKostki.Szlak))
        {
            if (Blokada(k) is not { } o) continue;
            bool byla = poprzBlok.TryGetValue(o.Nazwa, out var st) && (st & LbZadaniePrzyjazdu) != 0;
            if (!byla && (o.Lb & LbZadaniePrzyjazdu) != 0) Z.Komunikuj($"Gra: szlak {k.Nazwa} – sąsiad żąda kierunku (prawy przycisk na szlaku → Poz).", true);
            poprzBlok[o.Nazwa] = o.Lb;
        }
    }
}
