// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Threading;
using System.Threading.Tasks;

namespace EdrLocal;

public interface IAccidentCounterFeed
{
	Task<AccidentCounterReading> FetchAsync(string simulator, CancellationToken token);
}
