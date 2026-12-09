using System.Globalization;

namespace GeradorCertificados.Core.Pdf;

/// <summary>Deriva tons a partir da cor primária do evento, para manter o template harmônico.</summary>
public sealed record Paleta(string Primaria, string Escura, string Clara, string MuitoClara)
{
    public const string Dourado = "#B08D57";
    public const string DouradoEscuro = "#8A6A3A";
    public const string DouradoClaro = "#E3D2AE";
    public const string Marfim = "#FBF8F1";
    public const string Tinta = "#1E2230";
    public const string TextoSecundario = "#555B6A";
    public const string TextoSuave = "#8A8F9C";

    public static Paleta De(string corHex)
    {
        var (r, g, b) = Rgb(corHex);
        return new Paleta(
            Hex(r, g, b),
            Misturar((r, g, b), (0, 0, 0), 0.35),
            Misturar((r, g, b), (255, 255, 255), 0.78),
            Misturar((r, g, b), (255, 255, 255), 0.93));
    }

    private static (int R, int G, int B) Rgb(string corHex)
    {
        var hex = corHex.TrimStart('#');
        if (hex.Length != 6 || !int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var valor))
        {
            throw new ArgumentException($"Cor inválida: '{corHex}'. Use #RRGGBB.", nameof(corHex));
        }

        return ((valor >> 16) & 0xFF, (valor >> 8) & 0xFF, valor & 0xFF);
    }

    private static string Misturar((int R, int G, int B) a, (int R, int G, int B) b, double t) =>
        Hex(
            (int)Math.Round(a.R + ((b.R - a.R) * t)),
            (int)Math.Round(a.G + ((b.G - a.G) * t)),
            (int)Math.Round(a.B + ((b.B - a.B) * t)));

    private static string Hex(int r, int g, int b) => string.Create(CultureInfo.InvariantCulture, $"#{r:X2}{g:X2}{b:X2}");
}
