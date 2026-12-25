using System.Text;
using Notary.Contract;
using Notary.Service;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.Pkcs;
using Org.BouncyCastle.Asn1.Sec;
using Org.BouncyCastle.Asn1.TeleTrust;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Asn1.X9;
using Org.BouncyCastle.Crypto.Operators;
using Org.BouncyCastle.Pkcs;
using Org.BouncyCastle.X509;
using PemEncoding = System.Security.Cryptography.PemEncoding;

namespace Notary.Test;

/// <summary>
/// Certificate signing requests come from outside Notary, so these cover what is refused as much as what is read
/// </summary>
public class CsrParserTest
{
    // Made with OpenSSL 3.5 and a throwaway P-256 key that was not kept. It asks for a second OU, an e-mail address in
    // the subject, a registered ID name and key usages, none of which Notary carries over
    private const string OpenSslCsr = """
        -----BEGIN CERTIFICATE REQUEST-----
        MIIBmDCCAT4CAQAwTDEOMAwGA1UEAwwFQWxpY2UxDDAKBgNVBAoMA09yZzEKMAgG
        A1UECwwBQTEKMAgGA1UECwwBQjEUMBIGCSqGSIb3DQEJARYFYUBiLmMwWTATBgcq
        hkjOPQIBBggqhkjOPQMBBwNCAAR2E1bFwEprvNSYoJPAlHB3VBohQiHxfklniNY1
        ZxdMEr/E+v3uQXLyA1kc2+wG/f3yOtC9uQSOE+/me+/gWGxjoIGPMIGMBgkqhkiG
        9w0BCQ4xfzB9MG4GA1UdEQRnMGWCCWEuZXhhbXBsZYENYUBleGFtcGxlLmNvbYcE
        CgAAAYcQ/QAAAAAAAAAAAAAAAAAAAYYKaHR0cHM6Ly94L6AhBgorBgEEAYI3FAID
        oBMMEWFsaWNlQGV4YW1wbGUuY29tiAIqAzALBgNVHQ8EBAMCB4AwCgYIKoZIzj0E
        AwIDSAAwRQIhAIoVzmaDD8v892Bl1DIPxdizsncp/esRJG9+d70FHSmRAiBKdeKk
        S8j9Y+XI7sTbQ04vA9lGs1rag9KguzoTe0u7oA==
        -----END CERTIFICATE REQUEST-----
        """;

    private static readonly AsymmetricCipherKeyPair _p256 = EcKey(SecObjectIdentifiers.SecP256r1);
    private static readonly AsymmetricCipherKeyPair _rsa2048 = RsaKey(2048);

    [Test]
    public void OpenSslRequest_IsRead_AndListsWhatWillNotCarryOver()
    {
        var csr = Accept(Encoding.ASCII.GetBytes(OpenSslCsr));

        Assert.That(csr.Subject.CommonName, Is.EqualTo("Alice"));
        Assert.That(csr.Subject.Organization, Is.EqualTo("Org"));
        Assert.That(csr.Subject.OrganizationalUnit, Is.EqualTo("A"), "the first of two");
        Assert.That(csr.SubjectAlternativeNames.Select(n => (n.Kind, n.Name)), Is.EqualTo(new[]
        {
            (SanKind.Dns, "a.example"),
            (SanKind.Email, "a@example.com"),
            (SanKind.IpAddress, "10.0.0.1"),
            (SanKind.IpAddress, "fd00::1"),
            (SanKind.Uri, "https://x/"),
            (SanKind.UserPrincipal, "alice@example.com")
        }));
        Assert.That(csr.Key, Is.EqualTo(new Notary.Security.KeySpec(Algorithm.EllipticCurve, EllipticCurve.P256, null)));
        Assert.That(csr.Ignored, Is.EqualTo(new[]
        {
            "Subject organizational unit: B",
            "Subject e-mail address: a@b.c",
            "Alternative name of an unsupported type (8)",
            "Requested key usages (set by the issuing CA)"
        }));
    }

