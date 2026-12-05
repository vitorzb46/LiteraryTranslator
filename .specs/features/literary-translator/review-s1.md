# Review — LiteraryTranslator, slice S1

**VEREDITO: REPROVADO.**

Escopo: `master` em `ce0d9f2` **mais a árvore de trabalho não commitada** (8 arquivos: a UI AD-020
`⋯`/`⚙`, `Controls.axaml`, `Icons.axaml` e quatro docs), contra os critérios de aceitação **S1-1 a
S1-49** de `.specs/features/literary-translator/plan.md` (o plano numera o S1 de 1 a 49; cobri todos,
não só até 25). S1-18/20/21 são julgados contra **AD-018**
(três colunas, ORIGINAL acima de TRADUÇÃO, barra de segmentos), como pedido. S1-26/27 tocam a
tradução por LLM, que é S4; eles são marcados abaixo, mas **não** sustentam o veredito.

O slice implementa quase tudo o que promete e a suíte é real (95 testes, todos `[Fact]`, sem
`[Theory]`), mas **três critérios estão violados na árvore atual** e um deles é uma regressão
introduzida pela mudança não commitada que este review tinha de julgar:

1. **S1-40** — a mudança AD-020 removeu o **percentual** de progresso da tela; sobrou a barra. O
   README e o DESIGN-SYSTEM continuam dizendo "barra e percentual".
2. **S1-14** — em um projeto sem capítulo (o caso do **primeiro** import), a mensagem "O arquivo
   está vazio." é atribuída mas **não aparece**: o único `TextBlock` ligado a `ErrorMessage` mora
   dentro do grid central, que tem `IsVisible="{Binding HasSegments}"`.
3. **S1-11** — vincular o dicionário/TM de um projeto que **já é um vínculo** produz um recurso
   vazio: a resolução do dono é de um nível só.

## 1. VEREDITO

**REPROVADO — S1 não está integralmente atendido na árvore atual.** O caminho principal (importar →
segmentar → editar → autosave → navegar → reabrir) funciona e foi exercitado em runtime nesta
sessão; o que reprova é o percentual de progresso ausente (regressão AD-020), a mensagem de erro de
importação invisível no estado vazio, e o vínculo encadeado de recursos. Nenhum dos três exige
redesenho: são correções localizadas.

## 2. Critérios S1 contra código, testes e runtime

Legenda: **atendido** = implementado e correto; **parcial** = implementado com uma lacuna;
**não** = critério não atendido; **obsoleto** = substituído por decisão (AD-018).

