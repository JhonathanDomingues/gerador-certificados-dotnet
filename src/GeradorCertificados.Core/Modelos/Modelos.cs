namespace GeradorCertificados.Core.Modelos;

/// <summary>Linha crua lida da planilha, antes de qualquer validação.</summary>
/// <param name="Numero">Número da linha na planilha original (o cabeçalho é a linha 1).</param>
public sealed record LinhaPlanilha(int Numero, string? Nome, string? Email, string? Empresa, string? Tipo);

/// <summary>Participante já validado e com o nome normalizado.</summary>
public sealed record Participante(string Nome, string Email, string? Empresa, TipoParticipante Tipo);

/// <summary>Dados do evento, comuns a todos os certificados do lote.</summary>
public sealed record DadosEvento
{
    public required string Nome { get; init; }
    public required int CargaHoraria { get; init; }
    public required DateOnly Data { get; init; }
    public required string Local { get; init; }
    public required string Assinante { get; init; }
    public required string CargoAssinante { get; init; }
    public TemplateCertificado Template { get; init; } = TemplateCertificado.Classico;

    /// <summary>Cor primária em hexadecimal (<c>#RRGGBB</c>).</summary>
    public string CorPrimaria { get; init; } = "#1F3A5F";

    /// <summary>Nome da organização exibido junto ao logotipo.</summary>
    public string Organizacao { get; init; } = "Instituto Horizonte";
}

/// <summary>Erro de validação associado a uma linha da planilha.</summary>
public sealed record ErroLinha(int Linha, string Campo, string Mensagem);

/// <summary>Tudo o que é necessário para desenhar um certificado.</summary>
public sealed record CertificadoParaEmissao(Participante Participante, DadosEvento Evento, string CodigoValidacao, Uri UrlValidacao);
