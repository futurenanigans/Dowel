namespace Dowel;

/// <summary>
/// The values a column may hold for a row to match. Both bounds are inclusive, and a <see langword="null"/> bound is
/// open, so a range with neither bound matches every row. A range whose <see cref="Min"/> is above its
/// <see cref="Max"/> matches no row. A row whose column is <see langword="null"/> does not match a bound.
/// </summary>
/// <typeparam name="T">The column's type: a number, <see cref="char"/>, a date or time type, or an enum.</typeparam>
/// <param name="Min">The smallest value that matches, or <see langword="null"/> for no lower bound.</param>
/// <param name="Max">The largest value that matches, or <see langword="null"/> for no upper bound.</param>
public readonly record struct ValueRange<T>(T? Min, T? Max)
    where T : struct;
