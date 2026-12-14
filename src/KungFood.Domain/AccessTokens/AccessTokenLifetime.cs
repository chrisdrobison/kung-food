namespace KungFood.Domain.AccessTokens;

/// <summary>How long a token works from the moment it is made, chosen then and never changed.</summary>
public enum AccessTokenLifetime
{
    Days30,
    Days90,
    Year,
    Never,
}
