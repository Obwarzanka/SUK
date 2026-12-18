// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace Lcs.Jzh;

/// <summary>
/// Test logiki JZH-111 na stacji testowej (Testy/stacja_testowa.jzh.json): przebiegi, ochrona boczna, przebiegi sprzeczne,
/// zwalnianie po przejeździe, Zcz, Zw, STOP, S, Sz, IZ, RZ, warianty. Wynik: wiersze „OK” / „BŁĄD”, na końcu „błędów: N”.
/// </summary>
public static class TestLogiki
{
    public static List<string> Uruchom(JzhProjekt p)
    {
        var wynik = new List<string>();
        int bledy = 0;
        void Spr(bool w, string opis)
        {
            wynik.Add((w ? "OK    " : "BŁĄD  ") + opis);
            if (!w) bledy++;
        }

        var spr = new Uklad(p).Sprawdz();
        Spr(!spr.Any(t => t.StartsWith("błąd")), $"kontrola zobrazowania bez błędów ({spr.Count(t => t.StartsWith("błąd"))})");

        var z = new Zaleznosci(p);
        Kostka K(string n) => z.Obiekt(n) ?? throw new InvalidOperationException($"brak obiektu {n} na stacji testowej");
        ZwrotnicaStan Zw(string n) => z.Zwrotnice[K(n)];
        SygnalizatorStan Sg(string n) => z.Sygnalizatory[K(n)];
        void Czas(double s) { for (double t = 0; t < s; t += 0.1) z.Tick(0.1); }

        // 1. przebieg wjazdowy A → H: zwrotnice 1 i 3 na plus, ochrona boczna przez D i Tm3
        var m = z.Wykonaj("P", K("A"), K("H"));
        Spr(z.Przebiegi.Count == 1 && z.Przebiegi[0].Stan == StanPrzebiegu.Nastawianie, "A – H: wybór przebiegu (" + m + ")");
        Czas(1);
        Spr(z.Przebiegi[0].Stan == StanPrzebiegu.Utwierdzony && Sg("A").Sygnal == Syg.Pociagowy, "A – H: utwierdzony, sygnał zezwalający na A");
        Spr(string.Join(",", z.Przebiegi[0].Odcinki.Select(o => o.Nazwa)) == "Z1,Z3,1", "A – H: sekcje Z1, Z3, 1");
        Spr(Zw("5").Ochrona.Count == 1 && Zw("5").Pol == Pol.Plus, "A – H: zwrotnica 5 na plus jako ochrona boczna zwrotnicy 1");

        // 2. przebieg sprzeczny B → E (tor 1 utwierdzony)
        m = z.Wykonaj("P", K("B"), K("E"));
        Spr(z.Przebiegi.Count == 1 && m.Contains("sprzeczny"), "B – E odrzucony jako sprzeczny (" + m + ")");

        // 3. zwrotnica w przebiegu nie przestawia się
        m = z.Wykonaj("-", K("1"));
        Spr(Zw("1").Pol == Pol.Plus && Zw("1").Cel == null && m.Contains("utwierdzona"), "zwrotnica 1 utwierdzona – „−” odrzucony");

        // 4. pociąg A → tor 1: zamknięcie semafora, zwalnianie kolejne
        z.PociagPrzed(K("A"));
        Czas(3);
        Spr(Sg("A").Sygnal == Syg.Stoj, "pociąg wjechał za A – sygnał Stój");
        Czas(30);
        Spr(z.Przebiegi.Count == 0 && z.Odcinki["1"].Zajety && !z.Odcinki["Z1"].Zajety && Zw("1").Przebieg == null, "A – H zwolniony po przejeździe, pociąg na torze 1");

        // 5. wyjazd H → szlak SzE i pociąg wyjeżdża
        m = z.Wykonaj("P", K("H"), K("SzE"));
        Czas(1);
        Spr(Sg("H").Sygnal == Syg.Pociagowy && Zw("2").Pol == Pol.Plus, "H – SzE: sygnał zezwalający (" + m + ")");
        z.Pociagi.Clear();
        z.PociagPrzed(K("H"));
        Czas(30);
        Spr(z.Przebiegi.Count == 0 && z.Odcinki.Values.All(o => !o.Zajety), "H – SzE zwolniony, pociąg zjechał na szlak");

        // 6. A → G: wariant przez zwrotnicę 1 na minus (przestawienie), Zcz na G – 120 s
        m = z.Wykonaj("P", K("A"), K("G"));
        Czas(0.2);
        Spr(Zw("5").Cel == Pol.Minus && Zw("1").Cel == null && Zw("1").Pol == Pol.Plus, "A – G: najpierw zwrotnica 5 (od końca przebiegu), 1 czeka (" + m + ")");
        Czas(0.5);
        Spr(Zw("5").Cel == Pol.Minus && Zw("1").Cel == Pol.Minus, "A – G: zwrotnica 1 rusza po rozruchu 5 – dwa napędy naraz");
        var m3 = z.Wykonaj("-", K("2"));
        Spr(Zw("2").Cel == null && m3.Contains("prąd nastawczy"), "trzecia zwrotnica przy dwóch pracujących napędach – odrzucona (" + m3 + ")");
        Czas(Zaleznosci.CzasPrzekladania + 1);
        Spr(Sg("A").Sygnal == Syg.Pociagowy && Zw("1").Pol == Pol.Minus && Zw("5").Pol == Pol.Minus, "A – G: utwierdzony, zwrotnice 1 i 5 na minus, sygnał zezwalający");
        Spr(Zw("3").Ochrona.Count == 0 && Zw("3").Przebieg == null, "A – G: zwrotnica 3 od ostrza – chronią sygnalizatory E i Tm3, zwrotnica wolna");
        m = z.Wykonaj("Zcz", K("G"));
        Spr(Sg("A").Sygnal == Syg.Stoj && z.Przebiegi[0].Zcz > 0, "Zcz na G: sygnał Stój, odliczanie (" + m + ")");
        Czas(Zaleznosci.CzasZcz - 2);
        Spr(z.Przebiegi.Count == 1, "Zcz: po 118 s przebieg jeszcze utwierdzony");
        Czas(3);
        Spr(z.Przebiegi.Count == 0 && z.Liczniki["Zcz"] == 1 && Zw("1").Przebieg == null, "Zcz: po 120 s przebieg zwolniony, licznik Zcz = 1");

        // 7. E → SzW (przez tarczę Tm1 – pośrednia, Ms2), STOP i Zw na E
        Czas(1);
        m = z.Wykonaj("P", K("E"), K("SzW"));
        Czas(3 * Zaleznosci.CzasPrzekladania + 1);
        Spr(Sg("E").Sygnal == Syg.Pociagowy && Sg("Tm1").Sygnal == Syg.Manewrowy, "E – SzW: E zezwalający, tarcza Tm1 po drodze Ms2 (" + m + ")");
        z.Wykonaj("STOP", K("E"));
        Spr(Sg("E").Sygnal == Syg.Stoj && Sg("E").Zamkniety, "STOP na E – Stój");
        m = z.Wykonaj("Zw", K("E"));
        Spr(Sg("E").Sygnal == Syg.Pociagowy && !Sg("E").Zamkniety, "Zw na E – sygnał przywrócony (" + m + ")");
        z.Wykonaj("Zcz", K("SzW"));
        Czas(Zaleznosci.CzasZcz + 1);
        Spr(z.Przebiegi.Count == 0, "E – SzW zwolniony czasowo");

        // 8. manewr Tm3 → Tm1 (zwrotnica 3 na minus), Zw na końcu zwalnia od razu
        m = z.Wykonaj("M", K("Tm3"), K("Tm1"));
        Czas(3 * Zaleznosci.CzasPrzekladania + 1);
        Spr(Sg("Tm3").Sygnal == Syg.Manewrowy && Zw("3").Pol == Pol.Minus, "Tm3 – Tm1: manewr, zwrotnica 3 na minus (" + m + ")");
        m = z.Wykonaj("Zw", K("Tm1"));
        Spr(z.Przebiegi.Count == 0 && Sg("Tm3").Sygnal == Syg.Stoj, "Zw na Tm1 – manewr zwolniony od razu (" + m + ")");

        // 9. wariant: zwrotnica 2 zamknięta na plus – przebieg B → D (tylko przez minus) niemożliwy
        z.Wykonaj("STOP", K("2"));
        m = z.Wykonaj("P", K("B"), K("D"));
        Spr(z.Przebiegi.Count == 0, "zwrotnica 2 zamknięta (STOP) na plus – B – D odrzucony (" + m + ")");
        z.Wykonaj("Zw", K("2"));
        m = z.Wykonaj("P", K("B"), K("D"));
        Czas(3 * Zaleznosci.CzasPrzekladania + 1);
        Spr(Sg("B").Sygnal == Syg.Pociagowy && Zw("2").Pol == Pol.Minus, "po Zw zwrotnicy 2: B – D nastawiony przez minus (" + m + ")");
        z.Wykonaj("Zcz", K("D"));
        Czas(Zaleznosci.CzasZcz + 1);

        // 10. ochrona boczna niemożliwa: zwrotnica 5 w obsłudze lokalnej nie chroni zwrotnicy 1 w przebiegu A – H
        z.Wykonaj("Ln", K("5"));
        m = z.Wykonaj("P", K("A"), K("H"));
        Spr(z.Przebiegi.Count == 0 && m.Contains("ochrony bocznej"), "zwrotnica 5 w Ln – brak ochrony bocznej, A – H przerwany (" + m + ")");
        z.Wykonaj("Zw", K("5"));

        // 11. IZ: zwrotnica na zajętym odcinku
        z.UstawZajetosc(z.Odcinki["Z1"], true);
        m = z.Wykonaj("-", K("1"));
        Spr(Zw("1").Cel == null && m.Contains("IZ"), "zwrotnica 1 na zajętym odcinku – bez IZ odrzucone");
        z.Wykonaj("IZ", K("1"));
        m = z.Wykonaj("-", K("1"));
        Czas(Zaleznosci.CzasPrzekladania + 0.5);
        Spr(Zw("1").Pol == Pol.Minus, "IZ + „−” – zwrotnica 1 przestawiona na zajętym odcinku (" + m + ")");
        z.UstawZajetosc(z.Odcinki["Z1"], false);

        // 12. rozprucie i RZ
        z.Rozpruj(Zw("2"));
        m = z.Wykonaj("RZ", K("2"));
        Spr(Zw("2").Rozpruta, "RZ przed doprowadzeniem iglic odrzucone");
        z.DoprowadzIglice(Zw("2"));
        m = z.Wykonaj("RZ", K("2"));
        Spr(!Zw("2").Rozpruta, "RZ po doprowadzeniu iglic (" + m + ")");

        // 13. sygnał zastępczy (trzymany) i licznik
        z.Wykonaj("Sz", K("B"));
        Spr(Sg("B").Sygnal == Syg.Zastepczy && z.Liczniki["Sz"] == 1, "Sz na B – sygnał zastępczy, licznik 1");
        z.SzWylacz();
        Spr(Sg("B").Sygnal == Syg.Stoj, "puszczenie Sz – Stój");
        m = z.Wykonaj("NSz", K("B"));
        Spr(Sg("B").Sygnal == Syg.Stoj, "NSz na B bez W24 odrzucone (" + m + ")");

        // 14. samoczynność: H – SzE z S, dwa pociągi
        z.Wykonaj("P", K("H"), K("SzE"));
        Czas(3 * Zaleznosci.CzasPrzekladania + 1);
        m = z.Wykonaj("S", K("H"));
        z.PociagPrzed(K("H"));
        Czas(30);
        Spr(z.Przebiegi.Count == 1 && Sg("H").Sygnal == Syg.Pociagowy, "samoczynność: po przejeździe przebieg został, H znów zezwalający (" + m + ")");
        z.Wykonaj("Zw", K("H"));
        z.Wykonaj("Zcz", K("SzE"));
        Czas(Zaleznosci.CzasZcz + 1);
        Spr(z.Przebiegi.Count == 0, "samoczynność wyłączona (Zw), przebieg zwolniony Zcz");

        // 15. przebieg złożony A → SzE (przez H bez zatrzymania)
        m = z.Wykonaj("P", K("A"), K("SzE"));
        Czas(3 * Zaleznosci.CzasPrzekladania + 1);
        Spr(Sg("A").Sygnal == Syg.Pociagowy && Sg("H").Sygnal == Syg.Pociagowy, "A – SzE: przebieg złożony, A i H zezwalające (" + m + ")");
        z.PociagPrzed(K("A"));
        Czas(60);
        Spr(z.Przebiegi.Count == 0 && z.Odcinki.Values.All(o => !o.Zajety), "A – SzE: przejazd przez stację, wszystko zwolnione");

        // 16. rejon manewrowy Rm1 (zwrotnica 5, granica: 1 w położeniu +)
        if (z.Obiekt("Rm1") != null)
        {
            m = z.Wykonaj("Ln", K("Rm1"));
            Spr(Zw("5").Lokalna && Zw("5").Rejon != null && Zw("1").OchronaRejonu.Count == 1, "Rm1 + Ln – rejon w obsłudze lokalnej, 1 utwierdzona w + (" + m + ")");
            m = z.Wykonaj("-", K("1"));
            Czas(0.5);
            Spr(Zw("1").Cel == null && Zw("1").Pol == Pol.Plus, "zwrotnica graniczna 1 nie da się przestawić (" + m + ")");
            m = z.Wykonaj("M", K("D"), K("K4"));
            Spr(z.Przebiegi.Count == 0, "przebieg przez rejon manewrowy odrzucony (" + m + ")");
            m = z.Wykonaj("Zw", K("5"));
            Spr(Zw("5").Lokalna, "Zw na zwrotnicy w rejonie – odrzucone (" + m + ")");
            z.PrzestawLokalnie(Zw("5"));
            Czas(3 * Zaleznosci.CzasPrzekladania + 1);
            Spr(Zw("5").Pol == Pol.Minus, "obsługa lokalna: 5 przestawiona na miejscu na −");
            z.PrzestawLokalnie(Zw("5"));
            Czas(3 * Zaleznosci.CzasPrzekladania + 1);
            m = z.Wykonaj("Zw", K("Rm1"));
            Spr(!Zw("5").Lokalna && Zw("1").OchronaRejonu.Count == 0, "Rm1 + Zw – rejon odwołany (" + m + ")");
            m = z.Wykonaj("Ln", K("Rm1"));
            z.Wykonaj("-", K("1"));
            Czas(3 * Zaleznosci.CzasPrzekladania + 1);
            m = z.Wykonaj("Zw", K("Rm1"));
            z.Wykonaj("-", K("1"));
            Czas(3 * Zaleznosci.CzasPrzekladania + 1);
            m = z.Wykonaj("Ln", K("Rm1"));
            Spr(!Zw("5").Lokalna, "Rm1 + Ln przy 1 w − (poza położeniem ochronnym) – odrzucone (" + m + ")");
            z.Wykonaj("+", K("1"));
            Czas(3 * Zaleznosci.CzasPrzekladania + 1);
        }

        // 17. rozwiązywanie przebiegu przy wciśniętym początku i końcu (Zcz, Zw), podpowiedź przy samym początku
        z.Wykonaj("P", K("A"), K("H"));
        Czas(3 * Zaleznosci.CzasPrzekladania + 1);
        m = z.Wykonaj("Zcz", K("A"));
        Spr(z.Przebiegi.Count == 1 && z.Przebiegi[0].Zcz < 0 && m.Contains("przycisk H + Zcz"), "Zcz na samym początku – odrzucone ze wskazaniem końca (" + m + ")");
        m = z.Wykonaj("Zw", K("A"), K("H"));
        Spr(z.Przebiegi.Count == 1 && m.Contains("Zcz"), "Zw na przebiegu pociągowym A – H odrzucone (" + m + ")");
        m = z.Wykonaj("Zcz", K("A"), K("H"));
        Spr(z.Przebiegi[0].Zcz > 0 && Sg("A").Sygnal == Syg.Stoj, "Zcz przy wciśniętych A i H – odliczanie (" + m + ")");
        Czas(Zaleznosci.CzasZcz + 1);
        Spr(z.Przebiegi.Count == 0, "A – H rozwiązany po 120 s");
        z.Wykonaj("M", K("Tm3"), K("Tm1"));
        Czas(3 * Zaleznosci.CzasPrzekladania + 1);
        m = z.Wykonaj("Zw", K("Tm3"), K("Tm1"));
        Spr(z.Przebiegi.Count == 0 && Sg("Tm3").Sygnal == Syg.Stoj, "Zw przy wciśniętych Tm3 i Tm1 – manewr rozwiązany od razu (" + m + ")");

        TestNormy(p, Spr);
        TestPradu(p, Spr);
        TestPlanu(Spr);
        TestSprzezen(Spr);
        TestPowtarzaczy(Spr);
        TestWariantow(Spr);
        TestModulow(p, Spr);
        TestGry(p, Spr);
        TypSrk.Test(Spr);

        wynik.Add($"błędów: {bledy}");
        return wynik;
    }

