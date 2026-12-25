using Notary.Configuration;
using Notary.Contract;
using Notary.Profiles;
using Notary.Interface.Service;
using Notary.Service;

namespace Notary.Test;

/// <summary>
/// The real issuing services over in-memory storage, for tests that need a chain of CAs
/// </summary>
internal sealed class IssuanceHarness
{
    /// <param name="attestationVerifier">Replaces the one that trusts Yubico, for tests that need an attestation to pass</param>
    public IssuanceHarness(IYubiKeyAttestationVerifier? attestationVerifier = null)
    {
        var config = new NotaryConfiguration();
        var baseUrlProvider = new Mock<ICrlBaseUrlProvider>();
        baseUrlProvider.Setup(p => p.GetCrlBaseUrl()).Returns("http://pki.test/api/crl");
        var log = new Mock<ILog>().Object;

        Certificates = new CertificateService(config, Keys, CertificateRepo, CaRepo, RevocationRepo, baseUrlProvider.Object, attestationVerifier ?? new YubiKeyAttestationVerifier(log), log);
        Authorities = new CertificateAuthorityService(CaRepo, Certificates, config, log);
        Revocations = new CertificateRevokeService(RevocationRepo, new FakeCrlRepository(), Certificates, Keys, log, config);
    }

    public FakeKeyService Keys { get; } = new();

    public FakeCertificateRepository CertificateRepo { get; } = new();

    public FakeCertificateAuthorityRepository CaRepo { get; } = new();

    public FakeRevocationRepository RevocationRepo { get; } = new();

    public CertificateService Certificates { get; }

    public CertificateAuthorityService Authorities { get; }

    public CertificateRevokeService Revocations { get; }

    public static CertificateAuthority NewCa(CaPurpose purpose, CertificateAuthority? parent = null, Algorithm algorithm = Algorithm.EllipticCurve, EllipticCurve curve = EllipticCurve.P256) => new()
    {
        Active = true,
        Created = DateTime.UtcNow,
        CreatedBySlug = "tester",
        DistinguishedName = new DistinguishedName { CommonName = $"{purpose} {Guid.NewGuid():N}" },
        IsIssuer = purpose != CaPurpose.Root,
        KeyAlgorithm = algorithm,
        KeyCurve = algorithm == Algorithm.EllipticCurve ? curve : null,
        KeyLength = algorithm == Algorithm.RSA ? 2048 : null,
        Name = $"{purpose} CA",
        NotAfter = parent?.NotAfter ?? DateTime.UtcNow.AddYears(10),
        NotBefore = parent?.NotBefore ?? DateTime.UtcNow.AddMinutes(-5),
        ParentCaSlug = parent?.Slug,
        Purpose = purpose
    };

    public async Task<CertificateAuthority> CreateAsync(CertificateAuthority ca)
    {
        var result = await Authorities.CreateAsync(ca, "tester");
        Assert.That(result.IsSuccess, Is.True, result.Error);

        return result.Value;
    }

    /// <summary>
    /// Change a stored certificate, to stand for time passing or bad data
    /// </summary>
    public async Task ChangeCertificateAsync(string slug, Action<Certificate> change)
    {
        var certificate = await CertificateRepo.GetAsync(slug);
        change(certificate);
        await CertificateRepo.SaveAsync(certificate);
    }

    public Task<Result<Certificate>> IssueLeafAsync(string issuerSlug, DateTime? notBefore = null, DateTime? notAfter = null) =>
        Certificates.IssueCertificateAsync(new CertificateRequest
        {
            CertificateKeyUsageFlags = [(int)CertificateKeyUsage.DigitalSignature],
            Curve = EllipticCurve.P256,
            ExtendedKeyUsages = [KeyPurposeOids.ServerAuthentication],
            KeyAlgorithm = Algorithm.EllipticCurve,
            Name = "leaf",
            NotAfter = notAfter ?? DateTime.UtcNow.AddDays(30),
            NotBefore = notBefore ?? DateTime.UtcNow,
            ParentCertificateSlug = issuerSlug,
            RequestedBySlug = "tester",
            Subject = new DistinguishedName { CommonName = "leaf.example" },
            SubjectAlternativeNames = []
        });
}
