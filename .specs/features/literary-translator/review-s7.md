# Review — LiteraryTranslator, fatia S7 (busca, replace, TM, notas, estatísticas, export bilíngue)

**VEREDITO: REPROVADO.** S7-2, S7-3 e S7-5 têm bloqueantes; S7-1, S7-4, S7-6, S7-7/8 e S7-9 estão
aprovados. O fix pass abaixo corrige os cinco bloqueantes; a re-review fica pendente.

## Escopo e método

- HEAD revisado: `ea0476f`; S7 = `703b0f9` (S7-1), `d1bf68c` (S7-2), `fe5f8e3` (S7-3), `9f99147`
  (S7-4), `8a4809c` (S7-5), `105e5b7` (S7-6), `de6edc1` (S7-7/8), `222b244` (S7-9), docs
  `7415311`/`b05c9b8`/`ea0476f`.
- Oito revisores independentes, um por sub-task, em paralelo, somente leitura; nenhum arquivo do repo
  foi alterado por eles. O resultado do S7-9 foi reexecutado em separado porque o output do fan-out foi
  truncado.
- Build/test não foram executados pelos revisores (restrição para evitar builds concorrentes sobre o
  mesmo output). Parte deles rodou sondas in-process (FSI) sobre a DLL de testes já compilada; o lead
  reportou build 0/0 e 218/218 antes do fix pass.
- Evidência = arquivo:linha ou sonda concreta; nenhuma alegação de execução não realizada.

## Placar por sub-task

| Sub-task | Veredito | Bloqueantes | Não bloqueantes |
| --- | --- | --- | --- |
| S7-1 busca (core) | APROVADO | — | NB-1..NB-5 |
| S7-2 UI de busca + Ctrl+F | REPROVADO | B1, B2 | N1..N5 |
| S7-3 localizar/substituir | REPROVADO | B1, B2, B3 | N1..N7 |
| S7-4 busca na TM | APROVADO | — | N1..N11 |
| S7-5 notas por segmento | REPROVADO | B1 | N1..N8 |
| S7-6 estatísticas (core) | APROVADO | — | N1..N5 |
| S7-7/8 export HTML/DOCX (core) | APROVADO | — | N1..N4 |
| S7-9 UI de estatísticas/export | APROVADO | — | NB-1..NB-5 |

## Bloqueantes

### S7-2-B1 — clique na busca ignora `IsBusy`
`ActivateSearchHit` trocava o segmento sem checar `IsBusy`; com uma tradução em voo, o resultado
(calculado do source do segmento antigo) era aplicado e persistido no segmento novo.
Evidência: `EditorViewModel.cs:1152-1167` (sem guarda), `TranslateAsync`/`ApplyOutcome`
(`:530`/`:647-648`) e as guardas de navegação existentes (`MoveAsync`, `GoToSegment`,
`OnSelectedRowChanged`).

### S7-2-B2 — clique na busca não faz flush do autosave
`ActivateSearchHit` trocava `_currentIndex`/`LoadCurrent()` sem `FlushNow()`; o save pendente do
segmento anterior era descartado pelo próximo `Schedule` e a edição se perdia.
Evidência: `EditorViewModel.cs:1160-1164` vs. `OnSelectedRowChanged:449`, `GoToSegment:990`,
`MoveAsync:791`; `AutosaveCoordinator.Schedule` sobrescreve o pendente.

### S7-3-B1 — autosave pendente revertia a substituição
`ReplaceAll`/`ConfirmReplace` gravavam direto no banco e setavam `TargetText` sob `_suppress`, então
o save agendado ao digitar continuava com o texto antigo; um `FlushNow` posterior regravava o alvo
antigo. Sonda do revisor: VM "xia x", banco "Maria mar" após `FlushNow`.
Evidência: `EditorViewModel.cs:1181-1258`/`:1300-1354`, `OnTargetTextChanged:454-471`,
`ScheduleSave:1025-1042`.