    [Test]
    public void PublicKeyAndFingerprint_AreThoseOfTheRequestedKey()
    {
        var expected = SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(_p256.Public).GetDerEncoded();

        var csr = Accept(Build(_p256));

        Assert.That(csr.PublicKey, Is.EqualTo(expected));
        Assert.That(csr.PublicKeyFingerprint, Is.EqualTo(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(expected))));
    }

    private static IEnumerable<TestCaseData> AcceptedKeys()
    {
        yield return new TestCaseData(EcKey(SecObjectIdentifiers.SecP256r1), "SHA256WITHECDSA", EllipticCurve.P256, null).SetArgDisplayNames("P-256");
        yield return new TestCaseData(EcKey(SecObjectIdentifiers.SecP384r1), "SHA384WITHECDSA", EllipticCurve.P384, null).SetArgDisplayNames("P-384");
        yield return new TestCaseData(EcKey(SecObjectIdentifiers.SecP521r1), "SHA512WITHECDSA", EllipticCurve.P521, null).SetArgDisplayNames("P-521");
        yield return new TestCaseData(_rsa2048, "SHA256WITHRSA", null, 2048).SetArgDisplayNames("RSA 2048");
        yield return new TestCaseData(_rsa2048, "SHA256WITHRSAANDMGF1", null, 2048).SetArgDisplayNames("RSA 2048 signed with PSS");
        yield return new TestCaseData(RsaKey(3072), "SHA384WITHRSA", null, 3072).SetArgDisplayNames("RSA 3072");
    }

    [TestCaseSource(nameof(AcceptedKeys))]
    public void SupportedKey_IsAccepted(AsymmetricCipherKeyPair key, string signature, EllipticCurve? curve, int? length)
    {
        var csr = Accept(Build(key, signature: signature));

        Assert.That(csr.Key.Algorithm, Is.EqualTo(curve.HasValue ? Algorithm.EllipticCurve : Algorithm.RSA));
        Assert.That(csr.Key.Curve, Is.EqualTo(curve));
        Assert.That(csr.Key.Length, Is.EqualTo(length));
    }

    private static IEnumerable<TestCaseData> RefusedKeys()
    {
        var p256 = SecNamedCurves.GetByOid(SecObjectIdentifiers.SecP256r1);
        var explicitCurve = new ECKeyPairGenerator();
        explicitCurve.Init(new ECKeyGenerationParameters(new ECDomainParameters(p256.Curve, p256.G, p256.N, p256.H), new SecureRandom()));
        var ed25519 = new Ed25519KeyPairGenerator();
        ed25519.Init(new Ed25519KeyGenerationParameters(new SecureRandom()));

        yield return new TestCaseData(EcKey(SecObjectIdentifiers.SecP256k1), "SHA256WITHECDSA", "curve").SetArgDisplayNames("secp256k1");
        yield return new TestCaseData(EcKey(TeleTrusTObjectIdentifiers.BrainpoolP256R1), "SHA256WITHECDSA", "curve").SetArgDisplayNames("brainpoolP256r1");
        yield return new TestCaseData(explicitCurve.GenerateKeyPair(), "SHA256WITHECDSA", "curve").SetArgDisplayNames("P-256 with explicit parameters");
        yield return new TestCaseData(RsaKey(1024), "SHA256WITHRSA", "between 2048 and").SetArgDisplayNames("RSA 1024");
        yield return new TestCaseData(RsaKey(2047), "SHA256WITHRSA", "between 2048 and").SetArgDisplayNames("RSA 2047");
        yield return new TestCaseData(RsaKey(2048, 3), "SHA256WITHRSA", "exponent").SetArgDisplayNames("RSA with exponent 3");
        yield return new TestCaseData(ed25519.GenerateKeyPair(), "Ed25519", "key type").SetArgDisplayNames("Ed25519");
    }

    [TestCaseSource(nameof(RefusedKeys))]
    public void UnsupportedKey_IsRefused(AsymmetricCipherKeyPair key, string signature, string reason)
    {
        Assert.That(Refuse(Build(key, signature: signature)), Does.Contain(reason));
    }

    [Test]
    public void RsaKeyRestrictedToPss_IsRefused()
    {
        var info = new SubjectPublicKeyInfo(
            new AlgorithmIdentifier(PkcsObjectIdentifiers.IdRsassaPss),
            SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(_rsa2048.Public).ParsePublicKey());

        Assert.That(Refuse(Assemble(info)), Does.Contain("key type"));
    }

    [TestCase("SHA1WITHRSA")]
    [TestCase("MD5WITHRSA")]
    [TestCase("SHA1WITHRSAANDMGF1")]
    public void WeakSignature_IsRefused(string signature)
    {
        Assert.That(Refuse(Build(_rsa2048, signature: signature)), Does.Contain("SHA-256"));
    }

    [Test]
    public void ChangedSubject_FailsTheSignatureCheck()
    {
        var der = Build(_p256, "CN=Alice");
        int index = der.AsSpan().IndexOf("Alice"u8);
        der[index] = (byte)'B';

        Assert.That(Refuse(der), Does.Contain("does not match its public key"));
    }

    [Test]
    public void SomeoneElsesPublicKey_FailsTheSignatureCheck()
    {
        // The requester signs with their own key but names another's: the proof of possession this exists for
        var other = EcKey(SecObjectIdentifiers.SecP256r1);
        var csr = new Pkcs10CertificationRequest(
            new Asn1SignatureFactory("SHA256WITHECDSA", _p256.Private), new X509Name("CN=Alice"), other.Public, null);

        Assert.That(Refuse(csr.GetDerEncoded()), Does.Contain("does not match its public key"));
    }

    [Test]
    public void CaRequest_IsRefused()
    {
        var der = Build(_p256, extensions: Extensions((X509Extensions.BasicConstraints, new BasicConstraints(true))));

        Assert.That(Refuse(der), Does.Contain("certificate authority").And.Contain("end-entity"));
    }

    [Test]
    public void NonCaBasicConstraints_AreAccepted()
    {
        var csr = Accept(Build(_p256, extensions: Extensions((X509Extensions.BasicConstraints, new BasicConstraints(false)))));

        Assert.That(csr.Ignored, Is.EqualTo(new[] { "Requested basic constraints (set by Notary)" }));
    }

    [Test]
    public void EmptySubject_IsLeftForTheFormToFill()
    {
        var csr = Accept(Build(_p256, X509Name.GetInstance(new DerSequence())));

        Assert.That(csr.Subject.GetAttributes(), Is.Empty);
        Assert.That(csr.SubjectAlternativeNames, Is.Empty);
        Assert.That(csr.Ignored, Is.Empty);
    }

    [TestCase("#Alice")]
    [TestCase("Smith, Alice + Co = \"x\"")]
    [TestCase("Jörg 東京")]
    public void SubjectText_IsReadUnchanged(string commonName)
    {
        // BouncyCastle's builder takes a leading # as hexadecimal unless it is escaped
        var written = commonName.StartsWith('#') ? "\\" + commonName : commonName;
        var name = new X509Name(new[] { X509Name.CN }.ToList(), new[] { written }.ToList());

        Assert.That(Accept(Build(_p256, name)).Subject.CommonName, Is.EqualTo(commonName));
    }

    [Test]
    public void DisguisedOrMalformedNames_AreListedNotUsed()
    {
        var name = new X509Name(new[] { X509Name.CN }.ToList(), new[] { "Ali\u202Ece" }.ToList());
        var names = new DerSequence(
            new GeneralName(GeneralName.DnsName, "good.example\0.evil.example"),
            new GeneralName(GeneralName.IPAddress, new DerOctetString(new byte[] { 1, 2, 3 })),
            Upn("alice"),
            new GeneralName(new X509Name("CN=x")),
            new GeneralName(GeneralName.DnsName, "ok.example"));

        var csr = Accept(Build(_p256, name, Extensions((X509Extensions.SubjectAlternativeName, names))));

        Assert.That(csr.Subject.CommonName, Is.Null);
        Assert.That(csr.SubjectAlternativeNames.Select(n => n.Name), Is.EqualTo(new[] { "ok.example" }));
        Assert.That(csr.Ignored, Is.EqualTo(new[]
        {
            "Subject common name: contains characters that cannot be used",
            "Alternative name: a DNS name that is not valid",
            "Alternative name: an IP address that is not valid",
            "Alternative name: a user principal name that is not valid",
            "Alternative name of an unsupported type (4)"
        }));
    }

    [TestCase("CERTIFICATE REQUEST")]
    [TestCase("NEW CERTIFICATE REQUEST")]
    public void Pem_IsAccepted_WithSurroundingText(string label)
    {
        var pem = "Certificate Request:\r\n    Data: ...\r\n" + PemEncoding.WriteString(label, Build(_p256)) + "\r\n";

        Accept(Encoding.ASCII.GetBytes(pem));
    }

    [Test]
    public void Pem_IsAccepted_WithAByteOrderMark()
    {
        var pem = PemEncoding.WriteString("CERTIFICATE REQUEST", Build(_p256));

        Accept([.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(pem)]);
        Accept([.. Encoding.Unicode.Preamble, .. Encoding.Unicode.GetBytes(pem)]);
    }

    [TestCase("CERTIFICATE")]
    [TestCase("PUBLIC KEY")]
    public void OtherPem_IsRefused(string label)
    {
        Assert.That(Refuse(Encoding.ASCII.GetBytes(PemEncoding.WriteString(label, Build(_p256)))), Does.Contain("not a certificate signing request"));
    }

    [TestCase("PRIVATE KEY")]
    [TestCase("EC PRIVATE KEY")]
    [TestCase("ENCRYPTED PRIVATE KEY")]
    public void PrivateKey_IsRefusedWithAWarning_EvenBesideARequest(string label)
    {
        // Not a real key: only the label matters
        var pem = PemEncoding.WriteString("CERTIFICATE REQUEST", Build(_p256)) + "\n" + PemEncoding.WriteString(label, [1, 2, 3]);

        Assert.That(Refuse(Encoding.ASCII.GetBytes(pem)), Does.Contain("private key").And.Contain("should not be shared"));
    }

    [Test]
    public void EmptyOrOversizedInput_IsRefused()
    {
        Assert.That(Refuse(null), Does.Contain("empty"));
        Assert.That(Refuse([]), Does.Contain("empty"));
        Assert.That(Refuse(new byte[CsrParser.MaxLength + 1]), Does.Contain("larger than 64 KB"));
        Assert.That(Refuse(new byte[CsrParser.MaxLength]), Does.Not.Contain("larger than"), "exactly at the limit is parsed");
    }

    [Test]
    public void DamagedInput_NeverThrows()
    {
        var der = Build(_p256, extensions: Extensions((X509Extensions.SubjectAlternativeName, new DerSequence(Upn("alice@example.com")))));
        var random = new Random(20261222);

        Refuse([.. der, 1, 2, 3]);
        for (int length = 1; length < der.Length; length++)
            Refuse(der[..length]);

        // Any single changed byte breaks the encoding or the signature
        for (int i = 0; i < der.Length; i++)
        {
            var changed = (byte[])der.Clone();
            changed[i] ^= (byte)random.Next(1, 256);
            Assert.DoesNotThrow(() => CsrParser.Parse(changed), $"byte {i}");
        }

        for (int i = 0; i < 200; i++)
        {
            var noise = new byte[random.Next(1, 500)];
            random.NextBytes(noise);
            Refuse(noise);
        }
    }

    // Without the depth check each of these overflows the stack, which ends the test process instead of failing a test
    [Test]
    public void DeeplyNestedInput_IsRefused_WhereverItIsHidden()
    {
        var nested = Nested(14_000);
        var indefinite = Enumerable.Range(0, 16_000).SelectMany(_ => new byte[] { 0x30, 0x80 }).Concat(new byte[32_000]).ToArray();
        var ecInfo = SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(_p256.Public);

        Refuse(nested);
        Refuse(indefinite);
        Refuse(Assemble(new SubjectPublicKeyInfo(new AlgorithmIdentifier(PkcsObjectIdentifiers.RsaEncryption), nested)));
        Refuse(Assemble(ecInfo, signature: nested));
        Refuse(Build(_p256, extensions: Raw(X509Extensions.SubjectAlternativeName, nested)));
        Refuse(Build(_p256, extensions: Raw(X509Extensions.BasicConstraints, nested)));

        // An extension Notary does not read is only listed
        Assert.That(Accept(Build(_p256, extensions: Raw(X509Extensions.PolicyMappings, nested))).Ignored, Has.Count.EqualTo(1));
    }

    private static CsrDetails Accept(byte[] data)
    {
        var result = CsrParser.Parse(data);
        Assert.That(result.IsSuccess, Is.True, result.Error);

        return result.Value;
    }

    private static string Refuse(byte[]? data)
    {
        var result = CsrParser.Parse(data);
        Assert.That(result.Status, Is.EqualTo(ResultStatus.Invalid));
        Assert.That(result.Value, Is.Null);

        return result.Error;
    }

    private static AsymmetricCipherKeyPair EcKey(DerObjectIdentifier curve)
    {
        var generator = new ECKeyPairGenerator();
        generator.Init(new ECKeyGenerationParameters(curve, new SecureRandom()));
        return generator.GenerateKeyPair();
    }

    private static AsymmetricCipherKeyPair RsaKey(int bits, int exponent = 65537)
    {
        var generator = new RsaKeyPairGenerator();
        generator.Init(new RsaKeyGenerationParameters(BigInteger.ValueOf(exponent), new SecureRandom(), bits, 100));
        return generator.GenerateKeyPair();
    }

    private static byte[] Build(AsymmetricCipherKeyPair key, string subject = "CN=Alice", X509Extensions? extensions = null, string? signature = null) =>
        Build(key, new X509Name(subject), extensions, signature);

    private static byte[] Build(AsymmetricCipherKeyPair key, X509Name subject, X509Extensions? extensions = null, string? signature = null)
    {
        var attributes = extensions is null
            ? null
            : new DerSet(new AttributePkcs(PkcsObjectIdentifiers.Pkcs9AtExtensionRequest, new DerSet(extensions)));

        return new Pkcs10CertificationRequest(
            new Asn1SignatureFactory(signature ?? "SHA256WITHECDSA", key.Private), subject, key.Public, attributes).GetDerEncoded();
    }

    // A request with a made-up signature, for contents that cannot be signed normally
    private static byte[] Assemble(SubjectPublicKeyInfo key, byte[]? signature = null) =>
        new CertificationRequest(
            new CertificationRequestInfo(new X509Name("CN=Alice"), key, null),
            new AlgorithmIdentifier(X9ObjectIdentifiers.ECDsaWithSha256),
            new DerBitString(signature ?? [0])).GetDerEncoded();

    private static X509Extensions Extensions(params (DerObjectIdentifier Oid, Asn1Encodable Value)[] items) =>
        new(items.ToDictionary(i => i.Oid, i => new X509Extension(false, new DerOctetString(i.Value))));

    private static X509Extensions Raw(DerObjectIdentifier oid, byte[] value) =>
        new(new Dictionary<DerObjectIdentifier, X509Extension> { [oid] = new(false, new DerOctetString(value)) });

    private static GeneralName Upn(string value) =>
        new(GeneralName.OtherName, new DerSequence(new DerObjectIdentifier(UserPrincipalName.Oid), new DerTaggedObject(true, 0, new DerUtf8String(value))));

    private static byte[] Nested(int levels)
    {
        // Built from the inside out, then reversed
        List<byte> reversed = [];
        for (int i = 0; i < levels; i++)
        {
            int length = reversed.Count;
            reversed.Add((byte)length);
            if (length > 255)
                reversed.AddRange([(byte)(length >> 8), 0x82]);
            else if (length > 127)
                reversed.Add(0x81);
            reversed.Add(0x30);
        }

        reversed.Reverse();
        return [.. reversed];
    }
}
