namespace MotorCredito.Dominio.Tempo;

public static class DatasUtc
{
    public static DateTimeOffset TruncarParaMilissegundos(DateTimeOffset data)
    {
        var utc = data.ToUniversalTime();
        return new DateTimeOffset(utc.Ticks - (utc.Ticks % TimeSpan.TicksPerMillisecond), TimeSpan.Zero);
    }

    public static void ExigirUtc(DateTimeOffset data, string nomeParametro)
    {
        ArgumentException.ThrowIfNullOrEmpty(nomeParametro);
        if (data.Offset != TimeSpan.Zero)
            throw new ArgumentException("A data deve estar em UTC.", nomeParametro);
    }
}
