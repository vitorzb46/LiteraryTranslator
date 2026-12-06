# Review — LiteraryTranslator, fatia S4-5/S4-6 (cliente LLM e UI)

**VEREDITO: REPROVADO.**

**Escopo.** `master` em `88c78f0` (árvore limpa no início). Fatia S4-5/S4-6 = `52f0e56`
(`IChatCompletionClient`, `OpenAiChatCompletionClient`, `OpenAiTranslator`, uso de tokens/cache),
`310eb34` (`ProvidersViewModel`/`ProvidersWindow`, entrada na barra do app) e `c6d1e8a`
(editor: Traduzir, Reutilizar/Editar/Nova, hints, custo e contexto). `88c78f0` só registra docs.
O **core S4 já está APROVADO** (`review-s4.md`, re-review de 2026-12-06); este review não reabre os
critérios de core — julga a integração S4-5/S4-6, a regra de aceitação que sobrou para a UI
(S4-37), as ações/hints e as regressões em S1–S3. A GUI não pôde ser dirigida; a evidência de UI é
estática e de ViewModel, mais sondas in-process sobre as assemblies de HEAD.

## 1. VEREDITO

**REPROVADO — dois bloqueantes na fatia de UI.**

O caminho feliz foi implementado e a maior parte está correta: endpoint customizado via
`AgentFrameworkToolkit.OpenAI` (validado com servidor loopback), `system`+`user`, extração real de
`cached_tokens` (`usage.prompt_tokens_details.cached_tokens`), erro HTTP/401 sem target, chave
mascarada e gravada só quando fornecida, Renomear/Ativar/Excluir, TM-first com Reutilizar/Editar/
Nova, prompt em duas zonas com contexto persistido, hints e custo/cache por projeto. A suíte
executa **161/161** em runner in-process.

Restam dois bloqueantes:

- **B1 (S4-8/9/14/16; S1-34):** uma tradução assíncrona em voo é aplicada ao segmento **atual**, não
  ao segmento em que o usuário clicou "Traduzir". Se o usuário navegar enquanto a LLM/MyMemory
  responde, o texto traduzido é gravado no segmento errado e o original fica sem tradução.
  Reproduzido em sonda de VM (abaixo).
- **B2 (S4-37):** o custo/cache exibido é só o do **projeto**; o custo acumulado **por sessão** não
  aparece em lugar nenhum, embora `UsageService.GetSessionSummary` exista. O `README.md` afirma
  "por projeto/sessão".

## 2. Critérios S4 contra código, testes e sondas

| # | Critério (resumo) | Status | Evidência |
| --- | --- | --- | --- |
| 1 | `provider`, `endpoint`, `model`, `apiKey` configuráveis | atendido | `ProvidersWindow.axaml:48-63`; `ProvidersViewModel.cs:126-148`; `ProviderService.cs:36-45`; teste `ProviderServiceTests.cs:59-68`. |
| 2 | Endpoint customizado via `AgentFrameworkToolkit.OpenAI` | atendido | `OpenAiChatCompletionClient.cs:16-40`; pacote 1.28.2 em `LiteraryTranslator.Core.csproj`; sonda loopback: `POST /v1/chat/completions` para `127.0.0.1` com `model=gpt-test`. |
| 3 | Vários provedores e um ativo | atendido | `ProvidersWindow.axaml:35-39`; `ProvidersViewModel.cs:164-174`; `ProviderServiceTests.cs:45-57`; `ProvidersViewModelTests.cs:84-99`. |
| 4 | Chave no Credential Manager, nunca no SQLite | atendido | `ProviderService.cs:12,76-79,92,99-103`; `ProviderServiceTests.cs:32-43` (`DbContains`). |
| 5 | Campo mascarado; nunca revela a chave salva | atendido | `ProvidersWindow.axaml:62-65` (`PasswordChar` + `MaskedKey`); `ProvidersViewModel.cs:110-111`; `ProvidersViewModelTests.cs:58-69`. |
| 6 | Gravar a chave e limpar a cópia em memória | atendido | `ProvidersViewModel.cs:144-151` (`ApiKey = ""` após sucesso); `ProviderService.cs:76-79` não guarda campo. Sonda: salvar sem chave mantém `LiteraryTranslator/OpenAI` e o campo vazio. |
| 7 | TM antes de LLM/MyMemory | atendido | `TranslationService.cs:52-74`; testes exact/suggestion/below em `TranslationServiceTests.cs:41-75`. |
| 8 | Match exato reutiliza sem LLM | atendido | `TranslationService.cs:62-65`; `EditorViewModelTests.cs:124-139`. |
| 9 | `threshold ≤ score < 1,0` sugere e oferece as 3 ações | atendido | `TranslationService.cs:67-70`; `EditorView.axaml:277-287`; `EditorViewModelTests.cs:142-157`. |
| 10 | Abaixo do threshold → LLM ativa ou MyMemory | atendido | `EditorViewModel.cs:471-495` escolhe LLM quando há chave, senão MyMemory; `TranslationService.cs:90-101`; `TranslationServiceTests.cs:86-97`. |
| 11 | Exemplos 1,0/0,85/0,40 | atendido | `TranslationServiceTests.cs:41-75`. |
| 12 | Threshold 0,30–1,00 (default 0,70) | atendido | `EditorViewModel.cs:190-199,358-374`; já coberto no S3/core. |
| 13 | Score em porcentagem na sugestão | atendido | `EditorViewModel.cs:515-519`; `EditorView.axaml:279`. Sem teste automatizado do texto. |
| 14 | "Reutilizar" preenche e marca traduzido | atendido | `EditorViewModel.cs:426-438`; `EditorViewModelTests.cs:160-176`. |
| 15 | "Editar" preenche e mantém o foco no campo | atendido | `EditorViewModel.cs:440-452`; `EditorView.axaml.cs:57-66`; sem teste de VM nem GUI (estático). |
| 16 | "Nova tradução" ignora a TM e chama a máquina | atendido | `EditorViewModel.cs:410-424`; `EditorViewModelTests.cs:179-194`. |
| 17 | Prompt em duas zonas (prefixo estável + sufixo) | atendido | `PromptBuilder.cs:15-48`; sonda: `system=STABLE PREFIX`, `user=Segment: Hello world.\nReturn only the translation.` |
| 18 | Prefixo idêntico entre chamadas | atendido | `PromptBuilder.cs:37-44` (glossário ordenado por ordinal); sonda com duas chamadas; testes `PromptBuilderTests`. |
| 19 | Editar "contexto adicional" e usá-lo na próxima tradução | atendido | `EditorView.axaml:150-155`; `EditorViewModel.cs:454-462`; `EditorViewModelTests.cs:209-217`; `PromptBuilder.cs:27-35`. Ressalva N8 (sem teste ponta-a-ponta; campo só visível com segmentos). |
| 20 | Contexto livre, opcional, vazio por padrão | atendido | `Project.cs:10`; `PromptBuilder.cs:27-35`; campo opcional. |
| 21 | Ler `usage.prompt_tokens_details.cached_tokens` | atendido | `OpenAiChatCompletionClient.cs:50` (`InputTokenDetails.CachedTokenCount`); sonda: `Cached=40` para resposta com `cached_tokens: 40`. |
| 22 | Taxa por chamada = `cached_tokens / prompt_tokens` | atendido | `UsageService.cs:26-48`; `UsageRecord.cs:16`; `UsageServiceTests.Record_ComputesCostAndCacheRate`. |
| 23 | Cache agregado exibido nas estatísticas | atendido | `EditorViewModel.cs:561-565`; `EditorView.axaml:312`; sonda: `cache 40%`. |
| 24 | Sem LLM e offline desligado → MyMemory | atendido | `EditorViewModel.cs:488-495`; `TranslationService.cs:90-101`; `TranslationServiceTests.cs:86-97`. Sem teste de VM para esse caminho. |
| 25/26 | Limites de 5.000/50.000 caracteres/dia | atendido (core) | `MyMemoryQuota.cs:11-12,26-27`; core APROVADO. Não reaberto aqui. |
| 27 | `q` ≤ 500 bytes | atendido (core) | `MyMemoryClient.cs:13,37,85-108`; `MyMemoryTests`. |
| 28 | Cota diária em caracteres, reset à meia-noite local | atendido (core) | `MyMemoryQuota.cs:42-63`; `MyMemoryClient.cs:39`; core APROVADO. |
| 29 | Hint leve de que está usando MyMemory | **parcial** | `EditorViewModel.cs:557` (`provider is null`) e `EditorView.axaml:313`. Não aparece quando há provedor ativo **sem chave** (o caminho cai no MyMemory), e aparece antes de qualquer tradução/offline. Não bloqueante (N1). |
| 30 | Hint aos 80% do limite | atendido | `EditorViewModel.cs:559`; `MyMemoryQuota.cs:40`; `EditorView.axaml:315`. Sem teste; aparece mesmo com LLM ativa (N2). |
| 31 | Limite atingido → aviso e nenhuma nova requisição | atendido | `MyMemoryClient.cs:39-42`; `TranslationService.cs:102-109`; `ApplyOutcome` mostra `ErrorMessage`; core já testado. |
| 32 | Offline desabilita LLM e MyMemory, sem HTTP | atendido | `TranslationService.cs:81-88`; `EditorViewModel.cs:471,495`; `EditorViewModelTests.cs:197-206`; core `Offline_DoesNotCallTheTranslator`. |
| 33 | Offline sem match → mensagem, sem rede | atendido | `TranslationService.cs:83-87`; `EditorViewModelTests.cs:197-206`. |
| 34 | Custo = tokens × preço/1M | atendido | `UsageService.cs:22-24`; sonda: 100 prompt/50 completion a 10/20 → `cost=0,002`. |
| 35 | Preço por modelo (input/output) | atendido | `ProvidersWindow.axaml:52-61`; `ProvidersViewModel.cs:134-142`; `ProviderService.cs:36-45`. Ressalva N3: `double.TryParse` dependente de cultura (em pt-BR, "0.15" vira 15). |
| 36 | Acumular custo por sessão **e** por projeto em `UsageRecord` | atendido | `UsageService.cs:34-49` (`SessionId` + `ProjectId`); `EditorViewModel.cs:537-552`; sonda: `projectSummary calls=1`, `sessionSummary calls=1`, `prompt=100`, `cached=40`. |
| 37 | Exibir custo acumulado **por sessão e por projeto** | **parcial** | `EditorViewModel.cs:561` usa só `GetProjectSummary`; `UsageService.GetSessionSummary` (`UsageService.cs:53`) e `UsageRepository.GetSessionSummary` (`UsageRepository.cs:36`) não têm chamador em `src`; `EditorView.axaml:312` só mostra o total do projeto. Ver **B2**. |
| 38 | Falha da LLM → erro, sem gravar target vazio | atendido | `OpenAiChatCompletionClient.cs:53-56`; `OpenAiTranslator.cs:25-33`; `TranslationService.cs:102-109`; sonda 401 e conteúdo vazio. |

