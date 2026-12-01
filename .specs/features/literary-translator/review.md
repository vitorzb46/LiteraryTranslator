# Review — LiteraryTranslator, slice S1

**Verdict: REPROVADO — S1 incompleto.** Six functional problems (criteria 8, 29, 31, 32, 40 and a
lost-write path on chapter switch) plus a test surface that does not reach the rules the slice
actually depends on. Nothing below is about S2–S8: they were not judged.

> **Histórico:** este review julga `5b124b7`. O fix pass `003ec58` fechou F3/F4/F5 e N1/N2,
> adicionou a importação TMX/TBX e testes. O estado atual e as pendências (F1 parcial, F2, F6 e as
> mudanças de layout do workbench) estão em `.specs/STATE.md`.

**Scope:** branch `master`, commit `5b124b7` (`feat(editor): project, chapter, editor and autosave
(S1, criteria 1-49)`) against the S1 acceptance criteria 1–49 of
`.specs/features/literary-translator/plan.md`, plus the request sentences S1 claims to cover.
Working tree at review time: only the plan's `**Review:**` line modified (by the lead); no source
change uncommitted.

## How this was checked

- Read `request.md` and the plan line by line, then every source, XAML and test file in the repo.
- The build and the test suite **could not be executed** in this session: the sandbox blocks the
  named pipes the compiler and testhost need, and the escalation to `danger-full-access` was
  rejected. Evidence, for the record:
  - `dotnet build …`: `MSB3883 … Access to the path '\\.\pipe\LOCAL\dotnet_…' is denied`.
  - `dotnet test … --no-build`: `Falha ao iniciar o host de teste … UnauthorizedAccessException:
    \\.\pipe\LOCAL\dotnet_… is denied`.
  So no command output is claimed green here; every test statement below comes from reading the
  test source (would-it-fail judgement), not from a run.
- The existing build output (`src/**/bin`, `tests/**/bin`; Core 08:57, tests 08:59, app 09:04, i.e.
  built from the current sources, the last of which was edited at 09:04) was started as the desktop
  app (`dotnet …/LiteraryTranslator.Desktop.dll`): the process stayed alive and responsive for 8 s
  and was stopped; it initializes without crashing.
- The SQLite file the app holds (`%LocalAppData%\LiteraryTranslator\library.db`) was read **read-only**
  (header bytes + schema text). Bytes 18/19 are `02 02`, i.e. WAL is persisted; the schema text
  contains `CREATE VIRTUAL TABLE tm_units_fts … tokenize='trigram'` and the three sync triggers.
  The file's size and timestamp were unchanged after the app run and no `-wal`/`-shm` was left.
  No throwaway copy of the database was needed: the findings are code-path findings, not states the
  data does not have, so no state beyond the existing one was produced.

## Blocking findings

### F1 — Criterion 8 is not implemented: no option to import a dictionary/TM when creating a project

Criterion 8: *"WHEN o usuário cria um projeto THEN the system SHALL apresentar a opção de importar
um dicionário e/ou uma memória de tradução."*

- `src/LiteraryTranslator/Views/NewProjectWindow.axaml:28–35` only offers
  *"Reutilizar dicionário/TM de outro projeto (opcional)"*. `NewProjectWindow.axaml.cs:26–53` builds
  `NewProjectResult` with `ReuseFromProjectId` and nothing else.
- No importer of glossary/TM exists anywhere: `GlossaryRepository` and `TmRepository` expose only
  `Create`/`Count`/`Clone` (`GlossaryRepository.cs:11–48`, `TmRepository.cs:11–47`); the only
  "Importar" in the UI is the chapter `.txt` (`EditorView.axaml:17`).
