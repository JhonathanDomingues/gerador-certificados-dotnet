using GeradorCertificados.Api.Configuracao;
using GeradorCertificados.Api.Features.Certificados;
using GeradorCertificados.Api.Features.Crachas;
using GeradorCertificados.Api.Features.Templates;
using GeradorCertificados.Api.Infraestrutura;
using Scalar.AspNetCore;

if (args.Contains("--healthcheck"))
{
    return await VerificacaoSaude.ExecutarAsync();
}

var builder = WebApplication.CreateBuilder(args);
builder.AdicionarServicos();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();

app.MapOpenApi();
app.MapScalarApiReference(o => o
    .WithTitle("Gerador de Certificados")
    .WithTheme(ScalarTheme.DeepSpace)
    .WithDefaultHttpClient(ScalarTarget.Shell, ScalarClient.Curl));
app.MapGet("/", () => Results.Redirect("/scalar/v1")).ExcludeFromDescription();

app.MapearCertificados();
app.MapearCrachas();
app.MapearTemplates();
app.MapHealthChecks("/health").WithTags("Saúde");

await app.RunAsync();
return 0;

/// <summary>Exposto para os testes de integração (WebApplicationFactory).</summary>
public partial class Program;
