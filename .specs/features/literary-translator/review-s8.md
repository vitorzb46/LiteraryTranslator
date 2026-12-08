# Review — LiteraryTranslator, fatia S8 (ortografia, gramática e atalhos de teclado)

**VEREDITO: REPROVADO.** O núcleo de ortografia, a gramática sob demanda e a fiação dos atalhos
existem e os caminhos principais funcionam na leitura do código, mas a UI do sublinhado tem dois
defeitos de renderização (B1 e B2), a checagem gramatical pode furar o modo offline (B3), os
atalhos não são globais e o `Ctrl+Enter` em voo insere newline (B4), e `SpellErrors` obsoleto depois
de undo/replace pode substituir o trecho errado (B5). S8-1, S8-3, S8-6, S8-9, S8-13 e S8-14 não
passam; S8-2, S8-4, S8-5, S8-7, S8-8, S8-10, S8-11 e S8-12 estão aprovados com ressalvas.

## Escopo e método

- HEAD revisado: `452e16b`; árvore limpa (`git status --porcelain` vazio). S8 = `7c86246` (S8-1),
  `2e23573` (S8-2), `7c40ef4` (S8-3), `b5d77b8` (S8-4), docs `5325700`/`dfbf5a5`/`452e16b`.
- Revisão adversarial somente leitura; nenhum arquivo do repo foi alterado além deste review.
- **Não rodei `dotnet build` nem `dotnet test`** (restrição para não competir com o build do lead).
  Não rodei o app; B1/B2 são conclusões estáticas do template/tema/invalidação do Avalonia 12.2.0,
  não observações de tela.
- Evidência = `arquivo:linha` do repo, IL desassemblado das DLLs já compiladas (`ildasm` do Windows
  SDK) ou fonte do Avalonia 12.2.0/tema Fluent empacotado. Nenhum resultado de teste abaixo é
  alegado como executado por mim.

## Placar por critério

| Critério | Status | Evidência / observação |
| --- | --- | --- |
| S8-1 ortografia em tempo real | **REPROVADO** | Núcleo correto (`SpellCheckService.cs:20-38,148-194`), mas o sublinhado fica escondido sob a superfície focada (B1) e não acompanha o scroll (B2); erro obsoleto após undo/replace (B5). |
| S8-2 dicionário por idioma / aviso | APROVADO | `SpellCheckService.cs:73-137` resolve `pt-BR`/`pt_BR`/`pt` e devolve “Dicionário de <idioma> não instalado.”; `IsSpellDictionaryMissing`/`SpellDictionaryMessage` em `EditorViewModel.cs:461-466` e `EditorView.axaml:344-345`. Ressalvas N1/N2. |
| S8-3 menu de contexto (5 sugestões + adicionar) | PARCIAL | Menu implementado (`EditorView.axaml.cs:158-200`; `SpellCheckTextBox.cs:35-36,109-119`), com recortar/copiar/colar; depende do sublinhado visível (B1) e da posição correta do erro (B5). |
| S8-4 tags/`&lt;`/`&gt;` ignorados | APROVADO | `SpellCheckService.cs:148-194`; teste `SpellCheckServiceTests.cs:25-36` cobre `<b>`, `</b>`, `&lt;`, `&gt;` e a posição. |
| S8-5 gramática sob demanda via LLM | APROVADO | `GrammarService.cs:15-40`; `EditorViewModel.cs:414-448`; testes `GrammarServiceTests.cs:25-64` e `EditorViewModelTests.cs:496-531`. Ressalva N4. |
| S8-6 offline/sem provedor = indisponível, sem chamada | **REPROVADO** | Sem provedor/chave funciona (`EditorViewModel.cs:476-496`; teste `:496-506`), mas o offline é um campo cacheado (B3). |
| S8-7 gramática nunca na digitação | APROVADO | Única chamada é `CheckGrammarAsync` (`EditorViewModel.cs:414-448`); `OnTargetTextChanged` só chama `RefreshSpelling` (`:568-586`). |
| S8-8 `Ctrl+S` = flush | APROVADO | `EditorView.axaml:334` (`FlushCommand`) e `EditorView.axaml.cs:125-128`; comando em `EditorViewModel.cs:409-412`. |
| S8-9 `Ctrl+Enter` = traduzir | PARCIAL | Binding no target (`EditorView.axaml:335`), mas é consumido pelo `TextBox` quando o foco está no ORIGINAL/notas; em voo vira newline (B4). |
| S8-10 `Ctrl+F` = focar busca | APROVADO | `EditorView.axaml.cs:117-120` e `OpenSearch` (`:48-57`); já coberto no S7. Sem binding próprio (não há conflito). |
| S8-11 `Ctrl+H` = localizar/substituir | APROVADO | `EditorView.axaml.cs:121-124` e `OpenReplace` (`:62-71`). |
| S8-12 `Ctrl+K` = QA do capítulo | APROVADO | `EditorView.axaml:336`, `EditorView.axaml.cs:133-136`, `EditorViewModel.cs:1061-1076`. Ressalva N5 (sem `IsBusy`/flush). |
| S8-13 `Alt+Down` = próximo com flush | PARCIAL | Binding no target (`EditorView.axaml:338`) e `MoveAsync` com flush (`EditorViewModel.cs:898-916`), mas não é global: o `TextBox` focado consome a seta (B4). |
| S8-14 `Alt+Up` = anterior com flush | PARCIAL | Mesmo caso de S8-13 (`EditorView.axaml:337`; `EditorViewModel.cs:875-916`). |

