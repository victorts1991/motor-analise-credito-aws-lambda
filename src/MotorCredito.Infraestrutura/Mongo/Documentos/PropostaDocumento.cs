using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MotorCredito.Infraestrutura.Mongo.Documentos;

[BsonIgnoreExtraElements]
public sealed class PropostaDocumento
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public ObjectId Id { get; set; }

    [BsonElement("idProposta")]
    public string IdProposta { get; set; } = string.Empty;

    [BsonElement("documentoCpf")]
    public string DocumentoCpf { get; set; } = string.Empty;

    [BsonElement("valorSolicitado")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal ValorSolicitado { get; set; }

    [BsonElement("rendaMensal")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal RendaMensal { get; set; }

    [BsonElement("status")]
    public string Status { get; set; } = string.Empty;

    [BsonElement("criadoEm")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime CriadoEm { get; set; }

    [BsonElement("pontuacaoScore")]
    [BsonIgnoreIfNull]
    public int? PontuacaoScore { get; set; }

    [BsonElement("faixaRisco")]
    [BsonIgnoreIfNull]
    public string? FaixaRisco { get; set; }

    [BsonElement("limiteAprovado")]
    [BsonIgnoreIfNull]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal? LimiteAprovado { get; set; }

    [BsonElement("avaliadoEm")]
    [BsonIgnoreIfNull]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime? AvaliadoEm { get; set; }

    [BsonElement("publicadoEm")]
    [BsonIgnoreIfNull]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime? PublicadoEm { get; set; }
}
