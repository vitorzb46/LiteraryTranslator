# Ponytail audit — LiteraryTranslator

What this repo does: LiteraryTranslator is a Windows desktop app for one translator working on a book.
It imports a chapter from `.txt` or `.docx`, splits it into segments, and gives the translator an editor
with autosave, undo, a translation memory (TM, a store of already translated sentences), a glossary,
quality checks (QA), notes, search/replace, statistics, LLM/MyMemory-assisted translation and exports
(`.txt`, `.docx`, bilingual HTML/DOCX). All data is in one local SQLite file, API keys are in the Windows
Credential Manager, and there is backup/restore plus a `.ltrproj` zip for moving a project.

Assumed load: one user, one process, one local database file. A chapter of a few thousand segments, a TM
of tens of thousands of units, a glossary of a few hundred to a few thousand terms, sessions of hours,
no concurrent users and no network service. This audit was static reading only: I did not build, run or
test the app.

Items already tracked in `non-blocking.md` and `assertion-quality.md` were read and are not repeated here
(statistics per keystroke, `ATTACH` read-only, `ClearAllPools`, `HttpClient` disposal, dead
`CloneFromProject`/`UpdateStatus`/`FlushCommand`, build artifacts, the weak tests).

## Must fix

1. **DOCX import glues words that a soft line break separates** (`src/LiteraryTranslator.Core/Services/DocxImporter.cs:54-60`)
   - **What this is:** The importer reads a Word paragraph run by run and keeps only the `<w:t>` text nodes.
   - **Problem:** Word's soft line break (Shift+Enter, stored as `<w:br/>`) and a tab (stored as `<w:tab/>`)
     are not text nodes, so they are dropped with no separator: a two-line poem or a quoted letter inside
     one paragraph imports as `Roses are redViolets are blue`, and every segment built from it is wrong.
   - **Fix:** Walk the run's child elements in order and append `"\n"` for a `Break`, `"\t"` for a `Tab`,
     and the text otherwise. About 8 lines, plus one test with a `<w:br/>` run.
   - **If we skip it:** The translator's source text is corrupted on import, and every glued line has to be
     repaired by hand before work can start.

2. **A TMX/TBX import writes one row per transaction on the UI thread** (`src/LiteraryTranslator.Core/Services/ResourceImportService.cs:112-213`, `src/LiteraryTranslator.Core/Data/TmRepository.cs:18-35`)
   - **What this is:** `ImportTm` and `ImportGlossary` walk the parsed file and call `Create` once per unit
     or term. Each `Create` resolves the resource owner through another connection and then inserts and
     commits on its own.
   - **Problem:** A 30,000-unit TMX means 30,000 commits and about 60,000 short-lived connections, plus the
     FTS index work for every row. The call runs synchronously in the click handler
     (`src/LiteraryTranslator/Views/EditorView.axaml.cs:421`), so the window is frozen for the whole import
     with no progress, and a failure halfway leaves half the TM imported.
   - **Fix:** Add one bulk insert per repository (a single connection, a single transaction, parameters
     reused in a loop, the owner resolved once) and call it from the importer. That also makes one file
     all-or-nothing.
   - **If we skip it:** Importing a previous book's TM, a normal first step, makes the app look hung and can
     leave a partial TM that the user cannot tell apart from a complete one.

3. **QA flags normal dialogue punctuation as an error** (`src/LiteraryTranslator.Core/Services/SegmentQa.cs:43-54`, used at `:104-107`)
   - **What this is:** Three regexes report "missing space after punctuation". They only accept a space, the
     end of the text or a digit after the mark.
   - **Problem:** In a novel a period or question mark before a closing quote is correct
     (`Ele disse: "Não vou."`), but the mark is followed by `"`, so the segment is flagged. An ellipsis
     (`Não sei...`) is flagged because the first dot is followed by another dot, and `O quê?!` is flagged
     because `?` is followed by `!`. So most dialogue lines show a false warning, on every keystroke and in
     the chapter QA report.
   - **Fix:** Let closing punctuation follow the mark (add `[!?.…"'”’»)\]—]` to the exclusions of the three
     patterns) and add a QA test with a dialogue line and an ellipsis.
   - **If we skip it:** QA cries wolf on nearly every line of dialogue, and the real warnings drown in noise.

## Should fix