    /// <summary>
    /// Rozwiązywanie przebiegu z grą – atrapa moda (wolne porty UDP): polecenia po Zcz, zwalnianie kolejne przez odcinek,
    /// którego zajętości gra nie podaje. Nie sprawdza, jak polecenia przyjmuje prawdziwa gra.
    /// </summary>
    static void TestModulow(JzhProjekt p, Action<bool, string> spr)
    {
        var z = new Zaleznosci(p);
        var m = new ModulyStan(z);
        Kostka K(string n) => z.Obiekt(n);
        FazaModulu F(string n) => m.Stan(K(n)).Faza;
        void Czas(double s) { for (double t = 0; t < s; t += 0.1) z.Tick(0.1); }
        var moduly = p.Kostki.Where(ModulyStan.JestModulem).ToList();
        spr(moduly.All(k => m.Stan(k).Faza == FazaModulu.Spoczynek), $"moduły: stan zasadniczy – wszystkie w spoczynku ({moduly.Count})");

        m.Adresy(K("A"), null);
        spr(F("H") == FazaModulu.Sygnal && F("G") == FazaModulu.Sygnal && m.Stan(K("H")).Opis[^1].Contains("możliwy koniec"), "moduły: wciśnięty A – sygnał dochodzi do H i G jako możliwych końców");
        spr(F("B") == FazaModulu.Spoczynek || !m.Stan(K("B")).Opis[^1].Contains("możliwy koniec"), "moduły: B (przeciwny kierunek) nie jest możliwym końcem");
        m.Adresy(K("A"), K("H"));
        spr(F("1") == FazaModulu.Sygnal && F("3") == FazaModulu.Sygnal && F("H") == FazaModulu.Sygnal && F("G") == FazaModulu.Spoczynek, "moduły: wciśnięte A i H – tylko moduły na drodze");
        spr(z.Przebiegi.Count == 0 && z.Zwrotnice.Values.All(x => x.Cel == null), "moduły: podgląd niczego nie nastawia");
        m.Adresy(null, null);

        z.Wykonaj("P", K("A"), K("H"));
        spr(F("1") == FazaModulu.Nastawianie, "moduły: po rozkazie P – nastawianie");
        Czas(1);
        spr(F("A") == FazaModulu.Utwierdzony && F("1") == FazaModulu.Utwierdzony && F("H") == FazaModulu.Utwierdzony, "moduły: A, 1, H utwierdzone");
        spr(F("5") == FazaModulu.Ochrona && F("Tm3") == FazaModulu.Ochrona && F("D") == FazaModulu.Spoczynek, "moduły: 5 i Tm3 – ochrona boczna, D za zwrotnicą 5 niepotrzebny");
        z.UstawZajetosc(z.Odcinki["Z1"], true); Czas(0.3);
        spr(F("1") == FazaModulu.Przeszkoda && F("A") == FazaModulu.Spoczynek, "moduły: pociąg na Z1 – 1 zajęta, A na Stój");
        z.UstawZajetosc(z.Odcinki["Z3"], true); z.UstawZajetosc(z.Odcinki["Z1"], false); Czas(0.3);
        spr(F("1") == FazaModulu.Spoczynek && F("5") == FazaModulu.Spoczynek && F("H") == FazaModulu.Utwierdzony, "moduły: za pociągiem zwolnione 1 i jej ochrona 5, H jeszcze utwierdzony");
    }

