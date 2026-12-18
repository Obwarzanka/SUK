// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Windows;

namespace Lcs.EdytorZobrazowania2;

/// <summary>
/// Nowy edytor zobrazowania (obrazy pulpitu EbiScreen wg Ie-104, PLAN_EDYTOR_ZOBRAZOWANIA_V2.md): najpierw rysunek, potem przypięcie do UT.
/// Uruchomienie:
///   EdytorZobrazowania2.exe [plik.zob.json | plik.ut.json]
///   EdytorZobrazowania2.exe --test wynik.txt [zrzut.png]   – test automatyczny (operacje jak użytkownik), zrzut okna
///   EdytorZobrazowania2.exe --shot zrzut.png plik.zob.json  – sam zrzut okna z całym obrazem
///   EdytorZobrazowania2.exe --przelicz wynik.txt plik.zob.json – bez okna: Przelicz, przyjęcie podziałów we wszystkich obrazach, pulpit SUK
///   EdytorZobrazowania2.exe --dolacz wynik.txt cel.zob.json dolaczany.zob.json [...] – bez okna: Dołącz zob…, zapis, Przelicz cały pulpit
/// </summary>
public static class Program
{
    public static readonly string ErrorLog = Path.Combine(AppContext.BaseDirectory, "bledy.log");

    [STAThread]
    public static void Main(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.DispatcherUnhandledException += (s, e) =>
        {
            try { File.AppendAllText(ErrorLog, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {e.Exception}{Environment.NewLine}"); } catch { }
            e.Handled = true;
            if (Test.Running) { Test.Fail(e.Exception); return; }
            MessageBox.Show("Wystąpił błąd – operacja została przerwana, edytor działa dalej.\n\n" + e.Exception.Message, "Błąd", MessageBoxButton.OK, MessageBoxImage.Warning);
        };
        MainWindow w;
        if (args.Length > 1 && args[0] == "--test")
        {
            w = new MainWindow(null) { NoPrompt = true };
            Test.Start(w, args[1], args.Length > 2 ? args[2] : null);
        }
        else if (args.Length > 2 && args[0] == "--shot")
        {
            w = new MainWindow(args[2]) { NoPrompt = true };
            Test.Shot(w, args[1]);
        }
        else if (args.Length > 2 && args[0] == "--png")
        {
            // obraz jak na pulpicie (eksport „PNG…”) bez okna na ekranie: --png wynik.png plik.zob.json [skala]
            w = new MainWindow(args[2]) { NoPrompt = true };
            double k = args.Length > 3 && double.TryParse(args[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var kk) ? kk : 1;
            Test.OffScreenPublic(w);
            w.ContentRendered += (s, e) => w.Dispatcher.BeginInvoke(() => { w.SavePng(args[1], k); Application.Current.Shutdown(); }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
        else if (args.Length > 2 && args[0] == "--przelicz")
        {
            // bez okna: przypięcia i podziały z topologii gry we wszystkich obrazach, zapis, pulpit SUK: --przelicz wynik.txt plik.zob.json
            w = new MainWindow(args[2]) { NoPrompt = true };
            Test.OffScreenPublic(w);
            w.ContentRendered += (s, e) => w.Dispatcher.BeginInvoke(() =>
            {
                string wynik;
                try { wynik = w.PrzeliczCalyPulpit() ?? "OK"; } catch (Exception ex) { wynik = "błąd: " + ex; }
                File.WriteAllText(args[1], $"{wynik}\n{w.LastMessage}\n{w.OstatnieWyjscie}");
                Application.Current.Shutdown();
            }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
        else if (args.Length > 3 && args[0] == "--dolacz")
        {
            // bez okna: Dołącz zob… (obrazy i mapa gry innych plików), zapis, Przelicz cały pulpit: --dolacz wynik.txt cel.zob.json dolaczany.zob.json [...]
            w = new MainWindow(args[2]) { NoPrompt = true };
            Test.OffScreenPublic(w);
            w.ContentRendered += (s, e) => w.Dispatcher.BeginInvoke(() =>
            {
                var log = new List<string>();
                try
                {
                    foreach (var f in args.Skip(3)) log.Add($"{Path.GetFileName(f)}: {w.DolaczZob(f) ?? "dołączono"} – {w.LastMessage}");
                    log.Add(w.SaveDoc(false) ? "zapisano" : "błąd zapisu");
                    log.Add(w.PrzeliczCalyPulpit() ?? "OK");
                }
                catch (Exception ex) { log.Add("błąd: " + ex); }
                File.WriteAllText(args[1], $"{string.Join("\n", log)}\n{w.LastMessage}\n{w.OstatnieWyjscie}");
                Application.Current.Shutdown();
            }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
        else if (args.Length > 3 && args[0] == "--przenies")
        {
            // bez okna: Z innego stylu… (obraz innego stylu do otwartego zobrazowania), zapis: --przenies wynik.txt cel.zob.json zrodlo.zob.json
            w = new MainWindow(args[2]) { NoPrompt = true };
            Test.OffScreenPublic(w);
            w.ContentRendered += (s, e) => w.Dispatcher.BeginInvoke(() =>
            {
                var log = new List<string>();
                try
                {
                    log.Add(w.PrzeniesZeStylu(args[3]) ?? "przeniesiono");
                    log.Add(w.LastMessage);
                    log.Add(w.SaveDoc(false) ? "zapisano" : "błąd zapisu");
                }
                catch (Exception ex) { log.Add("błąd: " + ex); }
                File.WriteAllText(args[1], string.Join("\n", log));
                Application.Current.Shutdown();
            }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
        else w = new MainWindow(args.Length > 0 ? args[0] : null);
        app.Run(w);
    }
}