## Bloqueantes

### B1 — o sublinhado vermelho é desenhado **abaixo** da superfície opaca do `TextBox` focado

`SpellCheckTextBox.Render` desenha as linhas no `Render` do próprio `TextBox`
(`SpellCheckTextBox.cs:76-107`), portanto **antes** dos visual children do template (a ordem do
Avalonia é o desenho do controle e depois os filhos; `Visual.Render`/`VisualChildren`). O template do
Fluent 12.2.0 coloca o fundo em `Border#PART_BorderElement`, e o estado `:focus` do tema troca esse
fundo para `TextControlBackgroundFocused` (`TextBox.xaml`, `^:focus /template/
Border#PART_BorderElement`), que resolve para `SystemControlBackgroundAltHighBrush`; no tema
instalado (`Avalonia.Themes.Fluent 12.2.0`) esse brush é `SystemAltHighColor` = `#FFFFFFFF` (claro) /
`#FF000000` (escuro) — opaco. O `TextBox.editor` do app deixa o fundo transparente no estado normal
(`Controls.axaml:128-131`), mas **não** neutraliza o fundo do estado focado; a regra que tentava
achatar o template usa o nome errado do part (`Border#PART_Border`, `Controls.axaml:155`; o template
12.2.0 usa `PART_BorderElement`) e, além disso, um `Style` comum tem prioridade menor que o
`StyleTrigger` do tema.

Consequência: com o campo de tradução focado — exatamente o estado de digitação — o fundo opaco
cobre as linhas e o usuário não vê sublinhado nenhum; ao sair do campo, as linhas reaparecem. É a
negação de S8-1/S8-3 na prática. Evidência: `SpellCheckTextBox.cs:76-107`;
`Controls.axaml:128-131,152-159`; tema Fluent 12.2.0 (`src/Avalonia.Themes.Fluent/Controls/TextBox.xaml`,
`Accents/FluentControlResources.xaml`, `Accents/BaseColorsPalette.xaml`); a DLL do tema instalada
contém `PART_BorderElement` e `TextControlBackgroundFocused`.

### B2 — o sublinhado não acompanha o scroll vertical

O desenho é invalidado apenas por `SpellErrors` (`AffectsRender` em `SpellCheckTextBox.cs:24-27`) e
pelo `Bounds` do próprio `TextBox` (`Visual` registra `AffectsRender` para `Bounds`). O scroll não
muda o `Bounds` do `TextBox`: o `ScrollContentPresenter` do `PART_ScrollViewer` muda `Offset`
(`ScrollContentPresenter.OnPropertyChanged` → `InvalidateArrange`), re-arranja o `TextPresenter`, e
o `TextBox` (pai) não é invalidado. Como o texto é desenhado pelo `TextPresenter` (filho) e as linhas
pelo `TextBox`, rolar a roda move o texto e deixa as linhas nas posições antigas até a próxima
digitação (que troca `SpellErrors`) ou re-layout da janela. Também não há `ScrollChanged` no código.

