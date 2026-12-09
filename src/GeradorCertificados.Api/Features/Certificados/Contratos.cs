using System.ComponentModel;
using GeradorCertificados.Api.Features.Comum;

namespace GeradorCertificados.Api.Features.Certificados;

/// <summary>Participante informado diretamente no JSON (sem planilha).</summary>
public sealed record ParticipanteRequisicao(
    [property: Description("Nome completo; será normalizado (ex.: \"MARIA DA SILVA\" → \"Maria da Silva\").")] string? Nome,
    [property: Description("E-mail do participante.")] string? Email,
    [property: Description("Empresa ou instituição (opcional).")] string? Empresa,
    [property: Description("participante, palestrante, organizador ou voluntario (padrão: participante).")] string? Tipo);

/// <summary>Corpo de <c>POST /certificados</c>.</summary>
public sealed record RequisicaoCertificado(ParticipanteRequisicao? Participante, CamposEvento? Evento);

/// <summary>Resposta de <c>GET /certificados/validar/{codigo}</c>.</summary>
public sealed record RespostaValidacao(bool Valido, string Participante, string Evento, DateOnly Data, int CargaHoraria);
