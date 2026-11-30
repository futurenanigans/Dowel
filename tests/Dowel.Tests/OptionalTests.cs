using Xunit;

namespace Dowel.Tests;

// Checks that == and != on Optional<T> compare whether a value is set before they compare the values, so an unset
// value differs from one set to default(T).
public class OptionalTests
{
    private const int Value = 4;

    [Fact]
    public void UnsetEqualsUnsetAndDiffersFromAValueSetToTheDefault()
    {
        Optional<int> unset = default;
        Optional<int> setToDefault = 0;

        Assert.True(unset == default(Optional<int>));
        Assert.False(unset != default(Optional<int>));
        Assert.False(unset == setToDefault);
        Assert.True(unset != setToDefault);
    }

    [Fact]
    public void SetValuesCompareByValue()
    {
        Optional<int> value = Value;
        Optional<int> same = Value;
        Optional<int> other = Value + 1;

        Assert.True(value == same);
        Assert.False(value != same);
        Assert.False(value == other);
        Assert.True(value != other);
    }
}
