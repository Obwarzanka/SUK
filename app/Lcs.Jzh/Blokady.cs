// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

namespace Lcs.Jzh;

using F = FunkcjeBlokady;

/// <summary>Światło lampki, szczeliny albo strzałki blokady.</summary>
public enum Swiatlo { Zgaszone, Biale, Czerwone, BialeMiga, CzerwoneMiga }

/// <summary>
/// Blokada liniowa jednego szlaku: stan, przyciski tej stacji, sąsiad (samoczynny albo prowadzony przez instruktora) i pociągi
/// na szlaku. Reguły i źródła: PLAN_BLOKADY_JZH.md § 1.3 i 3.2. Gdy szlak ma blokadę w grze, stan i polecenia prowadzi gra
/// (<see cref="GraLb"/>, <see cref="GraPolecenie"/>), a własna logika stoi.
/// </summary>
public abstract class BlokadaStan
{
    public const double CzasSasiada = 4, CzasOdstepu = 8, CzasOgona = 2, CzasZwolnienia = 3;

    public readonly BlokadaSzlaku B;
    protected readonly Zaleznosci Z;
    public readonly Kostka Szlak;
    public readonly SygnalizatorStan Wjazdowy;
    public readonly OdcinekStan ZaWjazdem;
    /// <summary>Odstępy SBL od stacji w stronę sąsiada.</summary>
    public readonly List<OdcinekStan> Odstepy = new();

    /// <summary>Sąsiad odpowiada sam; bez tego jego czynności wykonuje instruktor.</summary>
    public bool SasiadSamoczynny = true;
    /// <summary>Usterka: wjazd pociągu nie zostaje stwierdzony (lampka przy Ko się nie zapali).</summary>
    public bool UsterkaWjazdu;
    /// <summary>Czas jazdy przez szlak przy blokadzie półsamoczynnej.</summary>
    public double CzasPrzejazdu = 40;

    /// <summary>Stan blokady w grze (flagi „lb”, null – gra nie podaje).</summary>
    public Func<int?> GraLb;
    /// <summary>Polecenie blokady do gry. Ustawione – blokadę prowadzi gra.</summary>
    public Func<string, string> GraPolecenie;
    public bool ZGry => GraPolecenie != null;

    protected BlokadaStan(Zaleznosci z, BlokadaSzlaku b, Kostka szlak)
    {
        Z = z; B = b; Szlak = szlak;
        Wjazdowy = z.Sygnalizatory.Values.FirstOrDefault(s => s.K.JestSemaforem && string.Equals(s.Nazwa, b.SemaforWjazdowy, StringComparison.OrdinalIgnoreCase));
        OdcinekStan O(string n) => n != null && z.Odcinki.TryGetValue(n, out var o) ? o : null;
        ZaWjazdem = O(b.OdcinekZaWjazdem) ?? (Wjazdowy != null && z.U.Sasiad(Wjazdowy.K, Wjazdowy.K.Kierunek) is { } n ? z.Odc(n.K, n.Wej) : null);
        foreach (var nazwa in b.Odstepy ?? new()) if (O(nazwa) is { } o) Odstepy.Add(o);
    }

    /// <summary>Stan blokady dla szlaku; null – szlak bez blokady.</summary>
    public static BlokadaStan Utworz(Zaleznosci z, BlokadaSzlaku b, Kostka szlak) => b.Typ switch
    {
        TypBlokady.C or TypBlokady.C1 => new BlokadaC(z, b, szlak),
        TypBlokady.Eap => new BlokadaEap(z, b, szlak),
        TypBlokady.Eac or TypBlokady.Sbl1 => new BlokadaSbl(z, b, szlak),
        _ => null,
    };

    protected string Nazwa => Szlak.Nazwa;
    protected string Sasiad => string.IsNullOrWhiteSpace(B.Sasiad) ? "sąsiad" : B.Sasiad;
    protected string Msg(string t, bool alarm = false) { t = $"Szlak {Nazwa}: {t}"; Z.Komunikuj(t, alarm); return t; }
    protected void Dzwon() => Z.Zadzwon();

    // ───────── polecenia ─────────

    /// <summary>Przycisk blokady na tym pulpicie.</summary>
    public string Polecenie(string f)
    {
        if (!F.DlaTypu(B.Typ).Contains(f)) return Msg($"{Rozkazy.Napis(f)} – tej blokady ({F.Opis(B.Typ)}) nie obsługuje się tym przyciskiem.");
        return GraPolecenie != null ? GraPolecenie(f) : Wykonaj(f);
    }

    /// <summary>Czynność sąsiada (te same przyciski po drugiej stronie szlaku).</summary>
    public string Sasiedni(string f) => ZGry ? Msg("blokadę prowadzi gra – czynności sąsiada wykonuje gra.") : WykonajSasiad(f);

    protected abstract string Wykonaj(string f);
    protected abstract string WykonajSasiad(string f);
    /// <summary>Czynności, które można wykonać za sąsiada.</summary>
    public abstract string[] PoleceniaSasiada { get; }

    protected void Policz(string f)
    {
        var k = Rozkazy.KluczLicznika(f, Nazwa);
        Z.Liczniki[k] = Z.Liczniki.GetValueOrDefault(k) + 1;
    }

    // ───────── sygnały ─────────

    /// <summary>Semafor, który wypuszcza na szlak: ostatni w przebiegu pociągowym kończącym się na szlaku; null – przebieg nie na szlak.</summary>
    public static SygnalizatorStan Wypuszczajacy(PrzebiegStan r) =>
        r.Manewrowy || r.Koniec.Typ != TypKostki.Szlak ? null : r.Sygnaly.LastOrDefault(s => s.S.K.JestSemaforem).S;

    protected PrzebiegStan PrzebiegWyjazdowy => Z.Przebiegi.FirstOrDefault(r => !r.Manewrowy && r.Koniec == Szlak);
    /// <summary>Na semaforze wyjazdowym na ten szlak jest sygnał zezwalający albo zastępczy.</summary>
    protected bool SygnalWyjazdowy => PrzebiegWyjazdowy is { } r && Wypuszczajacy(r) is { } s && s.Sygnal != Syg.Stoj;

    public bool WyjazdMozliwy(out string pow)
    {
        pow = null;
        return ZGry || Wyjazd(out pow);
    }

    public bool WjazdMozliwy(out string pow)
    {
        pow = null;
        return ZGry || Wjazd(out pow);
    }

    protected abstract bool Wyjazd(out string pow);
    protected virtual bool Wjazd(out string pow) { pow = null; return true; }

