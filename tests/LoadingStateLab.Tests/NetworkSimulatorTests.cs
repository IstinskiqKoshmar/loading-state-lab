using LoadingStateLab.Services;

namespace LoadingStateLab.Tests;

public sealed class NetworkSimulatorTests
{
    private readonly NetworkSimulator _simulator = new();

    [Test]
    public void Resolve_UnknownProfile_FallsBackToFast()
    {
        Assert.That(_simulator.Resolve("unknown").Key, Is.EqualTo("fast"));
    }

    [Test]
    public void DelayFor_Slow3G_IsLongerThanFastForSameSeed()
    {
        var fast = _simulator.DelayFor(_simulator.Resolve("fast"), 12);
        var slow = _simulator.DelayFor(_simulator.Resolve("3g"), 12);
        Assert.That(slow, Is.GreaterThan(fast));
    }

    [Test]
    public void ShouldFail_OfflineAlwaysFails()
    {
        var offline = _simulator.Resolve("offline");
        Assert.That(_simulator.ShouldFail(offline, false, 100), Is.True);
    }

    [Test]
    public void ShouldFail_ForcedFailureOverridesHealthyNetwork()
    {
        var fast = _simulator.Resolve("fast");
        Assert.That(_simulator.ShouldFail(fast, true, 100), Is.True);
    }
}
