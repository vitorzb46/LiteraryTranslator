# Review — LiteraryTranslator, slice S3

**VEREDITO: REPROVADO.**

**Scope.** `master` em `269b340`, working tree limpo. Fatia S3 = `8cc3d58` (Update/Delete do
glossário), `37574ef` (threshold do dicionário por projeto), `bdbba4f` (`GlossaryWindow` +
`GlossaryViewModel`), `8e4f66a` (testes de ordenação/exato) e `d343fad` (docs). O commit `269b340`
está na árvore mas é o fix de tema do `EscapingTextBox` (S2); não é atribuído a S3.

This is a fresh, adversarial pass: I ran the suite and probed the S3 rules against the built
assemblies, not only read the code. The service layer for the dictionary and the TM is sound
(Jaro-Winkler with whole-word and short-term rules, two-stage TM with exact bypass, per-project
thresholds persisted with additive migration) and the tests are real. The blocking problems are in
the **glossary window's interaction model**: the window edits and deletes the *live selection*, so
changing the selected row while the form or the delete confirmation is open saves over / deletes a
different term. A second blocking gap is **S3-10**: there is no user-facing import of TMX/TBX into
an already-created project (only at project creation).

## 1. VEREDITO

**REPROVADO — a fatia S3 não está integralmente atendida.** S3-1, S3-3, S3-4, S3-6, S3-7, S3-8,
S3-9 e S3-11 estão implementados e verificados (inclusive em runtime). S3-2 está **parcial** por
dois caminhos de corrupção de dados no `GlossaryWindow` (edição e exclusão atingem o termo
selecionado no momento do clique, não o termo que o usuário abriu/confirmou), e S3-10 está
**parcial** porque o usuário não tem como importar dicionário/TM depois de criar o projeto. S3-5 é
parcial no literal ("FTS5 sobre `TmUnit.source`" — o `MATCH` consulta `source` **e** `target`).

## 2. Critérios S3 contra código, testes e runtime