    bool bylSygnal;
    /// <summary>Podano sygnał zezwalający na ten szlak.</summary>
    public void SygnalPodany()
    {
        if (ZGry) return;
        bylSygnal = true;
        PodanoSygnal();
    }
    protected virtual void PodanoSygnal() { }
    protected virtual void ZgaszonoSygnal() { }
    /// <summary>Samoczynność przejazdu (S) na ten szlak – tylko przy blokadzie samoczynnej.</summary>
    public virtual bool SamoczynnoscMozliwa => false;

    // ───────── lampki ─────────

    /// <summary>Lampka, szczelina albo strzałka blokady.</summary>
    public Swiatlo Lampa(string f) => ZGry ? LampaGry(f, GraLb?.Invoke()) : Swiec(f);
    protected abstract Swiatlo Swiec(string f);
    /// <summary>Lampka przy przycisku.</summary>
    public Swiatlo LampaPrzycisku(string f) => ZGry ? LampaPrzyciskuGry(f, GraLb?.Invoke()) : SwiecPrzy(f);
    protected abstract Swiatlo SwiecPrzy(string f);
    /// <summary>Stan blokady w jednym wierszu (pasek pulpitu, menu instruktora).</summary>
    public abstract string Opis { get; }

    protected static Swiatlo Jesli(bool w, Swiatlo s) => w ? s : Swiatlo.Zgaszone;

    // flagi gry; Pwl (16), dKo (64) i wjazd stwierdzony (256) – hipotezy przejęte z LCS, niesprawdzone w grze
    const int LbZadP = 1, LbZadW = 2, LbPrzyj = 4, LbWyj = 8, LbSygnal = 16, LbPociag = 32, LbReczny = 64, LbStwierdzony = 256, LbZwaln = 2048,
        LbWiecej = 1048576, LbNadjezdza = 2097152;

    Swiatlo LampaGry(string f, int? stan)
    {
        if (stan is not { } lb) return Swiatlo.Zgaszone;
        bool J(int b) => (lb & b) != 0;
        bool pociag = J(LbPociag);
        Swiatlo Strzalka(int zad, int kier) => J(zad) || J(kier) && J(LbZwaln) ? Swiatlo.BialeMiga : !J(kier) ? Swiatlo.Zgaszone
            : pociag && B.Typ == TypBlokady.Eap ? Swiatlo.Czerwone : Swiatlo.Biale;
        return f switch
        {
            F.Po => J(LbWyj) && pociag ? Swiatlo.Czerwone : Swiatlo.Biale,
            F.Poz => J(LbWyj) ? Swiatlo.Biale : Swiatlo.Czerwone,
            F.Ko => J(LbPrzyj) && pociag ? Swiatlo.Biale : Swiatlo.Czerwone,
            F.Pwl => Jesli(J(LbSygnal), Swiatlo.Czerwone),
            F.Wjazd => Jesli(J(LbStwierdzony), Swiatlo.Biale),
            F.kTor => Jesli(J(LbPociag | LbWiecej | LbNadjezdza), Swiatlo.Czerwone),
            F.Odjazd => Strzalka(LbZadW, LbWyj),
            F.Przyjazd => Strzalka(LbZadP, LbPrzyj),
            _ => Swiatlo.Zgaszone,
        };
    }

    Swiatlo LampaPrzyciskuGry(string f, int? stan)
    {
        if (stan is not { } lb) return Swiatlo.Zgaszone;
        return f switch
        {
            F.Ko => LampaGry(F.Wjazd, lb),
            F.dKo => Jesli((lb & LbReczny) != 0, Swiatlo.Biale),
            F.Po => LampaGry(F.Po, lb),
            F.Poz when B.Typ == TypBlokady.C => LampaGry(F.Poz, lb),
            F.Poz or F.Pzk => Jesli((lb & LbZadP) != 0, Swiatlo.BialeMiga),
            F.Wbl => Jesli((lb & LbZadW) != 0, Swiatlo.BialeMiga),
            F.Zwbl => Jesli((lb & LbZwaln) != 0, Swiatlo.BialeMiga),
            _ => Swiatlo.Zgaszone,
        };
    }

    // ───────── stwierdzenie wjazdu (blokady półsamoczynne) ─────────

    int fazaWjazdu;
    protected bool WjazdStwierdzony => fazaWjazdu == 3;
    protected void ZerujWjazd() => fazaWjazdu = 0;

    /// <summary>Sygnał na semaforze wjazdowym, zajęcie i zwolnienie odcinka za nim, sygnał Stój.</summary>
    protected void SledzWjazd()
    {
        if (Wjazdowy == null || ZaWjazdem == null || UsterkaWjazdu) return;
        if (fazaWjazdu == 0 && Wjazdowy.Sygnal == Syg.Pociagowy) fazaWjazdu = 1;
        else if (fazaWjazdu == 1 && ZaWjazdem.Zajety) fazaWjazdu = 2;
        else if (fazaWjazdu == 1 && Wjazdowy.Sygnal == Syg.Stoj) fazaWjazdu = 0;
        else if (fazaWjazdu == 2 && !ZaWjazdem.Zajety && Wjazdowy.Sygnal == Syg.Stoj)
        {
            fazaWjazdu = 3;
            Msg("wjazd pociągu stwierdzony – można nacisnąć Ko.");
        }
    }

    /// <summary>Dlaczego nie można nacisnąć Ko (bez stanu samych bloków); null – można.</summary>
    protected string PrzeszkodaKo(bool dKo) =>
        Wjazdowy?.Sygnal is Syg.Pociagowy or Syg.Zastepczy ? $"najpierw sygnał Stój na semaforze {Wjazdowy.Nazwa}"
        : !WjazdStwierdzony && !dKo ? "wjazd pociągu nie jest stwierdzony"
        : ZaWjazdem?.Zajety == true ? $"odcinek {ZaWjazdem.Nazwa} za semaforem wjazdowym zajęty" : null;

    // ───────── czas, sąsiad, pociągi ─────────

    readonly List<(double T, Action A)> plan = new();
    /// <summary>Czynność sąsiada za <paramref name="s"/> sekund – tylko przy sąsiedzie samoczynnym.</summary>
    protected void Za(double s, Action a) { if (SasiadSamoczynny) plan.Add((Z.Teraz + s, a)); }

