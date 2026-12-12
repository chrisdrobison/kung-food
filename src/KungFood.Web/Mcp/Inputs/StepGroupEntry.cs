using System.ComponentModel;

namespace KungFood.Web.Mcp.Inputs;

internal sealed record StepGroupEntry(
    [property: Description(
        "The group's heading, such as \"Make the sauce\". Leave out for steps under no heading."
    )]
        string? Name,
    [property: Description(
        "The steps in order, each as plain text. Steps cannot link to ingredient lines."
    )]
        IReadOnlyList<string> Steps
);