| # | Critério (curto) | Status | Evidência |
| --- | --- | --- | --- |
| 1 | WAL / `synchronous=NORMAL` / `busy_timeout=5000` | atendido | `AppDatabase.cs:40-53`. Probe em runtime: `journal_mode="wal" synchronous=1L busy_timeout=5000L`. Nenhum teste fixa os pragmas (`TrigramSupportTests.cs` só cobre o tokenizer). |
| 2 | Tela "Projetos" lista os projetos persistidos pelo nome | atendido | `ProjectsView.axaml:32-51`, `ProjectsViewModel.cs:32-39`; app inicia e fica vivo (probe de 6 s). Sem driver de GUI, a lista não foi vista. |
| 3 | Fechar/reabrir preserva projetos, capítulos, segmentos, textos e status | atendido | Repositórios leem do SQLite por conexão nova (`RepositoryTests.cs:14-28`, `:71-99`); `EditorViewModel.ReloadChapters` (`:164-183`). |
| 4 | Janela de criação: nome, idiomas, segmentação (padrão Parágrafos), contexto opcional | atendido | `NewProjectWindow.axaml:10-26` (`SelectedIndex="0"`), `NewProjectWindow.axaml.cs:71-83`. |
| 5 | Nome vazio → "O nome do projeto é obrigatório" e não cria | atendido | `NewProjectWindow.axaml.cs:63-69` (string exata), `:75` só fecha depois. |
| 6 | Contexto fixo vazio permitido | atendido | `NewProjectWindow.axaml.cs:80` (`?? string.Empty`), coluna com default `''` (`AppDatabase.cs:162`). |
| 7 | Criar adiciona à lista "Projetos" | atendido | `ProjectsViewModel.cs:43-84` (`Reload()` + `SelectedProject`). Ressalva N6 (seleção). |
| 8 | Opção de importar dicionário e/ou TM ao criar | atendido | `NewProjectWindow.axaml:46-51` (picker múltiplo `.tmx`/`.tbx`), `ProjectsViewModel.cs:60-80`. |
| 9 | Sem importação → dicionário/TM vazios gerados e vinculados | atendido | `ProjectService.cs:21-29`, `ProjectResourceRepository.Ensure`; teste `RepositoryTests.CreateProject_CreatesExplicitEmptyResources`. |
| 10 | Listar dicionários/TMs dos OUTROS projetos para escolha | parcial | `NewProjectWindow.axaml.cs:25-32` lista **projetos** (`ReuseTarget(Id, Name)`), não os recursos; na prática é 1:1 (cada projeto tem 1 dicionário + 1 TM), mas não mostra conteúdo/vazio. |
| 11 | Vincular o recurso selecionado ao novo projeto | parcial | Vínculo direto funciona (`ProjectResourceRepository.cs:16-40`; teste `ReuseResources_LinksDictionaryAndTranslationMemory`), mas **vínculo encadeado quebra** (B3): A←B←C ⇒ C enxerga 0 termos. |
| 12 | Importar `.txt` → lê e abre o Editor segmentado | atendido | `EditorView.axaml.cs:60-103`, `EditorViewModel.cs:185-203`; probe: 2 parágrafos → 2 linhas. |
| 13 | Capítulo vinculado ao projeto; segmentos persistidos | atendido | `ChapterImportService.cs:17-41`; teste `ChapterImport_CreatesSegmentPerParagraph`. |
| 14 | `.txt` vazio/whitespace → mensagem de erro e **não** criar capítulo | parcial | Não cria (`DocumentImporter.cs:40-45` + retorno em `EditorView.axaml.cs:94-99`), mas a mensagem fica **invisível** quando o projeto ainda não tem segmentos (B2). Teste `ReadTxt_EmptyFileFails` cobre só o serviço. |
| 15 | 1 parágrafo → 1 segmento | atendido | `Segmenter.cs:25-36`; `SegmenterTests.Paragraphs_SingleParagraphStaysOne`. |
| 16 | Linha em branco → 1 segmento por parágrafo | atendido | `Segmenter.cs:13`; `SegmenterTests.Paragraphs_SplitsOnBlankLines` (conta e texto exato). |
| 17 | Quebra simples dentro do parágrafo → 1 segmento | atendido | Mesmo regex; `SegmenterTests.Paragraphs_SingleSoftBreakStaysOne` (texto exato com `\n`). |
| 18 | Três colunas, ORIGINAL acima de TRADUÇÃO (AD-018) | atendido | `EditorView.axaml:12` (`272,*,344`), `:157-213` (linhas `*,*` com ORIGINAL em cima). |
| 19 | Origem somente leitura | atendido | `EditorView.axaml:166-171` (`IsReadOnly="True"`). |
| 20 | Barra de segmentos com original e tradução de cada segmento (AD-018) | atendido | `EditorView.axaml:25-52` (Source e Target por linha). |
| 21 | Selecionar linha carrega o segmento pelo mesmo caminho, com flush antes (AD-018) | atendido | `OnSelectedRowChanged` (`EditorViewModel.cs:236-252`) → `FlushNow()` → `LoadCurrent()`; `MoveAsync` usa `LoadCurrent`. |
| 22 | Digitar atualiza o segmento em tela e agenda o autosave | atendido | `EditorViewModel.cs:254-271`; probe: após digitar, `SaveState="Salvando…"`. |
| 23 | Autosave com debounce de 1500 ms | atendido | `Project.cs:11`/`AppDatabase.cs:163` (1500), `EditorViewModel.cs:110-114`; probe: gravação ocorre após ~1,5 s. Testes fixam só as constantes e a persistência da troca (`DebounceChange_IsPersisted`). |
| 24 | Debounce expira → grava e mostra "Salvo" | atendido | `AutosaveCoordinator.Schedule/Fire` (`:59-70`, `:186`); probe: alvo gravado após 2,2 s. O rótulo "Salvo" é postado ao dispatcher (`EditorViewModel.cs:659-667`), que não roda no probe. |
| 25 | Anterior/Próxima → flush e então mostrar o próximo | atendido | `MoveAsync` (`EditorViewModel.cs:370-387`); teste `Navigation_FlushesTheCurrentSegment`; probe: `stored0="Olá A!"`. |
| 26 | Flush em navegação, fechamento **e antes da LLM** | parcial | Navegação (`:377`) e fechamento (`MainWindow.axaml.cs:10-18`) ok; não existe ação de tradução (S4) para o terceiro gatilho. |
| 27 | Gravar antes de chamar a LLM | não | Não existe ação de tradução/LLM nesta fatia (S4). Sem caminho para verificar. |
| 28 | Flush final de tudo que está pendente ao fechar | atendido | `MainWindow.axaml.cs:10-18` → `FlushActiveEditor` → `FlushOnce`; o coordenador guarda um pendente por vez e a navegação sempre esvazia antes de trocar. |
| 29 | "Salvando…" enquanto há alteração não salva | atendido | `AutosaveCoordinator.cs:67-69` (Saving no `Schedule`); teste `Schedule_RaisesSavingWhilePending`; probe: hint "Salvando…" imediatamente após digitar. |
| 30 | Falha do autosave → "Erro ao salvar" e manter o texto | atendido | `EditorViewModel.cs:649-667` + `AutosaveCoordinator.cs:155-162` (mantém `_pendingSave`); teste `Flush_ReportsErrorWhenSaveThrows`/`FlushAsync_AfterMaxAttemptsKeepsPending`. |
| 31 | Debounce configurável nas preferências, 500–2000 ms | atendido | Flyout `⚙` (`EditorView.axaml:97-103`) com 500/1000/1500/2000 (`EditorViewModel.cs:134`), persistido (`ProjectSettingsService.cs:15-24`; `EditorViewModelTests.DebounceChange_IsPersisted`). Ressalva N4 (só 4 valores; inacessível sem capítulo). |
| 32 | Debounce fora da faixa é rejeitado e o valor anterior fica | atendido | `EditorViewModel.cs:321-342` restaura `_project.AutoSaveDebounceMs`; `ProjectSettingsService.cs:15-24`; `ProjectSettingsServiceTests.InvalidDebounce_IsRejectedAndKeepsStoredValue`. Na UI o ComboBox impede digitar valor fora da faixa. |
| 33 | Kill/crash → perde no máximo 2 s | atendido | WAL+NORMAL (`AppDatabase.cs:40-53`), debounce padrão 1500 ≤ 2000; probe dos pragmas. Sem teste de kill real — nenhum teste cobre recuperação após crash. |
| 34 | Segmento navegado fica íntegro ao reabrir | atendido | `MoveAsync` aguarda `FlushAsync` antes de trocar; teste `Navigation_FlushesTheCurrentSegment`; probe. Lacuna em N5 (falha de escrita durante a navegação). |
| 35 | Status ∈ `empty\|draft\|translated\|needs_review\|approved` | atendido | `SegmentStatus.cs:3-31`; round-trip testado só para `draft` (`RepositoryTests.cs:89-98`). |
| 36 | Import cria segmentos `empty` | atendido | `ChapterImportService.cs:28-37`; teste `ChapterImport_CreatesSegmentPerParagraph` (asserta `Empty`). |
| 37 | Digitar em destino vazio → `draft` | atendido | `SegmentEditing.cs:11-19`; `EditorViewModelTests.Typing_FromEmptyBecomesDraft`; probe (`status=Draft`). |
| 38 | Limpar o destino → `empty` | atendido | `SegmentEditing.cs:13-16`; `SegmentEditingTests.EmptyText_BecomesEmpty`. |
| 39 | Controle de status persiste o novo status | atendido | `EditorViewModel.cs:302-315` → `ScheduleSave` → `UpdateTarget`; sem teste de ViewModel para este caminho (só o `UpdateTarget` do repositório). |
| 40 | Barra **e** percentual de progresso, arredondado para baixo | **parcial** | A barra existe (`EditorView.axaml:218`); o percentual **não é exibido** em lugar nenhum — `ProgressLabel` é calculado (`EditorViewModel.cs:621`) e não é ligado a nenhum `TextBlock` (B1). O piso está correto (`ProgressCalculator.cs:18`) e testado (`Progress_FloorsInsteadOfRounding`). |
| 41 | Capítulo com 0 segmentos → progresso 0% | parcial | `ProgressCalculator.cs:10-13` retorna 0 e é testado, mas com 0 segmentos o workbench inteiro (inclusive a barra) é substituído pelo estado vazio (`EditorView.axaml:57` e `:363-376`), então "0%" não aparece. |
| 42 | Ctrl+Z desfaz a última edição | atendido | `EditorView.axaml:204-208` + `UndoStack`; probe: undo após o autosave devolve `"um"`. `UndoStackTests` cobrem a pilha. |
| 43 | Ctrl+Y **ou** Ctrl+Shift+Z refaz | atendido | Ambos ligados (`EditorView.axaml:206-207`); probe: redo devolve `"dois"`. |
| 44 | Autosave preserva a pilha e grava só o segmento atual | atendido | `ScheduleSave` captura `id/target/status` (`EditorViewModel.cs:582-599`); nada toca `_undo`; probe: undo válido depois do autosave. |
| 45 | Navegar reinicia a pilha | atendido | `LoadCurrent` → `_undo.Reset` (`EditorViewModel.cs:432`); probe: após "Próxima", undo não altera o novo segmento. |
| 46 | Tema escuro em toda a interface | atendido | `ThemeService.cs:8-21`, tokens Light/Dark (`Tokens.axaml:20-96`); probe: toggle muda para "Escuro". Sem verificação visual nesta sessão. |
| 47 | Tema claro em toda a interface | atendido | Mesmo caminho; variante Light nos tokens. |
| 48 | Nunca escolheu → tema do SO | atendido | `ThemeService.Apply(_)` → `ThemeVariant.Default` (`ThemeService.cs:19`); probe: `ThemeLabel="Sistema"` sem escolha salva. |
| 49 | Escolha persiste e reaplica | atendido | `MainWindowViewModel.cs:101-127` (`app_settings`); probe: shell novo reabre em "Escuro". |

