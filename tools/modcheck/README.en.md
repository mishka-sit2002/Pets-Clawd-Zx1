# Mod checks (the automatic part)

Russian version: [README.ru.md](README.ru.md)

| What | Where | Purpose |
|---|---|---|
| `modcheck` | `tools/modcheck` | A strict check of a mod folder from `pictures/`: file types, sizes, a real PNG without hidden data, `mod.json` fields, suspicious texts. Prints the **folder SHA-256**: exactly this goes into `approved.json`. |
| `mod-check.yml` | `.github/workflows` | Runs `modcheck` on every pull request that changed `mods/`. Red means an automatic rejection. |
| `code-tier/` | `tools/modcheck/code-tier` | Banned APIs for C# mods (network, processes, reflection, P/Invoke, files). CI puts this `Directory.Build.props` next to the mod itself. It is a filter, not a sandbox. |
| `verdict.py` | `tools/sandbox` | Reads the log of a mod run in the sandbox and gives a verdict: processes, network, decoys, writes outside the Clawd folder, autostart, load, own windows. Any finding means a rejection. |

Manual run:

    dotnet run --project tools/modcheck -- mods/pictures/my-mod --json report.json
    python tools/sandbox/verdict.py events.jsonl --mod-dir "C:\Users\sandbox\AppData\Local\Clawd" --decoys tools/sandbox/decoys.example.txt

Not written yet: the `events.jsonl` collector from Sysmon inside the VM and the write to `approved.json`.
