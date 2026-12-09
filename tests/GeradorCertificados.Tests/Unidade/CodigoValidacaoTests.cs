using System.Buffers.Text;
using GeradorCertificados.Core.Seguranca;
using GeradorCertificados.Tests.Apoio;

namespace GeradorCertificados.Tests.Unidade;

public class CodigoValidacaoTests
{
    private static readonly DadosCodigo Exemplo = new("Eduarda Nogueira D'Ávila", "Semana de Tecnologia 2026", new DateOnly(2026, 11, 14), 20);

    [Fact]
    public void Codigo_gerado_e_validado_devolve_os_mesmos_dados()
    {
        var servico = Dados.Codigos();
        var codigo = servico.Gerar(Exemplo);

        servico.Validar(codigo, out var dados).ShouldBe(StatusCodigo.Valido);
        dados.ShouldBe(Exemplo);
    }

    [Fact]
    public void Codigo_e_deterministico_e_seguro_para_url()
    {
        var servico = Dados.Codigos();
        var codigo = servico.Gerar(Exemplo);

        servico.Gerar(Exemplo).ShouldBe(codigo);
        codigo.ShouldMatch("^[A-Za-z0-9_-]+$");
        Uri.EscapeDataString(codigo).ShouldBe(codigo);
    }

    [Fact]
    public void Qualquer_byte_alterado_e_detectado()
    {
        var servico = Dados.Codigos();
        var bytes = Base64Url.DecodeFromChars(servico.Gerar(Exemplo));

        // Altera cada byte (cabeçalho, dados e assinatura) e confere que nenhum passa.
        for (var i = 0; i < bytes.Length; i++)
        {
            var adulterado = (byte[])bytes.Clone();
            adulterado[i] ^= 0x01;
            servico.Validar(Base64Url.EncodeToString(adulterado), out _).ShouldNotBe(StatusCodigo.Valido, $"byte {i}");
        }
    }

    [Fact]
    public void Trocar_o_nome_no_codigo_e_detectado_como_adulteracao()
    {
        var servico = Dados.Codigos();
        var original = servico.Gerar(Exemplo);
        var outro = servico.Gerar(Exemplo with { Participante = "Fulano de Tal" });

        // Monta um código com os dados de um e a assinatura do outro.
        var a = Base64Url.DecodeFromChars(original);
        var b = Base64Url.DecodeFromChars(outro);
        var frankenstein = b[..^16].Concat(a[^16..]).ToArray();

        servico.Validar(Base64Url.EncodeToString(frankenstein), out var dados).ShouldBe(StatusCodigo.Adulterado);
        dados.ShouldBeNull();
    }

    [Fact]
    public void Codigo_assinado_com_outra_chave_e_rejeitado()
    {
        var codigo = Dados.Codigos(Dados.OutraChave).Gerar(Exemplo);
        Dados.Codigos().Validar(codigo, out _).ShouldBe(StatusCodigo.Adulterado);
    }

    [Fact]
    public void Rotacao_de_chave_mantem_codigos_antigos_validos()
    {
        var antigo = Dados.Codigos(Dados.ChaveTeste, id: 1).Gerar(Exemplo);
        var rotacionado = new ServicoCodigoValidacao(new OpcoesCodigoValidacao
        {
            Chaves = { ["1"] = Dados.ChaveTeste, ["2"] = Dados.OutraChave },
            ChaveAtiva = 2,
        });

        rotacionado.Validar(antigo, out _).ShouldBe(StatusCodigo.Valido);
        var novo = rotacionado.Gerar(Exemplo);
        novo.ShouldNotBe(antigo);
        rotacionado.Validar(novo, out _).ShouldBe(StatusCodigo.Valido);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("não-é-base64!")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void Codigo_malformado_e_identificado(string codigo) =>
        Dados.Codigos().Validar(codigo, out _).ShouldBe(StatusCodigo.Malformado);

    [Fact]
    public void Chave_curta_ou_ausente_impede_a_criacao_do_servico()
    {
        Should.Throw<ArgumentException>(() => Dados.Codigos(Convert.ToBase64String(new byte[16])));
        Should.Throw<ArgumentException>(() => new ServicoCodigoValidacao(new OpcoesCodigoValidacao()));
    }
}
