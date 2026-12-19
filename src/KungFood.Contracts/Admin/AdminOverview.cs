namespace KungFood.Contracts;

/// <summary>What the admin Overview page counts.</summary>
/// <param name="InstanceAdmins">How many accounts are instance admins.</param>
public sealed record AdminOverview(int InstanceAdmins);
