namespace Dowel;

/// <summary>
/// Reads the row that carries a key from another system. The repository names the property that holds it with
/// <see cref="AlternateKeyAttribute"/>.
/// </summary>
/// <typeparam name="TContract">The type the row is returned as.</typeparam>
/// <typeparam name="TKey">The type of the alternate key.</typeparam>
public interface IGetByAlternateKey<TContract, TKey>
    where TContract : class
{
    /// <summary>
    /// Returns the stored row with the key, or <see langword="null"/> when there is none. A row an upsert has staged
    /// and the context has not saved is not read.
    /// </summary>
    Task<TContract?> GetAsync(TKey key, CancellationToken cancellationToken);
}