    sealed class PociagSzlaku
    {
        public bool Wyjazd, Koniec;
        /// <summary>Odstęp, na którym jest czoło (−1 – szlak bez odstępów).</summary>
        public int I = -1;
        public double T;
        /// <summary>Pociąg stał przed odstępem zajętym tylko wg licznika osi i rusza na widoczność.</summary>
        public bool NaWidocznosc;
        public readonly List<(OdcinekStan O, double T)> Ogon = new();
    }

    readonly List<PociagSzlaku> pociagi = new();
    bool Samoczynna => B.Typ is TypBlokady.Eac or TypBlokady.Sbl1;
    public bool PociagNaSzlaku => pociagi.Count > 0;
    protected bool PociagWyjezdza => pociagi.Any(p => p.Wyjazd && !p.Koniec) || Z.Pociagi.Any(p => p.Cel == Szlak);
    public void UsunPociagi() => pociagi.Clear();

    /// <summary>Pociąg instruktora zjechał ze stacji na szlak; true – odcinek <paramref name="o"/> zwolni już blokada.</summary>
    public bool PociagZeStacji(OdcinekStan o)
    {
        var p = new PociagSzlaku { Wyjazd = true };
        pociagi.Add(p);
        int i = Odstepy.IndexOf(o);
        if (i < 0 || !Samoczynna) { p.T = CzasPrzejazdu; return false; }
        p.I = i;
        p.T = CzasOdstepu;
        return true;
    }

    /// <summary>Instruktor: pociąg wyprawiony przez sąsiada do tej stacji.</summary>
    public string PociagOdSasiada()
    {
        if (Wjazdowy == null) return Msg("bez semafora wjazdowego – pociągu ze szlaku nie można wyprawić.");
        if (!ZGry && !SasiadWyprawia(out var pow)) return Msg($"sąsiad nie może wyprawić pociągu: {pow}.");
        bool odstepy = Samoczynna && Odstepy.Count > 0;
        pociagi.Add(new PociagSzlaku { I = odstepy ? Odstepy.Count : -1, T = odstepy ? 0 : CzasPrzejazdu });
        return Msg($"{Sasiad} wyprawia pociąg do nas (semafor {Wjazdowy.Nazwa}).");
    }

    /// <summary>Warunki wyprawienia pociągu przez sąsiada i to, co się wtedy dzieje z blokadą.</summary>
    protected abstract bool SasiadWyprawia(out string pow);
    /// <summary>Wyprawiony pociąg dojechał do sąsiada.</summary>
    protected virtual void PociagDojechal() { }

    void Jedz(PociagSzlaku p, double dt)
    {
        for (int i = p.Ogon.Count - 1; i >= 0; i--)
        {
            var (o, t) = p.Ogon[i];
            if (t - dt <= 0) { o.Zajety = false; p.Ogon.RemoveAt(i); }
            else p.Ogon[i] = (o, t - dt);
        }
        if (p.Koniec) { if (p.Ogon.Count == 0) pociagi.Remove(p); return; }
        p.T -= dt;
        if (p.T > 0) return;
        if (p.I < 0)
        {
            if (p.Wyjazd) { if (!ZGry) PociagDojechal(); }
            else if (Z.Pociagi.Any(x => x.Start == Wjazdowy.K && x.Glowa < 0)) return; // poprzedni stoi jeszcze przed semaforem
            else Z.PociagPrzed(Wjazdowy.K);
            p.Koniec = true;
            return;
        }
        int n = p.I + (p.Wyjazd ? 1 : -1);
        if (p.Wyjazd && n >= Odstepy.Count)
        {
            p.Ogon.Add((Odstepy[p.I], CzasOgona));
            p.Koniec = true;
            return;
        }
        if (Odstepy[n].Tabor || Odstepy[n].Utwierdzony) return; // semafor odstępowy wskazuje Stój
        // zajętość tylko wg licznika osi (błąd, oczekiwanie na przejazd): postój, potem jazda na widoczność (domysł D13)
        if (Odstepy[n].Zajety && !p.NaWidocznosc) { p.NaWidocznosc = true; p.T = CzasOdstepu; return; }
        p.NaWidocznosc = false;
        if (p.I < Odstepy.Count) p.Ogon.Add((Odstepy[p.I], CzasOgona));
        p.I = n;
        p.T = CzasOdstepu;
        if (!p.Wyjazd && n == 0) { Z.PociagPrzed(Wjazdowy.K); p.Koniec = true; }
        else Odstepy[n].Zajety = true;
    }

    internal void Tick(double dt)
    {
        foreach (var p in pociagi.ToList()) Jedz(p, dt);
        if (ZGry) return;
        if (bylSygnal && !SygnalWyjazdowy) { bylSygnal = false; ZgaszonoSygnal(); }
        Krok(dt);
        foreach (var x in plan.Where(x => x.T <= Z.Teraz).ToList())
        {
            plan.Remove(x);
            if (SasiadSamoczynny) x.A();
        }
    }

    protected virtual void Krok(double dt) { }
}

/// <summary>
/// Blokada półsamoczynna przekaźnikowa: typ C (dwukierunkowa, z pozwoleniem) i jednokierunkowa C1.
/// Wyjazd: Po i Poz białe, Pwl zgaszona → sygnał (Pwl) → Stój → Po → Ko u sąsiada. Przyjazd: Po sąsiada → wjazd → Ko.
/// </summary>
public sealed class BlokadaC : BlokadaStan
{
    public enum StanSzlaku { Wolny, Wyprawiony, Przyjazd }
    public StanSzlaku Stan { get; private set; }
    /// <summary>Pozwolenie na wyprawienie jest na tej stacji.</summary>
    public bool Pozwolenie { get; private set; }
    /// <summary>Przeciwwtórność: sygnał na szlak już podany, do bloku początkowego nie ma następnego.</summary>
    public bool Pwl { get; private set; }
    public bool DPo { get; private set; }
    public bool DKo { get; private set; }
    bool pwlSasiada;
    double odPo;
    bool Jedno => B.Typ == TypBlokady.C1;

    public BlokadaC(Zaleznosci z, BlokadaSzlaku b, Kostka szlak) : base(z, b, szlak) =>
        Pozwolenie = Jedno ? b.Kierunek != KierBlokady.Przyjazd : b.PozwoleniePocz;

