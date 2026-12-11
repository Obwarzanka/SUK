using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using Lcs.Jzh;

namespace Lcs.EdytorJzh;

/// <summary>
/// Edytor zobrazowania pulpitu JZH-111 (IZH-111).
///   EdytorJZH.exe [plik.jzh.json]               – edytor
///   EdytorJZH.exe --test wynik.txt [zrzut.png]   – test edytora (operacje jak użytkownik) i zrzut okna
/// </summary>
public static class Program
{
    public static readonly string ErrorLog = Path.Combine(AppContext.BaseDirectory, "bledy.log");
    static string StacjaTestowa => Path.Combine(AppContext.BaseDirectory, "Testy", "stacja_testowa.jzh.json");

    [STAThread]
    public static void Main(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        bool test = args.Length > 1 && args[0] == "--test";
        app.DispatcherUnhandledException += (s, e) =>
        {
            try { File.AppendAllText(ErrorLog, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {e.Exception}{Environment.NewLine}"); } catch { }
            e.Handled = true;
            if (test) { File.WriteAllText(args[1], "BŁĄD  wyjątek: " + e.Exception + Environment.NewLine + "błędów: 1" + Environment.NewLine); app.Shutdown(); return; }
            MessageBox.Show("Wystąpił błąd – operacja przerwana, edytor działa dalej.\n\n" + e.Exception.Message, "Edytor JZH-111", MessageBoxButton.OK, MessageBoxImage.Warning);
        };
        if (test)
        {
            Test(app, args[1], args.Length > 2 ? args[2] : null);
            return;
        }
        app.Run(new EdytorOkno(args.Length > 0 ? args[0] : null));
    }

    static void Test(Application app, string wynik, string zrzut)
    {
        var linie = new List<string>();
        int bledy = 0;
        void Spr(bool w, string opis)
        {
            linie.Add((w ? "OK    " : "BŁĄD  ") + opis);
            if (!w) bledy++;
        }

        var w = new EdytorOkno(StacjaTestowa)
        {
            BezPytan = true, WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = 0, ShowActivated = false, ShowInTaskbar = false
        };
        w.ContentRendered += (s, e) => w.Dispatcher.BeginInvoke(() =>
        {
            try
            {
                var spr = w.Sprawdz(false);
                Spr(!spr.Any(t => t.StartsWith("błąd")), $"stacja testowa: kontrola bez błędów ({spr.Count} wierszy)");
                int n0 = w.P.Kostki.Count;

                // wstawianie torów w pustym miejscu, dziedziczenie odcinka, zwrotnica z numerem
                Spr(w.WybierzPalete("Tor poziomy"), "paleta: tor poziomy");
                w.Klik((20, 9), true);
                w.Klik((21, 9), false);
                Spr(w.P.Kostki.Count == n0 + 2, "dwa tory wstawione");
                w.P.At(20, 9).Odcinek = "T";
                w.WybierzPalete("Zwrotnica ostrze ←, minus /");
                w.Klik((22, 9), true);
                var zw = w.P.At(22, 9);
                Spr(zw?.Typ == TypKostki.Zwrotnica && zw.Nazwa == "4", $"zwrotnica wstawiona z kolejnym numerem ({zw?.Nazwa})");
                Spr(zw?.Odcinek == null, "zwrotnica bez odcinka sąsiada (sąsiad 21,9 bez odcinka)");

                // obrót i cofnij
                w.Zaznacz(zw);
                w.Przeksztalc(Kierunki.Obrot);
                Spr(w.P.At(22, 9).Wsp == Kier.S, "obrót zwrotnicy o 90° (ostrze W → S)");
                w.Cofnij();
                Spr(w.P.At(22, 9).Wsp == Kier.W, "cofnij obrót");
                w.Ponow();
                Spr(w.P.At(22, 9).Wsp == Kier.S, "ponów obrót");

                // gumka i cofnij
                w.WybierzPalete("Gumka");
                w.Klik((20, 9), true);
                Spr(w.P.At(20, 9) == null, "gumka usuwa kostkę");
                w.Cofnij();
                Spr(w.P.At(20, 9)?.Odcinek == "T", "cofnij gumkę");

                // kontrola wykrywa wolne końce
                var bl = w.Sprawdz(false).Count(t => t.StartsWith("błąd"));
                Spr(bl > 0, $"kontrola wykrywa niepołączone tory ({bl} błędów)");

                // zapis i odczyt
                var tmp = Path.Combine(Path.GetTempPath(), "edytor_jzh_test.jzh.json");
                Spr(w.Zapisz(false, tmp), "zapis do pliku");
                var json = w.P.DoJson();
                Spr(JzhProjekt.Wczytaj(tmp).DoJson() == json, "odczyt zapisanego pliku bez zmian");
                File.Delete(tmp);

                // powrót do stacji testowej do zrzutu
                while (w.P.Kostki.Count != n0) w.Cofnij();
                Spr(!w.Sprawdz(false).Any(t => t.StartsWith("błąd")), "cofnięcie wszystkich zmian – stacja jak na początku");
                w.WybierzPalete("Zwrotnica ostrze ←, minus /");
                w.Zaznacz(w.P.At(4, 6));
            }
            catch (Exception ex) { Spr(false, "wyjątek: " + ex); }

            linie.Add($"zrzut: {(zrzut ?? "—")}");
            linie.Add($"błędów: {bledy}");
            File.WriteAllText(wynik, string.Join(Environment.NewLine, linie) + Environment.NewLine, Encoding.UTF8);
            w.Dispatcher.BeginInvoke(() =>
            {
                if (zrzut != null) Plotno.ZrzutOkna(w, zrzut);
                app.Shutdown();
            }, DispatcherPriority.ApplicationIdle);
        }, DispatcherPriority.ApplicationIdle);
        app.Run(w);
    }
}
