using System.Globalization;
using System.Text;

namespace GeradorCertificados.Core.Pdf;

/// <summary>
/// Elementos gráficos vetoriais (SVG) usados nos templates: logotipo fictício,
/// selo, molduras e ornamentos. Tudo é gerado em código, sem arquivos de imagem.
/// </summary>
internal static class Desenhos
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static string F(double v) => v.ToString("0.##", Inv);

    /// <summary>
    /// Logotipo do "Instituto Horizonte" (organização fictícia): sol nascendo sobre o horizonte.
    /// </summary>
    public static string Logo(string cor, string? corHorizonte = null)
    {
        corHorizonte ??= cor;
        var raios = new StringBuilder();
        for (var i = 0; i < 7; i++)
        {
            var angulo = Math.PI + (Math.PI * (i + 0.5) / 7);
            var (x1, y1) = (20 + (14.5 * Math.Cos(angulo)), 25 + (14.5 * Math.Sin(angulo)));
            var (x2, y2) = (20 + (18.5 * Math.Cos(angulo)), 25 + (18.5 * Math.Sin(angulo)));
            raios.Append(Inv, $"<line x1=\"{F(x1)}\" y1=\"{F(y1)}\" x2=\"{F(x2)}\" y2=\"{F(y2)}\" stroke=\"{cor}\" stroke-width=\"2\" stroke-linecap=\"round\"/>");
        }

        return $"""
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 40 40">
              <path d="M8.5 25 A11.5 11.5 0 0 1 31.5 25 Z" fill="{cor}"/>
              {raios}
              <rect x="3" y="27.5" width="34" height="2.6" rx="1.3" fill="{corHorizonte}"/>
              <rect x="9" y="32" width="22" height="2.6" rx="1.3" fill="{corHorizonte}" opacity="0.75"/>
              <rect x="14" y="36.5" width="12" height="2.6" rx="1.3" fill="{corHorizonte}" opacity="0.5"/>
            </svg>
            """;
    }

    /// <summary>Estrela de <paramref name="pontas"/> pontas como path SVG.</summary>
    private static string Estrela(double cx, double cy, double rExterno, double rInterno, int pontas, double rotacao = -90)
    {
        var sb = new StringBuilder("M");
        for (var i = 0; i < pontas * 2; i++)
        {
            var r = i % 2 == 0 ? rExterno : rInterno;
            var a = (rotacao + (180.0 * i / pontas)) * Math.PI / 180;
            sb.Append(Inv, $"{F(cx + (r * Math.Cos(a)))} {F(cy + (r * Math.Sin(a)))} ");
            if (i == 0)
            {
                sb.Append('L');
            }
        }

        return sb.Append('Z').ToString();
    }

    /// <summary>Selo dourado em forma de roseta, com fitas e o logotipo no centro.</summary>
    public static string Selo(string corLogo)
    {
        return $"""
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 120">
              <path d="M30 62 L18 112 L32 104 L40 117 L50 70 Z" fill="{Paleta.DouradoEscuro}"/>
              <path d="M70 62 L82 112 L68 104 L60 117 L50 70 Z" fill="{Paleta.DouradoEscuro}"/>
              <path d="M30 62 L22 98 L32 92 Z" fill="{Paleta.Dourado}" opacity="0.55"/>
              <path d="{Estrela(50, 50, 46, 41, 30)}" fill="{Paleta.Dourado}"/>
              <circle cx="50" cy="50" r="37.5" fill="{Paleta.DouradoEscuro}"/>
              <circle cx="50" cy="50" r="34" fill="none" stroke="{Paleta.DouradoClaro}" stroke-width="0.9"/>
              <circle cx="50" cy="50" r="31.5" fill="none" stroke="{Paleta.DouradoClaro}" stroke-width="0.4" stroke-dasharray="1.2 1.6"/>
              <g transform="translate(31 30) scale(0.95)">{Interno(Logo(corLogo))}</g>
            </svg>
            """;
    }

    /// <summary>Moldura do template clássico: fundo marfim, filetes duplos e ornamentos nos cantos.</summary>
    public static string MolduraClassica(double largura, double altura, Paleta paleta)
    {
        const double externo = 18;
        const double interno = 27;
        var cantos = new StringBuilder();
        foreach (var (sx, sy) in new[] { (1, 1), (-1, 1), (1, -1), (-1, -1) })
        {
            var tx = sx == 1 ? 0 : largura;
            var ty = sy == 1 ? 0 : altura;
            cantos.Append(Inv, $"<g transform=\"translate({F(tx)} {F(ty)}) scale({sx} {sy})\">{Canto(paleta)}</g>");
        }

        return $"""
            <svg xmlns="http://www.w3.org/2000/svg" width="{F(largura)}" height="{F(altura)}" viewBox="0 0 {F(largura)} {F(altura)}">
              <defs>
                <radialGradient id="luz" cx="50%" cy="45%" r="65%">
                  <stop offset="0%" stop-color="#FFFFFF" stop-opacity="0.9"/>
                  <stop offset="100%" stop-color="{Paleta.Marfim}" stop-opacity="0"/>
                </radialGradient>
              </defs>
              <rect width="{F(largura)}" height="{F(altura)}" fill="{Paleta.Marfim}"/>
              <rect width="{F(largura)}" height="{F(altura)}" fill="url(#luz)"/>
              <rect x="{F(externo)}" y="{F(externo)}" width="{F(largura - (2 * externo))}" height="{F(altura - (2 * externo))}" fill="none" stroke="{paleta.Primaria}" stroke-width="3.2"/>
              <rect x="{F(externo + 5)}" y="{F(externo + 5)}" width="{F(largura - (2 * (externo + 5)))}" height="{F(altura - (2 * (externo + 5)))}" fill="none" stroke="{paleta.Primaria}" stroke-width="0.7"/>
              <rect x="{F(interno + 4)}" y="{F(interno + 4)}" width="{F(largura - (2 * (interno + 4)))}" height="{F(altura - (2 * (interno + 4)))}" fill="none" stroke="{Paleta.Dourado}" stroke-width="0.6"/>
              {cantos}
            </svg>
            """;
    }

    private static string Canto(Paleta paleta)
    {
        // Desenhado para o canto superior esquerdo; os demais são espelhados.
        return $"""
            <path d="M31 92 L31 31 L92 31" fill="none" stroke="{Paleta.Dourado}" stroke-width="1.6"/>
            <path d="M37 70 L37 37 L70 37" fill="none" stroke="{Paleta.Dourado}" stroke-width="0.7"/>
            <rect x="26" y="26" width="10" height="10" transform="rotate(45 31 31)" fill="{paleta.Primaria}"/>
            <rect x="28.6" y="28.6" width="4.8" height="4.8" transform="rotate(45 31 31)" fill="{Paleta.Dourado}"/>
            <circle cx="92" cy="31" r="1.8" fill="{Paleta.Dourado}"/>
            <circle cx="31" cy="92" r="1.8" fill="{Paleta.Dourado}"/>
            <path d="M44 44 Q58 44 62 58 Q48 54 44 44 Z" fill="{Paleta.Dourado}" opacity="0.55"/>
            """;
    }

    /// <summary>Fundo do template moderno: faixa lateral na cor do evento com formas geométricas.</summary>
    public static string FundoModerno(double largura, double altura, double larguraFaixa, Paleta paleta)
    {
        var pontos = new StringBuilder();
        for (var linha = 0; linha < 5; linha++)
        {
            for (var coluna = 0; coluna < 8; coluna++)
            {
                pontos.Append(Inv, $"<circle cx=\"{F(largura - 150 + (coluna * 14))}\" cy=\"{F(42 + (linha * 14))}\" r=\"1.6\" fill=\"{paleta.Clara}\"/>");
            }
        }

        return $"""
            <svg xmlns="http://www.w3.org/2000/svg" width="{F(largura)}" height="{F(altura)}" viewBox="0 0 {F(largura)} {F(altura)}">
              <defs>
                <linearGradient id="faixa" x1="0" y1="0" x2="0.35" y2="1">
                  <stop offset="0%" stop-color="{paleta.Primaria}"/>
                  <stop offset="100%" stop-color="{paleta.Escura}"/>
                </linearGradient>
              </defs>
              <rect width="{F(largura)}" height="{F(altura)}" fill="#FFFFFF"/>
              <circle cx="{F(largura - 40)}" cy="{F(altura + 30)}" r="190" fill="{paleta.MuitoClara}"/>
              {pontos}
              <rect width="{F(larguraFaixa)}" height="{F(altura)}" fill="url(#faixa)"/>
              <circle cx="{F(larguraFaixa - 10)}" cy="-30" r="150" fill="#FFFFFF" opacity="0.07"/>
              <circle cx="-40" cy="{F(altura - 60)}" r="170" fill="#FFFFFF" opacity="0.06"/>
              <circle cx="{F(larguraFaixa - 4)}" cy="{F(altura * 0.27)}" r="44" fill="none" stroke="#FFFFFF" stroke-opacity="0.12" stroke-width="13"/>
              <path d="M{F(larguraFaixa)} 0 L{F(larguraFaixa + 10)} 0 L{F(larguraFaixa + 10)} {F(altura)} L{F(larguraFaixa)} {F(altura)} Z" fill="{paleta.Clara}"/>
            </svg>
            """;
    }

    /// <summary>Remove a tag &lt;svg&gt; externa, para aninhar um desenho dentro de outro.</summary>
    private static string Interno(string svg)
    {
        var inicio = svg.IndexOf('>', StringComparison.Ordinal) + 1;
        var fim = svg.LastIndexOf("</svg>", StringComparison.Ordinal);
        return svg[inicio..fim];
    }
}
