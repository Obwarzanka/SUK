// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace EdrLocal;

public interface ISimulatorFeed
{
	string ProviderId { get; }

	Task<List<SimRailServer>> ServersAsync(CancellationToken token);

	Task<SimRailSnapshot> SnapshotAsync(string server, CancellationToken token);
}
