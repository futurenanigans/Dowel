namespace Dowel;

/// <summary>Deletes one row by its primary key.</summary>
/// <typeparam name="TContract">The contract of the repository the action belongs to.</typeparam>
/// <typeparam name="TKey">The type of the entity's primary key.</typeparam>
public interface IDeleteById<TContract, TKey> : IWriteAction
{
    /// <summary>Stages the delete. Returns <see langword="false"/> when no row has the key.</summary>
    Task<bool> DeleteAsync(TKey id, CancellationToken cancellationToken);
}
