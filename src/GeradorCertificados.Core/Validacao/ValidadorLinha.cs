using System.Text.RegularExpressions;
using FluentValidation;
using GeradorCertificados.Core.Modelos;
using GeradorCertificados.Core.Normalizacao;

namespace GeradorCertificados.Core.Validacao;

/// <summary>Regras de uma linha da planilha. Mensagens em português, prontas para o relatório.</summary>
public sealed partial class ValidadorLinha : AbstractValidator<LinhaPlanilha>
{
    public ValidadorLinha()
    {
        RuleFor(l => l.Nome)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Nome é obrigatório.")
            .Must(n => NormalizadorNome.Normalizar(n).Length is >= 5 and <= 100)
                .WithMessage("Nome deve ter entre 5 e 100 caracteres.")
            .Must(n => RegexNome().IsMatch(n!.Trim()))
                .WithMessage("Nome contém caracteres inválidos (use apenas letras, espaços, hífen e apóstrofo).")
            .Must(n => n!.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length >= 2)
                .WithMessage("Informe nome e sobrenome.");

        RuleFor(l => l.Email)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("E-mail é obrigatório.")
            .MaximumLength(254).WithMessage("E-mail muito longo.")
            .Must(e => RegexEmail().IsMatch(e!.Trim())).WithMessage("E-mail em formato inválido.");

        RuleFor(l => l.Empresa)
            .MaximumLength(80).WithMessage("Empresa deve ter no máximo 80 caracteres.");

        RuleFor(l => l.Tipo)
            .Must(t => TipoParticipanteExtensions.TryParse(t, out _))
            .WithMessage(l => $"Tipo '{l.Tipo}' desconhecido. Use: participante, palestrante, organizador ou voluntário.");
    }

    // Letras (com acentos), espaço, hífen, apóstrofo e ponto (para abreviações como "Jr.").
    [GeneratedRegex(@"^[\p{L}][\p{L}\p{M} '’.\-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex RegexNome();

    // Validação pragmática: um @, domínio com ponto e sem espaços. A confirmação real é o envio.
    [GeneratedRegex(@"^[^@\s]+@[^@\s.]+(\.[^@\s.]+)+$", RegexOptions.CultureInvariant)]
    private static partial Regex RegexEmail();
}
