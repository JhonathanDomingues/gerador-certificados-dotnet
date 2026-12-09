using GeradorCertificados.Core.Modelos;
using GeradorCertificados.Core.Validacao;
using GeradorCertificados.Tests.Apoio;

namespace GeradorCertificados.Tests.Unidade;

public class ValidacaoTests
{
    private readonly ValidadorLote _lote = new(new ValidadorLinha());

    private static LinhaPlanilha Linha(int n, string? nome, string? email, string? tipo = null, string? empresa = null) =>
        new(n, nome, email, empresa, tipo);

    [Fact]
    public void Linha_valida_vira_participante_normalizado()
    {
        var r = _lote.Validar([Linha(2, "MARIA DAS DORES", "Maria@Example.com", "PALESTRANTE", "  ACME  ")]);

        r.Erros.ShouldBeEmpty();
        r.Validos.ShouldHaveSingleItem().Participante
            .ShouldBe(new Participante("Maria das Dores", "maria@example.com", "ACME", TipoParticipante.Palestrante));
    }

    [Theory]
    [InlineData(null, "ana@example.com", "nome", "obrigatório")]
    [InlineData("Ana", "ana@example.com", "nome", "entre 5 e 100")]
    [InlineData("Anastácia", "ana@example.com", "nome", "nome e sobrenome")]
    [InlineData("Ana L1ma", "ana@example.com", "nome", "caracteres inválidos")]
    [InlineData("Ana Lima", "", "email", "obrigatório")]
    [InlineData("Ana Lima", "ana@", "email", "inválido")]
    [InlineData("Ana Lima", "ana@exemplo", "email", "inválido")]
    [InlineData("Ana Lima", "ana lima@example.com", "email", "inválido")]
    public void Linha_invalida_gera_erro_no_campo_certo(string? nome, string? email, string campo, string trecho)
    {
        var r = _lote.Validar([Linha(7, nome, email)]);

        r.Validos.ShouldBeEmpty();
        var erro = r.Erros.ShouldHaveSingleItem();
        erro.Linha.ShouldBe(7);
        erro.Campo.ShouldBe(campo);
        erro.Mensagem.ShouldContain(trecho);
    }

    [Fact]
    public void Tipo_desconhecido_e_rejeitado_e_vazio_vira_participante()
    {
        var r = _lote.Validar([Linha(2, "Ana Lima", "a@example.com", "Visitante"), Linha(3, "Bruno Costa", "b@example.com", "")]);

        r.Erros.ShouldHaveSingleItem().Campo.ShouldBe("tipo");
        r.Validos.ShouldHaveSingleItem().Participante.Tipo.ShouldBe(TipoParticipante.Participante);
    }

    [Fact]
    public void Email_duplicado_no_lote_aponta_a_primeira_ocorrencia()
    {
        var r = _lote.Validar([Linha(2, "Ana Lima", "ana@example.com"), Linha(5, "Ana Lima Souza", "ANA@example.com")]);

        r.Validos.Count.ShouldBe(1);
        var erro = r.Erros.ShouldHaveSingleItem();
        erro.Linha.ShouldBe(5);
        erro.Mensagem.ShouldContain("linha 2");
    }

    [Fact]
    public void Uma_linha_invalida_nao_impede_as_demais()
    {
        var r = _lote.Validar([Linha(2, "Ana Lima", "a@example.com"), Linha(3, "R", "rafael.@example"), Linha(4, "Bruno Costa", "b@example.com")]);

        r.Validos.Select(v => v.Linha).ShouldBe([2, 4]);
        r.LinhasInvalidas.ShouldBe(1);
        r.Erros.Count.ShouldBe(2); // nome e e-mail da linha 3
    }

    [Fact]
    public void Evento_valido_passa_e_invalido_lista_os_campos()
    {
        var validador = new ValidadorEvento();
        validador.Validate(Dados.Evento()).IsValid.ShouldBeTrue();

        var invalido = Dados.Evento() with { Nome = "", CargaHoraria = 0, CorPrimaria = "azul" };
        validador.Validate(invalido).Errors.Select(e => e.PropertyName)
            .ShouldBe(["Nome", "CargaHoraria", "CorPrimaria"], ignoreOrder: true);
    }
}
