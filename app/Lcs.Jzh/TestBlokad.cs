// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace Lcs.Jzh;

using F = FunkcjeBlokady;

/// <summary>
/// Test blokad liniowych (PLAN_BLOKADY_JZH.md § 5) na kopii stacji testowej: szlak SzE, semafor wjazdowy B, wyjazd z H i G.
/// Wiersze „OK” / „BŁĄD” jak w <see cref="TestLogiki"/>.
/// </summary>
public static class TestBlokad
{
    /// <summary>Stacja testowa z blokadą na szlaku SzE. Blokada samoczynna: szlak podzielony na trzy odstępy o1, o2, o3 (dwa w jednej kostce).</summary>
    public static JzhProjekt Stacja(JzhProjekt wzor, BlokadaSzlaku b)
    {
        var p = JzhProjekt.ZJson(wzor.DoJson());
        b.Szlak = "SzE";
        b.SemaforWjazdowy ??= "B";
        p.Blokady = new() { b };
        if (b.Typ is not (TypBlokady.Eac or TypBlokady.Sbl1)) return p;
        b.Odstepy = new() { "o1", "o2", "o3" };
        foreach (var k in p.Kostki.Where(k => k.Odcinek == "SzE")) k.Odcinek = k.Typ switch { TypKostki.Sygnalizator => "o1", TypKostki.Szlak => "o3", _ => "o2" };
        var t = p.Kostki.First(k => k.Odcinek == "o2");
        t.Odcinek2 = "o3";
        return p;
    }

    public static int Uruchom(JzhProjekt wzor, List<string> wynik)
    {
        int bledy = 0;
        void Spr(bool w, string opis)
        {
            wynik.Add((w ? "OK    " : "BŁĄD  ") + opis);
            if (!w) bledy++;
        }
        TypC(wzor, Spr);
        TypC1(wzor, Spr);
        Eap(wzor, Spr);
        Sbl(wzor, Spr);
        Gra(wzor, Spr);
        Kontrola(wzor, Spr);
        return bledy;
    }

    /// <summary>Skróty do jednej próby.</summary>
    sealed class Proba
    {
        public readonly Zaleznosci Z;
        public readonly BlokadaStan Bl;
        public Proba(JzhProjekt wzor, BlokadaSzlaku b, bool sasiadSam = false)
        {
            Z = new Zaleznosci(Stacja(wzor, b));
            Bl = Z.Blokada("SzE");
            Bl.SasiadSamoczynny = sasiadSam;
        }
        public BlokadaC C => (BlokadaC)Bl;
        public BlokadaEap E => (BlokadaEap)Bl;
        public BlokadaSbl S => (BlokadaSbl)Bl;
        public Kostka K(string n) => Z.Obiekt(n);
        public Syg Syg(string n) => Z.Sygnalizatory[K(n)].Sygnal;
        public void Czas(double s) { for (double t = 0; t < s - 0.01; t += 0.1) Z.Tick(0.1); }
        public string P(string a, string b) { var m = Z.Wykonaj("P", K(a), K(b)); Czas(Zaleznosci.CzasPrzekladania + 1); return m; }
        public string Prz(string f) => Z.PolecenieBlokady("SzE", f);
        public int Licznik(string f) => Z.Liczniki.GetValueOrDefault(Rozkazy.KluczLicznika(f, "SzE"));
        public void Odc(string o, bool zaj) { Z.Odcinki[o].Zajety = zaj; Czas(0.3); }
        public bool Dziennik(string t) => Z.Dziennik.Any(m => m.Tekst.Contains(t));
        /// <summary>Pociąg przejeżdża przebieg wjazdowy B → tor (zajętości ręczne).</summary>
        public void Wjazd(string tor) { Odc("SzE", true); Odc("Z2", true); Odc("SzE", false); Odc(tor, true); Odc("Z2", false); }
    }

