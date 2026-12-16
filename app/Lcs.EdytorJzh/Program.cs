// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using Lcs.Jzh;

namespace Lcs.EdytorJzh;

/// <summary>
/// Edytor zobrazowania pulpitu JZH-111 (IZH-111).
///   EdytorJZH.exe [plik.jzh.json]               – edytor
///   EdytorJZH.exe --test wynik.txt [zrzut.png]   – test edytora (operacje jak użytkownik) i zrzut okna
///   EdytorJZH.exe --przebiegi plik.jzh.json wynik.txt [zrzut.png] – tablica przebiegów pociągowych do pliku i zrzut okna (plik stacji bez zmian)
/// </summary>
public static class Program
{
    public static readonly string ErrorLog = Path.Combine(AppContext.BaseDirectory, "bledy.log");
    static string StacjaTestowa => Path.Combine(AppContext.BaseDirectory, "Testy", "stacja_testowa.jzh.json");

    [STAThread]
    public static void Main(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        bool test = args.Length > 1 && args[0] == "--test";
        app.DispatcherUnhandledException += (s, e) =>
        {
            try { File.AppendAllText(ErrorLog, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {e.Exception}{Environment.NewLine}"); } catch { }
            e.Handled = true;
            if (test) { File.WriteAllText(args[1], "BŁĄD  wyjątek: " + e.Exception + Environment.NewLine + "błędów: 1" + Environment.NewLine); app.Shutdown(); return; }
            MessageBox.Show("Wystąpił błąd – operacja przerwana, edytor działa dalej.\n\n" + e.Exception.Message, "Edytor JZH-111", MessageBoxButton.OK, MessageBoxImage.Warning);
        };
        if (test)
        {
            Test(app, args[1], args.Length > 2 ? args[2] : null);
            return;
        }
        if (args.Length > 2 && args[0] == "--przebiegi")
        {
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.Startup += (s, e) => { try { Przebiegi(args[1], args[2], args.Length > 3 ? args[3] : null); } finally { app.Shutdown(); } };
            app.Run();
            return;
        }
        app.Run(new EdytorOkno(args.Length > 0 ? args[0] : null));
    }

    /// <summary>Zrzut logiki gry pasujący do stacji testowej (te same tory, w grze: zwrotnica 5 jako „z77”, tor 2 z dwóch obwodów).</summary>
    static string ZrzutTestowy()
    {
        var log = new List<object>();
        foreach (var o in new[] { "l1_ts_it1", "l1_ts_itx", "l1_ts_ity", "l1_ts_itz", "l1_ts_it4", "l1_ts_iz1/3", "l1_ts_iz2", "l1_ts_iz5", "l1_it99", "l1_it98", "l1_it100" })
            log.Add(new { klucz = o, posterunek = o.Contains("_ts_") ? "Stacja" : "", pola = new { Type = "LogicalIsolated" } });
        var fiz = new List<object>();
        object[] Ob(string[] o) => o.Select(x => (object)new { nazwa = x }).ToArray();
        void Tor(string n, string a, string b, params string[] o) =>
            fiz.Add(new { klucz = n, posterunek = "Stacja", pola = new { Type = "PhysicalTrack", field_Public_Double_0 = 100.0 }, sasiedzi = new[] { a, b }.Where(x => x != null).ToArray(), obwody = Ob(o) });
        void Zwr(string n, string ostrze, string wprost, string bok, string o) =>
            fiz.Add(new { klucz = n, pola = new { Type = "PhysicalSwitch", InNeighbourName = ostrze, StraightNeighbourName = wprost, SideNeighbourName = bok, plus_iglicy = "Wprost", field_Public_Double_0 = 30.0 }, sasiedzi = new[] { ostrze, wprost, bok }, obwody = Ob(new[] { o }) });
        Zwr("z_Ts_1", "ta", "t13", "t15", "l1_ts_iz1/3");
        Zwr("z_Ts_3", "t13", "t1", "t3", "l1_ts_iz1/3");
        Zwr("z_Ts_2", "tb", "t1", "t2b", "l1_ts_iz2");
        Zwr("z77", "t2a", "t4", "t15", "l1_ts_iz5");
        Tor("ta", "ta2", "z_Ts_1", "l1_ts_iz1/3", "l1_it99"); Tor("ta2", "ta", null, "l1_it98");
        Tor("tb", "z_Ts_2", null, "l1_it100");
        Tor("t13", "z_Ts_1", "z_Ts_3", "l1_ts_iz1/3"); Tor("t15", "z_Ts_1", "z77", "l1_ts_iz5");
        Tor("t1", "z_Ts_3", "z_Ts_2", "l1_ts_it1"); Tor("t3", "z_Ts_3", null, "l1_ts_itz"); Tor("t4", "z77", null, "l1_ts_it4");
        Tor("t2a", "z77", "t2b", "l1_ts_itx"); Tor("t2b", "t2a", "z_Ts_2", "l1_ts_ity", "l1_ts_iz2");
        return System.Text.Json.JsonSerializer.Serialize(new { logiczne = log, fizyczne = fiz });
    }

    /// <summary>Blokady liniowe w edytorze: ustawienia, zestaw kostek trzech typów, zmiana nazwy szlaku, cofanie; zrzut zestawów w pracy.</summary>
    static void TestBlokad(EdytorOkno w, Action<bool, string> spr, string zrzut)
    {
        var przed = w.P.DoJson();
        var okno = w.OtworzBlokady(false);
        w.ZmienBlokade("SzE", b => b.Typ = TypBlokady.C);
        w.ZmienBlokade("SzE", b => { b.SemaforWjazdowy = "B"; b.Sasiad = "Stacja Wschodnia"; });
        spr(w.P.BlokadaDla("SzE")?.Typ == TypBlokady.C && w.P.BlokadaDla("SzW") == null, "blokady: typ C ustawiony dla jednego szlaku");
        int ile = w.WstawZestaw("SzE");
        spr(ile == 9, $"blokady: zestaw typu C – 8 kostek i stan w torze ({ile})");
        var k = w.Sprawdz(false);
        spr(!k.Any(t => t.StartsWith("błąd") || t.Contains("blokada szlaku")), "blokady: kontrola po wstawieniu zestawu bez błędów i uwag" + string.Concat(k.Where(t => t.Contains("blokad")).Select(t => " / " + t)));
        spr(w.WstawZestaw("SzE") == 0, "blokady: drugi raz nie ma czego wstawiać");
        var szl = w.P.Kostki.First(x => x.Typ == TypKostki.Szlak && x.Nazwa == "SzE");
        w.ZmienNazwe(szl, "1K");
        spr(w.P.BlokadaDla("1K") != null && w.P.Kostki.Count(x => x.JestBlokada && x.Szlak == "1K") == 7 && !w.Sprawdz(false).Any(t => t.StartsWith("błąd")), "blokady: nowa nazwa szlaku także w ustawieniach, przyciskach i licznikach");
        w.ZmienNazwe(w.P.Kostki.First(x => x.JestSemaforem && x.Nazwa == "B"), "Bx");
        spr(w.P.BlokadaDla("1K").SemaforWjazdowy == "Bx", "blokady: nowa nazwa semafora wjazdowego w ustawieniach");

        // zrzut: typ C w pracy (szlak 1K) i obok pulpit z Eap i Eac
        if (zrzut != null)
        {
            var z = new Zaleznosci(w.P);
            z.Blokada("1K").Sasiedni(FunkcjeBlokady.Poz);
            z.Wykonaj("P", z.Obiekt("H"), z.Obiekt("1K"));
            for (int i = 0; i < 60; i++) z.Tick(0.1);
            new Plotno { P = w.P, Z = z, S = 50 }.ZapiszPng(Path.ChangeExtension(zrzut, null) + "_blokada_c.png");
        }
        for (int i = 0; i < 3; i++) w.Cofnij();
        spr(w.P.DoJson() == przed, "blokady: cofnij – zestaw i ustawienia usunięte");

        w.ZmienBlokade("SzE", b => { b.Typ = TypBlokady.Eap; b.SemaforWjazdowy = "B"; });
        w.ZmienBlokade("SzW", b => { b.Typ = TypBlokady.Eac; b.SemaforWjazdowy = "A"; b.Odstepy = new() { "SzW" }; });
        int eap = w.WstawZestaw("SzE"), eac = w.WstawZestaw("SzW");
        k = w.Sprawdz(false);
        spr(eap == 8 && eac == 9 && !k.Any(t => t.StartsWith("błąd") || t.Contains("blokada szlaku")), $"blokady: zestawy Eap ({eap}) i Eac ({eac}) bez błędów i uwag" + string.Concat(k.Where(t => t.Contains("blokad")).Select(t => " / " + t)));
        if (zrzut != null)
        {
            (okno.WindowStartupLocation, okno.Left, okno.Top, okno.ShowActivated, okno.ShowInTaskbar) = (WindowStartupLocation.Manual, -20000, 0, false, false);
            okno.Show();
            okno.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Plotno.ZrzutOkna(okno, Path.ChangeExtension(zrzut, null) + "_blokady_okno.png");
            w.P.Kostki.First(x => x.Typ == TypKostki.StrzalkiBlokady && x.Szlak == "SzW").PrzyciskAdresowy = true;
            var z = new Zaleznosci(w.P);
            foreach (var b in z.Blokady.Values) b.SasiadSamoczynny = false;
            z.Blokada("SzE").Polecenie(FunkcjeBlokady.Wbl); z.Blokada("SzE").Sasiedni(FunkcjeBlokady.Poz);
            z.Wykonaj("P", z.Obiekt("H"), z.Obiekt("SzE"));
            z.Blokada("SzW").Sasiedni(FunkcjeBlokady.Wbl); z.Blokada("SzW").Polecenie(FunkcjeBlokady.Pzk);
            for (int i = 0; i < 60; i++) z.Tick(0.1);
            z.Odcinki["SzW"].Zajety = true;
            new Plotno { P = w.P, Z = z, S = 50 }.ZapiszPng(Path.ChangeExtension(zrzut, null) + "_blokada_eap_eac.png");
        }
        for (int i = 0; i < 4; i++) w.Cofnij();
        spr(w.P.DoJson() == przed, "blokady: cofnij zestawy Eap i Eac");
        okno.Close();
    }

    static void Przebiegi(string plik, string wynik, string zrzut)
    {
        var z = new Zaleznosci(JzhProjekt.Wczytaj(plik));
        var linie = new List<string>();
        foreach (var zlozone in new[] { false, true })
        {
            var czas = System.Diagnostics.Stopwatch.StartNew();
            var l = z.PrzebiegiPociagowe(zlozone);
            linie.Add($"# {(zlozone ? "ze złożonymi" : "bez złożonych")}: przebiegów {l.Count(w => w.Nr == 1)}, z wariantami {l.Count(w => w.Nr == 1 && w.Ile > 1)}, dróg {l.Count}, {czas.ElapsedMilliseconds} ms");
            if (!zlozone) linie.AddRange(l.Select(w => $"{w.Pocz.Nazwa} – {w.Koniec.Nazwa}\t{w.Nr}/{w.Ile}\t{(w.Zasadniczy ? "zasadniczy" : "")}\t{string.Join(" ", w.Polozenia)}"));
        }
        File.WriteAllLines(wynik, linie, Encoding.UTF8);
        if (zrzut == null) return;
        var ed = new EdytorOkno(plik) { BezPytan = true };
        var okno = ed.OtworzPrzebiegi(false);
        (okno.WindowStartupLocation, okno.Left, okno.Top, okno.ShowActivated, okno.ShowInTaskbar) = (WindowStartupLocation.Manual, -20000, 0, false, false);
        okno.Show();
        if (okno.Wiersze.FirstOrDefault(w => !w.Zasadniczy) is { } inny)
        {
            okno.Zaznacz(inny, true);
            okno.Wybierz(okno.Wiersze.First(w => w.Od == inny.Od && w.Do == inny.Do && w.Zasadniczy));
        }
        okno.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        Plotno.ZrzutOkna(okno, zrzut);
        ed.Pl.ZapiszPng(Path.ChangeExtension(zrzut, null) + "_droga.png");
        okno.Close();
    }

    /// <summary>Tablica przebiegów pociągowych: warianty, zaznaczenie zasadniczego, zmiana nazw, cofanie.</summary>
    static void TestPrzebiegow(EdytorOkno w, Action<bool, string> spr, string zrzut)
    {
        var byl = w.P;
        var przed = w.P.DoJson();
        w.WczytajDoTestu(TestLogiki.StacjaWariantow());
        var okno = w.OtworzPrzebiegi(false);
        var l = okno.Wiersze.Where(x => x.Od == "A" && x.Do == "B").ToList();
        spr(l.Count == 2 && l.Count(x => x.Zasadniczy) == 1 && l.First(x => x.Zasadniczy).Zwrotnice == "1+ 2+", $"przebiegi: A – B dwa warianty, domyślnie 1+ 2+ ({string.Join(" | ", l.Select(x => x.Zwrotnice))})");
        okno.Zaznacz(l.First(x => !x.Zasadniczy), true);
        l = okno.Wiersze.Where(x => x.Od == "A" && x.Do == "B").ToList();
        spr(l.Single(x => x.Zasadniczy).Zwrotnice == "1- 2-" && w.P.WariantyZasadnicze?.Count == 1, "przebiegi: zaznaczony 1- 2-, drugi odznaczony");
        spr(JzhProjekt.ZJson(w.P.DoJson()).WariantDla("A", "B")?.Zwrotnice.Count == 2, "przebiegi: wariant zapisany w projekcie");
        if (zrzut != null)
        {
            (okno.WindowStartupLocation, okno.Left, okno.Top, okno.ShowActivated, okno.ShowInTaskbar) = (WindowStartupLocation.Manual, -20000, 0, false, false);
            okno.Show();
            okno.Wybierz(l.Single(x => x.Zasadniczy));
            okno.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Plotno.ZrzutOkna(okno, Path.ChangeExtension(zrzut, null) + "_przebiegi.png");
            w.Pl.ZapiszPng(Path.ChangeExtension(zrzut, null) + "_przebiegi_droga.png");
        }
        w.ZmienNazwe(w.P.Kostki.First(k => k.Nazwa == "1"), "11");
        w.ZmienNazwe(w.P.Kostki.First(k => k.Nazwa == "B"), "C");
        spr(w.P.WariantDla("A", "C")?.Pasuje(new[] { "11-", "2-" }) == true && !w.Sprawdz(false).Any(t => t.Contains("wariant")), "przebiegi: nowe nazwy zwrotnicy i semafora także we wpisie");
        w.P.WariantyZasadnicze[0].Zwrotnice[0] = "11+";
        spr(w.Sprawdz(false).Any(t => t.StartsWith("uwaga") && t.Contains("wariant zasadniczy")), "przebiegi: wpis niepasujący do torów – uwaga w kontroli");
        w.Cofnij();
        spr(w.P.WariantyZasadnicze == null, "przebiegi: cofnij zaznaczenie");
        okno.Odswiez();
        okno.Zaznacz(okno.Wiersze.First(x => x.Od == "A" && !x.Zasadniczy), true);
        okno.Zaznacz(okno.Wiersze.First(x => x.Od == "A" && x.Zasadniczy), false);
        spr(w.P.WariantyZasadnicze == null && okno.Wiersze.First(x => x.Od == "A" && x.Zasadniczy).Zwrotnice == "1+ 2+", "przebiegi: odznaczenie wraca do ustawień zwrotnic");
        okno.Close();
        w.WczytajDoTestu(byl);
        spr(w.P.DoJson() == przed, "przebiegi: stacja testowa bez zmian");
    }

    static void Test(Application app, string wynik, string zrzut)
    {
        var linie = new List<string>();
        int bledy = 0;
        void Spr(bool w, string opis)
        {
            linie.Add((w ? "OK    " : "BŁĄD  ") + opis);
            if (!w) bledy++;
        }

        var w = new EdytorOkno(StacjaTestowa)
        {
            BezPytan = true, WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = 0, ShowActivated = false, ShowInTaskbar = false
        };
        w.ContentRendered += (s, e) => w.Dispatcher.BeginInvoke(() =>
        {
            try
            {
                var spr = w.Sprawdz(false);
                Spr(!spr.Any(t => t.StartsWith("błąd")), $"stacja testowa: kontrola bez błędów ({spr.Count} wierszy)");
                // liczniki Sz i amperomierz
                var jsLicz = w.P.DoJson();
                Spr(w.WstawLicznikiSz() == 0, "liczniki Sz: stacja testowa ma komplet");
                var jsBez = JzhProjekt.ZJson(jsLicz);
                jsBez.Kostki.RemoveAll(k => k.Typ == TypKostki.Licznik && k.Rozkaz == Rozkazy.Sz && k.Nazwa != null);
                w.WczytajDoTestu(jsBez);
                int ileSem = w.P.Kostki.Count(k => k.JestSemaforem);
                int polaPrzed = w.P.Kostki.SelectMany(k => k.Pola()).Distinct().Count();
                Spr(w.WstawLicznikiSz() == ileSem && new Uklad(w.P).SemaforyBezLicznika().Count == 0 && w.P.Kostki.SelectMany(k => k.Pola()).Distinct().Count() == polaPrzed + ileSem, $"liczniki Sz: wstawione {ileSem} na wolne pola");
                var semA = w.P.Kostki.First(k => k.JestSemaforem && k.Nazwa == "A");
                w.ZmienNazwe(semA, "Ax");
                Spr(new Uklad(w.P).SemaforyBezLicznika().Count == 0, "liczniki Sz: nowa nazwa semafora także w liczniku");
                w.ZmienNazwe(semA, "A");
                w.Cofnij();
                Spr(new Uklad(w.P).SemaforyBezLicznika().Count == ileSem, "liczniki Sz: jedno cofnięcie usuwa wszystkie");
                w.WczytajDoTestu(JzhProjekt.ZJson(jsLicz));
                var amp = w.P.Kostki.First(k => k.Typ == TypKostki.Amperomierz);
                w.WybierzPalete("Wybór (zaznacz kostkę)");
                w.Klik((amp.X + 1, amp.Y + 1), true);
                Spr(w.Pl.V.Zaznaczona == amp, "amperomierz: zaznacza się klikiem w dowolne jego pole");
                w.Zaznacz(null);
                int n0 = w.P.Kostki.Count;

                // wstawianie torów w pustym miejscu, dziedziczenie odcinka, zwrotnica z numerem
                Spr(w.WybierzPalete("Tor poziomy"), "paleta: tor poziomy");
                w.Klik((20, 9), true);
                w.Klik((21, 9), false);
                Spr(w.P.Kostki.Count == n0 + 2, "dwa tory wstawione");
                w.P.At(20, 9).Odcinek = "T";
                w.WybierzPalete("Zwrotnica ostrze ←, minus /");
                w.Klik((22, 9), true);
                var zw = w.P.At(22, 9);
                Spr(zw?.Typ == TypKostki.Zwrotnica && zw.Nazwa == "4", $"zwrotnica wstawiona z kolejnym numerem ({zw?.Nazwa})");
                Spr(zw?.Odcinek == null, "zwrotnica bez odcinka sąsiada (sąsiad 21,9 bez odcinka)");

                // obrót i cofnij
                w.Zaznacz(zw);
                w.Przeksztalc(Kierunki.Obrot);
                Spr(w.P.At(22, 9).Wsp == Kier.S, "obrót zwrotnicy o 90° (ostrze W → S)");
                w.Cofnij();
                Spr(w.P.At(22, 9).Wsp == Kier.W, "cofnij obrót");
                w.Ponow();
                Spr(w.P.At(22, 9).Wsp == Kier.S, "ponów obrót");

                // gumka i cofnij
                w.WybierzPalete("Gumka");
                w.Klik((20, 9), true);
                Spr(w.P.At(20, 9) == null, "gumka usuwa kostkę");
                w.Cofnij();
                Spr(w.P.At(20, 9)?.Odcinek == "T", "cofnij gumkę");

                // kontrola wykrywa wolne końce
                var bl = w.Sprawdz(false).Count(t => t.StartsWith("błąd"));
                Spr(bl > 0, $"kontrola wykrywa niepołączone tory ({bl} błędów)");
                Spr(w.WybierzPalete(EdytorOkno.PaletaPowtarzacz), "paleta: powtarzacz sąsiada");
                w.Klik((20, 9), true); w.Klik((20, 9), true); w.Klik((20, 9), true);
                Spr(w.P.At(20, 9).Powtarzacze?.Count == 2, "powtarzacz sąsiada: po jednym na kierunek jazdy");
                w.Cofnij(); w.Cofnij();
                Spr(w.P.At(20, 9)?.Powtarzacze == null, "cofnij wstawienie powtarzaczy");

                // zapis i odczyt
                var tmp = Path.Combine(Path.GetTempPath(), "edytor_jzh_test.jzh.json");
                Spr(w.Zapisz(false, tmp), "zapis do pliku");
                var json = w.P.DoJson();
                Spr(JzhProjekt.Wczytaj(tmp).DoJson() == json, "odczyt zapisanego pliku bez zmian");
                File.Delete(tmp);

                // powrót do stacji testowej do zrzutu
                while (w.P.Kostki.Count != n0) w.Cofnij();
                Spr(!w.Sprawdz(false).Any(t => t.StartsWith("błąd")), "cofnięcie wszystkich zmian – stacja jak na początku");

                // każdy przycisk ma własny kolor
                var przyciski = w.P.Kostki.Where(k => k.MaPrzycisk).ToList();
                Spr(przyciski.Count >= 2, $"stacja testowa ma przyciski ({przyciski.Count})");
                var sz = w.P.Kostki.FirstOrDefault(k => k.Typ == TypKostki.Przycisk && k.Rozkaz == Rozkazy.Sz);
                var nsz = w.P.Kostki.FirstOrDefault(k => k.Typ == TypKostki.Przycisk && k.Rozkaz == Rozkazy.NSz);
                Spr(sz != null && nsz != null && Rysownik.KolorPrzycisku(sz).ToString() == "#FF161616" && Rysownik.KolorPrzycisku(nsz).ToString() == "#FFC42A22",
                    "Sz czarny, NSz czerwony bez ustawiania (Ie-10 § 21 ust. 7 pkt 3)");
                w.UstawKolorPrzycisku(nsz, "#2457B8");
                Spr(w.Sprawdz(false).Any(t => t.StartsWith("błąd") && t.Contains("NSz")), "kontrola: NSz w kolorze niezgodnym z Ie-10 – błąd");
                w.Cofnij();
                Spr(!w.Sprawdz(false).Any(t => t.StartsWith("błąd")), "cofnij kolor NSz – bez błędów");
                przyciski = w.P.Kostki.Where(k => k.MaPrzycisk).ToList();   // cofnij wczytuje projekt od nowa
                var kolory = Rysownik.KoloryPrzyciskow.Select(x => x.Hex).ToArray();
                var dowolne = przyciski.Where(k => k.Typ != TypKostki.Przycisk || Rozkazy.KolorWgWytycznych(k.Rozkaz) == null).ToList();
                for (int i = 0; i < dowolne.Count; i++) w.UstawKolorPrzycisku(dowolne[i], kolory[i % kolory.Length]);
                Spr(dowolne.Select(k => k.KolorPrzycisku).Distinct().Count() == Math.Min(dowolne.Count, kolory.Length), "kolor ustawiony osobno dla każdego przycisku");
                Spr(!w.Sprawdz(false).Any(t => t.StartsWith("błąd")), "kolory przycisków zgodne z wytycznymi – kontrola bez błędów");
                var js = JzhProjekt.ZJson(w.P.DoJson());
                Spr(przyciski.All(k => js.At(k.X, k.Y)?.KolorPrzycisku == k.KolorPrzycisku), "kolory przycisków zapisane w projekcie");
                var p0 = przyciski[0]; var k0 = p0.KolorPrzycisku;
                w.UstawKolorPrzycisku(p0, "#123456");
                w.Cofnij();
                Spr(w.P.At(p0.X, p0.Y).KolorPrzycisku == k0, "cofnij zmianę koloru przycisku");

                // kolory kostek: cały pulpit, pędzel (także puste pole), jedna kostka, zapis, cofanie
                var bezKolorow = w.P.DoJson();
                Spr(!bezKolorow.Contains("KolorPulpitu") && !bezKolorow.Contains("KoloryKostek"), "kolory kostek: plik bez ustawień nie zmienia się");
                w.UstawKolorPulpitu("#A5B8A2");
                var pole = (X: 0, Y: 0);
                while (w.P.At(pole.X, pole.Y) != null) pole.X++;
                var kostka = w.P.Kostki.First(k => k.Typ == TypKostki.Przycisk);
                w.PedzelKoloru = "#9DC0CE";
                Spr(w.WybierzPalete(EdytorOkno.PaletaKolor), "paleta: pędzel koloru kostki");
                w.Klik(pole, true);
                w.Klik((kostka.X, kostka.Y), true);
                var zk = JzhProjekt.ZJson(w.P.DoJson());
                Spr(zk.KolorPulpitu == "#A5B8A2" && zk.KolorKostki(pole.X, pole.Y) == "#9DC0CE" && zk.KolorKostki(kostka.X, kostka.Y) == "#9DC0CE" && zk.At(kostka.X, kostka.Y) != null,
                    "kolory kostek: pulpit, puste pole i kostka – w zapisie");
                if (zrzut != null) w.Pl.ZapiszPng(Path.ChangeExtension(zrzut, null) + "_kolory_kostek.png");
                w.PedzelKoloru = null;
                w.Klik(pole, true);
                Spr(w.P.KolorKostki(pole.X, pole.Y) == null, "kolory kostek: pędzel „jak pulpit” kasuje własny kolor");
                for (int i = 0; i < 4; i++) w.Cofnij();
                Spr(w.P.DoJson() == bezKolorow, "kolory kostek: cofnij");

                // szczeliny: kolory i zabrudzenie w zapisie, cofanie
                w.UstawSzczeliny(p => { p.SzczelinaZgaszona = "#55554F"; p.SzczelinaBiala = "#FFE9B0"; p.SzczelinaCzerwona = "#C81E14"; p.ZabrudzenieSzczelin = 2; });
                var zs = JzhProjekt.ZJson(w.P.DoJson());
                Spr(zs.SzczelinaZgaszona == "#55554F" && zs.SzczelinaBiala == "#FFE9B0" && zs.SzczelinaCzerwona == "#C81E14" && zs.ZabrudzenieSzczelin == 2, "szczeliny: kolory i zabrudzenie w zapisie");
                w.Cofnij();
                Spr(w.P.DoJson() == bezKolorow, "szczeliny: cofnij, bez ustawień plik bez zmian");

                // przypisania do gry: lista z pliku, propozycje, przyjęcie, cofnięcie
                var listaGry = Path.Combine(Path.GetTempPath(), "edytor_jzh_test.stacje_gry.json");
                var nazwaStacji = w.P.Nazwa;
                w.P.Nazwa = "Stacja testowa";
                File.WriteAllText(listaGry, System.Text.Json.JsonSerializer.Serialize(new { stacje = new Dictionary<string, string>
                {
                    ["z_Ts_1"] = "Stacja", ["z_Ts_3"] = "Stacja", ["z_X_1"] = "Inna", ["Ts_A"] = "Stacja", ["Ts_B"] = "Stacja", ["Ts_Abl"] = "Stacja",
                    ["Ts_Akps"] = "Stacja", ["Ts_Bkps"] = "Stacja", ["l1_ts_it1"] = "Stacja", ["l1_ts_iz1/3"] = "Stacja", ["Automat Ts_A-1"] = "Stacja",
                } }));
                var okno = w.OtworzPrzypisania(false);
                okno.WczytajPlik(listaGry);
                File.Delete(listaGry);
                Spr(w.P.Kostki.All(k => k.ObiektGry == null) && w.P.OdcinkiGry == null, "gra: sama lista niczego nie przypisuje");
                int prop = okno.ZaznaczPropozycje();
                Spr(okno.PrzyjmijZaznaczone() == prop && prop == 7, $"gra: 7 propozycji przyjętych ({prop})");
                Kostka O(string n) => w.P.Kostki.First(k => k.MaPrzyciskAdresowy && k.Nazwa == n);
                Spr(O("1").ObiektGry == "z_Ts_1" && O("3").ObiektGry == "z_Ts_3" && O("5").ObiektGry == null, "gra: zwrotnice po numerze, tylko z wybranego posterunku");
                Spr(O("A").ObiektGry == "Ts_A" && O("B").ObiektGry == "Ts_B" && O("D").ObiektGry == null, "gra: sygnalizatory po nazwie, bez pary – puste");
                Spr(O("SzW").ObiektGry == "Ts_Akps" && O("SzE").ObiektGry == "Ts_Bkps", "gra: szlaki – semafor wjazdowy + kps");
                Spr(w.P.OdcinkiGry?.Count == 1 && w.P.OdcinkiGry["1"] == "l1_ts_it1", "gra: odcinek toru 1 – obwód it1");
                Spr(!w.Sprawdz(false).Any(t => t.StartsWith("błąd")), "gra: kontrola bez błędów");
                var zGra = w.P.DoJson();
                Spr(zGra.Contains("z_Ts_1") && JzhProjekt.ZJson(zGra).DoJson() == zGra, "gra: przypisania zapisane w projekcie");
                // lista z gry: małe litery, semafory jako „inny”, obiekty sąsiada; nazwa z pliku ma pierwszeństwo
                ObiektListyGry M(string n, string r) => new(n, "Stacja", PrzypisaniaGry.RodzajZNazwy(n, r));
                var pol = PrzypisaniaGry.Polacz(new[] { M("Ts_A", null), M("Ts_Akps", null) },
                    new[] { M("ts_a", "inny"), M("ts_b", "inny"), M("xx_b", "sygnalizator"), M("ts_boff", "inny"), M("ts_bbl", "blokada"), M("z_ts_1", "zwrotnica"), M("z_ts_1off", "inny") });
                var wp = PrzypisaniaGry.Wiersze(new JzhProjekt { Kostki = JzhProjekt.Wczytaj(StacjaTestowa).Kostki }, pol);
                string Pr(string n) => wp.First(x => x.Odcinek == null && x.K.Nazwa == n).Propozycja;
                Spr(pol.Count == 8 && Pr("A") == "Ts_A" && Pr("B") == "ts_b" && Pr("1") == "z_ts_1" && Pr("SzW") == "Ts_Akps", $"gra: lista z pliku połączona z listą z gry ({Pr("A")}, {Pr("B")}, {Pr("1")}, {Pr("SzW")})");
                O("5").ObiektGry = "z_Ts_1";
                Spr(w.Sprawdz(false).Any(t => t.StartsWith("błąd") && t.Contains("kilka razy")), "gra: ten sam obiekt dwa razy – błąd");
                O("5").ObiektGry = null;
                w.Cofnij();
                Spr(w.P.Kostki.All(k => k.ObiektGry == null) && w.P.OdcinkiGry == null, "gra: cofnij – wszystkie przypisania jedną zmianą");

                // układ torów gry (zrzut logiki): zwrotnica o innej nazwie, obwody na drodze między zwrotnicami, „+” na drugiej gałęzi
                var zrzutGry = Path.Combine(Path.GetTempPath(), "zrzut_edytor_jzh_test.json");
                File.WriteAllText(zrzutGry, ZrzutTestowy());
                w.P.Nazwa = "Stacja testowa";
                okno.WczytajPlik(zrzutGry);
                File.Delete(zrzutGry);
                int pewne = okno.ZaznaczPewne();
                Spr(okno.PrzyjmijZaznaczone() == pewne && pewne > 0, $"tory gry: przyjęte pewne propozycje ({pewne})");
                Spr(O("1").ObiektGry == "z_Ts_1" && O("5").ObiektGry == "z77", $"tory gry: zwrotnica 5 – inna nazwa w grze, po sąsiednich zwrotnicach ({O("5").ObiektGry})");
                string Ob(string o) => w.P.OdcinkiGry?.GetValueOrDefault(o);
                Spr(Ob("1") == "l1_ts_it1" && Ob("2")?.Split(", ").Order().SequenceEqual(new[] { "l1_ts_itx", "l1_ts_ity" }) == true && Ob("3") == "l1_ts_itz", $"tory gry: obwody torów 1, 2, 3 ({Ob("1")}; {Ob("2")}; {Ob("3")})");
                Spr(Ob("SzW") == "l1_it99" && Ob("SzE") == "l1_it100", $"tory gry: szlak – tylko pierwszy obwód za stacją ({Ob("SzW")}; {Ob("SzE")})");
                Spr(Ob("Z1") == null && Ob("Z2") == null, "tory gry: odcinki zwrotnic bez obwodów – zajętość podaje zwrotnica");
                w.Cofnij();
                var (listaT, toryT) = (okno.Lista, okno.Tory);
                List<WierszGry> Wt(Action<JzhProjekt> zmien)
                {
                    var p = JzhProjekt.Wczytaj(StacjaTestowa);
                    zmien(p);
                    return PrzypisaniaGry.Wiersze(p, listaT, toryT);
                }
                Kostka Zw(JzhProjekt p, string n) => p.Kostki.First(k => k.Typ == TypKostki.Zwrotnica && k.Nazwa == n);
                WierszGry Wz(List<WierszGry> l, string n) => l.First(x => x.Rodzaj == RodzajGry.Zwrotnica && x.K.Nazwa == n);
                Spr(Wt(_ => { }).All(x => x.Uwaga?.Contains("„+”") != true), "tory gry: „+” zgodny – bez uwag");
                Spr(Wz(Wt(p => { var k = Zw(p, "3"); (k.Plus, k.Minus) = (k.Minus, k.Plus); }), "3").Uwaga?.Contains("„+”") == true, "tory gry: „+” na drugiej gałęzi – uwaga");
                var zam = Wt(p => { var (a, b) = (Zw(p, "1"), Zw(p, "3")); (a.Nazwa, b.Nazwa) = (b.Nazwa, a.Nazwa); });
                Spr(Wz(zam, "3").Pewnosc != Pewnosc.Tory && Wz(zam, "3").Uwaga?.Contains("układ torów") == true, $"tory gry: zamienione numery 1 i 3 – niezgodność pokazana ({Wz(zam, "3").Pewnosc})");

                TestBlokad(w, Spr, zrzut);
                TestPrzebiegow(w, Spr, zrzut);

                O("1").Odcinek = "1";
                Spr(w.Sprawdz(false).Any(t => t.StartsWith("uwaga") && t.Contains("rozłącznych")), "kontrola: zwrotnica i oddalony tor w jednym odcinku – uwaga");
                O("1").Odcinek = "Z1";
                okno.Close();
                w.P.Nazwa = nazwaStacji;
                w.Sprawdz(false);
                w.WybierzPalete("Zwrotnica ostrze ←, minus /");
                w.Zaznacz(w.P.At(4, 6));
            }
            catch (Exception ex) { Spr(false, "wyjątek: " + ex); }

            linie.Add($"zrzut: {(zrzut ?? "—")}");
            linie.Add($"błędów: {bledy}");
            File.WriteAllText(wynik, string.Join(Environment.NewLine, linie) + Environment.NewLine, Encoding.UTF8);
            w.Dispatcher.BeginInvoke(() =>
            {
                if (zrzut != null) Plotno.ZrzutOkna(w, zrzut);
                app.Shutdown();
            }, DispatcherPriority.ApplicationIdle);
        }, DispatcherPriority.ApplicationIdle);
        app.Run(w);
    }
}
