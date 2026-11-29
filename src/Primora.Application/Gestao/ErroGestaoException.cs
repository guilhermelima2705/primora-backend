namespace Primora.Application.Gestao;

public enum TipoErroGestao { EntradaInvalida, Proibido, NaoEncontrado, Conflito }

public sealed class ErroGestaoException(TipoErroGestao tipo, string mensagem) : Exception(mensagem)
{
    public TipoErroGestao Tipo { get; } = tipo;
}

