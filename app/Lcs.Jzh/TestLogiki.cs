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
        Spr(Zw("1").Cel == Pol.Minus, "A – G: zwrotnica 1 przekładana na minus (" + m + ")");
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
        Czas(Zaleznosci.CzasPrzekladania + 1);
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
        Czas(Zaleznosci.CzasPrzekladania + 1);
        Spr(Sg("Tm3").Sygnal == Syg.Manewrowy && Zw("3").Pol == Pol.Minus, "Tm3 – Tm1: manewr, zwrotnica 3 na minus (" + m + ")");
        m = z.Wykonaj("Zw", K("Tm1"));
        Spr(z.Przebiegi.Count == 0 && Sg("Tm3").Sygnal == Syg.Stoj, "Zw na Tm1 – manewr zwolniony od razu (" + m + ")");

        // 9. wariant: zwrotnica 2 zamknięta na plus – przebieg B → D (tylko przez minus) niemożliwy
        z.Wykonaj("STOP", K("2"));
        m = z.Wykonaj("P", K("B"), K("D"));
        Spr(z.Przebiegi.Count == 0, "zwrotnica 2 zamknięta (STOP) na plus – B – D odrzucony (" + m + ")");
        z.Wykonaj("Zw", K("2"));
        m = z.Wykonaj("P", K("B"), K("D"));
        Czas(Zaleznosci.CzasPrzekladania + 1);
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
        Czas(Zaleznosci.CzasPrzekladania + 1);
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
        Czas(Zaleznosci.CzasPrzekladania + 1);
        Spr(Sg("A").Sygnal == Syg.Pociagowy && Sg("H").Sygnal == Syg.Pociagowy, "A – SzE: przebieg złożony, A i H zezwalające (" + m + ")");
        z.PociagPrzed(K("A"));
        Czas(60);
        Spr(z.Przebiegi.Count == 0 && z.Odcinki.Values.All(o => !o.Zajety), "A – SzE: przejazd przez stację, wszystko zwolnione");

        wynik.Add($"błędów: {bledy}");
        return wynik;
    }
}
