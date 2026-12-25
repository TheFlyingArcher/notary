using Notary.Contract;
using Notary.Profiles;
using Notary.Service;
using Org.BouncyCastle.Asn1.Sec;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Crypto.Operators;
using Org.BouncyCastle.Pkcs;
using Org.BouncyCastle.X509;
using PemEncoding = System.Security.Cryptography.PemEncoding;

namespace Notary.Test;

/// <summary>
/// Issues real certificates from real certificate signing requests
/// </summary>
public class CsrIssuanceTest
{
    private static readonly AsymmetricCipherKeyPair _p256 = EcKey(EllipticCurve.P256);
    private static readonly AsymmetricCipherKeyPair _p384 = EcKey(EllipticCurve.P384);
    private static readonly AsymmetricCipherKeyPair _rsa3072 = RsaKey(3072);

    private IssuanceHarness _notary;
    private CertificateAuthority _root;
    private CertificateAuthority _ca;

    [SetUp]
    public async Task SetUp()
    {
        _notary = new IssuanceHarness();
        _root = await _notary.CreateAsync(IssuanceHarness.NewCa(CaPurpose.Root));
        _ca = await _notary.CreateAsync(IssuanceHarness.NewCa(CaPurpose.UserLogin, _root));
    }

    private static IEnumerable<TestCaseData> Keys()
    {
        yield return new TestCaseData(_p256).SetArgDisplayNames("P-256");
        yield return new TestCaseData(_p384).SetArgDisplayNames("P-384");
        yield return new TestCaseData(_rsa3072).SetArgDisplayNames("RSA 3072");
    }

    [TestCaseSource(nameof(Keys))]
    public async Task Certificate_HoldsExactlyTheRequestedKey_AndNoKeyIsStored(AsymmetricCipherKeyPair key)
    {
        int keys = _notary.Keys.Count;

        var issued = await IssueAsync(Request(key));

        Assert.That(EncodedKey(Parse(issued).GetPublicKey()), Is.EqualTo(EncodedKey(key.Public)));
        Assert.That(_notary.Keys.Count, Is.EqualTo(keys));
        var stored = await _notary.CertificateRepo.GetAsync(issued.Slug);
        Assert.That(stored.KeySlug, Is.Null);
        Assert.That(stored.HasStoredKey, Is.False);
    }

    [Test]
    public async Task Certificate_CarriesTheCallersNames_NotTheRequests()
    {
        var issued = await IssueAsync(Request(_p256, subject: "CN=from the request") with
        {
            Subject = new DistinguishedName { CommonName = "Alice" },
            SubjectAlternativeNames = [new SubjectAlternativeName { Kind = SanKind.UserPrincipal, Name = "alice@example.com" }]
        });

        var certificate = Parse(issued);
        Assert.That(certificate.SubjectDN.ToString(), Is.EqualTo("CN=Alice"));
        Assert.That(certificate.GetExtensionValue(X509Extensions.SubjectAlternativeName), Is.Not.Null);
        Assert.That(issued.Name, Is.EqualTo("card"));
        Assert.That(issued.CreatedBySlug, Is.EqualTo("tester"));
    }

