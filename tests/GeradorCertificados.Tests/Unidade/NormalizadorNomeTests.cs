using GeradorCertificados.Core.Normalizacao;

namespace GeradorCertificados.Tests.Unidade;

public class NormalizadorNomeTests
{
    [Theory]
    [InlineData("MARIA DA SILVA", "Maria da Silva")]
    [InlineData("joão dos santos", "João dos Santos")]
    [InlineData("  ana   clara  DE   souza ", "Ana Clara de Souza")]
    [InlineData("PEDRO HENRIQUE DAS NEVES E CASTRO", "Pedro Henrique das Neves e Castro")]
    [InlineData("eduarda nogueira d'ávila", "Eduarda Nogueira D'Ávila")]
    [InlineData("ANA-LUÍSA FERREIRA", "Ana-Luísa Ferreira")]
    [InlineData("josé carlos pereira ii", "José Carlos Pereira II")]
    [InlineData("da silva junior", "Da Silva Junior")]
    [InlineData("ÉRICA ÇAMPOS", "Érica Çampos")]
    [InlineData("joana d’arc", "Joana D'Arc")]
    public void Normaliza_capitalizacao_de_nomes_brasileiros(string entrada, string esperado) =>
        NormalizadorNome.Normalizar(entrada).ShouldBe(esperado);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Nome_vazio_vira_string_vazia(string? entrada) =>
        NormalizadorNome.Normalizar(entrada).ShouldBeEmpty();
}
