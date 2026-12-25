using log4net;
using Moq;
using Notary.Contract;
using Notary.Service;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.Sec;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Operators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.X509;
using static Notary.Test.YubiKeyStandIn;
using PemEncoding = System.Security.Cryptography.PemEncoding;

namespace Notary.Test;

/// <summary>
/// A YubiKey attestation is trusted to say that a key is in hardware, so these cover the ways one could be forged
/// </summary>
public class YubiKeyAttestationVerifierTest
{
    // From a real YubiKey with firmware 5.4.3. Source: v2/piv/key_test.go in https://github.com/go-piv/piv-go,
    // Apache License 2.0
    private const string RealDevice = """
        -----BEGIN CERTIFICATE-----
        MIIC+jCCAeKgAwIBAgIJAKs/UIpBjg1uMA0GCSqGSIb3DQEBCwUAMCsxKTAnBgNV
        BAMMIFl1YmljbyBQSVYgUm9vdCBDQSBTZXJpYWwgMjYzNzUxMCAXDTE2MDMxNDAw
        MDAwMFoYDzIwNTIwNDE3MDAwMDAwWjAhMR8wHQYDVQQDDBZZdWJpY28gUElWIEF0
        dGVzdGF0aW9uMIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEA0zdJWGnk
        aLE8Rb+TP7iSffhJV9SJEp2Me4QcfVidgHqyIdo0lruBk69RF1nrmS3i+G1yyUh/
        ymAPZkcQCpms0E23Dmhue1VRpBedcsVtO/xSrfu0qAWTslp/k57ry6vkidrQU1cx
        l2KodH3KTmnZmaskQD8eGtxXwcmLOmhKem6GSqhN/3QznaDhZmVUAvUKSOaIzOxn
        2u1mDHhGwaHhR7dklsDwN7oni4WWX1GJXtzpB8j6JhoqyqXwSbq+ck54PfzUoOFd
        /2yKyFRDXnQvzbNL7+afbxBQQMxxo1e24DNE/cp+K09eT7Gh1Urao6meaSssN4aV
        FfmkhC2NapGKMQIDAQABoykwJzARBgorBgEEAYLECgMDBAMFBAMwEgYDVR0TAQH/
        BAgwBgEB/wIBADANBgkqhkiG9w0BAQsFAAOCAQEAJfOLOQYGyIMQ5y+sDkYz+e6G
        H8BqqiYL9VOC3U3KQX9mrtZnaIexqJOCQyCFOSvaTFJvOfNiCCKQuLbmS+Qn4znd
        nSitCsdJSFKskQP7hbXqUK01epb6iTuuko4w3V57YVudnniZBD2s4XoNcJ6BFizZ
        3iXQqRMaLVfFHS9Qx0iLZLcR2s29nIl6NI/qFdIgkyo07J5cPnBiD6wxQft8FdfR
        bgx9yrrjY0mvj/k5LRN6lab8lTolgI5luJtKNueq96LVkTkAzcCaJPQ9YQ4cxeU9
        OapsEeOk6xf5bRPtdf0WhEKthXywt9D0pSHhAI+fpLNe/VtlZpt3hn9aTbqSug==
        -----END CERTIFICATE-----
        """;

    private const string RealAttestation = """
        -----BEGIN CERTIFICATE-----
        MIICVTCCAT2gAwIBAgIQAU4Yg7Qnw9FZgMBEaJ7ZMzANBgkqhkiG9w0BAQsFADAh
        MR8wHQYDVQQDDBZZdWJpY28gUElWIEF0dGVzdGF0aW9uMCAXDTE2MDMxNDAwMDAw
        MFoYDzIwNTIwNDE3MDAwMDAwWjAlMSMwIQYDVQQDDBpZdWJpS2V5IFBJViBBdHRl
        c3RhdGlvbiA5YTBZMBMGByqGSM49AgEGCCqGSM49AwEHA0IABATzM3sJuwemL2Ha
        HkGIzmCVjUMreNIVrRLOvnbZjoVflk1eab/iLUlKzk/2jXTu9TISRg2dhyXcutct
        vnqr66yjTjBMMBEGCisGAQQBgsQKAwMEAwUEAzAUBgorBgEEAYLECgMHBAYCBADw
        DxQwEAYKKwYBBAGCxAoDCAQCAgEwDwYKKwYBBAGCxAoDCQQBBDANBgkqhkiG9w0B
        AQsFAAOCAQEAFX0hL5gi/g4ZM7vCH5kDAtma7eBp0LpbCzR313GGyBR7pJFtuj2l
        bWU+V3SFRihXBTDb8q+uvyCBqgz1szdZzrpfjqNkhEPfPNabxjxJxVoe6Gdcn115
        aduxfqqT2u+YIsERzaIIIisehLQkc/5zLkpocA6jbKBZnZWUBJIxuz4QmYTIf0O4
        HPE2o4JbAyGx/hRaqVvDgNeAz94ZFjb4Mp3RNbbdRUZB0ehrT/IGRJoHRu2HKFGM
        ylRJL2kjKPoEc4XHbCu+MfmAIrQ4Xseg85zyI7ThhYvAzktdLHhQyfYr4wrrLCN3
        oeTzmiqIHe9AataJXQ+mEQEEc9TNY23RFg==
        -----END CERTIFICATE-----
        """;

