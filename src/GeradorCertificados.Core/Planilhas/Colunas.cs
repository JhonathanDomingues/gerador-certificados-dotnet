using GeradorCertificados.Core.Texto;

namespace GeradorCertificados.Core.Planilhas;

/// <summary>
/// Mapeia os cabeçalhos aceitos para cada campo. A comparação ignora caixa, acentos,
/// espaços e hífens, então "E-mail", "EMAIL" e "e mail" são equivalentes.
/// </summary>
internal static class Colunas
{
    public const string Nome = "nome";
    public const string Email = "email";
    public const string Empresa = "empresa";
    public const string Tipo = "tipo";

    private static readonly Dictionary<string, string> Sinonimos = new(StringComparer.Ordinal)
    {
        ["nome"] = Nome,
        ["nomecompleto"] = Nome,
        ["participante"] = Nome,
        ["email"] = Email,
        ["correioeletronico"] = Email,
        ["empresa"] = Empresa,
        ["organizacao"] = Empresa,
        ["instituicao"] = Empresa,
        ["tipo"] = Tipo,
        ["categoria"] = Tipo,
        ["perfil"] = Tipo,
    };

    /// <summary>Recebe os cabeçalhos na ordem do arquivo e devolve campo → índice da coluna.</summary>
    public static Dictionary<string, int> Mapear(IReadOnlyList<string?> cabecalhos)
    {
        var mapa = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < cabecalhos.Count; i++)
        {
            var chave = Normalizar.ChaveComparacao(cabecalhos[i] ?? string.Empty);
            if (Sinonimos.TryGetValue(chave, out var campo))
            {
                mapa.TryAdd(campo, i);
            }
        }

        foreach (var obrigatoria in new[] { Nome, Email })
        {
            if (!mapa.ContainsKey(obrigatoria))
            {
                throw new PlanilhaInvalidaException(
                    $"Coluna obrigatória '{obrigatoria}' não encontrada no cabeçalho. " +
                    "Cabeçalho esperado: nome, email, empresa, tipo.");
            }
        }

        return mapa;
    }
}
