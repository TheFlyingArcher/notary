using System;
using Microsoft.Extensions.Time.Testing;
using Notary.Configuration;
using Notary.Session;

namespace Notary.Test;

[TestFixture]
public class SessionPolicyTest
{
    // 5 minutes idle + 60 seconds to answer + 60 seconds grace
    private static readonly TimeSpan DefaultSilence = TimeSpan.FromMinutes(7);

    private readonly FakeTimeProvider _time = new();

    private SessionPolicy CreatePolicy(int idleMinutes = 5, int promptSeconds = 60) => new(
        new NotarySessionConfiguration { IdleTimeoutMinutes = idleMinutes, IdlePromptSeconds = promptSeconds }, _time);

    [Test]
    public void GetAllowedSilence_Defaults_IsIdlePlusPromptPlusGrace()
    {
        Assert.That(CreatePolicy().GetAllowedSilence(null), Is.EqualTo(DefaultSilence));
    }

    [Test]
    public void GetAllowedSilence_ShortTokenLifetime_CapsTheIdlePeriod()
    {
        var silence = CreatePolicy(idleMinutes: 30).GetAllowedSilence(TimeSpan.FromMinutes(10));

        Assert.That(silence, Is.EqualTo(TimeSpan.FromMinutes(12)));
    }

    [Test]
    public void GetAllowedSilence_TokenLifetimeBelowMinimum_UsesTwoMinutes()
    {
        var silence = CreatePolicy().GetAllowedSilence(TimeSpan.FromSeconds(30));

        Assert.That(silence, Is.EqualTo(TimeSpan.FromMinutes(4)));
    }

    [Test]
    public void IsStale_RecentlyActive_ReturnsFalse()
    {
        Assert.That(CreatePolicy().IsStale(_time.GetUtcNow() - TimeSpan.FromMinutes(1), null), Is.False);
    }

    [Test]
    public void IsStale_ExactlyAtTheDeadline_ReturnsFalse()
    {
        Assert.That(CreatePolicy().IsStale(_time.GetUtcNow() - DefaultSilence, null), Is.False);
    }

    [Test]
    public void IsStale_PastTheDeadline_ReturnsTrue()
    {
        var lastActivity = _time.GetUtcNow() - DefaultSilence - TimeSpan.FromSeconds(1);

        Assert.That(CreatePolicy().IsStale(lastActivity, null), Is.True);
    }

    [Test]
    public void LongestAllowedSilence_CoversTheLargestConfiguration()
    {
        var silence = CreatePolicy(idleMinutes: 60, promptSeconds: 300).GetAllowedSilence(null);

        Assert.That(silence, Is.EqualTo(SessionPolicy.LongestAllowedSilence));
    }
}
