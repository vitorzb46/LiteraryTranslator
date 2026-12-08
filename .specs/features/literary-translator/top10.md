# Top 10 de não bloqueantes — rodada 1 (concluída) e rodada 2

## Rodada 1 — concluída em `1994c4c` (243 testes verdes)

### T1 — Flush antes de backup/export (P1-11)
- [x] `ManualBackup` e `ExportLtrProjTo` chamam `_shell.FlushActiveEditor()`.
- [x] Teste: edição pendente entra no snapshot (`ManualBackup_FlushesTheActiveEditor`).

### T2 — Importação multi-arquivo atômica (P1-03)
- [x] `ResourceImportService.Validate` (XML + raiz) antes de qualquer escrita.
- [x] `ImportMany` valida todos e só então importa; contagens agregadas.
- [x] `EditorViewModel.ImportResources` (lista) e a criação de projeto usam a validação prévia.
- [x] Testes: um inválido → zero importados; dois válidos → soma; raiz errada rejeitada.

### T3 — Credenciais no rename/case (P1-06)
- [x] Rename move a chave; rename case-only não apaga (target case-insensitive).
- [x] Nome que difere só em caixa de outro provedor é rejeitado.
- [x] Testes com store case-insensitive (rename, case-only, duplicado).

### T4 — Autosave em falha de I/O (P1-01)
- [x] `FlushAsync` retorna `bool`; `MoveAsync`/`GoToSegment` só avançam em sucesso.
- [x] Falha mantém o segmento, o pendente e mostra erro.
- [x] Testes do coordenador (falha mantém pendente; sem pendente retorna true).

### T5 — Estado obsoleto de busca/nota/gramática (P1-12/13/14)
- [x] Editar o target (ou undo) limpa os resultados da busca.
- [x] `LoadCurrent` limpa `NewNoteText`.
- [x] Resposta de gramática de outro segmento é descartada.
- [x] Testes: busca limpa, rascunho limpo, gramática descartada.

### T6 — Target vazio é erro (P1-07)
- [x] `TranslationService` recusa target vazio da TM (a LLM já era recusada).
- [x] Testes: `Ok("")` da LLM e TM com target vazio → `Error`.

### T7 — Snapshot/checkpoint validados (P1-09/10)
- [x] `CreateSnapshot` grava em `.tmp`, valida o checkpoint e move atomicamente.
- [x] `EnsureDailyBackup` valida o arquivo do dia; corrompido é refeito.
- [x] `LtrProjService.Import` valida o JSON do `settings.json`.
- [x] `CheckpointSnapshot` checa o retorno do `wal_checkpoint`.
- [x] Testes: sem `.tmp`, diário corrompido refeito, settings inválido rejeitado.

### T8 — Atalhos: ComboBox, Ctrl+K, caret (P1-15)
- [x] Túnel ignora `Alt+↑/↓` quando a origem é `ComboBox`; usa `CanExecute`.
- [x] `RunChapterQa` faz flush e recusa 0 segmentos com mensagem.
- [x] `ErrorAtCaret` exclusivo e só para right-click sobre a palavra.
- [x] Teste de VM para QA com 0 segmentos; UI permanece manual.

### T9 — Testes dos caminhos de borda (P4-01)
- [x] 7 novos testes de serviço/VM cobrindo T1–T8 (17 casos no total).
- [x] Suíte **243/243**; README atualizado.

### T10 — Drift de documentação (P4-02)
- [x] `LESSONS.md` com a data atual; comentário do `SpellCheckTextBox` corrigido (overlay).
- [x] README com a contagem de testes atual; `DESIGN-SYSTEM.md` já estava em AD-018.

## Rodada 2 — próximo Top 10

Cada sub-task: código + teste + commit. Ao final, reavaliar e publicar a rodada 3.

### R2-01 — Export bilíngue e `EffectiveText` (P1-16)
- [ ] Decidir: usar `EffectiveText` no export (AD-021) ou registrar a exceção.
- [ ] Teste: segmento sem target sai com o original (ou vazio, se a exceção for mantida).
- [ ] Documentar a decisão no STATE/README.

### R2-02 — Roundtrip de `&lt;`/`&gt;` (P1-05)
- [ ] Definir encoding injetivo (escapar `&` ou distinguir tag de texto).
- [ ] Migração/compatibilidade dos dados existentes.
- [ ] Teste de import→export com `&lt;`, `<`, `&amp;`.

### R2-03 — Corrida do rótulo "Salvo" (P1-02)
- [ ] Versionar o estado antes do `Dispatcher.Post`.
- [ ] Teste com timer fake e mudanças fora de ordem.

### R2-04 — `_pendingDelete` obsoleto (P1-04)
- [ ] Limpar o pendente em `New()`/`Edit()`.
- [ ] Teste: request → New → confirm não apaga.

### R2-05 — Provedor ativo único e Delete stale (P1-08)
- [ ] `SetActive` na criação/update; `Delete` recarrega o nome do banco.
- [ ] Testes de dois ativos e objeto stale.

### R2-06 — Preferências/recursos sem capítulo (P2-01)
- [ ] Mover `⚙`/Gerenciar/import de recursos para o nível do projeto (ou empty-state).
- [ ] Teste de VM: projeto sem capítulo consegue editar threshold/dicionário.

### R2-07 — Cota MyMemory e truncamento (P2-16)
- [ ] Devolver a cota em falha/cancelamento.
- [ ] Avisar (ou dividir) o segmento > 500 bytes.
- [ ] Testes de falha HTTP e truncamento.

### R2-08 — Feedback da tradução (P2-22)
- [ ] `Ctrl+O`/botões do app bar checam `IsBusy` com feedback.
- [ ] Indicador "Traduzindo…" e, se possível, cancelar.
- [ ] Testes de VM do estado de busy.

### R2-09 — Backup diário com timer (P2-25)
- [ ] Timer diário além do startup; separar manual/diário se o critério exigir.
- [ ] Teste de virada de dia com relógio injetado.

### R2-10 — Cache do cliente OpenAI (P3-02)
- [ ] Reutilizar cliente/transporte por provedor (e descartar no dispose).
- [ ] Medir churn/handles; teste do adapter com servidor loopback.
