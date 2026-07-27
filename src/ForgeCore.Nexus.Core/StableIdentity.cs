using System.Security.Cryptography;
using System.Text;

namespace ForgeCore.Nexus.Core;

public static class StableIdentity
{
    public static Guid Create(string stableId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stableId);
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(Encoding.UTF8.GetBytes(stableId), hash);
        return new Guid(hash[..16]);
    }
}
