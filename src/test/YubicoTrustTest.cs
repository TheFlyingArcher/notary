using System.Security.Cryptography;
using Notary.Service;

namespace Notary.Test;

/// <summary>
/// The Yubico certificates built into Notary decide which devices are trusted, so a change to them must be deliberate
/// </summary>
public class YubicoTrustTest
{
    [Test]
    public void BundledIssuers_AreExactlyTheKnownYubicoCas()
    {
        var issuers = YubicoTrust.Load().PivIssuers.Select(i => (
            i.Certificate.SubjectDN.ToString(),
            Convert.ToHexStringLower(SHA256.HashData(i.Certificate.GetEncoded())),
            i.RequiresRsaDeviceKey));

        Assert.That(issuers, Is.EquivalentTo(new[]
        {
            ("CN=Yubico PIV Root CA Serial 263751", "63ece914e54dd87915f34033c85af4c0696ba1512f8add66ced738331207b546", true),
            ("CN=Yubico PIV Attestation A 1", "6de693f05376f5d8ca29069261e1c8626c75d503bd2edbfd75354cad1f722870", false),
            ("CN=Yubico PIV Attestation B 1", "2d55b7998f4e42569d6d8fa382b6dc77d1dacf07358b19701163892922b17052", false),
            ("CN=Yubico PIV Attestation B2 1", "0c90b7d184a36edf50a35f9be935f0c5689bfdcfe5bdd073366cafb49061a440", false)
        }));
    }

    [Test]
    public void IssuersThatDoNotLeadToTheRoot_AreNotLoaded()
    {
        var root = Read("yubico-ca-1.pem").Single();
        var olderRoot = Read("yubico-piv-ca-1.pem").Single();
        var intermediates = Read("yubico-intermediate.pem");
        var withoutMiddle = intermediates.Where(c => !c.SubjectDN.ToString().Contains("Intermediate")).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(() => YubicoTrust.Create(olderRoot, root, intermediates), Throws.Nothing);
            Assert.That(() => YubicoTrust.Create(olderRoot, root, withoutMiddle), Throws.InvalidOperationException, "a CA is missing from the middle");
            Assert.That(() => YubicoTrust.Create(root, olderRoot, intermediates), Throws.InvalidOperationException, "they lead to the other root");
            Assert.That(() => YubicoTrust.Create(olderRoot, intermediates[0], intermediates), Throws.InvalidOperationException, "the root is not a root");
            Assert.That(() => YubicoTrust.Create(olderRoot, root, []), Throws.InvalidOperationException, "there is no PIV CA");
        });
    }

    private static List<Org.BouncyCastle.X509.X509Certificate> Read(string name)
    {
        using var stream = typeof(YubicoTrust).Assembly.GetManifestResourceStream($"Yubico/{name}")!;
        using var reader = new Org.BouncyCastle.OpenSsl.PemReader(new StreamReader(stream));
        List<Org.BouncyCastle.X509.X509Certificate> certificates = [];
        while (reader.ReadObject() is Org.BouncyCastle.X509.X509Certificate certificate)
            certificates.Add(certificate);

        return certificates;
    }
}