    [Test]
    public void RealYubiKey_IsAccepted_WithTheBundledCertificates()
    {
        var attestation = System.Text.Encoding.ASCII.GetBytes(RealAttestation);
        var key = System.Security.Cryptography.X509Certificates.X509Certificate2.CreateFromPem(RealAttestation).PublicKey.ExportSubjectPublicKeyInfo();

        var result = new YubiKeyAttestationVerifier(Mock.Of<ILog>())
            .Verify(attestation, System.Text.Encoding.ASCII.GetBytes(RealDevice), key);

        Assert.That(result.Error, Is.Null);
        Assert.That(result.Value, Is.EqualTo(new YubiKeyAttestation(
            15732500, new Version(5, 4, 3), "9a", PivPinPolicy.Once, PivTouchPolicy.Never, YubiKeyFormFactor.UsbCNano)));
    }

    // The indentation is what pasting from this file gives
    [Test]
    public void RealYubiKey_IsRefused_ForAnotherKey()
    {
        static byte[] Indented(string pem) => System.Text.Encoding.ASCII.GetBytes("        " + pem.ReplaceLineEndings("\r\n        "));

        var result = new YubiKeyAttestationVerifier(Mock.Of<ILog>())
            .Verify(Indented(RealAttestation), Indented(RealDevice), PublicKey(AttestedKey.Public));

        AssertRefused(result, "different key");
    }

    [Test]
    public void BothGenerations_AreAccepted([Values] bool newer, [Values] bool pem)
    {
        var device = newer ? NewerDevice : OlderDevice;

        var result = Verify(Attest(device), device.Certificate, pem);

        Assert.That(result.Error, Is.Null);
        Assert.That(result.Value, Is.EqualTo(new YubiKeyAttestation(
            12345678, new Version(5, 7, 4), "9a", PivPinPolicy.Always, PivTouchPolicy.Cached, YubiKeyFormFactor.UsbCKeychain)));
    }

    [TestCase("9a", "9a")]
    [TestCase("9c", "9c")]
    [TestCase("9d", "9d")]
    [TestCase("9e", "9e")]
    [TestCase("82", "82")]
    [TestCase("95", "95")]
    [TestCase("9A", "9a")]
    public void PivSlot_IsReported(string name, string expected)
    {
        var result = Verify(Attest(NewerDevice, slot: name), NewerDevice.Certificate);

        Assert.That(result.Value?.Slot, Is.EqualTo(expected), result.Error);
    }

    [TestCase("9b")]
    [TestCase("f9")]
    [TestCase("81")]
    [TestCase("96")]
    [TestCase("9a9a")]
    [TestCase("09a")]
    [TestCase("zz")]
    [TestCase("")]
    public void AnythingElse_IsNotASlot(string name) =>
        AssertRefused(Verify(Attest(NewerDevice, slot: name), NewerDevice.Certificate), "PIV slot");

    [Test]
    public void SubjectThatIsNotAnAttestation_IsRefused() =>
        AssertRefused(Verify(Issue("CN=Someone 9a", NewerDevice, AttestedKey.Public, Details()), NewerDevice.Certificate), "PIV slot");

    // The key in slot 9a belongs to its owner and can sign anything, and its genuine attestation leads back to Yubico
    [Test]
    public void AttestationForgedWithAnAttestedKey_IsRefused([Values] bool newer)
    {
        var device = newer ? NewerDevice : OlderDevice;
        var ownKey = EcKey();
        var genuine = new Issued(Attest(device, key: ownKey.Public), ownKey);
        var forged = Attest(genuine);

        AssertRefused(Verify(forged, genuine.Certificate), "Yubico CA");
        AssertRefused(Verify(forged, device.Certificate), "not made by the YubiKey");
    }