    [Test]
    public async Task Certificate_MatchesOrdinaryIssuanceApartFromItsKey()
    {
        var profile = CaProfileCatalog.Resolve(_ca);
        var ordinary = await _notary.Certificates.IssueCertificateAsync(new CertificateRequest
        {
            CertificateKeyUsageFlags = [.. profile.GetLeafKeyUsages(Algorithm.EllipticCurve).Select(u => (int)u)],
            Curve = EllipticCurve.P256,
            ExtendedKeyUsages = [.. profile.LeafExtendedKeyUsages],
            KeyAlgorithm = Algorithm.EllipticCurve,
            Name = "ordinary",
            NotAfter = DateTime.UtcNow.AddDays(30),
            NotBefore = DateTime.UtcNow,
            ParentCertificateSlug = _ca.CertificateSlug,
            RequestedBySlug = "tester",
            Subject = new DistinguishedName { CommonName = "Alice" },
            SubjectAlternativeNames = []
        });
        Assert.That(ordinary.IsSuccess, Is.True, ordinary.Error);

        var expected = Parse(ordinary.Value);
        var stored = await IssueAsync(Request(_p256));
        var actual = Parse(stored);
        var issuer = Parse(await _notary.CertificateRepo.GetAsync(_ca.CertificateSlug));

        actual.Verify(issuer.GetPublicKey());
        Assert.That(actual.IssuerDN.Equivalent(issuer.SubjectDN, true), Is.True);
        Assert.That(actual.SigAlgOid, Is.EqualTo(expected.SigAlgOid));
        Assert.That(actual.GetNonCriticalExtensionOids(), Is.EquivalentTo(expected.GetNonCriticalExtensionOids()));
        Assert.That(actual.GetCriticalExtensionOids(), Is.EquivalentTo(expected.GetCriticalExtensionOids()));
        foreach (var oid in new[]
        {
            X509Extensions.AuthorityKeyIdentifier, X509Extensions.BasicConstraints, X509Extensions.KeyUsage,
            X509Extensions.ExtendedKeyUsage, X509Extensions.CrlDistributionPoints
        })
        {
            Assert.That(actual.GetExtensionValue(oid), Is.EqualTo(expected.GetExtensionValue(oid)), oid.Id);
        }

        var ski = SubjectKeyIdentifier.GetInstance(Org.BouncyCastle.X509.Extension.X509ExtensionUtilities.FromExtensionValue(
            actual.GetExtensionValue(X509Extensions.SubjectKeyIdentifier)));
        Assert.That(ski.GetKeyIdentifier(), Is.EqualTo(new SubjectKeyIdentifier(SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(_p256.Public)).GetKeyIdentifier()));
        Assert.That(stored.IssuingSlug, Is.EqualTo(_ca.CertificateSlug));
        Assert.That(actual.NotBefore, Is.EqualTo(DateTime.UtcNow).Within(TimeSpan.FromMinutes(1)));
        Assert.That(stored.NotBefore, Is.EqualTo(actual.NotBefore).Within(TimeSpan.FromSeconds(5)));
    }

    // An EC key cannot encipher, so the same CA gives the two kinds of key different usages
    [TestCase(false)]
    [TestCase(true)]
    public async Task PurposeCa_SetsTheUsagesForTheKindOfKey(bool rsa)
    {
        var smime = await _notary.CreateAsync(IssuanceHarness.NewCa(CaPurpose.Smime, _root));

        var issued = await IssueAsync(Request(rsa ? _rsa3072 : _p256) with { CaSlug = smime.Slug });

        var expected = CaProfileCatalog.Resolve(smime).GetLeafKeyUsages(rsa ? Algorithm.RSA : Algorithm.EllipticCurve);
        Assert.That(UsageFlags(issued), Is.EqualTo(expected.Aggregate(0, (all, u) => all | (int)u)));
        Assert.That(issued.ExtendedKeyUsages, Is.EqualTo(new[] { KeyPurposeOids.EmailProtection }));
    }

    [Test]
    public async Task PurposeCa_RefusesChosenUsages()
    {
        await AssertRefusedAsync(Request(_p256) with { KeyUsages = [CertificateKeyUsage.DigitalSignature] }, "cannot be chosen");
        await AssertRefusedAsync(Request(_p256) with { ExtendedKeyUsages = [KeyPurposeOids.ClientAuthentication] }, "cannot be chosen");
    }

    [Test]
    public async Task CustomCa_UsesTheChosenUsages()
    {
        var custom = await CreateCustomCaAsync();

        var issued = await IssueAsync(Request(_p256) with
        {
            CaSlug = custom.Slug,
            KeyUsages = [CertificateKeyUsage.DigitalSignature],
            ExtendedKeyUsages = [KeyPurposeOids.ClientAuthentication]
        });

        Assert.That(UsageFlags(issued), Is.EqualTo((int)CertificateKeyUsage.DigitalSignature));
        Assert.That(issued.ExtendedKeyUsages, Is.EqualTo(new[] { KeyPurposeOids.ClientAuthentication }));
    }

