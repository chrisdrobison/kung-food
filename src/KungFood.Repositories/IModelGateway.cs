using KungFood.Domain.Models;

namespace KungFood.Repositories;

/// <summary>
/// Asks a model for a typed answer. It knows no household and no budget. It never throws for a model
/// that cannot be reached or does not answer in the schema: those are outcomes. It makes one call and never retries.
/// </summary>
public interface IModelGateway
{
    /// <summary>False when no provider is set up, so every call would be unavailable.</summary>
    bool IsConfigured { get; }

    /// <summary>Asks for a <typeparamref name="T"/> by the capability's configured model, and checks the answer against the schema of <typeparamref name="T"/>.</summary>
    Task<ModelOutcome<T>> AskAsync<T>(
        ModelCapability capability,
        string instructions,
        string input,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// As above, with files sent beside the text. A capability or provider that cannot carry a file type answers "unavailable"
    /// before anything is sent.
    /// </summary>
    Task<ModelOutcome<T>> AskAsync<T>(
        ModelCapability capability,
        string instructions,
        string input,
        IReadOnlyList<ModelAttachment> attachments,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Asks the household's own provider with its own key, and never the server's. A key the provider will not take is
    /// <see cref="ModelOutcomeKind.KeyNotUsable"/>.
    /// </summary>
    Task<ModelOutcome<T>> AskWithHouseholdKeyAsync<T>(
        HouseholdModelKey key,
        ModelCapability capability,
        string instructions,
        string input,
        IReadOnlyList<ModelAttachment> attachments,
        CancellationToken cancellationToken = default
    );
}