- Consequently criterion 9 (*"gerar automaticamente um dicionário vazio e/ou uma memória de
  tradução vazia vinculados ao projeto"*) has no creation step either: `ProjectService.Create`
  (`src/LiteraryTranslator.Core/Services/ProjectService.cs:23–34`) does nothing when nothing is
  reused. With no dictionary/TM entity in the schema, "empty" exists only by absence of rows — a
  defensible reading of the plan's ER model, but then "gerar" is not something the system does.
- Criteria 10/11 are only partially met: the combo lists **projects**, not dictionaries/TMs, and
  `CloneFromProject` copies both resources together (`GlossaryRepository.cs:37–48`,
  `TmRepository.cs:36–47`; test `RepositoryTests.cs:105–122`). The user cannot pick the dictionary
  or the TM separately, and a copy is not the "vincular" the criterion asks for.

Cross-slice note: the file formats for dictionary/TM import are S5 (TMX/TBX). Criterion 8 still
sits in S1's list and is not met; if S1 was meant to skip it, that is a plan correction for the
user, not something to leave silently undone.

### F2 — Criteria 31 and 32 are not implemented: the autosave debounce is not configurable

- `EditorViewModel.cs:73` always builds `new AutosaveCoordinator(project.AutoSaveDebounceMs, …)`, and
  `ProjectsViewModel.cs:46` always writes `AutosaveSettings.DefaultDebounceMs` (1500). Nothing ever
  changes `autosave_debounce_ms` afterwards: `ProjectRepository.UpdatePreferences`
  (`ProjectRepository.cs:64–73`) has no caller in `src`; `AutosaveSettings.IsValidDebounce`
  (`AutosaveSettings.cs:9–10`) is used only by a test. There is no preferences screen/command
  anywhere (grep over `src` for `Preferences`/`debounce` finds no binding).
- Therefore the user cannot set 500–2000 ms (criterion 31) and no out-of-range value can be rejected
  while keeping the previous one (criterion 32). The only "validation" is a helper nobody calls.
- `README.md:14` claims *"Autosave com debounce configurável (500–2000 ms, padrão 1500)"*; that is
  not true of the app.
- The test that exists, `AutosaveCoordinatorTests.Debounce_DefaultsAreWithinTwoSecondGuarantee`
  (`AutosaveCoordinatorTests.cs:8–16`), would pass unchanged if the app kept 1500 forever.

### F3 — Criterion 29 fails: "Salvando…" is never shown while there are unsaved changes

Criterion 29: *"WHILE houver alteração não salva the system SHALL exibir o hint visual 'Salvando…'."*

- `AutosaveCoordinator.Schedule` (`AutosaveCoordinator.cs:52–61`) marks the coordinator dirty and
  schedules the timer but does **not** raise `AutosaveState.Saving`; the state is only raised inside
  `FlushAsync` (`:79–89`), i.e. during the synchronous `UPDATE` itself. `EditorViewModel.SetSaveState`
  (`EditorViewModel.cs:370–388`) just maps those events to labels.
- User-visible effect: after the first save, the editor keeps showing **"Salvo"** for the whole
  1.5 s debounce while the newest keystrokes are unsaved, then blinks "Salvando…" for the
  microseconds of the write. The hint reports the opposite of the truth during the window the
  criterion is about.
- No test asserts the hint or the `Saving` state; `AutosaveCoordinatorTests` only asserts `Error`
  (`AutosaveCoordinatorTests.cs:86–98`).

### F4 — Criterion 40 is only half met: there is no progress bar

Criterion 40 requires *"uma barra e um percentual de progresso"*.

- `EditorView.axaml:76–79` renders `ProgressLabel` (`"Progresso: {n}%"`) only. There is no
  `ProgressBar` in any XAML (grep over `src` finds none). The percentage and the
  `ProgressCalculator.PercentTranslated` calculation exist (`ProgressCalculator.cs:8–19`).
- The floor rule itself is untested: `RepositoryTests.Progress_CountsTranslatedAndApproved`
  (`RepositoryTests.cs:89–103`) uses 2/5 = 40 %, which is the same value rounded or floored; a
  regression to `Math.Round` would not fail the suite.

### F5 — A pending save is silently dropped when the chapter changes (breaks the ≤ 2 s guarantee)

- The only flush call sites in the app are `MoveAsync` (`EditorViewModel.cs:222`) and window close
  (`MainWindow.axaml.cs:10–18`). `OnSelectedChapterChanged` (`EditorViewModel.cs:136–144`) calls
  `LoadChapter` (`:234–251`) and `ImportChapter` (`:115–132`) calls it directly — neither flushes.
- `AutosaveCoordinator.Schedule` keeps exactly **one** `_pendingSave` and overwrites it on every
  schedule (`AutosaveCoordinator.cs:52–61`); the builder's own test
  `Schedule_TwiceKeepsOnlyTheLatestSave` (`AutosaveCoordinatorTests.cs:68–84`) pins that the earlier
  closure is dropped.
- Concrete loss path: type in chapter A, switch to chapter B within the 1.5 s window, type once in
  B. `LoadChapter` replaces `_segments` with B's rows from the DB; the next keystroke calls
  `Schedule` with B's closure and **A's closure is replaced and never executed**. A's text exists
  only in the discarded in-memory list; going back to A reloads the DB text, so the edit is gone.
  Even without typing in B, switching back to A before the timer fires shows the old text and the
  later timed save then writes the new text to the DB — editor and database disagree.
- This contradicts the request's *"flush ao navegar entre segmentos"* / *"no máximo 2 segundos de
  digitação podem ser perdidos"* and the intent of criteria 25, 26, 28, 33 and 34 (chapter switch is
  navigation inside the same editor; nothing in S1 restricts "navegar" to the two arrow buttons).

