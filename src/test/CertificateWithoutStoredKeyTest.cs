using AutoMapper;
using Microsoft.Extensions.Logging.Abstractions;
using Notary.Configuration;
using Notary.Contract;
using Notary.Data;
using Notary.Data.Model;
using Notary.Interface.Service;
using Notary.Profiles;
using Notary.Service;

namespace Notary.Test;

/// <summary>
/// A certificate whose private key is held elsewhere, e.g. on a smart card, has no key slug
/// </summary>
public class CertificateWithoutStoredKeyTest
{
    private FakeCertificateRepository _certificateRepo;
    private CertificateService _certificates;
    private Certificate _ca;
    private Certificate _leaf;

    [SetUp]
    public async Task SetUp()
    {
        var baseUrlProvider = new Mock<ICrlBaseUrlProvider>();
        baseUrlProvider.Setup(p => p.GetCrlBaseUrl()).Returns("http://pki.test/api/crl");
        _certificateRepo = new FakeCertificateRepository();
        _certificates = new CertificateService(
            new NotaryConfiguration(),
            new FakeKeyService(),
            _certificateRepo,
            new FakeCertificateAuthorityRepository(),
            new FakeRevocationRepository(),
            baseUrlProvider.Object,
            Mock.Of<IYubiKeyAttestationVerifier>(),
            new Mock<ILog>().Object);

        _ca = await IssueAsync("ca", null);
        _leaf = await IssueAsync("leaf", _ca);
        await SetKeySlugAsync(null);
    }

    [TestCase(null, false)]
    [TestCase("", false)]
    [TestCase("abc", true)]
    public void HasStoredKey_FollowsTheKeySlug(string? keySlug, bool expected)
    {
        Assert.That(new Certificate { KeySlug = keySlug }.HasStoredKey, Is.EqualTo(expected));
    }

    [Test]
    public void Pkcs12_IsRefused_SayingTheKeyIsHeldElsewhere()
    {
        var ex = Assert.ThrowsAsync<InvalidOperationException>(() =>
            _certificates.RequestCertificateAsync(_leaf.Slug, CertificateFormat.Pkcs12, "Passw0rd!"));

        Assert.That(ex!.Message, Does.Contain("held outside Notary"));
    }

    [Test]
    public async Task Pkcs12_WhenTheStoredKeyIsMissing_IsReportedAsMissing()
    {
        await SetKeySlugAsync("gone");

        var ex = Assert.ThrowsAsync<InvalidOperationException>(() =>
            _certificates.RequestCertificateAsync(_leaf.Slug, CertificateFormat.Pkcs12, "Passw0rd!"));

        Assert.That(ex!.Message, Does.Contain("was not found").And.Not.Contain("outside Notary"));
    }

    [Test]
    public async Task OtherFormats_AreStillExported(
        [Values(CertificateFormat.Der, CertificateFormat.Pem, CertificateFormat.Pkcs7, CertificateFormat.Pkcs7Pem)] CertificateFormat format)
    {
        Assert.That(await _certificates.RequestCertificateAsync(_leaf.Slug, format, null), Is.Not.Empty);
    }

    [Test]
    public async Task Listing_IncludesIt()
    {
        var listed = await _certificates.GetCertificatesByCaAsync(_ca.Slug);

        Assert.That(listed.Select(c => c.Slug), Is.EqualTo(new[] { _leaf.Slug }));
        Assert.That(listed.Single().HasStoredKey, Is.False);
    }

    [Test]
    public void Mapping_KeepsTheEmptyKeySlug()
    {
        var mapper = new MapperConfiguration(c => c.AddProfile<ModelMapProfile>(), NullLoggerFactory.Instance).CreateMapper();
        _leaf.KeySlug = null;

        // Through BSON as well, since the element is marked as required
        var stored = MongoDB.Bson.BsonExtensionMethods.ToBson(mapper.Map<CertificateModel>(_leaf));
        var back = mapper.Map<Certificate>(MongoDB.Bson.Serialization.BsonSerializer.Deserialize<CertificateModel>(stored));

        Assert.That(back.KeySlug, Is.Null);
        Assert.That(back.HasStoredKey, Is.False);
        Assert.That(back.Slug, Is.EqualTo(_leaf.Slug));
    }

    private async Task SetKeySlugAsync(string? keySlug)
    {
        _leaf.KeySlug = keySlug;
        await _certificateRepo.SaveAsync(_leaf);
    }

    private async Task<Certificate> IssueAsync(string name, Certificate? issuer)
    {
        bool isCa = issuer is null;
        var result = await _certificates.IssueCertificateAsync(new CertificateRequest
        {
            CertificateKeyUsageFlags = isCa
                ? [(int)CertificateKeyUsage.KeyCertSign, (int)CertificateKeyUsage.CrlSign]
                : [(int)CertificateKeyUsage.DigitalSignature],
            Curve = EllipticCurve.P256,
            ExtendedKeyUsages = isCa ? [] : [KeyPurposeOids.ClientAuthentication],
            IsCaCertificate = isCa,
            KeyAlgorithm = Algorithm.EllipticCurve,
            Name = name,
            NotAfter = issuer?.NotAfter ?? DateTime.UtcNow.AddYears(1),
            NotBefore = DateTime.UtcNow.AddMinutes(-1),
            ParentCertificateSlug = issuer?.Slug,
            RequestedBySlug = "tester",
            Subject = new DistinguishedName { CommonName = name },
            SubjectAlternativeNames = []
        });
        Assert.That(result.IsSuccess, Is.True, result.Error);

        return result.Value;
    }
}
