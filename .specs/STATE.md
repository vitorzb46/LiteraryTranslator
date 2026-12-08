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
| AD-017 | The TM threshold is per project (`projects.tm_threshold`, 0.30–1.00, default 0.70), editable in the project `⚙` flyout and migrated additively with `EnsureColumn` | criterion 8 (S3) requires it; the column + additive migration keeps existing databases working | active | 2026-12-03 |
| AD-018 | The editor is a three-column workbench: ORIGINAL above TRADUÇÃO (not side-by-side), and the segment board replaces the separate context selector; supersedes S1-18/20/21 | user requested the workbench ("novo workbench") and asked to publish it; the board supplies chapter-wide context | active | 2026-12-01 |
| AD-019 | Autosave: async flush retries 3 attempts with 2 s backoff; the synchronous flush (`FlushOnce`, close/leave) makes one attempt and never waits on backoff | commit `c8cf674` + local fix; keeps the pending save on failure without freezing the UI | active | 2026-12-03 |
| AD-020 | Workspace chrome follows command frequency: state stays in the footer (counter, progress, save), occasional chapter commands live behind `⋯` in the chapter header (with `Ctrl+O`/`Ctrl+E`/`Ctrl+Shift+E`), and project preferences (debounce, segmentation, TM threshold) live behind `⚙` in a flyout — not in the status bar | the header overflowed at 1240px ("Próxima" clipped) and the footer mixed state with configuration; menu/status-bar placement was chosen over a global "Arquivo" menu because import/export act on the open chapter, not the app | active | 2026-12-04 |
| AD-021 | Export writes `Segment.EffectiveText` (target, or source when the target is empty), so a formatted DOCX imported and exported without editing roundtrips | S2-24; exporting an empty target produced an empty document | active | 2026-12-05 |
| AD-022 | The sentence splitter closes and reopens open inline tags at a sentence boundary | S2-3: splitting inside `<i>sim.</i>` produced unbalanced segments | active | 2026-12-05 |
| AD-023 | `<`/`>` entered as plain text (TXT import, target typing or paste) are stored as `&lt;`/`&gt;`; the toolbar is the only way to insert real tags | S2-13; the escape existed only on the DOCX path | active | 2026-12-05 |
| AD-024 | Project resource links resolve to the root owner, and creation stores that root, so chains stay flat | S1-9/11: A←B←C left C with an empty dictionary/TM | active | 2026-12-05 |
| AD-025 | The dictionary Jaro-Winkler threshold is per project (`projects.glossary_threshold`, 0.80–0.90, default 0.85), editable in the `⚙` flyout; terms of ≤3 chars still require 0.90 | criterion 3 (S3) makes it configurable; same additive migration pattern as the TM threshold | active | 2026-12-05 |
| AD-026 | Glossary terms are managed in a dedicated `GlossaryWindow` (list + form); deleting requires an inline confirmation in the same window | criteria 1/2 (S3); keeping it out of the three-column workbench preserves the reading surface | active | 2026-12-05 |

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

Atualizado: 2026-12-05.

- **UI (2026-12-04):** barra do capítulo com menu `⋯` (importar / exportar `.txt` / `.docx`, atalhos
  `Ctrl+O`, `Ctrl+E`, `Ctrl+Shift+E`) e `⚙` com as preferências do projeto (debounce, segmentação,
  threshold da TM) em flyout; rodapé só com estado (contador, barra + percentual, "Salvo", STATUS).

- Branch `master`. Commits recentes: `bd4edb5` (UI AD-020), `2001fa0`..`ddf423c` (fix pass S1/S2),
  `375e23f`..`ce0d9f2` (S2), `b93ebeb`..`7cdf757` (S1/F6), `ffa278c`..`e91cbec` (pendências S3/S6),
  `b036612` (fix 2026-12-03), `5b124b7`..`2485a53` (S1/workbench).
