// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Lcs.Manipulator;

/// <summary>
/// Manipulator rogatek przejazdów obsługiwanych (wzór MONAT MR). Uruchomienie:
///   Manipulator.exe                              – praca (symulacja albo gra przez mod SimRailMost)
///   Manipulator.exe --port 47134                 – inny port stanu przejazdów
///   Manipulator.exe --test wynik.txt [zrzut.png] – test logiki, obsługi i połączenia; ustawień użytkownika nie rusza
/// </summary>
public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        int it = Array.IndexOf(args, "--test");
        if (it >= 0 && it + 1 < args.Length)
        {
            Environment.ExitCode = Test.Uruchom(Path.GetFullPath(args[it + 1]), it + 2 < args.Length ? Path.GetFullPath(args[it + 2]) : null);
            return;
        }
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.DispatcherUnhandledException += (_, e) =>
        {
            try { File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "bledy.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {e.Exception}{Environment.NewLine}"); } catch { }
            e.Handled = true;
            MessageBox.Show("Wystąpił błąd – program działa dalej.\n\n" + e.Exception.Message, "Manipulator", MessageBoxButton.OK, MessageBoxImage.Warning);
        };
        int ip = Array.IndexOf(args, "--port");
        int port = ip >= 0 && ip + 1 < args.Length && int.TryParse(args[ip + 1], out var p) ? p : 47134;
        app.Run(new MainWindow(UstawieniaMr.Wczytaj(), true, port, 47131));
    }

    public static void Zrzut(Window w, string plik)
    {
        var el = (FrameworkElement)w.Content;
        var bmp = new RenderTargetBitmap((int)el.ActualWidth, (int)el.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(el);
        var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp));
        using var f = File.Create(plik); enc.Save(f);
    }
}
