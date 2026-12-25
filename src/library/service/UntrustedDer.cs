using System;
using System.Formats.Asn1;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Notary.Service
{
    /// <summary>
    /// Reads PEM or DER that comes from outside Notary
    /// </summary>
    internal static class UntrustedDer
    {
        // Real requests and certificates nest about ten levels deep
        private const int MaxNesting = 32;

        /// <summary>
        /// The text of a file that may be PEM. Binary content gives meaningless text, not an error
        /// </summary>
        public static string ReadText(byte[] data)
        {
            // Files saved by Windows tools can start with a byte order mark
            using var reader = new StreamReader(new MemoryStream(data), Encoding.Latin1, detectEncodingFromByteOrderMarks: true);

            return reader.ReadToEnd();
        }

        /// <summary>
        /// Whether the text holds a private key, encrypted or not
        /// </summary>
        public static bool ContainsPrivateKey(string text) => text.Contains("PRIVATE KEY-----", StringComparison.Ordinal);

        /// <summary>
        /// Decode the first PEM block in the text
        /// </summary>
        /// <returns>False when the text has no PEM block</returns>
        /// <exception cref="FormatException">The block is not valid Base64</exception>
        public static bool TryReadPem(string text, out string label, out byte[] der)
        {
            if (!PemEncoding.TryFind(text, out var pem))
            {
                (label, der) = (null, null);
                return false;
            }

            (label, der) = (text[pem.Label], Convert.FromBase64String(text[pem.Base64Data]));
            return true;
        }

        /// <summary>
        /// Refuse DER that is nested too deeply. BouncyCastle parses recursively, so a small file of nothing but nested
        /// sequences overflows the stack, which ends the process and cannot be caught. Every value must pass through
        /// here before BouncyCastle parses it, including DER held inside a string.
        /// </summary>
        /// <exception cref="AsnContentException">The value is nested too deeply or is not DER</exception>
        public static void EnsureShallow(ReadOnlySpan<byte> der) => EnsureShallow(der, 0);

        private static void EnsureShallow(ReadOnlySpan<byte> der, int depth)
        {
            if (depth > MaxNesting)
                throw new AsnContentException();

            while (!der.IsEmpty)
            {
                // Reads only the header, and DER rules refuse the indefinite lengths that would need a search for the end
                var tag = AsnDecoder.ReadEncodedValue(der, AsnEncodingRules.DER, out int offset, out int length, out int consumed);
                if (tag.IsConstructed)
                    EnsureShallow(der.Slice(offset, length), depth + 1);

                der = der[consumed..];
            }
        }
    }
}