- **WIP:** limpo.
- **S1:** criar/gerenciar projeto, importar `.txt`/`.docx`, editar, autosave (debounce + retry + flush),
  status, progresso (com percentual), undo/redo, tema, import TMX/TBX, recursos vinculados/importados.
  S1-8/9/10/11 e F6 resolvidos; 18/20/21 superseded por AD-018. Parciais conhecidos: S1-10 lista
  projetos (não recursos), S1-41 esconde o progresso com 0 segmentos.
- **S4:** `llm_providers` + chave no Windows Credential Manager; `TranslationService` TM-first com
  MyMemory quando não há LLM; `PromptBuilder` em duas zonas com contexto adicional persistido;
  `UsageService` (custo/cache); `MyMemoryClient` com cota diária em caracteres; cliente
  OpenAI-compatível e UI de tradução (provedores, Traduzir/Reutilizar/Editar/Nova, hints e custo), com
  lock de navegação (segmento, capítulo e importação) durante a tradução e custo por sessão e por projeto.
- **Workbench + fatias S2/S3/S6:** layout `272|*|344`; tokens/tipografia/controles/ícones; barra de
  segmentos; painéis TM/dicionário/QA; B/I/U com toggle; import/export `.txt`/`.docx`; segmentação
  editável; QA do capítulo; TM com match exato normalizado e threshold por projeto; dicionário com
  **Gerenciar** (janela de termos) e threshold por projeto; importação TMX/TBX no `⋯` do editor.
- **Review:** `review-s1.md` e `review-s2.md` (2026-12-05) reprovaram S1/S2; o fix pass fechou os
  bloqueantes. Re-review: S1 **APROVADO**; S2 **APROVADO** após o B5 (`58783d5`, endurecido em
  `ab83cd3`). Os achados não bloqueantes dos dois reviews ficaram registrados.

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

## Fix pass (2026-12-05)

- **S1-B3** (`2001fa0`): `ProjectResourceRepository.GetOwner` segue a cadeia; `ProjectService` grava o
  owner raiz, então A←B←C enxerga o mesmo dicionário/TM.
- **S1-B1/B2** (`ef78828`): `ProgressLabel` de volta ao rodapé; o estado vazio mostra o erro de importação
  (e aceita `.docx`).
- **S2-B1** (`79639d3`): `.txt` importado e `<`/`>` digitados no target são escapados (`&lt;`/`&gt;`).
- **S2-B3** (`9f04a11`): o split de sentenças fecha/abre tags nas fronteiras; segmentos ficam válidos.
- **S2-B4** (`273f45a`): toggle funciona selecionando só o texto interno.
- **S2-B2** (`85d91b7`): `Segment.EffectiveText` exporta o original quando o target está vazio; roundtrip
  DOCX→DOCX sem edição preservado.
- **Cobertura** (`ddf423c`): itálico/sublinhado no DOCX; 104 testes.
- **S2-B5** (`58783d5`): `EscapingTextBox` (override de `OnTextInput` + `PastingFromClipboard`) escapa
  `<`/`>` digitados/colados; toolbar, undo/redo e TM "Usar" mantêm as tags reais.
- **Endurecimento** (`ab83cd3`): `try/catch` na colagem, entrada multi-caractere (IME) e
  `SetCurrentValue` no lugar de `Text =`.

## Próximo passo

1. MVP S1–S8 completo e aprovado; triagem dos não bloqueantes e dos itens fora do plano (RTL/CJK,
   colaboração, Anthropic/Gemini, heads Web/Android/iOS, SQLCipher, WYSIWYG).

## Build, run, test

