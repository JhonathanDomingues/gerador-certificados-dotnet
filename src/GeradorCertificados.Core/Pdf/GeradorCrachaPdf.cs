using System.Globalization;
using GeradorCertificados.Core.Modelos;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GeradorCertificados.Core.Pdf;

/// <summary>Dados do evento necessários para os crachás.</summary>
public sealed record EventoCracha(string Nome, DateOnly Data, string Local, string CorPrimaria, string Organizacao);

/// <summary>Gera uma folha A4 (ou mais) com uma grade de crachás prontos para recortar.</summary>
public interface IGeradorCrachaPdf
{
    byte[] Gerar(EventoCracha evento, IReadOnlyList<Participante> participantes);

    byte[] GerarPng(EventoCracha evento, IReadOnlyList<Participante> participantes, int dpi = 110);
}

/// <inheritdoc />
/// <remarks>
/// Grade 2 × 4 em A4 retrato (crachás de ~9,5 × 6,9 cm), com linhas de corte tracejadas.
/// O QR code contém um MECARD (nome, empresa e e-mail) para troca de contatos no evento.
/// </remarks>
public sealed class GeradorCrachaPdf : IGeradorCrachaPdf
{
    public const int Colunas = 2;
    public const int Linhas = 4;
    public const int PorPagina = Colunas * Linhas;

    private const float Margem = 22;

    public GeradorCrachaPdf() => ConfiguracaoPdf.Garantir();

    public byte[] Gerar(EventoCracha evento, IReadOnlyList<Participante> participantes) =>
        Criar(evento, participantes).GeneratePdf();

    public byte[] GerarPng(EventoCracha evento, IReadOnlyList<Participante> participantes, int dpi = 110) =>
        Criar(evento, participantes).GenerateImages(new ImageGenerationSettings { ImageFormat = ImageFormat.Png, RasterDpi = dpi }).First();

    /// <summary>Cor de destaque por tipo, para identificação rápida na entrada do evento.</summary>
    public static string CorDoTipo(TipoParticipante tipo, Paleta paleta) => tipo switch
    {
        TipoParticipante.Palestrante => "#C2410C",
        TipoParticipante.Organizador => "#047857",
        TipoParticipante.Voluntario => "#BE185D",
        _ => paleta.Primaria,
    };

    private static Document Criar(EventoCracha evento, IReadOnlyList<Participante> participantes)
    {
        ArgumentNullException.ThrowIfNull(evento);
        ArgumentNullException.ThrowIfNull(participantes);
        if (participantes.Count == 0)
        {
            throw new ArgumentException("Informe ao menos um participante.", nameof(participantes));
        }

        var paleta = Paleta.De(evento.CorPrimaria);
        var tamanho = PageSizes.A4;
        var larguraCelula = MathF.Floor((tamanho.Width - (2 * Margem)) / Colunas);
        // Arredonda para baixo: a soma das linhas não pode ultrapassar a área útil por causa de ponto flutuante.
        var alturaCelula = MathF.Floor((tamanho.Height - (2 * Margem)) / Linhas);

        return Document.Create(doc =>
        {
            foreach (var pagina in participantes.Chunk(PorPagina))
            {
                doc.Page(p =>
                {
                    p.Size(tamanho);
                    p.Margin(Margem);
                    p.PageColor(Colors.White);
                    p.DefaultTextStyle(t => t.FontFamily(Fontes.Geometrica).FontColor(Paleta.Tinta));

                    p.Content().Layers(camadas =>
                    {
                        camadas.Layer().Svg(MarcasDeCorte(tamanho.Width - (2 * Margem), tamanho.Height - (2 * Margem)));
                        camadas.PrimaryLayer().Column(col =>
                        {
                            foreach (var linha in pagina.Chunk(Colunas))
                            {
                                col.Item().Height(alturaCelula).Row(row =>
                                {
                                    foreach (var participante in linha)
                                    {
                                        row.ConstantItem(larguraCelula).Padding(9).Element(c => Cracha(c, evento, participante, paleta));
                                    }
                                });
                            }
                        });
                    });
                });
            }
        }).WithMetadata(new DocumentMetadata { Title = $"Crachás - {evento.Nome}", Creator = "gerador-certificados-dotnet" });
    }

