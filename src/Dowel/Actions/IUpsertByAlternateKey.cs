namespace Dowel;

/// <summary>
/// Inserts or updates the row that carries a key from another system, such as the id of the record it replicates.
/// The repository names the property that holds it with <see cref="AlternateKeyAttribute"/>.
/// </summary>
/// <typeparam name="TContract">The contract of the repository the action belongs to.</typeparam>
/// <typeparam name="TKey">The type of the alternate key.</typeparam>
/// <typeparam name="TValues">The values the write sets. Each property is written to the entity property of the same name.</typeparam>
public interface IUpsertByAlternateKey<TContract, TKey, TValues> : IWriteAction
{
    /// <summary>Stages an update of the row with the given alternate key, or an insert when there is none.</summary>
    Task UpsertAsync(TKey key, TValues values, CancellationToken cancellationToken);
}