### F6 — The rules S1 depends on live where no test reaches them

The plan's Shape says *"As regras que mudam um resultado — segmentação, pontuação fuzzy, status, QA,
contagens — rodam em serviços testáveis no projeto Core, não na camada de View."* The autosave
scheduling, the status transitions, the save hints, the undo wiring and the theme selection are all
in `src/LiteraryTranslator` (the UI project), and `tests/LiteraryTranslator.Tests.csproj:20–22`
references only `src/LiteraryTranslator.Core`. There is no test project for the UI and no view-model
test at all.

Consequence, criterion by criterion: 1 (pragma values), 22, 23 (that the coordinator is actually
built with 1500 ms), 24, 25, 26, 28, 29, 30, 31, 32, 37, 38, 39, 40 (floor), 42, 43, 44, 45, 46, 47,
48 and 49 have **no test that would fail if the rule were wrong**. Examples:

- `UndoStackTests` would all pass if `EditorViewModel` never called `Reset` on navigation (criterion
  45) or if autosave cleared the stack (criterion 44).
- `AutosaveCoordinatorTests` would all pass if `MoveAsync` never flushed (criterion 25) — the
  coordinator is tested in isolation.
- `TrigramSupportTests` would all pass with wrong pragmas (criterion 1); it does pin the `trigram`
  behaviour, since a `porter` tokenizer would not match `"mem"` in `"the memory palace"`.
- `README.md:42` claims the tests cover *"transições de status"*; there is no status-transition test.
  The closest thing is `RepositoryTests.cs:82–86`, which asserts a manual `UpdateTarget` round-trip.

The evaluation below marks these as "code correct, rule unpinned"; F6 is the systematic form of that
gap, not a claim that each behaviour is broken.

## Non-blocking findings

- **N1 — no way back to the "Projetos" screen.** `MainWindowViewModel.ShowProjects`
  (`MainWindowViewModel.cs:49`) has no binding and no button anywhere (grep). The project list is
  only shown at startup; opening a project is one-way until the app is restarted, so creating a
  second project in the same session is impossible. The request asks for a manager of
  "projetos > capítulos".
- **N2 — `Ctrl+Shift+Z` is not bound.** Criterion 43 writes "Ctrl+Y (ou Ctrl+Shift+Z)"; only
  `Ctrl+Y` is a `KeyBinding` (`EditorView.axaml:37`). `Ctrl+Z` and `Ctrl+Y` themselves are bound.
- **N3 — an autosave failure is not retried.** `FlushAsync` clears `_pendingSave` and `_dirty`
  *before* awaiting the save and swallows the exception (`AutosaveCoordinator.cs:63–89`), so after
  "Erro ao salvar" closing the app persists nothing for that segment. Criterion 30's literal demand
  (hint + text kept in the editor) holds; the data is still at risk.
