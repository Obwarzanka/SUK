// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using LcsWidzew.Model;
using LcsWidzew.Sim;
using LcsWidzew.SimRail;
using LcsWidzew.UI;

namespace LcsWidzew;

/// <summary>
/// Obudowa ekranu wg stylu zobrazowania (<see cref="PulpitStyl.Obudowa"/>): EbiScreen – pasek, panel „Polecenia / Historia”, linia poleceń
/// i tabele ISDR (MainWindow.xaml); MOR-1 – szary pasek, jedno okno „Komunikaty” / „Alarmy” i menu obiektu (<see cref="ObudowaMor1"/>).
/// Obie wołają te same polecenia i czytają te same zdarzenia. Każde okno pulpitu ma własną obudowę.
/// </summary>
public partial class MainWindow
{
    /// <summary>Obudowa MOR-1; null – obudowa EbiScreen.</summary>
    ObudowaMor1 mor;
    /// <summary>Pozycje menu programu tylko dla MOR-1 (w EbiScreen są przyciskami na ekranie).</summary>
    List<Control> pozycjeMor;
    MenuItem miLogin, miCisza;
    /// <summary>Kliknięcie, którym wybrano obiekt (menu odcinka otwiera się w tym miejscu, pozostałych – przy symbolu).</summary>
    Point punktMenu;

    /// <summary>Przycisk, pod którym rozwija się menu programu.</summary>
    Button PrzyciskMenu => mor?.Menu ?? BtnMenu;

    /// <summary>Obudowa dla stylu bieżącego układu – wołane przy każdym przyłączeniu sesji.</summary>
    void UstawObudowe()
    {
        bool mor1 = PulpitStyl.Dla(station.Wyglad).Obudowa == ObudowaPulpitu.Mor1;
        if (mor1 != (mor != null))
        {
            foreach (var x in new UIElement[] { PasekEbi, LiniaPolecen, PageTabs, Pol, TxtClock }) x.Visibility = mor1 ? Visibility.Collapsed : Visibility.Visible;
            foreach (var x in new UIElement[] { HostPasekMor, HostOknoMor, HostMenuMor }) x.Visibility = mor1 ? Visibility.Visible : Visibility.Collapsed;
            Panel.BezSem = Panel.BezTm = Panel.BezZwr = false;
            if (mor1)
            {
                var rd = Korzen.RowDefinitions;
                if (widacZdarzenia && rd[4].ActualHeight >= 60) wysZdarzen = new GridLength(rd[4].ActualHeight);
                rd[3].Height = rd[5].Height = new GridLength(0); rd[4].Height = new GridLength(ObudowaMor1.UdzialOkna, GridUnitType.Star);
                HostZdarzenia.Visibility = HostAlarmy.Visibility = DzielnikDziennikow.Visibility = Visibility.Collapsed;
                MorUtworz();
            }
            else
            {
                mor = null;
                HostPasekMor.Content = HostOknoMor.Content = HostMenuMor.Content = null;
                SetOpisy(false);
                UstawDzienniki(widacZdarzenia, widacAlarmy, false);
            }
            WygladMenu(mor1);
        }
        if (mor == null) return;
        WczytajTabliczki();
        mor.UstawKomunikaty(ses.Events);
        MorAlarmy();
    }

    void MorUtworz()
    {
        mor = new ObudowaMor1();
        HostPasekMor.Content = mor.Pasek; HostOknoMor.Content = mor.Okno; HostMenuMor.Content = mor.Warstwa;
        mor.Menu.Click += Menu_Click;
        mor.TabliczkiWidok(Panel.NaEkran, Panel.NaRysunek);
        Panel.Narysowano -= MorTabliczki; Panel.Narysowano += MorTabliczki;
        tabliczkiPlik = null;
        mor.TabliczkiZmienione += ZapiszTabliczki;
        mor.Exit.Click += (s, e) => Close();
        // na starcie widać wszystkie opisy; przycisk nie zostaje wciśnięty (jak na wzorze)
        Panel.ShowOpisy = true;
        mor.Sem.Click += (s, e) => { Panel.BezSem = !Panel.BezSem; MorOpisy(); };
        mor.Tm.Click += (s, e) => { Panel.BezTm = !Panel.BezTm; MorOpisy(); };
        mor.Zwr.Click += (s, e) => { Panel.BezZwr = !Panel.BezZwr; MorOpisy(); };
        mor.Odc.Click += (s, e) => { Panel.ShowOpisy = !Panel.ShowOpisy; MorOpisy(); };
        MorOpisy();
        mor.AlarmKliknietyDwaRazy += PotwierdzAlarm;
        mor.Polecenie += Send;
        mor.Wykonaj += () =>
        {
            if (morPotw != null) { var pp = morPotw; mor.PotwierdzenieUkryj(); MorSzKoniec(); Send(pp); Panel.InvalidateVisual(); return; }   // oStop po „Potwierdź”, NSZ nad grą
            var q = ses.Receive()?.Pending; if (q == null) { mor.PotwierdzenieUkryj(); return; }
            // NSZ z menu: zainicjowano SZI, wykonaniem jest NSZ (system nadrzędny sprawdza zainicjowanie i 5 s)
            var r = morNsz != null && morNsz == q.Line ? Run(morNsz.Replace(" SZI", " NSZ")) : ses.Confirm(q.Arg);
            if (r.Ok) { morNsz = null; MorSzKoniec(); }
            MorOdrzucone(r);
            if (r.Ok || ses.Receive()?.Pending == null) mor.PotwierdzenieUkryj();   // odrzucenie – wpis ALRO w komunikatach, okno zostaje
            Panel.InvalidateVisual();
        };
        mor.Wycofaj += () =>
        {
            morNsz = null; morPotw = null; MorSzKoniec(); ses.Cancel(); mor.PotwierdzenieUkryj(); Panel.InvalidateVisual();
            MorOdrzucone(new CmdResult(false, "polecenie anulowane przez operatora"));   // wzór SPE: rezygnacja – alarm i ALRO
        };
        mor.MenuZamkniete += ClearSel;
        MorObrazy();
    }

