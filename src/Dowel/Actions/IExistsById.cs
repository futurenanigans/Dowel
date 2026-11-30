namespace Dowel;

/// <summary>Tells whether a row has a given primary key, without reading the row.</summary>
/// <typeparam name="TContract">The contract of the repository the action belongs to.</typeparam>
/// <typeparam name="TKey">The type of the entity's primary key.</typeparam>
public interface IExistsById<TContract, TKey>
{
    /// <summary>Returns <see langword="true"/> when a row has the key, and <see langword="false"/> otherwise.</summary>
    Task<bool> ExistsAsync(TKey id, CancellationToken cancellationToken);
}