### S7-3-B2 — confirmação sem revalidar o trecho
`PendingReplace` guardava só índice/tamanho; se o texto mudasse entre a prévia e o "Confirmar",
o trecho substituído era outro. Sonda: "Maria" → prévia em 0 → texto "ABMaria" → confirmar gerou
"xaria" em vez de rejeitar.
Evidência: `EditorViewModel.cs:1277-1292`/`:1303-1317`.

### S7-3-B3 — replace ignora `IsBusy`
`ReplaceAll`/`ReplaceNext`/`ConfirmReplace` não tinham a guarda; uma tradução em voo podia ser
aplicada ao segmento para o qual o replace navegou. Sonda com `BlockingTranslator`: tradução do
segmento 1 persistida no segmento 2.
Evidência: `EditorViewModel.cs:1260-1297` (sem guarda) e as guardas de navegação existentes.

### S7-5-B1 — notas não entram no snapshot/backup/.ltrproj
`ProjectSnapshotService` copiava projetos, capítulos, segmentos, dicionário, TM, recursos e uso, mas
não `segment_notes`; nem o snapshot nem o `Import` remapeavam notas. O plano S5-12 nomeia notas e o
review do S5 (N14) delegou a correção ao S7. Consequência: restaurar um backup ou importar um
`.ltrproj` perdia todas as notas, sem aviso.
Evidência: `ProjectSnapshotService.cs` (CopyProject/Import) sem `segment_notes`; `BackupService` e
`LtrProjService` usam esse serviço; testes de snapshot não cobriam notas.

## Não bloqueantes relevantes

- **S7-1:** ocorrências sobrepostas puladas; `Trim()` no termo; contexto em unidades UTF-16
  (surrogates); sem normalização Unicode; lacunas de teste (ordem já ordenada, ellipsis de um lado).
- **S7-2:** resultados ficam obsoletos após editar; a busca varre tags/escapes; rótulo é o número do
  segmento, não da ocorrência; Ctrl+F com 0 segmentos (corrigido no fix pass).
- **S7-3:** sem wrap ao chegar ao fim; cancelar não avança; undo não registra a substituição;
  mensagens com ponto final; lacunas de teste (cobertas em parte pelo fix pass).
- **S7-4:** teste de contexto de 100 chars não falharia para um texto inteiro; termo vazio sem teste;
  `HasTmSearchResults` sem binding; busca síncrona carrega a TM inteira; score do texto inteiro pode
  dar 0% para um match válido em entrada longa; contexto UTF-16; lista obsoleta após importar TMX/TBX;
  painel oculto sem segmentos; resultados sem rótulo original/traduzido.
- **S7-5:** rascunho de nota não é limpo ao trocar de segmento; indicador conta notas resolvidas;
  timestamps parseados sem cultura; notas síncronas na UI; sem nomes de acessibilidade; lacunas de
  teste (cascade, migração, reabrir).
- **S7-6:** estatísticas recalculadas a cada tecla (custo O(capítulo)); percentual duplicado com
  `ProgressCalculator`; contagem UTF-16; lacunas de teste (i/u, aninhadas, multi-segmento).
- **S7-7/8:** sem teste de `<u>`/combinação b+i+u; bloqueio só testado no source e com asserção
  frouxa; export grava `Segment.Target` cru (AD-021 fala de `EffectiveText`); exceção após criar o
  `.docx` pode deixar arquivo parcial.
- **S7-9:** mensagem de export reaproveitada entre aberturas (corrigido), `HasBilingualExportError`
  sem cor (corrigido), testes fracos (reforçados), cálculo de stats no caminho de digitação, janela
  fixa pode cortar lista longa.

## Fix pass

Commits: `05d06f8` (busca/replace/export UI) e `e464392` (notas no snapshot/`.ltrproj`).

- **S7-2-B1/B2:** `ActivateSearchHit` agora retorna se `IsBusy` e faz `FlushNow()` antes de trocar o
  segmento; teste `SearchAndReplace_AreBlockedWhileTranslating`.
