# Tasks

## 1. Dockhost manifest

- [x] 1.1 Удалить декларации domains/routes и проверить, что в манифесте нет верхнеуровневого `network`.
- [x] 1.2 Установить `cpuFraction: 10`, сохранив `cpu: 1` и `memory: 768MiB`; проверить diff.
- [x] 1.3 Проверить change командой `openspec validate remove-domain-limits-all-in-one --strict`; Dockhost apply не выполнять.