    protected override bool Wyjazd(out string pow)
    {
        pow = !Pozwolenie ? (Jedno ? "blokada jednokierunkowa, w stronę tej stacji" : "pozwolenie (Poz) jest u sąsiada")
            : Stan == StanSzlaku.Wyprawiony ? "blok początkowy zablokowany – poprzedni pociąg bez Ko u sąsiada"
            : Stan == StanSzlaku.Przyjazd ? "pociąg jedzie do tej stacji"
            : Pwl ? "Pwl – sygnał był już podany, najpierw blok początkowy (Po)"
            : DPo ? "użyto dPo – najpierw blok początkowy (Po)" : null;
        return pow == null;
    }

    protected override bool Wjazd(out string pow)
    {
        pow = Stan != StanSzlaku.Przyjazd ? "sąsiad nie zablokował bloku początkowego (Po)" : WjazdStwierdzony ? "poprzedni wjazd bez bloku końcowego (Ko)" : null;
        return pow == null;
    }

    protected override void PodanoSygnal() => Pwl = true;

    protected override string Wykonaj(string f)
    {
        switch (f)
        {
            case F.Po:
                if (!Pozwolenie) return Msg(Jedno ? "Po – blokada jednokierunkowa, z tej stacji pociągów się nie wyprawia." : "Po – pozwolenie jest u sąsiada.");
                if (Stan != StanSzlaku.Wolny) return Msg("Po – blok początkowy już zablokowany.");
                if (!Pwl && !DPo) return Msg("Po – nie było sygnału na wyjazd (po wyjeździe na Sz lub rozkaz najpierw dPo).");
                if (SygnalWyjazdowy) return Msg("Po – najpierw sygnał Stój na semaforze wyjazdowym.");
                ZablokujPo();
                return Msg($"Po – blok początkowy zablokowany, {Sasiad} może dać Ko po wjeździe pociągu.");
            case F.Ko:
                if (Stan != StanSzlaku.Przyjazd) return Msg("Ko – blok końcowy jest zablokowany (sąsiad nie dał Po).");
                if (PrzeszkodaKo(DKo) is { } pow) return Msg($"Ko – {pow}.");
                Stan = StanSzlaku.Wolny;
                DKo = false;
                ZerujWjazd();
                Dzwon();
                return Msg("Ko – szlak wolny.");
            case F.Poz:
                if (!Pozwolenie) return Msg("Poz – pozwolenie jest u sąsiada.");
                if (Stan != StanSzlaku.Wolny) return Msg("Poz – szlak nie jest wolny.");
                if (Pwl || DPo) return Msg("Poz – sygnał na szlak był podany, najpierw blok początkowy (Po).");
                Pozwolenie = false;
                Dzwon();
                return Msg($"Poz – pozwolenie oddane ({Sasiad}).");
            case F.dPo:
                if (!Pozwolenie) return Msg("dPo – pozwolenie jest u sąsiada.");
                if (Stan != StanSzlaku.Wolny) return Msg("dPo – blok początkowy już zablokowany.");
                if (Pwl || DPo) return Msg("dPo – zbędne, można nacisnąć Po.");
                DPo = true;
                Policz(f);
                return Msg("dPo – wyjazd na sygnał zastępczy lub rozkaz, teraz Po.");
            case F.dKo:
                if (Stan != StanSzlaku.Przyjazd) return Msg("dKo – blok końcowy jest zablokowany (sąsiad nie dał Po).");
                if (DKo || WjazdStwierdzony) return Msg("dKo – zbędne, można nacisnąć Ko.");
                DKo = true;
                Policz(f);
                return Msg("dKo – wjazd na sygnał zastępczy lub rozkaz, po wjeździe pociągu Ko.");
        }
        return null;
    }

    void ZablokujPo()
    {
        Stan = StanSzlaku.Wyprawiony;
        Pwl = DPo = false;
        odPo = Z.Teraz;
        Dzwon();
    }

    public override string[] PoleceniaSasiada => Jedno ? new[] { F.Po, F.Ko } : new[] { F.Po, F.Ko, F.Poz };

    protected override string WykonajSasiad(string f)
    {
        switch (f)
        {
            case F.Po:
                if (Pozwolenie || Stan != StanSzlaku.Wolny) return Msg($"{Sasiad}: Po niemożliwe ({(Pozwolenie ? "pozwolenie jest u nas" : "szlak nie jest wolny")}).");
                Stan = StanSzlaku.Przyjazd;
                pwlSasiada = false;
                ZerujWjazd();
                Dzwon();
                return Msg($"{Sasiad}: Po – pociąg w drodze do nas.");
            case F.Ko:
                if (Stan != StanSzlaku.Wyprawiony) return Msg($"{Sasiad}: Ko niemożliwe – nie było naszego Po.");
                Stan = StanSzlaku.Wolny;
                Dzwon();
                return Msg($"{Sasiad}: Ko – szlak wolny.");
            case F.Poz:
                if (Pozwolenie) return Msg("pozwolenie już jest u nas.");
                if (Stan != StanSzlaku.Wolny || pwlSasiada) return Msg($"{Sasiad}: Poz niemożliwe – szlak nie jest wolny.");
                Pozwolenie = true;
                Dzwon();
                return Msg($"{Sasiad}: Poz – pozwolenie u nas.");
        }
        return null;
    }

    protected override bool SasiadWyprawia(out string pow)
    {
        pow = Pozwolenie ? (Jedno ? "blokada jednokierunkowa" : "pozwolenie jest u nas – oddaj je (Poz)") : Stan != StanSzlaku.Wolny || pwlSasiada ? "szlak nie jest wolny" : null;
        if (pow != null) return false;
        pwlSasiada = true;
        Za(CzasSasiada, () => Sasiedni(F.Po));
        return true;
    }

    protected override void PociagDojechal() => Za(CzasSasiada, () => { if (Stan == StanSzlaku.Wyprawiony) Sasiedni(F.Ko); });

    protected override void Krok(double dt)
    {
        if (Stan == StanSzlaku.Przyjazd) SledzWjazd();
        if (B.PoSamoczynne && Pwl && Stan == StanSzlaku.Wolny && PrzebiegWyjazdowy == null)
        {
            ZablokujPo();
            Msg("blok początkowy samoczynnie – przebieg wyjazdowy zwolniony.");
        }
        // pociągu nie prowadzi program (zajętości ręczne albo Po bez wyjazdu) – sąsiad zwalnia po czasie przejazdu
        if (Stan == StanSzlaku.Wyprawiony && SasiadSamoczynny && !PociagWyjezdza && Z.Teraz - odPo > CzasPrzejazdu + 2 * CzasSasiada) Sasiedni(F.Ko);
    }