## 3. Blocking findings

### B1 — S1-40: o percentual de progresso desapareceu na mudança não commitada (AD-020)

**Sintoma.** O rodapé mostra contador, barra e "Salvo"; não há número de progresso em lugar nenhum.
`ProgressLabel` ("Progresso: N%") continua sendo calculado, mas o `TextBlock` que o exibia foi
removido pelo diff da árvore de trabalho e nada tomou o lugar.

**Repro.** Abrir um capítulo e marcar um segmento como "Traduzido": a barra enche; procurar o
percentual na tela — não existe.

**Evidência.** `git diff` de `src/LiteraryTranslator/Views/EditorView.axaml` (remove
`<TextBlock Text="{Binding ProgressLabel}" …>`); arquivo atual `EditorView.axaml:215-220` sem
`ProgressLabel`; `EditorViewModel.cs:621` calcula o valor; `grep ProgressLabel src` só encontra a
atribuição. `README.md:23` e `.specs/DESIGN-SYSTEM.md:104` afirmam "barra e percentual".

**Critério violado.** S1-40 ("exibir uma barra **e um percentual** de progresso").

**Correção sugerida.** Recolocar `ProgressLabel` (ou `{Binding ProgressPercent}` + "%") no rodapé —
cabe ao lado da barra, que já usa `Width="120"`.

