namespace KungFood.Contracts;

/// <summary>A household's own storage quota.</summary>
/// <param name="Mb">From 1 to 1048576, in whole megabytes (1 MB is 1,048,576 bytes); null means no limit.</param>
public sealed record AdminHouseholdStorageQuota(int? Mb);
