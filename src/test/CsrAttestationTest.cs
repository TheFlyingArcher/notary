using System.Text;
using Notary.Contract;
using Notary.Profiles;
using Notary.Service;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Crypto.Operators;
using Org.BouncyCastle.Pkcs;
using Org.BouncyCastle.X509;
using static Notary.Test.YubiKeyStandIn;

namespace Notary.Test;

/// <summary>
/// A certificate may only claim that its key is on a YubiKey if that was proven for that very key
/// </summary>
public class CsrAttestationTest
{
    private IssuanceHarness _notary;
    private CertificateAuthority _ca;

    [SetUp]
    public async Task SetUp()
    {
        _notary = new IssuanceHarness(CreateVerifier());
        var root = await _notary.CreateAsync(IssuanceHarness.NewCa(CaPurpose.Root));
        _ca = await _notary.CreateAsync(IssuanceHarness.NewCa(CaPurpose.UserLogin, root));
    }

    [Test]
    public async Task VerifiedAttestation_IsSavedWithTheCertificate()
    {
        var before = DateTime.UtcNow;

        var stored = await IssueAsync(Files(Attest(NewerDevice), NewerDevice.Certificate));

        Assert.That(stored.Attestation.YubiKey, Is.EqualTo(new YubiKeyAttestation(
            12345678, new Version(5, 7, 4), "9a", PivPinPolicy.Always, PivTouchPolicy.Cached, YubiKeyFormFactor.UsbCKeychain)));
        Assert.That(stored.Attestation.VerifiedAt, Is.InRange(before, DateTime.UtcNow));
        Assert.That(stored.HasStoredKey, Is.False);
    }

    [Test]
    public async Task NoAttestation_ClaimsNothing()
    {
        var stored = await IssueAsync(null);

        Assert.That(stored.Attestation, Is.Null);
    }

    // Anyone who sees the certificate could otherwise recognize the device
    [Test]
    public async Task IssuedCertificate_DoesNotIdentifyTheYubiKey()
    {
        var with = Parse(await IssueAsync(Files(Attest(NewerDevice), NewerDevice.Certificate)));
        var without = Parse(await IssueAsync(null));

        Assert.That(with.GetNonCriticalExtensionOids().Concat(with.GetCriticalExtensionOids()),
            Is.EquivalentTo(without.GetNonCriticalExtensionOids().Concat(without.GetCriticalExtensionOids())));
        Assert.That(Convert.ToHexString(with.GetEncoded()), Does.Not.Contain(Convert.ToHexString(new Org.BouncyCastle.Asn1.DerInteger(12345678).GetDerEncoded())));
        Assert.That(with.SubjectDN.ToString(), Is.EqualTo(without.SubjectDN.ToString()));
    }

    private static IEnumerable<TestCaseData> Refused()
    {
        var attestation = Attest(NewerDevice).GetEncoded();
        var device = NewerDevice.Certificate.GetEncoded();
        var untrusted = Ca(DeviceName, null);

        yield return new TestCaseData(attestation, Array.Empty<byte>(), "device certificate is empty").SetArgDisplayNames("no device certificate");
        yield return new TestCaseData(Array.Empty<byte>(), device, "attestation certificate is empty").SetArgDisplayNames("no attestation");
        yield return new TestCaseData(null, null, "is empty").SetArgDisplayNames("neither");
        yield return new TestCaseData(Attest(NewerDevice, key: EcKey().Public).GetEncoded(), device, "different key").SetArgDisplayNames("another key");
        yield return new TestCaseData(Attest(untrusted).GetEncoded(), untrusted.Certificate.GetEncoded(), "Yubico CA").SetArgDisplayNames("untrusted device");
        yield return new TestCaseData("nonsense"u8.ToArray(), device, "not a valid certificate").SetArgDisplayNames("nonsense");
    }

