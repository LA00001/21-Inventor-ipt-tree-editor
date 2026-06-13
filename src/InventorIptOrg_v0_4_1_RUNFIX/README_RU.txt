Inventor IPT Organizer v0.4.1 RUNFIX

Основа: стабильная версия BROWSER_TREE_EDIT_XYZ, которую пользователь отметил как рабочую.
Другие версии НЕ применялись.

Что добавлено в этом билде:
- версия билда в заголовке окна;
- переименование solution/project/folder с версией в конце;
- AppLogger.cs;
- лог входа/выхода почти всех методов через AppLogger.Scope;
- длительность методов в микросекундах;
- build token в каждой строке лога;
- лог всех MessageBox.Show: текст, заголовок, кнопки, и результат пользователя;
- лог старта/закрытия приложения;
- лог необработанных исключений UI/AppDomain.

Где искать лог:
%LOCALAPPDATA%\InventorIptOrganizer\logs\v0.4.1_RUNFIX\

Файл лога имеет имя вида:
inventor_ipt_organizer_v0_4_0_yyyyMMdd_HHmmss_fff.log

Формат строк TSV:
timestamp	since_start_us	thread	build_token	event	member	elapsed_us	message

Важно:
- это диагностический билд;
- лог может быть большим;
- для отправки просто пришли .log файл или вставь интересный фрагмент.
