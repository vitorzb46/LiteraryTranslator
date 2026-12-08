# Top 10 de não bloqueantes — rodadas 1–2 concluídas e rodada 3

## Rodada 1 — concluída (`1994c4c`, 243 testes)

T1 flush antes de backup/export; T2 import atômico; T3 credenciais no rename/case; T4 autosave em
falha; T5 estado obsoleto (busca/nota/gramática); T6 target vazio; T7 snapshot/checkpoint validados;
T8 atalhos (ComboBox, Ctrl+K, caret); T9 testes dos caminhos de borda; T10 drift de documentação.

## Rodada 2 — concluída em `828af0f` (248 testes)

- [x] **R2-01 (P1-16)** — export bilíngue usa `EffectiveText`; teste com target vazio (cabeçalho + 2 células).
- [x] **R2-02 (P1-05)** — `InlineTags.Escape` escapa `&` primeiro; `Unescape` decodifica por último; teste injetivo de `&lt;`/`&amp;`/`<b>`.
- [x] **R2-03 (P1-02)** — versão monotônica no `SetSaveState` descarta posts fora de ordem (sem teste automatizado: depende do dispatcher; validado por inspeção).
- [x] **R2-04 (P1-04)** — `New()`/`Edit()` limpam `_pendingDelete`; teste request → New → confirm não apaga.
- [x] **R2-05 (P1-08)** — `Delete` usa o nome persistido (objeto stale não deixa a chave órfã); teste. A unicidade do ativo já era garantida por `SetActive`.
- [ ] **R2-06 (P2-01)** — preferências/recursos sem capítulo: **adiado** para a rodada 3 (exige reestruturar a barra superior/empty state).
- [x] **R2-07 (P2-16)** — 500 bytes agora é erro explícito (sem truncar) e a cota é devolvida em falha HTTP; testes.
- [x] **R2-08 (P2-22)** — `Ctrl+O` recusa durante a tradução e o rodapé mostra “Traduzindo…”; o feedback dos botões do app bar ficou **adiado** (R3-03).
- [x] **R2-09 (P2-25)** — timer de 6 h além do startup garante a cópia diária com o app aberto; o `EnsureDailyBackup` segue coberto pelos testes.
- [ ] **R2-10 (P3-02)** — cache do cliente OpenAI: **adiado** para a rodada 3 (decisão de cache por provedor/chave).

## Rodada 3 — próximo Top 10

Cada sub-task: código + teste + commit; ao final, reavaliar.

1. **R3-01 (R2-06, P2-01)** — preferências/recursos sem capítulo: barra superior sempre visível ou empty-state com `⚙`/Gerenciar/importar; [ ] código, [ ] teste, [ ] commit.
2. **R3-02 (R2-10, P3-02)** — cache do cliente OpenAI por provedor (invalidado ao trocar endpoint/modelo/chave); [ ] código, [ ] teste, [ ] commit.
3. **R3-03 (P2-22)** — feedback dos botões do app bar durante `IsBusy` e, se possível, cancelar a chamada ao fechar/navegar; [ ] código, [ ] teste, [ ] commit.
4. **R3-04 (P2-19)** — uso: capturar provider/model no início da chamada; moeda configurável/plural em `UsageText`; [ ] código, [ ] teste, [ ] commit.
5. **R3-05 (P2-29/30)** — busca: varrer o texto sem tags (com mapa de posições) e rótulo por ocorrência; [ ] código, [ ] teste, [ ] commit.
6. **R3-06 (P2-31)** — busca na TM: teste efetivo de 100 chars, estado vazio e re-busca após importar TMX/TBX; [ ] código, [ ] teste, [ ] commit.
7. **R3-07 (P2-32/33)** — notas/estatísticas: contar só pendentes no indicador, datas invariantes, debounce das estatísticas; [ ] código, [ ] teste, [ ] commit.
8. **R3-08 (P3-07)** — ortografia/estatísticas por tecla: debounce/cache e overlay invalidando só no scroll; [ ] código, [ ] teste, [ ] commit.
9. **R3-09 (P4-01)** — testes de UI/controle (overlay, túnel, menu) com Avalonia.Headless ou harness equivalente; [ ] código, [ ] teste, [ ] commit.
10. **R3-10 (P2-25)** — teste do agendador diário com relógio injetado (virada de dia, app aberto); [ ] código, [ ] teste, [ ] commit.
