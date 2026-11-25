using System.Text.Json;

namespace Pelican.Proxy.PelicanData;

internal static class DefaultCertificateTemplate
{
    internal static JsonElement Operations { get; } = JsonSerializer.Deserialize<JsonElement>("""
        [
          {"insert":"СПРАВКА","attributes":{"bold":true}},
          {"insert":"\n","attributes":{"align":"center"}},
          {"insert":"\nНастоящая справка подтверждает, что "},
          {"insert":{"paperField":"author"},"attributes":{"bold":true}},
          {"insert":" участвует в Международной научно-практической конференции № "},
          {"insert":{"paperField":"certificateNumber"}},
          {"insert":" «"},
          {"insert":{"paperField":"conference"}},
          {"insert":"», которую "},
          {"insert":{"paperField":"certificateDate"}},
          {"insert":" проводит ООО «Научно-образовательное учреждение „Вектор науки“» (г. Таганрог, Россия).\n\nДоклад на тему «"},
          {"insert":{"paperField":"title"}},
          {"insert":"» поступил на конференцию от указанного выше автора и будет опубликован в сборнике материалов конференции с ISBN.\n"},
          {"insert":"Материалы конференции внесены в базу данных РИНЦ (договор № 1906-09/2014К от 4 сентября 2014 года).","attributes":{"templateVisibility":"{\"field\":\"certificateIndexedValue\",\"operator\":\"filled\",\"value\":\"\"}"}},
          {"insert":"\n"},
          {"insert":"\nВыход сборника запланирован на "},
          {"insert":{"paperField":"certificateRelease"}},
          {"insert":".\n\nООО «Научно-образовательное учреждение „Вектор науки“» зарегистрировано в Федеральной службе по надзору в сфере связи, информационных технологий и массовых коммуникаций (Роскомнадзор) как сетевое издание, осуществляющее образовательную и культурно-просветительскую деятельность.\n\nСвидетельство о регистрации ЭЛ № ФС 77-65257 выдано 12 апреля 2016 года.\n"}
        ]
        """);
}
