# Top 10 de não bloqueantes — rodadas 1–3 e rodada 4

## Rodada 1 — concluída (`1994c4c`)

T1 flush antes de backup/export; T2 import atômico; T3 credenciais no rename/case; T4 autosave em
falha; T5 estado obsoleto; T6 target vazio; T7 snapshot/checkpoint; T8 atalhos; T9 testes; T10 docs.

## Rodada 2 — concluída (`828af0f`)

R2-01 export `EffectiveText`; R2-02 encoding de `&lt;`; R2-03 versão do “Salvo”; R2-04 pending delete;
R2-05 Delete persistido; R2-07 cota/500 bytes; R2-08 Ctrl+O e “Traduzindo…”; R2-09 timer diário.
Adiados: R2-06 (UI) e R2-10 (cache), que viraram R3-01/R3-02.

## Rodada 3 — concluída em `3eb94c0` (249 testes)

- [x] **R3-03 (P2-22)** — botões Provedores/Projetos desabilitados durante `IsBusy`; a chamada de tradução usa um `CancellationTokenSource` cancelado no `Dispose` do editor.
- [x] **R3-04 (P2-19)** — o provedor é capturado no início da chamada (não no fim) e o uso mostra “1 chamada”/“N chamadas”.
- [x] **R3-06 (P2-31)** — teste efetivo de contexto de 100 caracteres no `SearchText`.
- [x] **R3-07 (P2-32)** — indicador de notas conta apenas pendentes (`resolved = 0`).
- [x] **R3-02 (R2-10, P3-02)** — **opção D implementada** (subagente `probe-openai-transport`): `OpenAIConnection.AdditionalOpenAIClientOptions` define `Transport = HttpClientPipelineTransport` sobre um `HttpClient`/`SocketsHttpHandler` único; `NetworkTimeout` de 100 s com `HttpClient.Timeout` infinito; o cliente continua por provedor (chave/endpoint isolados). Teste `ClientsUseTheSameSharedTransport`. O callback `RawCallDetails` fica inerte com transporte customizado; o transporte vive com o processo.
- [ ] **R3-01 (P2-01)** — preferências/recursos sem capítulo: adiado (reestruturação da barra superior/empty state).
- [ ] **R3-05 (P2-29/30)** — busca sem tags e rótulo por ocorrência: adiado.
- [ ] **R3-08 (P3-07)** — debounce de ortografia/estatísticas: adiado.
- [ ] **R3-09 (P4-01)** — testes headless de UI: adiado.
- [ ] **R3-10 (P2-25)** — teste do agendador diário: adiado (o `EnsureDailyBackup` segue coberto).

## Rodada 4 — concluída parcialmente (`f639fa9`, 251 testes)

- [x] **R4-06 (P2-19)** — símbolo da moeda configurável em Preferências (`currency_symbol`, padrão `US$`), lido por `UsageText`; teste de persistência.
- [x] **R4-08 (P2-23/24)** — durante `IsBusy`: target somente leitura, B/I/U e STATUS desabilitados (o fechamento já cancela via CTS).
- [ ] **R4-01..R4-05, R4-07, R4-09, R4-10** — adiados para a rodada 5 (UI sem capítulo, busca sem tags, debounce, headless, agendador, TM perf, estatísticas, docs).

## Rodada 5 — concluída parcialmente (`d38b086`, 251 testes)

- [x] **R5-09 (P2-20)** — “Editar” executa o comando e foca o campo Nome no próximo layout.
- [x] **R5-10 (P2-21)** — formulário do provedor dentro de `ScrollViewer` (máx. 420) na janela de 720.
- [~] **R5-01 (P2-01)** — “Gerenciar dicionário” adicionado ao empty state (funciona sem capítulo); preferências/contexto ainda presos ao capítulo.
- [ ] **R5-02..R5-08** — adiados para a rodada 6 (busca sem tags, debounce, headless, agendador, TM perf, estatísticas, docs).

## Rodada 6 — concluída parcialmente (`8b0a595`, `c2ad54c`, 254 testes)

- [x] **R6-01 (P2-29/30)** — a busca roda sobre o texto renderizado (tags `<b>/<i>/<u>` e entidades decodificadas) e guarda o offset bruto; ocorrência numerada (`#1`, `#2`) na lista. Três testes novos: tags não casam, offset bruto correto, entidade `&lt;`.
- [~] **R6-02 (P3-07)** — a overlay só invalida quando o apresentador se move ou o tamanho muda; o debounce da ortografia/estatísticas ficou para a rodada 7.
- [ ] **R6-03..R6-10** — adiados para a rodada 7.

## Rodada 7 — concluída parcialmente (`a9e17fe`, `d2038a4`, `2b9f55d`, 254 testes)

