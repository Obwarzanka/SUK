// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using Lcs.Jzh;

namespace Lcs.PulpitJzh;

/// <summary>
/// Pulpit JZH-111 (IZH-111) – uruchamianie zobrazowania z EdytorJZH.
///   PulpitJZH.exe [plik.jzh.json]               – pulpit (bez pliku: stacja testowa)
///   PulpitJZH.exe --test wynik.txt [zrzut.png] [wygląd.jzh.json] – test logiki na stacji testowej i zrzut okna pulpitu (wygląd – kopia stacji testowej z innymi kolorami)
///   PulpitJZH.exe --kontrola plik.jzh.json wynik.txt [zrzut.png] – kontrola zobrazowania i każdego możliwego przebiegu na pustej stacji
/// </summary>
public static class Program
{
    public static readonly string ErrorLog = Path.Combine(AppContext.BaseDirectory, "bledy.log");
    public static string StacjaTestowa => Path.Combine(AppContext.BaseDirectory, "Testy", "stacja_testowa.jzh.json");

    [STAThread]
    public static void Main(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.DispatcherUnhandledException += (s, e) =>
        {
            try { File.AppendAllText(ErrorLog, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {e.Exception}{Environment.NewLine}"); } catch { }
            e.Handled = true;
            MessageBox.Show("Wystąpił błąd – operacja przerwana, pulpit działa dalej.\n\n" + e.Exception.Message, "Pulpit JZH-111", MessageBoxButton.OK, MessageBoxImage.Warning);
        };

        if (args.Length > 1 && args[0] == "--test")
        {
            Test(app, args[1], args.Length > 2 ? args[2] : null, args.Length > 3 ? args[3] : StacjaTestowa);
            return;
        }

        if (args.Length > 2 && args[0] == "--kontrola")
        {
            Kontrola(args[1], args[2], args.Length > 3 ? args[3] : null);
            return;
        }

        string plik = args.Length > 0 ? args[0] : StacjaTestowa;
        JzhProjekt p;
        try { p = JzhProjekt.Wczytaj(plik); }
        catch (Exception ex)
        {
            MessageBox.Show($"Nie można wczytać {plik}:\n{ex.Message}", "Pulpit JZH-111");
            p = new JzhProjekt();
            plik = null;
        }
        app.Run(new PulpitOkno(p, plik));
    }

    /// <summary>Kontrola pliku stacji: „Sprawdź”, potem każda para początek – koniec, dla której jest droga, nastawiana osobno na pustej stacji.</summary>
    static void Kontrola(string plik, string wynik, string zrzut)
    {
        var p = JzhProjekt.Wczytaj(plik);
        var l = new List<string>(new Uklad(p).Sprawdz());
        l.Add($"błędów: {l.Count(x => x.StartsWith("błąd"))}, uwag: {l.Count(x => x.StartsWith("uwaga"))}");
        var z0 = new Zaleznosci(p);
        var konce = p.Kostki.Where(k => k.MaPrzyciskAdresowy && k.Typ is not (TypKostki.Zwrotnica or TypKostki.Rejon)).ToList();
        foreach (bool man in new[] { false, true })
        {
            int drog = 0, ok = 0;
            foreach (var a in konce.Where(k => k.Typ == TypKostki.Sygnalizator && (man ? !k.JestSemaforem || k.Manewrowy : k.JestSemaforem)))
                foreach (var b in konce.Where(b => b != a && (man ? b.Typ != TypKostki.Szlak : b.JestSemaforem || b.Typ == TypKostki.Szlak)))
                {
                    if (z0.Szukaj(a, b, man).Count == 0) continue;
                    drog++;
                    var z = new Zaleznosci(p);
                    PrzygotujBlokade(z, a, b);
                    var t = z.Wykonaj(man ? "M" : "P", a, b);
                    for (int i = 0; i < 3000 && z.Przebiegi.Any(r => !r.Otwarty); i++) z.Tick(0.1);
                    bool dobrze = z.Przebiegi.Any(r => r.Otwarty);
                    if (dobrze) ok++;
                    l.Add($"{(dobrze ? "OK   " : "BŁĄD ")} {(man ? "M" : "P")} {a.Nazwa} – {b.Nazwa}" + (dobrze ? "" : ": " + z.Dziennik[^1].Tekst + " / " + t));
                }
            l.Add($"przebiegi {(man ? "manewrowe" : "pociągowe")}: {ok} z {drog}");
        }
        File.WriteAllText(wynik, string.Join(Environment.NewLine, l) + Environment.NewLine, Encoding.UTF8);
        if (zrzut != null) new Plotno { P = p, S = 50 }.ZapiszPng(zrzut);
    }

    /// <summary>Blokada pozwala na sprawdzany przebieg: kierunek (pozwolenie) na wyjazd u nas albo, przy typie C, pociąg wyprawiony przez sąsiada do semafora wjazdowego.</summary>
    static void PrzygotujBlokade(Zaleznosci z, Kostka a, Kostka b)
    {
        foreach (var bl in z.Blokady.Values) bl.SasiadSamoczynny = false;
        if (b.Typ == TypKostki.Szlak && z.Blokada(b.Nazwa) is { } wyj)
        {
            if (FunkcjeBlokady.DlaTypu(wyj.B.Typ).Contains(FunkcjeBlokady.Wbl)) wyj.Polecenie(FunkcjeBlokady.Wbl);
            foreach (var f in new[] { FunkcjeBlokady.Poz, FunkcjeBlokady.Pzk }.Where(wyj.PoleceniaSasiada.Contains)) wyj.Sasiedni(f);
        }
        if (z.Blokady.Values.FirstOrDefault(x => x is BlokadaC && x.Wjazdowy?.K == a) is { } wj && wj != z.Blokada(b.Nazwa)) wj.Sasiedni(FunkcjeBlokady.Po);
    }

    /// <summary>Obsługa blokad w oknie pulpitu: własny przycisk szlaku, przycisk między strzałkami z rozkazem grupowym, menu instruktora.</summary>
    static int TestOkna(List<string> linie)
    {
        int bledy = 0;
        void Spr(bool w, string opis) { linie.Add((w ? "OK    " : "BŁĄD  ") + opis); if (!w) bledy++; }
        var p = TestBlokad.Stacja(JzhProjekt.Wczytaj(StacjaTestowa), new() { Typ = TypBlokady.Eac });
        // strzałki z przyciskiem na jednym z odcinków szlaku, własny przycisk Wbl, grupowe Pzk i Wbl
        var tor = p.Kostki.First(k => k.DwieSzczeliny);
        var strz = new Kostka { X = tor.X, Y = tor.Y, Typ = TypKostki.StrzalkiBlokady, Pary = new(tor.Pary), Odcinek = "o2", Szlak = "SzE", Kierunek = Kier.E, PrzyciskAdresowy = true };
        p.Ustaw(strz);
        var wbl = new Kostka { X = 20, Y = 9, Typ = TypKostki.PrzyciskBlokady, Rozkaz = FunkcjeBlokady.Wbl, Szlak = "SzE", ZLampka = true };
        var pzk = new Kostka { X = 21, Y = 9, Typ = TypKostki.Przycisk, Rozkaz = FunkcjeBlokady.Pzk };
        p.Ustaw(wbl); p.Ustaw(pzk);
        var okno = new PulpitOkno(p, null) { BezZegara = true };
        var b = (BlokadaSbl)okno.Z.Blokada("SzE");
        b.SasiadSamoczynny = false;
        okno.Klik(wbl);
        Spr(b.Zadanie == KierBlokady.Wyjazd && okno.Pl.V.Wcisniete.Contains(wbl), "pulpit: własny przycisk Wbl działa sam");
        var pozycje = okno.Menu(wbl).Items.OfType<System.Windows.Controls.MenuItem>().ToList();
        Spr(pozycje.Any(m => $"{m.Header}".StartsWith("Wyciągnij przycisk Wbl")) && pozycje.Any(m => $"{m.Header}".StartsWith("Sąsiad: Pzk")), "pulpit: menu blokady – wyciągnięcie Wbl i czynności sąsiada");
        b.Polecenie(FunkcjeBlokady.oWbl);
        b.Sasiedni(FunkcjeBlokady.Wbl);
        okno.Klik(strz);
        Spr(okno.Pl.V.Wcisniete.Any(k => k.Typ == TypKostki.Szlak && k.Nazwa == "SzE"), "pulpit: przycisk między strzałkami wciska szlak");
        okno.Klik(pzk);
        Spr(b.Kier == KierBlokady.Przyjazd, "pulpit: strzałki + grupowe Pzk – kierunek PRZYJAZD");
        // bez okno.Close(): zamknięcie jedynego okna kończy program przed zrzutem
        return bledy;
    }

    static void Test(Application app, string wynik, string zrzut, string wyglad)
    {
        var linie = new List<string>();
        int bledy = 0;
        try
        {
            var p = JzhProjekt.Wczytaj(StacjaTestowa);
            var w = TestLogiki.Uruchom(p);
            bledy = int.Parse(w[^1].Split(':')[1].Trim());
            linie.AddRange(w.Take(w.Count - 1));
            bledy += TestBlokad.Uruchom(JzhProjekt.Wczytaj(StacjaTestowa), linie);
            bledy += TestLicznikow.Uruchom(JzhProjekt.Wczytaj(StacjaTestowa), linie);

            // zapis i odczyt pliku bez zmian
            var json = p.DoJson();
            bool rt = JzhProjekt.ZJson(json).DoJson() == json;
            linie.Add((rt ? "OK    " : "BŁĄD  ") + "zapis / odczyt *.jzh.json bez zmian");
            if (!rt) bledy++;
        }
        catch (Exception ex)
        {
            linie.Add("BŁĄD  wyjątek: " + ex);
            bledy++;
        }

        try { bledy += TestOkna(linie); }
        catch (Exception ex) { linie.Add("BŁĄD  wyjątek: " + ex); bledy++; }

        // zrzut okna: przebieg wjazdowy A – G w trakcie przejazdu, manewr Tm2 – K3 nastawiany, zwrotnica 2 rozpruta
        // powtarzacze sąsiada przy torze szlaku SzE: C1 – sygnał zezwalający, E1 – Stój
        var pz = JzhProjekt.Wczytaj(wyglad);
        var torPowt = pz.Kostki.First(k => k.MiejsceNaPowtarzacz && k.Odcinek == pz.Kostki.First(x => x.Typ == TypKostki.Szlak && x.Nazwa == "SzE").Odcinek);
        torPowt.Tekst = null;
        torPowt.UstawPowtarzacz(Kier.E, "C1");
        torPowt.UstawPowtarzacz(Kier.W, "E1");
        var okno = new PulpitOkno(pz, StacjaTestowa)
        {
            BezZegara = true, WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = 0, ShowActivated = false, ShowInTaskbar = false
        };
        var z = okno.Z;
        void Czas(double s) { for (double t = 0; t < s; t += 0.1) z.Tick(0.1); }
        z.Wykonaj("P", z.Obiekt("A"), z.Obiekt("G"));
        Czas(5);
        z.PociagPrzed(z.Obiekt("A"));
        Czas(6);
        z.Wykonaj("P", z.Obiekt("H"), z.Obiekt("SzE"));
        Czas(1);
        z.Wykonaj("STOP", z.Obiekt("E"));
        z.Wykonaj("M", z.Obiekt("Tm2"), z.Obiekt("K3"));
        z.Wykonaj("Sz", z.Obiekt("B"));
        z.UstawZarowke(z.Sygnalizatory[z.Obiekt("D")], true);
        ((System.Windows.Controls.MenuItem)okno.Menu(torPowt).Items.OfType<System.Windows.Controls.MenuItem>().First(m => $"{m.Header}".StartsWith("Sygnalizator sąsiada C1"))).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
        okno.Adres(z.Obiekt("3"));
        okno.Odswiez();
        ModulyOkno moduly = null;
        if (zrzut != null)
        {
            moduly = okno.PokazModuly();
            moduly.Wybierz(z.Obiekt("1"));
        }
        okno.ContentRendered += (s, e) => okno.Dispatcher.BeginInvoke(() =>
        {
            linie.Add($"zrzut: {(zrzut ?? "—")}");
            linie.Add($"błędów: {bledy}");
            File.WriteAllText(wynik, string.Join(Environment.NewLine, linie) + Environment.NewLine, Encoding.UTF8);
            if (zrzut != null)
            {
                Plotno.ZrzutOkna(okno, zrzut);
                okno.Pl.ZapiszPng(Path.ChangeExtension(zrzut, null) + "_pulpit.png");
                // praca napędu zwrotnicy 1 – wychylony amperomierz
                var za = new Zaleznosci(pz);
                za.Wykonaj("-", za.Obiekt("1"));
                for (int i = 0; i < 10; i++) za.Tick(0.1);
                new Plotno { P = pz, Z = za, S = 50 }.ZapiszPng(Path.ChangeExtension(zrzut, null) + "_amperomierz.png");
                Plotno.ZrzutOkna(moduly, Path.ChangeExtension(zrzut, null) + "_moduly.png");
            }
            app.Shutdown();
        }, DispatcherPriority.ApplicationIdle);
        app.Run(okno);
    }
}
