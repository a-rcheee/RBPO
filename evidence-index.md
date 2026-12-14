# Индекс свидетельств AccessFlow — EK3

## Фактическое обновление кандидата

Историческая локальная запись до CI: кандидат был проверен после перехода на .NET 8, а часть V-сценариев была выполнена локально. Итоговый CI-результат приведён ниже и имеет приоритет.

A-03–A-08 и A-09 в этой исторической записи ещё не были выполнены; фактическое выполнение на GitHub-hosted Ubuntu приведено ниже.

**Исторический статус:** до CI версия и digest ещё не были зафиксированы. Итоговый кандидат, artifact и реальные результаты зафиксированы ниже.

## Фактический CI-прогон кандидата (2026-12-13)

Актуальный baseline-кандидат: commit `539803c640eb27691a1ba6b4625e7388e74080ac`, ветка `ek3-preparation`. Полный [GitHub Actions run 8](https://github.com/a-rcheee/RBPO/actions/runs/49045967065). Все шаги A-01–A-09 и evidence gate завершились успешно. Первичный artifact: [accessflow-ek3-evidence-539803c640eb27691a1ba6b4625e7388e74080ac](https://github.com/a-rcheee/RBPO/actions/runs/49045967065/artifacts/16647301430), digest `sha256:5fd075259a693b058d29b74979cfc658d056787908908b81b781c74af6b02d5c`.

Фактически выполнено: A-01 restore/build — PASS; A-02 — 12/12 тестов PASS, 0 failed, 0 skipped; A-03 Semgrep — 0 findings; A-04 Gitleaks по полной истории — 0 findings; A-05 NuGet SCA — exit 0; A-06 Docker build — exit 0, Trivy — exit 0 (в отчёте 272 CVE: 1 CRITICAL, 26 HIGH, 124 MEDIUM, 107 LOW, 16 UNKNOWN); A-07 ZAP — сохранены HTML/JSON, exit 2, 3 WARN-NEW и 0 FAIL-NEW; A-08 Syft — exit 0, SBOM содержит 425 компонентов; A-09 — все результаты опубликованы artifact. V-01–V-12 и оба отказа V-12 подтверждены TRX и независимым чтением SQLite в тестах. Run 8 — baseline; после него выполнена отдельная межпроцессная проверка и внесены исправления, для которых нужен новый CI.

Конфигурация baseline: GitHub-hosted `ubuntu-latest`, .NET SDK `8.0.x`, Docker image `mcr.microsoft.com/dotnet/aspnet:8.0` (в образе .NET/ASP.NET `8.0.34`, Debian `12.15`, non-root UID `1654`), Semgrep `1.99.0` с `p/csharp`, Gitleaks `v8.18.4`, Trivy `0.56.2`, ZAP `stable`, Syft `v1.18.1`. ZAP запускался на собственном Development контейнере с bearer JWT через replacer; токен удалялся до upload.

## Свидетельства приоритетных свойств

| ID | T / SR / D | Исходное утверждение и связь с реализацией | Проверка | Ожидаемый результат | Фактический результат / первичный артефакт |
| --- | --- | --- | --- | --- | --- |
| E-01 | T-01 / SR-01 / D-01 | Контекстная авторизация при approve; заявлена в `AccessFlow/Program.cs` | V-01: чужой куратор и заявитель | 403, неизменные статус, ReviewedBy/At, аудит | PASS; TRX V-01 в artifact run 6 |
| E-02 | T-02 / SR-01 / D-01 | Запрет самосогласования заявлен в документации | V-02: собственная заявка куратора | 403, PendingApproval, без записи о согласовании | PASS; TRX V-02 в artifact run 6 |
| E-03 | T-03 / SR-02 / D-02 | Машина состояний | V-03: редактирование Approved/Rejected/Active | 409, исходные параметры неизменны | PASS; TRX V-03 в artifact run 6 |
| E-04 | T-04 / SR-03 / D-03 | Проверка времени и статуса в validate | V-04: штатный вход и границы окна | Allow только Approved в окне; иначе Deny | PASS; TRX V-04 в artifact run 6 |
| E-05 | T-05 / SR-06 / D-01 | Проверка владения при GET | V-05: законные читатели и чужое помещение | 200 для владельца/назначенного куратора, 403 для чужого | PASS; TRX V-05 в artifact run 6 |
| E-06 | T-06 / SR-04 / D-04 | Запись аудита создания/approve и атомарность | V-06: запрет изменения аудита, сбой вставки | 403/405; запись неизменна; откат | PASS для API/исследованной точки; TRX V-06/V-12 |
| E-07 | T-07 / SR-05 / D-05 | Транзакционный контроль квоты | V-07: конкуренция за последний слот | Один 200, другой 409; квота не превышена | PASS для тестового прогона; TRX V-07 |
| E-08 | T-08 / SR-07 / D-02 | Cancel/Revoke и проверка отзыва | V-08: отмена/аннулирование и validate | Cancelled/Revoked, аудит, Deny | PASS; TRX V-08 |
| E-09 | T-01,T-02 / SR-01 / D-01 | Положительный контроль авторизации | V-09: штатное approve/reject и чужая зона | 200 для легитимного, 403 для чужого | PASS; TRX V-09 |
| E-10 | T-12 / SR-01,SR-06 / D-01 | Доверие JWT; token endpoint только Development | V-10: Production и неверная подпись | dev/token недоступен в Production, защищённые маршруты отклоняют токен | PASS; TRX V-10 |
| E-11 | T-09,T-10 / SR-03,SR-05 / D-05,D-03 | Правила помещения и валидация ввода | V-11: недопустимые интервалы | 400 и отсутствие записи | PASS; TRX V-11 |
| E-12 | T-06 / SR-04 / D-04 | Повышенный уровень: атомарность | V-12: два отказа и независимое чтение БД | Нет частично сохранённого статуса/аудита | PASS для исследованных точек; TRX V-12 и direct SQLite evidence |

Подробные условия, шаги и оракулы — [план проверок](verification.md). Для каждого фактического результата сохраняются commit, digest (если проверяется контейнер), конфигурация, UTC, команда, код завершения, обезличенные входы/выходы и снимок состояния до/после. Если проверка не выполнена, указать причину, а не `PASS`.

## Автоматизированные проверки

| ID | Класс | Предлагаемый инструмент | Объект / покрытие | Первичный результат (ожидаемый путь) | Состояние |
| --- | --- | --- | --- | --- | --- |
| A-01 | Сборка | dotnet restore/build | Исходники кандидата | `evidence/build/` | PASS, exit 0 |
| A-02 | Тестирование | dotnet test, интеграционные тесты HTTP + БД | V-01–V-12 | `evidence/tests/` | PASS, 12/12 |
| A-03 | SAST | Semgrep с правилами `p/csharp` | Серверный код | `evidence/sast/` | PASS, 0 findings |
| A-04 | Поиск секретов | Gitleaks full history | Git-история кандидата | `evidence/secrets/` | PASS, 0 findings |
| A-05 | SCA | dotnet list package --vulnerable --include-transitive | NuGet direct/transitive | `evidence/sca/` | PASS, exit 0 |
| A-06 | Сканирование образа | Docker build + Trivy | Тот же образ | `evidence/image/` | PASS exit 0; 272 CVE |
| A-07 | DAST | OWASP ZAP API Scan | Изолированный API, authenticated bearer | `evidence/dast/` | PASS evidence; 0 FAIL, 3 WARN, exit 2 |
| A-08 | SBOM | Syft, CycloneDX JSON | Тот же контейнерный образ | `evidence/sbom/` | PASS, 425 components |
| A-09 | CI | CI репозитория | A-01–A-08, публикация artifact | URL прогона и артефакт | PASS; run 6/artifact 16646273280 |

Исторический текст о планируемых инструментах сохранён только для происхождения исходного документа; фактическое использование и версии зафиксированы в artifact run 8 и в [реестре](findings-register.md). Свидетельства другого commit применимы лишь после анализа diff и повторной проверки затронутого свойства.
