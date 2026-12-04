using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Security.Authentication;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace MiniTelaR15M
{
    internal sealed class Cidade
    {
        public string name { get; set; }
        public string admin1 { get; set; }
        public string country { get; set; }
        public double latitude { get; set; }
        public double longitude { get; set; }

        public override string ToString()
        {
            var names = new List<string> { name };
            if (!string.IsNullOrEmpty(admin1) && admin1 != name) names.Add(admin1);
            if (!string.IsNullOrEmpty(country)) names.Add(country);
            return string.Join(", ", names);
        }
    }

    internal sealed class Previsao
    {
        internal string City;
        internal string[] Temperatures;
        internal string[] Conditions;
        internal DateTime[] Datas;
        internal int?[] Codigos;
        internal string TemperaturaAtual;
        internal string CondicaoAtual;

        internal void Show(AhmiClient client)
        {
            client.WriteText(TextTag.City, City);
            client.WriteText(TextTag.Today, Temperatures[0]);
            client.WriteText(TextTag.Tomorrow, Temperatures[1]);
            client.WriteText(TextTag.AfterTomorrow, Temperatures[2]);
            client.WriteText(TextTag.TodayConditions, Conditions[0]);
            client.WriteText(TextTag.TomorrowConditions, Conditions[1]);
            client.WriteText(TextTag.AfterTomorrowConditions, Conditions[2]);
        }
    }

    internal static class Clima
    {
        private static readonly HttpClient Http = new HttpClient(new HttpClientHandler
        {
            SslProtocols = SslProtocols.Tls12
        })
        {
            Timeout = TimeSpan.FromSeconds(10),
            MaxResponseContentBufferSize = 65536
        };

        internal sealed class SearchResponse
        {
            public Cidade[] results { get; set; }
        }

        internal sealed class ForecastResponse
        {
            public Daily daily { get; set; }
            public CondicoesAtuais current { get; set; }
        }

        internal sealed class CondicoesAtuais
        {
            public double? temperature_2m { get; set; }
            public int? weather_code { get; set; }
        }

        internal sealed class Daily
        {
            public double?[] temperature_2m_min { get; set; }
            public double?[] temperature_2m_max { get; set; }
            public int?[] weather_code { get; set; }
            public string[] time { get; set; }
        }

        internal static async Task<Cidade[]> Search(string text)
        {
            text = text.Trim();
            if (text.Length < 2) throw new ArgumentException("Digite pelo menos dois caracteres.");
            var result = await Get<SearchResponse>("https://geocoding-api.open-meteo.com/v1/search"
                + "?language=pt&count=12&name=" + Uri.EscapeDataString(text));
            return result.results ?? new Cidade[0];
        }

        internal static Task<Previsao> Forecast(Cidade city)
        {
            return ConsultarPrevisao(city, 3);
        }

        internal static Task<Previsao> Semana(Cidade city)
        {
            return ConsultarPrevisao(city, 7);
        }

        private static async Task<Previsao> ConsultarPrevisao(Cidade city, int dias)
        {
            string query = string.Format(CultureInfo.InvariantCulture,
                "https://api.open-meteo.com/v1/forecast?latitude={0:R}&longitude={1:R}"
                + "&current=temperature_2m,weather_code&daily=temperature_2m_min,temperature_2m_max,weather_code&timezone=auto&forecast_days={2}",
                city.latitude, city.longitude, dias);
            ForecastResponse response = await Get<ForecastResponse>(query);
            return Format(city.name, response.daily, dias, response.current);
        }

        internal static Previsao Format(string city, Daily daily, int dias = 3, CondicoesAtuais atual = null)
        {
            if (daily == null || daily.temperature_2m_min == null || daily.temperature_2m_max == null
                || daily.temperature_2m_min.Length < dias || daily.temperature_2m_max.Length < dias)
                throw new FormatException("A previsão retornou menos dias que o necessário.");

            var temperatures = new string[dias];
            var conditions = new string[dias];
            var datas = new DateTime[dias];
            var codigos = new int?[dias];
            for (int day = 0; day < temperatures.Length; day++)
            {
                double? minimum = daily.temperature_2m_min[day];
                double? maximum = daily.temperature_2m_max[day];
                if (!minimum.HasValue || !maximum.HasValue)
                    throw new FormatException("A previsão veio com temperatura ausente.");
                temperatures[day] = string.Format(CultureInfo.InvariantCulture,
                    "{0:0}°/{1:0}°", minimum.Value, maximum.Value);
                int? code = daily.weather_code != null && daily.weather_code.Length > day
                    ? daily.weather_code[day] : null;
                codigos[day] = code;
                conditions[day] = Describe(code);
                if (dias == 7 && (daily.time == null || daily.time.Length <= day
                    || !DateTime.TryParseExact(daily.time[day], "yyyy-MM-dd", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out datas[day])))
                    throw new FormatException("A previsão veio sem as datas da semana.");
            }
            return new Previsao
            {
                City = city,
                Temperatures = temperatures,
                Conditions = conditions,
                Datas = datas,
                Codigos = codigos,
                TemperaturaAtual = atual != null && atual.temperature_2m.HasValue
                    ? string.Format(CultureInfo.InvariantCulture, "{0:0}°C", atual.temperature_2m.Value) : "—",
                CondicaoAtual = atual != null && atual.weather_code.HasValue ? Describe(atual.weather_code) : conditions[0]
            };
        }

        private static string Describe(int? code)
        {
            if (code == 0) return "Céu limpo";
            if (code == 1 || code == 2) return "Parcialmente nublado";
            if (code == 3) return "Nublado";
            if (code == 45 || code == 48) return "Neblina";
            if (code >= 51 && code <= 57) return "Garoa";
            if (code >= 61 && code <= 67) return "Chuva";
            if ((code >= 71 && code <= 77) || code == 85 || code == 86) return "Neve";
            if (code >= 80 && code <= 82) return "Pancadas de chuva";
            if (code >= 95 && code <= 99) return "Trovoadas";
            return "Condição indisponível";
        }

        private static async Task<T> Get<T>(string url) where T : class
        {
            string json = await Http.GetStringAsync(url);
            var value = new JavaScriptSerializer().Deserialize<T>(json);
            if (value == null) throw new FormatException("O serviço de previsão retornou uma resposta vazia.");
            return value;
        }
    }
}
