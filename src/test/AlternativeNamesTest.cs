using Notary.Contract;
using Notary.Profiles;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.X509;
using Org.BouncyCastle.X509.Extension;

namespace Notary.Test;

/// <summary>
/// An alternative name that cannot be written to a certificate is refused before a key is made
/// </summary>
public class AlternativeNamesTest
{
    [TestCase(SanKind.Dns, "a.example")]
    [TestCase(SanKind.Dns, "*.a.example")]
    [TestCase(SanKind.Dns, "xn--bcher-kva.example")]
    [TestCase(SanKind.Email, "alice@example.com")]
    [TestCase(SanKind.Uri, "https://a.example/x?y=z")]
    [TestCase(SanKind.UserPrincipal, "alice@example.com")]
    [TestCase(SanKind.IpAddress, "192.0.2.1")]
    [TestCase(SanKind.IpAddress, "2001:db8::1")]
    public void ValidName_IsAccepted(SanKind kind, string name)
    {
        var result = AlternativeNames.Check(Name(kind, name));

        Assert.That(result.IsSuccess, Is.True, result.Error);
    }

    [TestCase(SanKind.Dns, null)]
    [TestCase(SanKind.Dns, "")]
    [TestCase(SanKind.Uri, " ")]
    [TestCase(SanKind.IpAddress, "")]
    [TestCase(SanKind.Dns, "bücher.example")]
    [TestCase(SanKind.Dns, "a.example b.example")]
    [TestCase(SanKind.Dns, "a.example\n")]
    [TestCase(SanKind.Email, "ü@example.com")]
    [TestCase(SanKind.UserPrincipal, "alice")]
    [TestCase(SanKind.IpAddress, "not-an-ip")]
    [TestCase(SanKind.IpAddress, "192.0.2.256")]
    [TestCase(SanKind.IpAddress, "192.0.2")]
    [TestCase(SanKind.IpAddress, "192.0.2.010")]
    [TestCase(SanKind.IpAddress, "192.0.2.0/24")]
    [TestCase(SanKind.IpAddress, "fe80::1%3")]
    [TestCase(SanKind.IpAddress, "[2001:db8::1]")]
    public void InvalidName_IsRefused(SanKind kind, string? name)
    {
        Assert.That(AlternativeNames.Check(Name(kind, name)).Status, Is.EqualTo(ResultStatus.Invalid));
    }

    [Test]
    public void MissingName_IsRefused()
    {
        Assert.That(AlternativeNames.Check(null).Status, Is.EqualTo(ResultStatus.Invalid));
    }

    [TestCase("192.0.2.1", "192.0.2.1")]
    [TestCase("2001:db8::1", "2001:db8::1")]
    [TestCase("2001:DB8:0:0:0:0:0:1", "2001:db8::1")]
    [TestCase("::", "::")]
    [TestCase("::ffff:192.0.2.1", "::ffff:192.0.2.1")]
    public async Task AcceptedIpAddress_IsWrittenAsThatAddress(string address, string expected)
    {
        var (notary, ca) = await CreateIssuerAsync();

        var issued = await IssueAsync(notary, ca, Name(SanKind.IpAddress, address));

        Assert.That(issued.IsSuccess, Is.True, issued.Error);
        var certificate = new X509CertificateParser().ReadCertificate(System.Text.Encoding.ASCII.GetBytes(issued.Value.Data));
        var names = GeneralNames.GetInstance(X509ExtensionUtilities.FromExtensionValue(
            certificate.GetExtensionValue(X509Extensions.SubjectAlternativeName))).GetNames();
        var written = Org.BouncyCastle.Asn1.Asn1OctetString.GetInstance(names.Single().Name).GetOctets();
        Assert.That(written, Is.EqualTo(System.Net.IPAddress.Parse(expected).GetAddressBytes()));
    }

    [TestCase(SanKind.IpAddress, "not-an-ip")]
    [TestCase(SanKind.Dns, "")]
    public async Task InvalidName_IsRefusedBeforeAKeyIsMade(SanKind kind, string name)
    {
        var (notary, ca) = await CreateIssuerAsync();
        int keys = notary.Keys.Count;

        var result = await IssueAsync(notary, ca, Name(kind, name));

        Assert.That(result.Status, Is.EqualTo(ResultStatus.Invalid));
        Assert.That(notary.Keys.Count, Is.EqualTo(keys));
    }

    private static SubjectAlternativeName Name(SanKind kind, string? name) => new() { Kind = kind, Name = name };

    private static async Task<(IssuanceHarness Notary, CertificateAuthority Ca)> CreateIssuerAsync()
    {
        var notary = new IssuanceHarness();
        var root = await notary.CreateAsync(IssuanceHarness.NewCa(CaPurpose.Root));

        return (notary, await notary.CreateAsync(IssuanceHarness.NewCa(CaPurpose.TlsSsl, root)));
    }

    private static Task<Result<Certificate>> IssueAsync(IssuanceHarness notary, CertificateAuthority ca, SubjectAlternativeName name) =>
        notary.Certificates.IssueCertificateAsync(new CertificateRequest
        {
            CertificateKeyUsageFlags = [(int)CertificateKeyUsage.DigitalSignature],
            Curve = EllipticCurve.P256,
            ExtendedKeyUsages = [KeyPurposeOids.ServerAuthentication],
            KeyAlgorithm = Algorithm.EllipticCurve,
            Name = "leaf",
            NotAfter = DateTime.UtcNow.AddDays(30),
            NotBefore = DateTime.UtcNow,
            ParentCertificateSlug = ca.CertificateSlug,
            Subject = new DistinguishedName { CommonName = "leaf" },
            SubjectAlternativeNames = [name]
        });
}
