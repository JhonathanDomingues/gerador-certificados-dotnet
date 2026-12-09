using GeradorCertificados.Core.Modelos;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace GeradorCertificados.Core.Pdf;

/// <summary>Contrato de um template: desenha uma página para um certificado.</summary>
internal interface ITemplateCertificado
{
    void Compor(PageDescriptor pagina, CertificadoParaEmissao certificado);
}

/// <summary>Gera certificados em PDF (um por arquivo ou vários em um PDF multipágina).</summary>
public interface IGeradorCertificadoPdf
{
    byte[] Gerar(CertificadoParaEmissao certificado);

    byte[] GerarMultipagina(IReadOnlyList<CertificadoParaEmissao> certificados);

    /// <summary>Renderiza o certificado como PNG (usado para gerar as imagens da documentação).</summary>
    byte[] GerarPng(CertificadoParaEmissao certificado, int dpi = 144);
}

/// <inheritdoc />
public sealed class GeradorCertificadoPdf : IGeradorCertificadoPdf
{
    private static readonly Dictionary<TemplateCertificado, ITemplateCertificado> TemplatesPorId = new()
    {
        [TemplateCertificado.Classico] = new TemplateClassico(),
        [TemplateCertificado.Moderno] = new TemplateModerno(),
    };

    public GeradorCertificadoPdf() => ConfiguracaoPdf.Garantir();

    public byte[] Gerar(CertificadoParaEmissao certificado) => Criar([certificado]).GeneratePdf();

    public byte[] GerarMultipagina(IReadOnlyList<CertificadoParaEmissao> certificados)
    {
        ArgumentNullException.ThrowIfNull(certificados);
        if (certificados.Count == 0)
        {
            throw new ArgumentException("Informe ao menos um certificado.", nameof(certificados));
        }

        return Criar(certificados).GeneratePdf();
    }

    public byte[] GerarPng(CertificadoParaEmissao certificado, int dpi = 144) =>
        Criar([certificado]).GenerateImages(new ImageGenerationSettings { ImageFormat = ImageFormat.Png, RasterDpi = dpi }).First();

    private static Document Criar(IReadOnlyList<CertificadoParaEmissao> certificados) =>
        Document.Create(doc =>
        {
            foreach (var certificado in certificados)
            {
                doc.Page(pagina => TemplatesPorId[certificado.Evento.Template].Compor(pagina, certificado));
            }
        }).WithMetadata(new DocumentMetadata
        {
            Title = certificados.Count == 1
                ? $"Certificado - {certificados[0].Participante.Nome}"
                : $"Certificados - {certificados[0].Evento.Nome}",
            Author = certificados[0].Evento.Organizacao,
            Subject = certificados[0].Evento.Nome,
            Creator = "gerador-certificados-dotnet",
            Producer = "QuestPDF",
        });
}
