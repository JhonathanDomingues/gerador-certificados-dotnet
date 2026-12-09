using QuestPDF;
using QuestPDF.Drawing;
using QuestPDF.Infrastructure;

namespace GeradorCertificados.Core.Pdf;

/// <summary>Nomes das famílias tipográficas embarcadas (todas sob a SIL Open Font License).</summary>
public static class Fontes
{
    public const string Serifada = "DM Serif Display";
    public const string Texto = "Lato";
    public const string Geometrica = "Montserrat";
    public const string Assinatura = "Great Vibes";
}

/// <summary>
/// Inicialização única do QuestPDF: licença Community e registro das fontes embarcadas.
/// As fontes do sistema são desligadas de propósito: o PDF sai idêntico no notebook, no CI e
/// no contêiner, e a imagem Docker não precisa de pacotes de fontes.
/// </summary>
public static class ConfiguracaoPdf
{
    private static readonly Lazy<bool> Inicializacao = new(Executar, LazyThreadSafetyMode.ExecutionAndPublication);

    public static void Garantir() => _ = Inicializacao.Value;

    private static bool Executar()
    {
        // Licença Community: gratuita para empresas com receita bruta anual abaixo de US$ 1 milhão,
        // projetos open source e uso educacional. Veja https://www.questpdf.com/license/.
        Settings.License = LicenseType.Community;
        Settings.UseSystemFonts = false;
        Settings.EnableDetailedLayoutErrors = false;

        var assembly = typeof(ConfiguracaoPdf).Assembly;
        foreach (var recurso in assembly.GetManifestResourceNames().Where(n => n.StartsWith("Fontes.", StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(recurso)
                ?? throw new InvalidOperationException($"Recurso de fonte ausente: {recurso}");
            FontManager.RegisterFontFromStream(stream);
        }

        return true;
    }
}
