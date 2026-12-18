// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using Lcs.Model;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Łączenie zobrazowań (prośba właściciela 2026-12-07): „Dołącz zob…” – obrazy innych plików <c>*.zob.json</c> dochodzą do otwartego
/// zobrazowania jako kolejne obrazy (zakładki pulpitu), razem z mapą obiektów gry (posterunki gry, przypięcia – <see cref="ObrMapaGry.Dolacz"/>).
/// „Uruchom pulpit” na pasku – pulpit SUK z całego zobrazowania: SimRail (mapa gry) – zob_do_suk.py i pulpit zdalny, inaczej – układ
/// symulatora z UT (jak „Do symulatora…”) i LcsWidzew z nim.
/// </summary>
public partial class MainWindow
{
    void DolaczZobDialog()
    {
        if (Doc == null) { Message("Dołącz zobrazowanie: najpierw otwórz zobrazowanie, do którego dołączasz"); return; }
        var dlg = new OpenFileDialog
        {
            Title = "Dołącz zobrazowanie – obrazy wybranych plików dojdą jako kolejne obrazy", Multiselect = true,
            Filter = "Zobrazowanie (*.zob.json)|*.zob.json|Wszystkie pliki|*.*",
            InitialDirectory = Doc.Path != null ? Path.GetDirectoryName(Doc.Path) : ProjectsDir(),
        };
        if (dlg.ShowDialog(this) != true) return;
        var bledy = new List<string>();
        foreach (var f in dlg.FileNames)
            if (DolaczZob(f) is string b) bledy.Add($"{Path.GetFileName(f)}: {b}");
        if (bledy.Count > 0 && !NoPrompt) MessageBox.Show(this, string.Join("\n", bledy), "Dołącz zobrazowanie", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    /// <summary>
    /// Obrazy zobrazowania <paramref name="path"/> jako kolejne obrazy otwartego (Ctrl+Z cofa rysunek; mapa gry zapisuje się od razu).
    /// Mapa gry dołączanego – do mapy tego zobrazowania (brak mapy – nowa), zrzuty pulpitu gry (<c>pulpit_*.json</c>) – kopia obok. null – OK.
    /// </summary>
    public string DolaczZob(string path)
    {
        if (Doc == null) return "brak otwartego zobrazowania";
        path = Path.GetFullPath(path);
        if (Doc.Path != null && string.Equals(path, Path.GetFullPath(Doc.Path), StringComparison.OrdinalIgnoreCase))
        { Message("Dołącz zobrazowanie: to samo zobrazowanie – do kopii obrazu służy „Kopiuj obraz”"); return "to samo zobrazowanie"; }
        ObrDocument src; ObrMapaGry mapa;
        try { src = ObrDocument.Load(path); mapa = ObrMapaGry.Wczytaj(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        { Message("Dołącz zobrazowanie: " + ex.Message); return ex.Message; }
        if (src.P.Obrazy.Count == 0) { Message($"Dołącz zobrazowanie: {Path.GetFileName(path)} nie ma obrazów"); return "brak obrazów"; }
        if (ObrStyl.Odmowa($"{Path.GetFileName(path)}", src.P.Styl, Styl) is string odm) { Message("Dołącz zobrazowanie: " + odm); return odm; }
        // mapa gry leży obok pliku zobrazowania – nowe musi być najpierw zapisane
        if (mapa != null && Doc.Path == null && !SaveDoc(false)) { Message("Dołącz zobrazowanie: najpierw zapisz zobrazowanie – mapa gry leży obok pliku"); return "zobrazowanie niezapisane"; }
        CommitName();
        var w = ObrLaczenie.Przygotuj(Doc.P, Doc.UtPath, src);
        Doc.Change($"Dołączenie zobrazowania {Path.GetFileName(path)}", p => ObrLaczenie.Dodaj(p, w));
        var uwagi = new List<string>(w.Uwagi);
        if (mapa != null)
        {
            try
            {
                var cel = MapaGry ?? ObrMapaGry.Utworz(Doc.Path, mapa.Posterunek, mapa.Kod) ?? ObrMapaGry.Wczytaj(Doc.Path);
                uwagi.AddRange(cel.Dolacz(mapa, w.NoweId));
                uwagi.AddRange(KopiujZrzutyPulpitu(Path.GetDirectoryName(path), Path.GetDirectoryName(Doc.Path)));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
            { uwagi.Add("mapa gry nie połączona: " + ex.Message); }
            WczytajGre();
        }
        ShowImage(w.Obrazy[0].Id);
        var post = mapa?.Posterunki is { Count: > 0 } pg ? $" (posterunek gry: {string.Join(", ", pg.Select(p => $"{p.Nazwa} {p.Kod}"))})" : "";
        Message($"Dołączono {Path.GetFileName(path)}{post}: obrazy {string.Join(", ", w.Obrazy.Select(o => $"„{o.Nazwa}”"))}"
                + (uwagi.Count > 0 ? " – uwagi: " + string.Join("; ", uwagi) : "")
                + (MapaGry != null ? ". Zapisz, Przelicz (F5), potem Uruchom pulpit" : ". Zapisz zobrazowanie"));
        return null;
    }

    void PrzeniesZeStyluDialog()
    {
        if (Doc == null) { Message("Przenieś z innego stylu: najpierw otwórz zobrazowanie, do którego przenosisz"); return; }
        var dlg = new OpenFileDialog
        {
            Title = $"Przenieś obraz z innego stylu do {Styl.Nazwa} – wybierz zobrazowanie",
            Filter = "Zobrazowanie (*.zob.json)|*.zob.json|Wszystkie pliki|*.*",
            InitialDirectory = Doc.Path != null ? Path.GetDirectoryName(Doc.Path) : ProjectsDir(),
        };
        if (dlg.ShowDialog(this) != true) return;
        PrzeniesZeStylu(dlg.FileName);
    }

    /// <summary>Punkty do poprawy po ostatnim przeniesieniu z innego stylu (test, komunikat).</summary>
    public List<(int X, int Y, string Powod)> DoPoprawyPoPrzeniesieniu { get; private set; } = new();

    /// <summary>
    /// Obrazy zobrazowania <paramref name="path"/> w innym stylu przeniesione do stylu otwartego (<see cref="ObrPrzestyl"/>): pierwszy na miejsce
    /// bieżącego obrazu, gdy ten jest pusty, pozostałe jako kolejne obrazy. Mapa gry – jak przy „Dołącz zob…” (id elementów zostają).
    /// Ctrl+Z cofa rysunek. null – OK.
    /// </summary>
    public string PrzeniesZeStylu(string path)
    {
        if (Doc == null) return "brak otwartego zobrazowania";
        path = Path.GetFullPath(path);
        ObrDocument src; ObrMapaGry mapa;
        try { src = ObrDocument.Load(path); mapa = ObrMapaGry.Wczytaj(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        { Message("Przenieś z innego stylu: " + ex.Message); return ex.Message; }
        if (ReferenceEquals(src.P.Styl, Styl)) { Message($"Przenieś z innego stylu: {Path.GetFileName(path)} jest już w stylu {Styl.Nazwa} – użyj „Dołącz zob…”"); return "ten sam styl"; }
        var zrodla = src.P.Obrazy.Where(o => o.Wezly.Count > 0 || o.Elementy.Count > 0).ToList();
        if (zrodla.Count == 0) { Message($"Przenieś z innego stylu: {Path.GetFileName(path)} nie ma narysowanych obrazów"); return "brak obrazów"; }
        if (mapa != null && Doc.Path == null && !SaveDoc(false)) { Message("Przenieś z innego stylu: najpierw zapisz zobrazowanie – mapa gry leży obok pliku"); return "zobrazowanie niezapisane"; }
        CommitName();
        bool tenUt = string.Equals(Path.GetFullPath(Doc.UtPath), Path.GetFullPath(src.UtPath), StringComparison.OrdinalIgnoreCase);
        var biez = Obraz;
        bool zastap = biez != null && biez.Wezly.Count == 0 && biez.Odcinki.Count == 0 && biez.Elementy.Count == 0;
        var ids = Doc.P.Obrazy.Select(o => o.Id).ToHashSet(); var nazwy = Doc.P.Obrazy.Select(o => o.Nazwa).ToHashSet();
        var uwagi = new List<string>(); var popr = new List<(int X, int Y, string Powod)>();
        var nowe = new List<ObrObraz>(); var noweId = new Dictionary<string, string>();
        int przyp = 0;
        foreach (var z in zrodla)
        {
            ObrObraz wzor;
            if (zastap && nowe.Count == 0) wzor = biez;
            else
            {
                var baza = string.IsNullOrWhiteSpace(z.Nazwa) ? "Obraz" : z.Nazwa; var nazwa = baza;
                for (int n = 2; nazwy.Contains(nazwa); n++) nazwa = $"{baza} ({n})";
                nazwy.Add(nazwa);
                wzor = new ObrObraz { Styl = Styl, Nazwa = nazwa, Rodzaj = z.Rodzaj };
                while (ids.Contains(wzor.Id)) wzor.Id = ObrId.Nowy();
                ids.Add(wzor.Id);
                wzor.Strefy = Styl.StrefyDomyslne(wzor.Szer, wzor.Wys); wzor.Rzedy = Styl.RzedyDomyslne(wzor.Wys);
            }
            var zr = z;
            var w = ObrPrzestyl.Przenies(z, Styl, wzor, Doc.P.Siatka,
                mapa == null ? null : id => mapa.Gra(zr.Id, ObrMapaGry.Odcinki, id) is string g && g != ObrMapaGry.Bez ? g : null);
            if (!tenUt)
            {
                przyp += w.Obraz.Przypiecia.Count;
                w.Obraz.Przypiecia.Clear();
                foreach (var wz in w.Obraz.Wezly) wz.Poza = null;
                if (w.Obraz.RamkiBs != null) foreach (var r in w.Obraz.RamkiBs) r.Post = null;
            }
            var pref = zrodla.Count > 1 ? $"„{w.Obraz.Nazwa}”: " : "";
            uwagi.AddRange(w.Uwagi.Select(u => pref + u));
            popr.AddRange(w.DoPoprawy);
            nowe.Add(w.Obraz); noweId[z.Id] = w.Obraz.Id;
        }
        if (przyp > 0) uwagi.Add($"inny projekt UT – {przyp} przypięć do UT pominięto; przypnij do UT tego zobrazowania (F8)");
        // przebiegi i bloki dotyczą obiektów UT; sprzężenia po numerze zwrotnicy („nr:”) – niezależne od UT
        var przebiegi = tenUt && src.P.Przebiegi is { Count: > 0 } pz ? pz.Where(p => !(Doc.P.Przebiegi ?? new()).Any(c => c.Klucz == p.Klucz)).ToList() : new();
        if (!tenUt && src.P.Przebiegi is { Count: > 0 } pp) uwagi.Add($"inny projekt UT – {pp.Count} przebiegów pominięto");
        var sprz = (src.P.Sprzezenia ?? new()).Where(s => tenUt || s.A.StartsWith("nr:") && s.B.StartsWith("nr:"))
            .Where(s => !(Doc.P.Sprzezenia ?? new()).Any(c => c.A == s.A || c.B == s.B || c.A == s.B || c.B == s.A)).ToList();
        Doc.Change($"Przeniesienie z {src.P.Styl.Nazwa} ({Path.GetFileName(path)})", p =>
        {
            foreach (var o in nowe)
            {
                int i = p.Obrazy.FindIndex(x => x.Id == o.Id);
                if (i >= 0) p.Obrazy[i] = o; else p.Obrazy.Add(o);
            }
            if (przebiegi.Count > 0) (p.Przebiegi ??= new()).AddRange(przebiegi);
            if (sprz.Count > 0) (p.Sprzezenia ??= new()).AddRange(sprz.Select(s => new ObrSprzezenie { A = s.A, B = s.B, Odwrotne = s.Odwrotne }));
        });
        if (mapa != null)
        {
            try
            {
                var cel = MapaGry ?? ObrMapaGry.Utworz(Doc.Path, mapa.Posterunek, mapa.Kod) ?? ObrMapaGry.Wczytaj(Doc.Path);
                uwagi.AddRange(cel.Dolacz(mapa, noweId));
                // zapamiętane położenia odcinków – już z nowego rysunku
                foreach (var o in nowe) { cel.UstawGeom(o.Id, null); cel.Pamietaj(Doc.P.Obrazy.First(x => x.Id == o.Id)); }
                cel.Zapisz();
                uwagi.AddRange(KopiujZrzutyPulpitu(Path.GetDirectoryName(path), Path.GetDirectoryName(Doc.Path)));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
            { uwagi.Add("mapa gry nie przeniesiona: " + ex.Message); }
            WczytajGre();
        }
        DoPoprawyPoPrzeniesieniu = popr;
        ShowImage(nowe[0].Id);
        var pop = popr.Count > 0 ? $". Do poprawy {popr.Count}: " + string.Join("; ", popr.Take(6).Select(x => $"({x.X}, {x.Y}) {x.Powod}")) + (popr.Count > 6 ? "…" : "") : "";
        Message($"Przeniesiono z {src.P.Styl.Nazwa} do {Styl.Nazwa}: {string.Join(", ", nowe.Select(o => $"„{o.Nazwa}”"))} – " + string.Join("; ", uwagi) + pop
                + ". Sprawdź (F7) i zapisz" + (MapaGry != null ? ", potem Przelicz (F5)" : ""));
        if (!NoPrompt && popr.Count > 0)
            MessageBox.Show(this, "Miejsca do poprawy ręcznie:\n" + string.Join("\n", popr.Select(x => $"({x.X}, {x.Y}) – {x.Powod}")), "Przenieś z innego stylu", MessageBoxButton.OK, MessageBoxImage.Information);
        return null;
    }

    /// <summary>Zrzuty pulpitu gry (<c>pulpit_*.json</c>, z nich zob_do_suk.py bierze obwody torów i rodzaje blokad) z folderu dołączanego zobrazowania – brakujące.</summary>
    static List<string> KopiujZrzutyPulpitu(string z, string doKat)
    {
        var u = new List<string>();
        if (TenSamFolder(z, doKat)) return u;
        int n = 0;
        foreach (var f in Directory.GetFiles(z, "pulpit_*.json"))
        {
            var cel = Path.Combine(doKat, Path.GetFileName(f));
            if (File.Exists(cel)) continue;
            File.Copy(f, cel); n++;
        }
        if (n > 0) u.Add($"zrzuty pulpitu gry skopiowane obok: {n}");
        return u;
    }

    /// <summary>
    /// „Uruchom pulpit” z paska: zobrazowanie SimRail (mapa gry) – <see cref="UruchomPulpit"/> (zob_do_suk.py, pulpit zdalny); inaczej – układ
    /// symulatora z UT i obrazów (jak „Do symulatora…”, Data/projekty) i LcsWidzew z nim. null – OK.
    /// </summary>
    public string UruchomPulpitZEdytora()
    {
        if (Doc == null) { Message("Uruchom pulpit: najpierw otwórz zobrazowanie"); return "brak zobrazowania"; }
        if (MapaGry != null) return UruchomPulpit();
        var path = SimPathFor();
        var uw = ZapiszUklad(path);
        if (uw == null) return "nie zapisano układu";
        var exe = SimExe() ?? ProgramPulpitu();
        if (exe == null) { Message($"Uruchom pulpit: zapisano {Path.GetFileName(path)}, ale nie znaleziono LcsWidzew.exe"); return "brak programu"; }
        if (!BezStartu)
            try { Process.Start(SimStartInfo(exe, path)); }
            catch (System.ComponentModel.Win32Exception ex) { Message("Uruchom pulpit: " + ex.Message); return ex.Message; }
        Message($"Pulpit uruchomiony: {Path.GetFileName(path)} ({Doc.P.Obrazy.Count} obrazów)" + (uw.Count > 0 ? $", uwag {uw.Count}" : ""));
        return null;
    }

    /// <summary>Tekst paska stanu (test).</summary>
    public string StMsgText => stMsg.Text;

    /// <summary>SUK_BEZ_STARTU – „Uruchom pulpit” buduje, ale nie uruchamia LcsWidzew (test).</summary>
    static bool BezStartu => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SUK_BEZ_STARTU"));
}