    /// <summary>Zwalnianie i manewry wg BN-79/3506-33 p. 3.1.5 c, f oraz 3.1.6 a, c (zajętości ręczne).</summary>
    static void TestNormy(JzhProjekt p, Action<bool, string> spr)
    {
        Zaleznosci z = null;
        void Czas(double s) { for (double t = 0; t < s; t += 0.1) z.Tick(0.1); }
        void Odc(string o, bool zaj) { z.Odcinki[o].Zajety = zaj; Czas(0.3); }
        Syg S(string n) => z.Sygnalizatory[z.Obiekt(n)].Sygnal;

        z = new Zaleznosci(p);
        z.Wykonaj("P", z.Obiekt("A"), z.Obiekt("H")); Czas(1);
        Odc("Z1", true); Odc("Z1", false);
        spr(z.Odcinki["Z1"].Utwierdzony, "norma 3.1.5 c: Z1 zwolniony bez zajęcia Z3 – sekcja dalej utwierdzona");
        Odc("Z3", true);
        spr(!z.Odcinki["Z1"].Utwierdzony && z.Odcinki["Z3"].Utwierdzony, "norma 3.1.5 c: po zajęciu Z3 sekcja Z1 zwolniona");
        Odc("1", true); Odc("Z3", false);
        Czas(Zaleznosci.CzasZwolnieniaKonca - 2);
        spr(!z.Odcinki["Z3"].Utwierdzony && z.Odcinki["1"].Utwierdzony, "norma 3.1.5 f: koniec przebiegu utwierdzony jeszcze po 18 s");
        Czas(3);
        spr(z.Przebiegi.Count == 0, "norma 3.1.5 f: po 20 s koniec przebiegu zwolniony");

        // manewr E – Tm1 (Z3, Z1): bez ochrony bocznej (5 w obsłudze lokalnej), na zajęte odcinki, sygnał do zjechania z pierwszego
        z = new Zaleznosci(p);
        z.Wykonaj("Ln", z.Obiekt("5"));
        z.Odcinki["1"].Zajety = true; z.Odcinki["Z3"].Zajety = true;
        var m = z.Wykonaj("M", z.Obiekt("E"), z.Obiekt("Tm1")); Czas(1);
        spr(z.Przebiegi.Count == 1 && z.Przebiegi[0].Ochr.Count == 0 && S("E") == Syg.Manewrowy, "norma 3.1.6 a: manewr E – Tm1 bez ochrony bocznej i przy zajętym Z3 – sygnał zezwalający (" + m + ")");
        z.Wykonaj("Zw", z.Obiekt("Tm1"));
        z.Odcinki["Z3"].Zajety = false;
        z.Wykonaj("M", z.Obiekt("E"), z.Obiekt("Tm1")); Czas(1);
        spr(z.Przebiegi.Count == 1 && string.Join(",", z.Przebiegi[0].Odcinki.Select(o => o.Nazwa)) == "Z3,Z1", "norma: manewr E – Tm1 – sekcje Z3, Z1");
        Odc("Z3", true);
        spr(S("E") == Syg.Manewrowy, "norma 3.1.6 c: tabor na pierwszym odcinku – sygnał jeszcze zezwalający");
        Odc("1", false); Odc("Z1", true);
        spr(S("E") == Syg.Manewrowy && z.Odcinki["Z3"].Utwierdzony, "norma 3.1.6 c: tabor jeszcze nie zjechał z pierwszego odcinka");
        Odc("Z3", false);
        spr(S("E") == Syg.Stoj && z.Przebiegi.Count == 0, "norma 3.1.6 c, e: tabor zjechał – sygnał Stój, przebieg zwolniony bez opóźnienia");

        // manewr na jeden odcinek (Tm2 – K3): tabor z niego nie zjeżdża – sygnał gaśnie po zwolnieniu odcinka dojazdowego
        // na stacji testowej tor przed tarczą i za nią to jeden odcinek – w kopii część za tarczą jest osobnym odcinkiem
        var p2 = JzhProjekt.ZJson(p.DoJson());
        z = new Zaleznosci(p2);
        foreach (var kr in z.Szukaj(z.Obiekt("Tm2"), z.Obiekt("K3"), true)[0]) kr.K.Odcinek = "3b";
        z = new Zaleznosci(p2);
        z.Wykonaj("M", z.Obiekt("Tm2"), z.Obiekt("K3")); Czas(1);
        var doj = z.Odc(z.Obiekt("Tm2")); var cel = z.Przebiegi[0].Odcinki[^1];
        spr(z.Przebiegi[0].Odcinki.Count == 1 && doj != cel, "manewr na jeden odcinek: Tm2 – K3 z osobnym odcinkiem za tarczą");
        {
            Odc(doj.Nazwa, true); Odc(cel.Nazwa, true);
            spr(S("Tm2") == Syg.Manewrowy, "manewr na jeden odcinek: tabor jeszcze przed tarczą – sygnał zezwalający");
            Odc(doj.Nazwa, false);
            spr(S("Tm2") == Syg.Stoj && z.Przebiegi.Count == 0, "manewr na jeden odcinek: cały tabor za tarczą – Stój, przebieg zwolniony");
        }
    }

