## Decisions

Тестовый target использует `test.single-container.compose.yml`, project name `test-pelican` и UI port 7470. Он собирает все Pelican application images локально с префиксом `test-` и SemVer.

Dockhost manifest `dockhost/pelican.yaml` задаёт production target. Его применение остаётся отдельным защищённым действием по Dockhost skill.

Устаревшие multi-container test и stage конфигурации удаляются после переноса полезных проверок и сведений в новый тестовый target. Stage-only skill архивируется или удаляется в рамках этого change, а ссылки на него обновляются.