| # | Critério (resumo) | Status | Evidência |
| --- | --- | --- | --- |
| 1 | Criar termo `source`/`target`/`note` e persistir como `GlossaryEntry` do projeto | atendido | Validação e `Create` em `GlossaryViewModel.Save` (`GlossaryViewModel.cs:91-108`); `GlossaryRepository.Create` resolve o owner (`GlossaryRepository.cs:12-29`); testes `GlossaryViewModelTests.NewAndSave_AddsTheTerm` (`:26-41`) e `Save_WithoutSourceOrTarget_ShowsError` (`:43-52`). |
| 2 | Listar, editar e excluir qualquer termo, com confirmação antes de excluir | **parcial** | Lista/edição/exclusão existem (`GlossaryViewModel.cs:47-54,68-82,91-121,123-149`; `GlossaryWindow.axaml:15-66`), mas edição e exclusão usam `SelectedEntry` **vivo** — ver **B1** e **B2**. Teste `Delete_RequiresConfirmation` (`GlossaryViewModelTests.cs:70-87`) nunca troca a seleção entre pedido e confirmação. |
| 3 | Comparar termos com o original e sugerir com Jaro-Winkler `>= threshold` (default 0.85, 0.80–0.90) | atendido | `GlossaryMatcher.Find` (`GlossaryMatcher.cs:16-73`); UI usa `_project.GlossaryThreshold` (`EditorViewModel.cs:505-520`); probe: `casa`~`caza` = 0,8667 → sugere a 0,85 e não a 0,90; teste `GlossaryThreshold_IsConfigurable` (`WorkbenchQueryTests.cs:332-345`). |
| 4 | Termo ou trecho `<= 3` chars exige 0,90 | atendido | `GlossaryMatcher.cs:51-69` (`Math.Min(term.Length, candidate.Length) <= 3 ? 0.90 : threshold`); probe: `cão`/`cão` → 1 sugestão, `cão`/`cai` → 0; testes `GlossaryMatcher_RequiresHigherScoreForShortTerms` (`WorkbenchQueryTests.cs:105-111`), `GlossaryMatcher_DoesNotMatchInsideAnotherWord` (`:113-119`). |
| 5 | Estágio 1 FTS5 `trigram` sobre `TmUnit.source`; estágio 2 N-Gram/Levenshtein em C# | **parcial** | Os dois estágios existem (`TmRepository.cs:54-75,98-173`; `TextSimilarity.Jaccard/LevenshteinNormalized`, `TextSimilarity.cs:41-81`), mas o `MATCH` filtra as **duas** colunas da FTS (`tm_units_fts MATCH $query`, `TmRepository.cs:156-166`), não só `source` — ver N1. |
| 6 | Match exato `= 1.0` reutiliza sem depender do threshold | atendido | `FetchExactNormalized` antes da FTS (`TmRepository.cs:103-105,120-136`); score 1.0 quando normalizado igual (`:63-67`); filtro `score >= threshold` (`:68`); probe: `Search(..., 1.00)` devolve o exato com score 1; teste `TmSearch_ExactMatchBypassesTheThreshold` (`WorkbenchQueryTests.cs:47-59`). |
| 7 | `score >= threshold` sugere; `score < threshold` não sugere | atendido | `TmRepository.cs:63-70`; probe de fronteira: score cru 0,75 → sugere com threshold 0,75 e com 0,75−1e−9, **não** sugere com 0,75+1e−9; teste `TmSearch_DropsCandidatesBelowThreshold` (`WorkbenchQueryTests.cs:36-45`). |
| 8 | Threshold da TM por projeto, default 0.70, faixa 0.30–1.00, fora da faixa rejeitado sem alterar o vigente | atendido | `ProjectSettingsService.cs:26-43`; coluna + migração (`AppDatabase.cs:63-64,166-167`; `ProjectRepository.cs:87-105,107-120`); UI `EditorView.axaml:121-133` → `EditorViewModel.cs:308-324`; testes `ProjectSettingsServiceTests.cs:44-58`, `RepositoryTests.cs:30-40`, `AppDatabaseTests.cs:32-66`. Ressalvas em N5. |
| 9 | Sugestões de TM ordenadas por score decrescente com `source`, `target` e percentual | atendido | Ordenação (`TmRepository.cs:72-74`), item com `ScoreLabel` + origem + destino (`WorkbenchItems.cs:10-29`; `EditorView.axaml:270-288`); `ScoreLabel => $"{Score * 100:0}%"` (`WorkbenchItems.cs:26`) → probe 0,8667 → `87%`; teste `TmSearch_OrdersByScoreDescending` (`WorkbenchQueryTests.cs:61-77`). |
| 10 | Importar dicionário/TM em projeto **existente**, preservando a associação | **parcial** | O serviço funciona para qualquer `projectId` (`ResourceImportService.cs:31-128`; testes `ResourceImportServiceTests.cs:14-76`), mas **não há gatilho de UI depois da criação**: só `NewProjectWindow` importa (`NewProjectWindow.axaml:46-51`; `ProjectsViewModel.cs:43-84`). O `⋯` do editor só importa capítulo/exporta (`EditorView.axaml:76-87`). Ver **B3**. |
| 11 | Sem importação na criação, criar dicionário e TM vazios associados | atendido | `ProjectService.Create` grava `project_resources` (owner = próprio) (`ProjectService.cs:21-37`); backfill em `AppDatabase.cs:75-85`; teste `CreateProject_CreatesExplicitEmptyResources` (`RepositoryTests.cs:216-229`). |

## 3. Achados bloqueantes

### B1 — Editar um termo pode gravar por cima de **outro** termo (S3-2)

**Sintoma.** O formulário é carregado por `Edit()` a partir de `SelectedEntry`, mas `Save()` grava
nas propriedades do `SelectedEntry` **do momento do clique em Salvar**. Como a lista continua
visível e habilitada durante a edição (`GlossaryWindow.axaml:15-33`; só os botões Editar/Excluir
somem, `:36-39`), clicar em outra linha antes de Salvar reaponta o alvo: o texto do termo que o
usuário estava editando é aplicado ao termo clicado por último.

**Repro (executado contra as assemblies de HEAD).** Projeto com `moor → charneco` e
`lord → senhor`. Selecionar `moor`; **Editar**; trocar o destino para `MOURO`; clicar em `lord` na
lista; **Salvar**. Resultado em `glossary_entries`:

```
stored moor -> charneco
stored moor -> MOURO      (era lord -> senhor)
```

O termo `lord → senhor` foi sobrescrito e o termo `moor` continua com o valor antigo; a edição
pretendida não aconteceu. O mesmo caminho atinge o fluxo de criação: **Novo termo** → preencher →
clicar numa linha existente → **Salvar** sobrescreve a linha selecionada em vez de criar
(`GlossaryViewModel.cs:100-116`).