- **S7-3-B1:** `ReplaceAll`, `ReplaceNext` e `ConfirmReplace` fazem `FlushNow()` no início, antes de
  qualquer escrita/troca de segmento; teste `ReplaceAll_PersistsAfterAFlush`.
- **S7-3-B2:** `ConfirmReplace` revalida o termo na posição pendente; se o texto mudou, descarta e
  mostra "O texto mudou; execute a busca novamente."; teste
  `ReplaceNext_RejectsAConfirmedMatchAfterTheTextChanges`.
- **S7-3-B3:** guarda `IsBusy` nos três comandos; botões "Substituir"/"Substituir tudo"/"Confirmar"
  desabilitados durante a tradução; teste `SearchAndReplace_AreBlockedWhileTranslating`.
- **S7-5-B1:** `ProjectSnapshotService` copia `segment_notes` no snapshot e o `Import` remapeia
  segment ids ao copiar as notas; `SnapshotBackupTests` cobre snapshot, import e `.ltrproj` com nota.
- Não bloqueantes corrigidos: estatísticas/QA após replace no original, refresh da busca após
  substituição um-a-um, reset/cor da mensagem de export, Ctrl+F com 0 segmentos, testes de 0 segmentos
  e DOCX intercalado.

Verificação local: build **0 avisos / 0 erros**; suíte **218 → 224** verde.

---

## Re-review (2026-12-07)

**Escopo e método.** HEAD `ec364bc` (docs); árvore limpa e `git diff e464392 HEAD -- src tests`
vazio — o código em HEAD é exatamente o dos fixes `05d06f8` e `e464392`. Revisão adversarial
somente leitura, focada nos seis bloqueantes, nas regressões de caminho feliz e nos efeitos
colaterais dos próprios fixes. Não rodei `dotnet build` nem `dotnet test`; a execução de testes
neste sandbox também não foi possível (ver "Verificação"). Evidência = `arquivo:linha` ou sonda
concreta; nenhum resultado de teste abaixo é alegado como executado por mim.

### Placar dos bloqueantes

| Blocker | Status | Evidência principal |
| --- | --- | --- |
| S7-2-B1 | **FECHADO** | `EditorViewModel.cs:1165-1170`; teste `EditorViewModelTests.cs:434-459` |
| S7-2-B2 | **FECHADO** | `EditorViewModel.cs:1178-1183`; `AutosaveCoordinator.cs:76-111` |
| S7-3-B1 | **FECHADO** | `EditorViewModel.cs:1208,1296,1343`; teste `EditorViewModelTests.cs:461-474` |
| S7-3-B2 | **FECHADO** | `EditorViewModel.cs:1349-1365`; teste `EditorViewModelTests.cs:476-494` |
| S7-3-B3 | **FECHADO** | `EditorViewModel.cs:1203-1206,1291-1294,1338-1341`; `EditorView.axaml:233-243` |
| S7-5-B1 | **FECHADO** | `ProjectSnapshotService.cs:493-500` (snapshot), `:351-403` (import/remap); testes `SnapshotBackupTests.cs:84,109-110,157-159` |

### Por bloqueante

#### S7-2-B1 — fechado
`ActivateSearchHit` retorna antes de qualquer `FindIndex`/troca quando `IsBusy`
(`EditorViewModel.cs:1165-1170`). `IsBusy` cobre `TranslateAsync` e `NovaTraducaoAsync`
(`:530-541`, `:555-566`), e a guarda é coerente com as demais navegações já existentes
(`:424-431`, `:438`, `:786-789`, `:979-981`). O teste
`SearchAndReplace_AreBlockedWhileTranslating` (`EditorViewModelTests.cs:434-459`) ativa um hit do
segundo segmento durante a tradução e assere que o segmento atual continua o primeiro
(`:446-447`), o que distingue a guarda nova da ausência dela.