### Regressões S1–S3 tocadas por esta fatia

| Área | Status | Evidência |
| --- | --- | --- |
| Autosave / debounce / "Salvando…"/"Salvo" (S1-22..24, 29..32) | atendido | `EditorViewModel.cs:328-345,850-867`; `EditorViewModelTests` (suite 161). Nenhuma alteração no `AutosaveCoordinator`. |
| Flush ao navegar/fechar (S1-25/26/28) | atendido | `MoveAsync` (`EditorViewModel.cs:636-653`); `MainWindowViewModel.FlushAndDisposeEditor` (`:104-114`); teste `Navigation_FlushesTheCurrentSegment`. |
| Flush antes da tradução via LLM (S1-27) | **parcial** | `TranslateAsync` chama `FlushNow()` (`EditorViewModel.cs:403`), mas `NovaTraducaoAsync` (`:410-421`) não chama. Não bloqueante (N4). |
| Integridade do segmento navegado (S1-34) | **parcial** | No caminho normal os testes passam; com uma tradução em voo, a navegação faz a resposta cair no segmento novo. Ver **B1**. |
| Target TextBox / escaping / undo-redo (S1-42..45, S2 B5) | atendido | `EditorView.axaml:222-234` inalterado; `EscapingTextBox` intocado; tradução passa por `TargetText` (que agenda autosave e registra undo); suite 161. |
| Progresso/status (S1-35..41) | atendido | `UpdateProgress`/`OnSelectedStatusOptionChanged` inalterados; suite. |
| Painéis TM/dicionário/QA (S3/S6) | atendido | `RefreshTm`/`RefreshGlossary`/`RefreshQa` inalterados (`EditorViewModel.cs:708-771`); apenas o painel de sugestão/hints foi acrescentado; suite 161. |
| Temas/tokens/design system | atendido (estático) | Nenhum hex novo; controles usam `Classes` (`EditorView.axaml:150-155,204-205,277-287,312-315`; `ProvidersWindow.axaml`). Sem captura clara/escura nesta sessão. |
| Barra do app / janela de provedores | atendido (estático) | `MainWindow.axaml:31-37`; `MainWindow.axaml.cs:11-22`; `ProvidersWindow.axaml`. Sem GUI dirigida. |
| S4-5 no app compilado | atendido | Ver §5: as fontes compilam; as saídas atuais de `Desktop`/testes foram construídas com assets de 10:25:50 (antes do pacote), então não contêm `AgentFrameworkToolkit.OpenAI.dll`/`OpenAI.dll`; um `dotnet restore` é necessário antes de rodar o app (N11, não é defeito de fonte). |

## 3. Achados bloqueantes

### B1 — Tradução em voo cai no segmento errado e corrompe o segmento navegado (S4-8/9/14/16; S1-34)

**Sintoma.** `TranslateAsync` captura o source no início, mas depois do `await` aplica o resultado
no `TargetText` **atual** (`_segments[_currentIndex]`). Se o usuário navegar (Próxima/Anterior,
linha da barra de segmentos ou troca de capítulo) enquanto a chamada de rede está em andamento, a
tradução do segmento A é gravada no segmento B, B é marcado como `translated`, e A continua vazio.
O uso da LLM é registrado normalmente (`RecordUsage` roda no `ApplyOutcome`), então o custo também
fica associado ao projeto embora o texto esteja no lugar errado.

**Repro (sonda in-process, assemblies de HEAD, tradutor falso com 600 ms de atraso).**

```
initial current=1 target=''
afterNavigation current=2 target=''
afterTranslation current=2 target='TRADUZIDO'
stored #0 target='' status=Empty
stored #1 target='TRADUZIDO' status=Translated
```

Passos: importar dois parágrafos; com um `ITranslator` que espera 600 ms, chamar
`TranslateCommand.ExecuteAsync(null)`; após 150 ms chamar `NextSegmentCommand.ExecuteAsync(null)`;
aguardar a tradução e fazer `FlushNow()`. O segmento 1 (origem) fica `Empty`; o 2 recebe o texto.

**Evidência.**
`src/LiteraryTranslator/ViewModels/EditorViewModel.cs:395-408` (source lido em `:405`; nenhum
`segment.Id` capturado, nenhuma checagem de `_currentIndex` após o `await`), `:410-424` (mesmo
padrão em "Nova tradução"), `:498-526` (`ApplyOutcome` escreve `TargetText`/status no segmento
atual), `:310-326` e `:636-653` (navegação muda `_currentIndex`); `EditorView.axaml:204-205,282-284`
(nenhum `IsBusy`/desabilitação das ações de navegação enquanto traduz). Os testes usam
`FakeTranslator` síncrono (`EditorViewModelTests.cs:27-40,123-206`), então não cobrem o caso.

