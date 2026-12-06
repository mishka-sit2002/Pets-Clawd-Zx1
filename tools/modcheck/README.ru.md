# Проверка модов (автоматическая часть)

English version: [README.en.md](README.en.md)


| Что | Где | Для чего |
|---|---|---|
| `modcheck` | `tools/modcheck` | Строгая проверка папки мода из `pictures/`: типы файлов, размеры, настоящий PNG без скрытых данных, поля `mod.json`, подозрительные тексты. Печатает **SHA-256 папки**: именно он идёт в `approved.json`. |
| `mod-check.yml` | `.github/workflows` | Запускает `modcheck` на каждом pull request, где менялись `mods/`. Красный значит автоматический отказ. |
| `code-tier/` | `tools/modcheck/code-tier` | Запрещённые API для C#-модов (сеть, процессы, рефлексия, P/Invoke, файлы). CI кладёт этот `Directory.Build.props` рядом с модом сам. Это фильтр, не песочница. |
| `verdict.py` | `tools/sandbox` | Читает журнал запуска мода в песочнице и выносит вердикт: процессы, сеть, приманки, запись вне папки Clawd, автозапуск, нагрузка, свои окна. Любая находка значит отказ. |

Запуск вручную:

    dotnet run --project tools/modcheck -- mods/pictures/my-mod --json report.json
    python tools/sandbox/verdict.py events.jsonl --mod-dir "C:\Users\sandbox\AppData\Local\Clawd" --decoys tools/sandbox/decoys.example.txt

Пока не написано: сборщик `events.jsonl` из Sysmon внутри VM и запись в `approved.json`.