4. **The glossary is matched twice per segment and again on every keystroke** (`src/LiteraryTranslator/ViewModels/EditorViewModel.cs:1127-1168`, `src/LiteraryTranslator.Core/Services/GlossaryMatcher.cs:36-70`, `src/LiteraryTranslator.Core/Services/TextSimilarity.cs:84-107`)
   - **What this is:** `GlossaryMatcher.Find` compares every glossary term against every window of the
     source segment with Jaro-Winkler (a string-similarity score).
   - **Problem:** The panel (`RefreshGlossary`) and the terminology QA (`SegmentQa.Check`) each call `Find`
     for the same source, and `RefreshQa` also runs on every target keystroke even though the matches only
     depend on the source. Every window allocates a string with `string.Join`, and `JaroWinkler` normalizes
     both sides again. With 2,000 terms and a 30-word segment that is about 60,000 windows per pass: twice
     when a segment loads, then once per typed character. Typing lags for anyone with a real glossary.
   - **Fix:** Compute the matches once in `LoadCurrent`, keep them in a field, use them for both the panel
     and QA (pass them to `SegmentQa.Check`), and cache each entry's normalized term. Two `Find` calls per
     keystroke and one per segment load disappear.
   - **If we skip it:** The editor gets slower with every imported terminology base, and the same work is
     done twice on each segment change.

5. **Every LLM call sends the whole glossary** (`src/LiteraryTranslator/ViewModels/EditorViewModel.cs:831`, `src/LiteraryTranslator.Core/Services/PromptBuilder.cs:37-44`)
   - **What this is:** The system prompt has one line per glossary entry, and the editor passes the complete
     project glossary in.
   - **Problem:** Nothing limits that block. A glossary imported from a previous book (thousands of terms)
     makes every call tens of thousands of tokens: a local OpenAI-compatible model with an 8k context
     (Ollama, LM Studio) rejects every translation, and a cloud call becomes expensive. The app never
     counts the prompt or warns.
   - **Fix:** Cap the glossary block (a constant, e.g. 150 entries, kept in the same order so the prefix
     stays stable for provider prompt caching) and show one line when it was cut. The other option is to
     send only the terms found in the segment and accept losing the cache.
   - **If we skip it:** Users with a large glossary get provider errors they cannot diagnose, or a bill they
     did not expect, and the cause is invisible in the UI.

6. **"Substituir tudo" saves each segment with its own transaction** (`src/LiteraryTranslator/ViewModels/EditorViewModel.cs:1451-1538`, loop at `:1470-1494`)
   - **What this is:** Replace-all walks the chapter and calls `UpdateSource` or `UpdateTarget` for every
     segment that had a match.
   - **Problem:** Each call opens a connection and commits alone. Replacing a common word in a
     3,000-segment chapter therefore runs 3,000 commits inside a command on the UI thread: the window
     freezes for seconds with no progress, and a failure halfway leaves the chapter half replaced.
   - **Fix:** One `SegmentRepository.UpdateMany` (one connection, one transaction) called once with the
     changed rows. Same shape as finding 2.
   - **If we skip it:** The more useful the replace (a repeated word), the longer the freeze, and an
     interruption leaves a chapter that is neither old nor new.

7. **Backup and `.ltrproj` lose the project's currency symbol** (`src/LiteraryTranslator.Core/Services/ProjectSnapshotService.cs:10-21, 79-90, 309-330, 499-513`)
   - **What this is:** The snapshot writes and restores the project row and a `settings.json` without
     `currency_symbol`.
   - **Problem:** The column exists in `projects`, and the UI edits it, but the snapshot copy, the restore
     insert and the settings document all skip it. A project set to `R$` comes back from a backup showing
     `US$` (or the global symbol) with no warning.
   - **Fix:** Add the field to `ProjectSettingsDocument`, to the two project column lists, and to the
     `CopyProject` SQL. About six lines; the column already exists, so no migration.
   - **If we skip it:** Restore silently changes a setting the user made, and the `.ltrproj` handoff to
     another machine does the same.

8. **Exporting a `.ltrproj` deletes the old bundle before writing the new one** (`src/LiteraryTranslator.Core/Services/LtrProjService.cs:62-74`)
   - **What this is:** The export deletes an existing destination file, then zips the temporary folder
     straight to the final path.
   - **Problem:** If the zip fails (disk full, file locked, permission), the previous bundle is already
     gone and the new one is partial. The snapshot path already writes `.tmp` and then moves; the bundle
     does not.
   - **Fix:** Zip to `path + ".tmp"` and `File.Move(..., overwrite: true)` once it succeeded. Three lines.
   - **If we skip it:** A failed migration export destroys the last good copy of the project.

9. **The editor view model mixes about ten jobs** (`src/LiteraryTranslator/ViewModels/EditorViewModel.cs:1-1833`)
   - **What this is:** One 1,833-line object owns navigation, autosave, undo, translation, the TM and
     glossary panels, QA, notes, spelling, grammar, search, replace, bilingual export and statistics.
   - **Problem:** Each edit path hand-refreshes a different subset of the panels (`:617-643`, `:1244-1273`,
     `:1451-1538`), so the same "panel shows old data" bug keeps returning: replacing text in the original
     does not refresh the TM/glossary hints, and nothing enforces the list of panels to refresh.
   - **Fix:** Move the two most independent jobs, search/replace state and notes, into their own classes and
     let the editor call them. About 300 lines move, no new framework.
   - **If we skip it:** Every new edit path has to remember the whole refresh list, and each miss is a new
     stale-panel bug in a file that is already hard to test.

