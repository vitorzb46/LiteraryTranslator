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
| AD-017 | The TM threshold is per project (`projects.tm_threshold`, 0.30–1.00, default 0.70), editable in the TM panel and migrated additively with `EnsureColumn` | criterion 8 (S3) requires it; the column + additive migration keeps existing databases working | active | 2026-12-03 |
| AD-018 | The editor is a three-column workbench: ORIGINAL above TRADUÇÃO (not side-by-side), and the segment board replaces the separate context selector; supersedes S1-18/20/21 | user requested the workbench ("novo workbench") and asked to publish it; the board supplies chapter-wide context | active | 2026-12-01 |
| AD-019 | Autosave: async flush retries 3 attempts with 2 s backoff; the synchronous flush (`FlushOnce`, close/leave) makes one attempt and never waits on backoff | commit `c8cf674` + local fix; keeps the pending save on failure without freezing the UI | active | 2026-12-03 |
| AD-020 | Workspace chrome follows command frequency: state stays in the footer (counter, progress, save), occasional chapter commands live behind `⋯` in the chapter header (with `Ctrl+O`/`Ctrl+E`/`Ctrl+Shift+E`), and project preferences (debounce, segmentation, TM threshold) live behind `⚙` in a flyout — not in the status bar | the header overflowed at 1240px ("Próxima" clipped) and the footer mixed state with configuration; menu/status-bar placement was chosen over a global "Arquivo" menu because import/export act on the open chapter, not the app | active | 2026-12-04 |

## Regras de UI (AD-020)

- Rodapé mostra **estado**, nunca configuração: contador, progresso, "Salvo", STATUS.
- Comando que age no **capítulo** mora no cabeçalho do capítulo, atrás de `⋯`; atalho obrigatório para
  o que sai da vista.
- **Preferência do projeto** (debounce, segmentação, threshold) vive no flyout `⚙`, com legenda quando
  só vale para o futuro ("aplica-se a capítulos novos").
- Ação **contextual** (Executar QA) fica no card que mostra o resultado dela.

## References

- `.specs/DESIGN-SYSTEM.md` — tokens, available style classes and the rules a new screen must follow.
- `.specs/LESSONS.md` — solved problems and environment/Avalonia traps already paid for. Read before touching UI or running builds.
- `.specs/features/literary-translator/plan.md` — the frozen plan (EARS criteria S1–S8).
- Avalonia Build MCP (documentation search) is installed as a DSH bundle at `.dsh/bundles/avalonia-build-mcp` (git-ignored, profile `web`).

## Estado atual

Atualizado: 2026-12-04.

- **UI (2026-12-04):** barra do capítulo com menu `⋯` (importar / exportar `.txt` / `.docx`, atalhos
  `Ctrl+O`, `Ctrl+E`, `Ctrl+Shift+E`) e `⚙` com as preferências do projeto (debounce, segmentação,
  threshold da TM) em flyout; rodapé reduzido a estado; 95 testes verdes.

- Branch `master`, em dia com `origin/master`. Commits: `5b124b7` (S1), `003ec58` (fix S1),
  `2485a53` (workbench + docs), do remoto `91b33b8` (TM exato/bm25), `c8cf674` (retry do autosave),
  `7ecd657` (QA avançado), e o fix local de 2026-12-03 (residuais de TM/autosave/QA + 11 testes).
- **WIP:** limpo (nada não commitado).
- **S1 (commitado):** criar/gerenciar projeto, importar `.txt`, editar, autosave (debounce na UI + retry),
  status, progresso, undo/redo, tema, import TMX/TBX. Ressalvas: 8/9/10/11 parciais; 18/20/21 substituídos
  por AD-018; F6 (sem testes de UI) aberto.
- **Workbench + fatia S3/S6 (commitado):** layout `272|*|344`; tokens/tipografia/controles/ícones;
  barra de segmentos; painéis TM/dicionário/QA; B/I/U; import permanente; flush ao sair; debounce no rodapé;
  QA com datas/tags cruzadas/espaçamento; TM com match exato antes da FTS.
- **Review:** `review.md` julga `5b124b7` (REPROVADO). O fix pass fechou F3/F4/F5/N1/N2; F1 é parcial
  (um arquivo TMX ou TBX por criação); F2 fechado (UI de debounce); F6 aberto.

## Últimas mudanças do remoto (2026-12-03)

Três commits do usuário, sem testes novos e sem alteração em `.specs`:

- `91b33b8` **TM**: `FetchExact` (match cru `source = $source`) antes da FTS e `ORDER BY bm25` no
  `LIMIT 120`. Bom: o match cru não cai mais no limite. Resta: igualdade **normalizada** (caixa/pontuação)
  sem igualdade crua ainda depende da FTS; faltam testes com >120 candidatos e fonte de 2 chars.
- `c8cf674` **Autosave**: retry de 3 tentativas (4 execuções) com 2 s; mantém `_pendingSave` após a falha
  final. Bom: não descarta mais a escrita. Resta: `FlushNow()` (síncrono, UI) herda as esperas e pode
  **congelar a UI até ~6 s**; off-by-one (4 tentativas); `Flush_ReportsErrorWhenSaveThrows` agora leva ~6 s;
  sem teste de retry-sucesso nem de pending preservado.
- `7ecd657` **QA**: `draft` bloqueante, número com milhar normalizado, datas, pilha de tags (cruzadas),
  espaço antes/depois de pontuação. Bom: cobre S6-3/4/5/7/8. Resta: `dd/MM` vs `MM/dd` com dia≤12 dão o
  **mesmo conjunto** (troca não detectada); `[,;:!?]` seguido de dígito gera **falso positivo** em
  `1,000` e `10:30`; termo do glossário no target ainda é `Contains` (substring); sem testes.
