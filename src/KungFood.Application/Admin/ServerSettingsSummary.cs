namespace KungFood.Application.Admin;

/// <param name="ModelBudgetUsd">What a household without a budget of its own may spend on models a month: the saved default, else the configured one.</param>
public sealed record ServerSettingsSummary(decimal ModelBudgetUsd);
