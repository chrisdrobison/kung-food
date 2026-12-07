using Microsoft.Extensions.Hosting;

namespace KungFood.Infrastructure;

public static class InfrastructureExtensions
{
    public const string DatabaseName = "kungfood";

    public static TBuilder AddInfrastructure<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.AddNpgsqlDataSource(DatabaseName);

        return builder;
    }
}