**Evidência.** `GlossaryViewModel.cs:68-82` (form a partir de `SelectedEntry`),
`:91-121` (`Save` usa `SelectedEntry` sem guardar o id/entidade editada), `GlossaryWindow.axaml:15-33`
(lista interativa durante a edição). Teste `Edit_UpdatesTheSelectedTerm` (`GlossaryViewModelTests.cs:54-68`)
nunca muda a seleção, por isso a suíte fica verde (115/115).

**Critério.** S3-2 (`parcial`). É perda de dados silenciosa: o usuário não é avisado de que o
termo salvo foi outro.

### B2 — A confirmação de exclusão exclui o termo selecionado no momento de confirmar, não o confirmado (S3-2)

**Sintoma.** `RequestDelete()` só liga `IsConfirmingDelete`; não guarda qual termo foi confirmado.
`ConfirmDelete()` apaga `SelectedEntry.Id` — que pode ter mudado porque a lista continua interativa
atrás do card "Excluir este termo?" (`GlossaryWindow.axaml:58-66`).

**Repro (executado).** Selecionar `moor`; **Excluir** (card de confirmação aparece); clicar em
`lord` na lista; **Excluir** no card. Resultado:

```
remaining after confirm:
  stored moor -> charneco
```

`lord → senhor` foi apagado sem que o usuário tivesse confirmado esse termo; `moor` permanece.
O card de confirmação também não nomeia o termo (`GlossaryWindow.axaml:60`), então o usuário não
tem como perceber a troca.

**Evidência.** `GlossaryViewModel.cs:123-146`; `GlossaryWindow.axaml:15-33,58-66`; teste
`Delete_RequiresConfirmation` (`GlossaryViewModelTests.cs:70-87`).

**Critério.** S3-2 (`parcial`): existe confirmação, mas ela não garante que o termo excluído é o
confirmado — a regra "exigindo confirmação do usuário antes de excluir" só é honrada quando a
seleção não muda.

**Correção sugerida (não implementada por mim).** Guardar a entidade/id no início de
`Edit`/`RequestDelete` (ex.: `_editingEntry`, `_pendingDelete`) e usá-la em `Save`/`ConfirmDelete`;
e/ou desabilitar a lista durante a edição/confirmação (`IsEnabled="{Binding !IsEditing}"` +
`!IsConfirmingDelete`). Repetir o teste trocando a seleção entre os comandos.

### B3 — S3-10: não existe importação de TMX/TBX em projeto já existente (S3-10)

**Sintoma.** A única entrada de importação de dicionário/TM é a janela de criação de projeto
(`NewProjectWindow.axaml:46-51` → `NewProjectWindow.axaml.cs:35-59` → `ProjectsViewModel.cs:60-80`).
Depois disso, o `⋯` do cabeçalho do capítulo só oferece "Importar capítulo" e exportações
(`EditorView.axaml:76-87`), o `⚙` só tem preferências (`:90-153`) e o card do dicionário só oferece
**Gerenciar** (termo a termo, `:297`). Não há nenhum `ImportAuto`/`ImportTm`/`ImportGlossary`
chamado fora da criação (grep por `ImportAuto`: o único chamador em `src` é
`ProjectsViewModel.cs:68`, dentro de `CreateProject`).

**Repro.** Criar um projeto **sem** importar arquivos; abrir; procurar qualquer comando de importar
`.tmx`/`.tbx`. Não existe. Para o dicionário, o usuário pode digitar termo a termo em **Gerenciar**;
para a TM não existe sequer entrada manual — a TM fica vazia para sempre nesse projeto.

**Evidência.** `ProjectsViewModel.cs:43-84`; `NewProjectWindow.axaml:46-51`; `EditorView.axaml:76-87,292-318`;
`ResourceImportService.cs:31-40` (serviço correto, sem chamador pós-criação).

**Critério.** S3-10 (`parcial`): o serviço insere corretamente no projeto atual (testes
`ResourceImportServiceTests.cs:14-76`), mas o evento do critério — "quando o usuário importa ... em
um projeto existente" — não é alcançável na UI. Isto também é a história 2 do `request.md:60`
("Dado que o usuário já criou o projeto, ele tem a opção de importar..."). É o mesmo tipo de lacuna
que o review de S1 marcou como bloqueante (F1).