- Build: `dotnet build .\LiteraryTranslator.slnx --no-restore -p:UseSharedCompilation=false -nodeReuse:false -maxcpucount:1`. Em `workspace-write` só passa incremental; `-t:Rebuild` falha com `MSB3883` (`\\.\pipe\LOCAL\dotnet_…`); precisa de `danger-full-access`.
- Test: `dotnet test .\tests\LiteraryTranslator.Tests\... --no-build -p:UseSharedCompilation=false`; o testhost também precisa de `danger-full-access`.
- **Testhost neste sandbox:** a suíte pode abortar em `Process.set_EnableRaisingEvents` (`Win32Exception (5): Acesso negado`), mesmo com `danger-full-access`; não é falha de teste. Ver `LESSONS.md` §1.
- Run: `dotnet run --project src/LiteraryTranslator.Desktop`; banco em `%LocalAppData%\LiteraryTranslator\library.db`.
- **Falso verde:** build incremental sem compilar retorna 0; confira com `-t:Rebuild` ou após editar um `.cs` (`LESSONS.md` §1).

## Pendências conhecidas (além de S4–S8)

Os bloqueantes de S1/S2 foram corrigidos e o re-review aprovou os dois slices (S1 e S2). Restam os
parciais S1-10 (a UI de
reuso lista projetos, não recursos) e S1-41 (com 0 segmentos o progresso não aparece), os achados não
bloqueantes dos reviews (abreviações no fim de frase, títulos em modo sentença, formatação herdada de
estilo DOCX, entidades `&lt;` no texto, export só com o ordinal) e os slices S4, S5, S7 e S8.

## S2 — sub-tasks (um commit por contexto)

- [x] **S2-1**: `InlineTags` (wrap/toggle, escape/unescape, validate, strip) e a toolbar B/I/U usa o serviço; 87 testes.
- [x] **S2-2**: importação `.docx` via Open XML (bold/italic/underline → tags; formatação não suportada descartada; escape de `<`/`>`); 90 testes.
- [x] **S2-3**: exportação `.txt` com validação de tags (bloqueia segmentos com tags não pareadas/cruzadas) e strip/unescape; 92 testes.
- [x] **S2-4**: exportação `.docx` (runs formatados a partir das tags, unescape) e roundtrip DOCX→DOCX; 94 testes.
- [x] **S2-5**: edição da segmentação do projeto (Parágrafos/Sentenças) no editor, persistida; novos capítulos usam o modo; 95 testes.
- **Review S2 (2026-12-05):** REPROVADO por B1–B4; o fix pass adicionou `79639d3`, `9f04a11`, `273f45a`,
  `85d91b7` e `ddf423c`. O re-review encontrou B5 (escape de digitação/colagem), corrigido em `58783d5`
  e endurecido em `ab83cd3`; **APROVADO**.

## S3 — sub-tasks (um commit por contexto)

- [x] **S3-1** (`8cc3d58`): `GlossaryRepository.Update`/`Delete` + teste (105).
- [x] **S3-2** (`37574ef`): `projects.glossary_threshold` (0,80–0,90, padrão 0,85),
  `ProjectSettingsService.TrySetGlossaryThreshold`, `GlossaryMatcher.Find(..., threshold)` e QA com o
  threshold do projeto, seletor no `⚙`, migração + testes (109).
- [x] **S3-3** (`bdbba4f`): `GlossaryWindow` + `GlossaryViewModel` (listar/criar/editar/excluir com
  confirmação) e **Gerenciar** no card do dicionário; testes (113).
- [x] **S3-4** (`8e4f66a`): ordenação por score e match exato acima do threshold; testes (115).
- **Review S3 (2026-12-05):** REPROVADO por B1/B2 (edição/exclusão do termo errado), B3 (sem
  importação TMX/TBX no projeto aberto) e S3-5 parcial (FTS em `source`+`target`); o fix pass adicionou
  `eb9d6bb`, `751fa30` e `0c5f02e` (118 testes).
