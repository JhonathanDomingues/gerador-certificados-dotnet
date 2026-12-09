using System.Security.Cryptography;
using System.Text;
using GeradorCertificados.Core.Modelos;
using GeradorCertificados.Core.Seguranca;

namespace GeradorCertificados.Tests.Apoio;

/// <summary>Dados fictícios e utilitários compartilhados pelos testes.</summary>
internal static class Dados
{
    public static readonly string ChaveTeste = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes("chave-de-teste")));
    public static readonly string OutraChave = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes("outra-chave")));

    public static string CaminhoAmostra(string arquivo) => Path.Combine(AppContext.BaseDirectory, "Amostras", arquivo);

    public static ServicoCodigoValidacao Codigos(string? chave = null, byte id = 1) =>
        new(new OpcoesCodigoValidacao { Chaves = { [id.ToString(System.Globalization.CultureInfo.InvariantCulture)] = chave ?? ChaveTeste }, ChaveAtiva = id });

    public static DadosEvento Evento(TemplateCertificado template = TemplateCertificado.Classico) => new()
    {
        Nome = "Semana de Tecnologia 2026",
        CargaHoraria = 20,
        Data = new DateOnly(2026, 11, 14),
        Local = "Goiânia (GO)",
        Assinante = "Marina Vasconcelos Prado",
        CargoAssinante = "Diretora Acadêmica",
        Template = template,
        CorPrimaria = "#1F3A5F",
    };

    public static Participante Participante(string nome = "Ana Beatriz dos Santos", TipoParticipante tipo = TipoParticipante.Participante) =>
        new(nome, "ana@example.com", "Nuvem Clara Tecnologia", tipo);

    public static byte[] Csv(string conteudo) => Encoding.UTF8.GetBytes(conteudo);
}
