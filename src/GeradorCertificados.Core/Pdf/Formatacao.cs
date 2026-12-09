using System.Globalization;

namespace GeradorCertificados.Core.Pdf;

internal static class Formatacao
{
    public static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>"12 de dezembro de 2026".</summary>
    public static string DataPorExtenso(DateOnly data) => data.ToString("d 'de' MMMM 'de' yyyy", PtBr);

    /// <summary>"12 DEZ 2026".</summary>
    public static string DataCurta(DateOnly data) =>
        data.ToString("dd MMM yyyy", PtBr).Replace(".", string.Empty, StringComparison.Ordinal).ToUpper(PtBr);

    public static string Horas(int horas) => horas == 1 ? "1 hora" : $"{horas} horas";

    /// <summary>
    /// Quebra o código de validação em linhas de tamanho fixo. Ele não tem espaços,
    /// então sem isso o texto estouraria a largura disponível.
    /// </summary>
    public static IEnumerable<string> QuebrarCodigo(string codigo, int porLinha)
    {
        for (var i = 0; i < codigo.Length; i += porLinha)
        {
            yield return codigo.Substring(i, Math.Min(porLinha, codigo.Length - i));
        }
    }
}
