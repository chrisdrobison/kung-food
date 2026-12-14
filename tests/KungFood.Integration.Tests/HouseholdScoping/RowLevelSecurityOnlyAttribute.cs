using TUnit.Core;

namespace KungFood.Integration.Tests.HouseholdScoping;

/// <summary>Skips a test in a class marked <see cref="WithoutRowLevelSecurityAttribute"/>: it checks a setting or a policy that only row-level security has.</summary>
public sealed class RowLevelSecurityOnlyAttribute()
    : SkipAttribute("Checks row-level security itself, which the owner's connection bypasses")
{
    public override Task<bool> ShouldSkip(TestRegisteredContext context) =>
        Task.FromResult(
            context
                .TestContext.Metadata.TestDetails.ClassType.GetCustomAttributes(
                    typeof(WithoutRowLevelSecurityAttribute),
                    true
                )
                .Length > 0
        );
}
