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
