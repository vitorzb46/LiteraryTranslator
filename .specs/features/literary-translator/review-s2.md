# Review — LiteraryTranslator, slice S2

**VEREDITO: REPROVADO.**

Scope: `master` at `ce0d9f2` (S2 commits `375e23f`, `107eb41`, `b859963`, `73478ff`, `ce0d9f2`) plus
the uncommitted working tree (8 files: the AD-020 chapter-header `⋯`/`⚙` UI, its two style/icon
files, and four docs). The uncommitted UI is treated as the current state; it moves the import/
export and segmentation commands but does not change any S2 rule below.

The service layer is mostly clean and the unit tests are real: `InlineTags` has a proper stack
validator, `DocxImporter`/`DocxExporter` share one tag vocabulary, and both exporters validate
before writing. But four criteria are not met as written, or fail for the DOCX+sentence combination
S2 introduces: **S2-13** (literal `<`/`>` are escaped on the DOCX path only), **S2-17** (toggle only
when the selection itself contains the tags), **S2-24** (the user-level DOCX→DOCX roundtrip exports
an empty target) and **S2-3** (sentence mode cuts inside inline tags and produces invalid segments).
No test exercises the failing path of S2-13, S2-17 or S2-24, so the suite stays green with all three
defects.

## 1. VEREDITO

**REPROVADO — S2 incompleto.** The committed slice implements the happy paths and the tag algebra,
but the user-level flows the criteria describe are not all reachable: TXT import and the target
editor both store literal angle brackets raw, the sentence splitter is not tag-aware, and “import a
formatted DOCX and export it without editing” cannot preserve anything because the imported text is
stored as `Source` and the exporters serialize `Target`. The uncommitted AD-020 UI is orthogonal to
these defects; its only S2-relevant change is relocating the segmentation selector to the `⚙` flyout.

## 2. S2 criteria against code and tests