Consequência: depois de rolar um target longo, o sublinhado fica sobre as palavras erradas (e o
clipping é só `new Rect(Bounds.Size)`, `SpellCheckTextBox.cs:92`, não o viewport do
`ScrollViewer`). É uma violação direta do “sublinhar as palavras não reconhecidas” e do próprio
comentário de S8-4 (“acompanha wrap/scroll”). Evidência: `SpellCheckTextBox.cs:24-27,76-107`;
`ScrollContentPresenter.cs` (Offset → InvalidateArrange; 12.2.0); `Visual.InvalidateVisual`.

### B3 — modo offline obsoleto: gramática envia texto à LLM mesmo com o app offline

`IsOffline` é copiado para o `EditorViewModel` em `UpdateTranslationHints`
(`EditorViewModel.cs:812-828`, chamado no construtor `:289` e em `RecordUsage`). O
`BuildGrammarService` decide por esse campo (`:476-496`). A janela de Provedores grava o setting
offline (`ProvidersViewModel.cs:208-212`), mas `MainWindow.OnProvidersClick` apenas fecha o diálogo
(`MainWindow.axaml.cs:11-20`) e o editor continua o mesmo objeto: `IsOffline` fica com o valor
anterior. A tradução não tem esse problema porque relê o setting a cada chamada
(`EditorViewModel.cs:729`), o que comprova a assimetria.

Sequência reproduzível: abrir um projeto; abrir Provedores; marcar offline e salvar; voltar ao
editor; clicar “Gramática”. `IsOffline` continua `false`, o provedor/chave existem, e
`GrammarService.CheckAsync` chama a LLM com o target. Viola S8-6 (“não enviar nenhum texto”).
Evidência: `EditorViewModel.cs:222,476-496,729,812-828`; `ProvidersViewModel.cs:208-212`;
`MainWindow.axaml.cs:11-20`.

### B4 — `Ctrl+Enter`, `Alt+Up` e `Alt+Down` não são globais e o `Ctrl+Enter` em voo insere newline

Os `KeyBindings` que funcionam de fato estão no `TargetBox` (`EditorView.axaml:334-338`); o handler
de `KeyDown` do `EditorView` (`EditorView.axaml.cs:74-138`) é a rede de segurança para os demais
focos, mas só roda quando o evento **não** foi tratado antes. O `TextBox` do Avalonia 12.2.0 trata:

- `Key.Enter` com `AcceptsReturn` — insere newline (ou só marca `handled` se read-only), inclusive
  com `Ctrl` pressionado (`TextBox.OnKeyDown`, caso `Key.Enter`; `e.Handled` no fim);
- `Key.Up`/`Key.Down` — move o caret e marca `handled` quando o caret muda (`TextBox.OnKeyDown`,
  casos `Key.Up`/`Key.Down`; `if (handled || movement) e.Handled = true`).

Assim, com foco no `SourceBox` (read-only, `AcceptsReturn=True`, `EditorView.axaml:282-288`), em
qualquer caixa de texto do painel de notas (`EditorView.axaml:583-584`) ou em outra `TextBox` da
árvore principal:

- `Ctrl+Enter` não traduz (o `TextBox` consome o Enter);
- `Alt+Up`/`Alt+Down` movem o caret em vez de navegar (o `TextBox` consome as setas e não há
  KeyBinding nesses controles).

Além disso, quando uma tradução está em voo, o `AsyncRelayCommand.CanExecute` do `TranslateCommand`
é `false` (execução concorrente desabilitada por padrão no CommunityToolkit.Mvvm 8.4.0);
`KeyBinding.TryHandle` então **não** marca o evento e o `TextBox` focado insere um newline no target
antes de o handler do `EditorView` ser alcançado. O código de `OnKeyDown` chama
`TranslateCommand.Execute` sem consultar `CanExecute`, mas o `TranslateAsync` tem guarda de
`IsBusy`; o efeito colateral (newline) permanece. A situação de “dupla execução” clássica não ocorre
no caminho normal — o `KeyboardDevice` processa os KeyBindings **antes** de levantar o `KeyDown` e
marca `Handled` —, mas falha justamente quando o comando está em execução. Evidência:
`EditorView.axaml.cs:74-138`; `EditorView.axaml:334-338`; `KeyboardDevice.ProcessRawEvent`
(KeyBindings antes de `RaiseEvent`); `TextBox.OnKeyDown` (12.2.0); `AsyncRelayCommand.cs` 8.4.0
(`CanExecute`/`Execute`).

