using System.Text;

namespace KungFood.Integration.Tests.UseCases;

/// <summary>The invented key the test hosts seal households' model keys with.</summary>
internal static class TestModelKeys
{
    public static byte[] SealingKey { get; } =
        Encoding.ASCII.GetBytes("test-sealing-key-not-real-000000");
}
