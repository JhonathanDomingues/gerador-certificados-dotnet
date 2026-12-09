namespace GeradorCertificados.Core.Seguranca;

/// <summary>
/// Chaves HMAC usadas para assinar os códigos de validação.
/// Permite rotação: novos códigos usam <see cref="ChaveAtiva"/>; códigos antigos continuam
/// válidos enquanto a chave correspondente permanecer em <see cref="Chaves"/>.
/// </summary>
public sealed class OpcoesCodigoValidacao
{
    public const string Secao = "CodigoValidacao";

    /// <summary>Tamanho mínimo do segredo, em bytes (256 bits, o tamanho do bloco de saída do SHA-256).</summary>
    public const int TamanhoMinimoChave = 32;

    /// <summary>Identificador (0–255) → segredo em Base64.</summary>
    public Dictionary<string, string> Chaves { get; init; } = [];

    public byte ChaveAtiva { get; init; } = 1;
}