    static void TypC(JzhProjekt wzor, Action<bool, string> spr)
    {
        BlokadaSzlaku C(bool poz, bool sam = false) => new() { Typ = TypBlokady.C, PozwoleniePocz = poz, PoSamoczynne = sam };

        // bez pozwolenia – przebieg się utwierdza, sygnału nie ma; po Poz sąsiada sygnał się pojawia
        var p = new Proba(wzor, C(false));
        p.P("H", "SzE");
        spr(p.Z.Przebiegi.Count == 1 && p.Z.Przebiegi[0].Stan == StanPrzebiegu.Utwierdzony && p.Syg("H") == Syg.Stoj && p.Dziennik("pozwolenie (Poz) jest u sąsiada"), "typ C: bez pozwolenia przebieg utwierdzony, na H Stój, powód w dzienniku");
        spr(p.Bl.Lampa(F.Poz) == Swiatlo.Czerwone && p.Prz(F.Poz).Contains("u sąsiada"), "typ C: Poz bez pozwolenia odrzucone, szczelina Poz czerwona");
        p.Bl.Sasiedni(F.Poz); p.Czas(0.3);
        spr(p.Syg("H") == Syg.Pociagowy && p.C.Pwl && p.Bl.Lampa(F.Pwl) == Swiatlo.Czerwone && p.Bl.Lampa(F.Poz) == Swiatlo.Biale, "typ C: po Poz sąsiada sygnał na H, Pwl czerwona");
        p.Czas(5);
        spr(p.Syg("H") == Syg.Pociagowy, "typ C: sygnał nie gaśnie sam po odpadnięciu przeciwwtórności");
        spr(p.Prz(F.Po).Contains("Stój") && p.C.Stan == BlokadaC.StanSzlaku.Wolny, "typ C: Po przy sygnale zezwalającym odrzucone");
        spr(p.Prz(F.Poz).Contains("Po") && p.C.Pozwolenie, "typ C: Poz przy Pwl odrzucone");
        spr(p.Z.Wykonaj("S", p.K("H")).Contains("półsamoczynn") && !p.Z.Przebiegi[0].Samoczynny, "typ C: samoczynność S na szlak odrzucona");
        p.Z.Wykonaj("STOP", p.K("H")); p.Czas(0.3);
        var m = p.Z.Wykonaj("Zw", p.K("H")); p.Czas(1);
        spr(p.Syg("H") == Syg.Stoj && m.Contains("Pwl"), "typ C: STOP i Zw nie przywraca sygnału po Pwl (" + m + ")");

        // pełny wyjazd
        p = new Proba(wzor, C(true));
        spr(p.Prz(F.Po).Contains("nie było sygnału") && p.Prz(F.Ko).Contains("zablokowany"), "typ C: Po bez sygnału i Ko bez Po sąsiada odrzucone");
        p.P("H", "SzE");
        p.Z.PociagPrzed(p.K("H"));
        p.Czas(30);
        spr(p.Z.Przebiegi.Count == 0 && p.C.Pwl && p.Bl.PociagNaSzlaku && !p.Z.Odcinki["SzE"].Zajety, "typ C: pociąg wyjechał, Pwl zostaje do Po");
        p.P("G", "SzE");
        spr(p.Syg("G") == Syg.Stoj && p.Dziennik("Pwl"), "typ C: drugi sygnał na szlak przy Pwl niemożliwy");
        p.Prz(F.Po);
        spr(p.C.Stan == BlokadaC.StanSzlaku.Wyprawiony && !p.C.Pwl && p.Bl.Lampa(F.Po) == Swiatlo.Czerwone && p.Syg("G") == Syg.Stoj, "typ C: Po – blok czerwony, Pwl gaśnie, następnego wyjazdu nie ma");
        spr(p.Prz(F.Poz).Contains("nie jest wolny"), "typ C: Poz przy pociągu na szlaku odrzucone");
        p.Bl.Sasiedni(F.Ko); p.Czas(0.3);
        spr(p.C.Stan == BlokadaC.StanSzlaku.Wolny && p.Syg("G") == Syg.Pociagowy, "typ C: po Ko sąsiada szlak wolny, sygnał dla następnego pociągu na G");

        // Zcz niewykorzystanego wyjazdu – Pwl zostaje
        p.Z.Wykonaj("Zcz", p.K("SzE")); p.Czas(Zaleznosci.CzasZcz + 1);
        spr(p.Z.Przebiegi.Count == 0 && p.C.Pwl && p.Prz(F.Poz).Contains("Po"), "typ C: po Zcz niewykorzystanego wyjazdu Pwl zostaje, potrzebne Po");

        // wyjazd na Sz: dPo, potem Po
        p = new Proba(wzor, C(true));
        p.Z.Wykonaj("Sz", p.K("H")); p.Czas(1); p.Z.SzWylacz(); p.Czas(0.3);
        spr(!p.C.Pwl && p.Prz(F.Po).Contains("dPo"), "typ C: Sz nie wzbudza Pwl, Po bez dPo odrzucone");
        p.Prz(F.dPo);
        spr(p.C.DPo && p.Licznik(F.dPo) == 1 && p.Prz(F.Poz).Contains("Po"), "typ C: dPo – licznik 1, Poz odrzucone");
        p.Prz(F.Po);
        spr(p.C.Stan == BlokadaC.StanSzlaku.Wyprawiony && !p.C.DPo, "typ C: dPo + Po – szlak zablokowany");

        // przyjazd: semafor wjazdowy dopiero po Po sąsiada, Ko po stwierdzonym wjeździe
        p = new Proba(wzor, C(false));
        p.P("B", "E");
        spr(p.Syg("B") == Syg.Stoj && p.Dziennik("sąsiad nie zablokował"), "typ C: wjazd przed Po sąsiada – na B Stój");
        p.Bl.Sasiedni(F.Po); p.Czas(0.3);
        spr(p.Syg("B") == Syg.Pociagowy && p.Bl.Lampa(F.Ko) == Swiatlo.Biale, "typ C: po Po sąsiada sygnał na B, blok Ko biały");
        spr(p.Prz(F.Ko).Contains("Stój") && p.C.Stan == BlokadaC.StanSzlaku.Przyjazd, "typ C: Ko przy podanym semaforze wjazdowym odrzucone");
        p.Odc("SzE", true); p.Odc("Z2", true);
        spr(p.Prz(F.Ko).Contains("nie jest stwierdzony"), "typ C: Ko przed zwolnieniem odcinka za semaforem odrzucone");
        p.Odc("SzE", false); p.Odc("1", true); p.Odc("Z2", false);
        spr(p.Bl.LampaPrzycisku(F.Ko) == Swiatlo.Biale, "typ C: wjazd stwierdzony – biała lampka przy Ko");
        p.Prz(F.Ko);
        spr(p.C.Stan == BlokadaC.StanSzlaku.Wolny && p.Bl.Lampa(F.Ko) == Swiatlo.Czerwone, "typ C: Ko – szlak wolny");

        // wjazd na Sz: dKo, potem Ko
        p.Odc("1", false);
        p.Bl.Sasiedni(F.Po);
        p.Z.Wykonaj("Sz", p.K("B")); p.Wjazd("1"); p.Z.SzWylacz(); p.Czas(0.3);
        spr(p.Prz(F.Ko).Contains("nie jest stwierdzony"), "typ C: wjazd na Sz bez dKo – Ko odrzucone");
        p.Prz(F.dKo); p.Prz(F.Ko);
        spr(p.C.Stan == BlokadaC.StanSzlaku.Wolny && p.Licznik(F.dKo) == 1, "typ C: dKo + Ko – szlak wolny, licznik dKo 1");
        p.Odc("1", false);
        p.Bl.Sasiedni(F.Po);
        p.Bl.UsterkaWjazdu = true;
        p.P("B", "E"); p.Wjazd("1");
        spr(p.Prz(F.Ko).Contains("nie jest stwierdzony"), "typ C: usterka – wjazd niestwierdzony, Ko odrzucone");

        // Po samoczynne i sąsiad samoczynny: cały cykl w obie strony
        p = new Proba(wzor, C(true, true), true);
        p.P("H", "SzE");
        p.Z.PociagPrzed(p.K("H"));
        p.Czas(30);
        spr(p.C.Stan == BlokadaC.StanSzlaku.Wyprawiony, "typ C: blok początkowy samoczynny po zwolnieniu przebiegu");
        p.Czas(p.Bl.CzasPrzejazdu + 10);
        spr(p.C.Stan == BlokadaC.StanSzlaku.Wolny && !p.Bl.PociagNaSzlaku, "typ C: sąsiad samoczynny daje Ko po przejeździe");
        spr(p.Bl.PociagOdSasiada().Contains("oddaj"), "typ C: pociąg ze szlaku bez oddanego pozwolenia odrzucony");
        p.Prz(F.Poz);
        p.P("B", "E");
        p.Bl.PociagOdSasiada();
        p.Czas(p.Bl.CzasPrzejazdu + 40);
        spr(p.Z.Odcinki["1"].Zajety && p.Z.Przebiegi.Count == 0 && p.Bl.LampaPrzycisku(F.Ko) == Swiatlo.Biale, "typ C: pociąg od sąsiada wjechał na tor 1, można dać Ko");
        p.Prz(F.Ko);
        spr(p.C.Stan == BlokadaC.StanSzlaku.Wolny, "typ C: Ko po pociągu od sąsiada");

        // przebieg złożony A – SzE: A się otwiera, H czeka na blokadę, pociąg staje przed H
        p = new Proba(wzor, C(false));
        p.P("A", "SzE");
        spr(p.Syg("A") == Syg.Pociagowy && p.Syg("H") == Syg.Stoj && !p.C.Pwl, "typ C: przebieg złożony – sygnał na A, na H Stój (blokada)");
        p.Z.PociagPrzed(p.K("A"));
        p.Czas(40);
        spr(p.Z.Odcinki["1"].Zajety && !p.Z.Odcinki["Z2"].Zajety, "typ C: przebieg złożony – pociąg stoi przed H");
        p.Bl.Sasiedni(F.Poz); p.Czas(0.1); // pociąg pod semaforem rusza od razu i w następnym kroku gasi sygnał
        spr(p.Syg("H") == Syg.Pociagowy && p.C.Pwl, "typ C: przebieg złożony – po Poz sygnał na H");
        p.Czas(30);
        spr(p.Z.Przebiegi.Count == 0 && p.Z.Odcinki.Values.All(o => !o.Zajety), "typ C: przebieg złożony zwolniony, pociąg na szlaku");
    }

