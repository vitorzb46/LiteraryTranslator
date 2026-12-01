# Project state

## Decisions

| ID | Decision | Rationale | Status | Date |
| --- | --- | --- | --- | --- |
| AD-001 | Inline formatting persisted as tags `<b>/<i>/<u>`; literal `<`/`>` escaped `&lt;`/`&gt;` | aligns with "validação de tags" and QA "tags não pareadas"; AvaloniaEdit (free) has no WYSIWYG inline | active | 2026-11-30 |
| AD-002 | Segment status enum `empty\|draft\|translated\|needs_review\|approved` | persisted; progress/QA/% translated all branch on it | active | 2026-11-30 |
| AD-003 | LLM API keys stored in Windows Credential Manager, never in SQLite | user decision; sensitive data out of the DB; DB content unencrypted | active | 2026-11-30 |
| AD-004 | TMX 1.4b + TBX v2 (martif/TBX-Basic), hand-rolled with System.Xml | no maintained .NET lib; stable external contract | active | 2026-11-30 |
| AD-005 | Project bundle `.ltrproj` = zip (SQLite DB + settings.json + optional .tmx/.tbx) | migration between machines | active | 2026-11-30 |
| AD-006 | SQLite `journal_mode=WAL; synchronous=NORMAL; busy_timeout=5000`; FTS5 `trigram` for TM candidates | autosave robustness + fast fuzzy candidate generation | active | 2026-11-30 |
| AD-007 | MVP LLM providers = OpenAI-compatible only; Anthropic/Gemini deferred | user decision ("inicialmente ... OpenAI") | active | 2026-11-30 |
| AD-008 | Collaboration / reviewer feedback round-trip deferred | user decision (future, out of MVP) | active | 2026-11-30 |
| AD-009 | TM fuzzy threshold configurable, default 0.70; dictionary Jaro-Winkler default 0.85 | user: "não use um valor fixo"; industry default 70% (Trados) | active | 2026-11-30 |
| AD-010 | UI uses a token layer, not inline values: `Resources/Tokens.axaml` (semantic brushes per theme variant + type/space/radius scale) and `Styles/{Typography,Controls}.axaml` (classes). Views reference only semantic keys | hex scattered across views broke the dark theme and made every screen drift; see `.specs/DESIGN-SYSTEM.md` | active | 2026-12-01 |
| AD-011 | Palette "paper & ink": warm canvas/surfaces, terracotta accent (`#A34E2A` light, `#DE8F63` dark), plus an override of Fluent's `SystemAccentColor*` so built-in controls share the hue | prolonged reading sessions; a cool blue-grey default felt generic for a literary tool; validated at ≥4.5:1 | active | 2026-12-01 |
| AD-012 | Icons are Lucide (ISC) geometry inlined as `StreamGeometry` in `Assets/Icons.axaml`, drawn with `<Path Classes="icon">` | no raster assets, no extra NuGet package, inherits the button foreground; emoji/glyph icons were replaced | active | 2026-12-01 |
| AD-013 | Window chrome stays the OS-native one on Avalonia 12.2; custom client-side decorations are deferred | `ExtendClientAreaChromeHints`/`NoChrome` was removed in v12 and `WindowDrawnDecorations` left unpainted frame bands (Full) or an off-window overlay (None). Evidence and the exact symptoms in `.specs/LESSONS.md` | active | 2026-12-01 |
| AD-014 | The open document's name lives in the app bar (`MainWindowViewModel.ShellTitle`); the OS title stays `LiteraryTranslator` | user request: one place for "project \| theme", no duplicated heading inside the editor | active | 2026-12-01 |
| AD-015 | The editor is a three-column workbench (segments \| work area \| TM/dictionary/QA). Selecting a row and the prev/next commands share one path that flushes the autosave before switching | the single-segment view hid the chapter and forced context switching; the board also replaces the old separate "contexto" panel | active | 2026-12-01 |
| AD-016 | TM/glossary/QA query support lives in Core (`TextSimilarity`, `GlossaryMatcher`, `SegmentQa`, `TmRepository.Search`, `GlossaryRepository.GetByProject`) and is covered by `WorkbenchQueryTests` | the panels must never show mock data; scoring rules from AD-006/AD-009 are now executable and testable | active | 2026-12-01 |
| AD-017 | The TM threshold is a constant `0.70` in `EditorViewModel` until a per-project column exists | persisting it needs a schema column plus a migration for existing databases; doing it silently would break AD-009's contract | pending | 2026-12-01 |
| AD-018 | The editor is a three-column workbench: ORIGINAL above TRADUÇÃO (not side-by-side), and the segment board replaces the separate context selector; supersedes S1-18/20/21 | user requested the workbench ("novo workbench") and asked to publish it; the board supplies chapter-wide context | active | 2026-12-01 |