    protected override Swiatlo Swiec(string f) => f switch
    {
        F.Po => Stan == StanSzlaku.Wyprawiony ? Swiatlo.Czerwone : Swiatlo.Biale,
        F.Poz => Pozwolenie ? Swiatlo.Biale : Swiatlo.Czerwone,
        F.Ko => Stan == StanSzlaku.Przyjazd ? Swiatlo.Biale : Swiatlo.Czerwone,
        F.Pwl => Jesli(Pwl, Swiatlo.Czerwone),
        F.Wjazd => Jesli(Stan == StanSzlaku.Przyjazd && WjazdStwierdzony, Swiatlo.Biale),
        _ => Swiatlo.Zgaszone,
    };

    protected override Swiatlo SwiecPrzy(string f) => f switch
    {
        F.Ko => Swiec(F.Wjazd),
        F.dPo => Jesli(DPo, Swiatlo.Biale),
        F.dKo => Jesli(DKo, Swiatlo.Biale),
        _ => Swiec(f),
    };

    public override string Opis => (Stan switch
    {
        StanSzlaku.Wyprawiony => "pociąg wyprawiony, czeka na Ko sąsiada",
        StanSzlaku.Przyjazd => WjazdStwierdzony ? "wjazd stwierdzony – nacisnąć Ko" : "pociąg w drodze do nas",
        _ => Pwl || DPo ? "sygnał był podany – do naciśnięcia Po" : "szlak wolny",
    }) + (Jedno ? "" : Pozwolenie ? ", pozwolenie u nas" : ", pozwolenie u sąsiada");
}

/// <summary>Blokada półsamoczynna Eap: stan zasadniczy bez kierunku, żądanie Wbl, zgoda Poz, blok początkowy samoczynny, po wjeździe Ko.</summary>
public sealed class BlokadaEap : BlokadaStan
{
    public enum FazaEap { Neutralna, Zadanie, Kierunek, Sygnal, Zablokowana, Zwalnianie }
    public FazaEap Faza { get; private set; }
    public KierBlokady Kier { get; private set; }
    public bool DKo { get; private set; }
    /// <summary>Niewykorzystany kierunek odwołała już stacja, która go żądała – druga musi potwierdzić.</summary>
    bool odwolane;
    double t;
    bool Nasz => Kier == KierBlokady.Wyjazd;

    public BlokadaEap(Zaleznosci z, BlokadaSzlaku b, Kostka szlak) : base(z, b, szlak) { }

    protected override bool Wyjazd(out string pow)
    {
        pow = !Nasz || Faza == FazaEap.Zadanie ? "brak kierunku na wyjazd (Wbl, potem Poz u sąsiada)"
            : odwolane ? "kierunek odwoływany" : Faza != FazaEap.Kierunek ? "poprzedni pociąg bez Ko u sąsiada" : null;
        return pow == null;
    }

    protected override void PodanoSygnal() => Faza = FazaEap.Sygnal;
    protected override void ZgaszonoSygnal() { if (Faza == FazaEap.Sygnal && Nasz) Zablokuj("sygnał Stój na semaforze wyjazdowym"); }

    string Zablokuj(string czemu)
    {
        Faza = FazaEap.Zablokowana;
        t = Z.Teraz;
        Dzwon();
        return Msg($"{czemu} – szlak zablokowany.");
    }

    void DoNeutralnej()
    {
        Faza = FazaEap.Neutralna;
        Kier = KierBlokady.Brak;
        odwolane = DKo = false;
        ZerujWjazd();
    }

    string Zadaj(KierBlokady k, string kto)
    {
        if (Faza != FazaEap.Neutralna) return Msg($"{kto}Wbl niemożliwe – szlak nie jest w stanie zasadniczym.");
        Kier = k;
        Faza = FazaEap.Zadanie;
        Dzwon();
        return Msg(k == KierBlokady.Wyjazd ? $"Wbl – żądanie kierunku na wyjazd, zgodę (Poz) daje {Sasiad}." : $"{Sasiad} żąda kierunku do nas – zgoda: Poz.");
    }

    string Zgoda(KierBlokady k, string kto)
    {
        if (Faza != FazaEap.Zadanie || Kier != k) return Msg($"{kto}Poz niemożliwe – nie ma żądania kierunku.");
        Faza = FazaEap.Kierunek;
        Dzwon();
        return Msg(k == KierBlokady.Wyjazd ? $"{Sasiad}: Poz – można wyprawić pociąg." : "Poz – kierunek do nas ustalony.");
    }

    /// <summary>Wyciągnięcie Wbl: przed zgodą – odwołanie żądania; po zgodzie – najpierw stacja z kierunkiem na wyjazd, potem druga.</summary>
    string Odwolaj(bool my)
    {
        string kto = my ? "" : $"{Sasiad}: ";
        if (Faza == FazaEap.Zadanie)
        {
            if (my != Nasz) return Msg($"{kto}oWbl niemożliwe – żądanie odwołuje stacja, która je zgłosiła.");
            DoNeutralnej();
            return Msg($"{kto}żądanie kierunku odwołane.");
        }
        if (Faza != FazaEap.Kierunek) return Msg($"{kto}oWbl niemożliwe – {(Faza == FazaEap.Neutralna ? "szlak w stanie zasadniczym" : "kierunek jest wykorzystany")}.");
        if (!odwolane)
        {
            if (my != Nasz) return Msg($"{kto}oWbl – najpierw odwołuje stacja, która ma kierunek na wyjazd.");
            odwolane = true;
            if (my) Za(CzasSasiada, () => { if (odwolane) Sasiedni(F.oWbl); });
            return Msg($"{kto}niewykorzystany kierunek odwoływany – teraz {(my ? Sasiad : "wyciągnij Wbl (oWbl)")}.");
        }
        if (my == Nasz) return Msg($"{kto}oWbl – czeka na drugą stację.");
        DoNeutralnej();
        Dzwon();
        return Msg($"{kto}kierunek zwolniony – stan zasadniczy.");
    }

    string BlokKoncowy(string kto)
    {
        Faza = FazaEap.Zwalnianie;
        t = Z.Teraz;
        Dzwon();
        return Msg($"{kto}Ko – szlak zwalniany.");
    }

