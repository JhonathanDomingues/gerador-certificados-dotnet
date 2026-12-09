using System.Globalization;
using System.Text;
using QRCoder;

namespace GeradorCertificados.Core.Pdf;

/// <summary>
/// Gera QR codes como SVG vetorial (um único path), que fica nítido em qualquer zoom
/// ou impressão e pesa bem menos que um PNG embutido.
/// </summary>
public static class QrCodeSvg
{
    public static string Gerar(string conteudo, string cor = "#000000", string? fundo = null, bool zonaSilenciosa = true)
    {
        ArgumentException.ThrowIfNullOrEmpty(conteudo);
        using var gerador = new QRCodeGenerator();
        using var dados = gerador.CreateQrCode(conteudo, QRCodeGenerator.ECCLevel.M);

        var matriz = dados.ModuleMatrix;
        var margem = zonaSilenciosa ? 0 : 4; // o QRCoder já inclui 4 módulos de margem
        var tamanho = matriz.Count - (2 * margem);

        var path = new StringBuilder();
        for (var y = 0; y < tamanho; y++)
        {
            var linha = matriz[y + margem];
            for (var x = 0; x < tamanho; x++)
            {
                if (linha[x + margem])
                {
                    path.Append(CultureInfo.InvariantCulture, $"M{x} {y}h1v1h-1z");
                }
            }
        }

        var fundoSvg = fundo is null ? string.Empty : $"<rect width=\"{tamanho}\" height=\"{tamanho}\" fill=\"{fundo}\"/>";
        return $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {tamanho} {tamanho}\" shape-rendering=\"crispEdges\">{fundoSvg}<path fill=\"{cor}\" d=\"{path}\"/></svg>";
    }
}
