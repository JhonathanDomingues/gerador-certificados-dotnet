using System.ComponentModel.DataAnnotations;

namespace GeradorCertificados.Api.Configuracao;

/// <summary>Limites de entrada, para proteger a API de arquivos e lotes grandes demais.</summary>
public sealed class OpcoesLimites
{
    public const string Secao = "Limites";

    /// <summary>Tamanho máximo do arquivo enviado (padrão: 5 MB).</summary>
    [Range(1_024, 100 * 1024 * 1024)]
    public long TamanhoMaximoArquivoBytes { get; init; } = 5 * 1024 * 1024;

    /// <summary>Máximo de participantes por lote (padrão: 500).</summary>
    [Range(1, 10_000)]
    public int MaximoLinhasPorLote { get; init; } = 500;

    /// <summary>Requisições de geração por minuto, por IP (0 desativa).</summary>
    [Range(0, 10_000)]
    public int RequisicoesPorMinuto { get; init; } = 30;
}

/// <summary>Como a API é vista de fora: usada para montar a URL impressa no QR code.</summary>
public sealed class OpcoesPublicacao
{
    public const string Secao = "Publicacao";

    /// <summary>
    /// URL pública da API (ex.: <c>https://certificados.suaempresa.com.br/</c>).
    /// É configurada pelo operador e nunca derivada do cabeçalho Host da requisição,
    /// para que um cliente não consiga imprimir um QR apontando para outro domínio.
    /// </summary>
    [Required]
    [Url]
    public string UrlBase { get; init; } = "http://localhost:8080/";

    public Uri Uri => new(UrlBase.EndsWith('/') ? UrlBase : UrlBase + "/");
}