### B5 — `SpellErrors` obsoleto depois de undo/replace pode substituir o trecho errado

`RefreshSpelling` é chamada na digitação (`EditorViewModel.cs:568-586`) e no `LoadCurrent`
(`:972-994`), mas **não** em `ApplyHistory` (undo/redo, `:1121-1141`) nem nos caminhos de replace
no target (`ReplaceAll` `:1385-1398`; `ConfirmReplace` `:1499-1515`), que escrevem `TargetText` sob
`_suppress`. A lista `SpellErrors` continua com as posições do texto anterior. O menu de contexto
usa exatamente essas posições (`EditorView.axaml.cs:166-186`; `SpellCheckTextBox.cs:35-36,109-119`)
e `ReplaceWord` só valida `Start + Length < text.Length`, sem conferir que o trecho ainda é
`error.Word`. Depois de um undo que mude o comprimento, clicar em uma sugestão pode substituir a
faixa antiga em outro trecho (corrupção silenciosa), e o pior caso é o menu oferecer sugestões de
uma palavra que não está mais ali. Evidência: `EditorViewModel.cs:1121-1141,1385-1398,1499-1515`;
`SpellCheckTextBox.cs:109-119`; `EditorView.axaml.cs:166-186`.

## Não bloqueantes relevantes

- **N1 — nenhum dicionário é distribuído.** Não há `.dic`/`.aff` no repo (`glob **/*.{dic,aff}` vazio)
  e não há UI de instalação; o README só informa a pasta (`README.md:33`). Como S8-2 prevê o aviso de
  ausência, não reabre o veredito, mas o recurso fica inerte até o usuário copiar os arquivos; a
  mensagem de `AppPaths.DictionariesDirectory` (`AppPaths.cs:18-27`) é o único caminho.
- **N2 — resolução do dicionário:** `FindFile` (`SpellCheckService.cs:117-137`) resolve `.dic` e
  `.aff` de forma independente; um `pt-BR.dic` com `pt.aff` é aceito como par. O cache guarda `null`
  para sempre (`:82-95`), então instalar o dicionário com o app aberto só vale após reiniciar. O
  nome do arquivo custom usa a caixa original (`SafeLanguage`, `:145-146`), o que difere em
  filesystem case-sensitive.
- **N3 — lacunas de teste:** não há teste de UI/controle (`SpellCheckTextBox.Render`,
  `ErrorAtCaret`, `ReplaceWord`, menu, sublinhado, scroll) nem dos atalhos (o teste
  `Navigation_FlushesTheCurrentSegment` cobre o `MoveAsync`, não o KeyBinding). `Suggest` só assere
  `<= 5` (`SpellCheckServiceTests.cs:51-58`), o que passaria com zero sugestões. Offline da
  gramática não é exercitado (`EditorViewModelTests.cs:496-506` cobre “sem provedor”, com o setting
  offline default `false`). O teste do S8-2 com LLM usa a factory e não cobre a navegação durante a
  chamada.
- **N4 — gramática concorrente com a navegação:** `IsGrammarBusy` não bloqueia a troca de segmento;
  a resposta de um segmento pode aparecer no painel do próximo (o `LoadCurrent` limpa
  `HasGrammarResult`, mas a resposta em voo o reacende, `EditorViewModel.cs:972-994,414-448`). Não há
  cancelamento nem descarte do resultado ao fechar/trocar de segmento.
- **N5 — `Ctrl+K` sem guarda/flush:** `RunChapterQa` (`:1061-1076`) lê `_segments` em memória e não
  faz `FlushNow`; com 0 segmentos o botão do painel continua habilitado e não há a mensagem
  “Nenhum segmento para verificar” de S6-10 (pré-existente, não introduzido por S8).
- **N6 — rótulo:** o botão diz “Gramática” (`EditorView.axaml:298`), enquanto S8-5 nomeia
  “Verificar gramática”; a ação e a mensagem estão corretas, o rótulo difere.
