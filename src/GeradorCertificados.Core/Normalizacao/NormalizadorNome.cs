using System.Globalization;
using System.Text;

namespace GeradorCertificados.Core.Normalizacao;

/// <summary>
/// Capitaliza nomes próprios brasileiros: "MARIA DAS DORES D'ÁVILA" → "Maria das Dores D'Ávila".
/// </summary>
/// <remarks>
/// Regras:
/// <list type="bullet">
/// <item>partículas (da, de, do, das, dos, e) ficam em minúsculas, exceto no início do nome;</item>
/// <item>nomes compostos com hífen ou apóstrofo capitalizam cada parte (Ana-Clara, D'Ávila);</item>
/// <item>numerais romanos usados como sufixo ficam em maiúsculas (II, III, IV);</item>
/// <item>espaços repetidos e espaços nas pontas são removidos.</item>
/// </list>
/// </remarks>
public static class NormalizadorNome
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private static readonly HashSet<string> Particulas = new(StringComparer.Ordinal)
    {
        "da", "de", "do", "das", "dos", "e", "di", "du", "del", "della", "van", "von", "der",
    };

    private static readonly HashSet<string> Romanos = new(StringComparer.Ordinal)
    {
        "ii", "iii", "iv", "vi", "vii", "viii", "ix", "xi", "xii",
    };

    public static string Normalizar(string? nome)
    {
        if (string.IsNullOrWhiteSpace(nome))
        {
            return string.Empty;
        }

        var palavras = nome.Trim()
            .Replace('’', '\'') // apóstrofo tipográfico → simples
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        var sb = new StringBuilder(nome.Length);
        for (var i = 0; i < palavras.Length; i++)
        {
            if (i > 0)
            {
                sb.Append(' ');
            }

            var minuscula = palavras[i].ToLower(PtBr);
            if (i > 0 && Particulas.Contains(minuscula))
            {
                sb.Append(minuscula);
            }
            else if (i > 0 && Romanos.Contains(minuscula))
            {
                sb.Append(minuscula.ToUpperInvariant());
            }
            else
            {
                sb.Append(CapitalizarComposto(minuscula));
            }
        }

        return sb.ToString();
    }

    /// <summary>Capitaliza cada segmento separado por hífen ou apóstrofo.</summary>
    private static string CapitalizarComposto(string palavra)
    {
        var chars = palavra.ToCharArray();
        var inicioSegmento = true;
        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] is '-' or '\'')
            {
                inicioSegmento = true;
                continue;
            }

            if (inicioSegmento && char.IsLetter(chars[i]))
            {
                chars[i] = char.ToUpper(chars[i], PtBr);
                inicioSegmento = false;
            }
        }

        return new string(chars);
    }
}
