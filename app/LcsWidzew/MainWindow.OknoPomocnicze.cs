// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using LcsWidzew.Sim;

namespace LcsWidzew;

/// <summary>
/// Okna pomocnicze pulpitu: drugi (trzeci…) obraz tego samego obszaru LCS, np. stacja sąsiednia na osobnym monitorze.
/// Okno pomocnicze nie ma własnego komputera zależności ani własnej sesji – rysuje i wydaje polecenia przez sesję okna
/// głównego (<see cref="ILcsSession"/>), więc stan obu okien jest z definicji ten sam (1:1): jeden telegram stanu, jedna
/// kolejka poleceń, jedno zalogowanie. Własne w oknie są tylko: wybrany obraz, zaznaczenie, panel poleceń i jego historia.
/// Polecenie wydaje się w kontekście obrazu okna, z którego wyszło (strona stanowiska ustawiana tuż przed poleceniem).
/// </summary>
public partial class MainWindow
{
    /// <summary>Okno główne – null w oknie głównym.</summary>
    readonly MainWindow glowne;
    /// <summary>Okna pomocnicze otwarte z okna głównego.</summary>
    readonly List<MainWindow> pomocnicze = new();
    /// <summary>Okno, z którego wyszło ostatnie polecenie – tam pojawia się okno potwierdzenia polecenia specjalnego.</summary>
    static MainWindow ostatnieOkno;

    bool PokazujePotwierdzenie => ostatnieOkno == null || !ostatnieOkno.IsLoaded ? glowne == null : ostatnieOkno == this;

    /// <summary>Nowe okno pomocnicze z podanym obrazem (Id strony); z okna pomocniczego – otwiera je okno główne.</summary>
    public void OtworzOkno(string strona)
    {
        if (glowne != null) { glowne.OtworzOkno(strona); return; }
        var w = new MainWindow(this, strona);
        if (ShotPath != null) { w.WindowState = WindowState.Normal; w.Width = ActualWidth > 0 ? ActualWidth : Width; w.Height = ActualHeight > 0 ? ActualHeight : Height; }
        pomocnicze.Add(w);
        w.Show();
    }

    void NoweOkno_Click(object s, RoutedEventArgs e)
    {
        // obraz bieżący, a gdy otwarty jest poglądowy – pierwszy obraz, którego nie ma jeszcze w żadnym oknie
        var zajete = new HashSet<string>(pomocnicze.Concat(glowne?.pomocnicze ?? new()).Append(glowne ?? this).Select(w => w.Panel.Page?.Id).Where(x => x != null));
        var id = Panel.Overview || Panel.Page == null
            ? (station.Pages.FirstOrDefault(p => !zajete.Contains(p.Id)) ?? station.Pages.FirstOrDefault())?.Id
            : station.Pages.FirstOrDefault(p => !zajete.Contains(p.Id))?.Id ?? Panel.Page.Id;
        if (id != null) OtworzOkno(id);
    }

    /// <summary>Menu podręczne zakładki obrazu (prawy przycisk).</summary>
    ContextMenu MenuZakladki(string strona)
    {
        var m = new ContextMenu();
        var mi = new MenuItem { Header = "Otwórz w osobnym oknie", ToolTip = "Ten obraz w nowym oknie pulpitu (np. na drugim monitorze) – ten sam stan, sterowanie z obu okien" };
        mi.Click += (s, e) => OtworzOkno(strona);
        m.Items.Add(mi);
        return m;
    }

    void PomocniczeInit(string strona)
    {
        WindowState = WindowState.Normal; Width = 1400; Height = 860;
        // drugi monitor (pulpit wirtualny szerszy niż ekran główny) – okno tam i zmaksymalizowane; inaczej obok okna głównego
        bool drugi = ShotPath == null && glowne.ShotPath == null && SystemParameters.VirtualScreenWidth > SystemParameters.PrimaryScreenWidth + 100;
        if (drugi)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = SystemParameters.VirtualScreenLeft < 0 ? SystemParameters.VirtualScreenLeft + 40 : SystemParameters.PrimaryScreenWidth + 40;
            Top = SystemParameters.VirtualScreenTop + 40;
        }
        else { WindowStartupLocation = WindowStartupLocation.Manual; Left = glowne.Left + 60 + 30 * glowne.pomocnicze.Count; Top = glowne.Top + 60 + 30 * glowne.pomocnicze.Count; }
        Loaded += (s, e) =>
        {
            if (drugi && glowne.ShotPath == null) WindowState = WindowState.Maximized;
            Podlacz(glowne.ses);
            var i = station.Pages.FindIndex(p => p.Id == strona);
            ShowPage(i >= 0 ? i : 0);
        };
        Activated += (s, e) => UstawKontekstStrony();
    }

    /// <summary>Okno pomocnicze na sesję okna głównego (także po nowym scenariuszu, połączeniu z serwerem, SimRail).</summary>
    void Podlacz(ILcsSession x)
    {
        if (x == null) return;
        var keep = Panel.Page?.Id;
        bool nowa = ses != x;
        Bind(x);
        if (nowa && keep != null) { BuildTabs(); var i = station.Pages.FindIndex(p => p.Id == keep); ShowPage(i >= 0 ? i : 0); }
    }

    void PomocniczeZamkniete()
    {
        timer.Stop();
        glowne.pomocnicze.Remove(this);
        if (ostatnieOkno == this) ostatnieOkno = null;
        confirmWin?.Close();
    }

    /// <summary>Polecenie z tego okna: strona stanowiska = obraz tego okna (rozstrzyga nazwy obiektów i koniec szlaku jak przy jednym oknie).</summary>
    void UstawKontekstStrony()
    {
        if (ses == null) return;
        ostatnieOkno = this;
        if (!Panel.Overview && Panel.Page != null) ses.SetPage(Panel.Page.Id);
    }

    /// <summary>Okna, które zmieniają sesję (instruktor, sieć, SimRail), są tylko w oknie głównym.</summary>
    bool DoGlownego(Action<MainWindow> a)
    {
        if (glowne == null) return false;
        glowne.Activate(); a(glowne);
        return true;
    }

    /// <summary>Tryb zrzutu: obok zrzutu okna głównego zrzuty okien pomocniczych (<c>&lt;zrzut&gt;.okno1.png</c>, …).</summary>
    void ZrzutyOkienPomocniczych()
    {
        for (int k = 0; k < pomocnicze.Count; k++)
        {
            var w = pomocnicze[k];
            w.UpdateTop(); w.RefreshPanel(); w.Panel.FitPage(); w.UpdateLayout();
            Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)w.ActualWidth, (int)w.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(w);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder(); enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            using var f = File.Create(Path.ChangeExtension(ShotPath, null) + $".okno{k + 1}.png"); enc.Save(f);
        }
    }
}
