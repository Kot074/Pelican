## Design

ASP.NET Core создаёт W3C Activity для входящего запроса. HttpClient передаёт этот контекст в traceparent. Serilog выводит TraceId активной Activity, поэтому ID остаётся общим для всей цепочки, в которой каждый вызов получает собственный span. Существующее поле CorrelationId в EventEditor получает то же значение.

Proxy настраивает вывод Serilog в коде, поскольку сборка единого контейнера исключает appsettings. Файл записывается в каталог AppSettings:LogFilePath с именем, которое ожидает API скачивания журналов.
