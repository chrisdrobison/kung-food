using KungFood.Domain.Households;

namespace KungFood.Application.Imports;

/// <summary>Reads one import of the caller's household as <see cref="GetImport"/> does, but waits up to <paramref name="MaxWait"/> for it to leave Queued and Fetched first.</summary>
public sealed record AwaitImport(Caller Caller, Guid ImportId, TimeSpan MaxWait) : IHouseholdScoped;
