using KungFood.Domain.Live;

namespace KungFood.Testing;

public sealed record HouseholdNotice(Guid HouseholdId, LiveEntity Entity, long Version);
