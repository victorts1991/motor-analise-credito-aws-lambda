using MongoDB.Driver;

namespace MotorCredito.Infraestrutura.Mongo;

public static class FabricaClienteMongo
{
    private const int Pool = 5;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public static MongoClientSettings CriarConfiguracoes(string uri)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(uri);
        var configuracoes = MongoClientSettings.FromConnectionString(uri);
        configuracoes.MaxConnectionPoolSize = Pool;
        configuracoes.ServerSelectionTimeout = Timeout;
        configuracoes.ConnectTimeout = Timeout;
        // RetryWrites e RetryReads permanecem ligados pelo padrão do driver.
        return configuracoes;
    }

    public static IMongoClient Criar(ConfiguracaoMongo configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        return new MongoClient(CriarConfiguracoes(configuracao.Uri));
    }
}
