using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MiniTelaR15M.V2
{
    internal sealed class TagCena
    {
        internal readonly ushort Id;
        internal readonly string Nome;
        internal readonly int Maximo;
        internal readonly bool Texto;

        internal TagCena(ushort id, string nome, int maximo, bool texto = false)
        {
            Id = id;
            Nome = nome;
            Maximo = maximo;
            Texto = texto;
        }

        internal void Validar(object valor)
        {
            bool valido = Texto
                ? valor is string && Encoding.UTF8.GetByteCount((string)valor) <= Maximo
                : valor is int && (int)valor >= 0 && (int)valor <= Maximo;
            if (!valido)
                throw new ArgumentOutOfRangeException(Nome, "Valor fora do contrato da cena.");
        }
    }

    internal enum TemaPainel { Escuro, Claro }
    internal enum TipoCena { Grafico, Relogio }

    internal sealed class EstadoPainel
    {
        private static readonly CultureInfo Portugues = CultureInfo.GetCultureInfo("pt-BR");
        internal readonly TemaPainel Tema;
        internal readonly DateTime Agora;
        internal readonly string Bateria;

        internal EstadoPainel(TemaPainel tema, DateTime agora, string bateria)
        {
            Tema = tema;
            Agora = agora;
            Bateria = bateria;
        }

        internal string Hora { get { return Agora.ToString("HH:mm", Portugues); } }
        internal string Data { get { return Agora.ToString("dd/MM/yyyy", Portugues); } }
        internal string Dia { get { return Agora.ToString("dddd", Portugues); } }
    }

    internal static class ContratoCena
    {
        internal const int Versao = 2;
        internal const int Lado = 240;
        internal const int LimiteTitulo = 36;
        internal const int LimitePosicao = 64;
        internal const int QuantidadeAmostras = 12;

        // Identificadores provisórios do simulador. Nenhum está vinculado ao ACF instalado.
        internal static readonly TagCena Titulo = new TagCena(3100, "Título", LimiteTitulo, true);
        internal static readonly TagCena Valor = new TagCena(3101, "Valor", 100);
        internal static readonly TagCena Icone = new TagCena(3102, "Ícone", 2);
        internal static readonly TagCena Cor = new TagCena(3103, "Cor", 2);
        internal static readonly TagCena Posicao = new TagCena(3104, "Posição X", LimitePosicao);
        internal static readonly TagCena Animacao = new TagCena(3105, "Animação", 1);
        internal static readonly TagCena Categoria = new TagCena(3106, "Tipo de página", 1);
        internal static readonly TagCena Tema = new TagCena(3107, "Tema", 1);
        internal static readonly TagCena Hora = new TagCena(3108, "Hora", 5, true);
        internal static readonly TagCena Data = new TagCena(3109, "Data", 10, true);
        internal static readonly TagCena Dia = new TagCena(3122, "Dia da semana", 20, true);
        internal static readonly TagCena Segundos = new TagCena(3123, "Segundos", 59);
        internal static readonly TagCena Bateria = new TagCena(3124, "Bateria", 4, true);
        internal static readonly TagCena[] Amostras = CriarTagsDoGrafico();

        private static TagCena[] CriarTagsDoGrafico()
        {
            var tags = new TagCena[QuantidadeAmostras];
            for (int i = 0; i < tags.Length; i++)
                tags[i] = new TagCena((ushort)(3110 + i), "Amostra " + (i + 1), 100);
            return tags;
        }
    }

    internal sealed class CenaPainel
    {
        internal string Titulo;
        internal readonly TipoCena Tipo;
        internal int Valor = 46;
        internal int Icone = 0;
        internal int Cor = 0;
        internal int Posicao = 35;
        internal bool Animar = false;
        internal readonly int[] Grafico = { 21, 32, 28, 42, 35, 39, 33, 56, 48, 64, 51, 46 };

        internal CenaPainel(string titulo, TipoCena tipo = TipoCena.Grafico)
        {
            Titulo = titulo;
            Tipo = tipo;
        }

        internal void RegistrarAmostra()
        {
            ContratoCena.Valor.Validar(Valor);
            Array.Copy(Grafico, 1, Grafico, 0, Grafico.Length - 1);
            Grafico[Grafico.Length - 1] = Valor;
        }

        internal Dictionary<TagCena, object> Valores(EstadoPainel estado)
        {
            var quadro = new Dictionary<TagCena, object>
            {
                { ContratoCena.Titulo, Titulo },
                { ContratoCena.Valor, Valor },
                { ContratoCena.Icone, Icone },
                { ContratoCena.Cor, Cor },
                { ContratoCena.Posicao, Posicao },
                { ContratoCena.Animacao, Animar ? 1 : 0 },
                { ContratoCena.Categoria, (int)Tipo },
                { ContratoCena.Tema, (int)estado.Tema },
                { ContratoCena.Hora, estado.Hora },
                { ContratoCena.Data, estado.Data },
                { ContratoCena.Dia, estado.Dia },
                { ContratoCena.Segundos, Tipo == TipoCena.Relogio ? estado.Agora.Second : 0 },
                { ContratoCena.Bateria, estado.Bateria }
            };
            for (int i = 0; i < Grafico.Length; i++)
                quadro.Add(ContratoCena.Amostras[i], Grafico[i]);
            return quadro;
        }
    }

    internal sealed class SessaoSimulada
    {
        private readonly Dictionary<ushort, object> registradores = new Dictionary<ushort, object>();
        internal bool Conectada { get; private set; }
        internal long TotalTags { get; private set; }

        internal void DefinirConexao(bool conectar)
        {
            if (Conectada == conectar) return;
            Conectada = conectar;
            registradores.Clear();
        }

        internal IList<TagCena> Atualizar(CenaPainel cena, EstadoPainel estado)
        {
            var alteradas = new List<TagCena>();
            if (!Conectada) return alteradas;

            var valores = cena.Valores(estado);
            foreach (var entrada in valores)
            {
                TagCena tag = entrada.Key;
                tag.Validar(entrada.Value);
                object anterior;
                if (!registradores.TryGetValue(tag.Id, out anterior) || !Equals(anterior, entrada.Value))
                    alteradas.Add(tag);
            }

            foreach (TagCena tag in alteradas)
                registradores[tag.Id] = valores[tag];
            TotalTags += alteradas.Count;
            return alteradas;
        }

        internal int Numero(TagCena tag) { return (int)registradores[tag.Id]; }
        internal string Texto(TagCena tag) { return (string)registradores[tag.Id]; }
        internal bool TemCena { get { return registradores.ContainsKey(ContratoCena.Titulo.Id); } }
    }
}