## 4. Achados não bloqueantes

- **N1 — Estágio 1 da FTS não é restrito a `source` (S3-5).** O `MATCH` roda sobre as duas colunas
  da tabela FTS (`TmRepository.cs:156-166`); um trecho cujo **target** casa com os trigramas entra
  como candidato e só é descartado no estágio 2. O resultado final não muda (o estágio 2 pontua
  contra `source`), mas consome o `LIMIT 120` e pode expulsar um candidato legítimo de `source`.
  Para cumprir o literal, o filtro de coluna precisa prefixar **cada** trigrama do `OR`:
  `source : "abc" OR source : "bcd" …`.
- **N2 — Lacunas de teste que explicam o 115/115 verde.** (a) nenhum teste troca a seleção com
  formulário/confirmação abertos (`GlossaryViewModelTests.cs:54-87`); (b) nenhum teste prova que o
  QA usa o threshold do projeto — `GlossaryThresholdChange_IsPersisted`
  (`EditorViewModelTests.cs:80-89`) só verifica a persistência, não `SegmentQa.Check` com dois
  thresholds; (c) a fronteira `score == threshold` de S3-7 não tem teste (eu a verifiquei por
  probe); (d) `GlossaryMatcher_FindsTermVerbatimAndSuggestsNearMiss` (`WorkbenchQueryTests.cs:91-103`)
  só cobre match verbatim, apesar do nome; (e) o caminho **Usar** da sugestão de TM
  (`EditorViewModel.ApplySuggestion`, `:572-580`) não é testado.
- **N3 — O teste do "exact bypass" não observa o bypass.** `TmSearch_ExactMatchBypassesTheThreshold`
  (`WorkbenchQueryTests.cs:47-59`) continuaria passando sem a linha
  `candidateNormalized == normalized ? 1.0 : …` (`TmRepository.cs:64-66`), porque
  `TextSimilarity.Score` normaliza os dois lados e também devolve 1.0 para textos normalizados iguais.
  O que o teste realmente fixa é a fronteira `>=` em threshold 1.00 (uma implementação com `>`
  falharia) — válido, mas não prova o ramo de bypass, que é redundante para o score (a igualdade
  normalizada já pontua 1.0) e só importa como documentação da intenção.
- **N4 — Percentual arredonda para o inteiro mais próximo na exibição.** `$"{Score * 100:0}%"` (`WorkbenchItems.cs:26,38`)
  mostraria `100%` para um score 0,995 (não exato) ao lado de um match exato 1.0; `0,699` mostra `70%`.
  Como a UI mostra percentual inteiro, isso é inevitável, mas um `99%`/`-` para <1,0 evitaria
  sugerir exatidão.
- **N5 — Granularidade/estado do threshold.** A UI oferece 7 presets de TM e 3 de dicionário
  (`EditorViewModel.cs:147-163`), mas o serviço aceita qualquer valor na faixa: um projeto com
  `tm_threshold = 0.75` (ou `glossary_threshold = 0.82`) mostra `70%`/`85%` no combo e usa 0,75/0,82
  no matcher (`EditorViewModel.cs:114-118` — fallback para o default). Além disso, a mensagem de
  rejeição "fora da faixa" (`:315-319`, `:333-337`) é inalcançável pela UI, já que o combo só tem
  valores válidos; o critério S3-8 pede "rejeitado com mensagem".
- **N6 — Dicionário inacessível em projeto sem capítulo.** Todo o painel direito (incluindo
  **Gerenciar**) está dentro de `IsVisible="{Binding HasSegments}"` (`EditorView.axaml:257`), e o
  estado vazio cobre o grid (`:382-397`). Um projeto recém-criado não tem como cadastrar termos antes
  de importar um capítulo. S3-1/2 não exigem esse caminho, mas é o mesmo tipo de buraco do S3-10.
- **N7 — Regra de termo curto ignora threshold > 0,90 vindo de chamador direto.**
  `GlossaryMatcher.cs:62` usa `ShortTermThreshold` (0,90) em vez de `Math.Max(threshold, 0.90)`;
  como `ProjectSettingsService` limita a 0,90, hoje é inofensivo, mas a API pública aceita 0,95 e
  afrouxaria a regra do critério 4.