    void MorTabliczki() => mor?.PolozTabliczki();

    /// <summary>Plik tabliczek wczytanego układu; null – jeszcze nie wczytane.</summary>
    string tabliczkiPlik;
    /// <summary>Tabliczki zapisują się osobno dla każdego pliku układu (nazwa pliku i skrót pełnej ścieżki), w %LocalAppData%\SUK\LcsWidzew\tabliczki.
    /// W trybie zrzutu – plik obok zrzutu (<c>zrzut.png.tabliczki.json</c>), żeby zrzuty nie zmieniały tabliczek dyżurnego; okno pomocnicze (glowne) – bez zapisu.</summary>
    string PlikTabliczek()
    {
        if (ShotPath != null) return ShotPath + ".tabliczki.json";
        var sciezka = Path.GetFullPath(App.StationPath ?? "station.json");
        var nazwa = string.Concat(Path.GetFileNameWithoutExtension(sciezka).Select(ch => char.IsLetterOrDigit(ch) ? ch : '_'));
        var skrot = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(sciezka.ToLowerInvariant())))[..8];
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SUK", "LcsWidzew", "tabliczki", $"{nazwa}_{skrot}.json");
    }
    bool TabliczkiBezZapisu => glowne != null;

    sealed record TabliczkaZapis(string Napis, double X, double Y, bool Zwinieta);

    /// <param name="zPliku">Tryb zrzutu, „#tabliczki=plik”: wczytaj z tego pliku (zapis dalej obok zrzutu).</param>
    void WczytajTabliczki(string zPliku = null)
    {
        if (mor == null || TabliczkiBezZapisu) return;
        var plik = zPliku ?? PlikTabliczek();
        if (zPliku == null && plik == tabliczkiPlik) return;
        tabliczkiPlik = zPliku == null ? plik : PlikTabliczek();
        try
        {
            var lista = File.Exists(plik) ? System.Text.Json.JsonSerializer.Deserialize<List<TabliczkaZapis>>(File.ReadAllText(plik)) : null;
            mor.WczytajTabliczki((lista ?? new()).Select(t => (t.Napis, t.X, t.Y, t.Zwinieta)));
        }
        catch (Exception ex) { App.LogError(ex, "Tabliczki – odczyt " + plik); mor.WczytajTabliczki(Array.Empty<(string, double, double, bool)>()); }
    }

    void ZapiszTabliczki()
    {
        if (mor == null || TabliczkiBezZapisu) return;
        var plik = tabliczkiPlik ??= PlikTabliczek();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(plik));
            var lista = mor.StanTabliczek().Select(t => new TabliczkaZapis(t.Napis, t.X, t.Y, t.Zwinieta)).ToList();
            File.WriteAllText(plik, System.Text.Json.JsonSerializer.Serialize(lista, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { App.LogError(ex, "Tabliczki – zapis " + plik); }
    }

    /// <summary>Menu → „Tabliczka…”: napis i tabliczka na środku widoku, dalej dyżurny ją przeciąga.</summary>
    void Tabliczka_Click(object s, RoutedEventArgs e)
    {
        if (mor == null) return;
        var n = ObudowaMor1.ZapytajNapis(this);
        if (!string.IsNullOrWhiteSpace(n)) mor.DodajTabliczke(n, new Point(Panel.ActualWidth / 2, Panel.ActualHeight / 2));
    }

    void TabliczkaShot(string arg)
    {
        var a = arg.Split(';', 4);
        if (mor == null || a.Length < 4) return;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        mor.DodajTabliczke(a[3], new Point(double.Parse(a[0], inv) * Panel.ActualWidth, double.Parse(a[1], inv) * Panel.ActualHeight), a[2] == "1");
    }

    void MorOpisy()
    {
        Panel.InvalidateVisual();
    }

    void MorAlarmy() => mor?.UstawAlarmy(alarmy.Porzadek(ses.Alarms));

    void MorObrazy() => mor?.Obrazy(station.Pages.Select(p => (p.Id, p.Name, MenuZakladki(p.Id))).Prepend(("OV", "Poglądowy", (ContextMenu)null)),
        id => { if (id == "OV") ShowOverview(); else ShowPage(station.Pages.FindIndex(p => p.Id == id)); });

    /// <summary>Zegar z datą na pasku; użytkownik, pauza i podpowiedź na belce okna (na ekranie MOR-1 nie ma na nie miejsca).</summary>
    void MorStan(Indication I)
    {
        if (mor == null) return;
        mor.Zegar(I.Clock is { Length: >= 5 } c
            ? c[..5] + "  " + zdarzenia.Data(new EventRecord { Czas = c, T = I.T }).ToString("dd'/'MM'/'yyyy", CultureInfo.InvariantCulture) : "--:--");
        if (mor.SaSkonczone) MorAlarmy();
        mor.Miganie(ses.Alarms.Count(a => !a.Ack));
        miLogin.Header = BtnLogin.Content; miCisza.IsChecked = ChkMute.IsChecked == true;
        var t = $"SUK :: {station.Name ?? "LCS"} – {TxtLogged.Text}" + (ses.IsHost && (paused || speed == 0) ? " – PAUZA" : "") + (string.IsNullOrEmpty(Hint.Text) ? "" : " – " + Hint.Text);
        if (Title != t) Title = t;
    }

    /// <summary>Menu obiektu z tych samych poleceń co panel EbiScreen (<c>Pol</c> jest wtedy ukryty i tylko przechowuje listę).</summary>
    void MorMenu()
    {
        if (mor == null) return;
        mor.Polecenia(selKind == null ? null : Pol.Obiekty, Pol.Przyciski.OrderBy(KolejnoscMor).ToList(), NapisMor);
        if (selKind == null) return;
        // przy symbolu, także po przesunięciu i powiększeniu obrazu; przebieg – przy wskazanym końcu
        string rodzaj = selKind, id = selId;
        if (rodzaj == "route") { id = selEndKey; rodzaj = id != null && station.Blocks.ContainsKey(id) ? "blk" : "sig"; }
        mor.UstawMenu(Panel.Miejsce(rodzaj, id, punktMenu) ?? punktMenu, Panel.ActualWidth, Panel.ActualHeight, rodzaj is "sec" or "der" or "blk" && selKind != "route", Panel.Skala, rodzaj == "sw" ? Panel.RamkaZwrotnicyEkran(id) : rodzaj == "wsk" ? Panel.PoleWskaznikaEkran(id) : null);
    }

    /// <summary>
    /// Menu sygnalizatora MOR-1 jak w SPE (Zrodla/SPE_notatki.md § 8): Stój, Stop, oStop, ZCZ, oZCZ, SZ, ZD (NSZ – tylko przy wyjeździe pod prąd).
    /// SZ, NSZ i ZD to jedna pozycja: inicjalizacja (SZI, ZDP) i od razu okno potwierdzenia z „Wykonaj” po 5 s.
    /// ZD przy przebiegu manewrowym – ZDM. Stop nieczynny przy sygnale zezwalającym (wzór). Bez oSZ (sygnał zastępczy gasi Stój).
    /// </summary>
    (string, List<PolecenieBtn>, string) SigCmdsMor(string name)
    {
        var (hdr, pelna, opis) = SigCmds(name);
        if (pelna == null) return (hdr, pelna, opis);
        var I = Ind; var s = I.Sigs[name]; var d = station.Signals[name];
        PolecenieBtn Z(string etykieta) => pelna.First(x => x.Label == etykieta);
        var n = Oz(name);
        bool zezw = s.Aspect is Aspect.Train or Aspect.Shunt or Aspect.Sz, gra = ses is SimRailSession;
        var r = I.Routes.Values.FirstOrDefault(x => x.Start == name);
        var szi = Z("SZI");
        var list = new List<PolecenieBtn> { Z("STÓJ"), Z("STOP") with { Enabled = Z("STOP").Enabled && !zezw }, Z("OSTOP"), Z("ZCZ"), Z("OZCZ") };
        // także nad grą: SZI (inicjacja w grze), wybór celu, okno przeszkód, „Wykonaj” – potwierdzenie (SimRailSession.Confirm)
        list.Add(new("SZ", $"{n} SZI", szi.Enabled, true, "Sygnał zastępczy – wskazanie sygnalizatora docelowego, okno przeszkód, „Wykonaj” po 5 s"));
        if (gra ? d.IsTrain && PodPrad(name) : PodPrad(name))
            list.Add(gra ? Z("NSZ") with { Init = true } : new("NSZ", $"{n} SZI", szi.Enabled, true, "Sygnał zastępczy z W24 – wyjazd pod prąd; okno potwierdzenia, „Wykonaj” po 5 s"));
        list.Add(r?.Type == "M" ? new("ZD", $"{n} ZDM", true, false, "Zwolnienie doraźne przebiegu manewrowego (ZDM)")
               : new("ZD", $"{n} ZDP", r?.Type == "P" && !r.TimeRel && I.Pending == null, true, "Zwolnienie doraźne przebiegu pociągowego – okno potwierdzenia, „Wykonaj” po 5 s (ZDP)"));
        return (hdr, list, opis);
    }

    /// <summary>
    /// Menu końca przebiegu MOR-1 jak w SPE: tylko rodzaje możliwe dla wskazanej pary i oKOOP. Rodzaj, którego komputer zależności teraz
    /// nie nastawi (np. otwarty przejazd), jest szary – przyczyna w podpowiedzi. Zwolnienia są w menu sygnalizatora.
    /// </summary>
    (string, List<PolecenieBtn>, string) RouteCmdsMor()
    {
        var (hdr, pelna, opis) = RouteCmds();
        if (pelna == null) return (hdr, pelna, opis);
        bool sprawdz = ses.Sim != null && ses is not SimRailSession;
        var list = new List<PolecenieBtn>();
        foreach (var (etykieta, typ) in new[] { ("POCIĄG", "P"), ("MANEWR", "M") })
        {
            var p = pelna.First(x => x.Label == etykieta);
            var rd = selRoutes.Where(r => r.Type == typ).OrderBy(r => r.Variant).FirstOrDefault();
            // rodzaj możliwy dla pary: jest w tablicy albo (pulpit Domino, manewrowy złożony) przycisk był czynny
            if (rd == null && !p.Enabled) continue;
            var why = p.Enabled && sprawdz && rd != null ? ses.Sim.WhyNot(rd) : null;
            list.Add(why is { Count: > 0 } ? p with { Enabled = false, Tip = "Nie można nastawić: " + string.Join("; ", why.Take(3)) } : p);
        }
        if (JnwPolecenie() is PolecenieBtn jnw) list.Add(jnw);
        list.Add(new("oKOOP", "", false, false, "Polecenie ze wzoru SPE o nieustalonym znaczeniu – w SUK nieczynne"));
        return (hdr, list, opis);
    }

    /// <summary>
    /// JnW w menu końca (polecenie właściciela 2026-12-15): jazda na sygnał zastępczy od wskazanego początku do wskazanego końca –
    /// bez osobnego wyboru celu. Okno z przeszkodami, „Wykonaj” daje SZ albo NSZ – NSZ, gdy wskazana droga to wyjazd na tor szlaku
    /// w kierunku przeciwnym do zasadniczego (jak warunek NSZ, Ie-104 § 12). Tylko od semafora.
    /// </summary>
    PolecenieBtn JnwPolecenie()
    {
        var start = Panel.SelStart; var end = selEndKey;
        if (start == null || end == null || !station.Signals.TryGetValue(start, out var d) || !d.IsTrain) return null;
        var I = Ind; if (!I.Sigs.TryGetValue(start, out var s)) return null;
        bool nsz = JnwPodPrad(start, end), gra = ses is SimRailSession;
        var n = Oz(start);
        bool czynne = I.Pending == null && s.Aspect != Aspect.Train;
        return new("JnW", nsz && gra ? $"{n} NSZ" : $"{n} SZI", czynne, true,
            $"Jazda na sygnał zastępczy {L(start)} → {L(end)}: okno z przeszkodami, „Wykonaj” – {(nsz ? "NSZ (wyjazd pod prąd)" : "SZ")}");
    }

    /// <summary>
    /// Droga początek → koniec to wyjazd na tor szlaku w kierunku przeciwnym do zasadniczego (wtedy JnW i SZ wykonują NSZ).
    /// Koniec: szlak albo semafor wjazdowy tego szlaku od strony stacji (cel wskazany kliknięciem semafora za wyjazdem).
    /// </summary>
    bool JnwPodPrad(string start, string end)
    {
        if (JnwSzlak(start, end) is not string blk) return false;
        var ss = station.Signals[start];
        return station.Blocks.TryGetValue(blk, out var b) && !b.OneWay && b.DefDir != 0 && ss.Dir == -b.DefDir;
    }

    /// <summary>Szlak, na który wyjeżdża droga początek → koniec (koniec: szlak albo semafor wjazdowy tego szlaku od strony stacji); null – droga w obrębie stacji.</summary>
    string JnwSzlak(string start, string end)
    {
        if (start == null || end == null || !station.Signals.TryGetValue(start, out var ss)) return null;
        return station.Blocks.ContainsKey(end) ? end
             : station.Signals.TryGetValue(end, out var es) && es.Szlak != null && es.Dir == -ss.Dir ? es.Szlak : null;
    }

    /// <summary>
    /// Warunki jazdy na SZ / JnW poza drogą (polecenie właściciela 2026-12-16): przy wyjeździe na szlak kierunek blokady
    /// ustawiony na wyjazd i niewykorzystany (bez Pwl, bez oczekiwania na blok końcowy).
    /// </summary>
    List<string> WarunkiSz(string start, string cel, Indication I)
    {
        var w = new List<string>();
        if (JnwSzlak(start, cel) is not string blk || !station.Blocks.TryGetValue(blk, out var b) || b.NoBlock) return w;
        var sz = "Szlak " + L(blk);
        if (!I.Blocks.TryGetValue(blk, out var bs) || bs.NoData) { w.Add($"{sz}: brak danych o stanie blokady"); return w; }
        int dir = station.Signals[start].Dir, e = -1;
        for (int i = 0; i < b.Ends.Count; i++) if (b.Ends[i].Outward == dir) e = i;
        if (bs.Dir == 0) w.Add($"{sz}: kierunek blokady nie jest ustawiony");
        else if (bs.Dir != dir) w.Add($"{sz}: kierunek blokady ustawiony na przyjazd");
        else if (e >= 0 && bs.Pwl.Length > e && bs.Pwl[e]) w.Add($"{sz}: kierunek blokady wykorzystany (Pwl) – najpierw blok początkowy");
        else if (bs.AwaitEnd != null) w.Add($"{sz}: kierunek blokady wykorzystany – brak bloku końcowego");
        return w;
    }

    /// <summary>Polecenie z potwierdzeniem (oStop) czekające na „Potwierdź”.</summary>
    PolecenieBtn morPotw;
    /// <summary>SZ / NSZ wybrane z menu: czeka na wskazanie sygnalizatora docelowego (wzór SPE), potem SZI i okno z przeszkodami.</summary>
    PolecenieBtn morSz; string morSzStart, morSzCel;

    /// <summary>MOR-1: polecenie, które przed wysłaniem wymaga kroku w oknie (oStop – „Potwierdź”, SZ / NSZ – wybór celu). true – przechwycone.</summary>
    bool MorPrzechwyc(PolecenieBtn p, string kod)
    {
        var napis = NapisMor(p);
        if (ReferenceEquals(p, morPotw)) { morPotw = null; return false; }   // potwierdzone – wysłanie
        string arg = selId;
        if (ObudowaMor1.Potwierdzane2.Contains(napis))
        {
            morPotw = p; ClearSel();
            mor.Potwierdzenie("p|" + p.Line, MorTytul(arg, napis), MorGdzie(arg) ?? punktMenu, Panel.ActualWidth, Panel.ActualHeight, "Potwierdź");
            mor.PotwierdzenieCzas(true, "Wykonanie polecenia " + napis);
            return true;
        }
        // JnW z menu końca: cel już wskazany – od razu okno z przeszkodami, wykonaniem jest SZ albo NSZ (wg kierunku drogi)
        if (napis == "JnW")
        {
            string start = Panel.SelStart, cel = selEndKey;
            if (start == null || cel == null) return true;
            bool nsz = JnwPodPrad(start, cel);
            ClearSel();
            morSz = p with { Label = nsz ? "NSZ" : "SZ" }; morSzStart = start; morSzCel = null;
            mor.Potwierdzenie("szcel|" + p.Line, MorTytul(start, nsz ? "NSZ" : "SZ"), MorGdzie(start) ?? punktMenu, Panel.ActualWidth, Panel.ActualHeight);
            mor.PotwierdzenieCzas(false, "Zaznacz przeszkody");
            MorSzCel(cel);
            Panel.InvalidateVisual();
            return true;
        }
        // nad grą NSZ zostaje jednym poleceniem (gra sama inicjuje i potwierdza W24) – też najpierw wybór celu i przeszkody
        if (kod == "SZI" && napis is "SZ" or "NSZ" || kod == "NSZ" && napis == "NSZ" && ses is SimRailSession)
        {
            morSz = p; morSzStart = arg; morSzCel = null; ClearSel(); Panel.TloSz = true;
            mor.Potwierdzenie("szcel|" + p.Line, "Wskaż sygnalizator docelowy", MorGdzie(arg) ?? punktMenu, Panel.ActualWidth, Panel.ActualHeight);
            mor.PotwierdzenieCzas(false, "Kliknij sygnalizator, do którego ma jechać pociąg na sygnał zastępczy");
            Panel.InvalidateVisual();
            return true;
        }
        return false;
    }

    /// <summary>Klik sygnalizatora przy wyborze celu SZ: komunikat o deklarowanej jeździe, SZI i okno z przeszkodami do zaznaczenia.</summary>
    bool MorSzCel(string cel)
    {
        if (morSz == null || morSzCel != null) return false;
        if (cel == morSzStart) return true;
        morSzCel = cel;
        // SZ z menu, a wskazana droga to wyjazd na tor szlaku pod prąd – wykonaniem jest NSZ (Sz + W24, Ie-104 § 12)
        if (morSz.Label == "SZ" && JnwPodPrad(morSzStart, cel))
            morSz = ses is SimRailSession ? morSz with { Label = "NSZ", Line = $"{Oz(morSzStart)} NSZ" } : morSz with { Label = "NSZ" };
        var rd =ses.RouteTable.GetValueOrDefault(morSzStart, new()).Where(r => r.End == cel).OrderBy(r => r.Type == "P" ? 0 : 1).ThenBy(r => r.Variant).FirstOrDefault();
        var przeszkody = rd == null ? new List<string> { $"drogi {L(morSzStart)} → {L(cel)} nie ma w tablicy przebiegów – sprawdź ją w terenie" }
                       : PrzeszkodySz(rd, Ind);   // stan drogi teraz (WhyNot pomija zwrotnice do przełożenia – przy SZ nikt ich nie przełoży)
        przeszkody.InsertRange(0, WarunkiSz(morSzStart, cel, Ind));
        ses.Sim?.Rej.Log("Polecenie", $"Deklarowana jazda na SZ do {L(cel)}", "Sygnalizator", morSzStart, "PC");
        var droga = rd?.Edges.ToList() ?? new();
        if (!morSz.Line.EndsWith(" SZI"))
        {
            // NSZ nad grą: bez inicjacji w SUK – „Wykonaj” wysyła NSZ (jak oStop po „Potwierdź”)
            morPotw = morSz;
            mor.Potwierdzenie("p|" + morSz.Line, MorTytul(morSzStart, "NSZ"), MorGdzie(morSzStart) ?? punktMenu, Panel.ActualWidth, Panel.ActualHeight);
            mor.PotwierdzenieCzas(true, "Wykonanie polecenia NSZ");
            mor.Przeszkody(przeszkody);
            Panel.DrogaSz = droga; Panel.InvalidateVisual();
            return true;
        }
        morNsz = morSz.Label == "NSZ" ? morSz.Line : null;
        var r = Run(morSz.Line);
        MorOdrzucone(r);
        if (!r.Ok) { MorSzKoniec(); mor.PotwierdzenieUkryj(); Panel.InvalidateVisual(); return true; }
        mor.Przeszkody(przeszkody);
        // wzór SPE: droga jazdy na SZ turkusowa przerywana do wykonania albo rezygnacji – osobno od zaznaczenia, bo ClearSel
        // (klik w puste miejsce albo inny obiekt, odświeżenie okna potwierdzenia) czyścił ją, choć okno SZ dalej czekało
        Panel.DrogaSz = droga;
        Panel.InvalidateVisual();
        return true;
    }

    /// <summary>
    /// Przeszkody na drodze jazdy na SZ ze stanu na pulpicie – gdy nie ma własnego komputera zależności (pulpit nad grą):
    /// zwrotnice drogi i ochrony bocznej (położenie, kontrola, rozprucie, przekładanie), odcinki (zajętość, zamknięcie, brak kontroli),
    /// wykolejnice na drodze i w ochronie, sygnalizatory w ochronie bocznej bez „Stój”.
    /// </summary>
    static List<string> PrzeszkodySz(RouteDef rd, Indication I)
    {
        var w = new List<string>();
        void Zwr(string num, string pos, string gdzie)
        {
            if (!I.Sws.TryGetValue(num, out var s)) return;
            var z = "Zwrotnica " + L(num);
            if (s.NoData) w.Add($"{z}: brak danych{gdzie}");
            else if (s.Rozpr) w.Add($"{z}: rozprucie{gdzie}");
            else if (s.NoCtrl || s.Moving != null) w.Add($"{z}: brak kontroli położenia{gdzie}");
            else if (s.Pos != pos) w.Add($"{z} nie w położeniu {pos}{gdzie}");
            if (s.Uszkodzony) w.Add($"{z}: usterka{(string.IsNullOrEmpty(s.Usterka) ? "" : " – " + s.Usterka)}");
        }
        foreach (var (num, pos) in rd.Sw) Zwr(num, pos, "");
        foreach (var id in rd.Secs)
        {
            if (!I.Secs.TryGetValue(id, out var s)) continue;
            var o = "Odcinek " + L(id);
            if (s.NoData || s.BezKontroli) w.Add($"{o}: brak kontroli niezajętości");
            else if (s.TrainOcc) w.Add($"{o} zajęty");
            if (s.Closed) w.Add($"{o} zamknięty");
        }
        foreach (var id in rd.Ders)
            if (I.Ders.TryGetValue(id, out var d) && (d.On || d.NoCtrl || d.NoData || d.Rozpr)) w.Add($"Wykolejnica {L(id)} {(d.On ? "założona" : "bez kontroli położenia")}");
        foreach (var f in rd.Flank)
        {
            if (f.Kind == "sw") Zwr(f.Id, f.Pos, " – brak ochrony bocznej");
            else if (f.Kind == "der" && I.Ders.TryGetValue(f.Id, out var d) && (!d.On || d.NoCtrl || d.NoData)) w.Add($"Wykolejnica {L(f.Id)} zdjęta – brak ochrony bocznej");
            else if (f.Kind == "sig" && I.Sigs.TryGetValue(f.Id, out var g) && g.Aspect != Aspect.Stop) w.Add($"Sygnalizator {L(f.Id)} nie wskazuje „Stój” – brak ochrony bocznej");
        }
        return w.Distinct().ToList();
    }

    void MorSzKoniec() { Panel.DrogaSz = new(); morSz = null; morSzStart = null; morSzCel = null; Panel.TloSz = false; }

    /// <summary>Odrzucone polecenie w MOR-1 – także alarm (wzór SPE: „Polecenie odrzucone - SS: …”); po potwierdzeniu znika, bo przyczyna nie trwa.</summary>
    void MorOdrzucone(CmdResult r)
    {
        if (mor == null || r == null || r.Ok || string.IsNullOrEmpty(r.Msg)) return;
        if (ses is SimRailSession sr) { sr.Alarm("Polecenie odrzucone - SS: " + r.Msg); return; }   // pulpit nad grą: bez własnego rejestratora
        if (ses?.Sim == null) return;
        ses.Sim.Alarm("Polecenie odrzucone - SS: " + r.Msg, "Polecenie", "", "odrz|" + ses.Receive()?.T + "|" + r.Msg, () => false);
    }

    /// <summary>Tytuł okna potwierdzenia jak w SPE: „posterunek_obiekt : polecenie”.</summary>
    string MorTytul(string arg, string kod)
    {
        var post = Model.Station.PostOf(arg ?? "");
        return $"{(post == "" ? "" : Simulator.PostShort(station, post) + "_")}{Model.Station.Lbl(arg ?? "")} : {kod}";
    }
    Point? MorGdzie(string arg)
    {
        foreach (var k in new[] { "sig", "sw", "der", "blk", "sec", "prz" }) if (Panel.Miejsce(k, arg, punktMenu) is Point p) return p;
        return null;
    }

    /// <summary>NSZ wybrane z menu MOR-1: wiersz „s SZI”, którego wykonaniem w oknie potwierdzenia jest NSZ (a nie SZ).</summary>
    string morNsz;

    /// <summary>Napisy menu MOR-1, które nie są kodem z wiersza polecenia (SZ i NSZ wysyłają SZI, ZD – ZDP albo ZDM).</summary>
    static readonly HashSet<string> NapisyWlasneMor = new() { "SZ", "NSZ", "ZD", "JnW", "oKOOP" };

    /// <summary>Kolejność poleceń w menu wzoru (Zrodla/SPE_notatki.md § 5); pozostałe na końcu, w dotychczasowej kolejności.</summary>
    static readonly string[] PorzadekMor = { "Pociąg", "Manewr", "Plus", "Minus", "Stój", "Stop", "oStop", "Zmk", "oZmk", "KSR", "PlusBZ", "MinBZ", "ZeroLO", "ZCZ", "oZCZ", "SZI", "SZ", "NSZ", "ZDP", "ZDPP", "ZD", "NN", "oNN" };
    /// <summary>Menu blokady liniowej we wzorze (zrzut SPE właściciela 2026-12-15): Wbl, oWbl, Poz, Ko, dKo, dPo, A…; dalej pozostałe.</summary>
    static readonly string[] PorzadekBlokady = { "Wbl", "oWbl", "Poz", "Po", "Ko", "dKo", "dPo", "AZK", "Pzk", "PZM", "Zwbl", "Stop", "oStop" };
    int KolejnoscMor(PolecenieBtn p)
    {
        var kod = NapisMor(p).Split(' ')[0];
        var porz = selKind == "blk" ? PorzadekBlokady : PorzadekMor;
        int i = Array.FindIndex(porz, x => string.Equals(x, kod, StringComparison.Ordinal));
        if (i < 0) i = Array.FindIndex(porz, x => string.Equals(x, kod, StringComparison.OrdinalIgnoreCase));
        return i < 0 ? porz.Length : i;
    }

    /// <summary>Wskaźnik stacji MOR-1: A / V – menu NN, oNN (prawym przyciskiem, lewy nic nie robi – jak w SPE); StZal – Stój dla wszystkich sygnalizatorów.</summary>
    void OnWskaznik(string id, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (!int.TryParse(id, out var i) || i >= station.Indicators.Count) return;
        if (station.Indicators[i].Kind == PulpitStyl.WskNapiecie && e.ChangedButton != System.Windows.Input.MouseButton.Right) return;
        ClearSel(); Select("wsk", id);
    }

    (string, List<PolecenieBtn>, string) WskaznikCmds(string id)
    {
        if (!int.TryParse(id, out var i) || i >= station.Indicators.Count) return (null, null, null);
        var w = station.Indicators[i]; var I = Ind;
        return w.Kind switch
        {
            PulpitStyl.WskNapiecie => ("A / V", new List<PolecenieBtn>
            {
                new("NN", "NN", !I.Power.NN, true, "Załączenie napięcia nastawczego – polecenie specjalne"),
                new("ONN", "ONN", I.Power.NN, false, "Odłączenie napięcia nastawczego"),
            }, "Napięcie nastawcze"),
            PulpitStyl.WskStZal => ("StZal", new List<PolecenieBtn> { new("STOJ", "STW", true, false, "Sygnał „Stój” na wszystkich sygnalizatorach stacji") }, "Komputer zależności"),
            _ => (null, null, null),
        };
    }

    /// <summary>Napis polecenia pisownią Ie-104 („oStop”, „MinBZ”) zamiast wielkich liter ISDR.</summary>
    string NapisMor(PolecenieBtn p)
    {
        if (NapisyWlasneMor.Contains(p.Label)) return p.Label;
        var t = (p.Line ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int i = SystemNadrzedny.IndeksKodu(t, station);
        var kod = SystemNadrzedny.KodPolecenia(i < 0 ? p.Label : t[i]);
        if (kod == null || !SystemNadrzedny.Codes.TryGetValue(kod, out var opis)) return p.Label;
        return string.Join(" ", (i < 0 ? Array.Empty<string>() : t[(i + 1)..]).Select(x => x == "E" ? "→" : x == "W" ? "←" : x).Prepend(opis.Code));
    }

    /// <summary>Menu programu: w MOR-1 jasne i z pozycjami, które w EbiScreen są przyciskami na pasku i w tabelach.</summary>
    void WygladMenu(bool mor1)
    {
        if (pozycjeMor == null)
        {
            MenuItem P(string h, RoutedEventHandler f) { var m = new MenuItem { Header = h }; m.Click += f; return m; }
            miLogin = P("Logowanie", BtnLogin_Click);
            miCisza = P("Wycisz dźwięk alarmów", (s, e) => ChkMute.IsChecked = ChkMute.IsChecked != true);
            pozycjeMor = new() { miLogin, P("Wielkość obrazu…", SkalaObrazu_Click), P("Tabliczka…", Tabliczka_Click), P("Potwierdź wszystkie alarmy (KW)", Ack_Click), miCisza, P("Zapisz komunikaty do CSV…", Export_Click), new Separator() };
            for (int i = 0; i < pozycjeMor.Count; i++) MenuGlowne.Items.Insert(i, pozycjeMor[i]);
        }
        foreach (var p in pozycjeMor) p.Visibility = mor1 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var m in new[] { MenuGlowne, MenuSkalaObrazu })
        {
            if (mor1) { m.Style = (Style)ObudowaMor1.Zasoby["Mor1.Menu"]; m.Resources[typeof(MenuItem)] = ObudowaMor1.Zasoby["Mor1.PozycjaMenu"]; }
            else { m.ClearValue(StyleProperty); m.Resources.Remove(typeof(MenuItem)); }
        }
    }

    /// <summary>
    /// Polecenie specjalne czeka na potwierdzenie – małe okno przy jego obiekcie (ObudowaMor1.Potwierdzenie) zamiast okna EbiScreen.
    /// Polecenia zainicjowane w menu (SZI, ZDP) wykonuje się dalej z menu, jak dotąd.
    /// </summary>
    void MorPotwierdzenie(Indication I)
    {
        var q = I.Pending;
        if (q == null && (morPotw != null || morSz != null && morSzCel == null)) return;   // okno własne: „Potwierdź” albo wybór celu SZ
        if (q == null && morSzCel != null) MorSzKoniec();                                      // SZ wykonany, odrzucony albo minął czas
        if (q == null || q.Line == panelInit || !PokazujePotwierdzenie) { if (mor.Potwierdzane != null) mor.PotwierdzenieUkryj(); return; }
        var kod = q.Code != null && SystemNadrzedny.Codes.TryGetValue(q.Code, out var ci) ? ci.Code : q.Code;
        // napis jak w menu MOR-1: SZI – SZ albo NSZ, ZDP – ZD
        if (q.Code == "SZI") kod = morNsz == q.Line ? "NSZ" : "SZ"; else if (q.Code == "ZDP") kod = "ZD";
        var post = Model.Station.PostOf(q.Arg);
        var tytul = q.Code == "NN" ? $"{(station.Posts.Count > 0 ? Simulator.PostShort(station, station.Posts.Keys.First()) : "")} : {kod}"
                  : $"{(post == "" ? "" : Simulator.PostShort(station, post) + "_")}{Model.Station.Lbl(q.Arg)} : {kod}";
        Point? gdzie = null;
        if (q.Code == "NN") gdzie = Panel.Miejsce("wsk", Panel.Wskaznik(PulpitStyl.WskNapiecie), punktMenu);     // przy wskaźniku A / V
        else foreach (var k in new[] { "sig", "sw", "der", "blk", "sec", "prz" }) if ((gdzie = Panel.Miejsce(k, q.Arg, punktMenu)) != null) break;
        var klucz = q.Line + "|" + q.NotBefore;
        if (mor.Potwierdzane != klucz && selKind != null) ClearSel();   // okno zastępuje menu obiektu (jak na wzorze)
        mor.Potwierdzenie(klucz, tytul, gdzie ?? punktMenu, Panel.ActualWidth, Panel.ActualHeight);
        bool czynne = I.T >= q.NotBefore;
        mor.PotwierdzenieCzas(czynne, czynne ? $"Pozostało {Math.Max(0, Math.Ceiling(q.Until - I.T))} s na wykonanie" : $"Wykonanie możliwe za {Math.Ceiling(q.NotBefore - I.T)} s (Ie-104 § 11 ust. 13)");
    }

    void PotwierdzAlarm(EventRecord a) { a.Ack = true; ses.AckAlarm(a.Id); SortAlarms(); }
}
