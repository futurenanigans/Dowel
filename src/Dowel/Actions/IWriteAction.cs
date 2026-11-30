namespace Dowel;

/// <summary>
/// Marks a storage action that changes data. A generated write stages its change on the <c>DbContext</c> and leaves
/// saving to the caller's unit of work, so code that takes one of these must run where something commits.
/// </summary>
public interface IWriteAction;