- **N8 — Sem unicidade de `source` por projeto.** `glossary_entries` não tem `UNIQUE(project_id,
  source)` (`AppDatabase.cs:191-197`) e o bug B1 produz duas linhas com o mesmo `source`; a lista
  (`GetByProject`, `GlossaryRepository.cs:62-89`) não deduplica. Não é critério de S3, mas torna a
  corrupção de B1 mais confusa de diagnosticar.
- **N9 — `GlossaryWindow` sem estado vazio.** A janela de um projeto sem termos mostra um `ListBox`
  em branco, sem frase/estado vazio — o `DESIGN-SYSTEM.md:95` ("Estados vazios escritos ... não
  apenas área em branco") vale para toda tela nova.
- **N10 — Comentário XML deslocado.** `EditorViewModel.cs:221` documenta `WrapSelection` mas decora
  `Shell`; o comentário já estava deslocado antes de `bdbba4f` (apontava para `ExportTxt`) e o
  commit S3-3 o deixou sobre uma propriedade não relacionada.
- **N11 — `OnManageGlossary` é `async void` sem `try/catch`** (`EditorView.axaml.cs:39-55`): uma
  exceção de `ShowDialog`/construção da janela vira exceção não tratada. Baixo risco, mas é o mesmo
  padrão que o review de S2 apontou no paste handler.
- **N12 — `New` durante uma edição descarta o texto sem confirmação** (`GlossaryViewModel.cs:56-66`);
  pequeno, mas coerente com o tema de perda silenciosa de B1/B2.

## 5. O que foi verificado

- **Git.** `HEAD = 269b340`; `git status --porcelain` vazio no início (no fim, só este review não
  rastreado). Fatia S3: `8cc3d58`, `37574ef`, `bdbba4f`, `8e4f66a`, `d343fad`. Li os diffs de
  `8cc3d58`, `37574ef`, `bdbba4f` e `d343fad`, mais o stat e os testes de `8e4f66a`, e o `269b340`
  (S2, fora do escopo). Nenhum arquivo de código/teste foi modificado; o único arquivo que
  escrevi é este review.
- **Build.** Rodei o comando prescrito:
  `dotnet build "LiteraryTranslator.slnx" --no-restore -p:UseSharedCompilation=false -nodeReuse:false -maxcpucount:1 -v:m`
  → **exit 1**, `MSB3883: Access to the path '\\.\pipe\LOCAL\dotnet_…' is denied` **no projeto de
  testes**. `LiteraryTranslator.Core`, `LiteraryTranslator` e `LiteraryTranslator.Desktop` foram
  compilados/verificados na mesma invocação (11:22). É a limitação de named pipe já documentada
  (`STATE.md:143-145`, `LESSONS.md` §1), não um erro de código.
- **Testes — resultado real, mas por runner in-process.** O comando prescrito
  `dotnet test … --no-build` **abortou antes de qualquer teste**:
  `Falha ao iniciar o host de teste … System.UnauthorizedAccessException: Access to the path
  '\\.\pipe\LOCAL\dotnet_…' is denied` (exit 1). Como o host não sobe, compilei com `csc` um runner
  de reflexão (`C:\Users\Vitor\AppData\Local\Temp\…`, fora do repo), carreguei
  `tests/LiteraryTranslator.Tests/bin/Debug/net10.0/LiteraryTranslator.Tests.dll` e invoquei cada
  `[Fact]` (instanciando a classe, aguardando `Task`, descartando `IDisposable`). Antes, copiei para
  a pasta de testes os `LiteraryTranslator.dll`/`LiteraryTranslator.Core.dll` recém-compilados de
  HEAD (11:22), porque a cópia em `tests/.../bin` era de 11:20 (antes do `269b340`, que só muda XAML
  do `EscapingTextBox`). A `LiteraryTranslator.Tests.dll` é de 11:20:39, posterior ao fonte de teste
  mais novo (11:08:38). Resultado:
  **`TOTAL=115 PASSED=115 FAILED=0 SKIPPED=0`** (exit 0). Contagem estática confere: 115 `[Fact]`,
  0 `[Theory]`, 0 `Skip`.
- **Probes de comportamento** (mesmas assemblies de HEAD, sem alterar o repo):
  - `GlossaryMatcher`: `cão`/`cão` → 1; `cão`/`cai` → 0; `casa`~`caza` = 0,8667 → 1 com threshold
    0,85 e 0 com 0,90; `mar`/`Maravilha` → 0; `mar`/`O mar calmo.` → 1; label 0,8667 → `87%`.
  - `TmRepository`: fronteira `score == threshold` (0,75) → sugere; `0,75+1e−9` → não;
    `0,75−1e−9` → sugere; exato com threshold 1,00 → 1 resultado score 1; fuzzy com 1,00 → 0.
  - `GlossaryViewModel`: repros de **B1** (editar `moor`, selecionar `lord`, salvar → `lord`
    sobrescrito e duas linhas `moor`) e **B2** (pedir exclusão de `moor`, selecionar `lord`,
    confirmar → `lord` apagado). Os probes chamam exatamente os comandos que os botões chamam e
    escrevem em `SelectedEntry`, a mesma propriedade ligada em TwoWay ao `SelectedItem` do
    `ListBox` (`GlossaryWindow.axaml:16-17`), então o caminho é o do clique na lista.
- **Não feito.** Não iniciei a GUI/Avalonia; B1/B2 são reprodutíveis no ViewModel e a interatividade
  da lista é verificável no XAML. Não rodei `-t:Rebuild`.

## 6. Doc drift encontrado

- **README.md:17 e STATE.md:54-56** descrevem o flyout `⚙` como "(debounce, segmentação, threshold da
  TM)" e omitem o **threshold do dicionário**, adicionado por `37574ef` (`EditorView.axaml:135-147`;
  `DESIGN-SYSTEM.md:116` já está correto).
