namespace KungFood.Domain.Households;

/// <summary>A command or query that acts inside one household, for the member it carries.</summary>
public interface IHouseholdScoped
{
    Caller Caller { get; }
}
