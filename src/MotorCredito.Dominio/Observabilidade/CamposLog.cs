namespace MotorCredito.Dominio.Observabilidade;

public sealed record CamposLog
{
    public string? IdProposta { get; init; }
    public string? Topico { get; init; }
    public int? Particao { get; init; }
    public long? Offset { get; init; }
    public int? Quantidade { get; init; }
    public string? Acao { get; init; }
    public string? Decisao { get; init; }
    public string? Status { get; init; }
    public long? DuracaoMs { get; init; }
    public string? Motivo { get; init; }
}
