using System.ComponentModel;
using FluentValidation;
using FluentValidation.Results;
using GeradorCertificados.Api.Configuracao;
using GeradorCertificados.Core.Modelos;
using GeradorCertificados.Core.Planilhas;

namespace GeradorCertificados.Api.Features.Comum;

/// <summary>Campos do evento enviados no formulário multipart ou no JSON.</summary>
public class CamposEvento
{
    [Description("Nome do evento, como deve aparecer no certificado.")]
    public string? NomeEvento { get; set; }

    [Description("Carga horária, em horas (1 a 1000).")]
    public int? CargaHoraria { get; set; }

    [Description("Data do evento (AAAA-MM-DD).")]
    public DateOnly? Data { get; set; }

    [Description("Cidade ou espaço onde o evento aconteceu.")]
    public string? Local { get; set; }

    [Description("Nome de quem assina o certificado.")]
    public string? Assinante { get; set; }

    [Description("Cargo de quem assina.")]
    public string? CargoAssinante { get; set; }

    [Description("Template: classico ou moderno.")]
    public string? Template { get; set; }

    [Description("Cor primária no formato #RRGGBB. Se omitida, usa a cor padrão do template.")]
    public string? CorPrimaria { get; set; }

    [Description("Nome da organização exibido ao lado do logotipo.")]
    public string? Organizacao { get; set; }
}

/// <summary>Formulário multipart de <c>POST /certificados/lote</c> e <c>POST /crachas/lote</c>.</summary>
public sealed class FormularioLote : CamposEvento
{
    [Description("Planilha de participantes (.csv ou .xlsx). Colunas: nome, email, empresa, tipo.")]
    public IFormFile? Arquivo { get; set; }
}

internal static class Mapeamento
{
    /// <summary>
    /// Converte os campos do formulário em <see cref="DadosEvento"/> e valida.
    /// Devolve o dicionário de erros no formato esperado por <c>Results.ValidationProblem</c>.
    /// </summary>
    public static (DadosEvento? Evento, IDictionary<string, string[]>? Erros) ParaEvento(
        CamposEvento campos, IValidator<DadosEvento> validador)
    {
        if (!CatalogoTemplates.TryParse(campos.Template, out var template))
        {
            return (null, new Dictionary<string, string[]>
            {
                ["template"] = [$"Template '{campos.Template}' não existe. Use: {string.Join(", ", CatalogoTemplates.Todos.Select(t => t.Id))}."],
            });
        }

        var corPadrao = CatalogoTemplates.Todos.First(t => t.Id == template.Id()).CorPadrao;
        var evento = new DadosEvento
        {
            Nome = campos.NomeEvento?.Trim() ?? string.Empty,
            CargaHoraria = campos.CargaHoraria ?? 0,
            Data = campos.Data ?? default,
            Local = campos.Local?.Trim() ?? string.Empty,
            Assinante = campos.Assinante?.Trim() ?? string.Empty,
            CargoAssinante = campos.CargoAssinante?.Trim() ?? string.Empty,
            Template = template,
            CorPrimaria = string.IsNullOrWhiteSpace(campos.CorPrimaria) ? corPadrao : campos.CorPrimaria.Trim(),
            Organizacao = string.IsNullOrWhiteSpace(campos.Organizacao) ? "Instituto Horizonte" : campos.Organizacao.Trim(),
        };

        var resultado = validador.Validate(evento);
        return resultado.IsValid ? (evento, null) : (null, ParaDicionario(resultado, NomeCampoEvento));
    }

    public static IDictionary<string, string[]> ParaDicionario(ValidationResult resultado, Func<string, string>? renomear = null) =>
        resultado.Errors
            .GroupBy(e => (renomear ?? (p => p))(char.ToLowerInvariant(e.PropertyName[0]) + e.PropertyName[1..]))
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray());

    // Os nomes do modelo interno diferem dos campos públicos em um caso: Nome → nomeEvento.
    private static string NomeCampoEvento(string propriedade) => propriedade == "nome" ? "nomeEvento" : propriedade;

    /// <summary>Lê o arquivo enviado aplicando o limite de tamanho e de linhas.</summary>
    public static async Task<IReadOnlyList<LinhaPlanilha>> LerPlanilhaAsync(IFormFile arquivo, OpcoesLimites limites, CancellationToken ct)
    {
        if (arquivo.Length > limites.TamanhoMaximoArquivoBytes)
        {
            throw new BadHttpRequestException(
                $"O arquivo tem {arquivo.Length / 1024} KB; o limite é {limites.TamanhoMaximoArquivoBytes / 1024} KB.",
                StatusCodes.Status413PayloadTooLarge);
        }

        using var memoria = new MemoryStream((int)arquivo.Length);
        await arquivo.CopyToAsync(memoria, ct).ConfigureAwait(false);
        return LeitorPlanilha.Ler(memoria.ToArray(), arquivo.FileName, limites.MaximoLinhasPorLote);
    }

    public static IDictionary<string, string[]> ErroArquivoAusente() =>
        new Dictionary<string, string[]> { ["arquivo"] = ["Envie a planilha no campo 'arquivo' (.csv ou .xlsx)."] };
}
