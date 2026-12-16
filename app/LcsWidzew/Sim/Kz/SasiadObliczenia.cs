// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using LcsWidzew.Model;

namespace LcsWidzew.Sim;

public partial class KomputerZaleznosci
{
    // Dotychczasowe odpowiedzi automatycznego sąsiada (Otoczenie), na prywatnym stanie proponowanym.
    // Adapter zamraża tylko jego meldunek i rozkład. Nie jest to jeszcze kontrakt stycznej KZ–KZ.
    void BlokPoczatkowySasiada(string id, BlockDef b, BlockState bs, bool occ)
    {
        if (bs.AwaitEnd == null && occ && bs.Dir != 0 && !b.Internal && EndIdxForDir(b, -bs.Dir) >= 0)
        {
            int recv = EndIdxForDir(b, -bs.Dir);
            bs.AwaitEnd = recv; bs.FreeSince = 0; bs.EndAlarmed = false; bs.EntryOk[recv] = false; bs.DKo[recv] = false;
            Log("Zdarzenie", $"{b.Nbr}: blok początkowy – szlak {id} zablokowany do czasu bloku końcowego", "Blokada liniowa", id);
        }
    }

    void BlokKoncowySasiada(string id, BlockDef b, BlockState bs)
    {
        if (T - bs.FreeSince > Simulator.Cfg.NbrDelay) { bs.AwaitEnd = null; Log("Zdarzenie", $"{b.Nbr}: blok końcowy – szlak {id} wolny", "Blokada liniowa", id); }
    }

    /// <summary>
    /// Blokada typu C dwukierunkowa, sąsiad spoza LCS ma pozwolenie: po wyprawieniu swoich pociągów zwraca je blokiem pozwolenia
    /// (Poradnik UTK t. I, opis rys. 350: „Gdy nastąpiło wyprawienie wszystkich pociągów … stacja Y musi zablokować blok pozwolenia
    /// z powrotem”). Warunki jak dla Poz (Ie-20 § 20 ust. 8 pkt 7): szlak wolny, bez przebiegu i sygnału na szlak.
    /// Typ C nie ma Wbl (żądanie telefonicznie), więc sąsiad bez pociągów do wyprawienia oddaje pozwolenie także wtedy, gdy jest
    /// stroną uprzywilejowaną (UPROSZCZENIE za rozmowę telefoniczną – decyzja właściciela 2026-12-16).
    /// </summary>
    void PozwolenieSasiadaTypC(string id, BlockDef b, BlockState bs)
    {
        if (b.OneWay || b.Internal || b.Ends.Count != 1 || bs.Req != null || bs.AwaitEnd != null) return;
        int nasz = b.Ends[0].Outward;
        if (bs.Dir != -nasz || bs.NbrSilent) return;
        if ((ruchObliczenia && oczekujacySasiad[id]) || BlockConds(b).Count > 0) return;
        bs.Dir = nasz;
        Log("Zdarzenie", $"{b.Nbr}: blok pozwolenia – pozwolenie zwrócone, kierunek WYJAZD na szlak {id}", "Blokada liniowa", id);
    }

    void OdpowiedzSasiada(string id, BlockDef b, BlockState bs, BlockReq rq)
    {
        if (T - rq.At <= Simulator.Cfg.NbrDelay) return;
        if (bs.NbrSilent)
        {
            if (T - rq.At > 60 && !rq.Alarmed)
            {
                rq.Alarmed = true;
                Alarm($"Blokada {id}: brak odpowiedzi posterunku {b.Nbr} na żądanie kierunku – zmiana kierunku w trybie normalnym niemożliwa (§20 ust. 5)",
                    "Blokada liniowa", id, "nbrsilent" + id, warunek: WarunekAlarmu.ZadanieBlokady);
            }
        }
        else if (ruchObliczenia && oczekujacySasiad[id])
        {
            bs.Req = null; Log("Ruch", $"{b.Nbr}: odmowa pozwolenia na szlak {id} – pociąg w drodze do {S.PostName(b.Ends[0].Post)}", "Blokada liniowa", id);
        }
        else if (BlockConds(b).Count == 0)
        {
            bs.Dir = b.Ends[0].Outward; bs.Req = null;
            Log("Zdarzenie", $"{b.Nbr}: dano pozwolenie – kierunek WYJAZD na szlak {id}", "Blokada liniowa", id);
        }
    }
}
