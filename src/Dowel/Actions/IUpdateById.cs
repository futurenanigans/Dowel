namespace Dowel;

/// <summary>
/// Changes one row found by primary key, unless it changed since the caller read it. The entity marks the property
/// that tells one saved state of a row from the next with <c>[ConcurrencyCheck]</c> or <c>[Timestamp]</c>.
/// </summary>
/// <typeparam name="TContract">The contract of the repository the action belongs to.</typeparam>
/// <typeparam name="TKey">The type of the primary key.</typeparam>
/// <typeparam name="TValues">
/// The values the write sets. Each property is written to the entity property of the same name, and an
/// <see cref="Optional{T}"/> property only when it is set.
/// </typeparam>
/// <typeparam name="TVersion">The type of the entity's concurrency token.</typeparam>
public interface IUpdateById<TContract, TKey, TValues, TVersion> : IWriteAction
{
    /// <summary>
    /// Stages the values on the row with the given key and returns whether there is one. When the caller saves, EF
    /// Core throws <c>DbUpdateConcurrencyException</c> if the row's concurrency token no longer equals
    /// <paramref name="expectedVersion"/> or the row is gone.
    /// </summary>
    /// <remarks>
    /// A property of type <see cref="Optional{T}"/> is written only when it is set. When the values type has no other
    /// property and none is set, nothing is staged, so no save would check the version. The method then compares the
    /// row's concurrency token with <paramref name="expectedVersion"/> itself, a <c>byte[]</c> token by content, and
    /// throws <c>Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException</c> at once when they differ.
    /// </remarks>
    /// <param name="id">The primary key of the row.</param>
    /// <param name="values">
    /// The values to set. They are written even when they equal the stored ones, so the check always runs. An unset
    /// <see cref="Optional{T}"/> property is not written.
    /// </param>
    /// <param name="expectedVersion">The concurrency token as the caller read it.</param>
    /// <param name="cancellationToken">Cancels the read of the row.</param>
    Task<bool> UpdateAsync(TKey id, TValues values, TVersion expectedVersion, CancellationToken cancellationToken);
}
