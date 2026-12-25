using Notary.Contract;
using Notary.Profiles;

namespace Notary.Test;

/// <summary>
/// A CA that is revoked, on hold or expired, or that sits below one that is, must not issue anything
/// </summary>
public class IssuerStatusTest
{
    private IssuanceHarness _notary;
    private CertificateAuthority _root;
    private CertificateAuthority _issuer;

    [SetUp]
    public async Task SetUp()
    {
        _notary = new IssuanceHarness();
        _root = await _notary.CreateAsync(IssuanceHarness.NewCa(CaPurpose.Root));
        _issuer = await _notary.CreateAsync(IssuanceHarness.NewCa(CaPurpose.TlsSsl, _root));
    }

    [Test]
    public async Task HealthyChain_Issues()
    {
        var result = await _notary.IssueLeafAsync(_issuer.CertificateSlug);

        Assert.That(result.IsSuccess, Is.True, result.Error);
    }

    [TestCase(RevocationReason.KeyCompromized)]
    [TestCase(RevocationReason.CertificateHold)]
    public async Task RevokedIssuer_IsRefused(RevocationReason reason)
    {
        await RevokeAsync(_issuer, reason);

        await AssertLeafRefusedAsync("revoked or on hold");
    }

    [Test]
    public async Task CaAboveTheIssuerOnHold_IsRefused()
    {
        await RevokeAsync(_root, RevocationReason.CertificateHold);
        Assert.That((await _notary.CertificateRepo.GetAsync(_issuer.CertificateSlug)).RevocationDate, Is.Null,
            "a hold does not mark the CAs below it, which is why the chain has to be checked");

        await AssertLeafRefusedAsync("revoked or on hold");
    }

    [Test]
    public async Task CheckIssuer_SaysWhetherTheChainIsInForce()
    {
        Assert.That((await _notary.Certificates.CheckIssuerAsync(_issuer.CertificateSlug)).IsSuccess, Is.True);
        Assert.That((await _notary.Certificates.CheckIssuerAsync("unknown")).Status, Is.EqualTo(ResultStatus.NotFound));

        await RevokeAsync(_root, RevocationReason.CertificateHold);

        Assert.That((await _notary.Certificates.CheckIssuerAsync(_issuer.CertificateSlug)).Error, Does.Contain(_root.Name).And.Contain("on hold"));
    }

    [Test]
    public async Task ReinstatedIssuer_IssuesAgain()
    {
        await RevokeAsync(_root, RevocationReason.CertificateHold);
        var reinstated = await _notary.Revocations.ReinstateCertificateAsync(_root.CertificateSlug, "tester");
        Assert.That(reinstated.IsSuccess, Is.True, reinstated.Error);

        Assert.That((await _notary.IssueLeafAsync(_issuer.CertificateSlug)).IsSuccess, Is.True);
    }

    [Test]
    public async Task ExpiredIssuer_IsRefused_EvenForDatesWithinItsValidity()
    {
        await _notary.ChangeCertificateAsync(_issuer.CertificateSlug, c =>
        {
            c.NotBefore = DateTime.UtcNow.AddDays(-30);
            c.NotAfter = DateTime.UtcNow.AddDays(-1);
        });

        await AssertLeafRefusedAsync("expired", DateTime.UtcNow.AddDays(-20), DateTime.UtcNow.AddDays(-10));
    }

    [Test]
    public async Task ExpiredCaAboveTheIssuer_IsRefused()
    {
        await _notary.ChangeCertificateAsync(_root.CertificateSlug, c => c.NotAfter = DateTime.UtcNow.AddDays(-1));

        await AssertLeafRefusedAsync("expired");
    }

    [Test]
    public async Task IssuerNotYetValid_IsRefused()
    {
        await _notary.ChangeCertificateAsync(_issuer.CertificateSlug, c => c.NotBefore = DateTime.UtcNow.AddDays(1));

        await AssertLeafRefusedAsync("not valid until", DateTime.UtcNow.AddDays(2));
    }

    [Test]
    public async Task IssuerThatIsNotACa_IsRefused()
    {
        var leaf = await _notary.IssueLeafAsync(_issuer.CertificateSlug);

        await AssertLeafRefusedAsync("not a certificate authority", notAfter: DateTime.UtcNow.AddDays(10), issuerSlug: leaf.Value.Slug);
    }

    [Test]
    public async Task MissingCaAboveTheIssuer_IsRefused()
    {
        await _notary.ChangeCertificateAsync(_issuer.CertificateSlug, c => c.IssuingSlug = "gone");

        await AssertLeafRefusedAsync("not found");
    }

    [Test, CancelAfter(5000)]
    public async Task ChainThatLoops_IsRefused()
    {
        await _notary.ChangeCertificateAsync(_root.CertificateSlug, c => c.IssuingSlug = _issuer.CertificateSlug);

        await AssertLeafRefusedAsync("loop");
    }

    [Test]
    public async Task NewCaUnderARevokedCa_IsRefused()
    {
        await RevokeAsync(_root, RevocationReason.CertificateHold);
        int keys = _notary.Keys.Count;

        var result = await _notary.Authorities.CreateAsync(IssuanceHarness.NewCa(CaPurpose.TlsSsl, _root), "tester");

        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Error, Does.Contain("revoked or on hold"));
        Assert.That(_notary.Keys.Count, Is.EqualTo(keys));
        Assert.That(await _notary.CaRepo.GetAllAsync(), Has.Count.EqualTo(2));
    }

    private async Task RevokeAsync(CertificateAuthority ca, RevocationReason reason)
    {
        var result = await _notary.Revocations.RevokeCertificateAsync(ca.CertificateSlug, reason, "tester");
        Assert.That(result.IsSuccess, Is.True, result.Error);
    }

    private async Task AssertLeafRefusedAsync(string reason, DateTime? notBefore = null, DateTime? notAfter = null, string? issuerSlug = null)
    {
        int keys = _notary.Keys.Count;
        int certificates = (await _notary.CertificateRepo.GetAllAsync()).Count;

        var result = await _notary.IssueLeafAsync(issuerSlug ?? _issuer.CertificateSlug, notBefore, notAfter);

        Assert.That(result.IsSuccess, Is.False, "a certificate was issued");
        Assert.That(result.Error, Does.Contain(reason));
        Assert.That(_notary.Keys.Count, Is.EqualTo(keys));
        Assert.That(await _notary.CertificateRepo.GetAllAsync(), Has.Count.EqualTo(certificates));
    }
}