    static void TypC1(JzhProjekt wzor, Action<bool, string> spr)
    {
        var p = new Proba(wzor, new() { Typ = TypBlokady.C1, Kierunek = KierBlokady.Wyjazd });
        p.P("H", "SzE");
        spr(p.Syg("H") == Syg.Pociagowy && p.Prz(F.Poz).Contains("nie obsługuje"), "C1 wyjazd: sygnał na H, Poz nie ma");
        p = new Proba(wzor, new() { Typ = TypBlokady.C1, Kierunek = KierBlokady.Przyjazd });
        p.P("H", "SzE");
        spr(p.Syg("H") == Syg.Stoj && p.Dziennik("jednokierunkowa"), "C1 przyjazd: wyjazdu nie ma");
    }

    static void Eap(JzhProjekt wzor, Action<bool, string> spr)
    {
        var p = new Proba(wzor, new() { Typ = TypBlokady.Eap });
        p.P("H", "SzE");
        spr(p.Syg("H") == Syg.Stoj && p.Bl.Lampa(F.Odjazd) == Swiatlo.Zgaszone && p.Bl.Lampa(F.Przyjazd) == Swiatlo.Zgaszone, "Eap: stan zasadniczy – strzałki ciemne, na H Stój");
        p.Prz(F.Wbl);
        spr(p.Bl.Lampa(F.Odjazd) == Swiatlo.BialeMiga && p.Syg("H") == Syg.Stoj, "Eap: Wbl – strzałka wyjazdowa miga biało");
        p.Bl.Sasiedni(F.Poz);
        spr(p.Bl.Lampa(F.Odjazd) == Swiatlo.Biale, "Eap: Poz sąsiada – strzałka biała");
        p.Czas(0.3);
        spr(p.Syg("H") == Syg.Pociagowy && p.Bl.Lampa(F.Odjazd) == Swiatlo.Biale && p.Bl.Lampa(F.Pwl) == Swiatlo.Czerwone, "Eap: sygnał na H – strzałka biała, Pwl czerwona");
        p.Z.PociagPrzed(p.K("H")); p.Czas(30);
        spr(p.Bl.Lampa(F.Odjazd) == Swiatlo.Czerwone && p.Bl.Lampa(F.Pwl) == Swiatlo.Zgaszone, "Eap: po wyjeździe strzałka czerwona (blok początkowy samoczynny)");
        p.Bl.Sasiedni(F.Ko);
        spr(p.Bl.Lampa(F.Odjazd) == Swiatlo.BialeMiga, "Eap: Ko sąsiada – strzałka miga biało");
        p.Czas(BlokadaStan.CzasZwolnienia + 0.5);
        spr(p.E.Faza == BlokadaEap.FazaEap.Neutralna && p.Bl.Lampa(F.Odjazd) == Swiatlo.Zgaszone, "Eap: stan zasadniczy po zwolnieniu");

        // odwołania
        p.Prz(F.Wbl); p.Prz(F.oWbl);
        spr(p.E.Faza == BlokadaEap.FazaEap.Neutralna, "Eap: odwołanie żądania przed Poz");
        p.Prz(F.Wbl); p.Bl.Sasiedni(F.Poz);
        p.Bl.Sasiedni(F.oWbl);
        spr(p.E.Faza == BlokadaEap.FazaEap.Kierunek, "Eap: zwrot kierunku zaczyna stacja, która go żądała");
        p.Prz(F.oWbl);
        spr(p.E.Faza == BlokadaEap.FazaEap.Kierunek && !p.Bl.WyjazdMozliwy(out _), "Eap: zwrot kierunku po pierwszym wyciągnięciu – wyjazdu już nie ma");
        p.Bl.Sasiedni(F.oWbl);
        spr(p.E.Faza == BlokadaEap.FazaEap.Neutralna, "Eap: zwrot kierunku po wyciągnięciu Wbl na obu stacjach");

        // dPo
        p.Prz(F.Wbl); p.Bl.Sasiedni(F.Poz); p.Prz(F.dPo);
        spr(p.E.Faza == BlokadaEap.FazaEap.Zablokowana && p.Licznik(F.dPo) == 1, "Eap: wyjazd na Sz – dPo blokuje szlak, licznik 1");

        // przyjazd
        p = new Proba(wzor, new() { Typ = TypBlokady.Eap });
        spr(p.Prz(F.Poz).Contains("nie ma żądania"), "Eap: Poz bez żądania odrzucone");
        p.Bl.Sasiedni(F.Wbl);
        spr(p.Bl.Lampa(F.Przyjazd) == Swiatlo.BialeMiga && p.Bl.LampaPrzycisku(F.Poz) == Swiatlo.BialeMiga, "Eap: żądanie sąsiada – strzałka do nas miga biało");
        p.Prz(F.Poz);
        spr(p.Bl.Lampa(F.Przyjazd) == Swiatlo.Biale, "Eap: nasze Poz – strzałka do nas biała");
        p.Bl.PociagOdSasiada();
        spr(p.Bl.Lampa(F.Przyjazd) == Swiatlo.CzerwoneMiga, "Eap: sygnał u sąsiada – strzałka miga czerwono");
        p.Czas(BlokadaStan.CzasSasiada + 1);
        spr(p.Bl.Lampa(F.Przyjazd) == Swiatlo.Czerwone && p.Prz(F.Ko).Contains("nie jest stwierdzony"), "Eap: pociąg wyprawiony – strzałka czerwona, Ko przed wjazdem odrzucone");
        p.P("B", "E"); p.Czas(p.Bl.CzasPrzejazdu + 30);
        spr(p.Z.Odcinki["1"].Zajety && p.Bl.LampaPrzycisku(F.Ko) == Swiatlo.Biale, "Eap: pociąg wjechał – lampka przy Ko");
        p.Prz(F.Ko); p.Czas(BlokadaStan.CzasZwolnienia + 0.5);
        spr(p.E.Faza == BlokadaEap.FazaEap.Neutralna, "Eap: Ko – stan zasadniczy");
    }

