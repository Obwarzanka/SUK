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
