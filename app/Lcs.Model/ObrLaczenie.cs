// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Text.Json;

namespace Lcs.Model;

/// <summary>
/// Łączenie zobrazowań (prośba właściciela 2026-12-07): do otwartego zobrazowania dochodzą obrazy innego pliku <c>*.zob.json</c> –
/// każdy jako kolejny obraz (zakładka pulpitu), z rysunkiem, symbolami, ramkami blokady stacyjnej i – przy tym samym UT – przypięciami
/// do UT, przebiegami, blokami i sprzężeniami zwrotnic. Mapę obiektów gry (SimRail) łączy <see cref="ObrMapaGry.Dolacz"/>. Plik dołączany zostaje bez zmian.
/// </summary>
public static class ObrLaczenie
{
    /// <summary>Wynik: obrazy do dodania (kopie), stare id obrazu → id w zobrazowaniu, przebiegi i bloki do dodania, uwagi dla człowieka.</summary>
    public sealed record Wynik(List<ObrObraz> Obrazy, Dictionary<string, string> NoweId, List<ObrPrzebieg> Przebiegi,
                               List<ObrBlokStacyjny> Bloki, List<string> Uwagi)
    {
        /// <summary>Sprzężenia zwrotnic do dodania (ten sam UT; zwrotnice jeszcze bez pary w zobrazowaniu).</summary>
        public List<ObrSprzezenie> Sprzezenia { get; init; } = new();
    }

    /// <summary>
    /// Obrazy zobrazowania <paramref name="zrodlo"/> przygotowane do dołączenia do <paramref name="cel"/> (projekt UT <paramref name="celUt"/>):
    /// powtórzone id obrazu – nowe, powtórzona nazwa – z numerem. Inny projekt UT – przypięcia do UT, posterunki UT obrazu, przebiegi
    /// i bloki stacyjne odpadają (dotyczą obiektów innego UT), z uwagą. Projektu <paramref name="cel"/> nie zmienia.
    /// </summary>
    public static Wynik Przygotuj(ObrProject cel, string celUt, ObrDocument zrodlo)
    {
        if (ObrStyl.Odmowa("Dołączane zobrazowanie", zrodlo.P.Styl, cel.Styl) is string odm) throw new InvalidDataException(odm);
        var uwagi = new List<string>();
        var ten = string.Equals(Path.GetFullPath(celUt), Path.GetFullPath(zrodlo.UtPath), StringComparison.OrdinalIgnoreCase);
        var ids = cel.Obrazy.Select(o => o.Id).ToHashSet();
        var nazwy = cel.Obrazy.Select(o => o.Nazwa).ToHashSet();
        var obrazy = new List<ObrObraz>(); var noweId = new Dictionary<string, string>();
        int przyp = 0;
        foreach (var src in zrodlo.P.Obrazy)
        {
            var o = src.Kopia();
            o.Szkic = null;
            while (ids.Contains(o.Id)) o.Id = ObrId.Nowy();
            ids.Add(o.Id); noweId[src.Id] = o.Id;
            var baza = string.IsNullOrWhiteSpace(o.Nazwa) ? "Obraz" : o.Nazwa;
            o.Nazwa = baza;
            for (int n = 2; nazwy.Contains(o.Nazwa); n++) o.Nazwa = $"{baza} ({n})";
            nazwy.Add(o.Nazwa);
            if (!ten)
            {
                przyp += o.Przypiecia.Count;
                o.Przypiecia.Clear(); o.Posterunki.Clear();
                foreach (var w in o.Wezly) w.Poza = null;
                if (o.RamkiBs != null) foreach (var r in o.RamkiBs) r.Post = null;
            }
            obrazy.Add(o);
        }
        if (!ten && przyp > 0)
            uwagi.Add($"inny projekt UT ({Path.GetFileName(zrodlo.UtPath)}) – {przyp} przypięć do UT pominięto; przypnij obrazy do UT tego zobrazowania (F8)");

        var przebiegi = new List<ObrPrzebieg>();
        if (zrodlo.P.Przebiegi is { Count: > 0 } pz)
        {
            if (!ten) uwagi.Add($"inny projekt UT – {pz.Count} przebiegów z tablicy dołączanego zobrazowania pominięto");
            else
            {
                var jest = (cel.Przebiegi ?? new()).Select(p => p.Klucz).ToHashSet();
                przebiegi.AddRange(pz.Where(p => jest.Add(p.Klucz)));
            }
        }
        var bloki = new List<ObrBlokStacyjny>();
        if (zrodlo.P.BlokiStacyjne is { Count: > 0 } bz)
        {
            var jest = (cel.BlokiStacyjne ?? new()).Select(b => b.Id).ToHashSet();
            foreach (var b in bz)
                if (jest.Add(b.Id)) bloki.Add(b);
                else uwagi.Add($"blok stacyjny {b.Label} (id {b.Id}) już jest w zobrazowaniu – pominięty");
            if (!ten && bloki.Count > 0) uwagi.Add($"inny projekt UT – {bloki.Count} bloków stacyjnych dołączono; sprawdź ich semafory i zwrotnice (zakładka Blokada stacyjna)");
        }
        // zwrotnice sprzężone: przy tym samym UT – pary, których zwrotnice nie mają jeszcze pary (inna para tej samej zwrotnicy – uwaga)
        var sprz = new List<ObrSprzezenie>();
        if (zrodlo.P.Sprzezenia is { Count: > 0 } sz)
        {
            if (!ten) uwagi.Add($"inny projekt UT – {sz.Count} sprzężeń zwrotnic pominięto; sprzęż zwrotnice jeszcze raz (PPM rozjazdu → „Sprzęż ze zwrotnicą”)");
            else
            {
                var zajete = (cel.Sprzezenia ?? new()).SelectMany(s => new[] { s.A, s.B }).ToHashSet();
                foreach (var s in sz)
                {
                    if (cel.Sprzezenia?.Any(c => (c.A == s.A && c.B == s.B || c.A == s.B && c.B == s.A) && c.Odwrotne == s.Odwrotne) == true) continue;   // ta sama para już jest
                    if (zajete.Contains(s.A) || zajete.Contains(s.B)) { uwagi.Add($"sprzężenie zwrotnic (UT {s.A} i {s.B}): zwrotnica ma już inną parę w zobrazowaniu – pominięte"); continue; }
                    zajete.Add(s.A); zajete.Add(s.B);
                    sprz.Add(new ObrSprzezenie { A = s.A, B = s.B, Odwrotne = s.Odwrotne });
                }
            }
        }
        return new Wynik(obrazy, noweId, przebiegi, bloki, uwagi) { Sprzezenia = sprz };
    }

    /// <summary>Dołączenie przygotowanych obrazów, przebiegów i bloków do projektu (w <see cref="ObrDocument.Change"/> – z cofaniem).</summary>
    public static void Dodaj(ObrProject p, Wynik w)
    {
        p.Obrazy.AddRange(w.Obrazy);
        if (w.Przebiegi.Count > 0) (p.Przebiegi ??= new()).AddRange(w.Przebiegi);
        if (w.Bloki.Count > 0) (p.BlokiStacyjne ??= new()).AddRange(w.Bloki);
        if (w.Sprzezenia.Count > 0) (p.Sprzezenia ??= new()).AddRange(w.Sprzezenia);
    }
}
