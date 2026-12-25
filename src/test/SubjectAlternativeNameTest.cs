using Notary.Configuration;
using Notary.Contract;
using Notary.Interface.Service;
using Notary.Profiles;
using Notary.Service;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.X509;
using Org.BouncyCastle.X509.Extension;

namespace Notary.Test;

/// <summary>
/// Issues real certificates over in-memory storage and parses the subject alternative names that were signed.
/// </summary>
public class SubjectAlternativeNameTest
{
    // Written out rather than taken from the code under test
    private const string UpnOid = "1.3.6.1.4.1.311.20.2.3";

    private FakeKeyService _keys;
    private FakeCertificateRepository _certificateRepo;
    private CertificateService _certificates;

    [SetUp]
    public void SetUp()
    {
        var baseUrlProvider = new Mock<ICrlBaseUrlProvider>();
        baseUrlProvider.Setup(p => p.GetCrlBaseUrl()).Returns("http://pki.test/api/crl");

        _keys = new FakeKeyService();
        _certificateRepo = new FakeCertificateRepository();
        _certificates = new CertificateService(
            new NotaryConfiguration(),
            _keys,
            _certificateRepo,
            new FakeCertificateAuthorityRepository(),
            new FakeRevocationRepository(),
            baseUrlProvider.Object,
            Mock.Of<IYubiKeyAttestationVerifier>(),
            new Mock<ILog>().Object);
    }

    [TestCase("alice@example.com")]
    [TestCase("jörg@example.com")]
    public async Task UserPrincipal_IsAnOtherNameWithTheMicrosoftOid(string upn)
    {
        var name = (await IssueAndReadNamesAsync(San(SanKind.UserPrincipal, upn))).Single();

        Assert.That(name.TagNo, Is.EqualTo(GeneralName.OtherName));

        var otherName = Asn1Sequence.GetInstance(name.Name);
        Assert.That(otherName, Has.Count.EqualTo(2));
        Assert.That(((DerObjectIdentifier)otherName[0]).Id, Is.EqualTo(UpnOid));

        var value = (Asn1TaggedObject)otherName[1];
        Assert.That(value.TagNo, Is.Zero);
        Assert.That(value.IsExplicit(), Is.True);
        Assert.That(value.GetExplicitBaseObject(), Is.InstanceOf<DerUtf8String>());
        Assert.That(((DerUtf8String)value.GetExplicitBaseObject()).GetString(), Is.EqualTo(upn));
    }

    [Test]
    public async Task UserPrincipal_IsReadBackByDotNet()
    {
        var result = await _certificates.IssueCertificateAsync(Request(San(SanKind.UserPrincipal, "alice@example.com")));
        Assert.That(result.IsSuccess, Is.True, result.Error);

        // A second implementation, so the encoding is not only checked by the library that wrote it
        using var certificate = System.Security.Cryptography.X509Certificates.X509Certificate2.CreateFromPem(result.Value.Data);

        Assert.That(
            certificate.GetNameInfo(System.Security.Cryptography.X509Certificates.X509NameType.UpnName, false),
            Is.EqualTo("alice@example.com"));
    }

    [Test]
    public async Task OtherKinds_KeepTheirEncoding_BesideAUserPrincipal()
    {
        var names = await IssueAndReadNamesAsync(
            San(SanKind.Dns, "host.example.com"),
            San(SanKind.Email, "alice@example.com"),
            San(SanKind.IpAddress, "192.168.1.10"),
            San(SanKind.Uri, "https://example.com/alice"),
            San(SanKind.UserPrincipal, "alice@example.com"));

        Assert.That(names.Select(n => n.TagNo), Is.EqualTo(new[]
        {
            GeneralName.DnsName,
            GeneralName.Rfc822Name,
            GeneralName.IPAddress,
            GeneralName.UniformResourceIdentifier,
            GeneralName.OtherName
        }));
        Assert.That(((IAsn1String)names[0].Name).GetString(), Is.EqualTo("host.example.com"));
        Assert.That(((IAsn1String)names[1].Name).GetString(), Is.EqualTo("alice@example.com"));
        Assert.That(((Asn1OctetString)names[2].Name).GetOctets(), Is.EqualTo(new byte[] { 192, 168, 1, 10 }));
        Assert.That(((IAsn1String)names[3].Name).GetString(), Is.EqualTo("https://example.com/alice"));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("alice")]
    [TestCase("@example.com")]
    [TestCase("alice@")]
    [TestCase("alice@one@two")]
    [TestCase("ali ce@example.com")]
    [TestCase("alice@example.com\n")]
    public async Task MalformedUserPrincipal_IsInvalid_AndNothingIsCreated(string? upn)
    {
        var result = await _certificates.IssueCertificateAsync(Request(San(SanKind.UserPrincipal, upn)));

        Assert.That(result.Status, Is.EqualTo(ResultStatus.Invalid));
        Assert.That(result.Error, Does.Contain("user principal name").IgnoreCase);
        Assert.That(_keys.Count, Is.Zero, "no key was generated");
        Assert.That(await _certificateRepo.GetAllAsync(), Is.Empty, "nothing was issued");
    }

    private static SubjectAlternativeName San(SanKind kind, string? name) => new() { Kind = kind, Name = name };

    private async Task<GeneralName[]> IssueAndReadNamesAsync(params SubjectAlternativeName[] names)
    {
        var result = await _certificates.IssueCertificateAsync(Request(names));
        Assert.That(result.IsSuccess, Is.True, result.Error);

        // Parsed back from the stored PEM, so this is what a relying party would read
        var certificate = new X509CertificateParser().ReadCertificate(System.Text.Encoding.ASCII.GetBytes(result.Value.Data));
        var extension = certificate.GetExtensionValue(X509Extensions.SubjectAlternativeName);

        return GeneralNames.GetInstance(X509ExtensionUtilities.FromExtensionValue(extension)).GetNames();
    }

    private static CertificateRequest Request(params SubjectAlternativeName[] names)
    {
        return new CertificateRequest
        {
            CertificateKeyUsageFlags = [(int)CertificateKeyUsage.DigitalSignature],
            Curve = EllipticCurve.P256,
            ExtendedKeyUsages = [KeyPurposeOids.ClientAuthentication],
            IsCaCertificate = false,
            KeyAlgorithm = Algorithm.EllipticCurve,
            Name = "leaf",
            NotAfter = DateTime.UtcNow.AddYears(1),
            NotBefore = DateTime.UtcNow.AddMinutes(-1),
            RequestedBySlug = "tester",
            Subject = new DistinguishedName { CommonName = "Alice" },
            SubjectAlternativeNames = [.. names]
        };
    }
}
