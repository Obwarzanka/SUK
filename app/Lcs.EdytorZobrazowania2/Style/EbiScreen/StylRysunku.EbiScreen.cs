// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Windows.Media;
using Lcs.Model;
using LcsWidzew.UI;

namespace Lcs.EdytorZobrazowania2;

/// <summary>Styl EbiScreen w edytorze – dotychczasowy wygląd.</summary>
public sealed class StylRysunkuEbiScreen : StylRysunku
{
    public StylRysunkuEbiScreen() : base(PulpitStyl.Dla(null)) { }
    static Brush B(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }

    public override Brush Tor { get; } = B(0x9a, 0x9a, 0x9a);
    public override Brush NazwaStacji { get; } = B(0xe8, 0xe8, 0xe8);
    public override double RozmiarNazwy => 19;
    public override double RozmiarDyzurnego => 9.5;
    /// <summary>Jak na pulpicie (PanelView: 9 j., ROZWOJ.md § 2a).</summary>
    public override double PrzerwaRozjazdu => 9;

    public override double RozmiarOpisu(string typ) => typ switch
    {
        ObrSymbole.Semafor or ObrSymbole.Tarcza or ObrSymbole.Peron or ObrSymbole.Napis => 10,
        ObrSymbole.Zwrotnica or ObrSymbole.NumerToru => 9.5,
        ObrSymbole.OpisOdcinka or ObrSymbole.Wykolejnica => 9,
        _ => 8,
    };

    public override bool OpisPrzejazduOdLewej => true;
    public override Brush BarwaOpisu(string typ) => typ switch
    {
        ObrSymbole.Semafor or ObrSymbole.Powtarzacz => Pulpit.SigName,
        ObrSymbole.Tarcza => Pulpit.TmName,
        ObrSymbole.Zwrotnica => Pulpit.White,
        ObrSymbole.Przejazd => Pulpit.CrossPink,
        ObrSymbole.Peron => Pulpit.Label,
        ObrSymbole.Napis => Pulpit.Grey,
        ObrSymbole.Chlebek => Pulpit.TmName,
        _ => Pulpit.SwLabel,
    };
}