### B2 — S1-14: a mensagem de erro do import não aparece no estado vazio

**Sintoma.** Projeto recém-criado, sem capítulos: o botão "Importar capítulo" abre o picker; um
`.txt` vazio (ou ilegível) faz o app **não criar nada e não mostrar nada**. O usuário clica e a tela
não muda.

**Repro.** Criar um projeto, abrir, importar um `.txt` de 0 bytes (ou só espaços). `ErrorMessage` é
preenchida, mas invisível. O mesmo vale para um formato não suportado.

**Evidência.** `EditorView.axaml.cs:94-99` (`viewModel.ErrorMessage = result.Error; return;`); o único
`TextBlock` ligado a `ErrorMessage` está em `EditorView.axaml:236-237`, dentro do grid
`Grid.Column="1" … IsVisible="{Binding HasSegments}"` (`:57`); o estado vazio (`:363-376`) não exibe
erro. Probe de runtime: `EMPTY project: hasSegments=false hasError=true error="O arquivo está vazio."`
— estado correto no ViewModel, invisível na tela. O teste `ReadTxt_EmptyFileFails` cobre só o serviço.

**Critério violado.** S1-14 ("exibir mensagem de erro e NÃO criar o capítulo").

**Correção sugerida.** Mover o `TextBlock` de erro para fora do grid que depende de `HasSegments` (ou
repeti-lo no estado vazio).

### B3 — S1-11: vínculo encadeado de dicionário/TM fica vazio e órfão

**Sintoma.** A tem um termo; B é criado reutilizando o dicionário de A; C é criado reutilizando o
dicionário de B. O dicionário de B mostra 1 termo; o de C mostra 0. Pior: termos criados em C são
gravados com `project_id = B`, que ninguém lê (B resolve o dono para A).

**Repro.** Ponta a ponta no probe desta sessão (`dotnet fsi`, banco temporário):
`CHAIN glossary count: A=1 B=1 C=0`. Na UI: "Novo projeto" → reutilizar dicionário de B (que já
reutiliza A) → abrir C → painel DICIONÁRIO vazio.

**Evidência.** `ProjectService.cs:25-26` grava como dono o **projeto selecionado**
(`reuseGlossaryFromProjectId ?? project.Id`), não o dono do recurso dele;
`ProjectResourceRepository.GetOwner` (`:32-40`), `GlossaryRepository.ResolveOwner` (`:85-92`) e
`TmRepository.ResolveOwner` (`:95-102`) resolvem **um nível só**. Teste
`ReuseResources_LinksDictionaryAndTranslationMemory` só cobre o vínculo direto.

