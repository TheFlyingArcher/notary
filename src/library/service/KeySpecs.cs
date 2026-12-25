using Notary.Security;
using Org.BouncyCastle.Asn1.Sec;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Parameters;

namespace Notary.Service
{
    /// <summary>
    /// Describes a real key in the terms the key strength rule uses, so an issuer is judged by the key that signs
    /// rather than by whatever was recorded about it, and a requested key by what it is
    /// </summary>
    internal static class KeySpecs
    {
        /// <summary>
        /// The algorithm, curve and size of an EC or RSA key; a key of another kind, or an EC curve Notary does not
        /// issue, is reported as invalid.
        /// </summary>
        public static Result<KeySpec> FromKey(AsymmetricKeyParameter key)
        {
            switch (key)
            {
                case ECKeyParameters ecKey:
                    // By identifier, not size: other curves, such as secp256k1, are also 256 bits
                    EllipticCurve? curve = null;
                    if (SecObjectIdentifiers.SecP256r1.Equals(ecKey.PublicKeyParamSet))
                        curve = EllipticCurve.P256;
                    else if (SecObjectIdentifiers.SecP384r1.Equals(ecKey.PublicKeyParamSet))
                        curve = EllipticCurve.P384;
                    else if (SecObjectIdentifiers.SecP521r1.Equals(ecKey.PublicKeyParamSet))
                        curve = EllipticCurve.P521;

                    return curve.HasValue
                        ? Result<KeySpec>.Ok(new KeySpec(Algorithm.EllipticCurve, curve, null))
                        : Result<KeySpec>.Fail(ResultStatus.Invalid, "The key uses an unsupported curve. Use P-256, P-384 or P-521, identified by name.");

                case RsaKeyParameters rsaKey:
                    return Result<KeySpec>.Ok(new KeySpec(Algorithm.RSA, null, rsaKey.Modulus.BitLength));

                default:
                    return Result<KeySpec>.Fail(ResultStatus.Invalid, "The key is neither an EC nor an RSA key.");
            }
        }
    }
}