**Critério.** S4-8 (reutilizar no segmento), S4-9/14/16 (sugestões/ações e destino), S1-34
(nenhum segmento navegado fica inconsistente) e o espírito de S1-27 (flush antes da chamada não
protege o resultado que chega depois).

**Correção sugerida.** Capturar `segment.Id`/índice antes do `await` e, ao voltar, só aplicar se o
`_currentIndex`/`Id` ainda for o mesmo (ou aplicar no segmento capturado via repositório); expor
`IsTranslating` e desabilitar Pre/Next, seleção de linha, "Traduzir" e "Nova tradução" enquanto
estiver em voo; opcionalmente cancelar a chamada ao trocar de segmento/capítulo/projeto.

### B2 — O custo por sessão não é exibido (S4-37)

**Sintoma.** A linha de uso mostra apenas o acumulado do projeto:
`"1 chamadas · US$ 0,0020 · cache 40%"`. O total da sessão é calculado
(`UsageService.GetSessionSummary`) mas não aparece na UI; `README.md:19` afirma "custo e cache por
projeto/sessão". Duas sessões com o mesmo projeto mostrariam o total global do projeto, sem o
recorte da sessão atual.

**Repro (sonda in-process, um tradutor falso com 100/50/40 tokens e um provedor ativo com preços
10/20).**

```
usageText='1 chamadas · US$ 0,0020 · cache 40%'
projectSummary calls=1 cost=0,002 prompt=100 cached=40 rate=0,4
sessionSummary calls=1 cost=0,002 rate=0,4
```

O `UsageText` não contém sessão; a sonda chama `GetSessionSummary` diretamente para mostrar que o
dado existe.

**Evidência.** `src/LiteraryTranslator/ViewModels/EditorViewModel.cs:561-565` (só
`GetProjectSummary`); `src/LiteraryTranslator.Core/Services/UsageService.cs:51-53`;
`src/LiteraryTranslator.Core/Data/UsageRepository.cs:34-36`; `EditorView.axaml:312`.

**Critério.** S4-37 ("por sessão **e** por projeto"). Não há tela de estatísticas em S4-6; se a
intenção for deixar o recorte de sessão para o S7, o critério precisa ser explicitamente adiado e
`README.md:19`/`STATE.md:66-69` corrigidos — hoje ambos dizem que S4 está completo.

**Correção sugerida.** Mostrar os dois valores (ex.: `sessão: … · projeto: …`) no card ou numa
tela de estatísticas; teste de VM com duas sessões (dois `UsageService`) provando a distinção.

## 4. Achados não bloqueantes

- **N1 — O hint de MyMemory usa "provedor nulo", não "LLM efetivamente utilizável" (S4-29).**
  `IsMyMemoryHint = provider is null` (`EditorViewModel.cs:557`). Com um provedor ativo **sem chave**,
  `BuildTranslationService` cai no MyMemory (`:475-493`) mas o hint fica falso. Também aparece antes
  de qualquer tradução e em modo offline (`EditorView.axaml:313-314` mostra os dois hints juntos).
  Correção: derivar o hint da mesma decisão que escolhe o tradutor (ex.: `llm is null && !offline`).
- **N2 — O hint de 80% aparece mesmo com LLM ativa e não tem teste (S4-30).**
  `IsQuotaWarning` (`EditorViewModel.cs:559`) olha só o uso do MyMemory; com LLM ativa o aviso é
  ruído. O limite de 80% em si é atendido (`MyMemoryQuota.cs:40`).
- **N3 — Preço dependente da cultura: "0.15" vira 15 em pt-BR (S4-34/35).**
  `ProvidersViewModel.cs:134-135` usa `double.TryParse` sem cultura. Verificado:
  `TryParse("0.15", pt-BR) = 15`, `TryParse("0,15") = 0,15`. Um usuário que copia o preço da OpenAI
  ("0.15") grava 100× o valor e o custo estimado fica 100× maior. Correção: aceitar as duas
  notações explicitamente (ou parse invariante + normalização de vírgula) e validar não-negativo.
- **N4 — "Nova tradução" não faz flush antes da chamada (S1-27).**
  `NovaTraducaoAsync` (`EditorViewModel.cs:410-421`) não chama `FlushNow()`; `TranslateAsync` chama
  (`:403`). Também limpa `HasSuggestion`/`PendingSuggestion` antes da chamada, então uma falha
  remove a sugestão sem oferecer "Reutilizar" de novo.
- **N5 — O cliente OpenAI é criado por chamada e não é descartado.**
  `OpenAiChatCompletionClient.cs:32` faz `GetClient` a cada `CompleteAsync`, sem reutilizar
  `HttpClient`/cliente; sob muitas traduções há churn de sockets/handles. Funciona, mas vale
  cachear um cliente por provedor ou expor o transporte para teste. Não há teste do adapter (só do
  `OpenAiTranslator` com `IChatCompletionClient` falso, `OpenAiTranslatorTests.cs:27-54`).
- **N6 — `RecordUsage` só grava com `PromptTokens > 0` e usa o provedor ativo do fim da chamada
  (S4-36).** `EditorViewModel.cs:537-552`. Provedores que não reportam `usage` têm a chamada
  ignorada; se o usuário trocar o provedor ativo durante a chamada, o preço gravado é o do novo.
  Correção: gravar o provedor/modelo usados no início e registrar a chamada mesmo com tokens 0
  (custo 0), se a chamada foi bem-sucedida.
- **N7 — `UsageText` fixa "US$" e 4 casas.** `EditorViewModel.cs:563-565`. Não há moeda configurada
  (S4-35 só tem preço); para preços em outra moeda o rótulo engana. Não é o mesmo problema de B2,
  mas convém exibir a moeda configurada ou omitir o símbolo.
- **N8 — O contexto adicional só é editável quando há segmento, e o rótulo diverge do modelo.**
  O bloco fica dentro do grid com `IsVisible="{Binding HasSegments}"` (`EditorView.axaml:58,150-155,267`);
  um projeto sem capítulo não consegue editar o contexto. O campo "Contexto adicional" grava
  `Project.FixedContext` (`EditorViewModel.cs:454-462`), que na criação se chama "Contexto fixo da
  obra" (`NewProjectResult.cs:10`); a nomenclatura ficou sobreposta. Teste só de persistência, não
  do prompt após a edição (`EditorViewModelTests.cs:209-217`).
- **N9 — "Editar" é code-behind, não comando, e o caret não é posicionado.**
  `EditorView.axaml.cs:57-66` chama `EditarSugestaoCommand` e `TargetBox.Focus()`; o foco volta,
  mas a posição do caret não é definida (S4-15 pede o cursor no campo). Sem teste de VM para
  `EditarSugestaoCommand`.
- **N10 — Seleção/máscara após `Reload` e rename case-only.** `ProvidersViewModel.cs:65-77,123-155`:
  `Reload()` limpa/repovoa `Providers`; no `ListBox` real isso pode zerar `SelectedProvider` (e a
  `MaskedKey`). O rename só de caixa continua herdando o resíduo N14 do core (alvo de Credential
  Manager é case-insensitive); a UI não normaliza o nome. `Delete` não pede confirmação (não é
  exigência para provedores). A sonda de VM confirma o caminho "salvar sem chave mantém a chave":
  `mask=••••••`, `ApiKey=''`, `LiteraryTranslator/OpenAI=<stored>`.
