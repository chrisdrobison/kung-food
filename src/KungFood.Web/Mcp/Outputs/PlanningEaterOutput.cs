namespace KungFood.Web.Mcp.Outputs;

/// <param name="Id">The eater's id, which propose_week_plan and commit_week_plan take in eaterIds.</param>
/// <param name="Member">True for a member with a login.</param>
/// <param name="DietaryFlags">Lower-case words, joined with a hyphen, such as gluten-free.</param>
/// <param name="Foods">The foods the eater does not eat, allergies first.</param>
internal sealed record PlanningEaterOutput(
    Guid Id,
    string Name,
    bool Member,
    IReadOnlyList<string> DietaryFlags,
    IReadOnlyList<PlanningEaterFoodOutput> Foods
);
