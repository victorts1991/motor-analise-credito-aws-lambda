using MongoDB.Driver;
using Testcontainers.MongoDb;

namespace MotorCredito.Infraestrutura.Tests.Integracao;

public sealed class FixtureMongo : IAsyncLifetime
{
    private MongoDbContainer? _container;

    public IMongoDatabase Banco { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        _container = new MongoDbBuilder("mongo:8.3.17").Build();
        await _container.StartAsync();
        var client = new MongoClient(_container.GetConnectionString());
        Banco = client.GetDatabase($"teste_{Guid.NewGuid():N}");
    }

    public async Task DisposeAsync()
    {
        if (_container is not null)
            await _container.DisposeAsync();
    }
}
