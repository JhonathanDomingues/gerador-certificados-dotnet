using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GeradorCertificados.Api.Features.Certificados;
using GeradorCertificados.Core.Emissao;
using GeradorCertificados.Tests.Apoio;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using UglyToad.PdfPig;

namespace GeradorCertificados.Tests.Integracao;

public class ApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private readonly HttpClient _cliente = fabrica.CreateClient();

    private static MultipartFormDataContent Formulario(string arquivo, byte[]? conteudo = null, string template = "classico", Action<MultipartFormDataContent>? ajustar = null)
    {
        var form = new MultipartFormDataContent();
        var bytes = conteudo ?? File.ReadAllBytes(Dados.CaminhoAmostra(arquivo));
        var parte = new ByteArrayContent(bytes);
        parte.Headers.ContentType = new MediaTypeHeaderValue(arquivo.EndsWith(".xlsx", StringComparison.Ordinal)
            ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" : "text/csv");
        form.Add(parte, "arquivo", arquivo);
        form.Add(new StringContent("Semana de Tecnologia 2026"), "nomeEvento");
        form.Add(new StringContent("20"), "cargaHoraria");
        form.Add(new StringContent("2026-11-14"), "data");
        form.Add(new StringContent("Goiânia (GO)"), "local");
        form.Add(new StringContent("Marina Vasconcelos Prado"), "assinante");
        form.Add(new StringContent("Diretora Acadêmica"), "cargoAssinante");
        form.Add(new StringContent(template), "template");
        form.Add(new StringContent("#0E7C66"), "corPrimaria");
        ajustar?.Invoke(form);
        return form;
    }

    private static async Task<JsonElement> Json(HttpResponseMessage resposta) =>
        JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement;

    [Theory]
    [InlineData("participantes.csv")]
    [InlineData("participantes.xlsx")]
    public async Task Upload_de_lote_devolve_zip_com_10_pdfs_e_relatorio(string arquivo)
    {
        using var resposta = await _cliente.PostAsync(new Uri("/certificados/lote", UriKind.Relative), Formulario(arquivo));

        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
        resposta.Content.Headers.ContentType!.MediaType.ShouldBe("application/zip");
        resposta.Content.Headers.ContentDisposition!.FileName.ShouldBe("certificados-semana-de-tecnologia-2026.zip");
        resposta.Headers.GetValues("X-Certificados-Gerados").ShouldBe(["10"]);
        resposta.Headers.GetValues("X-Linhas-Invalidas").ShouldBe(["1"]);

        using var zip = new ZipArchive(await resposta.Content.ReadAsStreamAsync());
        var pdfs = zip.Entries.Where(e => e.Name.EndsWith(".pdf", StringComparison.Ordinal)).ToList();
        pdfs.Count.ShouldBe(10);
        foreach (var entrada in pdfs)
        {
            await using var s = await entrada.OpenAsync();
            var cabecalho = new byte[5];
            await s.ReadExactlyAsync(cabecalho);
            cabecalho.ShouldBe("%PDF-"u8.ToArray());
        }

        await using var json = await zip.GetEntry("relatorio.json")!.OpenAsync();
        var relatorio = (await JsonSerializer.DeserializeAsync<RelatorioLote>(json, EmissorCertificados.OpcoesJson))!;
        relatorio.CertificadosGerados.ShouldBe(10);
        relatorio.Erros.Select(e => e.Campo).ShouldBe(["nome", "email", "tipo"], ignoreOrder: true);
        relatorio.Erros.ShouldAllBe(e => e.Linha == 9);
    }

    [Fact]
    public async Task Formato_unico_devolve_um_pdf_multipagina()
    {
        using var resposta = await _cliente.PostAsync(new Uri("/certificados/lote?formato=unico", UriKind.Relative), Formulario("participantes.csv", template: "moderno"));

        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
        resposta.Content.Headers.ContentType!.MediaType.ShouldBe("application/pdf");
        using var pdf = PdfDocument.Open(await resposta.Content.ReadAsByteArrayAsync());
        pdf.NumberOfPages.ShouldBe(10);
    }

    [Fact]
    public async Task Codigo_impresso_no_certificado_e_validado_pela_api()
    {
        using var lote = await _cliente.PostAsync(new Uri("/certificados/lote", UriKind.Relative), Formulario("participantes.csv"));
        using var zip = new ZipArchive(await lote.Content.ReadAsStreamAsync());
        await using var json = await zip.GetEntry("relatorio.json")!.OpenAsync();
        var item = (await JsonSerializer.DeserializeAsync<RelatorioLote>(json, EmissorCertificados.OpcoesJson))!.Certificados[0];

        var validacao = await _cliente.GetFromJsonAsync<RespostaValidacao>(new Uri($"/certificados/validar/{item.CodigoValidacao}", UriKind.Relative));

        validacao.ShouldBe(new RespostaValidacao(true, "Ana Beatriz dos Santos Lima", "Semana de Tecnologia 2026", new DateOnly(2026, 11, 14), 20));
    }

    [Fact]
    public async Task Codigo_adulterado_devolve_404_e_malformado_400()
    {
        using var lote = await _cliente.PostAsync(new Uri("/certificados/lote", UriKind.Relative), Formulario("participantes.csv"));
        using var zip = new ZipArchive(await lote.Content.ReadAsStreamAsync());
        await using var json = await zip.GetEntry("relatorio.json")!.OpenAsync();
        var codigo = (await JsonSerializer.DeserializeAsync<RelatorioLote>(json, EmissorCertificados.OpcoesJson))!.Certificados[0].CodigoValidacao;
        var adulterado = codigo[..^2] + (codigo[^2] == 'A' ? "B" : "A") + codigo[^1];

        using var r404 = await _cliente.GetAsync(new Uri($"/certificados/validar/{adulterado}", UriKind.Relative));
        r404.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        r404.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        (await Json(r404)).GetProperty("title").GetString().ShouldBe("Certificado não encontrado");

        using var r400 = await _cliente.GetAsync(new Uri("/certificados/validar/abc", UriKind.Relative));
        r400.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Navegador_recebe_pagina_html_ao_escanear_o_qr()
    {
        var codigo = Dados.Codigos().Gerar(new("Ana <script>", "Evento", new DateOnly(2026, 1, 2), 8));
        using var req = new HttpRequestMessage(HttpMethod.Get, $"/certificados/validar/{codigo}");
        req.Headers.Accept.ParseAdd("text/html");

        using var resposta = await _cliente.SendAsync(req);

        resposta.Content.Headers.ContentType!.MediaType.ShouldBe("text/html");
        var html = await resposta.Content.ReadAsStringAsync();
        html.ShouldContain("Certificado autêntico");
        html.ShouldContain("Ana &lt;script&gt;"); // conteúdo sempre codificado
    }

    [Fact]
    public async Task Certificado_individual_via_json()
    {
        var corpo = new
        {
            participante = new { nome = "MARIA DAS DORES DA SILVA", email = "maria@example.com", tipo = "palestrante" },
            evento = new
            {
                nomeEvento = "Workshop de Acessibilidade",
                cargaHoraria = 4,
                data = "2026-10-03",
                local = "Recife (PE)",
                assinante = "Paulo Andrade",
                cargoAssinante = "Coordenador",
                template = "moderno",
            },
        };

        using var resposta = await _cliente.PostAsJsonAsync(new Uri("/certificados", UriKind.Relative), corpo);

        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
        resposta.Content.Headers.ContentDisposition!.FileName.ShouldBe("certificado-maria-das-dores-da-silva.pdf");
        using var pdf = PdfDocument.Open(await resposta.Content.ReadAsByteArrayAsync());
        pdf.GetPage(1).Text.ShouldContain("Maria das Dores da Silva");
    }

    [Fact]
    public async Task Json_invalido_lista_erros_de_participante_e_evento()
    {
        var corpo = new { participante = new { nome = "A", email = "x" }, evento = new { nomeEvento = "", template = "barroco" } };

        using var resposta = await _cliente.PostAsJsonAsync(new Uri("/certificados", UriKind.Relative), corpo);

        resposta.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problema = await Json(resposta);
        problema.GetProperty("title").GetString().ShouldBe("Dados inválidos");
        var erros = problema.GetProperty("errors");
        erros.TryGetProperty("evento.template", out _).ShouldBeTrue();
        erros.TryGetProperty("participante.nome", out _).ShouldBeTrue();
        erros.TryGetProperty("participante.email", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Campos_do_evento_invalidos_devolvem_validation_problem()
    {
        var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(Encoding.UTF8.GetBytes("nome;email\nAna Lima;a@example.com")), "arquivo", "p.csv" },
            { new StringContent("0"), "cargaHoraria" },
            { new StringContent("#12"), "corPrimaria" },
        };

        using var resposta = await _cliente.PostAsync(new Uri("/certificados/lote", UriKind.Relative), form);

        resposta.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var erros = (await Json(resposta)).GetProperty("errors");
        foreach (var campo in new[] { "nomeEvento", "cargaHoraria", "data", "local", "assinante", "cargoAssinante", "corPrimaria" })
        {
            erros.TryGetProperty(campo, out _).ShouldBeTrue(campo);
        }
    }

    [Fact]
    public async Task Sem_arquivo_devolve_400()
    {
        var form = new MultipartFormDataContent { { new StringContent("Evento"), "nomeEvento" } };
        using var resposta = await _cliente.PostAsync(new Uri("/certificados/lote", UriKind.Relative), form);

        resposta.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Json(resposta)).GetProperty("errors").TryGetProperty("arquivo", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Planilha_sem_coluna_obrigatoria_devolve_422()
    {
        using var resposta = await _cliente.PostAsync(new Uri("/certificados/lote", UriKind.Relative),
            Formulario("ruim.csv", Encoding.UTF8.GetBytes("foo;bar\n1;2\n")));

        resposta.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await Json(resposta)).GetProperty("detail").GetString()!.ShouldContain("'nome'");
    }

    [Fact]
    public async Task Planilha_sem_linhas_validas_devolve_422_com_erros()
    {
        using var resposta = await _cliente.PostAsync(new Uri("/certificados/lote", UriKind.Relative),
            Formulario("p.csv", Encoding.UTF8.GetBytes("nome;email\nR;x\n")));

        resposta.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await Json(resposta)).GetProperty("erros").GetArrayLength().ShouldBe(2);
    }

    [Fact]
    public async Task Arquivo_acima_do_limite_devolve_413()
    {
        var grande = Encoding.UTF8.GetBytes("nome;email\n" + new string('x', 70_000));
        using var resposta = await _cliente.PostAsync(new Uri("/certificados/lote", UriKind.Relative), Formulario("grande.csv", grande));

        resposta.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        (await Json(resposta)).GetProperty("title").GetString().ShouldBe("Arquivo muito grande");
    }

    [Fact]
    public async Task Lote_acima_do_limite_de_linhas_devolve_422()
    {
        var csv = "nome;email\n" + string.Concat(Enumerable.Range(1, 51).Select(i => $"Pessoa Teste;p{i}@example.com\n"));
        using var resposta = await _cliente.PostAsync(new Uri("/certificados/lote", UriKind.Relative), Formulario("p.csv", Encoding.UTF8.GetBytes(csv)));

        resposta.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await Json(resposta)).GetProperty("detail").GetString()!.ShouldContain("limite de 50");
    }

    [Fact]
    public async Task Crachas_geram_pdf_a4_com_duas_paginas_para_10_participantes()
    {
        using var resposta = await _cliente.PostAsync(new Uri("/crachas/lote", UriKind.Relative), Formulario("participantes.csv"));

        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
        resposta.Headers.GetValues("X-Crachas-Gerados").ShouldBe(["10"]);
        using var pdf = PdfDocument.Open(await resposta.Content.ReadAsByteArrayAsync());
        pdf.NumberOfPages.ShouldBe(2);
        var pagina = pdf.GetPage(1);
        pagina.Width.ShouldBe(595, tolerance: 1); // A4 retrato, em pontos
        pagina.Height.ShouldBe(842, tolerance: 1);
    }

    [Fact]
    public async Task Templates_health_e_openapi_respondem()
    {
        var templates = await _cliente.GetFromJsonAsync<JsonElement>(new Uri("/templates", UriKind.Relative));
        templates.EnumerateArray().Select(t => t.GetProperty("id").GetString()).ShouldBe(["classico", "moderno"]);

        (await _cliente.GetStringAsync(new Uri("/health", UriKind.Relative))).ShouldBe("Healthy");

        var openapi = await _cliente.GetFromJsonAsync<JsonElement>(new Uri("/openapi/v1.json", UriKind.Relative));
        openapi.GetProperty("paths").TryGetProperty("/certificados/lote", out _).ShouldBeTrue();
    }
}

public class ApiConfiguracaoTests
{
    [Fact]
    public void Api_sem_chave_hmac_configurada_nao_inicia()
    {
        using var fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testes");
            b.UseSetting("Publicacao:UrlBase", "https://x.example.com/");
        });

        var ex = Should.Throw<Exception>(() => fabrica.CreateClient());
        ex.ToString().ShouldContain("CodigoValidacao:Chaves");
    }

    [Fact]
    public async Task Limite_de_requisicoes_devolve_429_em_portugues()
    {
        using var fabrica = new FabricaApi().WithWebHostBuilder(b => b.UseSetting("Limites:RequisicoesPorMinuto", "1"));
        using var cliente = fabrica.CreateClient();
        var corpo = new { participante = new { nome = "A" }, evento = new { } };

        using var primeira = await cliente.PostAsJsonAsync(new Uri("/certificados", UriKind.Relative), corpo);
        using var segunda = await cliente.PostAsJsonAsync(new Uri("/certificados", UriKind.Relative), corpo);

        primeira.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        segunda.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        JsonDocument.Parse(await segunda.Content.ReadAsStringAsync()).RootElement.GetProperty("title").GetString().ShouldBe("Muitas requisições");
    }
}
