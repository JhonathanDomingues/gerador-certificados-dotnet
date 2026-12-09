using FluentValidation;
using GeradorCertificados.Core.Modelos;
using GeradorCertificados.Core.Normalizacao;

namespace GeradorCertificados.Core.Validacao;

/// <summary>Participante válido junto com a linha de origem (para rastrear no relatório).</summary>
public sealed record ParticipanteValidado(int Linha, Participante Participante);

/// <summary>Resultado da validação de todas as linhas: um lote nunca falha por causa de uma linha.</summary>
public sealed record ResultadoValidacaoLote(IReadOnlyList<ParticipanteValidado> Validos, IReadOnlyList<ErroLinha> Erros)
{
    public int LinhasInvalidas => Erros.Select(e => e.Linha).Distinct().Count();
}

/// <summary>Valida cada linha, normaliza nomes e detecta e-mails duplicados no lote.</summary>
public sealed class ValidadorLote(IValidator<LinhaPlanilha> validadorLinha)
{
    public ResultadoValidacaoLote Validar(IReadOnlyList<LinhaPlanilha> linhas)
    {
        ArgumentNullException.ThrowIfNull(linhas);

        var validos = new List<ParticipanteValidado>(linhas.Count);
        var erros = new List<ErroLinha>();
        var emails = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var linha in linhas)
        {
            var resultado = validadorLinha.Validate(linha);
            if (!resultado.IsValid)
            {
                erros.AddRange(resultado.Errors.Select(f => new ErroLinha(linha.Numero, NomeCampo(f.PropertyName), f.ErrorMessage)));
                continue;
            }

            var email = linha.Email!.Trim();
            if (emails.TryGetValue(email, out var primeira))
            {
                erros.Add(new ErroLinha(linha.Numero, "email", $"E-mail duplicado (já informado na linha {primeira})."));
                continue;
            }

            emails[email] = linha.Numero;
            // O validador já garantiu que o tipo é reconhecido.
            _ = TipoParticipanteExtensions.TryParse(linha.Tipo, out var tipo);
            var empresa = string.IsNullOrWhiteSpace(linha.Empresa) ? null : linha.Empresa.Trim();
            validos.Add(new ParticipanteValidado(
                linha.Numero,
                new Participante(NormalizadorNome.Normalizar(linha.Nome), email.ToLowerInvariant(), empresa, tipo)));
        }

        return new ResultadoValidacaoLote(validos, erros);
    }

    private static string NomeCampo(string propriedade) => propriedade.ToLowerInvariant();
}