    static void Sbl(JzhProjekt wzor, Action<bool, string> spr)
    {
        var eac = new Func<BlokadaSzlaku>(() => new() { Typ = TypBlokady.Eac });
        var p = new Proba(wzor, eac());
        spr(!new Uklad(p.Z.P).Sprawdz().Any(t => t.StartsWith("błąd")), "Eac: kontrola stacji z odstępami bez błędów (dwa odstępy w jednej kostce)");
        spr(p.S.Neutralna && p.Bl.Lampa(F.Odjazd) == Swiatlo.Zgaszone, "Eac: na początku bez kierunku");
        p.Z.Odcinki["o3"].Zajety = true;
        spr(p.Prz(F.Wbl).Contains("nie jest wolny") && p.Bl.Lampa(F.kTor) == Swiatlo.Czerwone, "Eac: Wbl przy zajętym odstępie odrzucone, kTor czerwona");
        p.Z.Odcinki["o3"].Zajety = false;
        spr(p.Prz(F.Pzk).Contains("nie ma żądania"), "Eac: Pzk bez żądania odrzucone");

        // sposób obsługi B: przycisk szlaku + rozkaz
        p.Z.Wykonaj(F.Wbl, p.K("SzE"));
        spr(p.Bl.Lampa(F.Odjazd) == Swiatlo.BialeMiga, "Eac: szlak + Wbl – strzałka miga");
        p.Z.Wykonaj(F.oWbl, p.K("SzE"));
        spr(p.S.Zadanie == KierBlokady.Brak, "Eac: oWbl przed Pzk – żądanie odwołane");
        spr(p.Z.Wykonaj(F.Wbl, p.K("H")).Contains("przycisk szlaku") && p.Z.Wykonaj(F.Wbl, p.K("SzW")).Contains("nie ma blokady"), "Eac: rozkaz Wbl bez szlaku albo na szlak bez blokady odrzucony");
        p.Prz(F.Wbl); p.Bl.Sasiedni(F.Pzk);
        spr(p.S.Kier == KierBlokady.Wyjazd && p.Bl.Lampa(F.Odjazd) == Swiatlo.Biale, "Eac: Pzk sąsiada – kierunek WYJAZD");

        // dwa pociągi po sobie, drugi po zwolnieniu pierwszego odstępu
        p.P("H", "SzE");
        spr(p.Syg("H") == Syg.Pociagowy && string.Join(",", p.Z.Przebiegi[0].Odcinki.Select(o => o.Nazwa)) == "Z2,o1", "Eac: przebieg wyjazdowy zajmuje tylko pierwszy odstęp");
        spr(p.Bl.Sasiedni(F.Zwbl).Contains("nastawiony przebieg"), "Eac: Zwbl przy utwierdzonym wyjeździe odrzucone");
        p.Z.PociagPrzed(p.K("H"));
        for (int i = 0; i < 300 && !p.Z.Odcinki["o2"].Zajety; i++) p.Czas(0.1);
        spr(p.Z.Odcinki["o2"].Zajety && p.Bl.PociagNaSzlaku, "Eac: pociąg na drugim odstępie");
        p.Czas(BlokadaStan.CzasOgona + 0.5);
        // koniec pierwszego przebiegu zwalnia się po 20 s (BN-79/3506-33 p. 3.1.5 f)
        spr(p.Z.Wykonaj("P", p.K("G"), p.K("SzE")).Contains("sprzeczny"), "Eac: drugi przebieg przed zwolnieniem końca pierwszego odrzucony");
        p.Czas(Zaleznosci.CzasZwolnieniaKonca);
        p.Z.Odcinki["o3"].Zajety = true;
        p.P("G", "SzE");
        p.Z.Odcinki["o3"].Zajety = false;
        spr(p.Syg("G") == Syg.Pociagowy, "Eac: sygnał dla drugiego pociągu, gdy pierwszy jest jeszcze na szlaku");
        p.Z.PociagPrzed(p.K("G")); p.Czas(60);
        spr(p.S.Wolny && !p.Bl.PociagNaSzlaku && p.Z.Przebiegi.Count == 0, "Eac: oba pociągi zjechały, szlak wolny");
        p.P("H", "SzE");
        spr(p.Z.Wykonaj("S", p.K("H")).Contains("włączona"), "Eac: samoczynność S na szlak dozwolona");
        p.Z.PociagPrzed(p.K("H")); p.Czas(30);
        spr(p.Syg("H") == Syg.Pociagowy, "Eac: S – sygnał ponownie po zwolnieniu pierwszego odstępu");
        p.Z.Wykonaj("Zw", p.K("H")); p.Z.Wykonaj("Zcz", p.K("SzE")); p.Czas(Zaleznosci.CzasZcz + 1);

        // zwolnienie kierunku daje stacja przyjmująca
        spr(p.Prz(F.Zwbl).Contains("przyjmująca"), "Eac: Zwbl na stacji wyprawiającej odrzucone");
        p.Bl.Sasiedni(F.Zwbl); p.Czas(BlokadaSbl.CzasZwbl + 0.5);
        spr(p.S.Neutralna, "Eac: Zwbl sąsiada – bez kierunku");
        p.Bl.Sasiedni(F.Wbl); p.Prz(F.Pzk);
        spr(p.S.Kier == KierBlokady.Przyjazd && p.Bl.Lampa(F.Przyjazd) == Swiatlo.Biale, "Eac: żądanie sąsiada i nasze Pzk – kierunek PRZYJAZD");
        p.P("B", "E");
        p.Bl.PociagOdSasiada(); p.Czas(0.3);
        spr(p.Z.Odcinki["o3"].Zajety && p.Prz(F.Zwbl).Contains("nie jest wolny"), "Eac: pociąg od sąsiada na ostatnim odstępie, Zwbl odrzucone");
        p.Czas(60);
        spr(p.Z.Odcinki["1"].Zajety && p.S.Wolny, "Eac: pociąg przejechał odstępy i wjechał na tor 1");
        p.Prz(F.Zwbl); p.Czas(BlokadaSbl.CzasZwbl + 0.5);
        spr(p.S.Neutralna && p.Licznik(F.Zwbl) == 1, "Eac: nasze Zwbl – bez kierunku, licznik 1");

        // awaryjna zmiana przy fałszywej zajętości
        p = new Proba(wzor, eac());
        p.Prz(F.Wbl); p.Bl.Sasiedni(F.Pzk);
        p.Z.Odcinki["o2"].Zajety = true;
        spr(p.Bl.Sasiedni(F.Zwbl).Contains("nie jest wolny"), "Eac: Zwbl przy fałszywej zajętości odrzucone");
        p.Prz(F.Aw);
        spr(p.Bl.Lampa(F.Odjazd) == Swiatlo.CzerwoneMiga && p.Licznik(F.Aw) == 1, "Eac: Aw – strzałki migają czerwono, licznik 1");
        p.Czas(BlokadaSbl.CzasAw + 0.5);
        spr(p.S.Kier == KierBlokady.Przyjazd && p.Bl.PociagOdSasiada().Contains("zamknięty u sąsiada"), "Eac: po Aw kierunek PRZYJAZD, u sąsiada tor zamknięty");
        p.Bl.Sasiedni(F.Aw); p.Czas(BlokadaSbl.CzasAw + 0.5);
        spr(p.S.Kier == KierBlokady.Wyjazd && p.S.Zamkniety && p.Bl.Lampa(F.Odjazd) == Swiatlo.Czerwone, "Eac: Aw sąsiada – kierunek WYJAZD, u nas tor zamknięty (czerwona strzałka)");
        p.P("H", "SzE");
        spr(p.Syg("H") == Syg.Stoj && p.Dziennik("zamknięty"), "Eac: tor zamknięty – sygnału na H nie ma");
        p.Prz(F.Wbl); p.Czas(0.3);
        spr(p.Syg("H") == Syg.Pociagowy, "Eac: Wbl odwołuje zamknięcie – sygnał na H");
        spr(p.Prz(F.Stop).Contains("niemożliwe"), "Eac: zamknięcie toru przy podanym sygnale odrzucone");

        // jednokierunkowa
        p = new Proba(wzor, new() { Typ = TypBlokady.Sbl1, Kierunek = KierBlokady.Wyjazd });
        p.P("H", "SzE");
        spr(p.Syg("H") == Syg.Pociagowy && p.Prz(F.Wbl).Contains("jednokierunkowa"), "SBL jednokierunkowa: wyjazd bez obsługi kierunku");
    }

