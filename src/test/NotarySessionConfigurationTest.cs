namespace Notary.Test;

using Notary.Configuration;

public class NotarySessionConfigurationTest
{
    private static NotaryConfiguration Valid(int minutes, int seconds)
    {
        var config = new NotaryConfiguration { ApplicationKey = "0123456789abcdef" };
        config.Session.IdleTimeoutMinutes = minutes;
        config.Session.IdlePromptSeconds = seconds;
        return config;
    }

    [Test]
    public void DefaultsToFiveMinutesAndSixtySeconds()
    {
        var session = new NotarySessionConfiguration();

        Assert.Multiple(() =>
        {
            Assert.That(session.IdleTimeoutMinutes, Is.EqualTo(5));
            Assert.That(session.IdlePromptDuration, Is.EqualTo(TimeSpan.FromSeconds(60)));
        });
    }

    [TestCase(2, 31)]
    [TestCase(60, 300)]
    public void AcceptsTheLimits(int minutes, int seconds)
    {
        Assert.DoesNotThrow(() => Valid(minutes, seconds).Validate());
    }

    [TestCase(-5)]
    [TestCase(0)]
    [TestCase(1)]
    [TestCase(61)]
    public void RejectsAnIdlePeriodOutOfRange(int minutes)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => Valid(minutes, 60).Validate());

        Assert.That(ex!.Message, Does.Contain("NOTARY_IDLE_TIMEOUT_MINUTES"));
    }

    [TestCase(0)]
    [TestCase(30)]
    [TestCase(301)]
    public void RejectsACountdownOutOfRange(int seconds)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => Valid(5, seconds).Validate());

        Assert.That(ex!.Message, Does.Contain("NOTARY_IDLE_PROMPT_SECONDS"));
    }

    // Arguments are the configured minutes, the token lifetime in seconds and the expected seconds
    [TestCase(5, null, 300)]
    [TestCase(5, 36000, 300)]
    [TestCase(5, 300, 300)]
    [TestCase(30, 600, 600)]
    [TestCase(30, 120, 120)]
    [TestCase(30, 45, 120)]
    [TestCase(30, 0, 1800)]
    [TestCase(30, -1, 1800)]
    public void EffectiveIdlePeriodIsCappedByTheTokenLifetime(int minutes, int? lifetimeSeconds, int expectedSeconds)
    {
        var session = new NotarySessionConfiguration { IdleTimeoutMinutes = minutes };
        TimeSpan? lifetime = lifetimeSeconds is { } seconds ? TimeSpan.FromSeconds(seconds) : null;

        Assert.That(session.GetEffectiveIdleTimeout(lifetime), Is.EqualTo(TimeSpan.FromSeconds(expectedSeconds)));
    }
}