- **N4 — door 1 literal shape differs.** The plan's Landing row says
  `CREATE VIRTUAL TABLE tm_units USING fts5(source, target, tokenize='trigram')`; the code creates an
  external-content table `tm_units_fts` over `tm_units`, with the three sync triggers
  (`AppDatabase.cs:103–129`). This is a better design and functionally equivalent, but it is a
  departure from the recorded one-way door; if it stays, it belongs in `.specs/STATE.md`.
- **N5 — dead schema/column for the theme.** `projects.theme` is written (`ProjectRepository.cs:20–30`)
  and read into `Project.Theme`, but nothing ever uses it; the theme actually persists in
  `app_settings` (`MainWindowViewModel.cs:53–76`). `UpdatePreferences` is the only writer that would
  keep them in sync and is unused.
- **N6 — chapter import is not transactional.** `ChapterImportService.Import` creates the chapter and
  then the segments in two separate calls (`ChapterImportService.cs:17–41`). A failure between them
  leaves a chapter with 0 segments (which then shows 0 % progress, criterion 41).
- **N7 — AvaloniaEdit is referenced but unused.** `LiteraryTranslator.csproj:15` adds
  `Avalonia.AvaloniaEdit 12.0.0`; the editor is a plain `TextBox` (`EditorView.axaml:25–39`). The plan's
  Shape says "reusa AvaloniaEdit"; `README.md:58` defers it to S2. Not an S1 criterion, but the
  dependency is currently dead weight.
- **N8 — reuse copies, cannot reuse only one resource.** See F1 (criteria 10/11).
- **N9 — README overclaims.** Besides `README.md:14` (F2) and `:42` (F6), `:19` explains a debounce
  upper bound of 2000 ms which no UI exposes.

## Criteria 1–49: implementation and test

Legend: **OK** = implemented and correct by reading; **OK*** = implemented but no test pins it;
**PARTIAL** = implemented with a gap; **FAIL** = criterion not met.

