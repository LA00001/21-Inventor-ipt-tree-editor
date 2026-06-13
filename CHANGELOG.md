# Changelog

## v0.4.1 RUNFIX

- Переупакован проект в короткую структуру `src/InventorIptOrg_v0_4_1_RUNFIX`.
- Исправлена проблема запуска из Visual Studio, когда после успешной сборки не находился `.exe` из-за длинного/дублированного пути.
- Имя решения, проекта, папки и AssemblyName содержат версию `v0_4_1_RUNFIX`.
- Функциональная база не менялась: это тот же стабильный логируемый билд v0.4.0, но с безопасной структурой для запуска.


## v0.4.1 RUNFIX

- Взята только стабильная версия `BROWSER_TREE_EDIT_XYZ`.
- Добавлен токен билда: `IPT_ORGANIZER_v0.4.1_RUNFIX_2026-06-13`.
- Добавлен лог с микросекундами для методов и пользовательских окон.
- Добавлена версия в заголовок окна.
- Project/Solution/Folder переименованы в `InventorIptOrg_v0_4_1_RUNFIX`.
- Убраны кириллические имена README-файлов, чтобы не было крякозябр.

## v0.4.1 GitHub Performance README

- Added `README.md` for GitHub.
- Added detailed performance tables from `v0.4.1 RUNFIX` log analysis.
- Documented timing for:
  - `Select Frame + Add Inner/Hidden Bodies`
  - `Create feature browser folder`
  - `Apply edited name / XYZ to Inventor`
- Added `.gitignore` and `.gitattributes` for repository cleanup.
- No functional code changes were applied in this package.