    /// <summary>Granica prądu nastawczego: przebieg czeka na zasilanie zajęte przez inne napędy, nigdy nie pracują trzy.</summary>
    static void TestPradu(JzhProjekt p, Action<bool, string> spr)
    {
        var z = new Zaleznosci(p);
        void Czas(double s) { for (double t = 0; t < s; t += 0.1) z.Tick(0.1); }
        z.Wykonaj("-", z.Obiekt("2")); Czas(0.5);
        z.Wykonaj("-", z.Obiekt("3")); Czas(0.5);
        z.Wykonaj("P", z.Obiekt("A"), z.Obiekt("G"));
        int naraz = 0, rozruchy = 0;
        var poprz = z.Zwrotnice.Values.Where(x => x.Cel != null).ToHashSet();
        for (int i = 0; i < 150 && !z.Przebiegi.All(r => r.Otwarty); i++)
        {
            z.Tick(0.1);
            var teraz = z.Zwrotnice.Values.Where(x => x.Cel != null).ToHashSet();
            naraz = Math.Max(naraz, teraz.Count);
            rozruchy = Math.Max(rozruchy, teraz.Count(x => !poprz.Contains(x)));
            poprz = teraz;
        }
        spr(z.Przebiegi.Count == 1 && z.Przebiegi[0].Otwarty && naraz == 2 && rozruchy == 1, $"prąd nastawczy: przebieg czeka na wolne zasilanie i się nastawia, napędów naraz najwyżej {naraz}, rozruchów naraz {rozruchy}");
    }

    static void TestGry(JzhProjekt wzor, Action<bool, string> spr)
    {
        var p = JzhProjekt.ZJson(wzor.DoJson());
        foreach (var k in p.Kostki) k.ObiektGry = k.Typ is TypKostki.Sygnalizator or TypKostki.Szlak && k.Nazwa != null ? "g_" + k.Nazwa : null;
        p.OdcinkiGry = new() { ["Z1"] = "t_Z1", ["1"] = "t_1" };   // Z3 bez zajętości z gry
        using var odbior = new System.Net.Sockets.UdpClient(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 0));
        var z = new Zaleznosci(p);
        using var most = new MostGry(((System.Net.IPEndPoint)odbior.Client.LocalEndPoint).Port);
        most.Start(0);
        using var gra = new PolaczenieGry(z, most);
        var zegar = DateTime.Now;
        gra.Teraz = () => zegar;
        void Stan(bool z1, bool t1) => most.Przyjmij(System.Text.Encoding.UTF8.GetBytes(
            $"{{\"v\":1,\"typ\":\"stan\",\"stacja\":\"Test\",\"obiekty\":[{{\"n\":\"t_Z1\",\"z\":{(z1 ? "true" : "false")}}},{{\"n\":\"t_1\",\"z\":{(t1 ? "true" : "false")}}}]}}"));
        void Czas(double s) { for (double t = 0; t < s; t += 0.1) { zegar = zegar.AddSeconds(0.1); gra.PrzedKrokiem(); z.Tick(0.1); gra.PoKroku(); } }
        List<string> Polecenia()
        {
            Thread.Sleep(200);
            var l = new List<string>();
            var od = new System.Net.IPEndPoint(System.Net.IPAddress.Any, 0);
            while (odbior.Available > 0)
            {
                using var d = System.Text.Json.JsonDocument.Parse(odbior.Receive(ref od));
                string T(string n) => d.RootElement.TryGetProperty(n, out var v) ? v.ToString() : "";
                l.Add($"{T("kod")} {T("order")} {T("nazwa")}{T("start")} {T("koniec")}".Trim());
            }
            return l;
        }
        Stan(false, false);
        z.Wykonaj("P", z.Obiekt("A"), z.Obiekt("H"));
        Czas(Zaleznosci.CzasPrzekladania + 1);
        var pol = Polecenia();
        spr(pol.Any(x => x.StartsWith("RouteOrder") && x.Contains("g_A g_H")), "gra: A – H wysłany (" + string.Join("; ", pol) + ")");
        z.Wykonaj("Zcz", z.Obiekt("H"));
        Czas(1);
        pol = Polecenia();
        spr(pol.Contains("IndividualOrder StopSignal g_A"), "gra: Zcz – sygnał Stój na A od razu (" + string.Join("; ", pol) + ")");
        Czas(Zaleznosci.CzasZcz + 1);
        pol = Polecenia();
        spr(z.Przebiegi.Count == 0 && pol.Contains("RouteSpecial ForceRelease g_A g_H"), "gra: po Zcz przebieg zwolniony także w grze (" + string.Join("; ", pol) + ")");

        z.Wykonaj("P", z.Obiekt("A"), z.Obiekt("H"));
        Czas(Zaleznosci.CzasPrzekladania + 1);
        Polecenia();
        Stan(true, false); Czas(1);
        Stan(true, true); Czas(1);
        spr(z.Odcinki["Z1"].Utwierdzony && z.Odcinki["Z3"].Utwierdzony, "gra: ogon pociągu na Z1 – Z1 i Z3 jeszcze utwierdzone");
        Stan(false, true); Czas(1);
        pol = Polecenia();
        spr(!z.Odcinki["Z1"].Utwierdzony && !z.Odcinki["Z3"].Utwierdzony && z.Odcinki["1"].Utwierdzony, "gra: Z1 i Z3 zwolnione, koniec przebiegu jeszcze utwierdzony");
        Czas(Zaleznosci.CzasZwolnieniaKonca + 1);
        pol.AddRange(Polecenia());
        spr(z.Przebiegi.Count == 0, "gra: A – H rozwiązany po przejeździe mimo odcinka Z3 bez zajętości z gry");
        spr(!pol.Any(x => x.StartsWith("RouteSpecial")), "gra: po przejeździe bez dodatkowego zwolnienia w grze");

        // pulpit zamknięty i uruchomiony ponownie: przebieg, który gra trzyma, wraca bez ponownego wysyłania
        var plik = System.IO.Path.GetTempFileName();
        try
        {
            Stan(false, false);
            void Migawka(bool sygnal, bool t1) => most.Przyjmij(System.Text.Encoding.UTF8.GetBytes(
                $"{{\"v\":1,\"typ\":\"stan\",\"stacja\":\"Test\",\"obiekty\":[{{\"n\":\"g_A\",\"pn\":{(sygnal ? 170 : 0)}}},{{\"n\":\"t_Z1\",\"z\":false}},{{\"n\":\"t_1\",\"z\":{(t1 ? "true" : "false")}}}]}}"));
            (Zaleznosci Z, List<string> Pol) Nowy(bool nastaw)
            {
                var z2 = new Zaleznosci(p);
                using var gra2 = new PolaczenieGry(z2, most) { PlikPrzebiegow = plik, Teraz = () => zegar };
                void Cz(double s) { for (double t = 0; t < s; t += 0.1) { zegar = zegar.AddSeconds(0.1); gra2.PrzedKrokiem(); z2.Tick(0.1); gra2.PoKroku(); } }
                Cz(6);
                if (nastaw) { z2.Wykonaj("P", z2.Obiekt("A"), z2.Obiekt("H")); Cz(Zaleznosci.CzasPrzekladania + 6); }
                return (z2, Polecenia());
            }
            Polecenia();
            Migawka(true, false);
            var n1 = Nowy(true);
            var n2 = Nowy(false);
            spr(n1.Z.Przebiegi.Count == 1 && n2.Z.Przebiegi.Count == 1 && n2.Z.Przebiegi[0].Opis == "A – H" && n2.Z.Sygnalizatory[n2.Z.Obiekt("A")].Sygnal == Syg.Pociagowy && n2.Pol.Count == 0,
                "gra: po ponownym uruchomieniu przebieg A – H wraca z sygnałem, bez poleceń do gry" + (n2.Pol.Count > 0 ? ": " + string.Join("; ", n2.Pol) : ""));
            Migawka(false, false);
            spr(Nowy(false).Z.Przebiegi.Count == 0, "gra: przebieg, którego gra już nie trzyma, nie wraca");
            Migawka(true, false);
            spr(Nowy(false).Z.Przebiegi.Count == 0, "gra: przebieg nieodtworzony jest usunięty z pamięci");
        }
        finally { System.IO.File.Delete(plik); }
        Stan(false, false);
        TestObcychPrzebiegow(wzor, spr);
        TestZwalnianiaWGrze(spr);

