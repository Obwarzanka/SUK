// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace Lcs.Jzh;

/// <summary>Licznik osi odcinka (liczniki osi mają odstępy blokady samoczynnej).</summary>
public enum StanLicznika
{
    Sprawny,
    /// <summary>Liczba osi się nie zgadza – odcinek wskazuje zajętość bez taboru; potrzebne zerowanie (Zer).</summary>
    Blad,
    /// <summary>Wyzerowany – odcinek nadal wskazuje zajętość, zwolni się po najbliższym przejeździe (Poradnik TOM I, s. 217).</summary>
    Oczekuje,
}

public sealed partial class Zaleznosci
{
    /// <summary>Prąd nastawczy jednego napędu: rozruch i praca, w amperach (domysł – wartości nie ma w źródłach).</summary>
    public const double PradRozruchu = 6, PradPracy = 2.5, CzasRozruchu = 0.4;
    /// <summary>Koniec skali amperomierza, A.</summary>
    public const double SkalaAmperomierza = 10;

    /// <summary>Wskazanie amperomierza prądu nastawczego, A – suma prądów przekładanych zwrotnic, z bezwładnością wskazówki (Ie-10: wychylenie przy pracy napędu).</summary>
    public double Amperomierz { get; private set; }

    /// <summary>
    /// Największy prąd nastawczy całej stacji, A: zwrotnica rusza tylko wtedy, gdy suma prądów z jej rozruchem go nie przekroczy.
    /// Przy 10 A pracują najwyżej dwa napędy, a rozruchy się nie nakładają (decyzja właściciela 2026-12-13: „2 na raz”).
    /// </summary>
    public const double GranicaPradu = 10;

    /// <summary>Napęd pracuje. Gra podaje położenie przed końcem przekładania – wtedy liczy się jeszcze czas przekładania.</summary>
    bool NapedPracuje(ZwrotnicaStan z) => z.Cel != null || Teraz < z.RuszylaO + CzasPrzekladania - 1e-6 && PolozenieZGry?.Invoke(z) == true;

    double Prad(ZwrotnicaStan z) => !NapedPracuje(z) ? 0 : Teraz - z.RuszylaO < CzasRozruchu - 1e-6 ? PradRozruchu : PradPracy;

    /// <summary>Zasilanie wystarczy na rozruch tej zwrotnicy. Zwrotnicy już przekładanej (zawrócenie) się nie zatrzymuje.</summary>
    bool PradPozwala(ZwrotnicaStan z) => z.Cel != null || Zwrotnice.Values.Where(x => x != z).Sum(Prad) + PradRozruchu <= GranicaPradu + 1e-6;

    void LiczPrad(double dt)
    {
        double prad = Math.Min(SkalaAmperomierza, Zwrotnice.Values.Sum(Prad));
        Amperomierz += (prad - Amperomierz) * Math.Min(1, dt / 0.15);
        if (prad == 0 && Amperomierz < 0.02) Amperomierz = 0;
    }

    /// <summary>Instruktor: błąd zliczenia osi – odcinek zostaje zajęty do wyzerowania i przejazdu.</summary>
    public void UstawBladLicznika(OdcinekStan o)
    {
        if (o == null || o.Licznik == StanLicznika.Blad) return;
        o.Licznik = StanLicznika.Blad;
        Msg($"Odcinek {o.Nazwa}: błąd licznika osi – zajętość do wyzerowania (Zer).", true);
    }

    /// <summary>Instruktor: tabor przejechał odcinek oczekujący na pierwszy przejazd.</summary>
    public void PierwszyPrzejazd(OdcinekStan o)
    {
        if (o?.Licznik != StanLicznika.Oczekuje) return;
        o.Zajety = true;
        o.Zajety = false;
        Msg($"Instruktor: pierwszy przejazd po zerowaniu przez odcinek {o.Nazwa} – odcinek wolny.");
    }
}
