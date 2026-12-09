using System.Text;
using ClosedXML.Excel;
using GeradorCertificados.Core.Planilhas;
using GeradorCertificados.Tests.Apoio;

namespace GeradorCertificados.Tests.Unidade;

public class LeitorPlanilhaTests
{
    [Fact]
    public void Le_csv_com_ponto_e_virgula_e_numera_linhas_como_na_planilha()
    {
        var linhas = LeitorPlanilha.Ler(Dados.Csv("nome;email;empresa;tipo\nAna Lima;ana@example.com;ACME;palestrante\nBruno Costa;bruno@example.com;;\n"), "p.csv", 100);

        linhas.Count.ShouldBe(2);
        linhas[0].Numero.ShouldBe(2);
        linhas[0].Nome.ShouldBe("Ana Lima");
        linhas[0].Tipo.ShouldBe("palestrante");
        linhas[1].Numero.ShouldBe(3);
        linhas[1].Empresa.ShouldBeNullOrEmpty();
    }

    [Fact]
    public void Le_csv_com_virgula_aspas_e_cabecalho_com_sinonimos()
    {
        var csv = "Nome Completo,E-mail,Instituição,Categoria\n\"Silva, Ana\",ana@example.com,\"Empresa, Ltda\",Voluntário\n";
        var linha = LeitorPlanilha.Ler(Dados.Csv(csv), "p.csv", 100).ShouldHaveSingleItem();

        linha.Nome.ShouldBe("Silva, Ana");
        linha.Email.ShouldBe("ana@example.com");
        linha.Empresa.ShouldBe("Empresa, Ltda");
        linha.Tipo.ShouldBe("Voluntário");
    }

    [Fact]
    public void Le_csv_em_latin1_exportado_pelo_excel()
    {
        var bytes = Encoding.Latin1.GetBytes("nome;email\nJoão Conceição;joao@example.com\n");
        LeitorPlanilha.Ler(bytes, "p.csv", 100).ShouldHaveSingleItem().Nome.ShouldBe("João Conceição");
    }

    [Fact]
    public void Ignora_bom_utf8_e_linhas_vazias()
    {
        var bytes = Encoding.UTF8.GetPreamble().Concat(Dados.Csv("nome;email\n\nAna Lima;ana@example.com\n;;\n")).ToArray();
        LeitorPlanilha.Ler(bytes, "p.csv", 100).ShouldHaveSingleItem().Nome.ShouldBe("Ana Lima");
    }

    [Fact]
    public void Cabecalho_sem_coluna_obrigatoria_gera_erro_claro()
    {
        var ex = Should.Throw<PlanilhaInvalidaException>(() => LeitorPlanilha.Ler(Dados.Csv("nome;empresa\nAna;X\n"), "p.csv", 100));
        ex.Message.ShouldContain("'email'");
    }

    [Fact]
    public void Lote_acima_do_limite_de_linhas_e_rejeitado()
    {
        var csv = "nome;email\n" + string.Concat(Enumerable.Range(1, 4).Select(i => $"Pessoa Teste;p{i}@example.com\n"));
        Should.Throw<PlanilhaInvalidaException>(() => LeitorPlanilha.Ler(Dados.Csv(csv), "p.csv", 3)).Message.ShouldContain("limite de 3");
    }

    [Theory]
    [InlineData("")]
    [InlineData("nome;email\n")]
    public void Planilha_vazia_e_rejeitada(string conteudo) =>
        Should.Throw<PlanilhaInvalidaException>(() => LeitorPlanilha.Ler(Dados.Csv(conteudo), "p.csv", 10));

    [Fact]
    public void Extensao_nao_suportada_e_rejeitada() =>
        Should.Throw<PlanilhaInvalidaException>(() => LeitorPlanilha.Ler(Dados.Csv("nome;email"), "planilha.pdf", 10));

    [Fact]
    public void Arquivo_xlsx_falso_e_rejeitado_pelo_conteudo() =>
        Should.Throw<PlanilhaInvalidaException>(() => LeitorPlanilha.Ler(Dados.Csv("nome;email\nAna;a@b.com"), "p.xlsx", 10))
            .Message.ShouldContain("não é uma planilha Excel");

    [Fact]
    public void Le_xlsx_gerado_em_memoria()
    {
        using var pasta = new XLWorkbook();
        var aba = pasta.Worksheets.Add("Dados");
        aba.Cell(1, 1).Value = "EMAIL";
        aba.Cell(1, 2).Value = "Nome";
        aba.Cell(1, 3).Value = "Tipo";
        aba.Cell(2, 1).Value = "ana@example.com";
        aba.Cell(2, 2).Value = "Ana Lima";
        aba.Cell(2, 3).Value = "Palestrante";
        aba.Cell(4, 1).Value = "bruno@example.com";
        aba.Cell(4, 2).Value = "Bruno Costa";
        using var ms = new MemoryStream();
        pasta.SaveAs(ms);

        // Detecta XLSX pelos bytes mágicos, mesmo sem extensão no nome.
        var linhas = LeitorPlanilha.Ler(ms.ToArray(), "upload", 10);

        linhas.Count.ShouldBe(2);
        linhas[0].ShouldBe(new(2, "Ana Lima", "ana@example.com", null, "Palestrante"));
        linhas[1].Numero.ShouldBe(4);
    }

    [Theory]
    [InlineData("participantes.csv")]
    [InlineData("participantes.xlsx")]
    public void Amostras_do_repositorio_tem_11_linhas_com_mesmos_dados(string arquivo)
    {
        var linhas = LeitorPlanilha.Ler(File.ReadAllBytes(Dados.CaminhoAmostra(arquivo)), arquivo, 500);

        linhas.Count.ShouldBe(11);
        linhas[0].Nome.ShouldBe("ANA BEATRIZ DOS SANTOS LIMA");
        linhas[^1].Numero.ShouldBe(12);
    }
}
