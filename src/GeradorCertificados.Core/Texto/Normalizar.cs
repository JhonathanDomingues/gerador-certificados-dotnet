using System.Globalization;
using System.Text;

namespace GeradorCertificados.Core.Texto;

/// <summary>Utilitários de texto independentes de cultura do servidor.</summary>
public static class Normalizar
{
    /// <summary>Remove acentos (á → a, ç → c), preservando as demais letras.</summary>
    public static string RemoverAcentos(string texto)
    {
        ArgumentNullException.ThrowIfNull(texto);
        var decomposto = texto.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposto.Length);
        foreach (var c in decomposto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(c);
            }
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>
    /// Chave para comparar rótulos digitados por pessoas: minúsculas, sem acentos e sem
    /// espaços, hífens ou sublinhados ("E-mail" → "email", "Organização" → "organizacao").
    /// </summary>
    public static string ChaveComparacao(string texto)
    {
        var semAcento = RemoverAcentos(texto.Trim()).ToLowerInvariant();
        var sb = new StringBuilder(semAcento.Length);
        foreach (var c in semAcento)
        {
            if (char.IsLetterOrDigit(c))
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }

    /// <summary>Gera um trecho seguro para nome de arquivo: "Ana da Silva" → "ana-da-silva".</summary>
    public static string Slug(string texto, int tamanhoMaximo = 60)
    {
        var semAcento = RemoverAcentos(texto).ToLowerInvariant();
        var sb = new StringBuilder(semAcento.Length);
        var ultimoFoiHifen = true;
        foreach (var c in semAcento)
        {
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                sb.Append(c);
                ultimoFoiHifen = false;
            }
            else if (!ultimoFoiHifen)
            {
                sb.Append('-');
                ultimoFoiHifen = true;
            }
        }

        var slug = sb.ToString().Trim('-');
        if (slug.Length > tamanhoMaximo)
        {
            slug = slug[..tamanhoMaximo].TrimEnd('-');
        }

        return slug.Length == 0 ? "participante" : slug;
    }
}
