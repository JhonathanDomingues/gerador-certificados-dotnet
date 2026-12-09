using System.Text.RegularExpressions;
using FluentValidation;
using GeradorCertificados.Core.Modelos;

namespace GeradorCertificados.Core.Validacao;

/// <summary>Regras dos dados do evento (campos do formulário).</summary>
public sealed partial class ValidadorEvento : AbstractValidator<DadosEvento>
{
    public ValidadorEvento()
    {
        RuleFor(e => e.Nome).Cascade(CascadeMode.Stop).NotEmpty().WithMessage("Nome do evento é obrigatório.")
            .Length(3, 90).WithMessage("Nome do evento deve ter entre 3 e 90 caracteres.");
        RuleFor(e => e.CargaHoraria).InclusiveBetween(1, 1000)
            .WithMessage("Carga horária deve estar entre 1 e 1000 horas.");
        RuleFor(e => e.Data).InclusiveBetween(new DateOnly(2000, 1, 1), new DateOnly(2100, 12, 31))
            .WithMessage("Data do evento inválida.");
        RuleFor(e => e.Local).NotEmpty().WithMessage("Local é obrigatório.")
            .MaximumLength(90).WithMessage("Local deve ter no máximo 90 caracteres.");
        RuleFor(e => e.Assinante).NotEmpty().WithMessage("Assinante é obrigatório.")
            .MaximumLength(60).WithMessage("Assinante deve ter no máximo 60 caracteres.");
        RuleFor(e => e.CargoAssinante).NotEmpty().WithMessage("Cargo do assinante é obrigatório.")
            .MaximumLength(60).WithMessage("Cargo do assinante deve ter no máximo 60 caracteres.");
        RuleFor(e => e.CorPrimaria).Matches(RegexCor()).WithMessage("Cor primária deve estar no formato #RRGGBB.");
        RuleFor(e => e.Organizacao).NotEmpty().MaximumLength(60)
            .WithMessage("Organização deve ter entre 1 e 60 caracteres.");
        RuleFor(e => e.Template).IsInEnum().WithMessage("Template inválido.");
    }

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$", RegexOptions.CultureInvariant)]
    private static partial Regex RegexCor();
}
