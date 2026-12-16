// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using Lcs.Model;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Stacja SimRail bez skryptów: „Z .ebis…” (nowe zobrazowanie z pliku pulpitu gry – ebis_do_pulpitu.py, pusty_ut.py, pulpit_do_zob.py,
/// potem Przelicz), w zakładce Gra „Buduj pulpit SUK” (zob_do_suk.py → &lt;stacja&gt;_zob.json) i „Uruchom pulpit” (LcsWidzew --simrail).
/// Reguły są w skryptach Pythona (jedno źródło, te same co posterunek.cmd / nowa_stacja.cmd) – edytor tylko je wywołuje.
/// </summary>
public partial class MainWindow
{
    /// <summary>Wynik ostatniego skryptu (wyjście) – dla testu i komunikatów.</summary>
    public string OstatnieWyjscie { get; private set; } = "";

    /// <summary>Zobrazowania z ostatniego „Z .ebis” – po jednym na ekran pliku (pierwsze otwarte) – dla testu.</summary>
    public List<string> OstatnieZEbis { get; private set; } = new();

    /// <summary>Skrypt narzędzi stacji: SUK_NARZEDZIA, potem w górę od programu – tools\simrail, tools\release\pakiet\stacje\narzedzia (repozytorium) albo stacje\narzedzia (paczka).</summary>
    static string SkryptNarzedzia(string nazwa)
    {
        var env = Environment.GetEnvironmentVariable("SUK_NARZEDZIA");
        if (!string.IsNullOrEmpty(env) && File.Exists(Path.Combine(env, nazwa))) return Path.Combine(env, nazwa);
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            foreach (var k in new[] { Path.Combine(d.FullName, "tools", "simrail", nazwa), Path.Combine(d.FullName, "tools", "release", "pakiet", "stacje", "narzedzia", nazwa),
                                      Path.Combine(d.FullName, "stacje", "narzedzia", nazwa) })
                if (File.Exists(k)) return k;
        return null;
    }