- [x] **R7-01 (P3-07)** — ortografia com debounce de 250 ms (`DispatcherTimer`); testes drenam com `RefreshSpellingNow()`.
- [x] **R7-08 (P2-26)** — `AppPaths.BackupDirectory` virou caminho puro; `BackupService` continua criando a pasta.
- [x] **R7-10 (P2-24)** — Reutilizar/Editar/Nova tradução desabilitados durante `IsBusy`.
- [ ] **R7-02..R7-07, R7-09** — adiados para a rodada 8 (headless, agendador, TM perf, estatísticas, docs, preferências sem capítulo, `ATTACH` ro).

## Rodada 8 — concluída parcialmente (`8d50c84`)

- [x] **R8-01 (P4-01)** — projeto `LiteraryTranslator.HeadlessTests` (xunit v3 isolado, `Avalonia.Headless.XUnit`): 3 testes — `Alt+↓` navega, `IsBusy` bloqueia, overlay/hit-test do menu (`ErrorAtCaret` sobre a palavra e nulo fora dela). `CaptureRenderedFrame` retorna nulo neste ambiente, então não há asserção de pixels; o template/layout e a lógica do menu são exercitados. Suíte principal segue 254/254.
- [ ] **R8-02..R8-10** — adiados para a rodada 9.

## Rodada 9 — concluída parcialmente (`516cfa6`, `229e0c3`, 256 testes)

- [x] **R9-01 (P2-25)** — `BackupScheduler` com relógio injetado; teste roda uma vez por dia e de novo após a meia-noite. O timer/startup da `MainWindowViewModel` usa o scheduler.
- [x] **R9-02 (P3-05)** — `SearchText` filtra no SQL (`LIKE … ESCAPE`, até 500 candidatos) e só então pontua/gera contexto; `%`/`_` escapados. O re-check do C# preserva a semântica ASCII; termos com acento maiúsculo ainda dependem do `LIKE` (limite conhecido).
- [ ] **R9-03..R9-10** — adiados para a rodada 10.

## Rodada 10 — concluída parcialmente (`33db50c`, 261 testes)

- [x] **R10-02 (P4-02)** — README com a contagem atual, `LESSONS.md` datado de 2026-12-08.
- [x] **R10-03 (P2-01)** — `ProjectPreferencesWindow` (debounce, segmentação, thresholds, contexto, moeda) aberta pelo empty state, sem depender de capítulo.
- [x] **R10-05 (P2-28)** — TBX exporta a nota em `<descrip>` e a importação a lê de volta; testes de export/import.
- [x] **R10-06 (P2-31)** — `HasTmSearchNoResults` + mensagem; `RefreshTm` reexecuta a busca após importar TMX/TBX; teste de import.
- [x] **R10-07 (P2-32)** — `Meta` da nota com formato invariante; `AutomationProperties.Name` nos botões Resolver/Excluir.
- [x] **R10-09 (P2-19)** — `projects.currency_symbol` (migração aditiva), repositório/serviço, campo nas preferências e fallback para o símbolo global; teste de roundtrip.
- [ ] **R10-01, R10-04, R10-08, R10-10** — adiados para a rodada 11.

## Rodada 11 — próximo Top 10

1. **R11-01 (R10-01, P2-33)** — estatísticas sem recálculo por tecla e percentual único; [ ] código, [ ] teste, [ ] commit.
2. **R11-02 (R10-04, P2-27)** — `ATTACH` do snapshot em modo somente leitura; [ ] código, [ ] teste, [ ] commit.
3. **R11-03 (R10-08, P2-34)** — export `<u>`/combinação de tags: testes; [ ] código, [ ] teste, [ ] commit.
4. **R11-04 (R10-10, P4-04)** — restore/build artifacts antes de distribuir; [ ] código, [ ] teste, [ ] commit.
5. **R11-05 (P3-03)** — descartar o `HttpClient` de `MainWindowViewModel` no fechamento; [ ] código, [ ] teste, [ ] commit.
6. **R11-06 (P3-04)** — `ClearAllPools`/checkpoint sem efeito global; [ ] código, [ ] teste, [ ] commit.
7. **R11-07 (P4-03)** — código morto (`CloneFromProject`, casos S/Enter/K duplicados, `FlushCommand`); [ ] código, [ ] teste, [ ] commit.
8. **R11-08 (P4-05)** — testes fracos (ordem já ordenada, exact-bypass redundante); [ ] código, [ ] teste, [ ] commit.
9. **R11-09 (P2-35)** — feedback de falha ao adicionar palavra/replace silencioso; [ ] código, [ ] teste, [ ] commit.
10. **R11-10 (P2-31 restante)** — busca da TM com paginação/limite visível; [ ] código, [ ] teste, [ ] commit.