**Critério violado.** S1-11 ("vincular o recurso selecionado ao novo projeto"); afeta também a lista
de S1-10, que oferece projetos encadeados sem aviso.

**Correção sugerida.** Resolver o dono até o fim (com guarda de ciclo) ao gravar
`project_resources.owner_project_id`, ou em `ResolveOwner`.

## 4. Non-blocking findings

- **N1 — Árvore suja contra o que o STATE declara.** `.specs/STATE.md:55` diz "**WIP:** limpo
  (nada não commitado)"; `git status` mostra 8 arquivos modificados (a UI AD-020 e 4 docs). Pela
  regra do processo, a mudança não está entregue até ser commitada.
- **N2 — Estado obsoleto no STATE sobre a importação na criação.** `.specs/STATE.md:62-63` diz "F1 é parcial
  (um arquivo TMX ou TBX por criação)"; o código aceita vários (`NewProjectWindow.axaml.cs:35-59`,
  `ProjectsViewModel.cs:60-80`). O próprio STATE se contradiz em `:57-58` ("8/9/10/11 parciais") vs
  `:103-105` ("resolvidos").
- **N3 — Comentário de código obsoleto.** `EditorViewModel.cs:18` — "the per-project override needs a
  schema column and is still pending": a coluna existe desde AD-017 e o override está implementado.
- **N4 — Preferências só existem com capítulo aberto.** O `⚙` está no grid do workbench
  (`EditorView.axaml:57`); projeto sem capítulo não tem como ajustar debounce/segmentação/threshold.
  S1-31 não exige acesso antes do primeiro capítulo, mas a legenda "aplica-se a capítulos novos" só
  é útil justamente ali.
- **N5 — Falha de escrita durante a navegação pode perder a edição anterior.** `MoveAsync` continua
  para o próximo segmento mesmo quando `FlushAsync` esgota as tentativas (`EditorViewModel.cs:377`);
  o pendente fica em `_pendingSave` (`AutosaveCoordinator.cs:155-162`) e um `Schedule` seguinte o
  substitui (o coordenador tem um slot só). Em condição de erro de I/O, S1-34 fica em risco.
- **N6 — Seleção após criar projeto.** `ProjectsViewModel.CreateProject` chama `Reload()` (que limpa
  a coleção e zera `SelectedProject`) e depois atribui a instância criada, que não está na coleção;
  a linha pode não aparecer selecionada e "Abrir" não abrir até o usuário clicar.
- **N7 — Corrida do rótulo "Salvo".** `SetSaveState` chamado da thread do timer faz
  `Dispatcher.UIThread.Post` (`EditorViewModel.cs:659-667`): um "Salvo" enfileirado pode sobrescrever
  um "Salvando…" de uma digitação mais nova, por um instante. O caminho normal (digitar) mostra
  "Salvando…" corretamente (probe).
- **N8 — Código morto.** `GlossaryRepository.CloneFromProject` (`:70-83`),
  `TmRepository.CloneFromProject` (`:80-93`) e `SegmentRepository.UpdateStatus` (`:93-102`) não têm
  chamador em `src`. Ícones `IconChevronDown`/`IconDownload` (`Icons.axaml`) são declarados e não
  usados.
- **N9 — Coluna `projects.theme` morta e agora reescrita.** `OnDebounceMsChanged` grava
  `_project.Theme` ("System") via `UpdatePreferences` (`EditorViewModel.cs:338`); o tema real vive em
  `app_settings`. `ProjectRepository.UpdatePreferences` só tem esse chamador.
- **N10 — Importação na criação não é atômica.** Um arquivo inválido no meio de vários deixa os
  anteriores importados e mostra só o último erro (`ProjectsViewModel.cs:66-79`). S1-8 não pede
  rollback, mas o resultado é meio-importado sem aviso.
- **N11 — Cobertura de teste estreita em critérios de UI.** Sem teste que falhe se: os pragmas
  mudarem (S1-1), o tema não persistir (49), o status não for salvo pelo ComboBox (39), o undo não
  for religado à navegação (45 — só a pilha é testada), ou o percentual desaparecer (40). A maior
  parte desses foi verificada por probe de runtime nesta sessão, não pela suíte.

## 5. What I verified

**Git.** `master` em `ce0d9f2e4f7aa43305b0d92730e4fb3368fe7a3d`, em dia com `origin/master`;
`git status --short` = 8 arquivos modificados, 0 não rastreados; `git diff` completo lido (UI AD-020
+ 4 docs); todos os hashes citados no STATE existem.

