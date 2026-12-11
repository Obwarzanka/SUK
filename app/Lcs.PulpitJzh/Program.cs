using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using Lcs.Jzh;

namespace Lcs.PulpitJzh;

/// <summary>
/// Pulpit JZH-111 (IZH-111) – uruchamianie zobrazowania z EdytorJZH.
///   PulpitJZH.exe [plik.jzh.json]               – pulpit (bez pliku: stacja testowa)
///   PulpitJZH.exe --test wynik.txt [zrzut.png]   – test logiki na stacji testowej i zrzut okna pulpitu
/// </summary>
public static class Program
{
    public static readonly string ErrorLog = Path.Combine(AppContext.BaseDirectory, "bledy.log");
    public static string StacjaTestowa => Path.Combine(AppContext.BaseDirectory, "Testy", "stacja_testowa.jzh.json");

    [STAThread]
    public static void Main(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.DispatcherUnhandledException += (s, e) =>
        {
            try { File.AppendAllText(ErrorLog, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {e.Exception}{Environment.NewLine}"); } catch { }
            e.Handled = true;
            MessageBox.Show("Wystąpił błąd – operacja przerwana, pulpit działa dalej.\n\n" + e.Exception.Message, "Pulpit JZH-111", MessageBoxButton.OK, MessageBoxImage.Warning);
        };

        if (args.Length > 1 && args[0] == "--test")
        {
            Test(app, args[1], args.Length > 2 ? args[2] : null);
            return;
        }

        string plik = args.Length > 0 ? args[0] : StacjaTestowa;
        JzhProjekt p;
        try { p = JzhProjekt.Wczytaj(plik); }
        catch (Exception ex)
        {
            MessageBox.Show($"Nie można wczytać {plik}:\n{ex.Message}", "Pulpit JZH-111");
            p = new JzhProjekt();
            plik = null;
        }
        app.Run(new PulpitOkno(p, plik));
    }

    static void Test(Application app, string wynik, string zrzut)
    {
        var linie = new List<string>();
        int bledy = 0;
        try
        {
            var p = JzhProjekt.Wczytaj(StacjaTestowa);
            var w = TestLogiki.Uruchom(p);
            bledy = int.Parse(w[^1].Split(':')[1].Trim());
            linie.AddRange(w.Take(w.Count - 1));

            // zapis i odczyt pliku bez zmian
            var json = p.DoJson();
            bool rt = JzhProjekt.ZJson(json).DoJson() == json;
            linie.Add((rt ? "OK    " : "BŁĄD  ") + "zapis / odczyt *.jzh.json bez zmian");
            if (!rt) bledy++;
        }
        catch (Exception ex)
        {
            linie.Add("BŁĄD  wyjątek: " + ex);
            bledy++;
        }

        // zrzut okna: przebieg wjazdowy A – G w trakcie przejazdu, manewr Tm2 – K3 nastawiany, zwrotnica 2 rozpruta
        var okno = new PulpitOkno(JzhProjekt.Wczytaj(StacjaTestowa), StacjaTestowa)
        {
            BezZegara = true, WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = 0, ShowActivated = false, ShowInTaskbar = false
        };
        var z = okno.Z;
        void Czas(double s) { for (double t = 0; t < s; t += 0.1) z.Tick(0.1); }
        z.Wykonaj("P", z.Obiekt("A"), z.Obiekt("G"));
        Czas(5);
        z.PociagPrzed(z.Obiekt("A"));
        Czas(6);
        z.Wykonaj("P", z.Obiekt("H"), z.Obiekt("SzE"));
        Czas(1);
        z.Wykonaj("STOP", z.Obiekt("E"));
        z.Wykonaj("M", z.Obiekt("Tm2"), z.Obiekt("K3"));
        z.Wykonaj("Sz", z.Obiekt("B"));
        z.UstawZarowke(z.Sygnalizatory[z.Obiekt("D")], true);
        okno.Adres(z.Obiekt("3"));
        okno.Odswiez();
        okno.ContentRendered += (s, e) => okno.Dispatcher.BeginInvoke(() =>
        {
            linie.Add($"zrzut: {(zrzut ?? "—")}");
            linie.Add($"błędów: {bledy}");
            File.WriteAllText(wynik, string.Join(Environment.NewLine, linie) + Environment.NewLine, Encoding.UTF8);
            if (zrzut != null)
            {
                Plotno.ZrzutOkna(okno, zrzut);
                okno.Pl.ZapiszPng(Path.ChangeExtension(zrzut, null) + "_pulpit.png");
            }
            app.Shutdown();
        }, DispatcherPriority.ApplicationIdle);
        app.Run(okno);
    }
}
