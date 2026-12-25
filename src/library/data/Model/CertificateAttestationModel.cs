using System;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using Notary.Contract;

namespace Notary.Data.Model
{
    /// <summary>
    /// Enums are stored by name so that reordering them cannot change the meaning of existing documents
    /// </summary>
    [BsonIgnoreExtraElements]
    public sealed class CertificateAttestationModel
    {
        [BsonElement("serial"), BsonRequired]
        public long Serial { get; set; }

        [BsonElement("firmware"), BsonRequired]
        public string Firmware { get; set; }

        [BsonElement("slot"), BsonRequired]
        public string Slot { get; set; }

        [BsonElement("pin"), BsonRepresentation(BsonType.String), BsonRequired]
        public PivPinPolicy PinPolicy { get; set; }

        [BsonElement("touch"), BsonRepresentation(BsonType.String), BsonRequired]
        public PivTouchPolicy TouchPolicy { get; set; }

        [BsonElement("form"), BsonRepresentation(BsonType.String), BsonIgnoreIfNull]
        public YubiKeyFormFactor? FormFactor { get; set; }

        [BsonElement("verified"), BsonRequired]
        public DateTime VerifiedAt { get; set; }
    }
}