**Build.** `dotnet build "LiteraryTranslator.slnx" --no-restore -p:UseSharedCompilation=false
-nodeReuse:false -maxcpucount:1 -v:m` → **"Compilação com êxito. 0 Aviso(s) 0 Erro(s)"**, 1,06 s.
**Ressalva honesta:** foi incremental e **não compilou nada** (falso verde do `LESSONS.md` §1). Não
consegui forçar uma compilação real: um projeto de teste fora do repo falhou em
`Microsoft.CSharp.Core.targets … error MSB3883 … Access to the path '\\.\pipe\LOCAL\dotnet_…' is
denied` — este sandbox não compila. O que sustenta o build é o timestamp: os binários
(09:46:30/09:46:35) são mais novos que todos os fontes modificados (o mais novo, `EditorView.axaml`
09:44:09), então a árvore atual compilou de fato às 09:46; eu não a recompilei.

**Testes.** `dotnet test … --no-build` **não rodou**: `Falha ao iniciar o host de teste …
`UnauthorizedAccessException`: Access to the path '\\.\pipe\LOCAL\dotnet_…' is denied`
(duas tentativas; o `testhost` precisa de named pipes que o `workspace-write` bloqueia, e a
escalação para `danger-full-access` não está disponível nesta sessão). Como substituto, executei as
95 `[Fact]` do assembly já compilado **in-process** (`dotnet fsi`, mesmo processo, sem testhost):
`Discovered 95 facts.` / `Passed: 95/95` em 4,1 s, 0 falhas. O número bate com a contagem estática
(95 `[Fact]`, 0 `[Theory]`).

**Runtime (probes em `dotnet fsi` sobre os assemblies compilados, banco temporário).**
- Pragmas: `journal_mode="wal" synchronous=1L busy_timeout=5000L foreign_keys=1L` (S1-1).
- Editor: 2 parágrafos → 2 linhas; digitar → `Salvando…`; após 1,5 s → `target="Olá A" status=Draft`
  (S1-22/23/24/29/36/37).
- "Próxima" grava na hora (`stored0="Olá A!"`), "Anterior" mostra o texto persistido (S1-25/34).
- Undo depois do autosave devolve `"um"`, redo devolve `"dois"`, e após navegar o undo não mexe no
  segmento novo (S1-42/43/44/45).
- Tema: "Sistema" → toggle → "Escuro" → shell novo reabre "Escuro" (S1-46/47/48/49).
- Estado vazio: `hasSegments=false hasError=true error="O arquivo está vazio."` (B2).
- Vínculo encadeado: `A=1 B=1 C=0` (B3).
- App: `LiteraryTranslator.Desktop.exe` iniciado, **vivo após 6 s**, encerrado; hash SHA-256 de
  `%LocalAppData%\LiteraryTranslator\library.db` idêntico antes/depois (não alterei dados do usuário).

**Não verificado.** O comportamento visual (render dos dois temas, posição do `⋯`/`⚙`, menu abrindo)
e os atalhos `Ctrl+O`/`Ctrl+E`/`Ctrl+Shift+E` no teclado real: não há driver de GUI nesta sessão. O
handler existe (`EditorView.axaml.cs:14-37`) e o `KeyDown` borbulha do `TextBox` focado, mas isso é
leitura de código, não teste.

## 6. Doc drift (STATE / DESIGN-SYSTEM / README / LESSONS vs code)

1. **README.md:23** — "barra e **percentual** de progresso": o percentual não existe na UI (B1).
   **DESIGN-SYSTEM.md:104** descreve o rodapé sem percentual, então os dois docs divergem entre si.
2. **STATE.md:55** — "WIP: limpo (nada não commitado)" com 8 arquivos modificados.
3. **STATE.md:62-63** — "F1 é parcial (um arquivo TMX ou TBX por criação)"; o código aceita vários.
4. **STATE.md:57-58 vs :103-105** — "8/9/10/11 parciais" e "S1-8/9/10/11 resolvidos" no mesmo
   documento; o correto hoje é: 8/9 atendidos, 10 parcial, 11 parcial (B3).
5. **STATE.md:128** — sobra de tabela antiga (`| F6 | sem projeto de testes de UI | … |`) solta,
   fora de cabeçalho, e F6 já foi resolvido por `EditorViewModelTests`.
6. **DESIGN-SYSTEM.md:132-140** — a tabela "Atalhos" lista `Ctrl+B`/`Ctrl+I`/`Ctrl+U`; **não há
   `KeyBinding` para eles** (só os botões B/I/U com `Click`). `grep "Ctrl+B" src` = 0.
7. **DESIGN-SYSTEM.md:99** — a seção do workbench ainda se chama "(AD-015)", mas o layout descrito é
   o de **AD-018** (e o próprio STATE diz que AD-018 supersede AD-015/018/20/21).