- **N11 — Artefatos de build desatualizados em relação ao pacote (não é fonte).**
  `tests/.../obj/project.assets.json` e `src/.../{LiteraryTranslator,Desktop}/obj/project.assets.json`
  são de `10:25:50`, antes de `52f0e56`; os `bin` de `Desktop`/testes não contêm
  `AgentFrameworkToolkit.OpenAI.dll`/`OpenAI.dll`, embora o `Core.deps.json` os liste. Um
  `dotnet build --no-restore` continua "verde" e gera um app que falharia em runtime na primeira
  tradução com LLM (`FileNotFoundException`). Fazer `dotnet restore` (ou build com restore) antes
  de rodar; o código de fonte está correto (compilado abaixo).
- **N12 — Lacunas de teste que explicam o verde.** Sem teste: adapter (`OpenAiChatCompletionClient`),
  corrida tradução×navegação, exibição de uso/sessão, hints 29/30, `Editar`, retenção da chave no
  `ProvidersViewModel` (só sonda), contexto→prompt ponta-a-ponta. Os `FakeTranslator` são síncronos.
- **N13 — TM com target vazio pode marcar "traduzido" com target vazio (S4-8, borda).**
  Um `TmUnit` com `Target` vazio produz `Exact` com target vazio; `ApplyOutcome` (`:502-513`) grava
  `""` e marca `Translated`. O guard de S4-38 cobre a LLM, não a TM. Improvável, mas o mesmo tipo de
  garantia deveria valer para o caminho exato.
- **N14 — `MainWindowViewModel.Http` não é descartado** (`MainWindowViewModel.cs:53`); vive a
  sessão inteira, o que é aceitável para um desktop, mas não é `Dispose` no fechamento.
- **N15 — Janela de provedores com tamanho fixo `660×720` e sem `ScrollViewer`** (`ProvidersWindow.axaml:1-8`):
  em DPI alto ou com mensagem de erro longa o formulário pode ser cortado. Não verificável sem GUI.
- **N16 — `README.md:29-30` tem uma linha em branco dupla** deixada pela remoção do bullet de S4;
  cosmético.

## 5. O que foi verificado

- **Git.** `HEAD = 88c78f0`; `git status --porcelain` vazio no início. Li os diffs de `52f0e56`,
  `310eb34` e `c6d1e8a` e o `git show` de `88c78f0` (só `STATE.md`/`README.md`). Nenhum fonte/teste
  foi modificado; o único arquivo escrito no repo é este review (as sondas ficaram em `%TEMP%`).
- **Build (comando prescrito).**
  `dotnet build "LiteraryTranslator.slnx" --no-restore -p:UseSharedCompilation=false -nodeReuse:false -maxcpucount:1 -v:m`
  → **exit 1**: `error MSB3883: ... Access to the path '\\.\pipe\LOCAL\dotnet_74c0...' is denied` em
  `Microsoft.CSharp.Core.targets(97,5)` no `LiteraryTranslator.Core.csproj`. É a limitação de named
  pipe do sandbox (`LESSONS.md` §1); sem approvals nesta sessão, não pude escalar.
  **Fallback de compilação** (csc direto, sem pipes):
  - Todos os 49 `.cs` do Core + ref pack .NET 10 + referências de pacote do `project.assets.json` +
    gerador de `GeneratedRegex`: **exit 0** (só warnings CS1701 de identidade de assembly).
  - Fontes de VM da UI (todos os `.cs` de `src/LiteraryTranslator` exceto `*.axaml.cs`) + refs de
    Avalonia/CommunityToolkit + source generator do MVVM: **exit 0**. As DLLs de UI/Core em
    `bin` são de 11:11:28/11:12:02, posteriores aos fontes de HEAD (11:08–11:12), então o build do
    lead já compilou também o code-behind/XAML; não repeti o build completo (sandbox).
- **Testes (comando prescrito).**
  `dotnet test "tests/LiteraryTranslator.Tests/LiteraryTranslator.Tests.csproj" --no-build -p:UseSharedCompilation=false -nodeReuse:false --logger "console;verbosity=minimal"`
  → **exit 1 antes de qualquer teste**: `System.UnauthorizedAccessException: Access to the path
  '\\.\pipe\LOCAL\dotnet_b463...' is denied` ao subir o testhost. Runner in-process de reflexão sobre
  `tests/LiteraryTranslator.Tests/bin/Debug/net10.0/LiteraryTranslator.Tests.dll` (com
  `e_sqlite3.dll` do `runtimes/win-x64/native`):
  **`PASS=161 FAIL=0 SKIP=0 TOTAL=161`** (exit 0). Contagem estática: **161 `[Fact]`, 0 `[Theory]`,
  0 `Skip`**; bate com o esperado do STATE/README.
- **Sondas (assemblies de HEAD; nenhuma chamada a provedor real).**
  - Adapter contra servidor TCP loopback: `POST /v1/chat/completions` para o endpoint customizado,
    `{"messages":[{"role":"system",...},{"role":"user",...}],"model":"gpt-test"}`,
    `Success=True Prompt=100 Completion=50 Cached=40`; 401 → `Success=False Error=HTTP 401 (...)`;
    conteúdo vazio → `OpenAiTranslator` devolve `Fail` ("A LLM retornou uma tradução vazia.") e o
    `TranslationService` não grava target.
  - Tradução×navegação: saída de **B1** acima.
  - Uso: saída de **B2** acima; `UsageService.Record` grava projeto/sessão, e `UsageText` mostra só
    o projeto.
  - Provedores: salvar com chave grava `LiteraryTranslator/OpenAI`; editar e salvar **sem** chave
    mantém a credencial e o campo vazio; máscara `••••••`.
- **Não feito.** Não abri a GUI Avalonia nem cliquei em nada; não fiz chamada de rede a OpenAI/
  MyMemory (só loopback local). Os critérios de aparência/posicionamento (N8, N15, "Editar" com
  foco real) são estáticos. O build completo e o testhost não rodam neste sandbox; os binários
  existentes foram construídos antes deste review e as fontes são as de HEAD (timestamps acima).

## 6. Doc drift encontrado

- **`README.md:19`** diz "custo e cache por **projeto/sessão**"; a UI só mostra o projeto (B2).
- **`STATE.md:66-69`** marca o S4 como completo ("...UI de tradução (provedores, Traduzir/Reutilizar/
  Editar/Nova, hints e custo)") sem registrar que o custo por sessão não é exibido e sem a ressalva
  do hint S4-29.
- **`STATE.md:65`** mantém "S1-26/27 dependem do S4"; o S1-27 agora está atendido no "Traduzir"
  (`EditorViewModel.cs:403`) e continua **parcial** em "Nova tradução" (N4); a linha pode ser
  atualizada.
- **`DESIGN-SYSTEM.md:99-120`** (estação de trabalho) não documenta a entrada **Provedores** na
  barra do app (`MainWindow.axaml:31-37`), a janela de provedores, a ação **Traduzir**, o painel de
  sugestão nem os hints; a tabela de alocação de comandos (`:108-120`) ainda diz que a barra do app
  guarda "Projetos e tema". O flyout `⚙` (`:116`) não lista o novo campo **Contexto adicional**
  (`EditorView.axaml:150-155`). A última atualização do documento é 2026-12-05.
- **`README.md:29-30`** tem linha em branco dupla (cosmético, N16).
- **Sem drift nos totais:** `README.md:55,92` e `STATE.md:201-208` batem com **161** testes; os
  números 151/161 das sub-tasks são históricos e coerentes.

## Re-review (2026-12-06)

**Escopo.** `master` em `ac4026a` (árvore limpa no início). Fix pass = `0e6375b` (B1/B2 + hints),
`ffde788` (preços invariantes) e `ac4026a` (docs: registra este review, os 165 testes e a fatia).
A seção original acima foi preservada; `HEAD` inclui o arquivo deste review. Não abri a GUI; a
evidência nova é de ViewModel e de sondas in-process sobre as assemblies de HEAD. O core S4 continua
APROVADO e não foi reaberto.

**VEREDITO: REPROVADO.**

