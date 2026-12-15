using OpenIddict.EntityFrameworkCore.Models;

namespace KungFood.DataSources.Postgres.OAuth;

public sealed class OAuthScope : OpenIddictEntityFrameworkCoreScope<Guid>;