- **STATE.md:168-176** marca S3-1..S3-4 `[x]` e a linha de S3-3 diz "listar/criar/editar/excluir com
  confirmação"; os bugs B1/B2 fazem a edição e a exclusão atingirem o termo errado, então o checklist
  superestima o comportamento entregue (mesmo padrão do drift D2 apontado no review de S2).
- **STATE.md:31 (AD-025)** e **README.md:19** descrevem o threshold do dicionário e a janela de
  termos corretamente no papel; **STATE.md:32 (AD-026)** diz "deleting requires an inline
  confirmation in the same window" — verdade, mas a confirmação não está vinculada ao termo
  confirmado (B2).
- **README.md:14** só menciona "importar vários arquivos TMX/TBX **na criação**"; é consistente com o
  código, mas não registra que a importação em projeto existente (S3-10 / `request.md:60`) não
  existe. O texto de "O que já funciona" não mente, mas o checklist de S3 em `STATE.md` implica a
  fatia completa.
- **`DESIGN-SYSTEM.md:95`** exige estado vazio escrito para tela nova; a `GlossaryWindow` não tem
  (N9).
- **`src/LiteraryTranslator/ViewModels/EditorViewModel.cs:221`** — comentário XML de `WrapSelection`
  colado em `Shell` (pré-existente, agravado por `bdbba4f`).
- Sem drift em `README.md:54` / `STATE.md:176`: "115 testes" confere com a execução.

---

## Re-review (2026-12-05)

**Scope.** HEAD `388339e` — fix pass `eb9d6bb` (B1/B2), `751fa30` (B3), `0c5f02e` (S3-5) and
`388339e` (docs + this review). Working tree clean at the start; no source edit in this pass; the
original review above is unchanged. I re-ran both original repros against the HEAD assemblies,
exercised the resource import end-to-end (TMX + TBX, including a project that shares another's
glossary) and inspected/invoked the new FTS stage-1 query.

**VEREDITO: APROVADO.** B1, B2 and B3 are closed in code with tests, and S3-5's FTS is now
source-only. No blocking finding remains. Remaining items are non-blocking (N13–N17 and the
original N3–N12), the most relevant being that a project with **zero chapters** still hides the
`⋯` (the whole workbench is behind `HasSegments`) — the import becomes reachable as soon as a
chapter exists.

### Per-finding status