    protected override string Wykonaj(string f)
    {
        switch (f)
        {
            case F.Wbl:
            {
                bool nowe = Faza == FazaEap.Neutralna;
                var m = Zadaj(KierBlokady.Wyjazd, "");
                if (nowe) Za(CzasSasiada, () => { if (Faza == FazaEap.Zadanie && Nasz) Sasiedni(F.Poz); });
                return m;
            }
            case F.oWbl: return Odwolaj(true);
            case F.Poz: return Zgoda(KierBlokady.Przyjazd, "");
            case F.Ko:
                if (Faza != FazaEap.Zablokowana || Nasz) return Msg("Ko – nie ma pociągu do tej stacji.");
                return PrzeszkodaKo(DKo) is { } pow ? Msg($"Ko – {pow}.") : BlokKoncowy("");
            case F.dPo:
                if (Faza != FazaEap.Kierunek || !Nasz || odwolane) return Msg("dPo – tylko przy ustalonym i niewykorzystanym kierunku na wyjazd.");
                Policz(f);
                return Zablokuj("dPo, wyjazd na sygnał zastępczy lub rozkaz");
            case F.dKo:
                if (Faza is not (FazaEap.Sygnal or FazaEap.Zablokowana) || Nasz) return Msg("dKo – nie ma pociągu do tej stacji.");
                if (DKo || WjazdStwierdzony) return Msg("dKo – zbędne, można nacisnąć Ko.");
                DKo = true;
                Policz(f);
                return Msg("dKo – wjazd na sygnał zastępczy lub rozkaz, po wjeździe pociągu Ko.");
        }
        return null;
    }

    public override string[] PoleceniaSasiada => new[] { F.Wbl, F.oWbl, F.Poz, F.Ko };

    protected override string WykonajSasiad(string f) => f switch
    {
        F.Wbl => Zadaj(KierBlokady.Przyjazd, $"{Sasiad}: "),
        F.oWbl => Odwolaj(false),
        F.Poz => Zgoda(KierBlokady.Wyjazd, $"{Sasiad}: "),
        F.Ko => Faza == FazaEap.Zablokowana && Nasz ? BlokKoncowy($"{Sasiad}: ") : Msg($"{Sasiad}: Ko niemożliwe – nie ma naszego pociągu na szlaku."),
        _ => null,
    };

    protected override bool SasiadWyprawia(out string pow)
    {
        pow = Kier != KierBlokady.Przyjazd || Faza == FazaEap.Zadanie ? "brak kierunku do nas (Wbl sąsiada, nasze Poz)" : Faza != FazaEap.Kierunek || odwolane ? "szlak nie jest wolny" : null;
        if (pow != null) return false;
        Faza = FazaEap.Sygnal;
        t = Z.Teraz;
        return true;
    }

    protected override void PociagDojechal() => Za(CzasSasiada, () => { if (Faza == FazaEap.Zablokowana && Nasz) Sasiedni(F.Ko); });

    protected override void Krok(double dt)
    {
        if (Kier == KierBlokady.Przyjazd && Faza is FazaEap.Sygnal or FazaEap.Zablokowana && !Nasz) SledzWjazd();
        if (Faza == FazaEap.Sygnal && Kier == KierBlokady.Przyjazd && Z.Teraz - t >= CzasSasiada) Zablokuj($"{Sasiad} wyprawił pociąg do nas");
        else if (Faza == FazaEap.Zwalnianie && Z.Teraz - t >= CzasZwolnienia)
        {
            DoNeutralnej();
            Msg("szlak wolny, stan zasadniczy.");
        }
        else if (Faza == FazaEap.Zablokowana && Nasz && SasiadSamoczynny && !PociagWyjezdza && Z.Teraz - t > CzasPrzejazdu + 2 * CzasSasiada) Sasiedni(F.Ko);
    }

    Swiatlo Strzalka(KierBlokady k)
    {
        if (Kier != k) return Swiatlo.Zgaszone;
        return Faza switch
        {
            FazaEap.Zadanie or FazaEap.Zwalnianie => Swiatlo.BialeMiga,
            FazaEap.Sygnal => Nasz ? Swiatlo.Biale : Swiatlo.CzerwoneMiga,
            FazaEap.Zablokowana => Swiatlo.Czerwone,
            _ => odwolane ? Swiatlo.BialeMiga : Swiatlo.Biale,
        };
    }

    protected override Swiatlo Swiec(string f) => f switch
    {
        F.Odjazd => Strzalka(KierBlokady.Wyjazd),
        F.Przyjazd => Strzalka(KierBlokady.Przyjazd),
        F.Pwl => Jesli(Faza == FazaEap.Sygnal && Nasz, Swiatlo.Czerwone),
        F.Wjazd => Jesli(Faza == FazaEap.Zablokowana && WjazdStwierdzony, Swiatlo.Biale),
        _ => Swiatlo.Zgaszone,
    };

    protected override Swiatlo SwiecPrzy(string f) => f switch
    {
        F.Ko => Swiec(F.Wjazd),
        F.dKo => Jesli(DKo, Swiatlo.Biale),
        F.Poz => Jesli(Faza == FazaEap.Zadanie && !Nasz, Swiatlo.BialeMiga),
        F.Wbl => Jesli(Faza == FazaEap.Zadanie && Nasz, Swiatlo.BialeMiga),
        _ => Swiatlo.Zgaszone,
    };

    public override string Opis => Faza switch
    {
        FazaEap.Neutralna => "bez kierunku",
        FazaEap.Zadanie => Nasz ? "żądanie wyjazdu – czeka na Poz sąsiada" : "sąsiad żąda kierunku – zgoda: Poz",
        FazaEap.Kierunek => (Nasz ? "WYJAZD" : "PRZYJAZD") + (odwolane ? ", kierunek odwoływany" : ""),
        FazaEap.Sygnal => Nasz ? "WYJAZD, sygnał podany" : "PRZYJAZD, sąsiad podał sygnał",
        FazaEap.Zablokowana => Nasz ? "pociąg wyprawiony, czeka na Ko sąsiada" : WjazdStwierdzony ? "wjazd stwierdzony – nacisnąć Ko" : "pociąg w drodze do nas",
        _ => "zwalnianie",
    };
}

/// <summary>
/// Blokada samoczynna: dwukierunkowa Eac (bez kierunku → Wbl → Pzk sąsiada; zwolnienie Zwbl na stacji przyjmującej; Aw – awaryjna zmiana;
/// zamknięcie toru) i jednokierunkowa. Następny pociąg – po zwolnieniu pierwszego odstępu.
/// </summary>
public sealed class BlokadaSbl : BlokadaStan
{
    /// <summary>Czas zwalniania kierunku i awaryjnej zmiany kierunku (domysł).</summary>
    public const double CzasZwbl = 5, CzasAw = 10;
    public KierBlokady Kier { get; private set; }
    /// <summary>Żądany kierunek (miga strzałka), czeka na Pzk.</summary>
    public KierBlokady Zadanie { get; private set; }
    /// <summary>Tor szlakowy zamknięty: przyciskiem STOP bl albo po awaryjnej zmianie kierunku na stacji, która ma teraz wyprawiać. Odwołanie – Wbl.</summary>
    public bool Zamkniety { get; private set; }
    double zwalnianie = -1, awaryjna = -1;
    bool awNasza, zamknietySasiad;
    bool Jedno => B.Typ == TypBlokady.Sbl1;