#### S7-2-B2 — fechado
A troca de segmento por hit agora faz `FlushNow()` antes de mexer em `_currentIndex`/`LoadCurrent`
(`EditorViewModel.cs:1178-1183`). `FlushNow` é o flush síncrono de uma tentativa do
`AutosaveCoordinator` (`:382`; `AutosaveCoordinator.cs:76-111`), o mesmo caminho já usado por
`OnSelectedRowChanged` (`:449-451`) e `GoToSegment` (`:990-992`). Como o flush ocorre antes de
`LoadCurrent`, o `Schedule` do segmento anterior já foi consumido e não pode ser sobrescrito pelo
próximo `Schedule`.

#### S7-3-B1 — fechado
Os três comandos fazem `FlushNow()` no início, antes de qualquer escrita direta ou navegação:
`ReplaceAll` (`EditorViewModel.cs:1203-1208`), `ReplaceNext` (`:1291-1296`) e `ConfirmReplace`
(`:1338-1343`). As escritas diretas em `Segments.UpdateSource/UpdateTarget` acontecem depois
(`:1232-1239`, `:1372`, `:1385`) e os setters que reexibiriam o texto rodam sob `_suppress`
(`:1260-1263`, `:1274-1276`, `:1374-1377`, `:1390-1392`), então não há novo `ScheduleSave`
capturando o texto antigo depois do replace. O teste `ReplaceAll_PersistsAfterAFlush`
(`EditorViewModelTests.cs:461-474`) reproduz exatamente a sonda original: edita, substitui,
chama `FlushNow` de novo e encontra "xia x" no banco.

#### S7-3-B2 — fechado
`ConfirmReplace` revalida o trecho pendente em `:1349-1365`: verifica limites
(`MatchIndex + MatchLength <= text.Length`) e compara a substring na posição pendente com
`ReplaceFind.Trim()` usando `OrdinalIgnoreCase` — a mesma semântica da prévia
(`TryFindNextReplace`, `:1422-1438`) e de `ReplaceService` (`ReplaceService.cs:26-39`). Se o texto
mudou, limpa `_pendingReplace`, desliga `IsReplacePending`, mostra "O texto mudou; execute a busca
novamente." e não escreve (`:1359-1365`). O caso original ("Maria" → prévia no índice 0 → texto
"ABMaria" → confirmar) é coberto por `ReplaceNext_RejectsAConfirmedMatchAfterTheTextChanges`
(`EditorViewModelTests.cs:476-494`), que assere texto intacto e recusa. Trocar `ReplaceFind`
também não permite confirmar um pendente velho, porque `OnReplaceFindChanged` chama
`ResetReplaceCursor` e limpa o pendente (`:1188-1198`).

#### S7-3-B3 — fechado
Guarda `IsBusy` presente nos três comandos (`EditorViewModel.cs:1203-1206`, `:1291-1294`,
`:1338-1341`) e os botões "Substituir", "Substituir tudo" e "Confirmar" ficam
`IsEnabled="{Binding !IsBusy}"` (`EditorView.axaml:233-243`); o padrão de negação já era usado nas
navegações e no botão Traduzir (`:258`, `:264`, `:299`). O teste de bloqueio exercita
`ActivateSearchHit` + `ReplaceNext` durante a tradução (`EditorViewModelTests.cs:446-454`); as
guardas de `ReplaceAll`/`ConfirmReplace` e o `IsEnabled` dos botões são verificados só
estaticamente (ver NB-4).

#### S7-5-B1 — fechado
- Snapshot: `CreateSnapshot` → `CopyProject` copia `segment_notes` com escopo de projeto,
  juntando `segment_notes`→`segments`→`chapters` (`ProjectSnapshotService.cs:493-500`). Os
  segmentos são copiados com `id` explícito (`:485-491`), portanto `n.segment_id` continua válido
  no snapshot.
- Import: `CopyChapters` insere cada segmento com `last_insert_rowid()` e copia as notas do id
  antigo para `$new` (`:351-403`), dentro da mesma transação e com parâmetros; o `Import` chama
  `CopyChapters` (`:180-184`).
