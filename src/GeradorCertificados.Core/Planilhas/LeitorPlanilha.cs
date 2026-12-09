using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using CsvHelper;
using CsvHelper.Configuration;
using GeradorCertificados.Core.Modelos;

namespace GeradorCertificados.Core.Planilhas;

/// <summary>Formatos de planilha suportados.</summary>
public enum FormatoPlanilha
{
    Csv,
    Xlsx,
}

/// <summary>
/// Lê participantes de CSV (UTF-8 ou Latin-1, separador <c>;</c>, <c>,</c> ou tab) ou XLSX
/// (primeira aba). Não valida o conteúdo: só transforma o arquivo em <see cref="LinhaPlanilha"/>.
/// </summary>
public static class LeitorPlanilha
{
    // Assinatura ZIP ("PK\x03\x04"): todo .xlsx é um pacote ZIP.
    private static ReadOnlySpan<byte> AssinaturaZip => [0x50, 0x4B, 0x03, 0x04];

    /// <summary>
    /// Detecta o formato pelo conteúdo (bytes mágicos), não só pela extensão,
    /// para não confiar no nome de arquivo enviado pelo cliente.
    /// </summary>
    public static FormatoPlanilha DetectarFormato(ReadOnlySpan<byte> conteudo, string? nomeArquivo)
    {
        if (conteudo.StartsWith(AssinaturaZip))
        {
            return FormatoPlanilha.Xlsx;
        }

        var extensao = Path.GetExtension(nomeArquivo ?? string.Empty).ToLowerInvariant();
        if (extensao is ".xlsx" or ".xlsm")
        {
            throw new PlanilhaInvalidaException("O arquivo tem extensão .xlsx, mas o conteúdo não é uma planilha Excel válida.");
        }

        if (extensao is not ("" or ".csv" or ".txt"))
        {
            throw new PlanilhaInvalidaException($"Extensão '{extensao}' não suportada. Envie um arquivo .csv ou .xlsx.");
        }

        return FormatoPlanilha.Csv;
    }

    /// <summary>Lê a planilha inteira, respeitando um limite de linhas de dados.</summary>
    /// <exception cref="PlanilhaInvalidaException">Arquivo ilegível, sem cabeçalho ou acima do limite.</exception>
    public static IReadOnlyList<LinhaPlanilha> Ler(byte[] conteudo, string? nomeArquivo, int maximoLinhas)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximoLinhas);

        if (conteudo.Length == 0)
        {
            throw new PlanilhaInvalidaException("O arquivo enviado está vazio.");
        }

        var linhas = DetectarFormato(conteudo, nomeArquivo) switch
        {
            FormatoPlanilha.Xlsx => LerXlsx(conteudo, maximoLinhas),
            _ => LerCsv(conteudo, maximoLinhas),
        };

        if (linhas.Count == 0)
        {
            throw new PlanilhaInvalidaException("A planilha não contém nenhuma linha de participante.");
        }

        return linhas;
    }

    private static List<LinhaPlanilha> LerCsv(byte[] conteudo, int maximoLinhas)
    {
        var texto = DecodificarTexto(conteudo);
        var config = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            DetectDelimiter = true,
            DetectDelimiterValues = [";", ",", "\t"],
            TrimOptions = TrimOptions.Trim,
            MissingFieldFound = null,
            BadDataFound = null,
            IgnoreBlankLines = true,
        };

        using var leitor = new StringReader(texto);
        using var csv = new CsvReader(leitor, config);

        if (!csv.Read() || !csv.ReadHeader() || csv.HeaderRecord is null)
        {
            throw new PlanilhaInvalidaException("O CSV não possui cabeçalho.");
        }

        var mapa = Colunas.Mapear(csv.HeaderRecord);
        var linhas = new List<LinhaPlanilha>();
        while (csv.Read())
        {
            string? Campo(string nome) =>
                mapa.TryGetValue(nome, out var i) && csv.TryGetField<string>(i, out var v) ? v : null;

            var linha = new LinhaPlanilha(csv.Parser.Row, Campo(Colunas.Nome), Campo(Colunas.Email), Campo(Colunas.Empresa), Campo(Colunas.Tipo));
            Adicionar(linhas, linha, maximoLinhas);
        }

        return linhas;
    }

    private static List<LinhaPlanilha> LerXlsx(byte[] conteudo, int maximoLinhas)
    {
        XLWorkbook pasta;
        try
        {
            pasta = new XLWorkbook(new MemoryStream(conteudo, writable: false));
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or ArgumentException or FormatException or InvalidOperationException)
        {
            throw new PlanilhaInvalidaException("Não foi possível abrir o arquivo XLSX. Verifique se ele não está corrompido.", ex);
        }

        using (pasta)
        {
            var aba = pasta.Worksheets.FirstOrDefault()
                ?? throw new PlanilhaInvalidaException("A planilha XLSX não possui abas.");
            var usadas = aba.RowsUsed().ToList();
            if (usadas.Count == 0)
            {
                throw new PlanilhaInvalidaException("A planilha XLSX está vazia.");
            }

            var cabecalho = usadas[0];
            var ultimaColuna = cabecalho.LastCellUsed()?.Address.ColumnNumber ?? 0;
            var nomes = Enumerable.Range(1, ultimaColuna)
                .Select(c => (string?)cabecalho.Cell(c).GetFormattedString())
                .ToList();
            var mapa = Colunas.Mapear(nomes);

            var linhas = new List<LinhaPlanilha>();
            foreach (var row in usadas.Skip(1))
            {
                string? Campo(string nome) =>
                    mapa.TryGetValue(nome, out var i) ? row.Cell(i + 1).GetFormattedString().Trim() : null;

                Adicionar(linhas, new LinhaPlanilha(row.RowNumber(), Campo(Colunas.Nome), Campo(Colunas.Email), Campo(Colunas.Empresa), Campo(Colunas.Tipo)), maximoLinhas);
            }

            return linhas;
        }
    }

    private static void Adicionar(List<LinhaPlanilha> linhas, LinhaPlanilha linha, int maximoLinhas)
    {
        // Linhas totalmente vazias (comuns no fim de planilhas) são ignoradas em silêncio.
        if (string.IsNullOrWhiteSpace(linha.Nome) && string.IsNullOrWhiteSpace(linha.Email) &&
            string.IsNullOrWhiteSpace(linha.Empresa) && string.IsNullOrWhiteSpace(linha.Tipo))
        {
            return;
        }

        if (linhas.Count >= maximoLinhas)
        {
            throw new PlanilhaInvalidaException($"A planilha excede o limite de {maximoLinhas} participantes por lote. Divida o arquivo em lotes menores.");
        }

        linhas.Add(linha);
    }

    /// <summary>
    /// O Excel brasileiro costuma exportar CSV em Windows-1252. Tentamos UTF-8 estrito
    /// e, se houver bytes inválidos, caímos para Latin-1 (compatível para letras acentuadas).
    /// </summary>
    private static string DecodificarTexto(byte[] conteudo)
    {
        try
        {
            var utf8Estrito = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
            var texto = utf8Estrito.GetString(conteudo);
            return texto.TrimStart('﻿');
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(conteudo);
        }
    }
}