    [Test]
    public void RootThatOnlyHasYubicosName_IsRefused()
    {
        var device = Ca(DeviceName, Ca(OlderRoot, null), DeviceRsaKey);

        AssertRefused(Verify(Attest(device), device.Certificate), "not signed by Yubico");
    }

    [Test]
    public void DeviceFromAnotherIssuer_IsRefused()
    {
        var fido = Ca(DeviceName, FidoCa);
        var intermediate = Ca(DeviceName, IntermediateCa);
        var root = Ca(DeviceName, NewerRootCa);
        var own = Ca(DeviceName, null);

        Assert.Multiple(() =>
        {
            foreach (var device in new[] { fido, intermediate, root, own })
                AssertRefused(Verify(Attest(device), device.Certificate), "Yubico CA");
        });
    }

    [Test]
    public void DeviceThatIsNotACa_IsRefused()
    {
        var explicitly = Issue(DeviceName, PivCa, AttestedKey.Public,
            [(X509Extensions.BasicConstraints.Id, true, new BasicConstraints(false).GetDerEncoded())]);
        var silently = Issue(DeviceName, PivCa, AttestedKey.Public, []);

        AssertRefused(Verify(Attest(new Issued(explicitly, AttestedKey)), explicitly), "may not issue");
        AssertRefused(Verify(Attest(new Issued(silently, AttestedKey)), silently), "may not issue");
    }

    [Test]
    public void EllipticCurveDeviceKey_IsRefused_OnOlderFirmware()
    {
        var device = Ca(DeviceName, OlderRootCa);

        AssertRefused(Verify(Attest(device), device.Certificate), "type of key");
    }

    [Test]
    public void AttestationFromAnotherYubiKey_IsRefused()
    {
        var other = Ca(DeviceName, PivCa);

        AssertRefused(Verify(Attest(other), NewerDevice.Certificate), "not made by the YubiKey");
    }

    [Test]
    public void AttestationNamingAnotherIssuer_IsRefused()
    {
        var renamed = Ca("CN=Another name", PivCa, NewerDevice.Key);

        AssertRefused(Verify(Attest(NewerDevice), renamed.Certificate), "not made by the YubiKey");
    }

    [Test]
    public void CertificatesTheWrongWayRound_AreExplained() =>
        AssertRefused(Verify(NewerDevice.Certificate, Attest(NewerDevice)), "wrong way round");

    [Test]
    public void AttestationForAnotherKey_IsRefused() =>
        AssertRefused(Verify(Attest(NewerDevice, key: EcKey().Public), NewerDevice.Certificate), "different key");

    [Test]
    public void AttestationForAKeyTypeNotaryDoesNotIssue_IsRefused()
    {
        var generator = new Ed25519KeyPairGenerator();
        generator.Init(new Ed25519KeyGenerationParameters(new SecureRandom()));

        AssertRefused(Verify(Attest(NewerDevice, key: generator.GenerateKeyPair().Public), NewerDevice.Certificate), "different key");
    }

    [TestCase(-1)]
    [TestCase(1)]
    public void CertificateOutsideItsDates_IsRefused(int side)
    {
        var (from, to) = side < 0
            ? (Now.AddYears(-2).UtcDateTime, Now.AddDays(-1).UtcDateTime)
            : (Now.AddDays(1).UtcDateTime, Now.AddYears(1).UtcDateTime);
        var device = Ca(DeviceName, PivCa, from: from, to: to);

        AssertRefused(Verify(Attest(device), device.Certificate), "device certificate has expired");
        AssertRefused(Verify(Attest(NewerDevice, from: from, to: to), NewerDevice.Certificate), "attestation certificate has expired");
    }

    [Test]
    public void Sha1Signature_IsRefused()
    {
        var device = Ca(DeviceName, PivCa, signature: "SHA1WITHECDSA");

        AssertRefused(Verify(Attest(device), device.Certificate), "not signed by Yubico");
        AssertRefused(Verify(Attest(NewerDevice, signature: "SHA1WITHECDSA"), NewerDevice.Certificate), "not made by the YubiKey");
    }

