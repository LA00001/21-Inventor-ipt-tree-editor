# Inventor IPT Organizer

**Inventor IPT Organizer** — внешнее WinForms-приложение на **C# / .NET Framework** для Autodesk Inventor.

Инструмент работает не как `.dll` add-in, а как отдельное `.exe` приложение:

```text
WinForms EXE → Inventor.Application → активный .ipt / .iam документ
```

Текущий контрольный билд:

```text
Inventor IPT Organizer — v0.4.1 — RUNFIX
Build token: IPT_ORGANIZER_v0.4.0_LOGGED_STABLE_2026-06-13
```

## Основные возможности

- подключение к уже открытому Autodesk Inventor через COM;
- работа с активными `.ipt` деталями;
- интерактивный выбор тел рамкой в окне Inventor;
- поиск внутренних и скрытых тел через `RangeBox`;
- редактируемые списки тел и связанных browser nodes;
- создание папок в дереве Inventor из выбранных объектов;
- вывод дерева браузера Inventor в таблицу;
- редактирование имени и координат `X / Y / Z`;
- передача изменений обратно в Inventor;
- подробное логирование действий, пользовательских окон и времени выполнения в микросекундах.

> ⚠️ Редактирование координат `X / Y / Z` создаёт геометрические изменения в модели. Тестировать только на копии `.ipt` файла.

## Логи производительности

В билде `v0.4.1 RUNFIX` добавлен логгер. Лог содержит:

- токен версии сборки;
- вход и выход из методов;
- время выполнения в микросекундах;
- пользовательские окна `MessageBox`;
- текст окон;
- результат пользователя `OK / Cancel / Yes / No`;
- поток выполнения;
- путь к лог-файлу.

Пример расположения логов:

```text
%LOCALAPPDATA%\InventorIptOrganizer\logs\v0.4.1_RUNFIX\
```

Формат строки:

```text
timestamp | since_start_us | thread | build_token | event | member | elapsed_us | message
```

Ниже приведён разбор одного тестового лога:

```text
inventor_ipt_organizer_v0_4_0_20260613_215339_981.log
```

---

# Performance report / отчёт по производительности

## 1. Select Frame + Add Inner/Hidden Bodies

Этот шаг отвечает за интерактивное выделение рамкой в Inventor, поиск тел по `RangeBox`, добавление тел в группу и обновление списков в UI.

### Главные участки выполнения

| Участок | Строки лога | Время |
|---|---:|---:|
| Нажатие кнопки / запуск режима выбора | `13 → 20` | `1 562 896 us` = **1.563 с** |
| Окно-инструкция пользователю | `16 → 17` | `1 270 788 us` = **1.271 с** |
| Пользователь тянул рамку | `20 → 31` | `2 867 049 us` = **2.867 с** |
| Реальная обработка выбора после отпускания ЛКМ до вывода сообщения | `31 → 249` | `823 905 us` = **0.824 с** |
| Окно “Объекты добавлены в группу” | `249 → 297` | `1 316 157 us` = **1.316 с** |
| Весь `IptWindowSelectEvents_OnSelect` | `31 → 298` | `2 141 179 us` = **2.141 с** |

### Детализация внутри обработки выбора

| Метод | Кол-во | Суммарное время |
|---|---:|---:|
| `Intersects` | `72` | `189 071 us` = **0.189 с** |
| `AddBodyToGroup` | `2` | `201 195 us` = **0.201 с** |
| `AddFeaturesForBodyToGroup` | `2` | `172 196 us` = **0.172 с** |
| `RefreshIptGroupList` | `2` | `62 867 us` = **0.063 с** |
| `RefreshIptFeatureList` | `2` | `56 231 us` = **0.056 с** |

### Итог по шагу 1

Выделение рамкой работает быстро. Чистая обработка после отпускания ЛКМ занимает меньше секунды:

```text
823 905 us = 0.824 с
```

Основное время вокруг операции — это пользовательские действия и окна подтверждения. Алгоритм `RangeBox` и добавление в список работают нормально.

---

