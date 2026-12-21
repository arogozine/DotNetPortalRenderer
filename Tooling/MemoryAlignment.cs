using System.Numerics;
using System.Runtime.Intrinsics;

namespace Tooling;

internal static class MemoryAlignment
{
    // Vector<T> can be narrower than Vector256 (e.g. DOTNET_MaxVectorTBitWidth=128), but renderers still do
    // 32-byte aligned Vector256 loads whenever it is accelerated, so pools must satisfy the wider of the two.
    internal static readonly int Bytes = Math.Max(Vector<byte>.Count, Vector256<byte>.Count);
}
