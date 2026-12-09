using GeradorCertificados.Core.Modelos;

namespace GeradorCertificados.Core.Emissao;

/// <summary>Conteúdo do <c>relatorio.json</c> incluído no ZIP de cada lote.</summary>
public sealed record RelatorioLote(
    string Evento,
    string Template,
    DateTimeOffset GeradoEm,
    int TotalLinhas,
    int CertificadosGerados,
    int LinhasInvalidas,
    IReadOnlyList<ItemRelatorio> Certificados,
    IReadOnlyList<ErroLinha> Erros);

public sealed record ItemRelatorio(int Linha, string Participante, string Email, string Arquivo, string CodigoValidacao);
