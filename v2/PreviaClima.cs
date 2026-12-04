using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace MiniTelaR15M.V2
{
    internal sealed partial class PreviaForm
    {
        private Cidade cidadeClima;
        private Previsao previsaoClima;
        private bool consultandoClima;
        private bool climaIndisponivel;
        private bool temaClimaSemanal;
        private long consultarClimaDepois;

        private void AdicionarCidadeDoClima()
        {
            if (permitirMensagens == null || testeWhatsApp) return;
            cidadeClima = PreferenciasResidentes.CarregarCidadeClima() ?? new Cidade
            {
                name = "Maracanaú", admin1 = "Ceará", country = "Brasil",
                latitude = -3.87667, longitude = -38.62556
            };
            menuBandeja.Items.Add("Cidade do clima", null, delegate { DefinirCidadeDoClima(); });
        }

        private void DefinirCidadeDoClima()
        {
            MostrarPainel();
            using (var janela = new Form
            {
                Text = "Cidade do clima", Font = Font, StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(445, 315), MinimizeBox = false, MaximizeBox = false,
                FormBorderStyle = FormBorderStyle.FixedDialog, ShowInTaskbar = false
            })
            {
                var nome = new TextBox { Name = "nomeCidade", Text = cidadeClima == null ? "" : cidadeClima.name,
                    AccessibleName = "Nome da cidade", Dock = DockStyle.Fill, MaxLength = 100 };
                var pesquisar = new Button { Text = "Buscar", Dock = DockStyle.Fill };
                var resultado = new ListBox { Name = "cidadesClima", AccessibleName = "Cidades encontradas", Dock = DockStyle.Fill };
                var usar = new Button { Text = "Usar cidade", DialogResult = DialogResult.OK,
                    Enabled = false, Dock = DockStyle.Right, Width = 125 };
                Label situacao = Rotulo(cidadeClima == null ? "Digite o nome da cidade."
                    : "Cidade atual · " + cidadeClima);
                var grade = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 5,
                    Padding = new Padding(12) };
                grade.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                grade.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 98));
                grade.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
                grade.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
                grade.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                grade.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
                grade.RowStyles.Add(new RowStyle(SizeType.Absolute, 37));
                grade.Controls.Add(nome, 0, 0);
                grade.Controls.Add(pesquisar, 1, 0);
                grade.Controls.Add(situacao, 0, 1);
                grade.SetColumnSpan(situacao, 2);
                grade.Controls.Add(resultado, 0, 2);
                grade.SetColumnSpan(resultado, 2);
                Label fonte = Rotulo("Previsão fornecida pela Open-Meteo");
                grade.Controls.Add(fonte, 0, 3);
                grade.SetColumnSpan(fonte, 2);
                grade.Controls.Add(usar, 0, 4);
                grade.SetColumnSpan(usar, 2);
                janela.Controls.Add(grade);
                janela.AcceptButton = pesquisar;
                resultado.SelectedIndexChanged += delegate { usar.Enabled = resultado.SelectedItem is Cidade; };
                resultado.DoubleClick += delegate { if (usar.Enabled) usar.PerformClick(); };
                pesquisar.Click += async delegate
                {
                    pesquisar.Enabled = false;
                    resultado.Items.Clear();
                    situacao.Text = "Buscando cidades…";
                    try
                    {
                        Cidade[] opcoes = await Clima.Search(nome.Text);
                        if (janela.IsDisposed) return;
                        resultado.Items.AddRange(opcoes);
                        situacao.Text = opcoes.Length == 0 ? "Nenhuma cidade encontrada." : "Selecione a cidade e o estado.";
                        if (opcoes.Length == 1) resultado.SelectedIndex = 0;
                    }
                    catch (Exception erro)
                    {
                        if (!janela.IsDisposed) situacao.Text = erro.Message;
                    }
                    finally { if (!janela.IsDisposed) pesquisar.Enabled = true; }
                };
                if (janela.ShowDialog(this) != DialogResult.OK) return;
                var escolhida = resultado.SelectedItem as Cidade;
                if (escolhida == null) return;
                cidadeClima = escolhida;
                previsaoClima = null;
                climaIndisponivel = false;
                consultarClimaDepois = 0;
                PreferenciasResidentes.SalvarCidadeClima(escolhida);
                AtualizarClima();
            }
        }

        private async void AtualizarClima()
        {
            if (cidadeClima == null || acessoFisico == null || consultandoClima
                || relogio.ElapsedMilliseconds < consultarClimaDepois) return;

            var cidade = cidadeClima;
            consultandoClima = true;
            consultarClimaDepois = relogio.ElapsedMilliseconds + 900000;
            try
            {
                Previsao resposta = await Clima.Semana(cidade);
                if (!IsDisposed && cidade == cidadeClima)
                {
                    previsaoClima = resposta;
                    climaIndisponivel = false;
                }
            }
            catch (Exception)
            {
                if (!IsDisposed && cidade == cidadeClima)
                {
                    climaIndisponivel = true;
                    consultarClimaDepois = relogio.ElapsedMilliseconds + 120000;
                }
            }
            finally { consultandoClima = false; }
        }

        private IEnumerable<KeyValuePair<Register, uint>> IconesPendentesDoClima(long agoraMs)
        {
            if (testeWhatsApp || !temaClimaSemanal || previsaoClima == null || agoraMs < tentarValoresDepois)
                return Enumerable.Empty<KeyValuePair<Register, uint>>();
            return PrevisaoFisica.Icones(previsaoClima).Where(DeveEnviarValor);
        }

        private IEnumerable<KeyValuePair<TextTag, string>> TextosDoClima(DateTime instante)
        {
            if (testeWhatsApp) yield break;
            yield return new KeyValuePair<TextTag, string>(TextTag.Clock, PanelContent.ClockText(instante));
            if (previsaoClima == null) yield break;
            foreach (var campo in PrevisaoFisica.Textos(previsaoClima, temaClimaSemanal))
                yield return campo;
        }
    }

    internal static class PrevisaoFisica
    {
        private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("pt-BR");

        internal static IEnumerable<KeyValuePair<TextTag, string>> Textos(Previsao previsao, bool semanal)
        {
            yield return Campo(TextTag.City, previsao.City);
            string[] limites = previsao.Temperatures[0].Split('/');
            yield return Campo(TextTag.Today, semanal ? "Máx " + limites[1] + "  Mín " + limites[0]
                : previsao.Temperatures[0]);
            yield return Campo(TextTag.TodayConditions, previsao.CondicaoAtual);
            if (semanal) yield return Campo(TextTag.CurrentTemperature, previsao.TemperaturaAtual);

            for (int dia = 1; dia < (semanal ? 7 : 3); dia++)
            {
                string temperaturas = previsao.Temperatures[dia];
                if (semanal)
                {
                    string nome = Cultura.TextInfo.ToTitleCase(previsao.Datas[dia].ToString("ddd", Cultura).TrimEnd('.'));
                    yield return Campo((TextTag)((int)TextTag.WeatherLabel1 + dia - 1), nome);
                    temperaturas = temperaturas.Substring(temperaturas.IndexOf('/') + 1);
                }
                yield return Campo((TextTag)((int)TextTag.Today + dia), temperaturas);
            }
        }

        internal static IEnumerable<KeyValuePair<Register, uint>> Icones(Previsao previsao)
        {
            for (int dia = 1; dia < previsao.Codigos.Length; dia++)
                yield return new KeyValuePair<Register, uint>((Register)((int)Register.WeatherIcon1 + dia - 1),
                    IconePara(previsao.Codigos[dia]));
        }

        private static uint IconePara(int? codigo)
        {
            if (codigo == 0) return 0;
            if (codigo == 1 || codigo == 2) return 1;
            if (codigo >= 95 && codigo <= 99) return 4;
            if ((codigo >= 71 && codigo <= 77) || codigo == 85 || codigo == 86) return 5;
            if ((codigo >= 51 && codigo <= 67) || (codigo >= 80 && codigo <= 82)) return 3;
            return 2;
        }

        private static KeyValuePair<TextTag, string> Campo(TextTag tag, string valor)
        {
            return new KeyValuePair<TextTag, string>(tag, PanelContent.ForScreen(valor, 32));
        }
    }
}