- **N7 — risco de crash/IO:** `SpellCheckService.AddWord` cria diretório e faz `AppendAllLines` sem
  `try` (`SpellCheckService.cs:52-71`), e `AppPaths.DictionariesDirectory` (chamado no ctor de
  `MainWindowViewModel`, `MainWindowViewModel.cs:74`) cria a pasta sem tratamento; permissão/IO
  indisponível vira exceção na UI. O `Load` já trata (`:97-114`).
- **N8 — performance:** cada tecla roda `UpdateProgress` (estatísticas do capítulo inteiro),
  `RefreshQa` e `RefreshSpelling` (`EditorViewModel.cs:568-586`); a primeira checagem carrega o
  Hunspell de forma síncrona na UI thread (`SpellCheckService.cs:97-107`). O cache evita o re-load,
  mas o primeiro keystroke pode travar em dicionários grandes.
- **N9 — `ErrorAtCaret` inclusivo:** `CaretIndex <= Start + Length` (`SpellCheckTextBox.cs:35-36`)
  trata o caret imediatamente após a palavra como dentro dela; e com uma seleção ativa o
  right-click pode não mover o caret (lógica do `TextBox`), mostrando sugestões de outra palavra.
- **N10 — `ReplaceWord` usa `Text =`** (`SpellCheckTextBox.cs:117`) em vez do `SetCurrentValue` que
  `EscapingTextBox.Insert` usa (`EscapingTextBox.cs:64`). No Avalonia 12.2.0 isso **não** desliga o
  binding TwoWay: o binding local continua e o write-back atualiza `TargetText` (comportamento
  coberto pelos testes `Local_Binding_Overwrites_Local_Value` e `TwoWay_Binding_Should_Update_Source`
  do Avalonia), então não é B — mas foge da convenção registrada em S2-B5 e não tem teste; se o
  binding mudar de modo, a troca deixa de persistir.
- **N11 — README contraditório:** `README.md:31` ainda diz “falta a UI de sublinhado”, enquanto
  `:33` documenta a UI pronta.
- **N12 — detalhes de UI:** itens Recortar/Copiar/Colar sempre habilitados (sem `CanCut`/`CanCopy`/
  `CanPaste`); sem `AutomationProperties.Name` no sublinhado/menu; o painel de gramática tem
  `MaxHeight=140` sem `ScrollViewer` (`EditorView.axaml:353-354`), cortando respostas longas; a cor
  `#D32F2F` é hard-coded num controle, fora dos tokens (AD-010).
- **N13 — efeitos de teste:** `MainWindowViewModel` agora cria a pasta `Dictionaries` em
  `%LocalAppData%` ao ser construído (também nos testes); os testes de VM que não injetam
  `SpellCheckService` leem o dicionário real da máquina (`EditorViewModelTests.cs:65-73`), tornando
  o resultado dependente do ambiente.

## Verificação

- **Build/teste: não executados.** O lead reporta 0 avisos / 0 erros e 236/236; não reproduzi. O
  testhost neste sandbox continua sujeito ao aborto em `Process.set_EnableRaisingEvents` (ver
  `.specs/LESSONS.md` §1); `dotnet build`/`dotnet test` foram proibidos pelo pedido.
- `git rev-parse HEAD` = `452e16baa42890a5d9f67c58a655e50d1f6065b3`; `git status --porcelain` vazio.
- Contagem independente na fonte: 236 `[Fact]`/`[Theory]` (0 `[InlineData]`), coerente com o
  “236” do lead e com o README (`README.md:63`).
- Sonda de bytes na DLL de testes já compilada: os oito testes de S8 estão presentes
  (`SpellErrors_AreComputedForTheTarget`, `MissingSpellDictionary_ShowsTheMessage`,
  `CheckGrammar_WithoutLlm_ShowsUnavailable`, `CheckGrammar_WithLlm_ShowsTheSuggestions`,
  `CheckGrammar_WithNoTarget_ShowsNothingToCheck`, `AddWord_MakesTheWordKnownAndPersistsIt`,
  `Check_FindsUnknownWordsAndIgnoresInlineTagsAndEscapes`, `Suggest_ReturnsAtMostFiveSuggestions`).
  A DLL de testes (20:54:43) é posterior às fontes de S8-4 (20:54:07).
