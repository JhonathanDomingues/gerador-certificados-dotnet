using GeradorCertificados.Core.Emissao;
using GeradorCertificados.Core.Planilhas;
using Microsoft.AspNetCore.Diagnostics;

namespace GeradorCertificados.Api.Infraestrutura;

/// <summary>
/// Converte exceções conhecidas em ProblemDetails com status adequado.
/// Exceções inesperadas viram 500 genérico, sem vazar detalhes internos.
/// </summary>
internal sealed partial class TratadorExcecoes(IProblemDetailsService problemDetails, ILogger<TratadorExcecoes> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, titulo, detalhe, extensoes) = exception switch
        {
            PlanilhaInvalidaException e => (StatusCodes.Status422UnprocessableEntity, "Planilha inválida", e.Message, null),
            LoteSemParticipantesValidosException e => (StatusCodes.Status422UnprocessableEntity, "Nenhum participante válido",
                e.Message, new Dictionary<string, object?> { ["erros"] = e.Erros }),
            BadHttpRequestException e when e.StatusCode == StatusCodes.Status413PayloadTooLarge =>
                (e.StatusCode, "Arquivo muito grande", "O corpo da requisição excede o limite configurado.", null),
            BadHttpRequestException e => (e.StatusCode, "Requisição inválida", e.Message, null),
            OperationCanceledException when httpContext.RequestAborted.IsCancellationRequested =>
                (499, "Requisição cancelada", "O cliente encerrou a conexão.", null),
            _ => (StatusCodes.Status500InternalServerError, "Erro interno", "Ocorreu um erro inesperado. Informe o traceId ao suporte.", (Dictionary<string, object?>?)null),
        };

        if (status >= 500)
        {
            LogErroInesperado(logger, exception, httpContext.Request.Path);
        }
        else
        {
            LogErroCliente(logger, status, titulo, httpContext.Request.Path);
        }

        httpContext.Response.StatusCode = status;
        var pd = new Microsoft.AspNetCore.Mvc.ProblemDetails { Status = status, Title = titulo, Detail = detalhe };
        foreach (var (chave, valor) in extensoes ?? [])
        {
            pd.Extensions[chave] = valor;
        }

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = pd,
            Exception = exception,
        }).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Erro inesperado em {Caminho}")]
    private static partial void LogErroInesperado(ILogger logger, Exception exception, PathString caminho);

    [LoggerMessage(Level = LogLevel.Information, Message = "Requisição rejeitada com {Status} ({Tipo}) em {Caminho}")]
    private static partial void LogErroCliente(ILogger logger, int status, string tipo, PathString caminho);
}
