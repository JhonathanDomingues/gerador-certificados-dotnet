using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using GeradorCertificados.Core.Modelos;
using GeradorCertificados.Core.Pdf;
using GeradorCertificados.Core.Seguranca;
using GeradorCertificados.Core.Texto;
using GeradorCertificados.Core.Validacao;

namespace GeradorCertificados.Core.Emissao;

/// <summary>Formato de saída do lote.</summary>
public enum FormatoSaida
{
    /// <summary>ZIP com um PDF por participante e o <c>relatorio.json</c>.</summary>
    Zip,

    /// <summary>Um único PDF multipágina (útil para impressão).</summary>
    Unico,
}

/// <summary>Arquivo pronto para download, mais o relatório do lote.</summary>
public sealed record ResultadoLote(byte[] Conteudo, string ContentType, string NomeArquivo, RelatorioLote Relatorio);

/// <summary>
/// Orquestra a emissão: valida as linhas, gera o código de validação de cada certificado,
/// renderiza os PDFs em paralelo e empacota o resultado.
/// </summary>
public sealed class EmissorCertificados(
    ValidadorLote validadorLote,
    ServicoCodigoValidacao codigos,
    IGeradorCertificadoPdf geradorPdf,
    TimeProvider relogio)
{
    public static readonly JsonSerializerOptions OpcoesJson = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Monta os dados de um certificado, incluindo código e URL de validação.</summary>
    public CertificadoParaEmissao Preparar(Participante participante, DadosEvento evento, Uri urlBaseValidacao)
    {
        ArgumentNullException.ThrowIfNull(participante);
        ArgumentNullException.ThrowIfNull(evento);
        ArgumentNullException.ThrowIfNull(urlBaseValidacao);

        var codigo = codigos.Gerar(new DadosCodigo(participante.Nome, evento.Nome, evento.Data, evento.CargaHoraria));

        // Garante a barra final; sem ela, "https://x/app" + "certificados/..." perderia o "/app".
        var baseComBarra = urlBaseValidacao.AbsoluteUri.EndsWith('/') ? urlBaseValidacao : new Uri(urlBaseValidacao.AbsoluteUri + "/");
        var url = new Uri(baseComBarra, $"certificados/validar/{codigo}");
        return new CertificadoParaEmissao(participante, evento, codigo, url);
    }

    /// <summary>Gera o lote. Linhas inválidas entram no relatório e não interrompem o processamento.</summary>
    /// <exception cref="LoteSemParticipantesValidosException">Nenhuma linha passou na validação.</exception>
    public async Task<ResultadoLote> EmitirLoteAsync(
        IReadOnlyList<LinhaPlanilha> linhas,
        DadosEvento evento,
        Uri urlBaseValidacao,
        FormatoSaida formato,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(linhas);
        var validacao = validadorLote.Validar(linhas);
        if (validacao.Validos.Count == 0)
        {
            throw new LoteSemParticipantesValidosException(validacao.Erros);
        }

        var certificados = validacao.Validos
            .Select(v => (v.Linha, Certificado: Preparar(v.Participante, evento, urlBaseValidacao)))
            .ToList();

        var itens = certificados
            .Select((c, i) => new ItemRelatorio(
                c.Linha,
                c.Certificado.Participante.Nome,
                c.Certificado.Participante.Email,
                $"{i + 1:000}-{Normalizar.Slug(c.Certificado.Participante.Nome)}.pdf",
                c.Certificado.CodigoValidacao))
            .ToList();

        var relatorio = new RelatorioLote(
            evento.Nome,
            evento.Template.Id(),
            relogio.GetUtcNow(),
            linhas.Count,
            certificados.Count,
            validacao.LinhasInvalidas,
            itens,
            validacao.Erros);

        var nomeBase = Normalizar.Slug(evento.Nome);
        if (formato == FormatoSaida.Unico)
        {
            var pdf = geradorPdf.GerarMultipagina(certificados.Select(c => c.Certificado).ToList());
            return new ResultadoLote(pdf, "application/pdf", $"certificados-{nomeBase}.pdf", relatorio);
        }

        // A renderização domina o custo; cada documento é independente, então paralelizamos.
        var pdfs = new byte[certificados.Count][];
        await Parallel.ForAsync(0, certificados.Count, new ParallelOptions
        {
            CancellationToken = cancellationToken,
            MaxDegreeOfParallelism = Environment.ProcessorCount,
        }, (i, _) =>
        {
            pdfs[i] = geradorPdf.Gerar(certificados[i].Certificado);
            return ValueTask.CompletedTask;
        }).ConfigureAwait(false);

        var zip = Empacotar(itens, pdfs, relatorio);
        return new ResultadoLote(zip, "application/zip", $"certificados-{nomeBase}.zip", relatorio);
    }

    private static byte[] Empacotar(List<ItemRelatorio> itens, byte[][] pdfs, RelatorioLote relatorio)
    {
        using var memoria = new MemoryStream();
        using (var zip = new ZipArchive(memoria, ZipArchiveMode.Create, leaveOpen: true))
        {
            for (var i = 0; i < itens.Count; i++)
            {
                // PDF já é comprimido internamente: comprimir de novo só gasta CPU.
                var entrada = zip.CreateEntry(itens[i].Arquivo, CompressionLevel.NoCompression);
                using var destino = entrada.Open();
                destino.Write(pdfs[i]);
            }

            var json = zip.CreateEntry("relatorio.json", CompressionLevel.Optimal);
            using var saida = json.Open();
            JsonSerializer.Serialize(saida, relatorio, OpcoesJson);
        }

        return memoria.ToArray();
    }
}

/// <summary>Todas as linhas do lote são inválidas: não há o que gerar.</summary>
public sealed class LoteSemParticipantesValidosException : Exception
{
    public LoteSemParticipantesValidosException()
        : this([])
    {
    }

    public LoteSemParticipantesValidosException(string message)
        : base(message)
    {
        Erros = [];
    }

    public LoteSemParticipantesValidosException(string message, Exception innerException)
        : base(message, innerException)
    {
        Erros = [];
    }

    public LoteSemParticipantesValidosException(IReadOnlyList<ErroLinha> erros)
        : base("Nenhuma linha da planilha passou na validação.")
    {
        Erros = erros;
    }

    public IReadOnlyList<ErroLinha> Erros { get; }
}