    /// <summary>Szlak z blokadą w grze: polecenia do gry, lampki z flag gry, własna logika stoi.</summary>
    static void Gra(JzhProjekt wzor, Action<bool, string> spr)
    {
        var st = Stacja(wzor, new() { Typ = TypBlokady.C });
        st.Kostki.First(k => k.Typ == TypKostki.Szlak && k.Nazwa == "SzE").ObiektGry = "g_Bkps";
        using var odbior = new System.Net.Sockets.UdpClient(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 0));
        var z = new Zaleznosci(st);
        using var most = new MostGry(((System.Net.IPEndPoint)odbior.Client.LocalEndPoint).Port);
        most.Start(0);
        var b = z.Blokada("SzE");
        using (var gra = new PolaczenieGry(z, most))
        {
            void Lb(int lb) => most.Przyjmij(System.Text.Encoding.UTF8.GetBytes($"{{\"v\":1,\"typ\":\"stan\",\"stacja\":\"Test\",\"obiekty\":[{{\"n\":\"g_Bbl\",\"lb\":{lb}}}]}}"));
            spr(b.ZGry && b.Lampa(F.Poz) == Swiatlo.Zgaszone, "gra: blokadę szlaku z obiektem gry prowadzi gra, bez danych lampki ciemne");
            Lb(8 | 16);
            spr(b.Lampa(F.Poz) == Swiatlo.Biale && b.Lampa(F.Pwl) == Swiatlo.Czerwone, "gra: kierunek WYJAZD z sygnałem – Poz biała, Pwl czerwona");
            Lb(4 | 32 | 256);
            spr(b.Lampa(F.Ko) == Swiatlo.Biale && b.LampaPrzycisku(F.Ko) == Swiatlo.Biale && b.Lampa(F.Poz) == Swiatlo.Czerwone, "gra: przyjazd stwierdzony – Ko biała, lampka przy Ko");
            z.PolecenieBlokady("SzE", F.Ko);
            z.PolecenieBlokady("SzE", F.dPo);
            System.Threading.Thread.Sleep(250);
            var pol = new List<string>();
            var od = new System.Net.IPEndPoint(System.Net.IPAddress.Any, 0);
            while (odbior.Available > 0)
            {
                using var d = System.Text.Json.JsonDocument.Parse(odbior.Receive(ref od));
                string T(string n) => d.RootElement.TryGetProperty(n, out var v) ? v.ToString() : "";
                pol.Add($"{T("order")} {T("nazwa")} {T("potem")}".Trim());
            }
            spr(pol.Contains("EndindgBlock g_Bbl") && pol.Contains("ManualStartingBlockInit g_Bbl ManualStartingBlockConfirm"), "gra: Ko i dPo wysłane do gry (" + string.Join("; ", pol) + ")");
            spr(((BlokadaC)b).Stan == BlokadaC.StanSzlaku.Wolny && b.WyjazdMozliwy(out _), "gra: własna logika blokady stoi, sygnału nie wstrzymuje");
        }
        spr(!b.ZGry, "gra: po rozłączeniu blokadę prowadzi znowu pulpit");
    }

    static void Kontrola(JzhProjekt wzor, Action<bool, string> spr)
    {
        var p = Stacja(wzor, new() { Typ = TypBlokady.C });
        List<string> Spr() => new Uklad(p).Sprawdz();
        spr(!Spr().Any(t => t.StartsWith("błąd")) && Spr().Any(t => t.Contains("brak przycisków: Po, Ko, Poz, dPo, dKo")), "kontrola: typ C bez kostek – uwaga o braku przycisków");
        var prz = new Kostka { X = 20, Y = 9, Typ = TypKostki.PrzyciskBlokady, Rozkaz = F.Wbl, Szlak = "SzE" };
        p.Kostki.Add(prz);
        spr(Spr().Any(t => t.StartsWith("błąd") && t.Contains("nie pasuje")), "kontrola: Wbl przy typie C – błąd");
        prz.Rozkaz = F.dPo;
        spr(!Spr().Any(t => t.StartsWith("błąd")) && Spr().Any(t => t.Contains("dPo bez licznika")), "kontrola: dPo bez licznika – uwaga");
        prz.Szlak = "SzW";
        spr(Spr().Any(t => t.StartsWith("błąd") && t.Contains("nie ma blokady")), "kontrola: przycisk szlaku bez blokady – błąd");
        p.Blokady[0].Szlak = "brak"; p.Blokady[0].SemaforWjazdowy = "brak";
        spr(Spr().Any(t => t.StartsWith("błąd") && t.Contains("nie ma szlaku")), "kontrola: blokada nieistniejącego szlaku – błąd");
        p = Stacja(wzor, new() { Typ = TypBlokady.Eac });
        p.Blokady[0].Odstepy = new() { "o1", "oX" };
        spr(Spr().Any(t => t.Contains("nie ma odstępu „oX”")) && Spr().Any(t => t.Contains("dwa odcinki na jednym torze")), "kontrola: zły odstęp i dwa odcinki na jednym torze poza blokadą – błędy");
        var js = p.DoJson();
        spr(JzhProjekt.ZJson(js).DoJson() == js && !wzor.DoJson().Contains("Blokady"), "zapis i odczyt blokad bez zmian, stacja bez blokad – plik jak dotąd");
    }
}
