using System.Buffers.Binary;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace GeradorCertificados.Core.Seguranca;

/// <summary>Dados que o código de validação carrega e protege contra adulteração.</summary>
public sealed record DadosCodigo(string Participante, string Evento, DateOnly Data, int CargaHoraria);

/// <summary>Resultado da verificação de um código.</summary>
public enum StatusCodigo
{
    Valido,

    /// <summary>Não é Base64url, tem versão desconhecida ou estrutura quebrada.</summary>
    Malformado,

    /// <summary>A assinatura não confere (dados alterados ou chave desconhecida).</summary>
    Adulterado,
}

/// <summary>
/// Gera e verifica códigos de validação <b>autocontidos</b>: o próprio código carrega os dados
/// do certificado e uma assinatura HMAC-SHA256 truncada. Assim a validação não precisa de banco.
/// </summary>
/// <remarks>
/// Layout binário (antes do Base64url):
/// <code>
/// [versão:1][id-chave:1][dias desde 2000-01-01:2][carga horária:2][participante UTF-8][0x1F][evento UTF-8][HMAC:16]
/// </code>
/// O HMAC cobre todos os bytes anteriores, incluindo versão e id da chave.
/// Os dados <b>não são cifrados</b>: são os mesmos impressos no certificado. Por isso
/// e-mail e documentos pessoais ficam de fora (minimização de dados, LGPD).
/// </remarks>
public sealed class ServicoCodigoValidacao
{
    private const byte Versao = 1;
    private const byte Separador = 0x1F; // "unit separator" ASCII: nunca aparece em nomes.
    private const int TamanhoCabecalho = 6;
    private const int TamanhoAssinatura = 16; // 128 bits: inviável de forjar por força bruta online.
    private const int TamanhoMaximoCodigo = 512;
    private static readonly DateOnly Epoca = new(2000, 1, 1);

    private readonly Dictionary<byte, byte[]> _chaves;
    private readonly byte _chaveAtiva;

    public ServicoCodigoValidacao(OpcoesCodigoValidacao opcoes)
    {
        ArgumentNullException.ThrowIfNull(opcoes);
        _chaves = [];
        foreach (var (id, segredo) in opcoes.Chaves)
        {
            if (!byte.TryParse(id, out var idByte))
            {
                throw new ArgumentException($"Id de chave inválido: '{id}'. Use um número de 0 a 255.", nameof(opcoes));
            }

            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(segredo);
            }
            catch (FormatException ex)
            {
                throw new ArgumentException($"A chave '{id}' não está em Base64.", nameof(opcoes), ex);
            }

            if (bytes.Length < OpcoesCodigoValidacao.TamanhoMinimoChave)
            {
                throw new ArgumentException($"A chave '{id}' tem {bytes.Length} bytes; o mínimo é {OpcoesCodigoValidacao.TamanhoMinimoChave}.", nameof(opcoes));
            }

            _chaves[idByte] = bytes;
        }

        if (!_chaves.ContainsKey(opcoes.ChaveAtiva))
        {
            throw new ArgumentException($"A chave ativa '{opcoes.ChaveAtiva}' não está configurada em {OpcoesCodigoValidacao.Secao}:Chaves.", nameof(opcoes));
        }

        _chaveAtiva = opcoes.ChaveAtiva;
    }

    public string Gerar(DadosCodigo dados)
    {
        ArgumentNullException.ThrowIfNull(dados);
        if (dados.Participante.Contains((char)Separador, StringComparison.Ordinal) || dados.Evento.Contains((char)Separador, StringComparison.Ordinal))
        {
            throw new ArgumentException("Os textos não podem conter o caractere separador U+001F.", nameof(dados));
        }

        var dias = dados.Data.DayNumber - Epoca.DayNumber;
        if (dias is < 0 or > ushort.MaxValue || dados.CargaHoraria is < 0 or > ushort.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(dados), "Data ou carga horária fora do intervalo representável.");
        }

        var participante = Encoding.UTF8.GetBytes(dados.Participante);
        var evento = Encoding.UTF8.GetBytes(dados.Evento);
        var tamanhoDados = TamanhoCabecalho + participante.Length + 1 + evento.Length;
        var buffer = new byte[tamanhoDados + TamanhoAssinatura];

        buffer[0] = Versao;
        buffer[1] = _chaveAtiva;
        BinaryPrimitives.WriteUInt16BigEndian(buffer.AsSpan(2), (ushort)dias);
        BinaryPrimitives.WriteUInt16BigEndian(buffer.AsSpan(4), (ushort)dados.CargaHoraria);
        participante.CopyTo(buffer, TamanhoCabecalho);
        buffer[TamanhoCabecalho + participante.Length] = Separador;
        evento.CopyTo(buffer, TamanhoCabecalho + participante.Length + 1);

        Assinar(_chaves[_chaveAtiva], buffer.AsSpan(0, tamanhoDados), buffer.AsSpan(tamanhoDados));
        return Base64Url.EncodeToString(buffer);
    }

    public StatusCodigo Validar(string? codigo, out DadosCodigo? dados)
    {
        dados = null;
        if (string.IsNullOrWhiteSpace(codigo) || codigo.Length > TamanhoMaximoCodigo)
        {
            return StatusCodigo.Malformado;
        }

        byte[] buffer;
        try
        {
            buffer = Base64Url.DecodeFromChars(codigo.Trim());
        }
        catch (FormatException)
        {
            return StatusCodigo.Malformado;
        }

        if (buffer.Length < TamanhoCabecalho + 1 + TamanhoAssinatura || buffer[0] != Versao)
        {
            return StatusCodigo.Malformado;
        }

        var tamanhoDados = buffer.Length - TamanhoAssinatura;
        if (!_chaves.TryGetValue(buffer[1], out var chave))
        {
            return StatusCodigo.Adulterado;
        }

        Span<byte> esperado = stackalloc byte[TamanhoAssinatura];
        Assinar(chave, buffer.AsSpan(0, tamanhoDados), esperado);

        // Comparação em tempo constante: não vaza quantos bytes conferem.
        if (!CryptographicOperations.FixedTimeEquals(esperado, buffer.AsSpan(tamanhoDados)))
        {
            return StatusCodigo.Adulterado;
        }

        var corpo = buffer.AsSpan(TamanhoCabecalho, tamanhoDados - TamanhoCabecalho);
        var posSeparador = corpo.IndexOf(Separador);
        if (posSeparador < 0)
        {
            return StatusCodigo.Malformado;
        }

        dados = new DadosCodigo(
            Encoding.UTF8.GetString(corpo[..posSeparador]),
            Encoding.UTF8.GetString(corpo[(posSeparador + 1)..]),
            DateOnly.FromDayNumber(Epoca.DayNumber + BinaryPrimitives.ReadUInt16BigEndian(buffer.AsSpan(2))),
            BinaryPrimitives.ReadUInt16BigEndian(buffer.AsSpan(4)));
        return StatusCodigo.Valido;
    }

    private static void Assinar(byte[] chave, ReadOnlySpan<byte> dados, Span<byte> destino)
    {
        Span<byte> completo = stackalloc byte[HMACSHA256.HashSizeInBytes];
        HMACSHA256.HashData(chave, dados, completo);
        completo[..TamanhoAssinatura].CopyTo(destino);
    }
}
