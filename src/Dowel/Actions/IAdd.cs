namespace Dowel;

/// <summary>Inserts a row.</summary>
/// <typeparam name="TContract">The type the new row is returned as.</typeparam>
/// <typeparam name="TValues">The values the insert sets. Each property is written to the entity property of the same name.</typeparam>
public interface IAdd<TContract, TValues> : IWriteAction
{
    /// <summary>
    /// Inserts a row and returns it with its database-generated values. The insert is saved at once, and every
    /// other change staged on the <c>DbContext</c> is saved with it.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// <c>Database.CurrentTransaction</c> is not set on the <c>DbContext</c>. The insert is sent at once to obtain
    /// the generated key, and without a transaction it would be committed on its own.
    /// </exception>
    Task<TContract> AddAsync(TValues values, CancellationToken cancellationToken);
}
