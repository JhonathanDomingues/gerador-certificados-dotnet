using System.Diagnostics;
using System.Globalization;
using System.Net;
using FluentValidation;
using GeradorCertificados.Api.Configuracao;
using GeradorCertificados.Api.Features.Comum;
using GeradorCertificados.Core.Emissao;
using GeradorCertificados.Core.Modelos;
using GeradorCertificados.Core.Pdf;
using GeradorCertificados.Core.Seguranca;
using GeradorCertificados.Core.Texto;
using GeradorCertificados.Core.Validacao;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace GeradorCertificados.Api.Features.Certificados;

internal static partial class CertificadosEndpoints
{
    public static IEndpointRouteBuilder MapearCertificados(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/certificados").WithTags("Certificados");

        grupo.MapPost("/lote", GerarLoteAsync)
            .WithName("GerarLote")
            .WithSummary("Gera certificados em lote a partir de uma planilha")
            .WithDescription("""
                Recebe um CSV ou XLSX (colunas: nome, email, empresa, tipo) e os dados do evento.
                Devolve um ZIP com um PDF por participante e um `relatorio.json` com os erros por linha.
                Com `?formato=unico`, devolve um único PDF multipágina (os totais vão nos cabeçalhos
                `X-Certificados-Gerados` e `X-Linhas-Invalidas`). Linhas inválidas não interrompem o lote.
                """)
            .Accepts<FormularioLote>("multipart/form-data")
            .Produces(StatusCodes.Status200OK, contentType: "application/zip")
            .Produces(StatusCodes.Status200OK, contentType: "application/pdf")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .DisableAntiforgery() // API sem cookies de sessão: não há CSRF a mitigar.
            .RequireRateLimiting(ServicosExtensions.PoliticaGeracao);

        grupo.MapPost("/", GerarUnico)
            .WithName("GerarCertificado")
            .WithSummary("Gera o certificado de um participante")
            .WithDescription("Recebe o participante e o evento em JSON e devolve um PDF.")
            .Produces(StatusCodes.Status200OK, contentType: "application/pdf")
            .ProducesValidationProblem()
            .RequireRateLimiting(ServicosExtensions.PoliticaGeracao);

        grupo.MapGet("/validar/{codigo}", Validar)
            .WithName("ValidarCertificado")
            .WithSummary("Confere a autenticidade de um certificado")
            .WithDescription("""
                Recalcula o HMAC do código. Não depende de banco de dados: o código carrega os dados
                do certificado e a assinatura. Navegadores (Accept: text/html) recebem uma página
                legível, que é o que abre ao escanear o QR code; clientes de API recebem JSON.
                """)
            .Produces<RespostaValidacao>()
            .Produces(StatusCodes.Status200OK, contentType: "text/html")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> GerarLoteAsync(
        [FromForm] FormularioLote formulario,
        [FromQuery(Name = "formato")] string? formato,
        IValidator<DadosEvento> validadorEvento,
        EmissorCertificados emissor,
        IOptions<OpcoesLimites> limites,
        IOptions<OpcoesPublicacao> publicacao,
        HttpResponse resposta,
        ILogger<FormularioLote> logger,
        CancellationToken ct)
    {
        if (formulario.Arquivo is null)
        {
            return TypedResults.ValidationProblem(Mapeamento.ErroArquivoAusente());
        }

        var formatoSaida = Normalizar.ChaveComparacao(formato ?? "zip") switch
        {
            "zip" => FormatoSaida.Zip,
            "unico" => FormatoSaida.Unico,
            _ => (FormatoSaida?)null,
        };
        if (formatoSaida is null)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["formato"] = ["Use 'zip' (padrão) ou 'unico'."] });
        }

        var (evento, erros) = Mapeamento.ParaEvento(formulario, validadorEvento);
        if (evento is null)
        {
            return TypedResults.ValidationProblem(erros!);
        }

        var cronometro = Stopwatch.StartNew();
        var linhas = await Mapeamento.LerPlanilhaAsync(formulario.Arquivo, limites.Value, ct).ConfigureAwait(false);
        var resultado = await emissor.EmitirLoteAsync(linhas, evento, publicacao.Value.Uri, formatoSaida.Value, ct).ConfigureAwait(false);

        // Só contagens e identificadores no log: nomes e e-mails são dados pessoais (LGPD).
        var relatorio = resultado.Relatorio;
        LogLoteGerado(logger, relatorio.TotalLinhas, relatorio.CertificadosGerados, relatorio.LinhasInvalidas,
            evento.Template, formatoSaida.Value, cronometro.ElapsedMilliseconds);

        resposta.Headers["X-Certificados-Gerados"] = resultado.Relatorio.CertificadosGerados.ToString(CultureInfo.InvariantCulture);
        resposta.Headers["X-Linhas-Invalidas"] = resultado.Relatorio.LinhasInvalidas.ToString(CultureInfo.InvariantCulture);
        return TypedResults.File(resultado.Conteudo, resultado.ContentType, resultado.NomeArquivo);
    }

    private static IResult GerarUnico(
        RequisicaoCertificado requisicao,
        IValidator<DadosEvento> validadorEvento,
        ValidadorLote validadorLote,
        EmissorCertificados emissor,
        IGeradorCertificadoPdf gerador,
        IOptions<OpcoesPublicacao> publicacao)
    {
        if (requisicao.Participante is null || requisicao.Evento is null)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["corpo"] = ["Informe os objetos 'participante' e 'evento'."],
            });
        }

        var (evento, errosEvento) = Mapeamento.ParaEvento(requisicao.Evento, validadorEvento);
        var p = requisicao.Participante;
        var validacao = validadorLote.Validar([new LinhaPlanilha(1, p.Nome, p.Email, p.Empresa, p.Tipo)]);

        var erros = new Dictionary<string, string[]>();
        foreach (var (campo, mensagens) in errosEvento ?? new Dictionary<string, string[]>())
        {
            erros[$"evento.{campo}"] = mensagens;
        }

        foreach (var grupo in validacao.Erros.GroupBy(e => e.Campo))
        {
            erros[$"participante.{grupo.Key}"] = grupo.Select(e => e.Mensagem).ToArray();
        }

        if (erros.Count > 0 || evento is null)
        {
            return TypedResults.ValidationProblem(erros);
        }

        var certificado = emissor.Preparar(validacao.Validos[0].Participante, evento, publicacao.Value.Uri);
        var pdf = gerador.Gerar(certificado);
        return TypedResults.File(pdf, "application/pdf", $"certificado-{Normalizar.Slug(certificado.Participante.Nome)}.pdf");
    }

    private static Results<Ok<RespostaValidacao>, ContentHttpResult, ProblemHttpResult> Validar(
        string codigo, ServicoCodigoValidacao servico, HttpRequest requisicao)
    {
        var status = servico.Validar(codigo, out var dados);
        var queremHtml = requisicao.Headers.Accept.Any(a => a?.Contains("text/html", StringComparison.OrdinalIgnoreCase) == true);

        if (status == StatusCodigo.Valido)
        {
            var corpo = new RespostaValidacao(true, dados!.Participante, dados.Evento, dados.Data, dados.CargaHoraria);
            return queremHtml ? TypedResults.Text(PaginaValidacao.Html(corpo), "text/html; charset=utf-8") : TypedResults.Ok(corpo);
        }

        // Malformado → 400; assinatura não confere → 404 (do ponto de vista do público, o certificado não existe).
        var (codigoHttp, titulo, detalhe) = status == StatusCodigo.Malformado
            ? (StatusCodes.Status400BadRequest, "Código malformado", "O código informado não está no formato esperado.")
            : (StatusCodes.Status404NotFound, "Certificado não encontrado", "O código não corresponde a um certificado emitido por esta instituição (pode ter sido digitado errado ou adulterado).");

        if (queremHtml)
        {
            return TypedResults.Text(PaginaValidacao.HtmlInvalido(titulo, detalhe), "text/html; charset=utf-8", statusCode: codigoHttp);
        }

        return TypedResults.Problem(detalhe, statusCode: codigoHttp, title: titulo);
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Lote gerado: {TotalLinhas} linhas, {Gerados} certificados, {Invalidas} inválidas, template {Template}, formato {Formato}, {DuracaoMs} ms")]
    private static partial void LogLoteGerado(ILogger logger, int totalLinhas, int gerados, int invalidas, TemplateCertificado template, FormatoSaida formato, long duracaoMs);
}