8. **DESIGN-SYSTEM.md:146** — "QA do capítulo … ainda não existe" foi substituído por uma nota, mas
   continua na lista de "Pendências de design (não são bugs)" algo que já está entregue.
9. **DESIGN-SYSTEM.md:7 / LESSONS.md:7** — "Última atualização: 2026-12-01" enquanto a árvore
   adiciona conteúdo de 2026-12-04 (AD-020).
10. **EditorViewModel.cs:18** — comentário diz que o threshold por projeto "is still pending"; AD-017
    já o implementou.
11. **README.md:91** — diz que a suíte aborta em `Process.set_EnableRaisingEvents`; aqui o aborto é
    `UnauthorizedAccessException` na criação do pipe ao lançar o `testhost` (a nota do LESSONS §1
    cobre os dois; a frase do README é mais estreita que o sintoma real).

## Re-review (2026-12-05)

**VEREDITO: APROVADO** — os três bloqueantes do review anterior foram corrigidos e verificados;
restam apenas os parciais já registrados (S1-10, S1-41) e os critérios que dependem do S4 (S1-26/27),
que não bloqueiam a fatia.

**Escopo.** `HEAD = 60312d9`, `git log --oneline ce0d9f2..HEAD` = 9 commits: os de S1 são `bd4edb5`
(AD-020), `2001fa0` (S1-B3) e `ef78828` (S1-B1/B2); os demais são o fix pass do S2 e a reconciliação
de docs (`60312d9`). Working tree limpo (`git status --short` vazio). O diff de `bd4edb5` é idêntico
ao WIP que o review original julgou (8 arquivos, 195+/58-), então nada mudou por baixo dele.

### Estado de cada achado bloqueante

| Achado | Status | Evidência |
| --- | --- | --- |
| **B1** — S1-40: percentual de progresso ausente | **corrigido** | `ef78828` recoloca `<TextBlock Text="{Binding ProgressLabel}" …>` no rodapé (`EditorView.axaml:220`, ao lado da barra em `:219`). Binding estático + probe no ViewModel: 1 de 2 segmentos como `Translated` ⇒ `ProgressLabel="Progresso: 50%"` e `ProgressValue=50.0`; `Approved` mantém 50%. |
| **B2** — S1-14: erro de import invisível no estado vazio | **corrigido** | `ef78828` adiciona, dentro do estado vazio, `TextBlock` ligado a `ErrorMessage`/`HasError` (`EditorView.axaml:370-371`); o estado vazio é `IsVisible="{Binding !HasSegments}"` (`:365`) e o grid central (`:57`) é `HasSegments`, então as visibilidades são complementares e o erro nunca duplica. Probe: `hasSegments=false hasError=true error="O arquivo está vazio."` — o binding visível existe nesse mesmo estado. Copy do estado vazio passou a citar `.docx` (`:369`). |
| **B3** — S1-11: vínculo encadeado de recurso | **corrigido** | `2001fa0`: `ProjectResourceRepository.GetOwner` segue a cadeia com guarda de 32 níveis (`ProjectResourceRepository.cs:35-49`); `ProjectService.Create` grava o owner raiz (`ProjectService.cs:25-35`); `GlossaryRepository.ResolveOwner` (`:85-86`) e `TmRepository.ResolveOwner` (`:95-96`) delegam a ele. Teste novo `RepositoryTests.ChainedReuse_ResolvesToTheRootResource` (A←B←C enxerga A **e** escreve em A). Probe: `CHAIN glossary count: A=1 B=1 C=1` (antes `C=0`). |

### Regressões nos caminhos tocados

Nenhuma bloqueante:

- **Rodapé / estado vazio.** A linha nova cabe no rodapé em 1240 px (grupo esquerdo ~310 px + grupo
  do STATUS ~198 px dentro dos ~560 px da coluna central). O erro aparece em exatamente um dos dois
  lugares, porque `HasSegments` e `!HasSegments` são complementares.
- **Criação com reuso encadeado.** Além do teste novo, o caminho direto
  (`ReuseResources_LinksDictionaryAndTranslationMemory`) segue verde; `GetOwner` devolve o próprio
  projeto para banco legado sem linha em `project_resources` (`QueryOwner` → `null`); um C criado
  **antes** do fix (linha C→B, B→A) passa a resolver para A na leitura, sem migração.
