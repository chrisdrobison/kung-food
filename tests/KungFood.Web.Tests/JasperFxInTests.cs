using System.Runtime.CompilerServices;
using JasperFx.CommandLine;

namespace KungFood.Web.Tests;

/// <summary>Starts JasperFx hosts automatically for WebApplicationFactory.</summary>
internal static class JasperFxInTests
{
    [ModuleInitializer]
    public static void StartHostsAutomatically() => JasperFxEnvironment.AutoStartHost = true;
}
