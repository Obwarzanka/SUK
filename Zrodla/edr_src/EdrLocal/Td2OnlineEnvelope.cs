// SUK – symulator LCS
// © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
// Zakaz edycji bez zgody autora.

using System.Collections.Generic;
using System.Runtime.Serialization;

namespace EdrLocal;

[DataContract]
public sealed class Td2OnlineEnvelope
{
	[DataMember(IsRequired = true)]
	public bool success;

	[DataMember]
	public List<Td2OnlineTrain> message;
}