    [TestCase(new CertificateKeyUsage[0], KeyPurposeOids.ClientAuthentication, "at least one key usage")]
    [TestCase(new[] { CertificateKeyUsage.DigitalSignature, CertificateKeyUsage.KeyCertSign }, KeyPurposeOids.ClientAuthentication, "Only a certificate authority")]
    [TestCase(new[] { CertificateKeyUsage.CrlSign }, KeyPurposeOids.ClientAuthentication, "Only a certificate authority")]
    [TestCase(new[] { CertificateKeyUsage.KeyEncipherment }, KeyPurposeOids.ClientAuthentication, "Elliptic Curve")]
    [TestCase(new[] { CertificateKeyUsage.DigitalSignature }, KeyPurposeOids.CodeSigning, "not permitted")]
    public async Task CustomCa_RefusesUsagesItCannotGive(CertificateKeyUsage[] keyUsages, string extendedKeyUsage, string reason)
    {
        var custom = await CreateCustomCaAsync();

        await AssertRefusedAsync(
            Request(_p256) with { CaSlug = custom.Slug, KeyUsages = keyUsages, ExtendedKeyUsages = [extendedKeyUsage] },
            reason);
    }

    [TestCase(RevocationReason.KeyCompromized)]
    [TestCase(RevocationReason.CertificateHold)]
    public async Task RevokedCa_IsRefused(RevocationReason reason)
    {
        await RevokeAsync(_ca.CertificateSlug, reason);

        await AssertRefusedAsync(Request(_p256), "revoked or on hold");
    }

    [Test]
    public async Task CaBelowOneOnHold_IsRefused()
    {
        await RevokeAsync(_root.CertificateSlug, RevocationReason.CertificateHold);

        await AssertRefusedAsync(Request(_p256), "revoked or on hold");
    }

    [Test]
    public async Task ExpiredCa_IsRefused()
    {
        await _notary.ChangeCertificateAsync(_ca.CertificateSlug, c => c.NotAfter = DateTime.UtcNow.AddDays(-1));

        await AssertRefusedAsync(Request(_p256), "expired");
    }

    [Test]
    public async Task CaWhoseCertificateIsNotACa_IsRefused()
    {
        await _notary.ChangeCertificateAsync(_ca.CertificateSlug, c => c.IsCaCertificate = false);

        await AssertRefusedAsync(Request(_p256), "not a certificate authority");
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("unknown")]
    public async Task MissingCa_IsRefused(string? caSlug)
    {
        await AssertRefusedAsync(Request(_p256) with { CaSlug = caSlug! }, "not found");
    }

    [Test]
    public async Task CaThatDoesNotIssueCertificates_IsRefused()
    {
        await AssertRefusedAsync(Request(_p256) with { CaSlug = _root.Slug }, "does not issue");

        _ca.IsIssuer = false;
        await _notary.CaRepo.SaveAsync(_ca);
        await AssertRefusedAsync(Request(_p256), "does not issue");
    }

    [Test]
    public async Task KeyWeakerThanTheCa_IsRefused()
    {
        var strong = await _notary.CreateAsync(IssuanceHarness.NewCa(CaPurpose.UserLogin, _root, curve: EllipticCurve.P384));

        await AssertRefusedAsync(Request(_p256) with { CaSlug = strong.Slug }, "at least as strong");
    }

    [Test]
    public async Task KeyOfANotaryCa_IsRefused()
    {
        var root = await _notary.CertificateRepo.GetAsync(_root.CertificateSlug);

        await AssertRefusedAsync(Request(await _notary.Keys.GetKeyPairAsync(root.KeySlug)), "certificate authorities");
    }

    [Test]
    public async Task KeyOfANotaryCa_IsRefused_WhenItsCertificateSpellsOutTheCurve()
    {
        // The same key as _p256, in a CA certificate with explicit curve parameters
        var named = SecNamedCurves.GetByOid(SecObjectIdentifiers.SecP256r1);
        var domain = new ECDomainParameters(named.Curve, named.G, named.N, named.H);
        var publicKey = new ECPublicKeyParameters(((ECPublicKeyParameters)_p256.Public).Q, domain);
        Assert.That(EncodedKey(publicKey), Is.Not.EqualTo(EncodedKey(_p256.Public)), "the encodings must differ for this to test anything");
        await SaveCaCertificateAsync(publicKey);

        await AssertRefusedAsync(Request(_p256), "certificate authorities");
    }