    public BlokadaSbl(Zaleznosci z, BlokadaSzlaku b, Kostka szlak) : base(z, b, szlak)
    {
        if (Jedno) Kier = b.Kierunek == KierBlokady.Przyjazd ? KierBlokady.Przyjazd : KierBlokady.Wyjazd;
    }

    public bool Wolny => Odstepy.All(o => !o.Zajety);
    /// <summary>Bez kierunku: szczeliny wolnych odstępów migają.</summary>
    public bool Neutralna => !ZGry && Kier == KierBlokady.Brak;
    public override bool SamoczynnoscMozliwa => true;

    protected override bool Wyjazd(out string pow)
    {
        pow = Kier != KierBlokady.Wyjazd ? (Jedno ? "blokada jednokierunkowa, w stronę tej stacji" : "brak kierunku na wyjazd (Wbl, potem Pzk u sąsiada)")
            : Zamkniety ? "tor szlakowy zamknięty (odwołanie: Wbl)" : zwalnianie >= 0 ? "kierunek zwalniany" : awaryjna >= 0 ? "trwa awaryjna zmiana kierunku"
            : Odstepy.FirstOrDefault()?.Zajety == true ? $"pierwszy odstęp ({Odstepy[0].Nazwa}) zajęty" : null;
        return pow == null;
    }

    string Zadaj(KierBlokady k, string kto)
    {
        if (Kier == k) return Msg($"{kto}Wbl – kierunek jest już ustalony.");
        if (Kier != KierBlokady.Brak) return Msg($"{kto}Wbl niemożliwe – najpierw zwolnienie kierunku (Zwbl na stacji przyjmującej).");
        if (Zadanie != KierBlokady.Brak) return Msg($"{kto}Wbl – żądanie kierunku już zgłoszone.");
        if (!Wolny) return Msg($"{kto}Wbl niemożliwe – szlak nie jest wolny.");
        Zadanie = k;
        Dzwon();
        return Msg(k == KierBlokady.Wyjazd ? $"Wbl – żądanie kierunku na wyjazd, pozwolenie (Pzk) daje {Sasiad}." : $"{Sasiad} żąda kierunku do nas – zgoda: Pzk.");
    }

    string Odwolaj(KierBlokady k, string kto)
    {
        if (Zadanie != k) return Msg($"{kto}oWbl – nie ma żądania do odwołania.");
        Zadanie = KierBlokady.Brak;
        return Msg($"{kto}żądanie kierunku odwołane.");
    }

    string Zgoda(KierBlokady k, string kto)
    {
        if (Zadanie != k) return Msg($"{kto}Pzk niemożliwe – nie ma żądania kierunku.");
        if (!Wolny) return Msg($"{kto}Pzk niemożliwe – szlak nie jest wolny.");
        Zadanie = KierBlokady.Brak;
        Kier = k;
        Dzwon();
        return Msg(k == KierBlokady.Wyjazd ? $"{Sasiad}: Pzk – kierunek WYJAZD." : "Pzk – kierunek PRZYJAZD.");
    }

    string Zwolnij(KierBlokady kierunek, string kto)
    {
        if (Kier == KierBlokady.Brak) return Msg($"{kto}Zwbl – blokada jest bez kierunku.");
        if (Kier != kierunek) return Msg($"{kto}Zwbl – kierunek zwalnia stacja przyjmująca.");
        if (zwalnianie >= 0) return Msg($"{kto}Zwbl – zwalnianie już trwa.");
        if (!Wolny || PociagNaSzlaku) return Msg($"{kto}Zwbl niemożliwe – szlak nie jest wolny.");
        if (Kier == KierBlokady.Wyjazd && PrzebiegWyjazdowy != null) return Msg($"{kto}Zwbl niemożliwe – na ten szlak jest nastawiony przebieg wyjazdowy.");
        zwalnianie = CzasZwbl;
        if (kierunek == KierBlokady.Przyjazd) Policz(F.Zwbl);
        Dzwon();
        return Msg($"{kto}Zwbl – zwalnianie kierunku.");
    }

    string Awaryjnie(bool my)
    {
        string kto = my ? "" : $"{Sasiad}: ";
        if (Kier != (my ? KierBlokady.Wyjazd : KierBlokady.Przyjazd)) return Msg($"{kto}Aw – kierunek zmienia awaryjnie stacja, która ma kierunek na wyjazd.");
        if (awaryjna >= 0) return Msg($"{kto}Aw – zmiana kierunku już trwa.");
        if (my && PrzebiegWyjazdowy != null) return Msg("Aw niemożliwe – na ten szlak jest nastawiony przebieg wyjazdowy.");
        awaryjna = CzasAw;
        awNasza = my;
        if (my) Policz(F.Aw);
        Dzwon();
        return Msg($"{kto}Aw – awaryjna zmiana kierunku.", true);
    }

    protected override string Wykonaj(string f)
    {
        switch (f)
        {
            case F.Wbl:
            {
                if (Zamkniety) { Zamkniety = false; return Msg("Wbl – zamknięcie toru odwołane."); }
                if (Jedno) return Msg("Wbl – blokada jednokierunkowa, kierunek jest stały.");
                bool bylo = Zadanie == KierBlokady.Wyjazd;
                var m = Zadaj(KierBlokady.Wyjazd, "");
                if (!bylo && Zadanie == KierBlokady.Wyjazd) Za(CzasSasiada, () => { if (Zadanie == KierBlokady.Wyjazd) Sasiedni(F.Pzk); });
                return m;
            }
            case F.oWbl: return Odwolaj(KierBlokady.Wyjazd, "");
            case F.Pzk: return Zgoda(KierBlokady.Przyjazd, "");
            case F.Zwbl: return Zwolnij(KierBlokady.Przyjazd, "");
            case F.Aw: return Awaryjnie(true);
            case F.Stop:
                if (Zamkniety) return Msg("tor szlakowy już zamknięty (odwołanie: Wbl).");
                if (SygnalWyjazdowy) return Msg("zamknięcie toru niemożliwe – na semaforze wyjazdowym nie ma sygnału Stój.");
                Zamkniety = true;
                return Msg("tor szlakowy zamknięty – wyjazdu nie będzie (odwołanie: Wbl).");
            case F.Zer: return Zeruj();
        }
        return null;
    }