- **Suíte não executada nesta sessão:** o testhost aborta com `Win32Exception (5) Access denied` em
  `Process.set_EnableRaisingEvents` (sandbox). Não é falha de teste; o build está limpo. Ver `LESSONS.md` §1.

### Correções locais (2026-12-03)

- **Autosave**: `FlushOnce()` (síncrono, 1 tentativa) para fechar/sair sem esperar backoff; `FlushAsync()`
  mantém retry de 3 tentativas com 2 s (injetável nos testes). Testes cobrem FlushOnce, retry-sucesso e
  pending preservado.
- **QA**: data com leitura **determinística** (`dd/MM` padrão, componente >12 desambigua, ISO quando o
  primeiro grupo tem 4 dígitos) → `01/02/2024` ≠ `02/01/2024` e `01/02/2024` = `2024-02-01`; pontuação
  `[,;:](?!\s|$|\d)` não falso-positiva em `1,000`/`10:30`; categoria `Date` separada.
- **Testes**: +11 (64 no total) para TM exato além do limite, fonte curta, datas trocadas/formatos
  equivalentes, milhar/hora, tags cruzadas, espaço antes de pontuação, rascunho e retry/flush-once.

### Pendências resolvidas (2026-12-03)

- **AD-017**: `projects.tm_threshold` (0.30–1.00, padrão 0.70) com migração `EnsureColumn` para bancos
  antigos, seletor no painel TM, `ProjectSettingsService.TrySetThreshold` e testes (67 no total).
- **B4**: `tm_units.source_normalized` + índice, migração com backfill (trigger `tm_units_au` suspenso
  durante o UPDATE), e busca exata **normalizada** antes da FTS; testes com >120 candidatos e fonte de
  2 chars (69 no total).
- **B5**: `SegmentQa.CheckChapter` agrupa o capítulo por categoria, botão **Executar QA** no painel e
  terminologia do target por **palavra inteira**; testes (72 no total).
- **S1-8/9/10/11**: `project_resources(project_id, kind, owner_project_id)`; a criação grava
  dicionário/TM vazios (owner = próprio) ou **vincula** ao projeto de origem; importação aceita
  vários arquivos TMX/TBX; repositórios resolvem o owner; testes (74 no total).
- **F6**: `EditorViewModelTests` cobre navegação com flush, transição empty→draft, QA do capítulo e
  persistência do debounce; `MainWindowViewModel(AppDatabase)` permite banco temporário e o projeto de
  testes referencia a UI sem iniciar Avalonia (79 no total).

## Próximo passo

1. Re-review do S1 com subagente novo antes de declarar S1 aceito.
2. Seguir o plano para S2, S4, S5, S7 e S8; dicionário com threshold por projeto (0.80–0.90).

## Build, run, test

- Build: `dotnet build .\LiteraryTranslator.slnx --no-restore -p:UseSharedCompilation=false -nodeReuse:false -maxcpucount:1`. Em `workspace-write` só passa incremental; `-t:Rebuild` falha com `MSB3883` (`\\.\pipe\LOCAL\dotnet_…`); precisa de `danger-full-access`.
- Test: `dotnet test .\tests\LiteraryTranslator.Tests\... --no-build -p:UseSharedCompilation=false`; o testhost também precisa de `danger-full-access`.
- **Testhost neste sandbox:** a suíte pode abortar em `Process.set_EnableRaisingEvents` (`Win32Exception (5): Acesso negado`), mesmo com `danger-full-access`; não é falha de teste. Ver `LESSONS.md` §1.
- Run: `dotnet run --project src/LiteraryTranslator.Desktop`; banco em `%LocalAppData%\LiteraryTranslator\library.db`.
- **Falso verde:** build incremental sem compilar retorna 0; confira com `-t:Rebuild` ou após editar um `.cs` (`LESSONS.md` §1).

## Pendências conhecidas (além de S2–S8)

Nenhuma pendência local: B4, B5, AD-017, AD-019, S1-8/9/10/11 e F6 foram resolvidos e testados;
S1-18/20/21 estão superseded por AD-018. Restam os slices S2, S4, S5, S7 e S8 do plano, o threshold do
dicionário por projeto (0.80–0.90) e a revisão final do S1.
| F6 | sem projeto de testes de UI | `LiteraryTranslator.Tests.csproj` |

## S2 — sub-tasks (um commit por contexto)

- [x] **S2-1**: `InlineTags` (wrap/toggle, escape/unescape, validate, strip) e a toolbar B/I/U usa o serviço; 87 testes.
- [x] **S2-2**: importação `.docx` via Open XML (bold/italic/underline → tags; formatação não suportada descartada; escape de `<`/`>`); 90 testes.
- [x] **S2-3**: exportação `.txt` com validação de tags (bloqueia segmentos com tags não pareadas/cruzadas) e strip/unescape; 92 testes.
- [x] **S2-4**: exportação `.docx` (runs formatados a partir das tags, unescape) e roundtrip DOCX→DOCX; 94 testes.
- [x] **S2-5**: edição da segmentação do projeto (Parágrafos/Sentenças) no editor, persistida; novos capítulos usam o modo; 95 testes.

## Não repetir

- `Get-Content | Set-Content` em arquivo acentuado (`LESSONS.md` §2).
- `StaticResource` dentro de `Styles/*.axaml` (`LESSONS.md` §4).
- Chrome próprio no Avalonia 12 (AD-013).
- Build incremental como evidência de verde (`LESSONS.md` §1).