    [Test]
    public async Task UnreadableCaCertificate_StopsTheIssue()
    {
        await _notary.CertificateRepo.SaveAsync(new Certificate { Slug = "bad", Name = "bad", Data = "damaged", IsCaCertificate = true });

        await AssertRefusedAsync(Request(_p256), "could not be read");
    }

    [Test]
    public async Task UnreadableLeafCertificate_IsSkipped()
    {
        await _notary.CertificateRepo.SaveAsync(new Certificate { Slug = "bad", Name = "bad", Data = "damaged" });

        await IssueAsync(Request(_p256));
    }

    [Test]
    public async Task KeyReportedCompromised_IsRefused_EvenByAnotherCa()
    {
        var other = await _notary.CreateAsync(IssuanceHarness.NewCa(CaPurpose.Smime, _root));
        var first = await IssueAsync(Request(_p256));
        await RevokeAsync(first.Slug, RevocationReason.KeyCompromized);

        await AssertRefusedAsync(Request(_p256) with { CaSlug = other.Slug }, "reported compromised");
    }

    [Test]
    public async Task SameKey_CanBeCertifiedAgain_ForRenewalOrAfterAnotherKindOfRevocation()
    {
        var first = await IssueAsync(Request(_p256));
        var renewed = await IssueAsync(Request(_p256));
        await RevokeAsync(first.Slug, RevocationReason.Superceded);
        var third = await IssueAsync(Request(_p256));

        Assert.That(new[] { first.SerialNumber, renewed.SerialNumber, third.SerialNumber }, Is.Unique);
        Assert.That(new[] { first.Slug, renewed.Slug, third.Slug }, Is.Unique);
    }

    [Test]
    public async Task RequestThatWasChanged_IsRefused()
    {
        var csr = Csr(_p256, "CN=Alice");
        int name = csr.AsSpan().IndexOf("Alice"u8);
        csr[name] = (byte)'B';

        await AssertRefusedAsync(Request(_p256) with { Csr = csr }, "signature");
    }

    [Test]
    public async Task InvalidDetails_AreRefused()
    {
        await AssertRefusedAsync(Request(_p256) with { Name = " " }, "name");
        await AssertRefusedAsync(Request(_p256) with { Subject = null! }, "subject");
        await AssertRefusedAsync(Request(_p256) with { NotAfter = _ca.NotAfter.AddDays(1) }, "cannot extend beyond");
        await AssertRefusedAsync(Request(_p256) with { NotAfter = DateTime.UtcNow.AddDays(-1) }, "must end after");
        await AssertRefusedAsync(
            Request(_p256) with { SubjectAlternativeNames = [new SubjectAlternativeName { Kind = SanKind.UserPrincipal, Name = "alice" }] },
            "user principal name");
        await AssertRefusedAsync(
            Request(_p256) with { SubjectAlternativeNames = [new SubjectAlternativeName { Kind = SanKind.IpAddress, Name = "10.0.0" }] },
            "not an IP address");
    }

    [Test]
    public async Task Cancelled_SavesNothing()
    {
        int before = (await _notary.CertificateRepo.GetAllAsync()).Count;

        Assert.CatchAsync<OperationCanceledException>(() => _notary.Certificates.IssueFromCsrAsync(Request(_p256), new CancellationToken(true)));

        Assert.That(await _notary.CertificateRepo.GetAllAsync(), Has.Count.EqualTo(before));
    }

    [Test]
    public void ReadCsr_ReportsWhatTheRequestHolds()
    {
        var csr = _notary.Certificates.ReadCsr(Csr(_p256, "CN=Alice"));

        Assert.That(csr.IsSuccess, Is.True, csr.Error);
        Assert.That(csr.Value.Subject.CommonName, Is.EqualTo("Alice"));
    }

    private CsrIssueRequest Request(AsymmetricCipherKeyPair key, string subject = "CN=Alice") => new(
        Csr(key, subject),
        _ca.Slug,
        "card",
        new DistinguishedName { CommonName = "Alice" },
        [],
        DateTime.UtcNow.AddDays(30),
        [],
        [],
        "tester");

