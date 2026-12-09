using GeradorCertificados.Core.Modelos;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GeradorCertificados.Core.Pdf;

/// <summary>
/// Template clássico: fundo marfim, moldura dupla com ornamentos dourados, tipografia
/// serifada e selo central. Inspirado em diplomas tradicionais.
/// </summary>
internal sealed class TemplateClassico : ITemplateCertificado
{
    public void Compor(PageDescriptor pagina, CertificadoParaEmissao certificado)
    {
        var evento = certificado.Evento;
        var participante = certificado.Participante;
        var paleta = Paleta.De(evento.CorPrimaria);
        var tamanho = PageSizes.A4.Landscape();

        pagina.Size(tamanho);
        pagina.Margin(0);
        pagina.PageColor(Paleta.Marfim);
        pagina.DefaultTextStyle(t => t.FontFamily(Fontes.Texto).FontColor(Paleta.Tinta));

        pagina.Content().Layers(camadas =>
        {
            camadas.Layer().Svg(Desenhos.MolduraClassica(tamanho.Width, tamanho.Height, paleta));

            // Decoration: cabeçalho no topo, rodapé fixo embaixo e o corpo ocupando o espaço entre eles.
            camadas.PrimaryLayer().PaddingTop(46).PaddingBottom(64).PaddingHorizontal(78).Decoration(dec =>
            {
                dec.Before().Column(col =>
                {
                    // Cabeçalho: logotipo e organização.
                    col.Item().AlignCenter().Row(row =>
                    {
                        row.AutoItem().Width(24).Height(24).Svg(Desenhos.Logo(paleta.Primaria, Paleta.Dourado));
                        row.AutoItem().PaddingLeft(8).AlignMiddle().Text(evento.Organizacao.ToUpper(Formatacao.PtBr))
                            .FontSize(9.5f).Bold().LetterSpacing(0.25f).FontColor(paleta.Primaria);
                    });

                    col.Item().PaddingTop(16).AlignCenter().Text("CERTIFICADO")
                        .FontFamily(Fontes.Serifada).FontSize(50).LetterSpacing(0.12f).FontColor(paleta.Primaria);

                    col.Item().PaddingTop(2).AlignCenter().Width(330).Row(row =>
                    {
                        row.RelativeItem().AlignMiddle().LineHorizontal(0.7f).LineColor(Paleta.Dourado);
                        row.AutoItem().PaddingHorizontal(12).Text("DE PARTICIPAÇÃO")
                            .FontSize(10.5f).LetterSpacing(0.45f).FontColor(Paleta.DouradoEscuro).Bold();
                        row.RelativeItem().AlignMiddle().LineHorizontal(0.7f).LineColor(Paleta.Dourado);
                    });
                });

                dec.Content().ExtendVertical().AlignMiddle().Column(corpo =>
                {
                    corpo.Item().AlignCenter().Text("Certificamos que")
                        .FontFamily(Fontes.Serifada).Italic().FontSize(14).FontColor(Paleta.TextoSecundario);

                    corpo.Item().PaddingTop(6).AlignCenter().Text(participante.Nome)
                        .FontFamily(Fontes.Serifada).Italic().FontSize(participante.Nome.Length > 34 ? 30 : 36)
                        .FontColor(paleta.Escura);

                    corpo.Item().PaddingTop(4).AlignCenter().Width(380).LineHorizontal(0.8f).LineColor(Paleta.Dourado);

                    corpo.Item().PaddingTop(16).PaddingHorizontal(60).AlignCenter().Text(t =>
                    {
                        t.AlignCenter();
                        t.DefaultTextStyle(s => s.FontSize(13).LineHeight(1.55f).FontColor(Paleta.TextoSecundario));
                        t.Span($"{participante.Tipo.Participacao()} ");
                        t.Span(evento.Nome).Bold().FontColor(Paleta.Tinta);
                        t.Span($", realizado em {Formatacao.DataPorExtenso(evento.Data)} em {evento.Local}, com carga horária de ");
                        t.Span(Formatacao.Horas(evento.CargaHoraria)).Bold().FontColor(Paleta.Tinta);
                        t.Span(".");
                    });
                });

                // Rodapé: assinatura | selo | validação.
                dec.After().Height(118).Row(row =>
                {
                    row.RelativeItem().AlignBottom().Column(ass =>
                    {
                        ass.Item().AlignCenter().Text(evento.Assinante)
                            .FontFamily(Fontes.Assinatura).FontSize(24).FontColor(paleta.Escura);
                        ass.Item().AlignCenter().Width(190).LineHorizontal(0.7f).LineColor(Paleta.Tinta);
                        ass.Item().PaddingTop(5).AlignCenter().Text(evento.Assinante).FontSize(10).Bold();
                        ass.Item().AlignCenter().Text(evento.CargoAssinante).FontSize(8.5f).FontColor(Paleta.TextoSecundario);
                    });

                    row.ConstantItem(150).AlignCenter().AlignBottom().Width(86).Height(104)
                        .Svg(Desenhos.Selo(Paleta.DouradoClaro));

                    row.RelativeItem().AlignBottom().AlignRight().Row(validacao =>
                    {
                        validacao.AutoItem().AlignBottom().PaddingRight(10).Width(150).Column(texto =>
                        {
                            texto.Item().AlignRight().Text("AUTENTICIDADE").FontSize(7.5f).Bold()
                                .LetterSpacing(0.3f).FontColor(paleta.Primaria);
                            texto.Item().AlignRight().Text("Escaneie o QR code ou valide o código abaixo.")
                                .FontSize(7).LineHeight(1.3f).FontColor(Paleta.TextoSecundario);
                            texto.Item().PaddingTop(4).AlignRight().Text(t =>
                            {
                                t.AlignRight();
                                foreach (var trecho in Formatacao.QuebrarCodigo(certificado.CodigoValidacao, 30))
                                {
                                    t.Line(trecho).FontSize(5.6f).FontColor(Paleta.TextoSuave).LetterSpacing(0.02f);
                                }
                            });
                        });
                        validacao.AutoItem().AlignBottom().Width(74).Height(74)
                            .Svg(QrCodeSvg.Gerar(certificado.UrlValidacao.AbsoluteUri, paleta.Escura, zonaSilenciosa: false));
                    });
                });
            });
        });
    }
}
