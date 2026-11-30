namespace Dowel;

/// <summary>
/// Deletes the row that carries a key from another system. The repository names the property that holds it with
/// <see cref="AlternateKeyAttribute"/>.
/// </summary>
/// <typeparam name="TContract">The contract of the repository the action belongs to.</typeparam>
/// <typeparam name="TKey">The type of the alternate key.</typeparam>
public interface IDeleteByAlternateKey<TContract, TKey> : IWriteAction
{
    /// <summary>Stages the delete. Returns <see langword="false"/> when no row has the key.</summary>
    Task<bool> DeleteAsync(TKey key, CancellationToken cancellationToken);
}
