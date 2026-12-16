// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Windows.Media;
using Lcs.Model;
using LcsWidzew.UI;

namespace Lcs.EdytorZobrazowania2;

/// <summary>Styl MOR-1 w edytorze – bez różnic wobec pulpitu.</summary>
public sealed class StylRysunkuMor1 : StylRysunku
{
    public StylRysunkuMor1() : base(PulpitStyl.Dla("mor1")) { }

    public override Brush Tor => Pulpit.Grey;
    public override Brush NazwaStacji => Pulpit.BarwaNazwy;
    public override double RozmiarNazwy => Pulpit.RozmiarNazwy;
    public override double RozmiarDyzurnego => Pulpit.RozmiarDyzurnego;
    public override double PrzerwaRozjazdu => 16;
    public override double RozmiarOpisu(string typ) => Pulpit.RozmiarZwrotnicy;
    /// <summary>Nazwa przejazdu środkiem nad rozwidleniem (wzór Blaszki).</summary>
    public override bool OpisPrzejazduOdLewej => false;
    public override Brush BarwaOpisu(string typ) => typ switch
    {
        ObrSymbole.Przejazd => Pulpit.SwLabel,
        ObrSymbole.Semafor or ObrSymbole.Powtarzacz => Pulpit.SigName,
        ObrSymbole.Tarcza or ObrSymbole.Chlebek or ObrSymbole.Pk => Pulpit.TmName,
        _ => Pulpit.Label,
    };
}
