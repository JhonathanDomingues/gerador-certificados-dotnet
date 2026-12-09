using GeradorCertificados.Tests.Apoio;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace GeradorCertificados.Tests.Integracao;

/// <summary>Sobe a API em memória com configuração de teste (sem depender de appsettings.Development).</summary>
public sealed class FabricaApi : WebApplicationFactory<Program>
{
    public const string UrlBase = "https://certificados.example.com/";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testes");
        builder.UseSetting("CodigoValidacao:Chaves:1", Dados.ChaveTeste);
        builder.UseSetting("CodigoValidacao:ChaveAtiva", "1");
        builder.UseSetting("Publicacao:UrlBase", UrlBase);
        builder.UseSetting("Limites:RequisicoesPorMinuto", "0");
        builder.UseSetting("Limites:TamanhoMaximoArquivoBytes", "65536");
        builder.UseSetting("Limites:MaximoLinhasPorLote", "50");
        builder.UseSetting("Logging:Console:FormatterName", "simple");
    }
}
