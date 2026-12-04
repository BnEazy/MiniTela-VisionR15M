using System;
using System.Collections.Generic;
using System.Linq;
using Windows.Media.Control;

namespace MiniTelaR15M.V2
{
    internal sealed partial class PreviaForm
    {
        private readonly Dictionary<Register, uint> valoresConfirmados = new Dictionary<Register, uint>();
        private FaixaFisica faixaAtual;
        private bool temaMusicaConfirmado;
        private bool consultandoFaixa;
        private long consultarFaixaDepois;
        private long tentarValoresDepois;

        private bool ExibeMusica()
        {
            return !testeWhatsApp && permitirMensagens != null && acessoFisico != null
                && temaMusicaConfirmado && paginaConfirmada == TemaFisico.PaginaMusica;
        }

        private async void AtualizarFaixa()
        {
            if (!ExibeMusica() || consultandoFaixa || relogio.ElapsedMilliseconds < consultarFaixaDepois)
                return;

            var acesso = acessoFisico;
            consultandoFaixa = true;
            consultarFaixaDepois = relogio.ElapsedMilliseconds + 700;
            try
            {
                var sessaoMidia = await WindowsContent.CurrentMediaSession();
                FaixaFisica nova = FaixaFisica.SemReproducao;
                if (sessaoMidia != null)
                {
                    var info = await sessaoMidia.TryGetMediaPropertiesAsync().AsTask();
                    var estado = sessaoMidia.GetPlaybackInfo();
                    var tempo = sessaoMidia.GetTimelineProperties();
                    nova = new FaixaFisica(info.Title, info.Artist,
                        estado.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                        tempo.StartTime, tempo.EndTime, tempo.Position, tempo.LastUpdatedTime, estado.PlaybackRate ?? 1.0);
                }
                if (acesso == acessoFisico && !IsDisposed && ExibeMusica())
                    faixaAtual = nova;
            }
            catch (Exception)
            {
                consultarFaixaDepois = relogio.ElapsedMilliseconds + 5000;
                if (acesso == acessoFisico && !IsDisposed && ExibeMusica())
                    faixaAtual = FaixaFisica.SemReproducao;
            }
            finally { consultandoFaixa = false; }
        }

        private IEnumerable<KeyValuePair<TextTag, string>> TextosDaFaixa()
        {
            if (!ExibeMusica() || faixaAtual == null) yield break;
            yield return new KeyValuePair<TextTag, string>(TextTag.Media, faixaAtual.Titulo);
            yield return new KeyValuePair<TextTag, string>(TextTag.MediaArtist, faixaAtual.Artista);
        }

        private KeyValuePair<Register, uint>[] ValoresDaFaixa(long agoraMs)
        {
            if (!ExibeMusica() || faixaAtual == null || agoraMs < tentarValoresDepois)
                return new KeyValuePair<Register, uint>[0];
            return new[]
            {
                new KeyValuePair<Register, uint>(Register.MediaPlaying, faixaAtual.Tocando ? 1u : 0u),
                new KeyValuePair<Register, uint>(Register.MediaProgress, faixaAtual.Progresso(DateTimeOffset.UtcNow))
            }.Where(valor => DeveEnviarValor(valor)).ToArray();
        }

        private bool DeveEnviarValor(KeyValuePair<Register, uint> valor)
        {
            uint confirmado;
            return !valoresConfirmados.TryGetValue(valor.Key, out confirmado) || confirmado != valor.Value;
        }

        private void ReiniciarFaixa()
        {
            faixaAtual = null;
            consultarFaixaDepois = tentarValoresDepois = 0;
            valoresConfirmados.Clear();
        }
    }

    internal sealed class FaixaFisica
    {
        internal static readonly FaixaFisica SemReproducao = new FaixaFisica("Sem reprodução", "", false,
            TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero, DateTimeOffset.MinValue, 1);
        internal const uint EtapasProgresso = 20;

        internal readonly string Titulo;
        internal readonly string Artista;
        internal readonly bool Tocando;
        private readonly double duracao;
        private readonly double posicao;
        private readonly DateTimeOffset instante;
        private readonly double velocidade;

        internal FaixaFisica(string titulo, string artista, bool tocando, TimeSpan inicio,
            TimeSpan fim, TimeSpan posicao, DateTimeOffset instante, double velocidade)
        {
            Titulo = PanelContent.ForScreen(String.IsNullOrWhiteSpace(titulo) ? "Sem título" : titulo);
            Artista = PanelContent.ForScreen(artista, 48);
            Tocando = tocando;
            duracao = (fim - inicio).TotalSeconds;
            this.posicao = (posicao - inicio).TotalSeconds;
            this.instante = instante;
            this.velocidade = Double.IsNaN(velocidade) || Double.IsInfinity(velocidade) ? 1 : velocidade;
        }

        internal uint Progresso(DateTimeOffset agora)
        {
            if (duracao <= 0) return 0;
            double atual = posicao;
            if (Tocando && instante != DateTimeOffset.MinValue)
                atual += Math.Max(0, (agora - instante).TotalSeconds) * velocidade;
            return (uint)Math.Floor(Math.Min(1, Math.Max(0, atual / duracao)) * EtapasProgresso);
        }
    }
}