    [Test]
    public void AlteredAttestation_IsRefused()
    {
        var der = Attest(NewerDevice).GetEncoded();
        int serial = der.AsSpan().IndexOf(new DerInteger(12345678).GetDerEncoded());
        Assert.That(serial, Is.GreaterThan(0), "the serial number is in the certificate");
        der[serial + 3] ^= 1;

        AssertRefused(CreateVerifier().Verify(der, NewerDevice.Certificate.GetEncoded(), PublicKey(AttestedKey.Public)), "not made by the YubiKey");
    }

    [Test]
    public void UnknownCriticalExtension_IsRefused()
    {
        (string, bool, byte[]) unknown = ("1.2.3.4", true, DerNull.Instance.GetDerEncoded());
        var device = Issue(DeviceName, PivCa, AttestedKey.Public, [(X509Extensions.BasicConstraints.Id, true, new BasicConstraints(0).GetDerEncoded()), unknown]);

        AssertRefused(Verify(Attest(new Issued(device, AttestedKey)), device), "critical extension");
        AssertRefused(Verify(Attest(NewerDevice, details: [.. Details(), unknown]), NewerDevice.Certificate), "critical extension");
    }

    private static IEnumerable<TestCaseData> BadDetails()
    {
        (string Oid, string Error, byte[]?[] Values)[] cases =
        [
            ("3", "firmware", [null, [], [5, 7], [5, 7, 4, 0]]),
            ("7", "serial number", [null, [], [1, 2, 3], [2, 1, 0x80], [2, 6, 1, 1, 1, 1, 1, 1], [2, 1, 5, 0], [4, 1, 5]]),
            ("8", "policies", [null, [], [2], [2, 1, 1]]),
            ("9", "form factor", [[], [1, 2]])
        ];
        foreach (var (oid, error, values) in cases)
        {
            foreach (var value in values)
                yield return new TestCaseData(oid, value, error).SetArgDisplayNames(error, value is null ? "missing" : $"[{Convert.ToHexString(value)}]");
        }
    }

    [TestCaseSource(nameof(BadDetails))]
    public void MissingOrMalformedDetail_IsRefused(string oid, byte[]? value, string error) =>
        AssertRefused(Verify(Attest(NewerDevice, details: Details((oid, value))), NewerDevice.Certificate), error);

    [Test]
    public void NoFormFactor_IsAccepted()
    {
        var result = Verify(Attest(NewerDevice, details: Details(("9", null))), NewerDevice.Certificate);

        Assert.That(result.IsSuccess, Is.True, result.Error);
        Assert.That(result.Value.FormFactor, Is.Null);
    }

    [Test]
    public void ValuesFromNewerModels_AreUnknown_NotRefused()
    {
        var result = Verify(Attest(NewerDevice, details: Details(("8", [9, 0]), ("9", [0x7F]))), NewerDevice.Certificate);

        Assert.That(result.IsSuccess, Is.True, result.Error);
        Assert.That((result.Value.PinPolicy, result.Value.TouchPolicy, result.Value.FormFactor),
            Is.EqualTo((PivPinPolicy.Unknown, PivTouchPolicy.Unknown, YubiKeyFormFactor.Unknown)));
    }

    [Test]
    public void FipsModel_IsReportedByItsShape()
    {
        var result = Verify(Attest(NewerDevice, details: Details(("9", [0x82]))), NewerDevice.Certificate);

        Assert.That(result.Value?.FormFactor, Is.EqualTo(YubiKeyFormFactor.UsbANano), result.Error);
    }

    private static IEnumerable<TestCaseData> BadFiles()
    {
        var valid = NewerDevice.Certificate.GetEncoded();
        yield return new TestCaseData(null, "is empty").SetArgDisplayNames("null");
        yield return new TestCaseData(Array.Empty<byte>(), "is empty").SetArgDisplayNames("empty");
        yield return new TestCaseData(new byte[YubiKeyAttestationVerifier.MaxLength + 1], "larger than 16 KB").SetArgDisplayNames("oversized");
        yield return new TestCaseData("hello"u8.ToArray(), "not a valid certificate").SetArgDisplayNames("text");
        yield return new TestCaseData(valid[..^20], "not a valid certificate").SetArgDisplayNames("cut short");
        yield return new TestCaseData((byte[])[.. valid, 5, 0], "not a valid certificate").SetArgDisplayNames("trailing data");
        yield return new TestCaseData(Nested(4000), "not a valid certificate").SetArgDisplayNames("deeply nested");
        yield return new TestCaseData(Encode(DeviceName, PivCa, AttestedKey.Public, [(X509Extensions.BasicConstraints.Id, true, Nested(3000))]), "not a valid certificate").SetArgDisplayNames("deeply nested extension");
        yield return new TestCaseData(Pem("CERTIFICATE REQUEST", valid), "does not contain a certificate").SetArgDisplayNames("CSR");
        yield return new TestCaseData(Pem("CERTIFICATE", [1, 2, 3]), "not a valid certificate").SetArgDisplayNames("PEM of nonsense");
        yield return new TestCaseData(Pem("PRIVATE KEY", [1, 2, 3]), "contains a private key").SetArgDisplayNames("private key");
    }

