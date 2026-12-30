using Xunit;

namespace Spotlight.Core.Tests;

public sealed class KeyTapTests
{
    private const int Key = 0x5B;
    private const int OtherKey = 0x5C;

    private readonly KeyTap _tap = new();

    [Fact]
    public void AKeyPressedAndReleasedAloneIsATap()
    {
        _tap.Press(Key, otherHeld: false);

        Assert.True(_tap.Release(Key));
        // The same release is not counted twice.
        Assert.False(_tap.Release(Key));
    }

    [Fact]
    public void AKeyUsedMeanwhileMakesItACombination()
    {
        _tap.Press(Key, otherHeld: false);
        _tap.Cancel();

        Assert.False(_tap.Release(Key));
    }

    [Fact]
    public void AKeyPressedWhileAnotherIsHeldIsNoTap()
    {
        _tap.Press(Key, otherHeld: true);

        Assert.False(_tap.Release(Key));
    }

    [Fact]
    public void BothWatchedKeysTogetherAreNoTap()
    {
        _tap.Press(Key, otherHeld: false);
        _tap.Press(OtherKey, otherHeld: true);

        Assert.False(_tap.Release(OtherKey));
        Assert.False(_tap.Release(Key));
    }

    [Fact]
    public void ACombinationDoesNotSpoilTheNextTap()
    {
        _tap.Press(Key, otherHeld: false);
        _tap.Cancel();
        _tap.Release(Key);
        _tap.Press(Key, otherHeld: false);

        Assert.True(_tap.Release(Key));
    }
}