    private static void Cracha(IContainer container, EventoCracha evento, Participante participante, Paleta paleta)
    {
        var corTipo = CorDoTipo(participante.Tipo, paleta);
        var (primeiroNome, sobrenome) = NomeDeCracha(participante.Nome);

        container
            .Border(0.8f).BorderColor("#D9DCE3").CornerRadius(10)
            .Background(Colors.White)
            .Decoration(dec =>
            {
                // Faixa superior com logotipo, nome do evento, data e local.
                dec.Before().Background(paleta.Primaria).PaddingVertical(9).PaddingHorizontal(12).Row(topo =>
                {
                    topo.ConstantItem(20).Height(20).Svg(Desenhos.Logo(Colors.White));
                    topo.RelativeItem().PaddingLeft(7).AlignMiddle().Column(t =>
                    {
                        t.Item().Text(evento.Nome).FontSize(8.5f).SemiBold().FontColor(Colors.White).ClampLines(1);
                        t.Item().Text($"{Formatacao.DataCurta(evento.Data)} · {evento.Local}")
                            .FontSize(6).FontColor(paleta.Clara).ClampLines(1);
                    });
                });

                dec.Content().PaddingHorizontal(14).PaddingVertical(11).Row(corpo =>
                {
                    corpo.RelativeItem().Decoration(info =>
                    {
                        info.Before().Column(nome =>
                        {
                            nome.Item().Text(primeiroNome).FontSize(primeiroNome.Length > 9 ? 20 : 25).ExtraBold().LineHeight(1)
                                .FontColor(Paleta.Tinta).ClampLines(1);
                            nome.Item().PaddingTop(3).Text(sobrenome).FontSize(12).SemiBold().FontColor(paleta.Escura).ClampLines(1);
                            nome.Item().PaddingTop(7).Text(participante.Empresa ?? " ").FontSize(8.5f).FontColor(Paleta.TextoSecundario).ClampLines(2);
                        });

                        info.Content().ExtendVertical().AlignBottom().Row(r =>
                        {
                            r.AutoItem().Background(corTipo).CornerRadius(8).PaddingVertical(3).PaddingHorizontal(9)
                                .Text(participante.Tipo.Rotulo().ToUpper(CultureInfo.GetCultureInfo("pt-BR")))
                                .FontSize(7).SemiBold().LetterSpacing(0.12f).FontColor(Colors.White);
                        });
                    });

                    corpo.ConstantItem(72).AlignBottom().Column(qr =>
                    {
                        qr.Item().Width(72).Height(72).Svg(QrCodeSvg.Gerar(MeCard(participante), Paleta.Tinta, zonaSilenciosa: false));
                        qr.Item().PaddingTop(3).AlignCenter().Text("ADICIONE O CONTATO").FontSize(4.8f).SemiBold()
                            .LetterSpacing(0.1f).FontColor(Paleta.TextoSuave);
                    });
                });

                dec.After().Height(6).Background(corTipo);
            });
    }

    private static readonly HashSet<string> Sufixos = new(StringComparer.OrdinalIgnoreCase)
    {
        "Júnior", "Junior", "Jr.", "Jr", "Filho", "Filha", "Neto", "Neta", "Sobrinho", "Sobrinha", "II", "III", "IV",
    };

    /// <summary>
    /// Nome de chamada para o crachá: primeiro nome em destaque e último sobrenome
    /// ("Felipe Augusto Pereira Júnior" → "Felipe" / "Pereira Júnior").
    /// </summary>
    internal static (string PrimeiroNome, string Sobrenome) NomeDeCracha(string nome)
    {
        var partes = nome.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (partes.Length < 2)
        {
            return (nome, string.Empty);
        }

        var sobrenome = partes.Length > 2 && Sufixos.Contains(partes[^1]) ? $"{partes[^2]} {partes[^1]}" : partes[^1];
        return (partes[0], sobrenome);
    }

    /// <summary>MECARD: formato curto de contato lido pelas câmeras de Android e iOS.</summary>
    internal static string MeCard(Participante participante)
    {
        static string Escapar(string s) => s.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace(";", "\\;", StringComparison.Ordinal).Replace(":", "\\:", StringComparison.Ordinal)
            .Replace(",", "\\,", StringComparison.Ordinal);

        var empresa = participante.Empresa is null ? string.Empty : $"ORG:{Escapar(participante.Empresa)};";
        return $"MECARD:N:{Escapar(participante.Nome)};{empresa}EMAIL:{Escapar(participante.Email)};;";
    }

    private static string MarcasDeCorte(float largura, float altura)
    {
        var inv = CultureInfo.InvariantCulture;
        var linhas = new System.Text.StringBuilder();
        for (var c = 1; c < Colunas; c++)
        {
            var x = (largura / Colunas * c).ToString("0.##", inv);
            linhas.Append(inv, $"<line x1=\"{x}\" y1=\"0\" x2=\"{x}\" y2=\"{altura.ToString("0.##", inv)}\"/>");
        }

        for (var l = 1; l < Linhas; l++)
        {
            var y = (altura / Linhas * l).ToString("0.##", inv);
            linhas.Append(inv, $"<line x1=\"0\" y1=\"{y}\" x2=\"{largura.ToString("0.##", inv)}\" y2=\"{y}\"/>");
        }

        return $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{largura.ToString("0.##", inv)}\" height=\"{altura.ToString("0.##", inv)}\"><g stroke=\"#C5C9D2\" stroke-width=\"0.5\" stroke-dasharray=\"3 3\">{linhas}</g></svg>";
    }
}