- **Import após o escape (`79639d3`).** `ReadTxt` escapa **depois** do teste de vazio
  (`DocumentImporter.cs:40-47`). Probe: `"A < B\n\nC > D"` ⇒ `text="A &lt; B\n\nC &gt; D"` e
  `Segmenter.Split(…, Paragraphs)` ⇒ 2 segmentos; `"   \n \n"` continua falhando com
  `"O arquivo está vazio."`. `SplitParagraphs` não foi tocado — `9f04a11` mexe só em
  `SplitSentences` (S2), então S1-15/16/17 não mudam.
- **Modelo/exportadores (S2).** `EffectiveText` é um getter novo (`Segment.cs`); `Target`/`Status`
  intactos, então S1-39/40 não mudam.

### Novos achados

Nenhum novo bloqueante. Non-blocking:

- **N12 (novo).** `README.md:91` ainda diz "A suíte (95 testes)" enquanto `README.md:54` já diz 104
  (e `STATE.md:126` também) — contagem inconsistente no mesmo documento. `STATE.md:155` (sub-task
  S2-5 "95 testes") é histórico, mas vale o mesmo cuidado.
- **N13 (resto dos itens #7/#8/#9 do review original).** `DESIGN-SYSTEM.md:99` continua intitulada
  "(AD-015)" embora descreva o layout de **AD-018**; `DESIGN-SYSTEM.md:149` mantém o QA do capítulo
  (já entregue) sob "Pendências de design (não são bugs)"; `LESSONS.md:7` segue
  "Última atualização: 2026-12-01" apesar do conteúdo de 2026-12-05.
- **N4–N11 do review original** seguem abertos, e o STATE os reconhece como "achados não bloqueantes
  … registrados": `⚙` só com capítulo aberto; slot único do coordenador quando a escrita falha
  durante a navegação; seleção após criar projeto; corrida do "Salvo" postado; `CloneFromProject`/
  `UpdateStatus` e dois ícones mortos; `projects.theme` morta; import de criação não atômico; e a
  cobertura de pragmas/tema/status/undo ainda dependente de probe, não da suíte.

### Critérios S1 re-julgados

- **S1-14** → atendido (erro visível no estado vazio; o capítulo continua não sendo criado).
- **S1-40** → atendido (barra **e** percentual; piso preservado).
- **S1-11** → atendido (vínculo direto e encadeado, com teste e probe).
- **S1-10** → parcial (permanece: a UI de reuso lista projetos, não recursos; agora registrado no STATE).
- **S1-41** → parcial (permanece: com 0 segmentos o workbench dá lugar ao estado vazio e o "0%" não
  aparece; registrado no STATE).
- **S1-26/27** → dependem do S4 (inalterado).

### Verificação executada

- `git log --oneline ce0d9f2..HEAD` (9 commits) e `git show` de `bd4edb5`, `2001fa0`, `ef78828` e
  `60312d9`; `git status --short` vazio.
- **Build.** `dotnet build … --no-restore -p:UseSharedCompilation=false -nodeReuse:false
  -maxcpucount:1 -v:m` **falhou** neste sandbox: `MSB3883 … Access to the path '\\.\pipe\LOCAL\dotnet_…'
  is denied` (Csc). Diferente da sessão anterior, desta vez o build tentou compilar de fato e o
  bloqueio apareceu. O fonte mais novo é `NewProjectWindow.axaml` (10:45:15) e os binários são de
  10:45:46 (`LiteraryTranslator.dll`) e 10:45:51 (`LiteraryTranslator.Tests.dll`), então o build de
  10:45 do lead compilou o conteúdo atual; eu não o recompilei. O 0/0 local não é reproduzível aqui.
- **Testes.** `dotnet test … --no-build` **continua bloqueado** (`UnauthorizedAccessException` ao
  criar o pipe do `testhost`). Execução in-process do assembly compilado (`dotnet fsi`, sem testhost):
  **`Discovered 104 facts. Passed: 104/104`**, 4,1 s — igual ao 104/104 local do lead.
- **Probes.** B1 (`Progresso: 50%`), B2 (estado vazio com `hasError=true`), B3
  (`A=1 B=1 C=1`), import escapado + 2 segmentos + vazio rejeitado, e sem regressão em
  pragmas/autosave/undo/tema (`wal/1/5000`; undo/redo; tema persistido).

### Veredito final

**APROVADO (com ressalvas registradas).** S1 pode ser aceito: os três bloqueantes do review de
`ce0d9f2` estão corrigidos — B3 com teste e probe, B1 com probe de ViewModel, B2 com o estado do
ViewModel no probe mais o binding no estado vazio conferido no XAML (a tela não foi dirigida, como no
review original) — e não há regressão nos caminhos tocados. As ressalvas que restam (S1-10, S1-41)
já estão no `.specs/STATE.md` como parciais conhecidas; S1-26/27 só podem ser julgados junto com o S4.
