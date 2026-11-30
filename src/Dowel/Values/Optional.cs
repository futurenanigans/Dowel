namespace Dowel;

/// <summary>
/// A value that is either set, possibly to <see langword="null"/>, or unset. A property of this type on a values type
/// that <see cref="IUpdateById{TContract, TKey, TValues, TVersion}"/> takes is written only when it is set, so one
/// values type serves as a patch. On a filter type that <see cref="IGetFilteredPage{TContract, TFilter}"/> or
/// <see cref="ICountFiltered{TContract, TFilter}"/> takes, it is a condition applied only when it is set.
/// <see langword="default"/> is unset.
/// </summary>
/// <remarks>
/// Dowel reads and writes no serialized form of this type. A request body is bound to a type of the API's own and
/// mapped to the values type, or the API registers a converter for <see cref="Optional{T}"/> with its serializer.
/// </remarks>
/// <typeparam name="T">The type of the value.</typeparam>
public readonly struct Optional<T> : IEquatable<Optional<T>>
{
    private readonly T _value;

    /// <summary>Creates a set value.</summary>
    /// <param name="value">The value, which may be <see langword="null"/>.</param>
    public Optional(T value)
    {
        _value = value;
        HasValue = true;
    }

    /// <summary>Whether the value is set.</summary>
    public bool HasValue { get; }

    /// <summary>The value.</summary>
    /// <exception cref="InvalidOperationException">The value is not set.</exception>
    public T Value => HasValue ? _value : throw new InvalidOperationException("The optional value is not set.");

    /// <summary>Creates a set value.</summary>
    /// <param name="value">The value, which may be <see langword="null"/>.</param>
    public static implicit operator Optional<T>(T value)
    {
        return new Optional<T>(value);
    }

    /// <summary>Whether both are unset, or both are set to equal values.</summary>
    public static bool operator ==(Optional<T> left, Optional<T> right)
    {
        return left.Equals(right);
    }

    /// <summary>Whether one is set and the other is not, or both are set to values that differ.</summary>
    public static bool operator !=(Optional<T> left, Optional<T> right)
    {
        return !left.Equals(right);
    }

    /// <summary>Whether both are unset, or both are set to values that <see cref="EqualityComparer{T}.Default"/> finds equal.</summary>
    public bool Equals(Optional<T> other)
    {
        return HasValue == other.HasValue && (!HasValue || EqualityComparer<T>.Default.Equals(_value, other._value));
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        return obj is Optional<T> other && Equals(other);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HasValue ? HashCode.Combine(true, _value) : 0;
    }

    /// <summary>Returns the value's text, an empty string for a <see langword="null"/> value, or <c>Unset</c>.</summary>
    public override string ToString()
    {
        return HasValue ? _value?.ToString() ?? string.Empty : "Unset";
    }
}