- Testes: snapshot com nota (`SnapshotBackupTests.cs:84`), import com nota no segmento
  **remapeado** (`:109-110`) e `.ltrproj` com nota no segmento remapeado (`:157-159`). Os dois
  últimos asserem `GetBySegment(importedSegments[0].Id)` — falhariam se o remapeamento não
  existisse.
- Backups manuais/diários e `.ltrproj` passam pelo mesmo serviço (`BackupService.cs:11-27`,
  `LtrProjService.cs:29-90`), então herdam a correção.

### Regressões de caminho feliz (revisão estática)

- **Busca (lista/clique/destaque):** `Search`/`ActivateSearchHit` (`EditorViewModel.cs:1138-1186`)
  e o handler de seleção no editor (`EditorView.axaml.cs:34-42`) continuam iguais; a guarda só
  retorna cedo quando `IsBusy`. O teste `Search_ListsHitsAndActivatesTheSegment`
  (`EditorViewModelTests.cs:626-647`) segue cobrindo lista, contagem, ativação e evento.
- **Substituir tudo por escopo:** fluxo em `:1217-1285`; testes de escopo/contagem
  (`EditorViewModelTests.cs:542-572`) inalterados.
- **Um a um (confirmar/cancelar):** `:1288-1420`; testes `:588-624` inalterados. A revalidação só
  recusa quando o trecho realmente mudou.
- **Notas (adicionar/resolver/excluir):** `:1447-1502` não foi tocado; testes `:341-373` e
  `:663-675`.
- **Snapshot/import/.ltrproj com notas:** ver S7-5-B1.
- **Estatísticas e export bilíngue:** `UpdateProgress`/`RefreshQa` foram adicionados após replace
  no original (`:1264-1265`, `:1278-1279`, `:1378-1379`) e há teste novo de estatística
  (`:497-507`). O export bilíngue ganhou `HasBilingualExportSuccess`/`ResetBilingualExportState`
  (`:1075-1086`) e duas linhas de mensagem mutuamente exclusivas
  (`BilingualExportWindow.axaml:23-29`); os testes `:389-410`, `:509-520` e `:522-540` cobrem HTML,
  DOCX intercalado e "sem segmentos".
- Nada disso foi **executado** nesta re-review (ver Verificação); é revisão de código + presença
  dos testes na DLL compilada.

### Achados novos

**NB-1 (não bloqueante) — snapshot antigo (pré-S7-5) deixa de importar.** O `Import` agora executa
incondicionalmente `FROM src.segment_notes` (`ProjectSnapshotService.cs:396-398`) dentro de
`CopyChapters`; `TryValidate` só valida `PRAGMA integrity_check` + tabela `projects` (`:99-141`).
Um snapshot criado antes de `8a4809c` (que adicionou `segment_notes`, `AppDatabase.cs:263-272`) não
tem essa tabela; o `SqliteException` é capturado (`:205-208`) e a restauração falha inteira, embora
antes do fix esse backup importasse. Não há requisito de compatibilidade entre versões em S5-9/S5-12
(`plan.md:322-327`) e o app é pré-1.0, então não reabre o veredito; correção barata: checar
`src.sqlite_master` ou só copiar notas se a tabela existir.

**NB-2 (não bloqueante, pré-existente) — corrida estreita do autosave.** `FlushOnce` cancela o
timer (`AutosaveCoordinator.cs:87`), mas não recolhe um `FlushAsync` que já disparou no thread pool
(`:186`); na janela em que o callback capturou `save` e ainda não gravou, o flush da UI + o replace
podem ser seguidos da gravação do texto antigo pela thread do timer. É a mesma corrida do desenho
de autosave (vale para navegação), exige interleaving raro e não é o caminho determinístico do
bloqueante, que está fechado.

**NB-3 (não bloqueante, pré-existente) — retorno de `FlushNow` ignorado.** `FlushOnce` mantém o
pendente em caso de falha (`AutosaveCoordinator.cs:105-110`), mas `ActivateSearchHit` e os três
comandos de replace chamam `FlushNow()` sem checar o `bool` (`EditorViewModel.cs:1180,1208,1296,1343`).
Se o flush falhar, a navegação/replace prossegue e um `ScheduleSave` posterior pode sobrescrever o
pendente; é o mesmo padrão de `:449`/`:990`, não introduzido pelo fix.