O fix pass fechou **B2** e a maior parte de **B1** (Próxima/Anterior, clique na barra de segmentos e
clique de QA não trocam mais o segmento durante a tradução; o resultado volta para o segmento certo;
a navegação volta a funcionar depois). Resta **B1 parcial: a troca de capítulo** — e a importação de
capítulo pelo `⋯` — continua mudando o documento com uma tradução em voo. O resultado é aplicado ao
primeiro segmento do **capítulo novo**, e o capítulo de origem fica sem a tradução. O novo teste
`Translate_WhileBusy_KeepsTheSegmentAndAppliesToIt` cobre só o caminho de "Próxima"; não cobre a
troca de capítulo nem a importação. Por isso o slice continua REPROVADO.

### Per-finding status

| Finding | Status | Evidência |
| --- | --- | --- |
| **B1 — tradução em voo no segmento errado** | **parcial** (corrigido para Próxima/Anterior/linha/QA; **não** para troca de capítulo/importação) | `EditorViewModel.cs:313-329,660-678,832-848`; `EditorView.axaml:29,166,172,206`; sonda A (abaixo); resíduo na sonda B. |
| **B2 — custo por sessão não exibido** | **corrigido** | `EditorViewModel.cs:583-589` mostra `sessão … | projeto …`; sonda C; teste `UsageText_ShowsSessionAndProject` (`EditorViewModelTests.cs:248-256`). |
| **N1 — hint de MyMemory com provedor sem chave** | **corrigido** no caminho provedor+chave; resíduo em offline | `EditorViewModel.cs:576-581`; sonda de hints: `withKey myMemory=False`, `noProvider myMemory=True`; com `offline=true` e sem provedor ainda `myMemory=True`. |
| **N2 — hint de 80% com LLM ativa** | **corrigido** para LLM ativa; resíduo em offline | `EditorViewModel.cs:580-581`: `IsQuotaWarning = IsMyMemoryHint && …`; sonda: `withKey quota=False`; `noProvider+offline quota=True`. |
| **N3 — preço dependente de cultura** | **corrigido** para o caso do teste | `ProvidersViewModel.cs:191-201` (`ParsePrice` invariante primeiro, cultura atual como fallback); teste `Save_ParsesDecimalPricesInvariantly` (`ProvidersViewModelTests.cs:71-85`). |
| **N4 — "Nova tradução" sem flush** | **corrigido** | `EditorViewModel.cs:431` chama `FlushNow()` antes de `IsBusy = true`. Resíduo antigo: limpa a sugestão antes da chamada e uma falha remove "Reutilizar". |
| **N5 — cliente OpenAI por chamada sem descarte** | em aberto | `OpenAiChatCompletionClient.cs:32`; sem teste do adapter. |
| **N6 — `RecordUsage` só com `PromptTokens > 0` / provedor do fim** | em aberto | `EditorViewModel.cs:557-572`. |
| **N7 — "US$" fixo e 4 casas** | em aberto | `EditorViewModel.cs:587-588`. |
| **N8 — contexto só editável com segmento / rótulo "adicional" vs `FixedContext`** | em aberto | `EditorView.axaml:58,150-155,267`; `EditorViewModel.cs:474-482`; sem teste ponta-a-ponta. |
| **N9 — "Editar" em code-behind e caret não posicionado** | parcial: teste de VM novo, caret ainda não definido | teste `Editar_AppliesTheSuggestionAsDraft` (`EditorViewModelTests.cs:229-246`); `EditorView.axaml.cs:57-66` só faz `Focus()`. |
| **N10 — seleção/máscara após `Reload`; rename case-only** | em aberto | `ProvidersViewModel.cs:65-77,123-155`; resíduo N14 do core. |
| **N11 — artefatos de build sem o pacote** | em aberto (test bin de 11:34 ainda sem `AgentFrameworkToolkit.OpenAI.dll`/`OpenAI.dll`) | ver §5; requer `dotnet restore` antes de rodar o app. |
| **N12 — lacunas de teste** | parcial (3 testes novos; faltam capítulo/importação, duas sessões reais, hints, `IsBusy` pós-erro) | `EditorViewModelTests.cs:205-256`; `EditorViewModelTests.cs:27-47` (fakes síncronos). |
| **N13 — TM com target vazio marca traduzido** | em aberto | `EditorViewModel.cs:502-513`. |
| **N14 — `MainWindowViewModel.Http` não descartado** | em aberto | `MainWindowViewModel.cs:53`. |
| **N15 — janela de provedores sem scroll** | em aberto | `ProvidersWindow.axaml:1-8`. |
| **N16 — linha em branco dupla no README** | em aberto | `README.md:29-30`. |

### B1 residual — a troca de capítulo/importação ainda corrompe a tradução (S4-8/9/14/16; S1-34)

**Sintoma.** Com `IsBusy` verdadeiro, o combo **CAPÍTULO** (`EditorView.axaml:64-66`) e o menu `⋯`
com **Importar capítulo** (`:77-81`) continuam habilitados. `OnSelectedChapterChanged`
(`EditorViewModel.cs:303-311`) chama `LoadChapter` (`:680-702`) sem olhar `IsBusy`; `ImportChapter`
(`:236-254`) faz o mesmo. `TranslateAsync` captura o source, mas depois do `await` aplica o resultado
no `TargetText` **do segmento atual**, que agora é o primeiro segmento do capítulo novo.

**Repro (sonda in-process, assemblies de HEAD, `ITranslator` bloqueante).**

```
A afterNav current=1 busy=True
A stored #0='TRADUZIDO' status=Translated; #1='' status=Empty; currentTarget='TRADUZIDO' busy=False
A afterDone nav current=2 target='' busy=False
B afterChapterSwitch chapter='Cap 2' current=1 busy=True
B chapter1 #0='' #1=''
B chapter2 #0='TRADUZIDO' #1=''
```

Cenário A (Próxima durante a tradução): o guard funciona; A tradução fica no segmento 1, e depois de
terminar a navegação volta a funcionar (`afterDone nav current=2`). Cenário B (troca de capítulo
durante a tradução): Cap 1 fica vazio; Cap 2, segmento 1, recebe `TRADUZIDO`. A importação de capítulo
pelo `⋯` usa o mesmo `LoadChapter` e tem o mesmo efeito.

**Evidência.** `EditorView.axaml:64-66` (ComboBox sem `IsEnabled`), `:77-81` (menu `⋯` sem
`IsEnabled`); `EditorViewModel.cs:303-311` (sem guarda de `IsBusy`), `:236-254` (`ImportChapter`),
`:680-702` (`LoadChapter`), `:398-419` (`TranslateAsync` aplica no atual). O novo teste
`Translate_WhileBusy_KeepsTheSegmentAndAppliesToIt` (`EditorViewModelTests.cs:205-227`) usa apenas
`NextSegmentCommand`; não cobre capítulo/importação.

**Critério.** S4-8/9/14/16 (a tradução do segmento pedido) e S1-34 (nenhum segmento navegado fica
inconsistente). A correção anterior prometia "bloquear a navegação"; o combo de capítulo e o `⋯`
escapam dela.

**Correção sugerida.** Desabilitar o combo de capítulo e o item **Importar capítulo** enquanto
`IsBusy` (e/ou guardar `OnSelectedChapterChanged`/`ImportChapter` revertendo `SelectedChapter` para o
capítulo atual); melhor ainda, capturar `chapterId`/`segmentId` antes do `await` e aplicar o resultado
no segmento capturado (via repositório) ou descartar/avisar se o documento mudou. Adicionar teste com
dois capítulos que troca de capítulo durante um tradutor bloqueante.

### B2, hints, preço e "Nova tradução" — verificação do fix

