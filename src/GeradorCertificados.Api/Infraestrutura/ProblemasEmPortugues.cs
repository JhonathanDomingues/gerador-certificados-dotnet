using Microsoft.AspNetCore.WebUtilities;

namespace GeradorCertificados.Api.Infraestrutura;

/// <summary>
/// Traduz os títulos padrão (em inglês) que o ASP.NET Core coloca nos ProblemDetails
/// gerados pelo framework (validação, 404, 413, 429...) e adiciona o <c>traceId</c>.
/// Títulos definidos explicitamente pelos endpoints são preservados.
/// </summary>
internal static class ProblemasEmPortugues
{
    private const string TituloValidacaoPadrao = "One or more validation errors occurred.";

    private static readonly Dictionary<int, (string Titulo, string? Detalhe)> Traducoes = new()
    {
        [StatusCodes.Status400BadRequest] = ("Requisição inválida", null),
        [StatusCodes.Status404NotFound] = ("Recurso não encontrado", null),
        [StatusCodes.Status405MethodNotAllowed] = ("Método não permitido", null),
        [StatusCodes.Status413PayloadTooLarge] = ("Arquivo muito grande", "O corpo da requisição excede o limite de upload configurado."),
        [StatusCodes.Status415UnsupportedMediaType] = ("Tipo de conteúdo não suportado", "Envie multipart/form-data (lotes) ou application/json (certificado único)."),
        [StatusCodes.Status429TooManyRequests] = ("Muitas requisições", "Limite de gerações por minuto atingido. Tente novamente em instantes."),
        [StatusCodes.Status500InternalServerError] = ("Erro interno", null),
    };

    public static void Personalizar(ProblemDetailsContext contexto)
    {
        var problema = contexto.ProblemDetails;
        problema.Extensions["traceId"] = contexto.HttpContext.TraceIdentifier;

        if (problema.Title == TituloValidacaoPadrao)
        {
            problema.Title = "Dados inválidos";
            problema.Detail ??= "Corrija os campos listados em 'errors'.";
            return;
        }

        var status = problema.Status ?? contexto.HttpContext.Response.StatusCode;
        var tituloPadrao = ReasonPhrases.GetReasonPhrase(status);
        if ((problema.Title is null || problema.Title == tituloPadrao) && Traducoes.TryGetValue(status, out var traducao))
        {
            problema.Title = traducao.Titulo;
            problema.Detail ??= traducao.Detalhe;
        }
    }
}