- **Re-review S3 (2026-12-05):** **APROVADO** — B1/B2/B3/S3-5 corrigidos e sem bloqueantes. Não
  bloqueantes registrados: N13 (projeto sem capítulo esconde o `⋯`), N14 (import sem contagem), N15
  (multi-arquivo não atômico), N16 (`_pendingDelete` sobrevive a Novo/Editar; inalcançável pela UI) e
  N17 (lacunas de teste).

## S4 — sub-tasks (um commit por contexto)

- [x] **S4-1** (`5f96906`): provedores (`llm_providers`), `ICredentialStore`/`WindowsCredentialStore`
  (Meziantou), `ProviderService` com máscara/ativo; 4 testes (122).
- [x] **S4-2** (`680b433`): `TranslationService` TM-first (exato → reusa; fuzzy ≥ threshold → sugere;
  senão tradutor; offline/erro sem gravar target); 6 testes (128).
- [x] **S4-3** (`fc8c0ec`): `PromptBuilder` (prefixo estável + sufixo), `usage_records`, `UsageService`
  (custo e cache por sessão/projeto); 7 testes (135).
- [x] **S4-4** (`ba4895d`): `MyMemoryClient` (500 bytes, 5k/50k, reset à meia-noite) + `MyMemoryQuota`;
  7 testes (142).
- [x] **S4-5** (`52f0e56`): `OpenAiChatCompletionClient` (AgentFrameworkToolkit 1.28.2 + OpenAI 2.x),
  `OpenAiTranslator` e uso de tokens/cache; 151 testes.
- [x] **S4-6** (`310eb34`, `c6d1e8a`): janela de provedores (chave mascarada, offline, e-mail do
  MyMemory), Traduzir + Reutilizar/Editar/Nova tradução, hints e custo/cache; 161 testes.
- **Review S4-5/6 (2026-12-06):** REPROVADO por B1 (tradução em voo caía no segmento errado ao navegar)
  e B2 (custo de sessão não exibido); o fix pass adicionou `0e6375b` (`IsBusy` bloqueia navegação e
  comandos; uso mostra sessão e projeto) e `ffde788` (preço com parsing invariante); 165 testes.
- **Re-review S4-5/6 (2026-12-06):** B1 ainda parcial (o combo de capítulo e a importação escapavam do
  lock); o fix pass adicionou `42425b6` (capítulo/importação bloqueados; hints offline) e `44db3ad`
  (preços inválidos rejeitados); 167 testes.
- **Final re-review S4-5/6 (2026-12-06):** **APROVADO** — B1/B2, hints e preço corrigidos, sem
  bloqueantes. Não bloqueantes novos: Ctrl+O/importação durante a tradução é ignorado sem feedback, os
  botões do app bar ficam no-op, fechar a janela não cancela a chamada, falta “Traduzindo…”/cancelar,
  preço inválido vira 0, `"1.234"` ambíguo e os artefatos de teste/desktop precisam de `dotnet restore`.
- **Review S4 core (2026-12-06):** REPROVADO por B1 (cota em bytes, não caracteres), B2 (sem seleção do
  MyMemory quando não há LLM) e B3 (contexto adicional sem edição/persistência); o fix pass adicionou
  `dda9e97`, `3df9eb2` e `d6b3adf` (149 testes).
- **Re-review S4 core (2026-12-06):** **APROVADO** — B1/B2/B3 corrigidos, sem bloqueantes. Novos não
  bloqueantes: N14 (rename só de caixa perde a chave), N15 (contagem em unidades UTF-16), N16 (teste
  combinado do contexto) e N17 (S4-6 deve usar o ctor de 4 args do `TranslationService`).

## S5 — sub-tasks (um commit por contexto)

- [x] **S5-1** (`53ed9fe`): exportação TMX 1.4b (`header` + `<tu>`/`<tuv>`/`<seg>`),
  `TmRepository.GetByProject` e roundtrip com o import; 168 testes.
- [x] **S5-2** (`75cb0c1`): exportação TBX-Basic (`martif`/`termEntry`/`langSet`/`tig`/`term`) e
  roundtrip; 169 testes.
