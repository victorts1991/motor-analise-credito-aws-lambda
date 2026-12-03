using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MotorCredito.Infraestrutura.Mongo.Documentos;

[BsonIgnoreExtraElements]
public sealed class RegistroAuditoriaDocumento
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public ObjectId Id { get; set; }

    [BsonElement("idProposta")]
    public string IdProposta { get; set; } = string.Empty;

    [BsonElement("evento")]
    public string Evento { get; set; } = string.Empty;

    [BsonElement("decisao")]
    public string Decisao { get; set; } = string.Empty;

    [BsonElement("pontuacaoScore")]
    public int PontuacaoScore { get; set; }

    [BsonElement("faixaRisco")]
    public string FaixaRisco { get; set; } = string.Empty;

    [BsonElement("limiteAprovado")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal LimiteAprovado { get; set; }

    [BsonElement("avaliadoEm")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime AvaliadoEm { get; set; }

    [BsonElement("registradoEm")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime RegistradoEm { get; set; }
}
