using GeradorCertificados.Core.Modelos;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GeradorCertificados.Core.Pdf;

/// <summary>
/// Template moderno: faixa lateral na cor do evento (com carga horária, data e QR code),
/// tipografia geométrica e bastante espaço em branco.
/// </summary>
internal sealed class TemplateModerno : ITemplateCertificado
{
    private const float LarguraFaixa = 250;

    public void Compor(PageDescriptor pagina, CertificadoParaEmissao certificado)
    {
        var evento = certificado.Evento;
        var participante = certificado.Participante;
        var paleta = Paleta.De(evento.CorPrimaria);
        var tamanho = PageSizes.A4.Landscape();

        pagina.Size(tamanho);
        pagina.Margin(0);
        pagina.PageColor(Colors.White);
        pagina.DefaultTextStyle(t => t.FontFamily(Fontes.Geometrica).FontColor(Paleta.Tinta));

        pagina.Content().Layers(camadas =>
        {
            camadas.Layer().Svg(Desenhos.FundoModerno(tamanho.Width, tamanho.Height, LarguraFaixa, paleta));

            camadas.PrimaryLayer().Row(row =>
            {
                row.ConstantItem(LarguraFaixa).Padding(36).Decoration(faixa =>
                {
                    faixa.Before().Row(logo =>
                    {
                        logo.ConstantItem(30).Height(30).Svg(Desenhos.Logo(Colors.White));
                        logo.RelativeItem().PaddingLeft(9).AlignMiddle().Text(evento.Organizacao)
                            .FontSize(10.5f).SemiBold().FontColor(Colors.White).LineHeight(1.1f);
                    });

                    faixa.Content().ExtendVertical().AlignMiddle().Column(dados =>
                    {
                        Destaque(dados, $"{evento.CargaHoraria}h", "CARGA HORÁRIA", paleta);
                        dados.Item().PaddingVertical(16).Width(34).LineHorizontal(1.5f).LineColor(paleta.Clara);
                        Destaque(dados, Formatacao.DataCurta(evento.Data), "DATA DO EVENTO", paleta, tamanhoValor: 22);
                    });

                    faixa.After().Row(qr =>
                    {
                        qr.ConstantItem(76).Height(76).Background(Colors.White).Padding(6)
                            .Svg(QrCodeSvg.Gerar(certificado.UrlValidacao.AbsoluteUri, paleta.Escura, zonaSilenciosa: false));
                        qr.RelativeItem().PaddingLeft(10).AlignBottom().Column(c =>
                        {
                            c.Item().Text("VALIDE ESTE").FontSize(7.5f).SemiBold().LetterSpacing(0.2f).FontColor(paleta.Clara);
                            c.Item().Text("CERTIFICADO").FontSize(7.5f).SemiBold().LetterSpacing(0.2f).FontColor(paleta.Clara);
                            c.Item().PaddingTop(3).Text("Escaneie o QR code com a câmera do celular.")
                                .FontSize(7).LineHeight(1.3f).FontColor(Colors.White);
                        });
                    });
                });

                row.RelativeItem().PaddingLeft(64).PaddingRight(58).PaddingVertical(52).Decoration(col =>
                {
                    col.Before().Column(topo =>
                    {
                        topo.Item().Text("CERTIFICADO DE PARTICIPAÇÃO")
                            .FontSize(11).SemiBold().LetterSpacing(0.32f).FontColor(paleta.Primaria);
                        topo.Item().PaddingTop(10).Width(44).Height(4).Background(paleta.Primaria);
                    });

                    col.Content().ExtendVertical().AlignMiddle().Column(corpo =>
                    {
                        corpo.Item().Text("Certificamos que").FontSize(13).FontColor(Paleta.TextoSuave);
                        corpo.Item().PaddingTop(4).Text(participante.Nome)
                            .FontSize(participante.Nome.Length > 30 ? 28 : 34).ExtraBold().LineHeight(1.1f).FontColor(Paleta.Tinta);

                        if (participante.Empresa is not null || participante.Tipo != TipoParticipante.Participante)
                        {
                            corpo.Item().PaddingTop(8).Row(etiquetas =>
                            {
                                etiquetas.AutoItem().Background(paleta.MuitoClara).PaddingVertical(4).PaddingHorizontal(10)
                                    .Text(participante.Tipo.Rotulo().ToUpper(Formatacao.PtBr))
                                    .FontSize(7.5f).SemiBold().LetterSpacing(0.15f).FontColor(paleta.Primaria);
                                if (participante.Empresa is not null)
                                {
                                    etiquetas.AutoItem().PaddingLeft(10).AlignMiddle().Text(participante.Empresa)
                                        .FontSize(10).FontColor(Paleta.TextoSecundario);
                                }
                            });
                        }

                        corpo.Item().PaddingTop(22).Text(t =>
                        {
                            t.DefaultTextStyle(s => s.FontSize(12.5f).LineHeight(1.65f).FontColor(Paleta.TextoSecundario));
                            t.Span($"{participante.Tipo.Participacao()} ");
                            t.Span(evento.Nome).SemiBold().FontColor(Paleta.Tinta);
                            t.Span($", realizado em {Formatacao.DataPorExtenso(evento.Data)} em {evento.Local}, com carga horária total de ");
                            t.Span(Formatacao.Horas(evento.CargaHoraria)).SemiBold().FontColor(Paleta.Tinta);
                            t.Span(".");
                        });
                    });

                    col.After().Row(rodape =>
                    {
                        rodape.RelativeItem().AlignBottom().Column(ass =>
                        {
                            ass.Item().Text(evento.Assinante).FontFamily(Fontes.Assinatura).FontSize(26).FontColor(paleta.Escura);
                            ass.Item().Width(200).LineHorizontal(0.8f).LineColor(Paleta.Tinta);
                            ass.Item().PaddingTop(6).Text(evento.Assinante).FontSize(9.5f).SemiBold();
                            ass.Item().Text(evento.CargoAssinante).FontSize(8.5f).FontColor(Paleta.TextoSuave);
                        });

                        rodape.ConstantItem(190).AlignBottom().Column(cod =>
                        {
                            cod.Item().AlignRight().Text("CÓDIGO DE VALIDAÇÃO").FontSize(7).SemiBold()
                                .LetterSpacing(0.2f).FontColor(paleta.Primaria);
                            cod.Item().PaddingTop(3).AlignRight().Text(t =>
                            {
                                t.AlignRight();
                                foreach (var trecho in Formatacao.QuebrarCodigo(certificado.CodigoValidacao, 34))
                                {
                                    t.Line(trecho).FontSize(5.8f).FontColor(Paleta.TextoSuave);
                                }
                            });
                        });
                    });
                });
            });
        });
    }

    private static void Destaque(ColumnDescriptor coluna, string valor, string rotulo, Paleta paleta, float tamanhoValor = 40)
    {
        coluna.Item().Text(valor).FontSize(tamanhoValor).ExtraBold().FontColor(Colors.White).LineHeight(1);
        coluna.Item().PaddingTop(4).Text(rotulo).FontSize(7.5f).SemiBold().LetterSpacing(0.25f).FontColor(paleta.Clara);
    }
}