- **B2 corrigido.** A sonda C imprime
  `usageText='sessão 1 · US$ 0,0020 · cache 40% | projeto 1 · US$ 0,0020 · cache 40%'`; o teste
  `UsageText_ShowsSessionAndProject` passa. O valor de sessão vem de
  `_shell.UsageService.GetSessionSummary()` (`EditorViewModel.cs:584`) e o de projeto de
  `GetProjectSummary` (`:583`).
- **Hints.** Sonda com um `ProviderService` em memória: `withKey myMemory=False quota=False`;
  `offlineWithKey myMemory=False quota=False offline=True`; `noProvider myMemory=True quota=True
  offline=True`. Ou seja, o hint de MyMemory e o aviso de 80% agora dependem de provedor+chave, e o
  aviso só aparece quando o caminho é MyMemory. Em **offline sem provedor** ambos ainda aparecem
  (`myMemory=True`, `quota=True`) embora nenhuma chamada seja possível — resíduo não bloqueante.
- **Preço.** `ParsePrice` tenta `InvariantCulture` primeiro e a cultura atual depois;
  `Save_ParsesDecimalPricesInvariantly` cobre `"0.15"`/`"0.60"`. Resíduo: `"1.234"` passa a ser
  `1,234` (antes, em pt-BR, era `1234`); `NaN`/negativo continuam aceitos. Não bloqueante.
- **"Nova tradução"** agora chama `FlushNow()` (`EditorViewModel.cs:431`) antes de ficar ocupada; o
  teste antigo (`NovaTraducao_SkipsTheTmAndCallsTheMachine`) continua passando.
- **Navegação normal.** Cenário A: `afterDone nav current=2`; `IsBusy` volta a falso; a navegação
  pós-tradução funciona. Nenhum sinal de regressão em autosave/undo/status/QA na suíte.

### Novos achados não bloqueantes

- **N17 — O guard de `IsBusy` cobre só parte da UI.** Não desabilita o combo de capítulo, o `⋯`
  (importar capítulo), o `TextBox` de destino, o combo de STATUS nem os botões B/I/U/Reutilizar/
  Editar. Durante a tradução o usuário pode digitar/alterar algo que o `ApplyOutcome` sobrescreve;
  `Reutilizar`/`Editar` são difíceis de alcançar nesse estado (a sugestão normalmente não coexiste
  com uma chamada em voo), mas o capítulo e a importação são alcançáveis — e são **B1**.
- **N18 — Não há hint visual "Traduzindo…".** O usuário só vê os controles desabilitados; a
  `IsBusy` não é exibida como texto/estado. Não bloqueante.
- **N19 — Continuidade após sair do projeto/fechar.** `MainWindowViewModel.FlushAndDisposeEditor`
  chama `Dispose()` do editor, mas `AutosaveCoordinator.Dispose` só cancela o timer; uma tradução que
  volta depois agenda um novo timer e grava/registra uso no banco já "fora" da tela. Não corrompe a
  UI atual, mas não há cancelamento. Não bloqueante.
- **N20 — Testes novos cobrem menos do que o nome sugere.** `Translate_WhileBusy...` testa só
  Próxima; `UsageText_ShowsSessionAndProject` testa só `Contains("sessão"/"projeto")`, não os
  valores nem duas sessões; `Save_ParsesDecimalPricesInvariantly` testa só ponto decimal. Não
  bloqueante (o código dos caminhos principais está coberto por sonda).
- **N21 — `NovaTraducao` ainda perde a sugestão em falha.** Ela limpa `HasSuggestion`/
  `PendingSuggestion` antes da chamada (`EditorViewModel.cs:429-430`); se a chamada falhar, a
  sugestão já não pode ser reaplicada. Resíduo do N4 original.
- **N22 — `UsageText` continua com "1 chamadas" (plural) e "US$" fixo.** Cosmético/moeda (N7).
- **Resíduos originais N5–N8, N10–N16** seguem em aberto, sem mudança de código nesta rodada.

### O que foi verificado

- **Git.** `HEAD = ac4026a`; `git status --porcelain` vazio no início. Li os diffs de `0e6375b` e
  `ffde788` e o `git show` de `ac4026a` (só `STATE.md`, `README.md` e o arquivo deste review).
  Nenhum fonte/teste foi modificado; a única escrita no repo é esta seção.
- **Build (comando prescrito).** O mesmo bloqueio do sandbox:
  `dotnet build "LiteraryTranslator.slnx" --no-restore -p:UseSharedCompilation=false -nodeReuse:false -maxcpucount:1 -v:m`
  → **exit 1**, `MSB3883 ... Access to the path '\\.\pipe\LOCAL\dotnet_5195...' is denied` no
  `LiteraryTranslator.Core.csproj`. **Fallback:** compilei os fontes de VM da UI de HEAD com csc +
  refs de Avalonia/CommunityToolkit + source generator do MVVM → **exit 0** (só CS1701). As DLLs de
  Core/UI/testes em `bin` são de 11:33:55/11:33:59/11:34:03, posteriores aos fontes (11:30:38/
  11:30:50); o build completo do lead (0/0) não pôde ser reproduzido aqui.
- **Testes (comando prescrito).** `dotnet test ... --no-build ...` → **exit 1 antes de qualquer
  teste**: `System.UnauthorizedAccessException: Access to the path '\\.\pipe\LOCAL\dotnet_...' is
  denied` ao subir o testhost. Runner in-process de reflexão sobre
  `tests/LiteraryTranslator.Tests/bin/Debug/net10.0/LiteraryTranslator.Tests.dll` (com
  `e_sqlite3.dll` do `runtimes/win-x64/native`):
  **`PASS=165 FAIL=0 SKIP=0 TOTAL=165`** (exit 0). Contagem estática: **165 `[Fact]`, 0 `[Theory]`,
  0 `Skip`**. Bate com o 165/165 local do lead.
- **Sondas (assemblies de HEAD; nenhuma chamada a provedor real).**
  - A/B/C: saídas acima (Próxima, troca de capítulo, uso).
  - Hints: saída acima.
  - O adapter OpenAI não mudou desde `52f0e56`; a sonda loopback anterior (endpoint customizado,
    `system`+`user`, `cached=40`, 401 e conteúdo vazio sem target) continua valendo. Nenhuma chamada
    externa; só loopback local.
- **Não feito.** Sem GUI (os `IsEnabled`/combo são evidência estática + VM), sem build completo e sem
  testhost neste sandbox. O artefato de testes/Desktop continua com assets antigos (N11): para rodar
  o app com LLM é preciso `dotnet restore` antes.

### Doc drift no HEAD

- **`STATE.md:69-70`** diz "lock de navegação durante a tradução e custo por sessão e por projeto".
  O custo por sessão agora confere, mas o "lock de navegação" não cobre o combo de capítulo nem a
  importação de capítulo (B1 residual).
- **`STATE.md:204-206`** registra o review REPROVADO e o fix pass `0e6375b`/`ffde788`, mas descreve
  "`IsBusy` bloqueia navegação e comandos" de forma mais ampla do que o código; a troca de capítulo
  escapa. A re-review/veredito ainda não está registrada (é esta seção).
- **`STATE.md:65`** mantém "S1-26/27 dependem do S4"; o S1-27 agora está atendido no "Traduzir" e no
  "Nova tradução" (flush em `:406`/`:431`), então a linha está desatualizada.
- **`README.md:19`** ("custo e cache por projeto/sessão") agora confere com a UI; **`README.md:55,92`**
  dizem 165, que confere.
- **`DESIGN-SYSTEM.md:99-120`** continua sem a entrada **Provedores** na barra do app, a janela de
  provedores, a ação **Traduzir**, o painel de sugestão, os hints e o campo **Contexto adicional**
  (`EditorView.axaml:150-155`); último update 2026-12-05.
- **`README.md:29-30`** ainda tem a linha em branco dupla (N16).

## Final re-review (2026-12-06)

