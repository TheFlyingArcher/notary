using System;
using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Notary.Security;

/// <summary>
/// Reads the key type and size from a certificate, for a certificate whose key Notary has no record of
/// </summary>
public static class CertificateKeyReader
{
    private const string RsaOid = "1.2.840.113549.1.1.1";
    private const string EcOid = "1.2.840.10045.2.1";

    /// <summary>
    /// Read the public key's algorithm and its curve or size
    /// </summary>
    /// <param name="pem">The certificate as PEM</param>
    /// <returns>The key details, or an Invalid result if the certificate or its kind of key cannot be read</returns>
    public static Result<KeySpec> Read(string pem)
    {
        try
        {
            using var certificate = X509Certificate2.CreateFromPem(pem);
            switch (certificate.PublicKey.Oid.Value)
            {
                case RsaOid:
                    using (var rsa = certificate.GetRSAPublicKey())
                        return Result<KeySpec>.Ok(new KeySpec(Algorithm.RSA, null, rsa.KeySize));

                case EcOid:
                    // The curve identifier is read directly, because .NET reports curves differently by platform.
                    // Explicit curve parameters are not an identifier, so reading them fails
                    var curveOid = AsnDecoder.ReadObjectIdentifier(
                        certificate.PublicKey.EncodedParameters.RawData, AsnEncodingRules.DER, out _);
                    EllipticCurve? curve = curveOid switch
                    {
                        "1.2.840.10045.3.1.7" => EllipticCurve.P256,
                        "1.3.132.0.34" => EllipticCurve.P384,
                        "1.3.132.0.35" => EllipticCurve.P521,
                        _ => null
                    };

                    return curve.HasValue
                        ? Result<KeySpec>.Ok(new KeySpec(Algorithm.EllipticCurve, curve, null))
                        : Unreadable();

                default:
                    return Unreadable();
            }
        }
        catch (Exception ex) when (ex is CryptographicException or AsnContentException)
        {
            return Unreadable();
        }
    }

    private static Result<KeySpec> Unreadable() =>
        Result<KeySpec>.Fail(ResultStatus.Invalid, "The certificate's key type could not be read.");
}
