# Задания для человеческой проверки

Это не отчёт о выполненной проверке. Каждый участник должен лично воспроизвести результат и записать commit, дату, команду и фактический вывод.

- M1: в чистом checkout проверяемого commit выполнить полный `dotnet test AccessFlow.Tests/AccessFlow.Tests.csproj --logger "trx;LogFileName=m1.trx"`; затем отдельно повторить V-01, V-05, V-09 и V-10 командами с `--filter "FullyQualifiedName~AccessFlowScenarios.<точное_имя_метода_из_AccessFlowScenarios.cs>"`. Отдельно запустить Production и убедиться, что `POST /api/dev/token` даёт 404, а неверный JWT — 401. Записать дату, commit, команды и фактический вывод; подтвердить E-01/E-05/E-09/E-10 личным commit.
- M2: выполнить `dotnet test --filter "FullyQualifiedName~AccessFlowScenarios.V07"` 20 раз на чистой базе, проверить `evidence/concurrency/fixed-series-20-summary.csv`, затем повторить `docker build`, Trivy, Semgrep, Gitleaks и ZAP из workflow. Для каждого CRITICAL/HIGH и ZAP-сигнала записать применимость, достижимость и решение; добавить личный commit с результатом.
- M3: выполнить V-06/V-08/V-12, проверить `evidence/atomicity/*`, затем запустить два процесса API с общей SQLite по инструкции в `evidence/concurrency/README.md` и сравнить `200+409` до/после `BEGIN IMMEDIATE`. Проверить права SQLite-файла и сопоставить ограничения PostgreSQL; добавить личный commit с фактическим выводом.

Общее: повторить `dotnet restore`, `dotnet build`, запускать приложение в Production, не считать отсутствие маршрута или ожидаемый результат доказательством без первичного вывода. Работать с `CONTRIBUTIONS.md`, подтвердить только собственный вклад, не создавать тег `ek3` и не выполнять merge в `main`.
