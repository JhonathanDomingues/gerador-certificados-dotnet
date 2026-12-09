using GeradorCertificados.Core.Modelos;

namespace GeradorCertificados.Api.Features.Templates;

internal static class TemplatesEndpoints
{
    public static IEndpointRouteBuilder MapearTemplates(this IEndpointRouteBuilder app)
    {
        app.MapGet("/templates", () => TypedResults.Ok(CatalogoTemplates.Todos))
            .WithTags("Templates")
            .WithName("ListarTemplates")
            .WithSummary("Lista os templates de certificado disponíveis")
            .Produces<IReadOnlyList<InfoTemplate>>();
        return app;
    }
}
