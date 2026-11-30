namespace Dowel;

/// <summary>Reads one row by its primary key.</summary>
/// <typeparam name="TContract">The type the row is returned as.</typeparam>
/// <typeparam name="TKey">The type of the entity's primary key.</typeparam>
public interface IGetById<TContract, TKey>
    where TContract : class
{
    /// <summary>Returns the row with the given key, or <see langword="null"/> when there is none.</summary>
    Task<TContract?> GetAsync(TKey id, CancellationToken cancellationToken);
}