| # | Criterion (short) | Status | Evidence |
| --- | --- | --- | --- |
| 1 | Create/edit a project offers Parágrafos (default) / Sentenças | atendido | `NewProjectWindow.axaml:19-23`, `NewProjectWindow.axaml.cs:71-73` (index 0 = Parágrafos); edit in `EditorView.axaml:105-118` → `EditorViewModel.cs:273-282` → `ProjectRepository.cs:76-84`; `EditorViewModelTests.cs:80-89`. Ressalva: the `⚙` flyout only exists while a chapter is open (N7). |
| 2 | Paragraphs mode → 1 segment per paragraph | atendido | `Segmenter.cs:25-36`; `SegmenterTests.cs:9-40`; `EditorViewModelTests.cs:34-42` (2 paragraphs → 2 rows). |
| 3 | Sentences mode → 1 segment per sentence | parcial | `Segmenter.cs:38-83`; `SegmenterTests.cs:42-86` for plain text. For tagged text it splits inside tags (B3): the splitter never looks at `<...>`; `DocxImporter.cs:71-88` puts the tags into the same string. |
| 4 | “A primeira frase. A segunda frase.” → 2 | atendido | `SegmenterTests.cs:42-50`. |
| 5 | “Sr.” stays inside the sentence | atendido | `Segmenter.cs:15-20, 106-108`; `SegmenterTests.cs:52-60`. |
| 6 | “3.14” is not a boundary | atendido | `Segmenter.cs:99-104`; `SegmenterTests.cs:62-68`. |
| 7 | `?`/`!` end a sentence | atendido | `Segmenter.cs:53-59`; `SegmenterTests.cs:70-77` (the test's single-sentence input would also pass if `?` were ignored — see N2). |
| 8 | Text with no final punctuation → 1 segment | atendido | `Segmenter.cs:76-80`; `SegmenterTests.cs:79-86`. |
| 9 | DOCX → text per paragraph, bold/italic/underline → tags | atendido | `DocxImporter.cs:31-47, 54-91`; `DocxImporterTests.cs:11-30` (bold only; italic/underline code is symmetric but untested — N2). |
| 10 | Bold run “casa” → `<b>casa</b>` | atendido | `DocxImporter.cs:71-88`; `DocxImporterTests.cs:11-30`. |
| 11 | Unsupported formatting discarded, text kept | atendido | `DocxImporter.cs:66-85` only reads B/I/U; `DocxImporterTests.cs:32-48` (strike). |
| 12 | TXT import is plain text (no formatting) | parcial | `DocumentImporter.cs:23-46` returns the file verbatim. It does not *apply* formatting, but it also does not escape, so `<b>` in a TXT becomes a real tag for every later consumer (B1). `DocumentImporterTests.cs:8-24` asserts only the returned string. |
| 13 | Literal `<`/`>` stored as `&lt;`/`&gt;` | **não** | Only `DocxImporter.cs:65` calls `InlineTags.Escape`. TXT import (`DocumentImporter.cs:40-45`) and target typing (`EditorViewModel.cs:254-262`, `SegmentRepository.cs:81-91`) store the characters raw. No test (B1). |
| 14 | Bold wraps selection in `<b>…</b>` | atendido | `InlineTags.cs:24-45`; `EditorView.axaml.cs:39-58`; `InlineTagsTests.cs:8-15`. |
| 15 | Italic wraps in `<i>…</i>` | atendido | Same generic code (`EditorView.axaml.cs:41`, `InlineTags.cs:25-45`); no per-tag test but the tag argument is data. |
| 16 | Underline wraps in `<u>…</u>` | atendido | Same (`EditorView.axaml.cs:43`). |
| 17 | Clicking Bold on a bold trecho removes the tags (toggle) | parcial | `InlineTags.cs:34-45` only unwraps when the selection begins with `<b>` and ends with `</b>`; the natural text-only selection double-wraps (B4). The test `InlineTagsTests.cs:17-24` selects the tags too. |
| 18 | Export offers `.txt` and `.docx` | atendido | `EditorView.axaml:73-86`; handlers `EditorView.axaml.cs:105-169`. |
| 19 | Export validates pairing and nesting | atendido | `InlineTags.cs:55-112`; `InlineTagsTests.cs:34-45`; both exporters call `IsValid` (`TxtExporter.cs:20-23`, `DocxExporter.cs:16-19`). |
| 20 | Unpaired tag → block export and list the segment | atendido | `TxtExporter.cs:20-28` / `DocxExporter.cs:16-24` return “Tags não pareadas ou cruzadas nos segmentos: N.”; `EditorView.axaml.cs:134-135` shows it in `ErrorMessage` (`EditorView.axaml:236-237`); `ExporterTests.cs:56-93`. |
| 21 | All tags valid → export allowed | atendido | `ExporterTests.cs:9-54`; no early return when valid. |
| 22 | TXT export strips tags, unescapes `&lt;`/`&gt;` | atendido | `TxtExporter.cs:30-34` → `InlineTags.cs:180-206`; `ExporterTests.cs:9-32`. |
| 23 | DOCX export applies B/I/U and unescapes | atendido | `DocxExporter.cs:33-65` → `InlineTags.cs:117-177`; `ExporterTests.cs:34-54` (bold only; italic/underline untested). |
| 24 | DOCX import → export without editing preserves formatting | parcial | Service pair works (`ExporterTests.cs:34-54`), but that test sets `Target` by hand. The app puts imported text in `Source` (`ChapterImportService.cs:28-37`) and exports `Target` (`EditorViewModel.cs:210-212`, `DocxExporter.cs:33-65`), so the actual import→export flow is empty (B2). |
| 25 | DocumentFormat.OpenXml 3.5 | atendido | `LiteraryTranslator.Core.csproj:11` — `3.5.1` (the 3.5 line). |

## 3. Blocking findings

### B1 — Literal `<`/`>` are not escaped outside the DOCX importer (S2-13, also S2-12)

**Symptom.** The one-way rule of AD-001 (“literal `<`/`>` escaped `&lt;`/`&gt;`”) is enforced only
when reading a DOCX. A `.txt` is stored verbatim, and whatever the user types in TRADUÇÃO is stored
verbatim. A literal `<b>` in user text therefore becomes a real formatting tag: export is blocked by
the validator, and text that merely looks like a tag can never be exported as text without the user
typing the entity by hand. `InlineTags.Validate("1 < 2")` also passes because there is no closing
`>` (the parser breaks at `IndexOf('>') < 0`), so the missing escaping is invisible to validation in
the simplest case.

**Repro.**
- Core: `DocumentImporter.ReadTxt` on a file containing `1 < 2 > 0` returns exactly `1 < 2 > 0`;
  `ChapterImportService.Import` writes that to `segments.source` (`SegmentRepository.cs:31-42`), with
  no `InlineTags.Escape` call anywhere in the path.
- UI: open a chapter, type `a <b> c` in TRADUÇÃO, choose Exportar como `.txt`. The export is blocked
  with “Tags não pareadas ou cruzadas nos segmentos: …” although the user wrote literal text.

**Evidence.** `DocumentImporter.cs:40-45`; `ChapterImportService.cs:28-37`; `EditorViewModel.cs:254-262`;
`SegmentRepository.cs:81-91`; the only escape call is `DocxImporter.cs:65` (grep: no other
`InlineTags.Escape` caller). No test asserts escaping on TXT or on target input.

**Criterion.** S2-13 (`não`); it also makes S2-12's “texto puro” untrue for TXT containing markup
characters.

### B2 — The DOCX→DOCX roundtrip of the real flow exports an empty document (S2-24)

**Symptom.** `DocxImporter` returns the formatted text; `ChapterImportService` stores it as
`Segment.Source` and leaves `Target` empty. Both exporters serialize `Segment.Target`. So importing a
formatted `.docx` and exporting `.docx` “sem editar” produces paragraphs with no text (and therefore
no formatting). Even after translating, the imported formatting is not carried into the target; the
translator must re-apply B/I/U manually.

**Repro.** Create a project (Parágrafos), import a `.docx` whose only paragraph is bold `casa`,
export as `.docx` without typing. Open the result: `word/document.xml` contains a paragraph with no
runs/text; `<b>casa</b>` never reaches the output.

**Evidence.** `EditorView.axaml.cs:94-102` → `EditorViewModel.cs:185-203`; `ChapterImportService.cs:28-37`
(`Target = string.Empty`); `EditorViewModel.cs:210-212`; `DocxExporter.cs:33-65` (reads `Target`).
The roundtrip test `ExporterTests.cs:34-54` constructs `Target = "Olá <b>mundo</b>…"` directly and
never goes through `ChapterImportService`/`EditorViewModel`.

**Criterion.** S2-24 (`parcial`). The service pair is correct; the user-level scenario is not.
Product question this raises: should export fall back to `Source` when `Target` is empty, or should
the imported formatting be copied into the target? Either way the current state cannot satisfy the
criterion.

### B3 — Sentence mode splits inside inline tags and produces unbalanced segments (S2-3; breaks S2-19/20)

**Symptom.** `SplitSentences` scans raw characters. A sentence-final period that lives inside a
formatted run is followed by `<`, and `IsSentenceBoundary` accepts it. The split lands between the
period and the closing tag, so the tag opens in one segment and closes in the next. Export then
blocks (correctly) and the user cannot fix it without manually deleting/duplicating tags.

**Repro.**
- Core: `Segmenter.Split("Ela disse <i>sim.</i> Depois saiu.", SegmentationMode.Sentences)`
  returns (by inspection of `Segmenter.cs:50-109`) `["Ela disse <i>sim.", "</i> Depois saiu."]`;
  `InlineTags.IsValid` is false for both.
- UI: create a project with Segments = Sentenças, import a `.docx` whose paragraph is
  `Ela disse ` normal + `sim.` italic + ` Depois saiu.` normal. The segment board shows the two
  broken rows above; Exportar `.txt`/`.docx` is blocked with unpaired tags.
- A wholly italic paragraph is worse: `<i>Frase um. Frase dois.</i>` yields three segments, the last
  one just `</i>`.

**Evidence.** `Segmenter.cs:50-83` (character loop) and `:85-109` (`IsSentenceBoundary` sees only a
`.`, not the surrounding tag); `DocxImporter.cs:71-88` (tags are inserted into the same string);
`ChapterImportService.cs:19` (the segmenter runs after the tags exist). `SegmenterTests.cs` has no
tagged input; `DocxImporterTests.cs` never runs the segmenter.

**Criterion.** S2-3 (`parcial`); it also makes S2-9/10 unusable in sentence mode for the formatted
DOCX the slice is about, and it is the direct cause of S2-19/20 blocking a legitimate chapter.

### B4 — Toggle only works when the selection itself contains the tags (S2-17)

**Symptom.** Selecting the visible word “mundo” inside `<b>mundo</b>` and clicking Negrito produces
`<b><b>mundo</b></b>` (still valid, still bold) instead of removing the pair. The unwrap branch
requires `selected.StartsWith("<b>") && selected.EndsWith("</b>")`.

**Repro.** Target text `<b>mundo</b>`; select only `mundo` (not `<b>`/`</b>`); click Negrito. The
text becomes `<b><b>mundo</b></b>`; repeat to grow the nesting.

**Evidence.** `InlineTags.cs:34-45`; `EditorView.axaml.cs:52-57` uses `TargetBox.SelectionStart` and
`SelectionEnd`; `InlineTagsTests.cs:17-24` selects positions 2..10 of `a <i>b</i> c`, i.e. the tags
are inside the selection, so the natural case is untested.

**Criterion.** S2-17 (`parcial`). Selecting the whole tagged span still toggles correctly, so this is
a boundary-of-selection defect, not a broken validator.

## 4. Non-blocking findings

- **N1 — Abbreviations at sentence end swallow the next sentence.** `etc.`, `Dr.`, `Sr.` are never
  boundaries (`Segmenter.cs:106-108`), so `Comprou pão, etc. Depois saiu.` is one segment. S2-5 only
  requires the `Sr. Silva` case, but a literary text will hit this.
- **N2 — Test gaps in the S2 surface.** No italic/underline case in `DocxImporterTests` (only bold and
  strike), no italic/underline or combined run in `ExporterTests`, no multi-paragraph DOCX test, no
  section combining tags and sentence segmentation (B3), no TXT escaping test (B1), no end-to-end
  import→export test (B2), and no test of the `Toggle` path with a text-only selection (B4).
  `SegmenterTests.Sentences_QuestionExclamationEndOneSentence` cannot fail if `?` is not treated as a
  terminator, because the whole input is one sentence anyway.
- **N3 — Sentence mode merges paragraphs/headings without final punctuation.** `SplitSentences`
  ignores newlines (`Segmenter.cs:45`), so `Capítulo 1\n\nEra uma vez.` is one segment. A DOCX
  heading in sentence mode loses its separation; not in the criteria, but it is the common literary
  case.
- **N4 — DOCX formatting inherited from styles is ignored.** `DocxImporter.cs:66-69` reads only
  `RunProperties.Bold/Italic/Underline`. Emphasis applied through a character style (or paragraph
  style) is invisible. Direct run formatting (the tested path) works.
- **N5 — Entity-like text is not roundtrip-safe.** `InlineTags.Unescape` turns any `&lt;`/`&gt;`
  sequence into `<`/`>`, so a DOCX run whose literal text is `&lt;` comes back as `<` on export.
  AD-001 only defines `<`/`>`, so this is an edge of the chosen encoding.
- **N6 — The empty state still says only `.txt`.** `EditorView.axaml:367` tells the user to import a
  `.txt`, while `OnImportClick` accepts `.txt` and `.docx`.
- **N7 — Segmentation cannot be edited for a project with no chapters.** The whole work area,
  including the `⚙` button, is `IsVisible="{Binding HasSegments}"` (`EditorView.axaml:57`), so an
  existing project with zero chapters can only be changed through the creation dialog. Creation does
  offer the option, so S2-1 still holds.
- **N8 — Export errors list only segment ordinals.** S2-20 asks for the segment, and the message
  does that (`TxtExporter.cs:27`), but not the tag or position that `InlineTags.Validate` already
  computes. Low value, but cheap to surface.
- **N9 — Stale code comment.** `EditorViewModel.cs:18` says the per-project TM threshold “needs a
  schema column and is still pending”, while AD-017 and lines 111/284-299 implement it.
- **N10 — Shortcut discoverability.** `Ctrl+O`/`Ctrl+E`/`Ctrl+Shift+E` only work while the editor
  view has keyboard focus (`EditorView.axaml.cs:15-37`); the `MenuItem.InputGesture` is display-only.
  Not an S2 criterion, but the “shortcut for what leaves the view” rule is only true inside the view.

## 5. What I verified

- **Git.** `HEAD = ce0d9f2`; `git status --porcelain` shows 8 modified files:
  `.specs/DESIGN-SYSTEM.md`, `.specs/LESSONS.md`, `.specs/STATE.md`, `README.md`,
  `Assets/Icons.axaml`, `Styles/Controls.axaml`, `Views/EditorView.axaml`,
  `Views/EditorView.axaml.cs`. The S2 commits are `375e23f` (InlineTags), `107eb41` (TXT export),
  `b859963` (DOCX import), `73478ff` (DOCX export), `ce0d9f2` (segmentation editing). I read the full
  `git diff` of the uncommitted UI and docs.
- **Build.** Ran the prescribed command exactly:
  `dotnet build "LiteraryTranslator.slnx" --no-restore -p:UseSharedCompilation=false -nodeReuse:false -maxcpucount:1 -v:m`
  → exit 0, “0 Aviso(s) / 0 Erro(s)”, 2.62 s, all four projects listed. This was an **incremental
  no-op**: `LiteraryTranslator.dll` is 2026-12-04 09:46:30 and `LiteraryTranslator.Tests.dll`
  09:46:35, newer than the newest source (`EditorView.axaml`, 09:44:09), so the current tree had
  already been compiled and my invocation did not recompile. I did not run `-t:Rebuild`: STATE.md:117
  documents MSB3883 under `workspace-write`, and a failed rebuild could remove the outputs the rest
  of this review depends on.
- **Tests — not observed.** The prescribed `dotnet test … --no-build` failed to start the testhost:
  `System.UnauthorizedAccessException: Access to the path '\\.\pipe\LOCAL\dotnet_…' is denied`
  (`Microsoft.VisualStudio.TestPlatform.PlatformAbstractions.ProcessHelper.LaunchProcess`). I retried
  once with `danger-full-access` as instructed; the host rejected the escalation, so **no test run
  happened in this session**. This is a sandbox/testhost limitation, not a test failure — the exact
  result is “test execution aborted before any test ran”. Static count: **95 `[Fact]` methods, 0
  `[Theory]`, 0 `Skip`**, matching the “95 testes” claim in README.md:54 and STATE.md:50. I cannot
  confirm “95 passed” from execution, only that 95 facts exist and the test assembly was built after
  the newest source.
- **Code/tests read.** All of `src/LiteraryTranslator.Core/Services` S2 files, all of
  `src/LiteraryTranslator/Views/EditorView.axaml(.cs)`, `EditorViewModel.cs`,
  `ProjectRepository.cs`, `SegmentRepository.cs`, `NewProjectWindow.*`, the S2 tests
  (`InlineTagsTests`, `DocxImporterTests`, `ExporterTests`, `SegmenterTests`,
  `DocumentImporterTests`, `EditorViewModelTests`), and the uncommitted XAML/style/icon diff.
- **Not done.** I did not run the desktop app or drive the GUI; all behavioural statements above are
  code-path findings (the B3 split is deterministic from `Segmenter.cs`/`DocxImporter.cs`). No source
  or test file was modified; the only file written is this review.

## 6. Doc drift found

- **STATE.md:55** says “WIP: limpo (nada não commitado)”, but the working tree has 8 modified files,
  including the AD-020 UI this review covers. The same section (STATE.md:48-50) presents that UI as
  done.
- **STATE.md:132-136** marks S2-1 through S2-5 all `[x]` with 95 tests; the criteria table above
  finds S2-13, S2-17 and S2-24 not met and S2-3/S2-12 partial, so the sub-task checklist overstates
  completion.
- **DESIGN-SYSTEM.md:132-140** lists `Ctrl+B`/`Ctrl+I`/`Ctrl+U` as shortcuts. No such `KeyBinding`
  exists: grep over `src` finds only `Ctrl+Z`, `Ctrl+Y`, `Ctrl+Shift+Z` bindings and the menu
  `InputGesture` strings; the B/I/U actions are click-only (`EditorView.axaml:181-192`).
- **DESIGN-SYSTEM.md:7** still says “Última atualização: 2026-12-01” although the uncommitted diff
  adds the AD-020 (2026-12-04) sections and changes the workbench description.
- **STATE.md:23 (AD-017)** says the TM threshold is “editable in the TM panel”; the uncommitted UI
  moved it to the `⚙` flyout, and DESIGN-SYSTEM.md:106 already says “editável no flyout ⚙ do projeto”.
  The decision row is now half-stale.
- **README.md:15** describes chapter import as `.txt` (the feature list only mentions DOCX later,
  under formatting); the app also imports `.docx` (`EditorView.axaml.cs:73-81`). The empty state
  (`EditorView.axaml:367`) repeats the `.txt` wording.
- **README.md:21** says B/I/U “envolvem (ou alternam) a seleção”; the toggle only works when the tags
  are part of the selection (B4), so the parenthetical overclaims.
- **EditorViewModel.cs:18** comment says the per-project TM threshold is “still pending”; it is
  implemented and persisted (AD-017, `ProjectSettingsService.TrySetThreshold`).
- **Pre-existing, still true:** `NewProjectWindow.axaml:53` uses `Foreground="#C0392B"`, while
  DESIGN-SYSTEM.md:82 forbids hex in views. Not introduced by S2, but it contradicts the same
  document the uncommitted diff updates.
