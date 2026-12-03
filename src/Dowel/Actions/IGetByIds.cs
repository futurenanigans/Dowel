namespace Dowel;

/// <summary>Reads the rows that have one of several primary keys.</summary>
/// <typeparam name="TContract">The type each row is returned as.</typeparam>
/// <typeparam name="TKey">The type of the entity's primary key.</typeparam>
public interface IGetByIds<TContract, TKey>
{
    /// <summary>
    /// Returns the rows whose key is among <paramref name="ids"/>, in primary key order. A key with no row is left
    /// out, and a key listed twice returns its row once. Every key is sent to the database, so the caller bounds
    /// how many it passes.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="ids"/> is <see langword="null"/>.</exception>
    Task<IReadOnlyList<TContract>> GetAsync(IReadOnlyCollection<TKey> ids, CancellationToken cancellationToken);
}