| # | Criterion (short) | Implementation | Test that would fail if wrong | Verdict |
| --- | --- | --- | --- | --- |
| 1 | WAL / synchronous=NORMAL / busy_timeout=5000 | `AppDatabase.cs:39–52`; WAL verified in the file header | none (no pragma assertion) | OK* |
| 2 | "Projetos" screen lists persisted projects by name | `ProjectsView.axaml:6–27`; `ProjectsViewModel.Reload` | none (UI) | OK* |
| 3 | Reopen keeps projects, chapters, segments, texts, statuses | repositories read from DB; `EditorViewModel.ReloadChapters` | `RepositoryTests.CreateProject_PersistsAcrossReopen` (projects only); segments by new connection in `Segments_AreStored…` | OK |
| 4 | New-project window: name, src, tgt, segmentation, optional context | `NewProjectWindow.axaml:10–26` | none (UI) | OK* |
| 5 | Empty name → "O nome do projeto é obrigatório", no project | `NewProjectWindow.axaml.cs:28–34` (exact string) | none (UI) | OK* |
| 6 | Empty fixed context allowed | `NewProjectWindow.axaml.cs:46–52`; column default `''` | none | OK* |
| 7 | Create adds to the list | `ProjectsViewModel.cs:35–52` | `RepositoryTests` project create/list | OK |
| 8 | Option to import a dictionary/TM on create | none | none | **FAIL** |
| 9 | Auto-create empty dictionary/TM when none added | only by convention (no resource row) | `ReuseResources…` only covers the copy path; nothing covers "no reuse" | PARTIAL |
| 10 | List other projects' dictionaries/TMs for selection | project list in one combo (`NewProjectWindow.axaml.cs:20–24`) | none | PARTIAL |
| 11 | Link the selected resource to the new project | copy via `CloneFromProject` | `ReuseResources_CopiesDictionaryAndTranslationMemory` | PARTIAL (copy, not link; both-or-nothing) |
| 12 | Import `.txt` → read and open Editor segmented | `EditorView.axaml.cs:13–56`, `EditorViewModel.ImportChapter` | none for the UI hop | OK* |
| 13 | Chapter linked to project; segments persisted | `ChapterImportService.cs:17–41` | `ChapterImport_CreatesSegmentPerParagraph` | OK |
| 14 | 0 bytes / whitespace → error, no chapter | `DocumentImporter.cs:29–35`; UI returns before importing | `ReadTxt_EmptyFileFails` | OK |
| 15 | 1 paragraph → 1 segment | `Segmenter.cs:25–36` | `Paragraphs_SingleParagraphStaysOne` (weak alone, covered by 17's test) | OK |
| 16 | Blank line → 1 segment per paragraph | `Segmenter.cs:13`, `:25–36` | `Paragraphs_SplitsOnBlankLines` (count + exact text) | OK |
| 17 | Single line break stays 1 segment | same regex; only blank-line breaks split | `Paragraphs_SingleSoftBreakStaysOne` (exact `"Linha 1\nLinha 2"`) | OK |
| 18 | Source and target side by side | `EditorView.axaml:21–42` | none (UI) | OK* |
| 19 | Source read-only | `EditorView.axaml:25` `IsReadOnly="True"` | none | OK* |
| 20 | Context selector "Original" | `EditorViewModel.UpdateContext` + `EditorView.axaml:44–61` | none | OK* |
| 21 | Context selector "Traduzido" | same | none | OK* |
| 22 | Typing updates the segment on screen and schedules | `EditorViewModel.cs:146–170` | none | OK* |
| 23 | Schedule with 1500 ms debounce | `AutosaveCoordinator` built with the project value (1500 default) | only the constants test; the applied value is not asserted | PARTIAL |
| 24 | Debounce expires → write + "Salvo" | `EditorViewModel.cs:370–388`; coordinator saves | coordinator save: `Debounce_TimerFiresTheSave`; the label: none | OK* |
| 25 | Prev/next → flush, then show the next | `MoveAsync` (`EditorViewModel.cs:215–232`) | `Flush_WritesPendingSaveImmediately` (coordinator only) | OK* |
| 26 | Flush on segment navigation and close (LLM part n/a) | `MoveAsync` + `MainWindow.axaml.cs:10–18` | none | OK* (LLM trigger doesn't exist) |
| 27 | Write before LLM call | no translation action exists in S1 | — | n/a (S4) |
| 28 | Final flush of all pending segments on close | single-slot coordinator + close flush | none | PARTIAL (see F5) |
| 29 | "Salvando…" while unsaved | not raised while dirty | none | **FAIL** |
| 30 | Error hint + keep text | `FlushAsync` raises Error; VM keeps text | `Flush_ReportsErrorWhenSaveThrows` (state only) | OK* (see N3) |
| 31 | Debounce configurable 500–2000 in preferences | none | none | **FAIL** |
| 32 | Out-of-range debounce rejected | helper only, no caller | `Debounce_DefaultsAreWithinTwoSecondGuarantee` (bounds of the helper, not of the app) | **FAIL** |
| 33 | Kill → recover persisted, lose ≤ 2 s | WAL+NORMAL, 1500 ms default | none | PARTIAL (F5 hole) |
| 34 | A navigated-away segment is persisted | flush on arrow navigation | none | PARTIAL (F5 hole) |
| 35 | Status ∈ `empty\|draft\|translated\|needs_review\|approved` | enum + `ToStorage`/`FromStorage` (`SegmentStatus.cs`) | round-trip only for `draft` | OK* |
| 36 | Import creates segments `empty` | `ChapterImportService.cs:28–37` | `ChapterImport_CreatesSegmentPerParagraph` asserts `Empty` | OK |
| 37 | Empty → `draft` on typing | `EditorViewModel.cs:156–163` | none | OK* |
| 38 | Clearing → `empty` | `EditorViewModel.cs:156–159` | none | OK* |
| 39 | Status control persists the new status | `EditorViewModel.cs:172–183` → `UpdateTarget` | storage path: `Segments_AreStoredOrderedAndUpdateTarget`; the VM control: none | OK* |
| 40 | Progress bar + floored % | percentage yes, **bar no**; `ProgressCalculator.cs` floors | `Progress_CountsTranslatedAndApproved` (rounding not distinguished) | **FAIL** |
| 41 | 0 segments → 0 % | `ProgressCalculator.cs:10–13` | `Progress_CountsTranslatedAndApproved` second assert | OK |
| 42 | Ctrl+Z undoes the last edit | `EditorView.axaml:36`, `UndoStack` | `UndoAndRedo_RestorePreviousText` (stack only) | OK* |
| 43 | Ctrl+Y / Ctrl+Shift+Z redoes | `EditorView.axaml:37` (Ctrl+Y only) | `UndoAndRedo…` (stack only) | OK* (see N2) |
| 44 | Autosave writes only the current segment, keeps undo | `ScheduleSave` captures one id; `_undo` untouched | none | OK* |
| 45 | Navigation resets undo | `LoadCurrent` → `_undo.Reset` | `Reset_ClearsHistory` (stack only) | OK* |
| 46 | Dark theme applies to the whole UI | `ThemeService` sets `RequestedThemeVariant` | none | OK* |
| 47 | Light theme applies | same | none | OK* |
| 48 | Never chosen → system theme | `ThemeVariant.Default` | none | OK* |
| 49 | Theme persisted and reapplied | `app_settings` (`MainWindowViewModel.cs:53–76`) | none | OK* |

## Answering the request sentence by sentence (S1 sentences only)

| Request sentence (S1) | Verdict |
| --- | --- |
| "Persistência de dados" | Met (SQLite; WAL verified). |
| Editor origem > destino with context below, original or translated, user's choice | Met (`EditorView.axaml`). Snippets are ±3 neighbouring segments, not full paragraphs; acceptable. |
| Text split into paragraphs or sentences, user's choice | Met (project setting; paragraphs default; sentence splitter exists and is S2-tested). |
| Manager of "projects > chapters" | Mostly: project list + chapters combo + import, but no return to the project list (N1). |
| Autosave to avoid lost work with a light visual hint | Debounce+flush exist; the dirty-state hint is wrong (F3) and a chapter switch can lose the edit (F5). |
| Navigation between paragraphs/sentences with autosave if there is a translation | Arrow navigation flushes before moving (criterion 25); chapter navigation does not (F5). |
| Autosave: debounce 1–2 s **configurable in preferences** + flush on nav/close + flush before LLM; centralised `AutosaveCoordinator`; correct SQLite pragmas; ≤2 s loss and no inconsistent navigated segment | Coordinator, pragmas, flush on arrows and close: met. Configurable: missing (F2). Flush before LLM: no LLM in S1. ≤2 s / consistency: broken on chapter switch (F5). |
| Project manager: create project + import chapter → paragraphs default → Editor opens | Met. |
| Project manager: existing project can import a dictionary/TM; if not, new empty ones are generated in the project | Import option missing (F1); empty resource not really created (F1/9). |
| Project manager: new project can take a dictionary/TM from another project | Partial (project list, copies both, no separate choice) (F1/10/11). |
| Project manager: creation window with configurable options + optional fixed context | Met. |
| Status and progress | Status met; progress bar missing (F4). |
| Undo/redo coexisting with autosave (stack in memory, autosave overwrites only the current row) | Met in code (`UndoStack`, `ScheduleSave`); untested wiring (F6). |
| Light and dark theme | Met (toggle, persistence, system default); untested (F6). |

Sentences about dictionary suggestions, TM two-stage, thresholds, LLM cache/prompt, MyMemory, QA,
notes, search, statistics, bilingual export, spelling and shortcuts belong to S2–S8 and were not
judged.

## Environment note

The build and test commands from the task could not be run here (named-pipe denial, escalation
rejected). The app was started from the committed build output and initialised fine; the database was
inspected read-only. GUI interactions (Ctrl+Z/Ctrl+Y, ComboBox selection, theme toggling) were
verified by reading the XAML/view-model wiring, not by driving the window — an agent cannot
screenshot or type into the GUI here. Any statement in this review about a test "passing" is a
reading of the test source, not a recorded run — the distinction matters for F6 in particular.
