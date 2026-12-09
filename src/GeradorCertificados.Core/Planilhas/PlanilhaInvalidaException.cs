namespace GeradorCertificados.Core.Planilhas;

/// <summary>
/// A planilha inteira não pode ser processada (formato desconhecido, cabeçalho ausente,
/// arquivo corrompido ou limite de linhas excedido). Erros de uma linha isolada
/// <b>não</b> usam esta exceção: viram <see cref="Modelos.ErroLinha"/> no relatório.
/// </summary>
public sealed class PlanilhaInvalidaException : Exception
{
    public PlanilhaInvalidaException()
    {
    }

    public PlanilhaInvalidaException(string message)
        : base(message)
    {
    }

    public PlanilhaInvalidaException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
