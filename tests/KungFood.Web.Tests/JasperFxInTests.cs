using System.Runtime.CompilerServices;
using JasperFx.CommandLine;

namespace KungFood.Web.Tests;

// Program.cs hands off to JasperFx, which must start the host itself under WebApplicationFactory.
internal static class JasperFxInTests
{
    [ModuleInitializer]
    public static void StartHostsAutomatically() => JasperFxEnvironment.AutoStartHost = true;
}