**Escopo.** `master` em `6b31e09` (árvore limpa no início). Fix final = `42425b6` (capítulo/importação/
app bar + hints), `44db3ad` (preços inválidos) e `6b31e09` (docs: registra a re-review anterior e os
167 testes). As seções anteriores foram preservadas. Não abri a GUI; a evidência nova é de
ViewModel e de sondas in-process sobre as assemblies de HEAD. O core S4 continua APROVADO.

**VEREDITO: APROVADO.**

**B1 está fechado** para todos os caminhos de navegação do aplicativo. Com uma tradução em voo:
Próxima/Anterior, clique na barra de segmentos e clique de QA já eram bloqueados; agora também a
troca de capítulo (o combo reverte para o capítulo carregado), a importação de capítulo
(`ImportChapter` retorna) e a saída pelo app bar (`ShowProjects`/`OpenProject`) são bloqueadas.
Depois que a tradução termina, a navegação, a troca de capítulo, a seleção de linha e a importação
voltam a funcionar. **B2** continua corrigido, os hints agora respeitam offline e os preços inválidos
são rejeitados. A suíte passa **167/167** no runner in-process.

### Per-finding status

| Finding | Status | Evidência |
| --- | --- | --- |
| **B1 — tradução em voo no segmento/capítulo errado** | **corrigido** | `EditorViewModel.cs:309-326` (reverte `SelectedChapter` para `_loadedChapter`), `:237-242` (`ImportChapter` retorna com `IsBusy`), `:695-701` (`_loadedChapter`), `MainWindowViewModel.cs:82-109` (`ShowProjects`/`OpenProject` recusam com editor ocupado); `EditorView.axaml:65-66` (combo) e `:82-85` (`MenuItem`s) com `IsEnabled="{Binding !IsBusy}"`; teste `Translate_WhileBusy_BlocksChapterSwitch` (`EditorViewModelTests.cs:230-256`). |
| **B2 — custo por sessão não exibido** | **corrigido** (sem regressão) | `EditorViewModel.cs:598-603` mostra `sessão … | projeto …`; sonda C; teste `UsageText_ShowsSessionAndProject` (`EditorViewModelTests.cs:277-284`). |
| **N1 — hint de MyMemory** | **corrigido** | `EditorViewModel.cs:589-596`: `IsMyMemoryHint = !hasLlm && !IsOffline`; sonda de hints: `withKey myMemory=False`, `noProviderOnline myMemory=True`, `noProviderOffline myMemory=False`. |
| **N2 — hint de 80% com LLM/offline** | **corrigido** | `IsQuotaWarning = IsMyMemoryHint && …` (`EditorViewModel.cs:595-596`); sonda: `withKey quota=False`, `offlineWithKey quota=False`, `noProviderOnline quota=True`, `noProviderOffline quota=False`. |
| **N3 — preços inválidos/cultura** | **corrigido** para NaN/Infinity/negativo | `ProvidersViewModel.cs:135-142` rejeita `NaN`, `Infinity` e `< 0` (input e output) com `ErrorMessage`; `ParsePrice` (`:191-201`) invariante primeiro; testes `Save_ParsesDecimalPricesInvariantly` (`ProvidersViewModelTests.cs:72-86`) e `Save_RejectsNegativePrices` (`:88-100`). Resíduo N23 ("abc" → 0, `"1.234"` ambíguo). |
| **N4 — "Nova tradução" sem flush** | **corrigido** | `EditorViewModel.cs:444-447` chama `FlushNow()` antes de `IsBusy = true`; testes existentes passam. Resíduo N24 (limpa a sugestão antes da chamada). |
| **N5 — cliente OpenAI por chamada sem descarte** | em aberto | `OpenAiChatCompletionClient.cs:32`; sem teste do adapter. |
| **N6 — `RecordUsage` só com `PromptTokens > 0` / provedor do fim** | em aberto | `EditorViewModel.cs:572-587`. |
| **N7 — "US$" fixo e 4 casas** | em aberto | `EditorViewModel.cs:601-603`. |
| **N8 — contexto só editável com segmento / rótulo "adicional" vs `FixedContext`** | em aberto | `EditorView.axaml:59,154-159,271`; `EditorViewModel.cs` `SaveContext`; sem teste ponta-a-ponta. |
| **N9 — "Editar" em code-behind e caret não posicionado** | parcial | teste `Editar_AppliesTheSuggestionAsDraft` (`EditorViewModelTests.cs:258-275`); `EditorView.axaml.cs:57-66` só faz `Focus()`. |
| **N10 — seleção/máscara após `Reload`; rename case-only** | em aberto | `ProvidersViewModel.cs:65-77,123-155`; resíduo N14 do core. |
| **N11 — artefatos de build sem o pacote** | em aberto (test bin de 11:46 ainda sem `AgentFrameworkToolkit.OpenAI.dll`/`OpenAI.dll`) | requer `dotnet restore` antes de rodar o app; não é fonte. |
| **N12 — lacunas de teste** | parcial (novos testes de capítulo/preço; import/app-bar só por sonda; uso/sessão por `Contains`; sem `IsBusy` pós-erro) | `EditorViewModelTests.cs:230-284`; `ProvidersViewModelTests.cs:72-100`. |
| **N13 — TM com target vazio marca traduzido** | em aberto | `EditorViewModel.cs:533-544`. |
| **N14 — `MainWindowViewModel.Http` não descartado** | em aberto | `MainWindowViewModel.cs:53`. |
| **N15 — janela de provedores sem scroll** | em aberto | `ProvidersWindow.axaml:1-8`. |
| **N16 — linha em branco dupla no README** | em aberto | `README.md:29-30`. |

### B1 fechado — evidência das sondas

Sonda in-process sobre as assemblies de HEAD, com um `ITranslator` bloqueante e dois capítulos:

```
A whileBusy current=1 busy=True
A stored #0='TRADUZIDO' #1='' busy=False
A normalNext current=2
A rowSelection current=1
B afterSwitch selected='Cap 1' current=1 busy=True
B afterDone cap1#0='TRADUZIDO' cap2#0=''
B normalChapterSwitch selected='Cap 2' current=1 target='' busy=False
C usage='sessão 1 · US$ 0,0020 · cache 40% | projeto 1 · US$ 0,0020 · cache 40%'
D importWhileBusy chapters=1 selected='Cap 1' busy=True
D importAfterDone chapters=2 selected='Cap 4' busy=False
```

E o app bar, com o editor aberto pelo caminho real (`OpenProject` + factory bloqueante injetada):

```
before busy=True view=EditorViewModel title='Proj 1'
showWhileBusy view=EditorViewModel title='Proj 1' sameEditor=True
openWhileBusy view=EditorViewModel title='Proj 1' sameEditor=True
afterDone busy=False view=EditorViewModel title='Proj 1'
showAfterDone view=ProjectsViewModel title='LiteraryTranslator'
openAfterDone view=EditorViewModel title='Proj 2'
```

Cenário A: Próxima durante a tradução não troca; o resultado fica no segmento 1; depois de terminar,
Próxima e seleção de linha funcionam (`current=2`, depois `current=1`). Cenário B: selecionar Cap 2
durante a tradução reverte para Cap 1; o resultado vai para Cap 1 #0 e Cap 2 fica vazio; depois de
terminar, trocar para Cap 2 funciona (`selected='Cap 2'`). Cenário D: importar durante a tradução não
cria capítulo (`chapters=1`); depois de terminar, importa (`chapters=2`, `Cap 4`). App bar:
`ShowProjects`/`OpenProject` não trocam a view enquanto ocupado e voltam a funcionar depois.

O teste `Translate_WhileBusy_BlocksChapterSwitch` (`EditorViewModelTests.cs:230-256`) cristaliza o
caminho de capítulo; os caminhos de import/app bar foram cobertos por sonda porque exigem a view/window.

### Regressões verificadas