    [TestCaseSource(nameof(BadFiles))]
    public void FileThatIsNotACertificate_IsRefused_ByName(byte[]? file, string error)
    {
        var verifier = CreateVerifier();
        var key = PublicKey(AttestedKey.Public);

        AssertRefused(verifier.Verify(file!, NewerDevice.Certificate.GetEncoded(), key), "attestation certificate");
        AssertRefused(verifier.Verify(file!, NewerDevice.Certificate.GetEncoded(), key), error);
        AssertRefused(verifier.Verify(Attest(NewerDevice).GetEncoded(), file!, key), "device certificate");
        AssertRefused(verifier.Verify(Attest(NewerDevice).GetEncoded(), file!, key), error);
    }

    // The one change that is harmless is to the byte that marks an extension critical, because any value but zero means yes
    [Test]
    public void DamagedCertificates_NeverThrow_AndAreNotAccepted()
    {
        var verifier = CreateVerifier();
        var key = PublicKey(AttestedKey.Public);
        var attestation = Attest(NewerDevice).GetEncoded();
        var device = NewerDevice.Certificate.GetEncoded();

        Assert.Multiple(() =>
        {
            foreach (byte change in new byte[] { 0x01, 0x20, 0x80, 0xFF })
            {
                for (int i = 0; i < attestation.Length; i++)
                    Assert.That(verifier.Verify(Damage(attestation, i, change), device, key).IsSuccess, Is.False, $"attestation byte {i} ^ {change}");

                for (int i = 0; i < device.Length; i++)
                {
                    if (device[i] == 0xFF && change != 0xFF && device.AsSpan(i - 2, 2).SequenceEqual<byte>([0x01, 0x01]))
                        continue;

                    Assert.That(verifier.Verify(attestation, Damage(device, i, change), key).IsSuccess, Is.False, $"device byte {i} ^ {change}");
                }
            }
        });
    }

    [Test]
    public void BrokenInstallation_RefusesEverything_AndIsLogged()
    {
        var log = new Mock<ILog>();
        var verifier = new YubiKeyAttestationVerifier(() => throw new InvalidOperationException("missing"), TimeProvider.System, log.Object);

        var result = verifier.Verify(Attest(NewerDevice).GetEncoded(), NewerDevice.Certificate.GetEncoded(), PublicKey(AttestedKey.Public));

        Assert.That(result.Status, Is.EqualTo(ResultStatus.Failed));
        log.Verify(l => l.Error(It.IsAny<object>(), It.IsAny<InvalidOperationException>()), Times.Once);
    }

    private static Result<YubiKeyAttestation> Verify(X509Certificate attestation, X509Certificate device, bool pem = false)
    {
        byte[] ToFile(X509Certificate c) => pem ? Pem("CERTIFICATE", c.GetEncoded()) : c.GetEncoded();

        return CreateVerifier().Verify(ToFile(attestation), ToFile(device), PublicKey(AttestedKey.Public));
    }

    private static void AssertRefused(Result<YubiKeyAttestation> result, string reason)
    {
        Assert.That(result.Status, Is.EqualTo(ResultStatus.Invalid));
        Assert.That(result.Error, Does.Contain(reason));
        Assert.That(result.Value, Is.Null);
    }

    private static byte[] Damage(byte[] data, int index, byte change)
    {
        var copy = (byte[])data.Clone();
        copy[index] ^= change;

        return copy;
    }

    private static byte[] Nested(int depth)
    {
        byte[] der = [];
        for (int i = 0; i < depth; i++)
            der = [0x30, .. Length(der.Length), .. der];

        return der;

        static byte[] Length(int length) => length switch
        {
            < 0x80 => [(byte)length],
            < 0x100 => [0x81, (byte)length],
            _ => [0x82, (byte)(length >> 8), (byte)length]
        };
    }

    private static byte[] Pem(string label, byte[] der) => System.Text.Encoding.ASCII.GetBytes(PemEncoding.WriteString(label, der));
}