    /// <summary>
    /// Zerowanie liczników osi odstępów z błędem. Odstęp nie staje się wolny od razu – dopiero po najbliższym przejeździe
    /// (Poradnik TOM I, s. 217). Odstępu z taborem nie zeruje.
    /// </summary>
    string Zeruj()
    {
        var bl = Odstepy.Where(o => o.Licznik == StanLicznika.Blad).ToList();
        var zer = bl.Where(o => !o.Tabor).ToList();
        if (zer.Count == 0) return Msg(bl.Count > 0 ? $"Zer niemożliwe – na odstępie {bl[0].Nazwa} stoi tabor." : "Zer – nic do wyzerowania.");
        foreach (var o in zer) o.Licznik = StanLicznika.Oczekuje;
        Policz(F.Zer);
        return Msg($"Zer – liczniki osi wyzerowane ({string.Join(", ", zer.Select(o => o.Nazwa))}), odstęp zwolni się po pierwszym przejeździe.");
    }

    public override string[] PoleceniaSasiada => Jedno ? Array.Empty<string>() : new[] { F.Wbl, F.oWbl, F.Pzk, F.Zwbl, F.Aw };

    protected override string WykonajSasiad(string f)
    {
        string kto = $"{Sasiad}: ";
        switch (f)
        {
            case F.Wbl when zamknietySasiad:
                zamknietySasiad = false;
                return Msg($"{kto}Wbl – zamknięcie toru po awaryjnej zmianie odwołane.");
            case F.Wbl: return Zadaj(KierBlokady.Przyjazd, kto);
            case F.oWbl: return Odwolaj(KierBlokady.Przyjazd, kto);
            case F.Pzk: return Zgoda(KierBlokady.Wyjazd, kto);
            case F.Zwbl: return Zwolnij(KierBlokady.Wyjazd, kto);
            case F.Aw: return Awaryjnie(false);
        }
        return null;
    }

    protected override bool SasiadWyprawia(out string pow)
    {
        pow = Kier != KierBlokady.Przyjazd ? "brak kierunku do nas" : zamknietySasiad ? "tor zamknięty u sąsiada" : zwalnianie >= 0 || awaryjna >= 0 ? "zmiana kierunku w toku"
            : Odstepy.LastOrDefault()?.Tabor == true ? $"odstęp {Odstepy[^1].Nazwa} zajęty" : null;
        return pow == null;
    }

    protected override void Krok(double dt)
    {
        if (zwalnianie >= 0)
        {
            zwalnianie -= dt;
            if (!Wolny) { zwalnianie = -1; Msg("zwalnianie kierunku przerwane – szlak nie jest wolny.", true); }
            else if (zwalnianie <= 0)
            {
                zwalnianie = -1;
                Kier = KierBlokady.Brak;
                Zamkniety = zamknietySasiad = false;
                Msg("kierunek zwolniony – blokada bez kierunku.");
            }
        }
        if (awaryjna < 0) return;
        awaryjna -= dt;
        if (awaryjna > 0) return;
        awaryjna = -1;
        zwalnianie = -1;
        Kier = awNasza ? KierBlokady.Przyjazd : KierBlokady.Wyjazd;
        if (awNasza)
        {
            Zamkniety = false;
            zamknietySasiad = true;
            Za(CzasSasiada, () => { if (zamknietySasiad) Sasiedni(F.Wbl); });
        }
        else Zamkniety = true;
        Dzwon();
        Msg(awNasza ? "kierunek zmieniony awaryjnie – PRZYJAZD." : "kierunek zmieniony awaryjnie – WYJAZD, tor zamknięty (odwołanie: Wbl).", true);
    }

    Swiatlo Strzalka(KierBlokady k)
    {
        if (awaryjna >= 0) return Swiatlo.CzerwoneMiga;
        if (Zadanie == k) return Swiatlo.BialeMiga;
        if (k == KierBlokady.Wyjazd && Zamkniety) return Swiatlo.Czerwone;
        if (Kier != k) return Swiatlo.Zgaszone;
        return zwalnianie >= 0 ? Swiatlo.BialeMiga : Swiatlo.Biale;
    }

    protected override Swiatlo Swiec(string f) => f switch
    {
        F.Odjazd => Strzalka(KierBlokady.Wyjazd),
        F.Przyjazd => Strzalka(KierBlokady.Przyjazd),
        F.kTor => Jesli(!Wolny, Swiatlo.Czerwone),
        _ => Swiatlo.Zgaszone,
    };

    protected override Swiatlo SwiecPrzy(string f) => f switch
    {
        F.Wbl => Jesli(Zadanie == KierBlokady.Wyjazd, Swiatlo.BialeMiga),
        F.Pzk => Jesli(Zadanie == KierBlokady.Przyjazd, Swiatlo.BialeMiga),
        F.Zwbl => Jesli(zwalnianie >= 0, Swiatlo.BialeMiga),
        F.Aw => Jesli(awaryjna >= 0, Swiatlo.CzerwoneMiga),
        F.Stop => Jesli(Zamkniety, Swiatlo.Czerwone),
        F.Zer => Odstepy.Any(o => o.Licznik == StanLicznika.Blad) ? Swiatlo.BialeMiga : Jesli(Odstepy.Any(o => o.Licznik == StanLicznika.Oczekuje), Swiatlo.Biale),
        _ => Swiatlo.Zgaszone,
    };

    public override string Opis =>
        (awaryjna >= 0 ? "awaryjna zmiana kierunku" : Zadanie == KierBlokady.Wyjazd ? "żądanie wyjazdu – czeka na Pzk sąsiada"
            : Zadanie == KierBlokady.Przyjazd ? "sąsiad żąda kierunku – zgoda: Pzk"
            : Kier switch { KierBlokady.Wyjazd => "WYJAZD", KierBlokady.Przyjazd => "PRZYJAZD", _ => "bez kierunku" })
        + (zwalnianie >= 0 ? ", zwalnianie" : "") + (Zamkniety ? ", tor zamknięty" : "")
        + (Wolny ? "" : ", zajęte: " + string.Join(", ", Odstepy.Where(o => o.Zajety).Select(o => o.Nazwa)));
}
