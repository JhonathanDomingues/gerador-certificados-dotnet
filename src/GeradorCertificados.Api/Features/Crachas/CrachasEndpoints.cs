using System.Globalization;
using FluentValidation;
using GeradorCertificados.Api.Configuracao;
using GeradorCertificados.Api.Features.Comum;
using GeradorCertificados.Core.Emissao;
using GeradorCertificados.Core.Modelos;
using GeradorCertificados.Core.Pdf;
using GeradorCertificados.Core.Texto;
using GeradorCertificados.Core.Validacao;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace GeradorCertificados.Api.Features.Crachas;

internal static partial class CrachasEndpoints
{
    public static IEndpointRouteBuilder MapearCrachas(this IEndpointRouteBuilder app)
    {
        app.MapPost("/crachas/lote", GerarAsync)
            .WithTags("Crachás")
            .WithName("GerarCrachas")
            .WithSummary("Gera uma folha A4 com a grade de crachás")
            .WithDescription("""
                Usa a mesma planilha dos certificados. Gera um PDF A4 com 8 crachás por página (2 × 4),
                linhas de corte e um QR code de contato (MECARD) em cada crachá. Campos do evento usados:
                nomeEvento, data, local, corPrimaria e organizacao. Linhas inválidas são ignoradas e
                contadas no cabeçalho `X-Linhas-Invalidas`.
                """)
            .Accepts<FormularioLote>("multipart/form-data")
            .Produces(StatusCodes.Status200OK, contentType: "application/pdf")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .DisableAntiforgery()
            .RequireRateLimiting(ServicosExtensions.PoliticaGeracao);
        return app;
    }

    private static async Task<IResult> GerarAsync(
        [FromForm] FormularioLote formulario,
        ValidadorLote validadorLote,
        IGeradorCrachaPdf gerador,
        IOptions<OpcoesLimites> limites,
        HttpResponse resposta,
        ILogger<FormularioLote> logger,
        CancellationToken ct)
    {
        if (formulario.Arquivo is null)
        {
            return TypedResults.ValidationProblem(Mapeamento.ErroArquivoAusente());
        }

        var erros = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(formulario.NomeEvento) || formulario.NomeEvento.Trim().Length > 90)
        {
            erros["nomeEvento"] = ["Nome do evento é obrigatório (até 90 caracteres)."];
        }

        if (formulario.Data is null)
        {
            erros["data"] = ["Data do evento é obrigatória (AAAA-MM-DD)."];
        }

        var cor = string.IsNullOrWhiteSpace(formulario.CorPrimaria) ? CatalogoTemplates.Todos[1].CorPadrao : formulario.CorPrimaria.Trim();
        if (!System.Text.RegularExpressions.Regex.IsMatch(cor, "^#[0-9A-Fa-f]{6}$"))
        {
            erros["corPrimaria"] = ["Cor primária deve estar no formato #RRGGBB."];
        }

        if (erros.Count > 0)
        {
            return TypedResults.ValidationProblem(erros);
        }

        var linhas = await Mapeamento.LerPlanilhaAsync(formulario.Arquivo, limites.Value, ct).ConfigureAwait(false);
        var validacao = validadorLote.Validar(linhas);
        if (validacao.Validos.Count == 0)
        {
            throw new LoteSemParticipantesValidosException(validacao.Erros);
        }

        var evento = new EventoCracha(
            formulario.NomeEvento!.Trim(),
            formulario.Data!.Value,
            string.IsNullOrWhiteSpace(formulario.Local) ? string.Empty : formulario.Local.Trim(),
            cor,
            string.IsNullOrWhiteSpace(formulario.Organizacao) ? "Instituto Horizonte" : formulario.Organizacao.Trim());

        var pdf = gerador.Gerar(evento, validacao.Validos.Select(v => v.Participante).ToList());
        LogCrachasGerados(logger, validacao.Validos.Count, validacao.LinhasInvalidas);

        resposta.Headers["X-Crachas-Gerados"] = validacao.Validos.Count.ToString(CultureInfo.InvariantCulture);
        resposta.Headers["X-Linhas-Invalidas"] = validacao.LinhasInvalidas.ToString(CultureInfo.InvariantCulture);
        return TypedResults.File(pdf, "application/pdf", $"crachas-{Normalizar.Slug(evento.Nome)}.pdf");
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Crachás gerados: {Gerados} crachás, {Invalidas} linhas inválidas")]
    private static partial void LogCrachasGerados(ILogger logger, int gerados, int invalidas);
}
