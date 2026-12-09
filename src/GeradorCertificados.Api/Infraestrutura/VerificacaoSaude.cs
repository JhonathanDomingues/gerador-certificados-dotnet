namespace GeradorCertificados.Api.Infraestrutura;

/// <summary>
/// Modo <c>--healthcheck</c>: o próprio binário consulta <c>/health</c> e sai com 0 ou 1.
/// Permite o HEALTHCHECK do Docker sem instalar curl/wget na imagem final.
/// </summary>
internal static class VerificacaoSaude
{
    public static async Task<int> ExecutarAsync()
    {
        var porta = Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS")?.Split(';', ',')[0] ?? "8080";
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        try
        {
            using var resposta = await http.GetAsync(new Uri($"http://127.0.0.1:{porta}/health")).ConfigureAwait(false);
            return resposta.IsSuccessStatusCode ? 0 : 1;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return 1;
        }
    }
}
