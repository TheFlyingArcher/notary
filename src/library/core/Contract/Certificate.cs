using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Notary.Contract
{
    /// <summary>
    /// A basic certificate object
    /// </summary>
    public class Certificate : Entity
    {
        public Certificate()
        {

        }

        /// <summary>
        /// Get or set the verified proof that the private key is on a YubiKey; null when none was supplied
        /// </summary>
        [JsonProperty("attestation", NullValueHandling = NullValueHandling.Ignore)]
        public CertificateAttestation Attestation { get; set; }

        [JsonProperty("cert_key_usages", Required = Required.Always)]
        public List<string> CertificateKeyUsage { get; set; }

        /// <summary>
        /// Get or set the certificate binary
        /// </summary>
        [JsonProperty("data", Required = Required.Always)]
        public string Data { get; set; }

        [JsonProperty("key_usage", Required = Required.Always)]
        public List<string> ExtendedKeyUsages
        {
            get; set;
        }

        /// <summary>
        /// Get or set whether this certificate is a CA
        /// </summary>
        [JsonProperty("is_ca", Required = Required.Always)]
        public bool IsCaCertificate { get; set; }

        /// <summary>
        /// Denotes the X509 Certificate common name
        /// </summary>
        [JsonProperty("issuer", Required = Required.Always)]
        public DistinguishedName Issuer
        {
            get; set;
        }

        [JsonProperty("iss_slug", Required = Required.Always)]
        public string IssuingSlug { get; set; }

        /// <summary>
        /// Get or set the slug of the stored private key; empty when the key is held outside Notary, e.g. on a smart card
        /// </summary>
        [JsonProperty("key_slug", Required = Required.AllowNull)]
        public string KeySlug { get; set; }

        /// <summary>
        /// Get whether Notary is meant to hold this certificate's private key
        /// </summary>
        [JsonIgnore]
        public bool HasStoredKey => !string.IsNullOrEmpty(KeySlug);

        [JsonProperty("name", Required = Required.Always)]
        public string Name { get; set; }

        /// <summary>
        /// The certificate is not valid before this given date.
        /// </summary>
        [JsonProperty("not_before", Required = Required.Always)]
        public DateTime NotBefore
        {
            get; set;
        }

        /// <summary>
        /// The certificate is not valid after the given date
        /// </summary>
        [JsonProperty("note_after", Required = Required.Always)]
        public DateTime NotAfter
        {
            get; set;
        }

        /// <summary>
        /// Get or set the date the certificate was issued
        /// </summary>
        [JsonProperty("rev_date", Required = Required.Always)]
        public DateTime? RevocationDate
        {
            get; set;
        }

        [JsonProperty("sn", Required = Required.Always)]
        public string SerialNumber
        {
            get; set;
        }

        [JsonProperty("sig_alg", Required = Required.Always)]
        public string SignatureAlgorithm { get; set; }

        [JsonProperty("sub", Required = Required.Always)]
        public DistinguishedName Subject { get; set; }

        [JsonProperty("san", Required = Required.AllowNull)]
        public List<SubjectAlternativeName> SubjectAlternativeNames
        {
            get; set;
        }

        [JsonProperty("thumbprint", Required = Required.Always)]
        public string Thumbprint
        {
            get; set;
        }

        public override string[] SlugProperties()
        {
            return new string[] { Guid.NewGuid().ToString("N") };
        }
    }
}