**NB-4 (não bloqueante) — lacunas de teste do fix.** Não há teste do flush do S7-2-B2 (o teste
`SearchAndReplace_AreBlockedWhileTranslating` só cobre bloqueio; `Search_ListsHitsAndActivatesTheSegment`
não edita antes de ativar), nem das guardas de `IsBusy` em `ReplaceAll`/`ConfirmReplace`
(diferente de `ReplaceNext`). Os testes de snapshot/.ltrproj asserem apenas a **contagem** de notas,
não texto/autor/`Resolved`.

**NB-5 (não bloqueante) — custo do import.** `CopyChapters` passou de uma cópia set-based dos
segmentos para ~2N comandos (um insert de segmento + um insert de notas por segmento,
`ProjectSnapshotService.cs:373-403`); em capítulos grandes isso pode pesar. Sem impacto funcional.

**NB-6 (não bloqueante) — atualizações parciais após replace.** `ReplaceAll` no original atualiza
estatísticas/QA, mas não `RefreshTm`/`RefreshGlossary` (`:1257-1280`); e `ConfirmReplace` em
segmento não-corrente só atualiza estatísticas/QA quando `pending.SegmentIndex == _currentIndex`
(`:1388-1396`). Ficam dicas laterais desatualizadas até a próxima navegação.

### Verificação

- **Não rodei `dotnet build` nem `dotnet test`.** O 224/224 do lead não foi reproduzido por mim e
  permanece como dado do lead, não como observação desta re-review.
- `git diff e464392 HEAD -- src tests` → vazio; `git status --porcelain` → vazio (HEAD contém
  exatamente os fixes).
- Sonda de bytes nas DLLs já compiladas (sem executá-las): `LiteraryTranslator.dll` (20:24:25)
  contém `HasBilingualExportSuccess`, `ResetBilingualExportState` e o literal UTF-16
  "O texto mudou; execute a busca novamente."; `LiteraryTranslator.Core.dll` (20:24:21) contém
  `FROM src.segment_notes`. Ou seja, os binários disponíveis já incluem os dois fixes.
- `LiteraryTranslator.Tests.dll` (20:24:30) contém os seis testes novos do fix
  (`SearchAndReplace_AreBlockedWhileTranslating`, `ReplaceAll_PersistsAfterAFlush`,
  `ReplaceNext_RejectsAConfirmedMatchAfterTheTextChanges`,
  `ReplaceAll_InTheSource_RefreshesTheStatistics`, `ExportBilingual_WithNoSegments_Fails`,
  `ExportBilingual_WritesDocxInTheInterleavedMode`), além dos três testes de snapshot/`.ltrproj`
  citados.
- Tentativa de runner filtrado sobre a DLL (sem build): `dotnet vstest` abortou ao iniciar o
  testhost com `UnauthorizedAccessException` no named pipe `\\.\pipe\LOCAL\dotnet_…` (bloqueio do
  sandbox); **0 testes executados**. Runner de reflexão também não foi possível: só há Windows
  PowerShell 5.1 (não carrega DLL `net10.0`) e o `dotnet fsi` por stdin prefixa BOM e falha com
  FS0010 no primeiro caractere; criar um `.fsx` temporário está fora do escopo de escrita
  permitido.
- Portanto: **build/teste "não executado"** por esta re-review; a verificação é estática + sonda de
  bytes + presença dos testes na DLL.

**VEREDITO: APROVADO.** Os seis bloqueantes estão fechados no HEAD (`ec364bc`), com evidência de
código e de teste para cada um; nenhum bloqueante novo foi introduzido pelos fixes. Os achados
novos são não bloqueantes (NB-1..NB-6), com destaque para NB-1 se o projeto passar a exigir
compatibilidade com snapshots de versões anteriores.