- Desassemblagem IL da DLL compilada (`ildasm`): `EscapingTextBox.Insert` chama
  `AvaloniaObject.SetCurrentValue<string>(TextProperty, ...)`; `SpellCheckTextBox.ReplaceWord` chama
  `TextBox.set_Text` (`SetValue` a `LocalValue`). A DLL também contém `SpellCheckTextBox`,
  `ErrorAtCaret`, “Adicionar ao dicionário”, “Sem sugestões” e as mensagens de gramática. O valor
  dessa sonda está em separar N10 de um bloqueante: o TwoWay do Avalonia continua escrevendo no
  `TargetText`, então não há perda de dados só por esse setter.
- Tema Fluent 12.2.0 instalado: a DLL contém `PART_BorderElement` e
  `TextControlBackgroundFocused`; `BaseColorsPalette.xaml` define `SystemAltHighColor` como
  `#FFFFFFFF`/`#FF000000` (opaco). É a base de B1. O seletor do app `Border#PART_Border`
  (`Controls.axaml:155`) não casa com o part do template.
- Fonte do Avalonia 12.2.0 usada para B2/B4: `ScrollContentPresenter.OnPropertyChanged(Offset)` →
  `InvalidateArrange`; `KeyboardDevice.ProcessRawEvent` processa KeyBindings antes do `KeyDown`;
  `TextBox.OnKeyDown` trata Enter (com `AcceptsReturn`) e setas e marca `e.Handled`; `Visual`
  invalida o próprio `Render` por `AffectsRender` (Bounds/SpellErrors), não o pai ao rolar.
- **Não houve** execução do app nem screenshot; B1/B2 são análise estática do caminho de
  template/renderização. Se o lead rodar o app, basta focar o target e digitar `mundoo` (B1) e rolar
  um target longo (B2) para confirmar/refutar visualmente.

## Fix list

1. **B1** — mover o desenho para a camada certa (um `TextPresenter`/controle dentro do template, ou
   um overlay acima do `ScrollViewer`) ou neutralizar o fundo focado do `Border#PART_BorderElement`
   para o `TextBox.editor`, com um teste visual/screenshot de foco. A correção do nome
   `Border#PART_Border` → `PART_BorderElement` em `Controls.axaml:155` é necessária mas não basta
   (o `StyleTrigger` do tema vence um `Style` comum).
2. **B2** — invalidar o desenho no scroll (`ScrollViewer.ScrollChanged`/`Offset`/`TextPresenter`
   `Bounds`) e recortar ao viewport do `ScrollViewer`, não a `Bounds.Size`; alternativa robusta é
   desenhar dentro do `TextPresenter`.
3. **B3** — reler `_shell.Settings.Get("offline")` dentro de `BuildGrammarService` (como
   `BuildTranslationService` faz em `:729`) ou atualizar os hints ao fechar a janela de Provedores;
   adicionar teste do toggle offline com um `grammarFactory` que conta chamadas.
4. **B4** — mover os `KeyBindings` para o `EditorView`/`UserControl` (o `KeyboardDevice` os resolve
   para qualquer foco descendente, antes do `TextBox`) ou usar `handledEventsToo`/túnel; cobrir
   `Ctrl+Enter` no `SourceBox`, nas notas e em voo (não deixar cair no Enter do `TextBox`).
5. **B5** — chamar `RefreshSpelling` em `ApplyHistory` e nos caminhos de replace no target; em
   `ReplaceWord`, validar que `text.Substring(error.Start, error.Length) == error.Word` antes de
   substituir (e descartar o item/avisar se não bater).
6. **Testes** — `SpellCheckTextBox` (binding/write-back, `ReplaceWord`, faixa exata, `ErrorAtCaret`,
   invalidação por `SpellErrors`), atalhos por foco, offline da gramática, `FindFile` com
   `pt-BR`/`pt_BR`/`pt`, `Suggest` com ≥1 e ≤5, e o caminho “dicionário ausente → sem sublinhado”.
7. **Produto/documentação** — decidir se o app distribui um dicionário (ou uma UI de instalação);
   corrigir `README.md:31`; registrar em `.specs/STATE.md` a decisão de não distribuir dicionários,
   se for intencional.