        // przebieg pociągowy w grze kończy się tylko na semaforze albo szlaku – tarcze po drodze go nie dzielą
        var zle = new List<string>();
        int ile = 0;
        foreach (var pocz in p.Kostki.Where(k => k.JestSemaforem))
            foreach (var kon in p.Kostki.Where(k => k != pocz && (k.JestSemaforem || k.Typ == TypKostki.Szlak)))
            {
                var zz = new Zaleznosci(p);
                zz.Wykonaj("P", pocz, kon);
                if (zz.Przebiegi.Count == 0) continue;
                ile++;
                zle.AddRange(PolaczenieGry.Odcinki(zz, zz.Przebiegi[0]).Where(x => !x.Start.JestSemaforem || !(x.Koniec.JestSemaforem || x.Koniec.Typ == TypKostki.Szlak)).Select(x => $"{x.Start.Nazwa}–{x.Koniec.Nazwa}"));
            }
        spr(ile > 0 && zle.Count == 0, $"gra: przebiegi pociągowe ({ile}) bez końców na tarczach" + (zle.Count > 0 ? ": " + string.Join(", ", zle.Distinct()) : ""));

        // dwa przebiegi naraz: Domino naciska początek i po 1 s koniec, więc do gry idą po kolei
        z.Wykonaj("Zcz", null); Stan(false, false); Czas(1); Polecenia();
        z.Wykonaj("P", z.Obiekt("A"), z.Obiekt("H"));
        // drugi – dowolny, który da się nastawić obok pierwszego
        var syg = p.Kostki.Where(k => k.Typ == TypKostki.Sygnalizator).ToList();
        foreach (var (a2, b2, r2) in syg.SelectMany(a => p.Kostki.Where(b => b != a && b.Typ is TypKostki.Sygnalizator or TypKostki.Szlak).SelectMany(b => new[] { (a, b, "P"), (a, b, "M") })))
        {
            if (r2 == "P" ? !a2.JestSemaforem || !(b2.JestSemaforem || b2.Typ == TypKostki.Szlak) : b2.Typ == TypKostki.Szlak) continue;
            z.Wykonaj(r2, a2, b2);
            if (z.Przebiegi.Count > 1) break;
        }
        int przeb = z.Przebiegi.Count;
        while (!z.Przebiegi.All(r => r.Otwarty) && zegar < DateTime.Now.AddHours(1)) { Czas(0.1); if (Polecenia().Any(x => x.StartsWith("RouteOrder"))) break; }
        Czas(1.5);
        bool zaWczesnie = Polecenia().Any(x => x.StartsWith("RouteOrder"));
        Czas(12);
        spr(przeb == 2 && !zaWczesnie && Polecenia().Any(x => x.StartsWith("RouteOrder")), $"gra: dwa przebiegi ({przeb}) wysłane po kolei, z odstępem");
    }

    /// <summary>Zwalnianie sekcyjne na grze: zwrotnica za pociągiem jest wolna na pulpicie, a gra zwalnia ją później.</summary>
    static void TestZwalnianiaWGrze(Action<bool, string> spr)
    {
        var p = StacjaWariantow();
        foreach (var k in p.Kostki) k.ObiektGry = k.Typ is TypKostki.Sygnalizator or TypKostki.Zwrotnica ? "g_" + k.Nazwa : null;
        p.OdcinkiGry = new() { ["d"] = "t_d", ["g"] = "t_g", ["s1"] = "t_s1", ["s2"] = "t_s2" };
        // A – B po plusie z pociągiem na torze d, potem A – B po minusie: zwrotnicę 1 trzyma jeszcze gra
        (Zaleznosci Z, List<int> Wyn) Uruchom(double graZwalniaPo)
        {
            var z = new Zaleznosci(JzhProjekt.ZJson(p.DoJson()));
            using var most = new MostGry(1);
            most.Start(0);
            var zegar = DateTime.Now;
            using var gra = new PolaczenieGry(z, most) { Teraz = () => zegar };
            ZwrotnicaStan z1 = z.Zwrotnice[z.Obiekt("1")], z2 = z.Zwrotnice[z.Obiekt("2")];
            Pol p1 = z1.Pol, p2 = z2.Pol;
            bool utw1 = false, utw2 = false, zaj1 = false, zajD = false;
            void Stan()
            {
                string Zw(ZwrotnicaStan w, Pol pol, bool utw, bool zaj) => $"{{\"n\":\"{w.K.ObiektGry}\",\"zw\":\"{PolaczenieGry.OrderDla(w.K, pol)}\",\"pn\":{(utw ? 8 : 0)},\"z\":{(zaj ? "true" : "false")}}}";
                most.Przyjmij(System.Text.Encoding.UTF8.GetBytes($"{{\"v\":1,\"typ\":\"stan\",\"stacja\":\"Test\",\"obiekty\":[{Zw(z1, p1, utw1, zaj1)},{Zw(z2, p2, utw2, false)},{{\"n\":\"t_d\",\"z\":{(zajD ? "true" : "false")}}}]}}"));
            }
            void Czas(double s)
            {
                for (double t = 0; t < s - 0.05; t += 0.1)
                {
                    zegar = zegar.AddSeconds(0.1);
                    // gra wykonuje polecenie po 3 s, ale nie na zwrotnicy utwierdzonej
                    if (z1.Cel is { } c && !utw1 && z.Teraz - z1.RuszylaO > 3) p1 = c;
                    if (z2.Cel is { } d && !utw2 && z.Teraz - z2.RuszylaO > 3) p2 = d;
                    Stan(); gra.PrzedKrokiem(); z.Tick(0.1); gra.PoKroku();
                }
            }
            Czas(1);
            z.Wykonaj("P", z.Obiekt("A"), z.Obiekt("B"));
            Czas(6); utw1 = utw2 = true; Czas(4);
            zaj1 = true; Czas(2); zajD = true; Czas(2); zaj1 = false; Czas(0.5);
            int wolnaNaPulpicie = !z1.Utwierdzona && z2.Utwierdzona ? 1 : 0;
            z.Wykonaj(Rozkazy.Minus, z.Obiekt("1"));
            int odmowa = z1.Cel == null && z.Dziennik[^1].Tekst.Contains("gra jeszcze ją trzyma") ? 1 : 0;
            // Domino trzyma cały przebieg: dopóki pociąg w nim jest, pulpit czeka bez alarmu
            Czas(PolaczenieGry.LimitZwalniania + 5);
            int bezAlarmu = z.Dziennik.Any(m => m.Tekst.Contains("gra trzyma ją dalej")) ? 0 : 1;
            // pociąg znika (wyjechał poza próbę); przebieg rozwiązany na pulpicie rozkazem, 1 trzyma jeszcze gra
            zajD = false; utw2 = false;
            z.Wykonaj("Zcz", z.Obiekt("B")); Czas(0.5);
            foreach (var r in z.Przebiegi.ToList()) { r.Zcz = 0.05; }
            Czas(0.3);
            z.P.UstawWariant("A", "B", new[] { "1-", "2-" });
            z.Wykonaj("P", z.Obiekt("A"), z.Obiekt("B"));
            int przyjety = z.Przebiegi.Count;
            Czas(2);
            int czeka = z1.Cel == null && z1.Pol == Pol.Plus ? 1 : 0;
            if (graZwalniaPo < 100) { Czas(graZwalniaPo); utw1 = false; Czas(15); }
            else Czas(PolaczenieGry.LimitZwalniania + 1);
            int gotowy = z.Przebiegi.Count == 1 && z.Przebiegi[0].Stan == StanPrzebiegu.Utwierdzony && z1.Pol == Pol.Minus ? 1 : 0;
            return (z, new() { wolnaNaPulpicie, odmowa, przyjety, czeka, gotowy, bezAlarmu });
        }
        var a = Uruchom(4);
        spr(a.Wyn[0] == 1, "gra: sekcja zwrotnicy 1 wolna na pulpicie, gdy pociąg zjechał na następną, 2 jeszcze utwierdzona");
        spr(a.Wyn[1] == 1, "gra: pojedyncze − na zwrotnicy trzymanej jeszcze przez grę – odmowa z właściwą przyczyną");
        spr(a.Wyn[2] == 1 && a.Wyn[3] == 1, "gra: następny przebieg przyjęty od razu, zwrotnica 1 czeka na zwolnienie w grze");
        spr(a.Wyn[4] == 1 && a.Z.Dziennik.Any(m => m.Tekst.Contains("zwolniona w grze")), "gra: po zwolnieniu w grze zwrotnica przestawiona, przebieg utwierdzony, opóźnienie w dzienniku (" + string.Join(" ", a.Wyn) + ")");
        spr(a.Wyn[5] == 1, "gra: pociąg w przebiegu dłużej niż 30 s, gra trzyma całość – bez alarmu");
        var b = Uruchom(1000);
        spr(b.Wyn[4] == 0 && b.Z.Dziennik.Count(m => m.Alarm && m.Tekst.Contains("gra trzyma ją dalej")) == 1, "gra: zwrotnica niezwolniona w grze – jeden alarm 30 s po rozwiązaniu przebiegu");
    }

    /// <summary>Przebieg, który jest tylko w grze: pulpit nie odtwarza swojego po jednej wspólnej zwrotnicy i zgłasza obcy sygnał.</summary>
    static void TestObcychPrzebiegow(JzhProjekt wzor, Action<bool, string> spr)
    {
        var p = JzhProjekt.ZJson(wzor.DoJson());
        foreach (var k in p.Kostki) k.ObiektGry = k.Typ is TypKostki.Sygnalizator or TypKostki.Zwrotnica && k.Nazwa != null ? "g_" + k.Nazwa : null;
        var zegar = DateTime.Now;
        var plik = System.IO.Path.GetTempFileName();
        try
        {
            var wz = new Zaleznosci(p);
            wz.Wykonaj("P", wz.Obiekt("A"), wz.Obiekt("H"));
            var zwr = wz.Przebiegi[0].Zwr;
            // utw – które zwrotnice drogi są utwierdzone w grze
            List<string> Uruchom(Func<int, bool> utw, bool sygnalA, out int przebiegow, out int alarmow)
            {
                using var most = new MostGry(1);
                most.Start(0);
                var ob = zwr.Select((x, i) => $"{{\"n\":\"{x.Z.K.ObiektGry}\",\"zw\":\"{PolaczenieGry.OrderDla(x.Z.K, x.P)}\",\"pn\":{(utw(i) ? 8 : 0)}}}").Append($"{{\"n\":\"g_A\",\"pn\":{(sygnalA ? 170 : 0)}}}");
                most.Przyjmij(System.Text.Encoding.UTF8.GetBytes($"{{\"v\":1,\"typ\":\"stan\",\"stacja\":\"Test\",\"obiekty\":[{string.Join(",", ob)}]}}"));
                var z = new Zaleznosci(p);
                using var gra = new PolaczenieGry(z, most) { PlikPrzebiegow = plik, Teraz = () => zegar };
                for (double t = 0; t < 13; t += 0.1) { zegar = zegar.AddSeconds(0.1); gra.PrzedKrokiem(); z.Tick(0.1); gra.PoKroku(); }
                przebiegow = z.Przebiegi.Count;
                alarmow = z.Dziennik.Count(m => m.Tekst.Contains("pulpit nie ma przebiegu od A"));
                return z.Dziennik.Select(m => m.Tekst).ToList();
            }
            void Zapis() => PamiecPrzebiegow.Zapisz(plik, p.Nazwa, zegar, new()
            {
                new ZapisPrzebiegu { Pocz = "A", Koniec = "H", Zwr = zwr.ToDictionary(x => x.Z.Nazwa, x => x.P == Pol.Plus), Otwarty = true, Sygnaly = new[] { true },
                    Zwolniony = new bool[wz.Przebiegi[0].Odcinki.Count], Przejechany = new bool[wz.Przebiegi[0].Odcinki.Count], Gra = { new[] { "g_A", "g_H", "P" } } }
            });
            Zapis(); Uruchom(i => true, true, out var n, out var al);
            spr(n == 1 && al == 0, "gra: wszystkie zwrotnice i sygnał – przebieg odtworzony, bez ostrzeżenia");
            Zapis(); Uruchom(i => i == 0, false, out n, out _);
            spr(zwr.Count > 1 && n == 0, "gra: utwierdzona tylko pierwsza zwrotnica (inny przebieg) – nie odtworzony");
            Zapis(); Uruchom(i => true, false, out n, out _);
            spr(n == 0, "gra: zwrotnice utwierdzone, ale bez przebiegu na A – nie odtworzony");
            System.IO.File.Delete(plik);
            Uruchom(i => true, true, out n, out al);
            spr(n == 0 && al == 1, "gra: sygnał na A bez przebiegu na pulpicie – jedno ostrzeżenie");

            // przebieg nastawiony, zanim włączono połączenie z grą
            using var most2 = new MostGry(1);
            most2.Start(0);
            for (int i = 0; i < 100; i++) wz.Tick(0.1);
            using var gra2 = new PolaczenieGry(wz, most2) { Teraz = () => zegar };
            most2.Przyjmij(System.Text.Encoding.UTF8.GetBytes("{\"v\":1,\"typ\":\"stan\",\"stacja\":\"Test\",\"obiekty\":[{\"n\":\"g_A\",\"pn\":0}]}"));
            for (int i = 0; i < 30; i++) { zegar = zegar.AddSeconds(0.1); gra2.PrzedKrokiem(); wz.Tick(0.1); gra2.PoKroku(); }
            spr(wz.Przebiegi.Count == 1 && wz.Dziennik.Count(m => m.Tekst.Contains("nastawiono przed włączeniem")) == 1, "gra: przebieg nastawiony przed połączeniem – jedno ostrzeżenie");
        }
        finally { System.IO.File.Delete(plik); }
    }

    /// <summary>Semafory A i B, między nimi tor górny (1-, 2-) i dolny (1+, 2+), za B szlak.</summary>
    public static JzhProjekt StacjaWariantow()
    {
        var p = new JzhProjekt { Nazwa = "Warianty", Kolumny = 8, Wiersze = 4 };
        Kostka T(int x, int y, string para, string o) => new() { X = x, Y = y, Pary = { para }, Odcinek = o };
        Kostka S(int x, string n, string o) => new() { X = x, Y = 2, Typ = TypKostki.Sygnalizator, Nazwa = n, Rodzaj = RodzajSyg.SemaforWjazdowy, Pary = { "W-E" }, Kierunek = Kier.E, Odcinek = o };
        p.Kostki.AddRange(new[]
        {
            new Kostka { X = 0, Y = 2, Typ = TypKostki.Szlak, Nazwa = "SzA", Pary = { "W-E" }, Kierunek = Kier.W, Odcinek = "s1" }, S(1, "A", "s1"),
            new Kostka { X = 2, Y = 2, Typ = TypKostki.Zwrotnica, Nazwa = "1", Wsp = Kier.W, Plus = Kier.E, Minus = Kier.NE, Odcinek = "z1" },
            T(3, 2, "W-E", "d"), T(4, 2, "W-E", "d"), T(3, 1, "SW-E", "g"), T(4, 1, "W-SE", "g"),
            new Kostka { X = 5, Y = 2, Typ = TypKostki.Zwrotnica, Nazwa = "2", Wsp = Kier.E, Plus = Kier.W, Minus = Kier.NW, Odcinek = "z2" },
            S(6, "B", "z2"), new Kostka { X = 7, Y = 2, Typ = TypKostki.Szlak, Nazwa = "SzB", Pary = { "W-E" }, Kierunek = Kier.E, Odcinek = "s2" },
        });
        return p;
    }

    /// <summary>Wariant zasadniczy z tablicy przebiegów: wybór drogi, przebieg złożony, pierwszeństwo STOP, wpis nieaktualny.</summary>
    static void TestWariantow(Action<bool, string> spr)
    {
        string Droga(string koniec, Action<JzhProjekt> zmien, Action<Zaleznosci> przed = null)
        {
            var p = StacjaWariantow();
            zmien(p);
            var z = new Zaleznosci(JzhProjekt.ZJson(p.DoJson()));
            przed?.Invoke(z);
            z.Wykonaj("P", z.Obiekt("A"), z.Obiekt(koniec));
            return z.Przebiegi.Count == 0 ? "brak" : string.Join(" ", z.PolozeniaDrogi(z.Przebiegi[0].Droga));
        }
        void Minus(JzhProjekt p) => p.UstawWariant("A", "B", new[] { "1-", "2-" });
        spr(Droga("B", _ => { }) == "1+ 2+", "wariant: bez wpisu – wg ustawień zwrotnic (1+ 2+)");
        spr(Droga("B", Minus) == "1- 2-", "wariant: zaznaczony w tablicy – 1- 2-");
        spr(Droga("SzB", Minus) == "1- 2-", "wariant: przebieg złożony A – SzB bierze wariant odcinka A – B");
        spr(Droga("SzB", p => { Minus(p); p.UstawWariant("A", "SzB", new[] { "1+", "2+" }); }) == "1+ 2+", "wariant: własny wpis przebiegu złożonego ma pierwszeństwo");
        spr(Droga("B", Minus, z => z.Wykonaj("STOP", z.Obiekt("1"))) == "1+ 2+", "wariant: zwrotnica 1 zamknięta na plus – droga 1+ 2+ mimo wpisu");
        spr(Droga("B", p => p.UstawWariant("A", "B", new[] { "1-", "9+" })) == "1+ 2+", "wariant: wpis niepasujący do torów – wg ustawień zwrotnic");
    }

    /// <summary>Powtarzacze sygnalizatorów sąsiada: zapis, obrót, kontrola, sygnał z gry.</summary>
    static void TestPowtarzaczy(Action<bool, string> spr)
    {
        var p = new JzhProjekt { Kolumny = 4, Wiersze = 2 };
        var k = new Kostka { X = 1, Y = 0, Pary = { "W-E" }, Odcinek = "s" };
        p.Kostki.Add(k);
        k.UstawPowtarzacz(Kier.W, "C1");
        k.UstawPowtarzacz(Kier.E, "E1");
        k.Powtarzacz(Kier.W).ObiektGry = "X_C1";
        k.Powtarzacz(Kier.E).ObiektGry = "X_E1";
        var kopia = JzhProjekt.ZJson(p.DoJson()).At(1, 0);
        spr(kopia.Powtarzacz(Kier.W)?.ObiektGry == "X_C1" && kopia.Powtarzacz(Kier.E)?.Nazwa == "E1", "powtarzacze sąsiada: zapis i odczyt");
        var obr = k.Kopia();
        obr.Przeksztalc(Kierunki.Odbicie);
        spr(obr.Powtarzacz(Kier.E)?.Nazwa == "C1" && k.Powtarzacz(Kier.W).Nazwa == "C1", "powtarzacze sąsiada: odbicie kostki, kopia niezależna");
        k.Tekst = "t";
        spr(new Uklad(p).Sprawdz().Count(t => t.Contains("powtarzacz")) == 1, "powtarzacze sąsiada: kontrola zgłasza tylko nakładający się podpis");

        using var most = new MostGry();
        using (var gniazdo = new System.Net.Sockets.UdpClient(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 0))) { var port = ((System.Net.IPEndPoint)gniazdo.Client.LocalEndPoint).Port; gniazdo.Close(); most.Start(port); }
        void Stan(int pn) => most.Przyjmij(System.Text.Encoding.UTF8.GetBytes($"{{\"v\":1,\"typ\":\"stan\",\"stacja\":\"Test\",\"obiekty\":[{{\"n\":\"x_c1\",\"pn\":{pn}}}]}}"));
        var z = new Zaleznosci(p);
        PowtarzaczSasiada c1 = k.Powtarzacz(Kier.W), e1 = k.Powtarzacz(Kier.E);
        using (var gra = new PolaczenieGry(z, most))
        {
            Stan(136); gra.PrzedKrokiem();
            bool swieci = z.SygnalySasiada.Contains(c1);
            spr(swieci && gra.PowtarzaczZGry(c1) && !gra.PowtarzaczZGry(e1), "gra: powtarzacz C1 świeci przy sygnale zezwalającym sąsiada, E1 gra nie podaje");
            Stan(8); gra.PrzedKrokiem();
            spr(!z.SygnalySasiada.Contains(c1), "gra: sygnał Stój u sąsiada gasi powtarzacz");
            Stan(136); gra.PrzedKrokiem();
        }
        spr(z.SygnalySasiada.Count == 0, "gra: rozłączenie gasi powtarzacz");
    }

    /// <summary>Zwrotnice sprzężone (połączenie torów): przestawiają się razem, przebieg utwierdza obie, kontrola wzajemności.</summary>
    static void TestSprzezen(Action<bool, string> spr)
    {
        var p = new JzhProjekt { Kolumny = 5, Wiersze = 3 };
        p.Kostki.AddRange(new[]
        {
            new Kostka { X = 0, Y = 0, Typ = TypKostki.Sygnalizator, Nazwa = "A", Rodzaj = RodzajSyg.SemaforWyjazdowy, Pary = { "W-E" }, Kierunek = Kier.E, Odcinek = "t1" },
            new Kostka { X = 1, Y = 0, Typ = TypKostki.Zwrotnica, Nazwa = "1", Wsp = Kier.W, Plus = Kier.E, Minus = Kier.SE, Odcinek = "z1", Sprzezona = "2" },
            new Kostka { X = 2, Y = 0, Pary = { "W-E" }, Odcinek = "t2" },
            new Kostka { X = 3, Y = 0, Typ = TypKostki.Szlak, Nazwa = "Sz1", Pary = { "W-E" }, Kierunek = Kier.E, Odcinek = "s1" },
            new Kostka { X = 1, Y = 1, Pary = { "W-E" }, Odcinek = "t3" },
            new Kostka { X = 2, Y = 1, Typ = TypKostki.Zwrotnica, Nazwa = "2", Wsp = Kier.E, Plus = Kier.W, Minus = Kier.NW, Odcinek = "z2", Sprzezona = "1" },
            new Kostka { X = 3, Y = 1, Pary = { "W-E" }, Odcinek = "t4" },
        });
        var bl = new Uklad(p).Sprawdz().Where(t => t.Contains("sprzę")).ToList();
        spr(bl.Count == 0, "zwrotnice sprzężone – kontrola bez błędów sprzężenia" + (bl.Count > 0 ? ": " + bl[0] : ""));
        p.At(2, 1).Sprzezona = null;
        spr(new Uklad(p).Sprawdz().Any(t => t.StartsWith("błąd") && t.Contains("niewzajemne")), "sprzężenie niewzajemne – błąd kontroli");
        p.At(2, 1).Sprzezona = "1";
        spr(JzhProjekt.ZJson(p.DoJson()).At(1, 0).Sprzezona == "2", "zapis i odczyt sprzężenia");

        var z = new Zaleznosci(p);
        var z1 = z.Zwrotnice[z.Obiekt("1")];
        var z2 = z.Zwrotnice[z.Obiekt("2")];
        z.Wykonaj("-", z.Obiekt("1"));
        for (int i = 0; i < 80; i++) z.Tick(0.1);
        spr(z1.Pol == Pol.Minus && z2.Pol == Pol.Minus, "przestawienie jednej zwrotnicy przestawia sprzężoną");
        z.Wykonaj("P", z.Obiekt("A"), z.Obiekt("Sz1"));
        for (int i = 0; i < 80; i++) z.Tick(0.1);
        var r = z.Przebiegi.FirstOrDefault();
        spr(r?.Otwarty == true && z1.Pol == Pol.Plus && z2.Pol == Pol.Plus, "przebieg przez zwrotnicę ustawia też sprzężoną");
        spr(r != null && z2.Ochrona.Contains(r) && z2.Przebieg == null, "przebieg utwierdza zwrotnicę sprzężoną spoza drogi (jak ochronną, bez drogi)");
        z.Wykonaj("-", z.Obiekt("2"));
        for (int i = 0; i < 10; i++) z.Tick(0.1);
        spr(z1.Pol == Pol.Plus && z2.Pol == Pol.Plus && z1.Cel == null && z2.Cel == null, "utwierdzona sprzężona – przestawienie pary niemożliwe");
        z.Wykonaj("Zcz", z.Obiekt("Sz1"));
        for (int i = 0; i < 2000 && z.Przebiegi.Count > 0; i++) z.Tick(0.1);
        spr(z.Przebiegi.Count == 0 && !z2.Utwierdzona, "zwolnienie przebiegu zwalnia zwrotnicę sprzężoną");

        // ochrona boczna: zwrotnica q chroni przebieg B – Sz2 w „−”; przebieg A – Sz1 chciałby jej w „+” – ochrona dalej, za jej ostrzem
        var o = new JzhProjekt { Kolumny = 5, Wiersze = 3 };
        o.Kostki.AddRange(new[]
        {
            new Kostka { X = 0, Y = 0, Typ = TypKostki.Sygnalizator, Nazwa = "A", Rodzaj = RodzajSyg.SemaforWyjazdowy, Pary = { "W-E" }, Kierunek = Kier.E, Odcinek = "a" },
            new Kostka { X = 1, Y = 0, Pary = { "W-E" }, Odcinek = "a" },
            new Kostka { X = 2, Y = 0, Typ = TypKostki.Zwrotnica, Nazwa = "p", Wsp = Kier.W, Plus = Kier.E, Minus = Kier.SE, Odcinek = "zp" },
            new Kostka { X = 3, Y = 0, Pary = { "W-E" }, Odcinek = "b" },
            new Kostka { X = 4, Y = 0, Typ = TypKostki.Szlak, Nazwa = "Sz1", Pary = { "W-E" }, Kierunek = Kier.E, Odcinek = "s1" },
            new Kostka { X = 2, Y = 1, Pary = { "SW-E" }, Odcinek = "c" },
            new Kostka { X = 3, Y = 1, Typ = TypKostki.Zwrotnica, Nazwa = "q", Wsp = Kier.E, Plus = Kier.W, Minus = Kier.NW, Odcinek = "zq" },
            new Kostka { X = 4, Y = 1, Pary = { "W-E" }, Odcinek = "c2", KoniecToru = Kier.E },
            new Kostka { X = 0, Y = 2, Typ = TypKostki.Sygnalizator, Nazwa = "B", Rodzaj = RodzajSyg.SemaforWyjazdowy, Pary = { "W-E" }, Kierunek = Kier.E, Odcinek = "d" },
            new Kostka { X = 1, Y = 2, Typ = TypKostki.Zwrotnica, Nazwa = "r", Wsp = Kier.W, Plus = Kier.E, Minus = Kier.NE, Odcinek = "zr" },
            new Kostka { X = 2, Y = 2, Pary = { "W-E" }, Odcinek = "e" },
            new Kostka { X = 3, Y = 2, Pary = { "W-E" }, Odcinek = "e" },
            new Kostka { X = 4, Y = 2, Typ = TypKostki.Szlak, Nazwa = "Sz2", Pary = { "W-E" }, Kierunek = Kier.E, Odcinek = "s2" },
        });
        var zo = new Zaleznosci(o);
        zo.Wykonaj("P", zo.Obiekt("B"), zo.Obiekt("Sz2"));
        for (int i = 0; i < 100; i++) zo.Tick(0.1);
        var q = zo.Zwrotnice[zo.Obiekt("q")];
        spr(zo.Przebiegi.Count == 1 && zo.Przebiegi[0].Otwarty && q.Pol == Pol.Minus && q.Utwierdzona, "ochrona boczna: q w „−” utwierdzona dla przebiegu B – Sz2");
        zo.Wykonaj("P", zo.Obiekt("A"), zo.Obiekt("Sz1"));
        for (int i = 0; i < 100; i++) zo.Tick(0.1);
        spr(zo.Przebiegi.Count == 2 && zo.Przebiegi.All(x => x.Otwarty) && q.Pol == Pol.Minus,
            "zwrotnica ochronna utwierdzona przez inny przebieg w innym położeniu – ochrona dalej, oba przebiegi" + (zo.Przebiegi.Count < 2 ? ": " + zo.Dziennik[^1].Tekst : ""));
    }

    /// <summary>Dwa równoległe tory w jednej kostce (osobne odcinki), wolny koniec wykolejnicy, licznik semafora, ZwS – potrzebne dla planu Zawiercia.</summary>
    static void TestPlanu(Action<bool, string> spr)
    {
        var p = new JzhProjekt { Kolumny = 5, Wiersze = 4 };
        Kostka S(int x, int y, string n, string para, Kier k, string o) => new() { X = x, Y = y, Typ = TypKostki.Sygnalizator, Nazwa = n, Rodzaj = RodzajSyg.SemaforWjazdowy, Pary = { para }, Kierunek = k, Odcinek = o };
        Kostka K(int x, int y, string n, string para, Kier k, string o) => new() { X = x, Y = y, Typ = TypKostki.Szlak, Nazwa = n, Pary = { para }, Kierunek = k, Odcinek = o };
        Kostka T(int x, int y, string para, string o) => new() { X = x, Y = y, Pary = { para }, Odcinek = o };
        // tor 1: (0,0) … w dół przez (2,1); tor 2: (0,1) … w dół przez tę samą kostkę (2,1)
        p.Kostki.AddRange(new[]
        {
            K(0, 0, "Sz1", "E-W", Kier.W, "s1"), S(1, 0, "A", "W-E", Kier.E, "s1"), T(2, 0, "W-S", "t1"),
            K(0, 1, "Sz2", "E-W", Kier.W, "s2"), S(1, 1, "B", "W-E", Kier.E, "s2"),
            new Kostka { X = 2, Y = 1, Pary = { "N-E", "W-S" }, Odcinek = "t1", Odcinek2 = "t2" },
            new Kostka { X = 3, Y = 1, Typ = TypKostki.Zwrotnica, Nazwa = "Wk1", Wsp = Kier.E, Plus = Kier.N, Minus = Kier.W, KoniecToru = Kier.N, Odcinek = "t1" },
            K(4, 1, "Sz3", "W-E", Kier.E, "s3"),
            T(2, 2, "N-E", "t2"), K(3, 2, "Sz4", "W-E", Kier.E, "s4"),
        });
        var bl = new Uklad(p).Sprawdz().Where(t => t.StartsWith("błąd") || t.Contains("rozłącznych")).ToList();
        spr(bl.Count == 0, "dwa łuki w kostce i wolny koniec wykolejnicy – kontrola bez błędów" + (bl.Count > 0 ? ": " + bl[0] : ""));
        var kopia = JzhProjekt.ZJson(p.DoJson());
        spr(kopia.At(2, 1).Odcinek2 == "t2" && kopia.At(3, 1).KoniecToru == Kier.N && kopia.At(2, 1).KoniecToru == null, "zapis i odczyt drugiego odcinka i wolnego końca toru");
        var z = new Zaleznosci(p);
        z.Wykonaj("P", z.Obiekt("A"), z.Obiekt("Sz3"));
        z.Wykonaj("P", z.Obiekt("B"), z.Obiekt("Sz4"));
        for (int i = 0; i < 80; i++) z.Tick(0.1);
        spr(z.Przebiegi.Count == 2 && z.Przebiegi.All(r => r.Otwarty), "dwa równoległe przebiegi przez jedną kostkę – nie są sprzeczne");
        spr(z.Zwrotnice[z.Obiekt("Wk1")].Pol == Pol.Minus, "wykolejnica przestawiona z położenia ochronnego dla przebiegu");
        z.Odcinki["t2"].Zajety = true;
        z.Tick(0.1);
        spr(z.Sygnalizatory[z.Obiekt("A")].Sygnal == Syg.Pociagowy && z.Sygnalizatory[z.Obiekt("B")].Sygnal == Syg.Stoj, "zajęcie drugiego łuku gasi tylko sygnał na jego torze");
        z.Wykonaj("S", z.Obiekt("A"));
        bool s1 = z.Przebiegi.Any(r => r.Samoczynny);
        z.Wykonaj("ZwS", z.Obiekt("A"));
        spr(s1 && !z.Przebiegi.Any(r => r.Samoczynny) && z.Przebiegi.Any(r => r.Pocz == z.Obiekt("A")), "ZwS wyłącza samoczynność, przebieg zostaje");
        z.Wykonaj("Sz", z.Obiekt("B"));
        z.SzWylacz();
        spr(z.Liczniki.GetValueOrDefault("Sz B") == 1 && !z.Liczniki.ContainsKey("Sz A") && z.Liczniki["Sz"] == 1, "licznik Sz osobny dla semafora");
    }
}
