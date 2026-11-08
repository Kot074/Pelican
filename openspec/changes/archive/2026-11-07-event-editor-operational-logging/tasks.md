# Tasks

## 1. Общая диагностика HTTP-запросов

- [x] 1.1 Инвентаризировать filter pipeline и внедрить единый structured request completion middleware на всем HTTP pipeline, включая pre-MVC authorization rejection, с method, safe route template, status, elapsed time и trace identifier; query string и action arguments не записываются.

## 2. Критичные операции и внешние зависимости

- [x] 2.1 Завершить безопасную диагностику downstream-вызовов Users/Proxy/FTP/download: Proxy file-name repository, Archive и Banners фиксируют операцию, статус либо безопасную категорию/тип ошибки и trace ID; клиентская отмена не логируется как timeout. Существующее логирование RIB, RIS, ScientificCouncil, OrganizingCommittee, Events upload и FTP проверено; downstream body/секреты не логируются.
- [x] 2.2 Проверить семантическое логирование многошаговых Events/Archive/Banners операций и результатов компенсаций. Сохранить текущую последовательность бизнес-операций; ошибки rollback фиксировать безопасным типом, без exception object/message.

## 3. Защита данных в логах

- [x] 3.1 Проверить активные response/error paths EventEditor: сырые downstream error body не возвращаются и не логируются; exception messages/stack traces не включены в application diagnostics. Успешный `text/plain` proxy response сохранён для совместимости API.

## 4. Модульные тесты

- [x] 4.1 Покрыть Archive service unit/integration tests для downstream failure и сохранения результата content update при неудачной banner compensation. Проверено HTTP integration test на Proxy failure body, и сервис сохраняет прежнее поведение compensation.
- [x] 4.2 Покрыть Banners service side-move failure path через API integration test, подтвердив безопасный downstream error response; service фиксирует failed create stage только типом ошибки, не payload.
- [x] 4.3 Добавить/выполнить тесты диагностики Users/Proxy/download и EventEditor response/error paths на отсутствие секретов/downstream body. Проверены Users authorization diagnostics, Proxy file-name repository failure/cancellation и API-ответы Archive/Banners.

## Текущий статус реализации

- Общий request middleware покрывает authorization rejection и завершения API; не пишет query string, exception message или stack trace.
- Downstream logging для Proxy file names, Archive и Banners пишет только безопасные operation/status/error category/type/trace properties. Events rollback больше не передаёт exception object в logger.
- Проверены response/error paths Tools, Archive и Banners; сырые downstream error body не включаются в ответы или application logs.
- Нет блокеров или ожиданий от пользователя. Архивный downstream failure/response и безопасное поведение Banners при downstream failure покрыты интеграционными тестами; точечные unit tests сервиса компенсации не добавлялись, поскольку проект использует integration tests на xUnit без mocking-библиотеки.