## References

- `.specs/DESIGN-SYSTEM.md` — tokens, available style classes and the rules a new screen must follow.
- `.specs/LESSONS.md` — solved problems and environment/Avalonia traps already paid for. Read before touching UI or running builds.
- `.specs/features/literary-translator/plan.md` — the frozen plan (EARS criteria S1–S8).
- Avalonia Build MCP (documentation search) is installed as a DSH bundle at `.dsh/bundles/avalonia-build-mcp` (git-ignored, profile `web`).

## Estado atual

Atualizado: 2026-12-01.

- Branch `master`. Commits: `5b124b7` (S1 básico) e `003ec58` (fix pass do review S1).
- **WIP não commitado:** workbench + docs novos; `git status` é a fonte até o commit.
- **S1 (commitado):** criar/gerenciar projeto, importar `.txt`, editar, autosave (debounce na UI), status, progresso, undo/redo, tema, import TMX/TBX. Ressalvas: 8/9/10/11 parciais; 18/20/21 substituídos por AD-018; F6 (sem testes de UI) aberto.
- **Workbench (WIP → commit):** layout `272|*|344`; tokens/tipografia/controles/ícones; barra de segmentos; painéis TM/dicionário/QA; B/I/U; "Importar capítulo" permanente; flush ao sair para "Projetos"; debounce no rodapé.
- **Review:** `review.md` julga `5b124b7` (REPROVADO). O fix pass fechou F3/F4/F5/N1/N2; F1 é parcial (um arquivo TMX ou TBX por criação); F2 fechado (UI de debounce); F6 aberto.

## Próximo passo

1. Commitar o WIP (workbench + docs).
2. S3: coluna `tm_threshold` por projeto + migração (AD-017); `source_normalized` + `ORDER BY bm25` para garantir o match exato com TM grande (B4); importar dicionário **e** TM; vínculo em vez de cópia (S1-10/11).
3. S6: datas, tags cruzadas, espaçamento ao redor de pontuação e QA por capítulo (B5).
4. Re-review do S1 com subagente novo antes de declarar S1 aceito.

## Build, run, test

- Build: `dotnet build .\LiteraryTranslator.slnx --no-restore -p:UseSharedCompilation=false -nodeReuse:false -maxcpucount:1`. Em `workspace-write` só passa incremental; `-t:Rebuild` falha com `MSB3883` (`\\.\pipe\LOCAL\dotnet_…`); precisa de `danger-full-access`.
- Test: `dotnet test .\tests\LiteraryTranslator.Tests\... --no-build -p:UseSharedCompilation=false`; o testhost também precisa de `danger-full-access`.
- Run: `dotnet run --project src/LiteraryTranslator.Desktop`; banco em `%LocalAppData%\LiteraryTranslator\library.db`.
- **Falso verde:** build incremental sem compilar retorna 0; confira com `-t:Rebuild` ou após editar um `.cs` (`LESSONS.md` §1).

## Pendências conhecidas (além de S2–S8)

| Item | O que falta | Evidência |
| --- | --- | --- |
| S1-8/9/10/11 | importa um arquivo; "vazio" = ausência de linhas; reuso copia, não vincula | `NewProjectWindow.axaml`, `ProjectService.cs` |
| S1-18/20/21 | vertical + barra de segmentos (AD-018) | `EditorView.axaml`, `plan.md` |
| F6 | sem projeto de testes de UI | `LiteraryTranslator.Tests.csproj` |
| B4 (S3) | match exato pode cair fora do `LIMIT 120`/200 recentes | `TmRepository.Search` |
| B5 (S6) | QA sem datas, tags cruzadas, espaçamento de pontuação, draft | `SegmentQa.cs` |
| N5 | bolinha de status não reage a troca de tema ao vivo | `StatusToBrushConverter.cs` |
| N7 | falha de autosave não retenta | `AutosaveCoordinator.cs` |
| AD-017 | threshold da TM fixo 0.70; falta coluna + migração | `EditorViewModel.cs`, `AppDatabase.cs` |

## Não repetir

- `Get-Content | Set-Content` em arquivo acentuado (`LESSONS.md` §2).
- `StaticResource` dentro de `Styles/*.axaml` (`LESSONS.md` §4).
- Chrome próprio no Avalonia 12 (AD-013).
- Build incremental como evidência de verde (`LESSONS.md` §1).
