using Amazon.Lambda;
using Amazon.Lambda.Model;
using Amazon.Runtime;
using MotorCredito.Poller.Invocacao;
using NSubstitute;
using Shouldly;

namespace MotorCredito.Poller.Tests;

[Trait("Category", "Unitario")]
public sealed class InvocadorLambdaTests
{
    // Spec 03 — cobre RN-15
    [Fact]
    public async Task Deve_retornar_sucesso_Quando_lambda_responde_sem_erro()
    {
        var cliente = Substitute.For<IAmazonLambda>();
        cliente.InvokeAsync(Arg.Any<InvokeRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new InvokeResponse { StatusCode = 200 }));
        var invocador = new InvocadorLambda(cliente);

        var resultado = await invocador.InvocarAsync("funcao", "{}", CancellationToken.None);

        resultado.Sucesso.ShouldBeTrue();
    }

    // Spec 03 — cobre RN-15, EC-17
    [Fact]
    public async Task Deve_retornar_falha_Quando_resposta_tem_FunctionError()
    {
        var cliente = Substitute.For<IAmazonLambda>();
        cliente.InvokeAsync(Arg.Any<InvokeRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new InvokeResponse { StatusCode = 200, FunctionError = "Unhandled" }));
        var invocador = new InvocadorLambda(cliente);

        var resultado = await invocador.InvocarAsync("funcao", "{}", CancellationToken.None);

        resultado.Sucesso.ShouldBeFalse();
        resultado.Motivo.ShouldBe("FunctionError");
    }

    // Spec 03 — cobre RN-15
    [Fact]
    public async Task Deve_retornar_falha_Quando_resposta_tem_status_diferente_de_200()
    {
        var cliente = Substitute.For<IAmazonLambda>();
        cliente.InvokeAsync(Arg.Any<InvokeRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new InvokeResponse { StatusCode = 500 }));
        var invocador = new InvocadorLambda(cliente);

        var resultado = await invocador.InvocarAsync("funcao", "{}", CancellationToken.None);

        resultado.Sucesso.ShouldBeFalse();
        resultado.Motivo.ShouldBe("HTTP 500");
    }

    // Spec 03 — cobre RN-15, EC-16
    [Fact]
    public async Task Deve_retornar_falha_sem_lancar_Quando_sdk_lanca_excecao()
    {
        var cliente = Substitute.For<IAmazonLambda>();
        cliente.InvokeAsync(Arg.Any<InvokeRequest>(), Arg.Any<CancellationToken>())
            .Returns<Task<InvokeResponse>>(_ => throw new AmazonServiceException("falha com payload"));
        var invocador = new InvocadorLambda(cliente);

        var resultado = await invocador.InvocarAsync("funcao", "{}", CancellationToken.None);

        resultado.Sucesso.ShouldBeFalse();
        resultado.Motivo.ShouldBe(nameof(AmazonServiceException));
    }

    // Spec 03 — cobre RN-15, EC-16
    [Fact]
    public async Task Deve_retornar_falha_sem_lancar_Quando_transporte_http_falha()
    {
        var cliente = Substitute.For<IAmazonLambda>();
        cliente.InvokeAsync(Arg.Any<InvokeRequest>(), Arg.Any<CancellationToken>())
            .Returns<Task<InvokeResponse>>(_ => throw new HttpRequestException("indisponivel"));
        var invocador = new InvocadorLambda(cliente);

        var resultado = await invocador.InvocarAsync("funcao", "{}", CancellationToken.None);

        resultado.Sucesso.ShouldBeFalse();
        resultado.Motivo.ShouldBe(nameof(HttpRequestException));
    }
}