- **Capítulo normal:** troca depois da tradução funciona (B) e `OnSelectedChapterChanged` não reverte
  quando `IsBusy` é falso.
- **Importação normal:** funciona depois da tradução (D); o guard só age com `IsBusy`.
- **Próxima/Anterior e seleção de linha:** funcionam depois da tradução (A); continuam bloqueadas
  durante.
- **Autosave/undo/status/QA:** suíte 167 verde; nenhuma alteração no `AutosaveCoordinator` ou no
  caminho de `TargetText`.
- **Sugestões:** `Reutilizar`/`Nova tradução` continuam cobertos; `Editar` ganhou teste de VM
  (`EditorViewModelTests.cs:258-275`).
- **Janela de provedores:** `Save_ParsesDecimalPricesInvariantly` e `Save_RejectsNegativePrices`
  passam; o resto dos testes de provedores continua verde.
- **Hints:** sonda acima; os quatro estados (provedor+chave, offline+chave, sem provedor online,
  sem provedor offline) estão coerentes.

### Novos achados não bloqueantes (do fix final)

- **N17 — `Ctrl+O` durante a tradução ainda abre o seletor de arquivos.** O `MenuItem` está
  desabilitado, mas o handler de atalho (`EditorView.axaml.cs:24-27`) chama `OnImportClick` direto;
  o usuário escolhe um arquivo e `ImportChapter` retorna silenciosamente (`EditorViewModel.cs:237-242`).
  Não corrompe nada; só é um no-op confuso. Correção: checar `IsBusy` no handler ou no `OnImportClick`.
- **N18 — Botões do app bar continuam habilitados durante a tradução.** `ShowProjects`/`OpenProject`
  retornam sem feedback (`MainWindowViewModel.cs:82-109`); o usuário clica "Projetos" e nada acontece.
  Funcionalmente correto; falta desabilitar/avisar.
- **N19 — Fechar a janela durante a tradução não cancela a chamada.** `OnClosing` faz flush e o app
  encerra; `AutosaveCoordinator.Dispose` só cancela o timer. Uma continuação tardia pode recriar o
  timer e gravar/registrar uso depois do dispose. Não há corrupção da UI (o app está saindo); falta
  cancelamento.
- **N20 — Sem indicador "Traduzindo…".** Só os controles ficam desabilitados; uma chamada lenta
  (LLM/MyMemory) prende a navegação sem mostrar progresso nem oferecer cancelar. Não é critério de
  aceitação, mas é UX relevante.
- **N21 — Destino/STATUS/B-I-U/ações de sugestão continuam habilitados durante a tradução.**
  Digitar/alterar status durante a chamada é sobrescrito por `ApplyOutcome`; `Reutilizar`/`Editar`
  são difíceis de alcançar nesse estado. Não bloqueante.
- **N22 — Cobertura nova ainda parcial.** `Translate_WhileBusy_BlocksChapterSwitch` cobre capítulo,
  mas import/app bar são só sonda; `UsageText_ShowsSessionAndProject` usa `Contains`; não há teste de
  `IsBusy` após erro nem de `NaN`/`Infinity`/preço de saída. Não bloqueante.
- **N23 — `ParsePrice` aceita `"abc"` como 0 e `"1.234"` como 1,234.** `NaN`/`Infinity`/negativo
  agora são rejeitados; um texto não numérico ainda vira 0 e é salvo como preço zero. Não bloqueante.
- **N24 — `NovaTraducao` ainda limpa a sugestão antes da chamada.** Se a chamada falhar, a sugestão
  já não pode ser reaplicada (`EditorViewModel.cs:443-445`). Resíduo do N4.
- **N25 — `UsageText` segue com "1 chamadas" e "US$" fixo.** Cosmético/moeda (N7).

### O que foi verificado

- **Git.** `HEAD = 6b31e09`; `git status --porcelain` vazio no início. Li os diffs de `42425b6` e
  `44db3ad` e o `git show` de `6b31e09` (só `STATE.md`, `README.md` e o review). Nenhum fonte/teste
  foi modificado; a única escrita no repo é esta seção.
- **Build (comando prescrito).** Continua bloqueado pelo sandbox:
  `dotnet build "LiteraryTranslator.slnx" --no-restore -p:UseSharedCompilation=false -nodeReuse:false -maxcpucount:1 -v:m`
  → **exit 1**, `MSB3883 ... Access to the path '\\.\pipe\LOCAL\dotnet_ee1f...' is denied` no
  `LiteraryTranslator.Core.csproj`. **Fallback:** compilei os fontes de VM da UI de HEAD com csc +
  refs de Avalonia/CommunityToolkit + source generator do MVVM → **exit 0** (só CS1701). As DLLs de
  Core/UI/testes em `bin` são de 11:44:21/11:44:25/11:46:03, posteriores aos fontes (11:42:06); o
  build 0/0 local do lead não pôde ser reproduzido neste sandbox.
- **Testes (comando prescrito).** `dotnet test ... --no-build ...` → **exit 1 antes de qualquer
  teste**: `System.UnauthorizedAccessException: Access to the path '\\.\pipe\LOCAL\dotnet_...' is
  denied` ao subir o testhost. Runner in-process de reflexão sobre
  `tests/LiteraryTranslator.Tests/bin/Debug/net10.0/LiteraryTranslator.Tests.dll` (com
  `e_sqlite3.dll` do `runtimes/win-x64/native`):
  **`PASS=167 FAIL=0 SKIP=0 TOTAL=167`** (exit 0). Contagem estática: **167 `[Fact]`, 0 `[Theory]`,
  0 `Skip`**. Bate com o 167/167 local do lead.
- **Sondas (assemblies de HEAD; nenhuma chamada a provedor real).** A–D, app bar e hints com as
  saídas acima. O adapter OpenAI não mudou desde `52f0e56`; a sonda loopback anterior (endpoint
  customizado, `system`+`user`, `cached=40`, 401 e conteúdo vazio sem target) continua valendo.
  Nenhuma chamada externa; só loopback local.
- **Não feito.** Sem GUI (os `IsEnabled`/combo e o revert do capítulo são evidência estática + VM);
  sem build completo e sem testhost neste sandbox. O artefato de testes/Desktop continua com assets
  antigos (N11): para rodar o app com LLM é preciso `dotnet restore` antes.

### Doc drift no HEAD

- **`STATE.md:69-70`** agora descreve "lock de navegação (segmento, capítulo e importação)", que
  confere com o código.
- **`STATE.md:204-209`** registra a re-review anterior (B1 parcial, 167 testes) e os fixes
  `42425b6`/`44db3ad`; o veredito final APROVADO ainda não está registrado (é esta seção).
- **`STATE.md:65`** removeu a dependência "S1-26/27 dependem do S4"; correto (o flush existe em
  "Traduzir" e "Nova tradução").
- **`README.md:55,92`** dizem 167, que confere; `README.md:19` ("custo e cache por projeto/sessão")
  agora confere com a UI.
- **`STATE.md:52`** ainda diz "Atualizado: 2026-12-05", embora os commits de 2026-12-06 tenham
  mudado o estado; atualizar a data.
- **`DESIGN-SYSTEM.md:99-120`** continua sem a entrada **Provedores** na barra do app, a janela de
  provedores, a ação **Traduzir**, o painel de sugestão, os hints e o campo **Contexto adicional**
  (`EditorView.axaml:150-155`); último update 2026-12-05.
- **`README.md:29-30`** ainda tem a linha em branco dupla (N16).

### Veredito final

**APROVADO.** B1 e B2 estão corrigidos; os critérios S4-5/S4-6 e as regressões S1–S3 verificáveis
neste ambiente estão atendidos. Restam apenas os achados não bloqueantes N5–N25, os resíduos de
teste/artefato (N11/N12/N22) e o drift de documentação acima.
