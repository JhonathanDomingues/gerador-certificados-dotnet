namespace GeradorCertificados.Core.Modelos;

/// <summary>Papel da pessoa no evento. Define a cor do crachá e o texto do certificado.</summary>
public enum TipoParticipante
{
    Participante,
    Palestrante,
    Organizador,
    Voluntario,
}

public static class TipoParticipanteExtensions
{
    /// <summary>Rótulo de exibição, com acentuação correta.</summary>
    public static string Rotulo(this TipoParticipante tipo) => tipo switch
    {
        TipoParticipante.Participante => "Participante",
        TipoParticipante.Palestrante => "Palestrante",
        TipoParticipante.Organizador => "Organização",
        TipoParticipante.Voluntario => "Voluntário",
        _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, null),
    };

    /// <summary>Verbo usado na frase do certificado ("participou", "ministrou palestra"...).</summary>
    public static string Participacao(this TipoParticipante tipo) => tipo switch
    {
        TipoParticipante.Palestrante => "atuou como palestrante no evento",
        TipoParticipante.Organizador => "integrou a comissão organizadora do evento",
        TipoParticipante.Voluntario => "atuou como voluntário(a) no evento",
        _ => "participou do evento",
    };

    /// <summary>
    /// Converte o texto da planilha em <see cref="TipoParticipante"/>, ignorando caixa e acentos.
    /// Texto vazio vira <see cref="TipoParticipante.Participante"/>.
    /// </summary>
    public static bool TryParse(string? texto, out TipoParticipante tipo)
    {
        tipo = TipoParticipante.Participante;
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        switch (Texto.Normalizar.ChaveComparacao(texto))
        {
            case "participante" or "ouvinte" or "congressista":
                tipo = TipoParticipante.Participante;
                return true;
            case "palestrante" or "speaker" or "instrutor":
                tipo = TipoParticipante.Palestrante;
                return true;
            case "organizador" or "organizacao" or "organizadora":
                tipo = TipoParticipante.Organizador;
                return true;
            case "voluntario" or "voluntaria" or "staff":
                tipo = TipoParticipante.Voluntario;
                return true;
            default:
                return false;
        }
    }
}