| Finding | Status | Evidence |
| --- | --- | --- |
| B1 — edit saves over another term (S3-2) | **corrigido** | `_editingEntry` captured in `Edit()` (`GlossaryViewModel.cs:88-96`) and used by `Save()` (`:115-132`); list disabled while editing (`IsListEnabled`, `:52-54,179`; `GlossaryWindow.axaml:19`); test `Edit_ChangingSelectionDuringEdit_UpdatesTheCapturedTerm` (`GlossaryViewModelTests.cs:70-85`); probe: edit `moor`→`MOURO`, select `lord`, save → `moor=MOURO`, `lord=senhor`; New→select→Save creates instead of overwriting (count 2). |
| B2 — confirmation deletes another term (S3-2) | **corrigido** | `_pendingDelete` captured in `RequestDelete()` (`GlossaryViewModel.cs:141-152`), used by `ConfirmDelete()` (`:154-168`); the prompt names the pair (`DeletePrompt`, `:150`; `GlossaryWindow.axaml:66-68`); test `Delete_ChangingSelectionAfterRequest_DeletesTheRequestedTerm` (`GlossaryViewModelTests.cs:87-102`); probe: prompt `Excluir “moor” → “MOURO”?`, select `lord`, confirm → `lord` remains, `moor` gone. |
| B3 — no TMX/TBX import in an existing project (S3-10) | **corrigido** (ressalva N13) | `EditorViewModel.ImportResources` (`EditorViewModel.cs:217-229`) + menu item (`EditorView.axaml:81`) + picker handler (`EditorView.axaml.cs:123-163`); test `ImportResources_AddsTheTmxUnits` (`EditorViewModelTests.cs:80-106`); probe: TMX → 1 unit and `TmSuggestions` 100%, TBX → 1 term and `GlossaryHits` `shops→lojas`, linked-glossary import lands on the owner (`ownerTerms=1`), unknown extension fails cleanly, no-chapter import does not crash. |
| S3-5 — FTS stage 1 on `source` only | **corrigido** | query now `source : "…"` per trigram (`TmRepository.cs:151-154`); reflection probe of `FetchCandidates` for `hello world`: candidates = [`hello world`, `hello worlds`], the unit whose **target** is `hello world` excluded; `Search` still returns 1.0 + 0.9167 and all TM tests pass. |
| Residuals | — | N13 zero-chapter entry point; N14 no import feedback; N15 multi-file partial import; N16 stale `_pendingDelete` after New/Edit; original N3–N8 and N10–N12 remain (N9 resolved by the empty state; N2 partial: B1/B2/B3 tests added, but QA threshold / S3-7 boundary / TBX-through-VM remain untested). |

### New non-blocking findings

- **N13 — A project with zero chapters still has no resource-import entry point.** The `⋯` (and the
  whole workbench, including `Gerenciar` and `⚙`) is inside `IsVisible="{Binding HasSegments}"`
  (`EditorView.axaml:58`), and the empty state covers it (`:382-398`). `ImportResources` itself works
  without a chapter (probe), and after the first chapter the command is reachable; the residual is
  the same workbench-wide gating already recorded as N6 (accepted for S3-1/2/3), not a defect of
  `751fa30`.
- **N14 — The resource import is silent.** `ImportResources` returns `ResourceImportResult` but
  drops the counts; the view only clears/sets `ErrorMessage` (`EditorView.axaml.cs:146-162`). Project
  creation shows "Importado: N memórias e M termos" (`ProjectsViewModel.cs:79`); the editor shows
  nothing, so an import that matches no visible segment/term looks like a no-op. A status hint with
  the counts would close it.
- **N15 — Multiple-file import is not atomic.** `OnImportResources` imports in order and stops on
  the first failure (`EditorView.axaml.cs:146-160`); earlier files stay. Same behavior as creation
  (`ProjectsViewModel.cs:66-78`); S5 owns the all-or-nothing contract, but the UI could say so.
- **N16 — `_pendingDelete` survives `New()`/`Edit()`.** Both switch the confirmation card off
  (`IsConfirmingDelete = false`) without clearing `_pendingDelete` (`GlossaryViewModel.cs:68-96`); a
  programmatic `ConfirmDeleteCommand` then deletes the stale term (probe: request→New→confirm
  removed the entry, count=0). Not reachable through the current XAML (the card is hidden and any
  `RequestDelete` re-captures), but the VM state is inconsistent — clear it in `New`/`Edit` and add
  a VM test.
- **N17 — Test gaps around the fixes.** The two new glossary tests set `SelectedEntry` directly
  (fine, the VM must survive it; the now-disabled `ListBox` binding is untested); there is no test
  for `HasEntries`/the window empty state, for TBX through `EditorViewModel.ImportResources`, for
  the TM panel refresh after import, or for a zero-chapter import. My probes cover the behavior;
  tests would pin it. Original N2(b) — QA does not prove it uses the project glossary threshold —
  is still open.
