using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>How a planned meal went.</summary>
/// <param name="Kind">None, cooked or skipped.</param>
/// <param name="EntryId">When cooked, the id of the cook log entry on the meal's recipe. Absent otherwise.</param>
/// <param name="CookedOn">When cooked, the entry's date, <c>yyyy-MM-dd</c>. Absent otherwise.</param>
/// <param name="Verdicts">When cooked, the entry's verdicts by eater name, as the cook log has them now. Absent otherwise.</param>
public sealed record PlannedOutcomeDetail(
    PlannedOutcomeKind Kind,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? EntryId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        DateOnly? CookedOn = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        IReadOnlyList<CookLogVerdictDetail>? Verdicts = null
);
