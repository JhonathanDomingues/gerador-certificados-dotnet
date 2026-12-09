// Ferramentas de desenvolvimento:
//   amostras <pasta-samples>            gera participantes.xlsx a partir de participantes.csv
//   imagens  <pasta-samples> <pasta-docs> renderiza as imagens de exemplo do README
// Uso: dotnet run --project tools/GeradorCertificados.Ferramentas -- <comando> ...
using System.Security.Cryptography;
using System.Text;
using ClosedXML.Excel;
using GeradorCertificados.Core.Emissao;
using GeradorCertificados.Core.Modelos;
using GeradorCertificados.Core.Pdf;
using GeradorCertificados.Core.Planilhas;
using GeradorCertificados.Core.Seguranca;
using GeradorCertificados.Core.Validacao;

if (args.Length < 2)
{
    Console.Error.WriteLine("Uso: amostras <pasta-samples> | imagens <pasta-samples> <pasta-docs>");
    return 2;
}

var pastaAmostras = Path.GetFullPath(args[1]);
var csv = Path.Combine(pastaAmostras, "participantes.csv");
var linhas = LeitorPlanilha.Ler(await File.ReadAllBytesAsync(csv), csv, maximoLinhas: 500);

switch (args[0])
{
    case "amostras":
        GerarXlsx(linhas, Path.Combine(pastaAmostras, "participantes.xlsx"));
        return 0;
    case "imagens" when args.Length >= 3:
        GerarImagens(linhas, Path.GetFullPath(args[2]));
        return 0;
    default:
        Console.Error.WriteLine($"Comando desconhecido: {args[0]}");
        return 2;
}

static void GerarXlsx(IReadOnlyList<LinhaPlanilha> linhas, string destino)
{
    using var pasta = new XLWorkbook();
    var aba = pasta.Worksheets.Add("Participantes");
    string[] cabecalho = ["nome", "email", "empresa", "tipo"];
    for (var c = 0; c < cabecalho.Length; c++)
    {
        aba.Cell(1, c + 1).Value = cabecalho[c];
    }

    var r = 2;
    foreach (var l in linhas)
    {
        aba.Cell(r, 1).Value = l.Nome;
        aba.Cell(r, 2).Value = l.Email;
        aba.Cell(r, 3).Value = l.Empresa;
        aba.Cell(r, 4).Value = l.Tipo;
        r++;
    }

    var titulo = aba.Range(1, 1, 1, cabecalho.Length);
    titulo.Style.Font.Bold = true;
    titulo.Style.Font.FontColor = XLColor.White;
    titulo.Style.Fill.BackgroundColor = XLColor.FromHtml("#1F3A5F");
    aba.SheetView.FreezeRows(1);
    aba.Columns().AdjustToContents();

    // Propriedades fixas: o arquivo gerado fica estável entre execuções.
    pasta.Properties.Author = "gerador-certificados-dotnet";
    pasta.Properties.Created = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    pasta.SaveAs(destino);
    Console.WriteLine($"Gerado: {destino}");
}

static void GerarImagens(IReadOnlyList<LinhaPlanilha> linhas, string pastaDocs)
{
    Directory.CreateDirectory(pastaDocs);

    // Chave de DEMONSTRAÇÃO derivada de um texto fixo, só para as imagens serem reproduzíveis.
    var chaveDemo = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes("chave-de-demonstracao-nao-use-em-producao")));
    var codigos = new ServicoCodigoValidacao(new OpcoesCodigoValidacao { Chaves = { ["1"] = chaveDemo }, ChaveAtiva = 1 });
    var gerador = new GeradorCertificadoPdf();
    var emissor = new EmissorCertificados(new ValidadorLote(new ValidadorLinha()), codigos, gerador, TimeProvider.System);
    var participantes = new ValidadorLote(new ValidadorLinha()).Validar(linhas).Validos.Select(v => v.Participante).ToList();
    var urlBase = new Uri("https://certificados.example.com/");

    var classico = new DadosEvento
    {
        Nome = "Semana de Tecnologia e Inovação 2026",
        CargaHoraria = 20,
        Data = new DateOnly(2026, 11, 14),
        Local = "Goiânia (GO)",
        Assinante = "Marina Vasconcelos Prado",
        CargoAssinante = "Diretora Acadêmica, Instituto Horizonte",
        Template = TemplateCertificado.Classico,
        CorPrimaria = "#1F3A5F",
    };
    var moderno = classico with
    {
        Nome = "DevSummit Cerrado 2026",
        CargaHoraria = 16,
        Local = "Brasília (DF)",
        Template = TemplateCertificado.Moderno,
        CorPrimaria = "#5B3CC4",
    };

    Salvar(Path.Combine(pastaDocs, "certificado-classico.png"), gerador.GerarPng(emissor.Preparar(participantes[0], classico, urlBase)));
    Salvar(Path.Combine(pastaDocs, "certificado-moderno.png"), gerador.GerarPng(emissor.Preparar(participantes[1], moderno, urlBase)));

    var cracha = new EventoCracha(moderno.Nome, moderno.Data, "Brasília (DF)", moderno.CorPrimaria, moderno.Organizacao);
    Salvar(Path.Combine(pastaDocs, "crachas.png"), new GeradorCrachaPdf().GerarPng(cracha, participantes.Take(GeradorCrachaPdf.PorPagina).ToList()));
}

static void Salvar(string caminho, byte[] conteudo)
{
    File.WriteAllBytes(caminho, conteudo);
    Console.WriteLine($"Gerado: {caminho}");
}