## 2. Create feature browser folder

Этот шаг отвечает за создание папки в дереве Inventor из списка связанных элементов / browser nodes.

### Главные участки выполнения

| Участок | Строки лога | Время |
|---|---:|---:|
| Весь клик `ButtonIptCreateFeatureFolder_Click` | `307 → 5366` | `37 900 255 us` = **37.900 с** |
| Весь `CreateBrowserFolderFromObjects` | `310 → 5365` | `37 862 169 us` = **37.862 с** |
| Получение `Model BrowserPane` | `311 → 320` | `708 986 us` = **0.709 с** |
| Поиск `BrowserNode` для 2 объектов | `321 → 326` | `23 227 us` = **0.023 с** |
| Создание папки + подготовка сообщения | примерно `328 → 329` | `263 687 us` = **0.264 с** |
| Окно “Папка создана” | `329 → 330` | `2 884 745 us` = **2.885 с** |
| Автообновление дерева `RefreshIptBrowserTree` | `331 → 5364` | `33 943 169 us` = **33.943 с** |

### Итог по шагу 2

Сама папка создаётся быстро. Самые важные быстрые участки:

```text
поиск BrowserNode для 2 объектов: 0.023 с
создание папки + подготовка сообщения: 0.264 с
```

Главная задержка возникает после создания папки, когда запускается полный пересчёт дерева:

```text
RefreshIptBrowserTree: 33.943 с
```

Практический вывод: создание папки работает корректно, но полный пересчёт дерева является самой тяжёлой частью этого шага.

---

## 3. Apply edited name / XYZ to Inventor

Этот шаг отвечает за применение изменений из таблицы дерева обратно в Inventor: переименование объектов и перемещение тел по координатам `X / Y / Z`.

### Главные участки выполнения

| Участок | Строки лога | Время |
|---|---:|---:|
| Весь `ButtonIptApplyBrowserTreeEdits_Click` | `5367 → 11890` | `127 338 612 us` = **127.339 с** |
| Окно подтверждения Yes/No | `5370 → 5371` | `2 178 942 us` = **2.179 с** |
| Подготовка / поиск / чтение координат до первого Move | `5371 → 5546` | `1 910 166 us` = **1.910 с** |
| Блок перемещения от первого до последнего тела | `5546 → 6499` | `20 369 998 us` = **20.370 с** |
| Сумма чистых вызовов `MoveSurfaceBodyByDatabaseVector` | `15 тел` | `6 578 064 us` = **6.578 с** |
| Обновление списка тел | `6500 → 6525` | `562 103 us` = **0.562 с** |
| Обновление списка элементов | `6526 → 6553` | `154 495 us` = **0.154 с** |
| Обновление дерева `RefreshIptBrowserTree` | `6554 → 11887` | `97 029 629 us` = **97.030 с** |
| Финальное окно “Изменения переданы” | `11888 → 11889` | `5 045 814 us` = **5.046 с** |

### Детализация обновления дерева

| Метод | Кол-во / участок | Время |
|---|---:|---:|
| `BuildBrowserTreeGridItems` | `6555 → 10576` | `96 664 133 us` = **96.664 с** |
| Главный рекурсивный `AppendBrowserTreeGridItems` | `6568 → 10575` | `96 230 039 us` = **96.230 с** |
| `TryGetNativeObjectFromBrowserNode` | `270 выходов` | сумма `4 320 260 us` = **4.320 с** |
| `GetBrowserNodeDisplayName` | `270 выходов` | сумма `11 886 174 us` = **11.886 с** |

### Итог по шагу 3

Изменения реально передаются в Inventor. В тесте было перемещено 15 тел:

```text
Перемещено тел: 15
Ошибок/пропусков: 0
```

Чистое перемещение тел заняло:

```text
6 578 064 us = 6.578 с
```

Главная задержка находится не в перемещении, а в последующем полном обновлении дерева:

```text
RefreshIptBrowserTree: 97.030 с
```

Практический вывод: функция применения изменений работает, но полный пересчёт дерева после применения является самым тяжёлым участком.

