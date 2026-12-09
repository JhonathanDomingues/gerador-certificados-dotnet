using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using FluentValidation;
using GeradorCertificados.Api.Infraestrutura;
using GeradorCertificados.Core.Emissao;
using GeradorCertificados.Core.Modelos;
using GeradorCertificados.Core.Pdf;
using GeradorCertificados.Core.Seguranca;
using GeradorCertificados.Core.Validacao;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;

namespace GeradorCertificados.Api.Configuracao;

internal static class ServicosExtensions
{
    public const string PoliticaGeracao = "geracao";

    public static WebApplicationBuilder AdicionarServicos(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var configuracao = builder.Configuration;

        services.AddOptions<OpcoesLimites>().Bind(configuracao.GetSection(OpcoesLimites.Secao))
            .ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<OpcoesPublicacao>().Bind(configuracao.GetSection(OpcoesPublicacao.Secao))
            .ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<OpcoesCodigoValidacao>().Bind(configuracao.GetSection(OpcoesCodigoValidacao.Secao))
            .Validate(ChavesValidas, $"Configure ao menos uma chave HMAC válida em '{OpcoesCodigoValidacao.Secao}:Chaves' " +
                $"(Base64, {OpcoesCodigoValidacao.TamanhoMinimoChave}+ bytes). Gere uma com: openssl rand -base64 32")
            .ValidateOnStart();

        // Core: tudo sem estado, então singleton.
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(sp => new ServicoCodigoValidacao(sp.GetRequiredService<IOptions<OpcoesCodigoValidacao>>().Value));
        services.AddSingleton<IValidator<LinhaPlanilha>, ValidadorLinha>();
        services.AddSingleton<IValidator<DadosEvento>, ValidadorEvento>();
        services.AddSingleton<ValidadorLote>();
        services.AddSingleton<IGeradorCertificadoPdf, GeradorCertificadoPdf>();
        services.AddSingleton<IGeradorCrachaPdf, GeradorCrachaPdf>();
        services.AddSingleton<EmissorCertificados>();

        // Erros sempre em application/problem+json (RFC 9457).
        services.AddProblemDetails(o => o.CustomizeProblemDetails = ProblemasEmPortugues.Personalizar);
        services.AddExceptionHandler<TratadorExcecoes>();

        services.ConfigureHttpJsonOptions(o =>
        {
            o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
            o.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        });

        // Limite de upload aplicado em duas camadas: no Kestrel (corpo inteiro) e no parser multipart.
        var limites = configuracao.GetSection(OpcoesLimites.Secao).Get<OpcoesLimites>() ?? new OpcoesLimites();
        var margemFormulario = 64 * 1024; // campos de texto do formulário e fronteiras multipart
        builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = limites.TamanhoMaximoArquivoBytes + margemFormulario);
        services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = limites.TamanhoMaximoArquivoBytes + margemFormulario);

        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(PoliticaGeracao, ctx => limites.RequisicoesPorMinuto <= 0
                ? RateLimitPartition.GetNoLimiter("sem-limite")
                : RateLimitPartition.GetFixedWindowLimiter(
                    ctx.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limites.RequisicoesPorMinuto,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    }));
        });

        services.AddHealthChecks();
        services.AddOpenApi(o => o.AddDocumentTransformer((doc, _, _) =>
        {
            doc.Info.Title = "Gerador de Certificados";
            doc.Info.Version = "v1";
            doc.Info.Description = "Gera certificados de participação e crachás em PDF, em lote, a partir de uma planilha CSV ou XLSX. " +
                "Cada certificado traz um código de validação assinado (HMAC) e um QR code para conferência pública.";
            return Task.CompletedTask;
        }));

        return builder;
    }

    private static bool ChavesValidas(OpcoesCodigoValidacao opcoes)
    {
        try
        {
            _ = new ServicoCodigoValidacao(opcoes);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