/// <summary>Página simples exibida ao escanear o QR code no celular.</summary>
internal static class PaginaValidacao
{
    private const string Estilo = """
        <style>
          body{font-family:system-ui,-apple-system,"Segoe UI",sans-serif;background:#f4f5f8;margin:0;display:grid;place-items:center;min-height:100vh;color:#1e2230}
          main{background:#fff;max-width:440px;margin:24px;padding:32px;border-radius:16px;box-shadow:0 8px 30px rgba(0,0,0,.08)}
          .selo{display:inline-block;padding:6px 12px;border-radius:999px;font-weight:600;font-size:13px}
          .ok{background:#e7f6ee;color:#047857}.erro{background:#fdecec;color:#b42318}
          h1{font-size:22px;margin:16px 0 4px}dl{margin:20px 0 0}dt{font-size:12px;color:#8a8f9c;text-transform:uppercase;letter-spacing:.06em;margin-top:12px}dd{margin:2px 0 0;font-size:16px}
        </style>
        """;

    private static string E(string texto) => WebUtility.HtmlEncode(texto);

    public static string Html(RespostaValidacao r)
    {
        var data = r.Data.ToString("d 'de' MMMM 'de' yyyy", CultureInfo.GetCultureInfo("pt-BR"));
        return $"""
            <!doctype html><html lang="pt-BR"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
            <title>Certificado válido</title>{Estilo}</head><body><main>
            <span class="selo ok">✓ Certificado autêntico</span>
            <h1>{E(r.Participante)}</h1>
            <dl><dt>Evento</dt><dd>{E(r.Evento)}</dd><dt>Data</dt><dd>{E(data)}</dd><dt>Carga horária</dt><dd>{r.CargaHoraria} h</dd></dl>
            </main></body></html>
            """;
    }

    public static string HtmlInvalido(string titulo, string detalhe)
    {
        return $"""
            <!doctype html><html lang="pt-BR"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
            <title>{E(titulo)}</title>{Estilo}</head><body><main>
            <span class="selo erro">✗ Não validado</span><h1>{E(titulo)}</h1><p>{E(detalhe)}</p>
            </main></body></html>
            """;
    }
}
