using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Parameters;

namespace Notary.Service
{
    /// <summary>
    /// Compares public keys
    /// </summary>
    internal static class PublicKeys
    {
        /// <summary>
        /// Whether two public keys are the same key. Their values are compared rather than their encodings, because
        /// older certificates can spell out the parameters of a curve that others name.
        /// </summary>
        public static bool AreSame(AsymmetricKeyParameter first, AsymmetricKeyParameter second)
        {
            switch (first, second)
            {
                case (RsaKeyParameters a, RsaKeyParameters b):
                    return a.Modulus.Equals(b.Modulus) && a.Exponent.Equals(b.Exponent);

                case (ECPublicKeyParameters a, ECPublicKeyParameters b):
                    var (curveA, curveB) = (a.Parameters.Curve, b.Parameters.Curve);
                    var (pointA, pointB) = (a.Q.Normalize(), b.Q.Normalize());

                    return curveA.Field.Characteristic.Equals(curveB.Field.Characteristic)
                        && curveA.A.ToBigInteger().Equals(curveB.A.ToBigInteger())
                        && curveA.B.ToBigInteger().Equals(curveB.B.ToBigInteger())
                        && pointA.AffineXCoord.ToBigInteger().Equals(pointB.AffineXCoord.ToBigInteger())
                        && pointA.AffineYCoord.ToBigInteger().Equals(pointB.AffineYCoord.ToBigInteger());

                default:
                    return false;
            }
        }
    }
}
