// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace Lcs.Jzh;

using F = FunkcjeBlokady;

/// <summary>Test amperomierza, zerowania liczników osi (Zer) i liczników Sz semaforów na stacji testowej.</summary>
public static class TestLicznikow
{
    public static int Uruchom(JzhProjekt wzor, List<string> wynik)
    {
        int bledy = 0;
        void Spr(bool w, string opis) { wynik.Add((w ? "OK    " : "BŁĄD  ") + opis); if (!w) bledy++; }

        // amperomierz
        var z = new Zaleznosci(JzhProjekt.ZJson(wzor.DoJson()));
        void Czas(double s) { for (double t = 0; t < s - 0.01; t += 0.05) z.Tick(0.05); }
        Czas(1);
        Spr(z.Amperomierz == 0, "amperomierz: bez pracy napędów 0 A");
        z.Wykonaj("-", z.Obiekt("1"));
        Czas(0.35);
        double rozruch = z.Amperomierz;
        Czas(1.6);
        double praca = z.Amperomierz;
        Spr(rozruch > 4 && Math.Abs(praca - Zaleznosci.PradPracy) < 0.1, $"amperomierz: rozruch {rozruch:0.0} A, praca {praca:0.0} A");
        z.Wykonaj("-", z.Obiekt("2"));
        Czas(1.5);
        Spr(z.Amperomierz > praca * 1.8, $"amperomierz: dwa napędy naraz – prąd się sumuje ({z.Amperomierz:0.0} A)");
        Czas(6);
        Spr(z.Amperomierz == 0 && z.Zwrotnice.Values.All(x => x.Cel == null), "amperomierz: po przełożeniu wraca na 0");

        // liczniki Sz
        var sem = wzor.Kostki.Where(k => k.JestSemaforem).ToList();
        Spr(sem.All(s => wzor.Kostki.Any(k => k.Typ == TypKostki.Licznik && k.Rozkaz == Rozkazy.Sz && k.Nazwa == s.Nazwa)), $"stacja testowa: licznik Sz dla każdego z {sem.Count} semaforów");
        var bez = JzhProjekt.ZJson(wzor.DoJson());
        bez.Kostki.RemoveAll(k => k.Typ == TypKostki.Licznik && k.Rozkaz == Rozkazy.Sz && k.Nazwa == sem[0].Nazwa);
        Spr(new Uklad(bez).Sprawdz().Any(t => t.StartsWith("uwaga") && t.Contains("bez licznika Sz: " + sem[0].Nazwa)), "kontrola: semafor bez licznika Sz – uwaga");

        // zerowanie liczników osi
        var p = TestBlokad.Stacja(wzor, new() { Typ = TypBlokady.Eac });
        z = new Zaleznosci(p);
        var b = (BlokadaSbl)z.Blokada("SzE");
        b.SasiadSamoczynny = false;
        int Licz() => z.Liczniki.GetValueOrDefault(Rozkazy.KluczLicznika(F.Zer, "SzE"));
        var o = z.Odcinki["o2"];
        b.Sasiedni(F.Wbl); b.Polecenie(F.Pzk);
        Spr(b.Polecenie(F.Zer).Contains("nic do wyzerowania") && Licz() == 0, "Zer przy sprawnych licznikach – bez skutku, licznik 0");
        z.UstawBladLicznika(o); Czas(0.2);
        Spr(o.Zajety && !o.Tabor && !b.Wolny && b.LampaPrzycisku(F.Zer) == Swiatlo.BialeMiga, "błąd licznika osi: odstęp zajęty, lampka przy Zer miga");
        z.Odcinki["o3"].Zajety = true; z.UstawBladLicznika(z.Odcinki["o3"]);
        z.Wykonaj(F.Zer, z.Obiekt("SzE"));
        Spr(Licz() == 1 && o.Licznik == StanLicznika.Oczekuje && o.Zajety && z.Odcinki["o3"].Licznik == StanLicznika.Blad, "szlak + Zer: odstęp czeka na przejazd i nadal zajęty, odstępu z taborem nie zeruje, licznik 1");
        z.Odcinki["o3"].Zajety = false;
        b.Polecenie(F.Zer);
        Spr(Licz() == 2 && b.LampaPrzycisku(F.Zer) == Swiatlo.Biale, "drugie Zer: wszystkie wyzerowane, lampka świeci stale, licznik 2");
        var m = b.PociagOdSasiada();
        Czas(60);
        Spr(!o.Zajety && !z.Odcinki["o3"].Zajety && z.Odcinki["o1"].Tabor && b.LampaPrzycisku(F.Zer) == Swiatlo.Zgaszone, "pierwszy przejazd ze szlaku zwalnia odstępy, pociąg stoi przed semaforem wjazdowym (" + m + ")");
        z.UstawBladLicznika(o); b.Polecenie(F.Zer);
        bool czeka = o.Zajety;
        z.PierwszyPrzejazd(o);
        Spr(czeka && !o.Zajety, "instruktor: pierwszy przejazd – odstęp wolny");
        return bledy;
    }
}
