using KungFood.Domain.Models;

namespace KungFood.Repositories;

/// <summary>
/// Asks a model for a typed answer. It knows no household and no budget. It never throws for a model
/// that cannot be reached or does not answer in the schema: those are outcomes. It makes one call and never retries.
/// </summary>
public interface IModelGateway
{
    /// <summary>Asks for a <typeparamref name="T"/> by the capability's configured model, and checks the answer against the schema of <typeparamref name="T"/>.</summary>
    Task<ModelOutcome<T>> AskAsync<T>(
        ModelCapability capability,
        string instructions,
        string input,
        CancellationToken cancellationToken = default
    );
}