---

# Общий итог анализа

Самые тяжёлые измеренные участки:

| Операция | Тяжёлый участок | Время |
|---|---|---:|
| `Create feature browser folder` | `RefreshIptBrowserTree` после создания папки | **33.943 с** |
| `Apply edited name / XYZ to Inventor` | `RefreshIptBrowserTree` после применения изменений | **97.030 с** |
| `Apply edited name / XYZ to Inventor` | чистое перемещение 15 тел | **6.578 с** |
| `Select Frame + Add Inner/Hidden Bodies` | чистая обработка выбора после рамки | **0.824 с** |

## Инженерный вывод

Текущий билд `v0.4.1 RUNFIX` работает и даёт подробный лог. Самая ценная находка лога: операции выбора, добавления объектов, создания папки и перемещения тел сами по себе выполняются нормально. Основная стоимость времени появляется при полном обновлении дерева браузера Inventor.

Оптимизации не применены в этом GitHub-билде. Этот билд сохраняется как контрольная стабильная версия для дальнейшего сравнения.

---

# Сборка проекта

## Требования

- Windows;
- Visual Studio;
- .NET Framework 4.8;
- Autodesk Inventor;
- ссылка на `Autodesk.Inventor.Interop.dll` из установленного Inventor.

## Настройка ссылки Inventor Interop

Если ссылка сломалась после скачивания проекта:

1. Открыть проект в Visual Studio.
2. Удалить битую ссылку `Autodesk.Inventor.Interop`.
3. Добавить ссылку через `References → Add Reference → Browse`.
4. Выбрать DLL из папки Inventor, например:

```text
C:\Program Files\Autodesk\Inventor 20XX\Bin\Public Assemblies\Autodesk.Inventor.Interop.dll
```

5. Для ссылки выставить:

```text
Embed Interop Types = False
Copy Local = False
```

## GitHub upload

```bash
git init
git add .
git commit -m "v0.4.1 RUNFIX with performance README"
git branch -M main
git remote add origin https://github.com/YOUR_USERNAME/inventor-ipt-organizer.git
git push -u origin main
```






