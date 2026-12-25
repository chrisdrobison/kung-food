namespace KungFood.Application.Admin;

/// <summary>Reads the settings of the whole server for the admin Limits page. Answers <c>Result&lt;ServerSettingsSummary&gt;</c>. The caller has already passed the instance admin policy.</summary>
public sealed record GetServerSettings;
