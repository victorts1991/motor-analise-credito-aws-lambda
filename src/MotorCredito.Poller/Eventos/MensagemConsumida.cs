namespace MotorCredito.Poller.Eventos;

public sealed record MensagemConsumida(
    string Topico,
    int Particao,
    long Offset,
    DateTimeOffset Timestamp,
    byte[]? Chave,
    byte[]? Valor);
