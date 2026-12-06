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