    private async Task<Certificate> IssueAsync(CsrIssueRequest request)
    {
        var result = await _notary.Certificates.IssueFromCsrAsync(request);
        Assert.That(result.IsSuccess, Is.True, result.Error);

        return result.Value;
    }

    private async Task AssertRefusedAsync(CsrIssueRequest request, string reason)
    {
        int keys = _notary.Keys.Count;
        int certificates = (await _notary.CertificateRepo.GetAllAsync()).Count;

        var result = await _notary.Certificates.IssueFromCsrAsync(request);

        Assert.That(result.IsSuccess, Is.False, "a certificate was issued");
        Assert.That(result.Error, Does.Contain(reason));
        Assert.That(_notary.Keys.Count, Is.EqualTo(keys));
        Assert.That(await _notary.CertificateRepo.GetAllAsync(), Has.Count.EqualTo(certificates));
    }

    private async Task RevokeAsync(string certificateSlug, RevocationReason reason)
    {
        var result = await _notary.Revocations.RevokeCertificateAsync(certificateSlug, reason, "tester");
        Assert.That(result.IsSuccess, Is.True, result.Error);
    }

    private async Task<CertificateAuthority> CreateCustomCaAsync()
    {
        var custom = IssuanceHarness.NewCa(CaPurpose.Custom, _root);
        custom.CustomKeyUsages = [CertificateKeyUsage.KeyCertSign, CertificateKeyUsage.CrlSign];
        custom.CustomExtendedKeyUsages = [KeyPurposeOids.ClientAuthentication];

        return await _notary.CreateAsync(custom);
    }

    private async Task SaveCaCertificateAsync(AsymmetricKeyParameter publicKey)
    {
        var name = new X509Name("CN=old CA");
        var generator = new X509V3CertificateGenerator();
        generator.SetSerialNumber(BigInteger.One);
        generator.SetIssuerDN(name);
        generator.SetSubjectDN(name);
        generator.SetNotBefore(DateTime.UtcNow.AddDays(-1));
        generator.SetNotAfter(DateTime.UtcNow.AddDays(1));
        generator.SetPublicKey(publicKey);
        var certificate = generator.Generate(new Asn1SignatureFactory("SHA256WITHECDSA", _p256.Private));

        await _notary.CertificateRepo.SaveAsync(new Certificate
        {
            Data = PemEncoding.WriteString("CERTIFICATE", certificate.GetEncoded()),
            IsCaCertificate = true,
            Name = "old CA",
            Slug = "old-ca"
        });
    }

    private static byte[] Csr(AsymmetricCipherKeyPair key, string subject) => new Pkcs10CertificationRequest(
        new Asn1SignatureFactory(key.Private is RsaKeyParameters ? "SHA256WITHRSA" : "SHA256WITHECDSA", key.Private),
        new X509Name(subject),
        key.Public,
        null).GetDerEncoded();

    private static X509Certificate Parse(Certificate certificate) =>
        new X509CertificateParser().ReadCertificate(System.Text.Encoding.ASCII.GetBytes(certificate.Data));

    private static int UsageFlags(Certificate certificate) =>
        KeyUsage.GetInstance(Org.BouncyCastle.X509.Extension.X509ExtensionUtilities.FromExtensionValue(
            Parse(certificate).GetExtensionValue(X509Extensions.KeyUsage))).IntValue;

    private static byte[] EncodedKey(AsymmetricKeyParameter key) =>
        SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(key).GetDerEncoded();

    private static AsymmetricCipherKeyPair EcKey(EllipticCurve curve)
    {
        var generator = new ECKeyPairGenerator();
        generator.Init(new ECKeyGenerationParameters(
            curve == EllipticCurve.P384 ? SecObjectIdentifiers.SecP384r1 : SecObjectIdentifiers.SecP256r1, new SecureRandom()));
        return generator.GenerateKeyPair();
    }

    private static AsymmetricCipherKeyPair RsaKey(int bits)
    {
        var generator = new RsaKeyPairGenerator();
        generator.Init(new KeyGenerationParameters(new SecureRandom(), bits));
        return generator.GenerateKeyPair();
    }
}