## ИСТОРИЯ
### 1 ai-operations-ui-demo.zip — простой Blazor UI
### 2 topic-knowledge-base-demo.zip — справочник тем 101–115
### 3 docx-generator-demo.zip — отдельная генерация DOCX
### 4 workflow-pipeline-demo.zip — конвейер в консольном варианте
### 5 generated-files-api-demo.zip — API для выдачи файлов
### 6 ai-document-workflow-demo.zip — главный полный MVP с UI + конвейером
### 7 ai-document-workflow-devops-lab.zip — расширенная версия MVP с DevOps-обвязкой: health-check endpoints, Docker, Jenkinsfile, GitHub Actions CI и примеры AI infrastructure lab
### 8 ai-infra-kafka-s3-vault-dropapp-lab.zip — отдельный инфраструктурный lab: ASP.NET Core API + Redpanda/Kafka-compatible broker + MinIO/S3-compatible storage + HashiCorp Vault + dropapp-style manifest
### 9 ai-document-workflow-kafka-s3-vault-lab.zip — связка логики AI Document Workflow из проекта 6 с инфраструктурой Kafka/S3/Vault
### 10 ai-document-workflow-devops-ops-lab.zip — DevOps/Ops версия под Jenkins, Ansible, Groovy, Kafka, S3, Vault, Istio, dropapp-style, ИФТ/ПСИ и production-сопровождение
### 11 ai-document-workflow-observability-support-lab.zip — observability/support версия под сопровождение ПО: Prometheus, Grafana, Alertmanager, /metrics, healthz/readyz, readiness-проверки Kafka/S3/Vault, dashboard panels, alert rules, incident snapshot и runbook для диагностики инцидентов
### 12 ai-document-workflow-postgresql-support-lab.zip — PostgreSQL/support версия под сопровождение БД: PostgreSQL 16, Adminer, SQL schema/seed scripts, диагностические SQL-запросы, JOIN/GROUP BY/CTE, индексы, VIEW, PL/pgSQL functions, document health, incident diagnostics, release health и API endpoints для проверки состояния данных
### 13 ai-document-workflow-mvp-postgresql-support-lab.zip — гибрид проекта 6 и 12: главный MVP с UI + document workflow pipeline, объединённый с PostgreSQL/support-слоем для сопровождения БД: Docker Compose, PostgreSQL 16, Adminer, SQL schema/seed scripts, индексы, VIEW, PL/pgSQL functions, diagnostic SQL queries, document health, incident diagnostics, release health, /healthz, /readyz, /metrics, Prometheus, Grafana и Alertmanager
### 14 ai-document-workflow-business-data-analytics-lab.zip — Аналитический Blazor UI lab под роль аналитика: Visual Studio solution, запуск сценария анализа городских обращений, KPI по SLA/категориям/районам, BPMN/UML, business requirements, ТЗ, API/OpenAPI, SQL, Python ETL, dashboard spec и ML data preparation.
### 15-mortgage-vba-excel-sql-dashboard-lab.v2-blazor-ui-sln.zip — Excel/VBA/SQL lab под автоматизацию ипотечной отчётности: Visual Studio solution, Blazor UI для запуска сценария, ипотечный калькулятор, импорт CSV/SQL-выгрузок, VBA-модули, расчёт платежей/PTI/LTV, dashboard, data quality checks и регулярные отчёты.
### 16-ai-document-workflow-itil-change-management-lab.v1-html-ui-sln — ITIL/ITSM Change Management lab под инженера внедрения: Visual Studio solution, HTML UI с кнопкой формирования календаря изменений, ЗНИ/RFC, оценка рисков, поиск конфликтов, CAB checklist, планы внедрения и отката, связь с incident/problem management, KPI и SQL-отчётность.
### 17-ai-document-workflow-itsm-incident-analytics-lab.v2-blazor-ui-sln — ITSM Incident Analytics lab под роль аналитика в ITSM-системе: Blazor UI для анализа технологических инцидентов, KPI по SLA/MTTR/impact/root cause, контроль качества данных ITSM, аудит мероприятий, SQL-отчётность, RCA, dashboard spec и management report.
### 18-ml-model-validation-classic-ml-llm-lab.v5-russian-ui-comments.zip — Classic ML / LLM validation DS lab: Python pandas/sklearn, baseline logistic regression, challenger gradient boosting, ROC-AUC/Gini/KS/F1, backtest по историческим периодам, PSI/drift monitoring, LLM evaluation, generated CSV reports и Blazor UI-витрина.
### 19-Inventor-external-tool-MVP — Внешнее WinForms-приложение на .NET Framework для Autodesk Inventor. Поддерживает выбор тел в IPT рамкой, поиск внутренних и скрытых тел через RangeBox, редактируемые списки тел и элементов, копирование списков в буфер обмена, а также группировку компонентов в IAM-сборках.
### 20-Inventor-ipt-organizer — Внешний WinForms-инструмент для Autodesk Inventor: выбор тел IPT рамкой, поиск внутренних/скрытых тел через RangeBox, редактируемые списки объектов и создание папок в дереве Inventor.
### 21-Inventor-ipt-tree-editor — Внешний WinForms-инструмент для Autodesk Inventor. Работает с IPT через COM: выбор тел рамкой, поиск внутренних/скрытых тел через RangeBox, создание папок в дереве Inventor, редактирование имени/XYZ, JSON-экспорт дерева модели и логирование производительности.



## License

Copyright (c) 2026 Андрей / LA00001

All rights reserved.

This repository is provided for portfolio and demonstration purposes only.
Copying, redistribution, modification, sublicensing, commercial use, or publication
of the source code is not permitted without prior written permission from the author.

---

Авторское право (c) 2026 Андрей / LA00001

Все права защищены.

Данный репозиторий предоставлен только для демонстрации в портфолио.
Копирование, распространение, изменение, сублицензирование, коммерческое использование
или публикация исходного кода не допускаются без предварительного письменного разрешения автора.