    [TestCaseSource(nameof(Refused))]
    public async Task FailedAttestation_IssuesNothing(byte[]? attestation, byte[]? device, string reason)
    {
        var files = new YubiKeyAttestationFiles(attestation!, device!);
        int certificates = (await _notary.CertificateRepo.GetAllAsync()).Count;

        var check = _notary.Certificates.CheckAttestation(Csr(), files);
        var result = await _notary.Certificates.IssueFromCsrAsync(Request(files));

        Assert.That(check.Error, Does.Contain(reason));
        Assert.That(result.Status, Is.EqualTo(ResultStatus.Invalid));
        Assert.That(result.Error, Is.EqualTo(check.Error), "the page shows the same reason before and after submitting");
        Assert.That((await _notary.CertificateRepo.GetAllAsync()).Count, Is.EqualTo(certificates));
    }

    [Test]
    public async Task PassingTheCheckFirst_DoesNotCoverOtherFiles()
    {
        var good = Files(Attest(NewerDevice), NewerDevice.Certificate);
        Assert.That(_notary.Certificates.CheckAttestation(Csr(), good).IsSuccess, Is.True);

        var result = await _notary.Certificates.IssueFromCsrAsync(Request(Files(Attest(NewerDevice, key: EcKey().Public), NewerDevice.Certificate)));

        Assert.That(result.IsSuccess, Is.False);
    }

    [Test]
    public void CheckingAgainstADamagedCsr_SaysSo()
    {
        var check = _notary.Certificates.CheckAttestation([1, 2, 3], Files(Attest(NewerDevice), NewerDevice.Certificate));

        Assert.That(check.Error, Does.Contain("certificate signing request"));
    }

    [Test]
    public async Task OtherCertificates_HaveNoAttestation()
    {
        await _notary.IssueLeafAsync(_ca.CertificateSlug);

        Assert.That((await _notary.CertificateRepo.GetAllAsync()).Select(c => c.Attestation), Is.All.Null);
    }

    [TestCase("5.4.3", Algorithm.EllipticCurve, true)]
    [TestCase("5.6.9", Algorithm.EllipticCurve, true)]
    [TestCase("5.7.0", Algorithm.EllipticCurve, false)]
    [TestCase("5.8.0", Algorithm.EllipticCurve, false)]
    [TestCase("5.4.3", Algorithm.RSA, false)]
    public void KeyAtRisk_IsEllipticCurveBeforeFirmware57(string firmware, Algorithm algorithm, bool expected)
    {
        var yubiKey = new YubiKeyAttestation(1, Version.Parse(firmware), "9a", PivPinPolicy.Once, PivTouchPolicy.Never, null);

        Assert.That(yubiKey.IsKeyAtRisk(algorithm), Is.EqualTo(expected));
    }

    private async Task<Certificate> IssueAsync(YubiKeyAttestationFiles? files)
    {
        var result = await _notary.Certificates.IssueFromCsrAsync(Request(files));
        Assert.That(result.IsSuccess, Is.True, result.Error);

        return await _notary.CertificateRepo.GetAsync(result.Value.Slug);
    }

    private CsrIssueRequest Request(YubiKeyAttestationFiles? files) => new(
        Csr(), _ca.Slug, "card", new DistinguishedName { CommonName = "Alice" }, [], DateTime.UtcNow.AddDays(30), [], [], "tester", files);

    private static byte[] Csr() => new Pkcs10CertificationRequest(
        new Asn1SignatureFactory("SHA256WITHECDSA", AttestedKey.Private), new X509Name("CN=Alice"), AttestedKey.Public, null).GetDerEncoded();

    private static YubiKeyAttestationFiles Files(X509Certificate attestation, X509Certificate device) =>
        new(attestation.GetEncoded(), device.GetEncoded());

    private static X509Certificate Parse(Certificate certificate) =>
        new X509CertificateParser().ReadCertificate(Encoding.ASCII.GetBytes(certificate.Data));
}
