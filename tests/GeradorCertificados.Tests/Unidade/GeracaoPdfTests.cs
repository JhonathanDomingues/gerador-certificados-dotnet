using System.IO.Compression;
using System.Text.Json;
using GeradorCertificados.Core.Emissao;
using GeradorCertificados.Core.Modelos;
using GeradorCertificados.Core.Pdf;
using GeradorCertificados.Core.Planilhas;
using GeradorCertificados.Core.Validacao;
using GeradorCertificados.Tests.Apoio;
using UglyToad.PdfPig;

namespace GeradorCertificados.Tests.Unidade;

public class GeracaoPdfTests
{
    private static readonly Uri UrlBase = new("https://certificados.example.com/app");
    private readonly GeradorCertificadoPdf _gerador = new();
    private readonly EmissorCertificados _emissor = new(new ValidadorLote(new ValidadorLinha()), Dados.Codigos(), new GeradorCertificadoPdf(), TimeProvider.System);

    [Theory]
    [InlineData(TemplateCertificado.Classico)]
    [InlineData(TemplateCertificado.Moderno)]
    public void Gera_pdf_valido_de_uma_pagina_com_o_nome_do_participante(TemplateCertificado template)
    {
        var certificado = _emissor.Preparar(Dados.Participante(), Dados.Evento(template), UrlBase);

        var pdf = _gerador.Gerar(certificado);

        pdf.AsSpan(0, 5).ToArray().ShouldBe("%PDF-"u8.ToArray());
        using var documento = PdfDocument.Open(pdf);
        documento.NumberOfPages.ShouldBe(1);
        var texto = documento.GetPage(1).Text;
        texto.ShouldContain("Ana Beatriz dos Santos");
        texto.ShouldContain("Semana de Tecnologia 2026");
        texto.ShouldContain("20 horas");
    }

    [Fact]
    public void Url_de_validacao_preserva_o_caminho_base()
    {
        var certificado = _emissor.Preparar(Dados.Participante(), Dados.Evento(), UrlBase);
        certificado.UrlValidacao.AbsoluteUri.ShouldBe($"https://certificados.example.com/app/certificados/validar/{certificado.CodigoValidacao}");
    }

    [Fact]
    public void Gera_pdf_multipagina_com_uma_pagina_por_participante()
    {
        var certificados = Enumerable.Range(1, 3)
            .Select(i => _emissor.Preparar(Dados.Participante($"Pessoa Número {i}"), Dados.Evento(), UrlBase))
            .ToList();

        using var documento = PdfDocument.Open(_gerador.GerarMultipagina(certificados));
        documento.NumberOfPages.ShouldBe(3);
    }

    [Fact]
    public void Gera_png_para_documentacao()
    {
        var png = _gerador.GerarPng(_emissor.Preparar(Dados.Participante(), Dados.Evento(), UrlBase), dpi: 36);
        png.AsSpan(1, 3).ToArray().ShouldBe("PNG"u8.ToArray());
    }

    [Fact]
    public void Crachas_ocupam_oito_por_pagina()
    {
        var participantes = Enumerable.Range(1, 10)
            .Select(i => new Participante($"Pessoa {i} Silva", $"p{i}@example.com", i % 2 == 0 ? null : "ACME", (TipoParticipante)(i % 4)))
            .ToList();
        var evento = new EventoCracha("DevSummit 2026", new DateOnly(2026, 11, 14), "Brasília (DF)", "#5B3CC4", "Instituto Horizonte");

        using var documento = PdfDocument.Open(new GeradorCrachaPdf().Gerar(evento, participantes));

        documento.NumberOfPages.ShouldBe(2);
        documento.GetPage(2).Text.ShouldContain("Pessoa");
    }

    [Theory]
    [InlineData("Felipe Augusto Pereira Júnior", "Felipe", "Pereira Júnior")]
    [InlineData("Ana Beatriz dos Santos Lima", "Ana", "Lima")]
    [InlineData("Igor Neto", "Igor", "Neto")]
    public void Cracha_destaca_primeiro_nome_e_sobrenome(string nome, string primeiro, string sobrenome) =>
        GeradorCrachaPdf.NomeDeCracha(nome).ShouldBe((primeiro, sobrenome));

    [Fact]
    public void MeCard_escapa_caracteres_reservados() =>
        GeradorCrachaPdf.MeCard(new Participante("Ana Lima", "ana@example.com", "Silva; Souza & Cia", TipoParticipante.Participante))
            .ShouldBe(@"MECARD:N:Ana Lima;ORG:Silva\; Souza & Cia;EMAIL:ana@example.com;;");

    [Fact]
    public async Task Lote_da_amostra_gera_zip_com_10_pdfs_e_relatorio_com_a_linha_invalida()
    {
        var linhas = LeitorPlanilha.Ler(File.ReadAllBytes(Dados.CaminhoAmostra("participantes.csv")), "participantes.csv", 500);

        var resultado = await _emissor.EmitirLoteAsync(linhas, Dados.Evento(TemplateCertificado.Moderno), UrlBase, FormatoSaida.Zip);

        resultado.ContentType.ShouldBe("application/zip");
        using var zip = new ZipArchive(new MemoryStream(resultado.Conteudo));
        zip.Entries.Count(e => e.Name.EndsWith(".pdf", StringComparison.Ordinal)).ShouldBe(10);
        zip.Entries.ShouldContain(e => e.Name == "001-ana-beatriz-dos-santos-lima.pdf");

        await using var json = await zip.GetEntry("relatorio.json")!.OpenAsync();
        var relatorio = (await JsonSerializer.DeserializeAsync<RelatorioLote>(json, EmissorCertificados.OpcoesJson))!;
        relatorio.TotalLinhas.ShouldBe(11);
        relatorio.CertificadosGerados.ShouldBe(10);
        relatorio.LinhasInvalidas.ShouldBe(1);
        relatorio.Erros.ShouldAllBe(e => e.Linha == 9);
        relatorio.Certificados.Select(c => c.Linha).ShouldNotContain(9);
    }

    [Fact]
    public async Task Lote_sem_nenhuma_linha_valida_lanca_excecao_com_os_erros()
    {
        LinhaPlanilha[] linhas = [new(2, "X", "y", null, null)];
        var ex = await Should.ThrowAsync<LoteSemParticipantesValidosException>(
            () => _emissor.EmitirLoteAsync(linhas, Dados.Evento(), UrlBase, FormatoSaida.Zip));
        ex.Erros.ShouldNotBeEmpty();
    }
}
