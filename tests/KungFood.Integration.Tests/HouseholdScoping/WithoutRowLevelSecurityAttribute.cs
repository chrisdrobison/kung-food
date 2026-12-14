namespace KungFood.Integration.Tests.HouseholdScoping;

/// <summary>Marks a test class whose repositories connect as the database owner, which row-level security does not reach.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class WithoutRowLevelSecurityAttribute : Attribute;