- [x] **S5-3** (`49b248d`): XML malformado reporta linha/coluna e não importa registros (parse antes de
  escrever) para TMX e TBX; 171 testes.
- [x] **S5-4** (`7f29b65`): snapshot por projeto (`project.db` + `settings.json`, WAL checkpoint) e
  backup manual + diário; 174 testes.
- [x] **S5-5** (`d2a8f4b`): `TryValidate` (`PRAGMA integrity_check`) e import como novo projeto (ids
  remapeados, original intacto); 176 testes.
- [x] **S5-6/7** (`079f728`): `.ltrproj` (zip com `project.db` + `settings.json` + TMX/TBX opcionais) e
  import com validação; 178 testes.
- [x] **S5-8** (`f85b6af`): janela de backup/migração no `⋯` (pasta configurável, backup manual,
  restaurar, exportar/importar `.ltrproj`, checkboxes TMX/TBX) e backup diário no início; 182 testes.
- **Review S5 (2026-12-07):** REPROVADO por B1 (owner encadeado C→B→A perdia dicionário/TM no
  snapshot), B2 (restore de banco multi-projeto mesclava capítulos/TM) e B3 (pasta de backup inválida
  lançava exceção); o fix pass `16def3a` corrigiu os três, com 3 testes novos (185).
- **Re-review S5 (2026-12-07):** **APROVADO** — B1/B2/B3 fechados e caminhos felizes preservados, sem
  novos bloqueantes. Não bloqueantes: N15 (backup manual/`.ltrproj` não fazem flush do editor), N16
  (`TryValidate` aceita banco multi-projeto), N17 (`catch` amplo no backup), N18 (testes cobrem
  serviços, não a VM/janela), N19 (resolução de owner fora da transação).

## S7 — sub-tasks (um commit por contexto)

- [x] **S7-1** (`703b0f9`): busca global no capítulo (case-insensitive, substring, 60 caracteres de
  contexto, original/traduzido, ordem do documento).
- [x] **S7-2** (`d1bf68c`): flyout de busca no toolbar, Enter lista ocorrências com contexto/idioma,
  clique seleciona o segmento e destaca o termo (source/target), `Ctrl+F` foca a caixa; 205 testes.
- [x] **S7-3** (`fe5f8e3`): localizar e substituir — flyout no toolbar/`Ctrl+H`, escopo original/traduzido,
  "Substituir tudo" com contagem e uma a uma com confirmação; 213 testes.
- [x] **S7-4** (`9f99147`): busca de texto na TM (source ou target, contexto até 100 caracteres, score
  decrescente, limite 50) com "Usar" no painel; 216 testes.
- [x] **S7-5** (`8a4809c`): notas por segmento — tabela, autor/data, adicionar/resolver/reabrir/excluir,
  indicador na lista e painel NOTAS no editor; 203 testes.
- [x] **S7-6** (`105e5b7`): estatísticas do capítulo (palavras/caracteres sem tags, % traduzido
  arredondado para baixo).
- [x] **S7-7/8** (`de6edc1`): export bilíngue HTML/DOCX (lado a lado/intercalado, formatação inline,
  bloqueio de tags não pareadas).
- [x] **S7-9** (`222b244`): card de estatísticas (segmentos, palavras/caracteres, % traduzido) e
  janela de export bilíngue (HTML/DOCX, lado a lado/intercalado, desabilitada com 0 segmentos);
  218 testes.
- **Review S7 (2026-12-07):** REPROVADO em S7-2 (B1/B2), S7-3 (B1/B2/B3) e S7-5 (B1); S7-1/4/6/7/8/9
  aprovados. Fix pass `05d06f8` (IsBusy + flush na busca/replace, revalidação da confirmação, UI de
  export) e `e464392` (notas no snapshot/.ltrproj); 218 → 224 testes.