- The original **N3** (exact-bypass test redundancy), **N4** (percent rounding), **N5** (threshold
  presets and the unreachable out-of-range message), **N6** (glossary unreachable with no
  chapters), **N7** (short-term rule vs. threshold >0.90), **N8** (no source uniqueness), **N10**
  (stale doc comment, now at `EditorViewModel.cs:235`), **N11** (`async void` handlers, now also
  `OnImportResources`) and **N12** (New discards edits) remain non-blocking.

### What I verified at HEAD

- **Git.** `HEAD = 388339e`; clean tree. `git diff 269b340..HEAD --stat` shows only the three fix
  commits, the docs and the committed review (12 files). The S3-5 fix is 4 lines in `TmRepository`;
  B1/B2 are `GlossaryViewModel` + `GlossaryWindow` + two tests; B3 is `EditorViewModel` +
  menu/handler + one test. No source edit in this pass; the only file written is this section.
- **Build.** The prescribed command **still fails in this sandbox**:
  `MSB3883 … '\\.\pipe\LOCAL\dotnet_…' is denied`, this time in
  `LiteraryTranslator.Core.csproj` (CSC was invoked there); exit 1. This is the known named-pipe
  confinement (`LESSONS.md` §1), not a code error. The checked-out binaries are from HEAD:
  `LiteraryTranslator.Core.dll` / `LiteraryTranslator.dll` / `LiteraryTranslator.Tests.dll` =
  11:35:32 / 11:35:36 / 11:35:40, newer than the newest source (`TmRepository.cs` 11:35:03); the
  lead's local build is 0/0.
- **Tests — executed, but not through the `dotnet test` host.** `dotnet test … --no-build` still
  aborts before any test (`System.UnauthorizedAccessException` on the named pipe, exit 1). I re-ran
  the in-process reflection runner over the HEAD `LiteraryTranslator.Tests.dll`:
  **`TOTAL=118 PASSED=118 FAILED=0 SKIPPED=0`** (exit 0). Static count: 118 `[Fact]`, 0 `[Theory]`,
  0 `Skip`. New tests observed passing: `Edit_ChangingSelectionDuringEdit_UpdatesTheCapturedTerm`,
  `Delete_ChangingSelectionAfterRequest_DeletesTheRequestedTerm`,
  `ImportResources_AddsTheTmxUnits`.
- **Regressions.** None observed. `OnKeyDown` and the `Ctrl+O`/`Ctrl+E`/`Ctrl+Shift+E` paths are
  unchanged; the new menu item only adds a `Click` handler. The `GlossaryWindow`'s new
  `IsEnabled`/empty-state bindings compile in the 11:35 UI dll and the VM flags behave as bound.
  Every TM search test (exact, normalized exact, short source, >120 candidates, threshold,
  ordering, other projects) passes with the source-only FTS, and the reflection probe shows the
  target-only unit is no longer a candidate.
- **Probes.** `GlossaryViewModel`: B1/B2 and the N16 sequence; `HasEntries`/`IsListEnabled`
  transitions (empty → New(false) → Save(true) → Edit(false) → Cancel(true) → RequestDelete(false)
  → Cancel(true)); prompt text with the named pair. `EditorViewModel`: TMX/TBX import (counts,
  suggestions, hits, linked owner, unknown extension, no chapter). `TmRepository`: private
  `FetchCandidates` via reflection confirms source-only candidates (target-only excluded, fuzzy
  source included) and `Search` scores 1.0/0.9167.
- **Not done.** No Avalonia GUI; the `IsEnabled`/empty-state bindings were checked in XAML plus the
  VM flags, not on screen. `-t:Rebuild` not run.

### Doc drift at HEAD

- Resolved from the original review: `README.md:17` now lists the dictionary threshold and the
  resource import; `DESIGN-SYSTEM.md:106` says FTS "sobre `source`"; the `GlossaryWindow` now has an
  empty state (`GlossaryWindow.axaml:36-39`), closing the `DESIGN-SYSTEM.md:95` drift.
- `STATE.md:70-72` ("Review: `review-s1.md` e `review-s2.md` …") was not extended with S3; the S3
  review is recorded only in the S3 sub-tasks block (`:177-179`), which still lacks this re-review's
  verdict. `STATE.md:177-179` says the fix pass added the three commits "(118 testes)" — matches.
- `EditorViewModel.cs:235` still has the `WrapSelection` summary above `Shell` (original N10; the
  line moved from 221 with the B3 insertion).
- `README.md:54` / the "118 testes" claim matches the observed run.
