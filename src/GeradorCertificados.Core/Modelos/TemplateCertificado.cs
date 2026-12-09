namespace GeradorCertificados.Core.Modelos;

public enum TemplateCertificado
{
    Classico,
    Moderno,
}

/// <summary>Metadados públicos de um template (exibidos em <c>GET /templates</c>).</summary>
public sealed record InfoTemplate(string Id, string Nome, string Descricao, string CorPadrao);

public static class CatalogoTemplates
{
    public static IReadOnlyList<InfoTemplate> Todos { get; } =
    [
        new("classico", "Clássico", "Moldura dupla, tipografia serifada (DM Serif Display), selo dourado e fundo marfim. Ideal para cursos e formaturas.", "#1F3A5F"),
        new("moderno", "Moderno", "Faixa lateral na cor do evento, formas geométricas e tipografia sem serifa (Montserrat). Ideal para eventos de tecnologia.", "#5B3CC4"),
    ];

    public static string Id(this TemplateCertificado template) => template switch
    {
        TemplateCertificado.Classico => "classico",
        TemplateCertificado.Moderno => "moderno",
        _ => throw new ArgumentOutOfRangeException(nameof(template), template, null),
    };

    public static bool TryParse(string? texto, out TemplateCertificado template)
    {
        template = TemplateCertificado.Classico;
        switch (Texto.Normalizar.ChaveComparacao(texto ?? string.Empty))
        {
            case "" or "classico":
                template = TemplateCertificado.Classico;
                return true;
            case "moderno":
                template = TemplateCertificado.Moderno;
                return true;
            default:
                return false;
        }
    }
}