- **Re-review S7 (2026-12-07):** **APROVADO** — os 6 bloqueantes fechados (busca/replace com IsBusy e
  flush, revalidação da confirmação, notas no snapshot/import) e sem novos bloqueantes. Não
  bloqueantes: NB-1 (snapshot pré-S7-5 sem `segment_notes` falha no import; app pré-1.0), NB-2 (corrida
  rara do autosave), NB-3 (`FlushNow` com retorno ignorado), NB-4 (lacunas de teste), NB-5 (import 2N
  statements), NB-6 (hints de TM/glossário após replace no original).

> S7 completo (S7-1..S7-9): busca, replace, TM, notas, estatísticas e export bilíngue, com testes;
> review REPROVADO, fix pass e re-review APROVADO.

## S8 — sub-tasks (um commit por contexto)

- [x] **S8-1** (`7c86246`): núcleo de ortografia com WeCantSpell.Hunspell 7.0.1 — dicionário por idioma
  em `Dictionaries` (`<lang>.dic/.aff`), palavras desconhecidas com posição, tags/escapes ignorados,
  “Adicionar ao dicionário” persistido em `custom-<lang>.txt`; 227 testes.
- [x] **S8-2** (`2e23573`): gramática sob demanda via LLM (botão “Gramática”, sugestões no card de
  tradução, “Verificação gramatical indisponível” offline/sem provedor); 233 testes.
- [x] **S8-3** (`7c40ef4`): atalhos `Ctrl+S` (flush), `Ctrl+Enter` (traduzir), `Ctrl+K` (QA),
  `Ctrl+F`/`Ctrl+H` (S7), `Alt+↑`/`Alt+↓` (navegar com flush).
- [x] **S8-4** (`b5d77b8`): UI de ortografia — sublinhado vermelho via `SpellCheckTextBox` (Render
  sobre o `TextPresenter`, acompanha wrap/scroll), menu de contexto com até 5 sugestões +
  “Adicionar ao dicionário” (+ recortar/copiar/colar) e aviso de dicionário ausente; 236 testes.
- **Review S8 (2026-12-07):** REPROVADO por B1 (sublinhado abaixo do template; o fundo focado do Fluent
  o escondia), B2 (sublinhado não acompanhava o scroll), B3 (gramática usava `IsOffline` cacheado), B4
  (atalhos não globais; `Ctrl+Enter`/`Alt+↑/↓` falhavam fora do target) e B5 (`SpellErrors` obsoleto
  após undo/replace). Fix pass `afc2cf6` (overlay acima do template, `LayoutUpdated` no scroll, offline
  relido, atalhos em túnel, `RefreshSpelling` no undo/replace e validação em `ReplaceWord`); 236 testes.
- **Re-review S8 (2026-12-07):** **APROVADO** — B1..B5 fechados, sem novos bloqueantes. Não bloqueantes:
  N1 (`Alt+↓` preemptado em ComboBoxes), N2 (clip da overlay não é o viewport), N3 (custo do
  `LayoutUpdated`), N4 (sem testes novos), N5 (casos duplicados no bubble/`FlushCommand` sem uso),
  N6 (`AddWord`/`ReplaceWord` silenciosos), N7 (hints offline cacheados), N8 (comentário XML), N9 (Alt
  genérico/`CanExecute` na navegação), N10 (subscription da overlay não é limpa no detach).

> S8 completo (S8-1..S8-4): ortografia Hunspell com sublinhado/menu, gramática sob demanda e
> atalhos; review REPROVADO, fix pass e re-review APROVADO. **MVP S1–S8 completo.**

## Não repetir

- `Get-Content | Set-Content` em arquivo acentuado (`LESSONS.md` §2).
- `StaticResource` dentro de `Styles/*.axaml` (`LESSONS.md` §4).
- Chrome próprio no Avalonia 12 (AD-013).
- Build incremental como evidência de verde (`LESSONS.md` §1).
