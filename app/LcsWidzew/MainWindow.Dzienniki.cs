// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace LcsWidzew;

/// <summary>
/// Pokazywanie i chowanie tabel ZDARZENIA / ALARMY przyciskami na górnym pasku (jak przyciski ZDARZENIA / ALARMY przy logo ISDR,
/// Zrodla/ISDR_zdjecia.md § 3). Komunikaty (ZDARZENIA) są prezentowane na życzenie dyżurnego (Ie-104 § 7 ust. 12). Schowana lista alarmów
/// nie wyłącza alarmów: dźwięk trwa (§ 7 ust. 6), a przycisk ALARMY miga na czerwono z liczbą niepotwierdzonych. Linia „Polecenie>”
/// (polecenia wpisywane ręcznie) i panel „Polecenia / Historia” zostają zawsze. Stan zapamiętywany w %LOCALAPPDATA%\SUK\pulpit_dzienniki.txt.
/// </summary>
public partial class MainWindow
{
    bool widacZdarzenia = true, widacAlarmy = true;
    GridLength wysZdarzen = new(170), wysAlarmow = new(112);
    static string PlikDziennikow => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SUK", "pulpit_dzienniki.txt");

    static readonly Brush PrzyciskTlo = Zamroz(Color.FromRgb(0x14, 0x1e, 0x38)), PrzyciskRamka = Zamroz(Color.FromRgb(0x8a, 0x9c, 0xc4)),
        ZdarzeniaWl = Zamroz(Color.FromRgb(0x24, 0x48, 0xb0)), AlarmyWl = Zamroz(Color.FromRgb(0xc0, 0x20, 0x26)), AlarmMiga = Zamroz(Color.FromRgb(0xff, 0x20, 0x20));
    static Brush Zamroz(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

    void Dzienniki_Init()
    {
        foreach (var b in new[] { BtnZdarzenia, BtnAlarmy })
        {
            b.Foreground = Brushes.White; b.BorderBrush = PrzyciskRamka; b.FontWeight = FontWeights.SemiBold; b.MinWidth = 92; b.Padding = new Thickness(10, 2, 10, 2);
        }
        // tryb zrzutu – zawsze obie tabele (wynik niezależny od ustawień użytkownika); „#dzienniki=…” zmienia
        if (ShotPath == null)
            try
            {
                if (File.Exists(PlikDziennikow))
                    foreach (var cz in File.ReadAllText(PlikDziennikow).Split(';', '\n'))
                    {
                        var kv = cz.Split('='); if (kv.Length != 2) continue;
                        var k = kv[0].Trim(); var v = kv[1].Trim();
                        if (k == "zdarzenia") widacZdarzenia = v != "0";
                        if (k == "alarmy") widacAlarmy = v != "0";
                        if (k == "wysZdarzen" && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var h1) && h1 >= 60) wysZdarzen = new GridLength(h1);
                        if (k == "wysAlarmow" && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var h2) && h2 >= 40) wysAlarmow = new GridLength(h2);
                    }
            }
            catch { }
        UstawDzienniki(widacZdarzenia, widacAlarmy, false);
    }

    void ZdarzeniaPrzelacz_Click(object s, RoutedEventArgs e) => UstawDzienniki(!widacZdarzenia, widacAlarmy, true);
    void AlarmyPrzelacz_Click(object s, RoutedEventArgs e) => UstawDzienniki(widacZdarzenia, !widacAlarmy, true);

    /// <summary>Pokazanie / schowanie tabel; wysokość tabeli (także po przeciągnięciu dzielnika) wraca po ponownym pokazaniu.</summary>
    public void UstawDzienniki(bool zdarzeniaWidoczne, bool alarmyWidoczne, bool zapisz)
    {
        if (mor != null) { mor.Pokaz(alarmyWidoczne); return; }   // MOR-1: jedno okno, zawsze widoczne (MainWindow.Obudowa.cs)
        var rd = Korzen.RowDefinitions;
        if (widacZdarzenia && rd[3].Height.Value > 0 && rd[4].ActualHeight >= 60) wysZdarzen = new GridLength(rd[4].ActualHeight);
        widacZdarzenia = zdarzeniaWidoczne; widacAlarmy = alarmyWidoczne;
        rd[3].Height = new GridLength(widacZdarzenia ? 5 : 0);
        rd[4].Height = widacZdarzenia ? wysZdarzen : new GridLength(0);
        rd[5].Height = widacAlarmy ? wysAlarmow : new GridLength(0);
        DzielnikDziennikow.Visibility = widacZdarzenia ? Visibility.Visible : Visibility.Collapsed;
        HostZdarzenia.Visibility = widacZdarzenia ? Visibility.Visible : Visibility.Collapsed;
        HostAlarmy.Visibility = widacAlarmy ? Visibility.Visible : Visibility.Collapsed;
        if (widacZdarzenia) zdarzenia?.Przelicz();
        if (widacAlarmy) alarmy?.Przelicz();
        PrzyciskiDziennikow(ses?.Alarms.Count(a => !a.Ack) ?? 0);
        Dispatcher.BeginInvoke(() => Panel.OdswiezWidok(), System.Windows.Threading.DispatcherPriority.Loaded);   // obraz stacji na zwolnionym miejscu
        if (!zapisz) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PlikDziennikow)!);
            File.WriteAllText(PlikDziennikow, string.Format(CultureInfo.InvariantCulture, "zdarzenia={0};alarmy={1};wysZdarzen={2:0};wysAlarmow={3:0}",
                widacZdarzenia ? 1 : 0, widacAlarmy ? 1 : 0, wysZdarzen.Value, wysAlarmow.Value));
        }
        catch { }
        Hint.Text = $"ZDARZENIA {(widacZdarzenia ? "pokazane" : "schowane")}, ALARMY {(widacAlarmy ? "pokazane" : "schowane")} – przyciski na górnym pasku";
    }

    /// <summary>Wygląd przycisków: pokazana tabela – barwa etykiety tabeli (niebieska / czerwona), schowana – ciemna; schowane alarmy z niepotwierdzonym – miga.</summary>
    void PrzyciskiDziennikow(int niepotwierdzone)
    {
        if (BtnZdarzenia == null) return;
        BtnZdarzenia.Background = widacZdarzenia ? ZdarzeniaWl : PrzyciskTlo;
        bool miga = !widacAlarmy && niepotwierdzone > 0;
        BtnAlarmy.Background = widacAlarmy ? AlarmyWl : miga && (Environment.TickCount64 / 500) % 2 == 0 ? AlarmMiga : PrzyciskTlo;
        var tekst = miga ? $"ALARMY ({niepotwierdzone})" : "ALARMY";
        if ((string)BtnAlarmy.Content != tekst) BtnAlarmy.Content = tekst;
    }

    /// <summary>Tryb zrzutu: „#dzienniki=ZA” – litery widocznych tabel (Z – ZDARZENIA, A – ALARMY), „#dzienniki=-” – obie schowane.</summary>
    void DziennikiZrzut(string arg) => UstawDzienniki(arg.Contains('Z'), arg.Contains('A'), false);
}