## Nice to have

10. **The two DOCX exporters copy the same run-building loop** (`src/LiteraryTranslator.Core/Services/DocxExporter.cs:36-62`, `src/LiteraryTranslator.Core/Services/BilingualExporter.cs:220-249`)
    - **What this is:** Both build OpenXML runs from the inline tags with the same bold/italic/underline
      logic.
    - **Problem:** The formatting rules exist twice, so a change to one (a language tag, a font, a new
      inline style) silently leaves the plain export and the bilingual export rendering differently.
    - **Fix:** One internal `AppendRuns(Paragraph, string)` helper used by both; delete the second copy
      (about 25 lines).
    - **If we skip it:** Any tag-formatting fix has to be made twice, and the two exports drift.

11. **One package is a thin wrapper over the OpenAI SDK** (`src/LiteraryTranslator.Core/Services/OpenAiChatCompletionClient.cs:35-45`, `src/LiteraryTranslator.Core/LiteraryTranslator.Core.csproj:11`)
    - **What this is:** `AgentFrameworkToolkit.OpenAI` is used for one call: build an `OpenAIConnection`
      with a key, an endpoint, a timeout and `options.Transport = SharedTransport`, then get a client.
    - **Problem:** The OpenAI SDK that this package already brings in exposes those same options on
      `OpenAIClientOptions`, so the wrapper adds one direct dependency and roughly twenty transitive packages
      (Microsoft.Agents.AI, Microsoft.Extensions.AI/VectorData/Evaluation/Hosting, ObjectPool, and more)
      for three lines, and it pins the OpenAI package version.
    - **Fix:** Build the client with the SDK types directly (`new OpenAIClient(new ApiKeyCredential(key),
      new OpenAIClientOptions { Endpoint = ..., NetworkTimeout = ..., Transport = SharedTransport })`),
      delete the wrapper and the package reference.
    - **If we skip it:** The build carries a framework it never uses, and an OpenAI SDK upgrade waits on the
      wrapper's release.

About eight smaller items were left out (UI wording, test-only helpers, and items the backlog already
tracks).

Verdict: the core is solid and the suite is broad, but fix the DOCX import and the QA punctuation first,
because both mistreat ordinary book text, then the two bulk-write paths that freeze the window at the
stated load.

Lean: -40 lines, -1 dependency possible (AgentFrameworkToolkit.OpenAI, about 20 fewer transitive
packages); about 45 more lines of dead code are already listed in P4-03.

Not checked: the app, the build and the tests were not run (static reading only; the 261 + 3 suite is
reported green but I did not reproduce it). Not audited: `Resources/Tokens.axaml`, `Styles/*.axaml`,
`Assets/Icons.axaml` and the design-token layer, `DESIGN-SYSTEM.md` and `LESSONS.md`, the eight
`review-*.md` files beyond the known-item sections, generated `obj/`/`bin/` artifacts, the real MyMemory
and LLM services, the Windows Credential Manager, and DOCX rendering at runtime. No timings were measured;
the counts in the findings come from the code.

---

## Fixes applied

All 11 findings were fixed in separate commits; one extra bug found while testing the daily backup was
fixed too. Final suite: **266 main + 3 headless**, build clean.

| # | Finding | Commit |
|---|---|---|
| 1 | DOCX soft breaks and tabs | `be487e0` |
| 2 | TMX/TBX import in one transaction | `7aad68d` |
| 3 | QA dialogue punctuation | `77b803a` |
| 4 | Glossary matched once per segment | `2f50e08` |
| 5 | Prompt glossary capped at 150 | `108e4bc` |
| 6 | Replace-all in one transaction | `f528b66` |
| 7 | Currency kept in snapshots | `225d89a` |
| 8 | `.ltrproj` written atomically | `786e37a` |
| 9 | Stale panels after a source replace | `d7027d3` |
| 10 | One DOCX run builder | `3adb077` |
| 11 | Drop the OpenAI toolkit wrapper | `c1619c2` |
| — | Daily backup skipped a new day (<24 h) | `eb90668` |

Finding 9: the concrete defect — replacing text in the original left the TM/glossary panels stale — was
fixed by centralizing the refresh list in `RefreshPanels` and calling it from load, replace and history.
The class is still large; the suggested 300-line split was not attempted, because it is a separate,
riskier refactor.

The OpenAI wrapper removal drops one direct dependency and its ~20 transitive packages; `OpenAI` 2.14.0
is now referenced directly. `DocxRuns` replaces the duplicated run loop.
