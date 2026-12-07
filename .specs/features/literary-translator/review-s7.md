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
