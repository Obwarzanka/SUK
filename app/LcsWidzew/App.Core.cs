// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.IO;
using Lcs.Logi;
using LcsWidzew.Sim;

namespace LcsWidzew;

public partial class App
{
    /// <summary>Adapter pulpitu: ścieżki i provider logów pozostają poza neutralnym silnikiem.</summary>
    internal static SimulatorOptions CreateSimulatorOptions()
    {
        KatalogZdarzen.Zarejestruj(new DefinicjaZdarzenia(CoreLogging.EventId, CoreLogging.EventCode,
            KontraktLogu.Strumien.Domenowy, CoreLogging.PolaZdarzeniaRejestratora.ToArray()));
        foreach (var (id, kod, pola) in MapaWlasnosciLog.Definicje)
            KatalogZdarzen.Zarejestruj(new DefinicjaZdarzenia(id, kod, KontraktLogu.Strumien.Diagnostyka, pola));
        foreach (var (id, kod, pola) in WejscieCykluLog.Definicje)
            KatalogZdarzen.Zarejestruj(new DefinicjaZdarzenia(id, kod, KontraktLogu.Strumien.Diagnostyka, pola));
        foreach (var (id, kod, pola) in PlanWyjsciaLog.Definicje)
            KatalogZdarzen.Zarejestruj(new DefinicjaZdarzenia(id, kod, KontraktLogu.Strumien.Diagnostyka, pola));
        foreach (var (id, kod, pola) in GraniceLog.Definicje)
            KatalogZdarzen.Zarejestruj(new DefinicjaZdarzenia(id, kod, KontraktLogu.Strumien.Diagnostyka, pola));
        return new SimulatorOptions
        {
            DataDirectory = Path.GetDirectoryName(Path.GetFullPath(StationPath)),
            RejestratorLogger = Diagnostyka.Modul(CoreLogging.Modul, CoreLogging.Wersja),
            MapaWlasnosciLogger = Diagnostyka.Modul(MapaWlasnosciLog.Modul, MapaWlasnosciLog.Wersja),
            WejscieCykluLogger = Diagnostyka.Modul(WejscieCykluLog.Modul, WejscieCykluLog.Wersja),
            PlanWyjsciaLogger = Diagnostyka.Modul(PlanWyjsciaLog.Modul, PlanWyjsciaLog.Wersja),
            GraniceLogger = Diagnostyka.Modul(GraniceLog.Modul, GraniceLog.Wersja),
        };
    }
}