    /// <summary>Skrypt Pythona (python, potem py -3). null – OK (wyjście w <see cref="OstatnieWyjscie"/>), inaczej opis błędu.</summary>
    string Python(string skrypt, params string[] args)
    {
        var sciezka = SkryptNarzedzia(skrypt);
        if (sciezka == null) return $"nie znaleziono {skrypt} (tools\\simrail w repozytorium albo stacje\\narzedzia w paczce)";
        OstatnieWyjscie = "";
        foreach (var (exe, pre) in new[] { ("python", (string)null), ("py", "-3") })
        {
            try
            {
                var psi = new ProcessStartInfo(exe)
                    { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = System.Text.Encoding.UTF8, StandardErrorEncoding = System.Text.Encoding.UTF8 };
                if (pre != null) psi.ArgumentList.Add(pre);
                psi.ArgumentList.Add("-I"); psi.ArgumentList.Add(sciezka);
                foreach (var a in args) psi.ArgumentList.Add(a);
                psi.Environment["PYTHONIOENCODING"] = "utf-8";
                using var p = Process.Start(psi);
                var outT = p.StandardOutput.ReadToEndAsync(); var errT = p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(180_000)) { try { p.Kill(); } catch (InvalidOperationException) { } return "przekroczony czas"; }
                OstatnieWyjscie = outT.Result.Trim();
                return p.ExitCode == 0 ? null : (errT.Result.Trim().Split('\n').LastOrDefault()?.Trim() is { Length: > 0 } b ? b : $"kod {p.ExitCode}");
            }
            catch (System.ComponentModel.Win32Exception) { }
        }
        return "brak Pythona 3 (python / py)";
    }

    /// <summary>Katalog danych moda (UserData\SimRailMost): SUK_ZRZUTY, SIMRAIL_DIR, potem biblioteki Steam. null – nie znaleziono.</summary>
    public static string KatalogZrzutow()
    {
        var z = Environment.GetEnvironmentVariable("SUK_ZRZUTY");
        if (!string.IsNullOrEmpty(z) && Directory.Exists(z)) return z;
        var gry = new List<string>();
        if (Environment.GetEnvironmentVariable("SIMRAIL_DIR") is { Length: > 0 } sd) gry.Add(sd);
        try
        {
            if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) is string steam)
            {
                var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                var biblioteki = new List<string> { steam };
                if (File.Exists(vdf))
                    foreach (var l in File.ReadLines(vdf))
                        if (System.Text.RegularExpressions.Regex.Match(l, "\"path\"\\s+\"(.+)\"") is { Success: true } m) biblioteki.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
                gry.AddRange(biblioteki.Select(b => Path.Combine(b, "steamapps", "common", "SimRail")));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
        return gry.Select(g => Path.Combine(g, "UserData", "SimRailMost")).FirstOrDefault(Directory.Exists);
    }

    /// <summary>Pulpit SUK zobrazowania: <c>stacje\X\edytor\X.zob.json</c> → <c>stacje\X\X_zob.json</c>; plik poza „edytor” – obok niego.</summary>
    public static string PulpitDla(string zob)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(zob));
        var nazwa = Path.GetFileName(zob); nazwa = nazwa.EndsWith(".zob.json", StringComparison.OrdinalIgnoreCase) ? nazwa[..^".zob.json".Length] : Path.GetFileNameWithoutExtension(nazwa);
        if (string.Equals(Path.GetFileName(dir), "edytor", StringComparison.OrdinalIgnoreCase)) dir = Path.GetDirectoryName(dir);
        return Path.Combine(dir, nazwa + "_zob.json");
    }

    /// <summary>„Buduj pulpit SUK”: zobrazowanie zapisane, zob_do_suk.py → pulpit SUK (pulpit zdalny SimRail). null – OK.</summary>
    public string BudujPulpit()
    {
        if (MapaGry == null || Doc?.Path == null) return "brak mapy gry";
        if (Doc.Dirty && !SaveDoc(false)) return "zobrazowanie niezapisane";
        var wyj = PulpitDla(Doc.Path);
        var args = new List<string> { Doc.Path, wyj };
        if (KatalogZrzutow() is { } kz) { args.Add("--zrzuty"); args.Add(kz); }
        var blad = Python("zob_do_suk.py", args.ToArray());
        if (blad != null) { Message("Buduj pulpit SUK: " + blad); return blad; }
        var linie = OstatnieWyjscie.Split('\n').Select(l => l.Trim()).ToList();
        var np = linie.FirstOrDefault(l => l.Contains("nieprzypisane:")) ?? "";
        Message($"Pulpit SUK zbudowany: {Path.GetFileName(wyj)}" + (np.Length > 0 ? " – " + np.TrimStart('-', ' ') : ""));
        StanGry = ObrStanGry.Wczytaj(Doc.Path);   // konwerter zapisuje też stan przypięć
        ZnacznikiGry();
        if (graZbudowana) RefreshGra();
        return null;
    }

    /// <summary>
    /// Cały pulpit od nowa: zapis zobrazowania, przypięcia obiektów gry dla wszystkich obrazów (<see cref="PrzeliczGre"/>) i pulpit SUK
    /// (<see cref="BudujPulpit"/>) – obrazy w kolejności zakładek. Zobrazowanie bez mapy gry – „Do symulatora…”.
    /// </summary>
    public string PrzeliczCalyPulpit()
    {
        if (Doc == null) return "brak zobrazowania";
        if (MapaGry == null) { Message("Przelicz cały pulpit: zobrazowanie bez mapy gry SimRail – pulpit z UT buduje „Do symulatora…”"); return "brak mapy gry"; }
        Mouse.OverrideCursor = Cursors.Wait;
        try
        {
            var p = PrzeliczPodzialOdcinkow();   // przypięcia i podział odcinków z topologii gry – wszystkie obrazy
            if (p != null) return p;
            var b = BudujPulpit();
            if (b != null) return b;
            Message($"Cały pulpit przeliczony na nowo: obrazy {string.Join(", ", Doc.P.Obrazy.Select(o => o.Nazwa))}" + $" → {Path.GetFileName(PulpitDla(Doc.Path))}");
            return null;
        }
        finally { Mouse.OverrideCursor = null; }
    }

    /// <summary>LcsWidzew.exe: SUK_PROGRAMY\SUK, potem w górę od programu – programy\SUK (paczka) albo app\LcsWidzew\bin\Release (repozytorium).</summary>
    static string ProgramPulpitu()
    {
        var env = Environment.GetEnvironmentVariable("SUK_PROGRAMY");
        if (!string.IsNullOrEmpty(env) && File.Exists(Path.Combine(env, "SUK", "LcsWidzew.exe"))) return Path.Combine(env, "SUK", "LcsWidzew.exe");
        var tfm = Path.GetFileName(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));   // np. net10.0-windows
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            foreach (var k in new[] { Path.Combine(d.FullName, "SUK", "LcsWidzew.exe"), Path.Combine(d.FullName, "LcsWidzew", "bin", "Release", tfm, "LcsWidzew.exe"),
                                      Path.Combine(d.FullName, "app", "LcsWidzew", "bin", "Release", tfm, "LcsWidzew.exe") })
                if (File.Exists(k)) return k;
        return null;
    }

    /// <summary>„Uruchom pulpit”: buduj, potem LcsWidzew --station &lt;pulpit&gt; --simrail (pulpit zdalny SimRail).</summary>
    public string UruchomPulpit()
    {
        var blad = BudujPulpit();
        if (blad != null) return blad;
        var exe = ProgramPulpitu();
        if (exe == null) { Message("Uruchom pulpit: nie znaleziono LcsWidzew.exe (programy\\SUK w paczce albo app\\LcsWidzew\\bin\\Release w repozytorium)"); return "brak programu"; }
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) };
        psi.ArgumentList.Add("--station"); psi.ArgumentList.Add(PulpitDla(Doc.Path)); psi.ArgumentList.Add("--simrail");
        if (!BezStartu)
            try { Process.Start(psi); }
            catch (System.ComponentModel.Win32Exception ex) { Message("Uruchom pulpit: " + ex.Message); return ex.Message; }
        Message($"Pulpit SUK uruchomiony: {Path.GetFileName(PulpitDla(Doc.Path))} (pulpit zdalny SimRail – okno „SimRail” → połączenie z grą)");
        return null;
    }

    void NowaStacjaZEbisDialog()
    {
        if (!ConfirmDiscard()) return;
        var gra = KatalogZrzutow() is { } kz ? Path.GetFullPath(Path.Combine(kz, "..", "..")) : null;
        var pliki = gra == null ? null : new[] { Path.Combine(gra, "edytor", "pliki"), gra }.FirstOrDefault(Directory.Exists);
        var dlg = new OpenFileDialog { Title = "Plik pulpitu SimRail (.ebis)", Filter = "Pulpit SimRail (*.ebis)|*.ebis|Wszystkie pliki|*.*", InitialDirectory = pliki };
        if (dlg.ShowDialog(this) != true) return;
        NowaStacjaZEbis(dlg.FileName, null);
    }

    /// <summary>
    /// Nowa stacja z pliku .ebis (pulpit komputerowy EBIScreen300): zrzut pulpitu obok zobrazowania, pusty UT, zobrazowanie z mapą obiektów gry,
    /// otwarcie i Przelicz (autoprzypinanie). <paramref name="zob"/> null – pytanie o miejsce. Istniejącego zobrazowania nie nadpisuje –
    /// wersja z gry trafia obok (<c>X_z_gry_nowy.zob.json</c>). Plik z kilkoma ekranami – okno wyboru ekranów do wczytania;
    /// <paramref name="ekranyWybrane"/> – numery ekranów (od 0) bez pytania, null bez okna (NoPrompt) – wszystkie. null – OK.
    /// </summary>
    public string NowaStacjaZEbis(string ebis, string zob, IReadOnlyCollection<int> ekranyWybrane = null)
    {
        var tmp = Path.Combine(Path.GetTempPath(), "suk_ebis_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var blad = Python("ebis_do_pulpitu.py", ebis, tmp);
            if (blad != null) { Message("Z .ebis: " + blad); if (!NoPrompt) MessageBox.Show(this, blad, "Nowa stacja z .ebis"); return blad; }
            var ekrany = OstatnieWyjscie.Split('\n').Select(l => l.Trim().Split('\t')).Where(c => c.Length >= 2).ToList();
            if (ekrany.Count == 0) { Message("Z .ebis: brak pulpitu w pliku"); return "brak pulpitu"; }
            // kilka ekranów w pliku – wybór, które wczytać (bez pytań: wszystkie albo podane w ekranyWybrane)
            if (ekranyWybrane == null && ekrany.Count > 1 && !NoPrompt)
            {
                ekranyWybrane = WybierzEkranyEbis(Path.GetFileName(ebis), ekrany);
                if (ekranyWybrane == null) { Message("Z .ebis: anulowano"); return "anulowano"; }
            }
            if (ekranyWybrane != null)
            {
                ekrany = ekrany.Where((_, i) => ekranyWybrane.Contains(i)).ToList();
                if (ekrany.Count == 0) { Message("Z .ebis: nie wybrano żadnego ekranu"); return "nie wybrano ekranu"; }
            }
            var post = ekrany[0][0];
            if (zob == null)
            {
                var nazwa = NazwaPliku(post); var stacje = KatalogStacji();
                var sd = new SaveFileDialog { Title = $"Zobrazowanie stacji {post} – folder stacji i nazwa", FileName = nazwa + ".zob.json", OverwritePrompt = false,
                                              Filter = "Zobrazowanie (*.zob.json)|*.zob.json", InitialDirectory = stacje ?? ProjectsDir() };
                if (sd.ShowDialog(this) != true) return "anulowano";
                zob = sd.FileName;
                if (stacje != null && TenSamFolder(Path.GetDirectoryName(zob), stacje))
                    zob = Path.Combine(stacje, nazwa, "edytor", Path.GetFileName(zob));
            }
            zob = NazwaZob(zob);
            // kilka ekranów w pliku (np. dwa posterunki jednego pulpitu) – każdy jako osobne zobrazowanie: pierwszy pod wybraną nazwą,
            // następne z nazwy posterunku – w układzie stacje\X\edytor w swoim folderze stacji, inaczej obok pierwszego
            var dir0 = Path.GetDirectoryName(Path.GetFullPath(zob));
            var ukladStacji = string.Equals(Path.GetFileName(dir0), "edytor", StringComparison.OrdinalIgnoreCase) && Path.GetDirectoryName(Path.GetDirectoryName(dir0)) is { } korzen ? korzen : null;
            var uzyte = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var cele = new List<(string Post, string Zrzut, string Zob)>();
            for (int i = 0; i < ekrany.Count; i++)
            {
                var pi = ekrany[i][0];
                string zi = zob;
                if (i > 0)
                {
                    var n = NazwaPliku(pi); if (n.Length == 0) n = "ekran";
                    for (int k = 1; ; k++)
                    {
                        var nk = k == 1 ? n : $"{n}_{k}";
                        zi = ukladStacji != null ? Path.Combine(ukladStacji, nk, "edytor", nk + ".zob.json") : Path.Combine(dir0, nk + ".zob.json");
                        if (!uzyte.Contains(Path.GetFullPath(zi))) break;
                    }
                }
                uzyte.Add(Path.GetFullPath(zi));
                cele.Add((pi, ekrany[i][1], zi));
            }
            var wyniki = new List<string>(); var zapisane = new List<string>(); string uwaga = ""; string zobPierwszy = null;
            foreach (var (pi, plik, zi0) in cele)
            {
                var zi = zi0;
                var dir = Path.GetDirectoryName(Path.GetFullPath(zi)); Directory.CreateDirectory(dir);
                var baza = Path.GetFileName(zi)[..^".zob.json".Length];
                if (File.Exists(zi)) { zi = Path.Combine(dir, baza + "_z_gry_nowy.zob.json"); uwaga += $" Zobrazowanie {baza}.zob.json już było – wersja z gry obok, poprawek nie ruszam."; }
                // zrzut pulpitu obok zobrazowania – zob_do_suk.py szuka go tam (obwody torów, rodzaje blokad liniowych)
                var zrzut = Path.Combine(dir, plik);
                File.Copy(Path.Combine(tmp, plik), zrzut, true);
                var ut = Path.Combine(dir, baza + ".ut.json");
                if (!File.Exists(ut) && (blad = Python("pusty_ut.py", pi, ut)) != null) { Message($"Z .ebis – pusty UT ({pi}): " + blad); return blad; }
                if ((blad = Python("pulpit_do_zob.py", zrzut, zi, Path.GetFileName(ut))) != null) { Message($"Z .ebis – zobrazowanie ({pi}): " + blad); return blad; }
                zapisane.Add(zi);
                if (zobPierwszy == null) { zobPierwszy = zi; continue; }
                // następne ekrany – przypięcia przeliczone od razu (bez otwierania), otwierasz je potem z listy
                var kz = KatalogZrzutow();
                var przelI = kz != null ? Python("zob_do_suk.py", zi, "--tylko-przypiecia", "--zrzuty", kz) : Python("zob_do_suk.py", zi, "--tylko-przypiecia");
                wyniki.Add($"{pi}: {zi}" + (przelI == null ? "" : $" (Przelicz: {przelI})"));
            }
            if (!OpenPath(zobPierwszy)) return "nie można otworzyć";
            var przel = PrzeliczGre();
            Message($"Nowa stacja {post}: {Path.GetFileName(zobPierwszy)}" + (przel == null ? " – przypięcia do gry przeliczone" : $" – Przelicz: {przel}")
                    + (wyniki.Count > 0 ? $". Pozostałe ekrany pliku ({wyniki.Count}) jako osobne zobrazowania: {string.Join("; ", wyniki)}" : "") + "." + uwaga);
            OstatnieZEbis = zapisane;
            if (wyniki.Count > 0 && !NoPrompt)
                MessageBox.Show(this, $"Wczytane ekrany pliku .ebis ({cele.Count}) – każdy zapisany jako osobne zobrazowanie:\n\n{Path.GetFileName(zobPierwszy)} ({post}) – otwarte\n"
                                      + string.Join("\n", wyniki), "Nowa stacja z .ebis");
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message("Z .ebis: " + ex.Message); return ex.Message; }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch (IOException) { } }
    }

    /// <summary>Okno wyboru ekranów pliku .ebis (pola wyboru, domyślnie wszystkie). null – anulowano.</summary>
    List<int> WybierzEkranyEbis(string plik, List<string[]> ekrany)
    {
        var pola = ekrany.Select((e, i) => new System.Windows.Controls.CheckBox
            { Content = e[0] + (e.Length >= 3 ? $"  ({e[2]})" : ""), IsChecked = true, Margin = new Thickness(10, 3, 10, 3) }).ToList();
        var lista = new System.Windows.Controls.StackPanel();
        lista.Children.Add(new System.Windows.Controls.TextBlock { Text = $"Plik {plik} ma {ekrany.Count} ekrany pulpitu. Zaznacz, które wczytać\n(każdy jako osobne zobrazowanie, pierwszy zaznaczony zostanie otwarty):",
                                                                    Margin = new Thickness(10, 10, 10, 6) });
        foreach (var c in pola) lista.Children.Add(c);
        var ok = new System.Windows.Controls.Button { Content = "Wczytaj", IsDefault = true, Width = 90, Margin = new Thickness(4) };
        var anuluj = new System.Windows.Controls.Button { Content = "Anuluj", IsCancel = true, Width = 90, Margin = new Thickness(4) };
        var wszystkie = new System.Windows.Controls.Button { Content = "Wszystkie", Width = 90, Margin = new Thickness(4) };
        var zaden = new System.Windows.Controls.Button { Content = "Żaden", Width = 90, Margin = new Thickness(4) };
        wszystkie.Click += (s, e) => pola.ForEach(c => c.IsChecked = true);
        zaden.Click += (s, e) => pola.ForEach(c => c.IsChecked = false);
        void Odswiez() => ok.IsEnabled = pola.Any(c => c.IsChecked == true);
        foreach (var c in pola) { c.Checked += (s, e) => Odswiez(); c.Unchecked += (s, e) => Odswiez(); }
        lista.Children.Add(new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                                                                    Margin = new Thickness(6, 8, 6, 6), Children = { wszystkie, zaden, ok, anuluj } });
        var win = new Window { Title = "Nowa stacja z .ebis – wybór ekranów", Owner = this, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize,
                               WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = lista };
        ok.Click += (s, e) => win.DialogResult = true;
        return win.ShowDialog() == true ? pola.Select((c, i) => (c, i)).Where(t => t.c.IsChecked == true).Select(t => t.i).ToList() : null;
    }

    /// <summary>Folder stacji paczki (<c>stacje</c> obok <c>programy</c>, z <c>ustawienia.cmd</c>) – w górę od programu; null – brak (repozytorium).</summary>
    public static string KatalogStacji()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "stacje", "ustawienia.cmd"))) return Path.Combine(d.FullName, "stacje");
        return null;
    }

    void NowaPustaStacjaDialog()
    {
        if (!ConfirmDiscard()) return;
        var post = Zapytaj("Nazwa posterunku w grze (SimRail) – jak w grze, np. Będzin", "");
        if (string.IsNullOrWhiteSpace(post)) return;
        var kod = Zapytaj("Kod posterunku SUK (np. B, LW)", "");
        if (string.IsNullOrWhiteSpace(kod)) return;
        var styl = WybierzStyl();
        if (styl == null) return;
        var nazwa = NazwaPliku(post);
        var stacje = KatalogStacji();
        var sd = new SaveFileDialog { Title = $"Puste zobrazowanie stacji {post} – folder i nazwa", FileName = nazwa + ".zob.json", OverwritePrompt = false,
                                      Filter = "Zobrazowanie (*.zob.json)|*.zob.json", InitialDirectory = stacje ?? ProjectsDir() };
        if (sd.ShowDialog(this) != true) return;
        var zob = sd.FileName;
        // zapis wprost w folderze stacje → stacje\<nazwa>\edytor\<nazwa>.zob.json (jak nowa_stacja.cmd)
        if (stacje != null && TenSamFolder(Path.GetDirectoryName(zob), stacje))
            zob = Path.Combine(stacje, nazwa, "edytor", Path.GetFileName(zob));
        NowaPustaStacja(zob, post, kod, styl);
    }

    static bool TenSamFolder(string a, string b) =>
        string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)), StringComparison.OrdinalIgnoreCase);

    static string NazwaPliku(string post) => new string(post.Trim().Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray()).Trim('_');

    /// <summary>
    /// Puste zobrazowanie stacji SimRail (bez pliku .ebis): pusty UT (jak pusty_ut.py), zobrazowanie z jednym obrazem i pusta mapa obiektów gry
    /// (posterunek, kod). Rysujesz od zera, ID gry wpisujesz w zakładce Gra / Właściwościach. Istniejącego zobrazowania nie nadpisuje. null – OK.
    /// </summary>
    /// <param name="styl">styl zobrazowania; null – styl nowego zobrazowania (EbiScreen)</param>
    public string NowaPustaStacja(string zob, string posterunek, string kod, ObrStyl styl = null)
    {
        zob = NazwaZob(zob);
        if (File.Exists(zob)) { var m = $"Zobrazowanie {Path.GetFileName(zob)} już jest – otwórz je (Otwórz…) albo wybierz inną nazwę."; Message(m); if (!NoPrompt) MessageBox.Show(this, m, "Pusta stacja SimRail"); return "już jest"; }
        try
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(zob)); Directory.CreateDirectory(dir);
            var ut = Path.Combine(dir, Path.GetFileName(zob)[..^".zob.json".Length] + ".ut.json");
            if (!File.Exists(ut))
            {
                var pusty = new System.Text.Json.Nodes.JsonObject
                {
                    ["version"] = 1, ["name"] = posterunek.Trim(), ["crs"] = "EPSG:2180", ["drawingScale"] = 2000,
                    ["notes"] = $"Pusty projekt UT stacji {posterunek.Trim()} do zobrazowania SimRail – geometrię torów (PUWG 1992) zbuduj w Edytorze UT, potem „Przypnij do UT” w edytorze zobrazowania.",
                };
                foreach (var k in new[] { "backgrounds", "tracks", "turnouts", "crossings", "devices", "sections", "platforms", "levelCrossings", "kmPoints", "posts", "lines" })
                    pusty[k] = new System.Text.Json.Nodes.JsonArray();
                File.WriteAllText(ut, pusty.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
            }
            SetDoc(ObrDocument.New(ut, styl));
            if (!SaveDoc(false, zob)) return "nie zapisano";
            if (!UtworzMapeGry(posterunek.Trim(), kod.Trim())) return "brak mapy gry";
            Side.SelectedItem = TabGra;
            Message($"Puste zobrazowanie stacji {posterunek.Trim()} ({kod.Trim().ToUpperInvariant()}): {zob} – rysuj tory (T) i symbole, ID gry w zakładce Gra; potem „Buduj pulpit SUK”.");
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException) { Message("Pusta stacja: " + ex.Message); return ex.Message; }
    }
}
