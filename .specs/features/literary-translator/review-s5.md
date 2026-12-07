# Review — LiteraryTranslator, fatia S5 (TMX/TBX, backup e migração)

**VEREDITO: REPROVADO.**

**Escopo.** `master` em `8bbbd31`, árvore limpa no início. Fatia S5 = `53ed9fe` (TMX),
`75cb0c1` (TBX), `49b248d` (posição XML/import atômico), `7f29b65` (snapshot + backup),
`d2a8f4b` (`integrity_check` + import), `079f728` (`.ltrproj`), `f85b6af` (UI S5-8) e os docs
`e7f6b81`/`da3173a`/`8bbbd31`. No repositório, o único arquivo escrito por este review é este;
fontes, testes e configs não foram alterados (`git status --porcelain` vazio antes e depois); as
sondas e o runner ficaram em `%TEMP%`, fora do repo.

> **Correção de base.** O brief diz "base antes de S5: `4450f37`", mas a topologia real mostra
> `4450f37` **depois** de `53ed9fe`/`75cb0c1`/`49b248d` (`git rev-list --parents`: `4450f37` →
> `ebec6ae` → `49b248d`). A base real do S5 é `ec48e9c` (docs do S4). Usei
> `git diff ec48e9c..HEAD` e os commits individuais; `git diff 4450f37..HEAD` omite os arquivos do
> S5-1..S5-3. Isso não muda o código revisado, mas muda o diff de referência.

A GUI não foi dirigida. A evidência de UI é estática (XAML/code-behind) e de ViewModel; o core foi
verificado em sondas in-process sobre as assemblies de HEAD, além do runner de testes.

## 1. VEREDITO

**REPROVADO — o caminho feliz está implementado, mas há três bloqueantes.**

O que está correto e foi observado: TMX 1.4b e TBX-Basic com header/estrutura válidos e roundtrip
(inclusive `&`, `<` e acentos); XML malformado rejeitado com **linha/coluna** e contagem inalterada
nos dois formatos; snapshot com projeto, capítulos, segmentos, glossário, TM, `project_resources`,
uso, settings e FTS funcionando; import como novo projeto com ids remapeados, `foreign_key_check`
limpo e original intacto; backup manual com `.db`/`.json` e sem sidecars WAL; `.ltrproj` com as
entradas obrigatórias, rejeição de zip corrompido/DB corrompido/entrada ausente, zip-slip bloqueado
pelo framework, sem sobras em `%TEMP%`; a suíte passa **182/182**.

Os bloqueantes são:

- **B1 (snapshot/backup, risco 4; sub-fatia S5-4, afeta o backup manual/diário e a restauração):**
  o snapshot achata o dono do glossário/TM **em um único nível**, mas a aplicação resolve a cadeia
  inteira (`A ← B ← C`). Para um projeto `C` ligado a `B` ligado a `A`, o projeto vê o glossário/TM
  de `A` e o snapshot copia **zero** — o backup e o `.ltrproj` perdem o dicionário e a TM.
- **B2 (restore/import, sub-fatia S5-5; S5-9/S5-12):** `Import` lê um projeto (`LIMIT 1`), mas copia
  **todos** os capítulos, glossário, TM e uso do banco de origem, sem filtro de projeto. Restaurar
  um `.db` multi-projeto (por exemplo o próprio `library.db` pelo seletor "Restaurar backup")
  transforma todos os projetos em um único projeto novo — vazamento/merge entre projetos.
- **B3 (UI S5-8, manual backup):** uma pasta vazia, só espaços ou um caminho que é arquivo faz
  `Directory.CreateDirectory` lançar `ArgumentException`/`IOException`; `BackupViewModel.ManualBackup`
  e `BackupWindow.OnManualBackup` não tratam. É uma exceção não tratada no handler de clique (a
  janela/app falha) em vez de `HasError`/mensagem.

## 2. Critérios S5 contra código, testes e sondas

| # | Critério (resumo) | Status | Evidência |
| --- | --- | --- | --- |
| S5-1 | Importar TMX 1.4b, um `TmUnit` por `<tu>` | atendido | `ResourceImportService.cs:42-90`; `ResourceExportServiceTests.cs:101-134`; sonda F: `ImportTm` 1 unidade, `source`/`target` preservados. |
| S5-2 | Exportar TMX 1.4b com `creationtool`, `segtype`, `o-tmf`, `srclang`, `datatype` e um `<tu>` por unidade com tuvs de origem/destino | atendido | `ResourceExportService.cs:21-65,126-134`; teste `:101-134`; sonda F: `version="1.4"`, `creationtool="LiteraryTranslator"`, `segtype="sentence"`, `o-tmf="LiteraryTranslator"`, `srclang="en"`, `datatype="plaintext"`, 2 tuvs `xml:lang="en"`/`"pt-BR"`. |
| S5-3 | Importar TBX v2 (martif/TBX-Basic), um `GlossaryEntry` por `<termEntry>` | atendido | `ResourceImportService.cs:92-139`; `ResourceExportServiceTests.cs:68-99`; sonda F: 1 entrada após roundtrip. |
| S5-4 | Exportar TBX v2 válido, um `termEntry` por entrada e um `langSet` por idioma | atendido | `ResourceExportService.cs:67-112,116-124`; teste `:68-99`; sonda F: `martif`, `type="TBX-Basic"`, 1 `termEntry`, 2 `langSet` (`en`/`pt-BR`), termos com `&`/acentos preservados. |
| S5-5 | XML inválido → erro com linha/coluna e nenhum registro (rollback total) | atendido | TMX/TBX: `ResourceImportService.cs:46-47,80-85,96-97,130-134` (parse antes de escrever), `LoadSecure` `:141-150`; testes `:28-66`; sonda F: `linha 1, coluna 16` (TMX) e `linha 1, coluna 21` (TBX), contagem inalterada. |
| S5-6 | TMX/TBX só com `System.Xml` | atendido | `System.Xml`/`System.Xml.Linq` (`ResourceExportService.cs:1-2`; `ResourceImportService.cs:1-2`); nenhum pacote XML externo; `LoadSecure` usa `XmlReader`. |
| S5-7 | Backup manual: `project.db` após checkpoint do WAL + `settings.json` com id/timestamp | atendido (núcleo) | `BackupService.cs:13-21`; `ProjectSnapshotService.cs:33-93`; teste `SnapshotBackupTests.cs:190-203`; sonda D: `project-1-20261207T230230.db` + `.json`, sem `-wal`/`-shm`. A UI de pasta inválida é **B3**. |
| S5-8 | Backup diário: no máximo uma cópia/dia/projeto; catch-up >24 h; pasta configurável | **parcial** | `BackupService.cs:23-45`; teste `SnapshotBackupTests.cs:172-188`; sonda D2: backup manual em D, nenhuma cópia diária em D+23 h, cópia diária em D+24,5 h. Mas só roda no **início** (`App.axaml.cs:19` → `MainWindowViewModel.cs:87-105`), e backup manual suprime o diário (N1/N2). Pasta não gravável lança (tratada no startup, não no manual). |
| S5-9 | Restore valida `PRAGMA integrity_check = ok` antes de importar | atendido | `ProjectSnapshotService.cs:95-137` (`integrity_check` + tabela `projects`), `:143-192`; teste `SnapshotBackupTests.cs:105-118`; sonda E2: `not a database` rejeitado e nenhum projeto criado. Observação: importa como **novo projeto**, não substitui o banco ativo (decisão S5-5/STATE); ver S5-12. |
| S5-10 | Exportar `.ltrproj` (zip com `project.db` + `settings.json`, opcionais TMX/TBX) | atendido | `LtrProjService.cs:22-83`; teste `SnapshotBackupTests.cs:120-148`; sonda E: entradas `project.db`, `settings.json`, `project.tmx`, `glossary.tbx`; sonda F/`LtrProj` com e sem opcionais. |
| S5-11 | Importar `.ltrproj` verificando `project.db` + `settings.json` e `integrity_check`; rejeitar ausência/corrupção | atendido | `LtrProjService.cs:85-112` (`ExtractToDirectory`, `File.Exists`), `ProjectSnapshotService.cs:95-137`; teste `SnapshotBackupTests.cs:150-170`; sondas E2: `settings.json` ausente → erro; `project.db` texto → erro SQLite 26; zip corrompido → erro; zip-slip → erro; nenhuma sobra em `%TEMP%`. `settings.json` só é exigido por presença (N3). |
| S5-12 | Restaurar todas as associações (capítulos, segmentos, notas, dicionário, TM, configurações) | **parcial** | Caminho feliz: `ProjectSnapshotService.cs:143-192`, `CopyChapters`/`CopyEntries`/`CopyUsage`; teste `SnapshotBackupTests.cs:82-103`; sonda A: 1 capítulo/1 segmento/1 glossário/1 TM/uso/settings restaurados, FTS com hit, ids remapeados, projeto existente intacto, `foreign_key_check` = 0. **Ressalvas:** B1 (cadeia perde glossário/TM) e B2 (merge multi-projeto). Não há tabela `notes` no schema do S5 (S7); nada a copiar hoje. |

### Sub-fatia S5-8 — UI e startup

| Item | Status | Evidência |
| --- | --- | --- |
| Entrada `⋯` abre a janela; `IsEnabled` respeita `IsBusy` | atendido | `EditorView.axaml:90-91`; `EditorView.axaml.cs:89-105` (`ShowDialog` com owner; `Show()` como fallback). |
| Escolha de pasta persiste em `backup_directory` | atendido | `BackupViewModel.cs:51-57`; `BackupWindow.axaml.cs:14-33`; teste `BackupViewModelTests.cs:40-49`; sonda UI: `UI.setDir.persisted=...`. |
| Backup manual chama `CreateManualBackup` | atendido no caminho feliz; **falha em pasta inválida (B3)** | `BackupViewModel.cs:70-75`; `BackupWindow.axaml.cs:35`; teste `BackupViewModelTests.cs:51-60`; sonda UI: `UI.manual.valid=True`; `UI.manual.empty=THROW ArgumentException`; `UI.manual.fileAsDir=THROW IOException`. |
| Restaurar/exportar/importar chamam os serviços corretos | atendido | `BackupViewModel.cs:77-96`; `BackupWindow.axaml.cs:37-111`; testes `BackupViewModelTests.cs:62-86`; sonda UI: export/import/restore válidos = `True`, `.ltrproj` criado, 2 projetos. |
| Após restore/import, o shell mostra o novo projeto | atendido (lista) | `BackupWindow.axaml.cs:122-126` (`Complete` → `Shell.ShowProjects()`); `MainWindowViewModel.cs:109-119` cria `ProjectsViewModel`; teste de contagem 2. Não abre automaticamente o projeto restaurado (N13). |
| Backup diário no início roda fora da UI thread e engole erros | **parcial** | `App.axaml.cs:19`; `MainWindowViewModel.cs:87-105` (`Task.Run` + `try/catch` por projeto). `BackupDirectory` e `Projects.GetAll()` rodam **antes** do `Task.Run`, sem try (N6). |
| Usa a pasta configurada | atendido | `MainWindowViewModel.cs:83-84`; `BackupViewModel.cs:23-25`; teste `BackupViewModelTests.cs:40-49`. |
| Bindings/comandos da janela fiados | atendido (estático) | `BackupWindow.axaml:20-46` (TextBox TwoWay, botões `Click`, checkboxes); sem GUI dirigida. |

## 3. Achados bloqueantes

### B1 — O snapshot achata o dono do glossário/TM em um nível e perde a cadeia (sub-fatia S5-4; afeta backup manual/diário e S5-12)

**Sintoma.** `ProjectResourceRepository.GetOwner` segue a cadeia `C → B → A` e a aplicação mostra o
glossário/TM de `A` para o projeto `C`. O snapshot, porém, resolve o dono com **uma única consulta**
(`Owner`, `ProjectSnapshotService.cs:438-450`), então copia as linhas de `B` (vazias). O backup
manual, o diário e o `project.db` do `.ltrproj` de `C` saem sem o dicionário e sem a TM. No
`.ltrproj`, o `project.tmx` opcional ainda é gerado pelo caminho que resolve a cadeia
(`TmRepository.GetByProject` → `GetOwner`), então o zip fica **inconsistente**: o TMX tem a TM de
`A`, mas o `project.db` não tem.

**Repro (sonda in-process, assemblies de HEAD).** Projetos `A` (glossário `root→raiz`, TM
`Root src.→Raiz.`), `B` ligado a `A` e `C` ligado a `B`, via `ProjectResourceRepository.Ensure`:

```
B.owner.C=3
B.live.glossary.C=1
B.live.tm.C=1
B.chain.snapshot.success=True
B.chain.glossary.C=0
B.chain.tm.C=0
```

`GetOwner(C)` devolve `A` (id 3) e o projeto vivo vê 1/1; o snapshot criado para `C` tem 0/0.

**Evidência.** `src/LiteraryTranslator.Core/Services/ProjectSnapshotService.cs:410-411,438-450`
(`Owner` lê `src.project_resources` uma vez); o contrato de cadeia está em
`src/LiteraryTranslator.Core/Data/ProjectResourceRepository.cs:35-50` e é testado em
`tests/LiteraryTranslator.Tests/RepositoryTests.cs:194` (`ChainedReuse_ResolvesToTheRootResource`).
O `ProjectService` atual grava a raiz em projetos novos (`ProjectService.cs:27-34`), mas bancos
criados antes do fix S1-B3 (ou com `project_resources` encadeado) ainda são suportados pela
aplicação — e são justamente os que um backup precisa preservar.

**Critério.** Risco 4 do brief ("the glossary/TM the project sees (linked owners flattened to the
project)"), sub-fatia S5-4; afeta S5-7 e S5-12.

**Correção sugerida.** Resolver o dono com
`new ProjectResourceRepository(_source).GetOwner(project.Id, kind)` (ou CTE recursiva em
`src.project_resources`) antes de copiar glossário/TM; adicionar teste `C→B→A` que compare
`live` com o snapshot.

### B2 — Importar um banco multi-projeto mistura todos os projetos em um novo (sub-fatia S5-5; S5-9/S5-12)

**Sintoma.** `ReadSnapshotProject` lê **um** projeto (`src.projects LIMIT 1`), mas `CopyChapters`,
`CopyEntries` e `CopyUsage` não filtram por esse projeto: `SELECT ... FROM src.chapters` (todos),
`FROM src.glossary_entries` (todos), `FROM src.tm_units` (todos), `FROM src.usage_records` (todos).
Se o arquivo escolhido em "Restaurar backup" for um banco da biblioteca com dois projetos, o novo
projeto recebe capítulos, segmentos, glossário, TM e uso dos dois. O banco de destino não é
alterado nos outros projetos, mas o projeto restaurado é uma fusão — o oposto de "todas as
associações do projeto".

**Repro (sonda in-process).** Banco `multi.db` com `M1` (1 capítulo, 1 TM) e `M2` (1 capítulo,
1 TM); cópia para `restore-copy.db`; `ProjectSnapshotService.Import(restore-copy.db, target)`:

```
C.import.success=True
C.import.projectid=1
C.import.name=M1
C.import.chapters=2
C.import.tm=2
```

O projeto importado chama-se `M1`, mas tem os dois capítulos e as duas TMs. O seletor de restore
aceita qualquer `*.db` (`BackupWindow.axaml.cs:41-49`), então escolher
`%LocalAppData%\LiteraryTranslator\library.db` reproduz o merge com dados reais.

**Evidência.** `src/LiteraryTranslator.Core/Services/ProjectSnapshotService.cs:251` (`LIMIT 1`),
`:296-338` (`FROM src.chapters`, sem `project_id`), `:340-361` (glossário/TM sem filtro), `:363-377`
(usage sem filtro). `TryValidate` (`:95-137`) só verifica `integrity_check` e a existência da tabela
`projects`; não exige exatamente um projeto.

**Critério.** Sub-fatia S5-5 (import/restore) e critérios S5-9/S5-12; risco 7 ("import as a new
project ... does not touch other projects; all associations restored") e risco 4 ("no cross-project
leakage").

**Correção sugerida.** Em `TryValidate`, exigir `SELECT COUNT(*) FROM projects` = 1 (rejeitar
"não é um snapshot de projeto") **ou** ler o `id` do projeto no snapshot e filtrar
`chapters`, `segments`, `glossary_entries`, `tm_units` e `usage_records` por ele. Adicionar teste
com banco de dois projetos: ou rejeita, ou importa só um.

### B3 — Backup manual lança exceção não tratada com pasta vazia/inválida (UI S5-8)

**Sintoma.** `BackupService.CreateManualBackup` chama `Directory.CreateDirectory(directory)`
**fora** de qualquer `try` (`BackupService.cs:15`). O TextBox da janela permite apagar a pasta;
`BackupViewModel.ManualBackup` (`:70-75`) chama o serviço sem `try/catch`, e
`BackupWindow.OnManualBackup` (`BackupWindow.axaml.cs:35`) é um handler `void` sem proteção. O
resultado é uma exceção não tratada no clique (falha da janela/app) em vez de `HasError`/mensagem.
O mesmo vale para uma pasta que virou arquivo/foi removida (USB, rede).

**Repro (sonda de VM, assemblies de HEAD).**

```
UI.manual.empty=THROW ArgumentException: The value cannot be an empty string. (Parameter 'path')
UI.manual.fileAsDir=THROW IOException: Cannot create '...\not-a-dir' because a file or directory
with the same name already exists.
```

O caminho diário também lança com pasta vazia (`D.empty.daily=ArgumentException`); o manual, com uma
pasta que é arquivo (`D.unwritable.manual=IOException`). Mas o startup envolve o diário em
`try/catch` por projeto (`MainWindowViewModel.cs:95-102`). O manual não.

**Evidência.** `src/LiteraryTranslator.Core/Services/BackupService.cs:15,25`;
`src/LiteraryTranslator/ViewModels/BackupViewModel.cs:70-75`;
`src/LiteraryTranslator/Views/BackupWindow.axaml.cs:35`.

**Critério.** S5-7 e S5-8 (backup manual utilizável e erro exibido, não crash).

**Correção sugerida.** Validar `string.IsNullOrWhiteSpace(directory)` e capturar
`ArgumentException`/`IOException` em `BackupService` (devolvendo `ExportResult.Fail`) ou em
`BackupViewModel.ManualBackup` (chamando `Report(false, ...)`); envolver `OnManualBackup` em
`try/catch` e testar pasta vazia, pasta que é arquivo e pasta não gravável.

## 4. Achados não bloqueantes

- **N1 — O backup diário só roda no início; um app aberto por vários dias não faz novas cópias.**
  O único chamador é `App.axaml.cs:19` → `MainWindowViewModel.RunStartupBackup`
  (`MainWindowViewModel.cs:87-105`); não há timer/agendamento. O critério 8 fala em cópia diária e
  em catch-up "no próximo início", o que pressupõe uma execução no dia; a implementação cobre o
  caso "app fechado", não o "app aberto". Como a sub-fatia S5-8 foi especificada como "backup
  diário no início", trato como lacuna não bloqueante — mas o critério não está integralmente
  atendido.
- **N2 — Backup manual suprime o diário por até 24 h.** `EnsureDailyBackup` procura
  `project-{id}-*.db` (`BackupService.cs:33-39`), o que inclui o backup manual. Sonda determinística
  (manual em 2026-12-07 23:00, próximo dia 22:00 = 23 h depois):
  `D2.daily.nextday23h.count=1`, `D2.names=project-1-20261207T230000.db` — nenhuma cópia diária em
  2026-12-08; só às 24,5 h (`D2.names2=...|project-1-20261208.db`). Se "uma cópia por dia" inclui o
  manual, é aceitável; se o diário é independente, falta separar os nomes/contar só `yyyyMMdd`.
- **N3 — `settings.json` é exigido apenas por presença; conteúdo inválido é aceito e ignorado.**
  `LtrProjService.cs:94-100` só faz `File.Exists`; `Import` usa o banco. Sonda:
  `E2.bad.settings.success=True` com `settings.json` = `not json`. O critério 11 pede presença, não
  parse, então não é bloqueante; validar ou usar os campos evitaria um arquivo "obrigatório" sem
  efeito.
- **N4 — Snapshot parcial pode ser aceito como backup diário válido.** `CreateSnapshot` cria o
  banco de destino antes de copiar e, em falha, deixa o arquivo; `EnsureDailyBackup` só verifica
  `File.Exists(today)` (`BackupService.cs:27-31`) e não roda `TryValidate`. Uma falha transitória
  (disco cheio, lock) pode deixar um `.db` incompleto que nunca é refeito naquele dia. Sugestão:
  escrever em `.tmp`, validar e renomear atomicamente; ou apagar o destino em caso de falha.
- **N5 — `AppPaths.BackupDirectory` cria diretório no getter.** `AppPaths.cs:19-27` faz
  `Directory.CreateDirectory` a cada leitura; é chamado por `BackupViewModel.cs:25,34` (inclusive
  em binding `DefaultDirectory`) e por `MainWindowViewModel.cs:84`. Pode lançar na thread de UI se
  `%LocalAppData%` estiver indisponível, e os testes criam
  `%LocalAppData%\LiteraryTranslator\Backups` como efeito colateral (sonda UI:
  `UI.defaultDir.nonempty=True`). Separar "caminho padrão" (puro) de "garantir pasta" (serviço).
- **N6 — `RunStartupBackup` faz trabalho de UI antes do `Task.Run`.** `BackupDirectory` (que cria a
  pasta padrão) e `Projects.GetAll()` rodam na thread de UI fora do `try` por projeto
  (`MainWindowViewModel.cs:89-90`). Se a pasta padrão for inviável ou o DB falhar, a exceção escapa
  do startup; só as chamadas de `EnsureDailyBackup` estão protegidas. Mover tudo para dentro do
  `Task.Run`/try.
- **N7 — `CheckpointSnapshot` usa `SqliteConnection.ClearAllPools()` global e apaga sidecars sem
  checar o resultado do checkpoint.** `ProjectSnapshotService.cs:194-214`: um `wal_checkpoint`
  ocupado (outra conexão) pode deixar WAL não aplicado e o código apaga `-wal`/`-shm` mesmo assim;
  `ClearAllPools` afeta o processo inteiro (inclusive o banco de origem/autosave). Não reproduzi
  corrupção, mas o caminho é frágil; verificar o retorno do checkpoint e fechar apenas as conexões
  do snapshot seria mais seguro.
- **N8 — O snapshot de origem é anexado em modo leitura/escrita.** `ProjectSnapshotService.cs:154-158`
  usa `ATTACH DATABASE '...' AS src` sem `mode=ro`; restaurar de mídia somente leitura falha, e o
  SQLite pode criar sidecars no diretório do backup. Usar URI `file:...?mode=ro`.
- **N9 — TBX por si só perde `GlossaryEntry.Note`.** `ResourceExportService.cs:116-124` escreve só
  `<term>`; `ResourceImportService.cs:119-124` cria a entrada com `Note` vazio. O `.ltrproj`
  preserva a nota via banco, e o critério 4 não pede nota; é uma perda de roundtrip do TBX.
- **N10 — Import não valida o elemento raiz.** `ResourceImportService.cs:49,99` usa
  `Descendants("tu")`/`Descendants("termEntry")` em qualquer posição; um XML válido com esses
  elementos fora de `<tmx>`/`<martif>` importa. Além disso, o fallback de idioma pega as duas
  primeiras `tuv`/`langSet` quando os `xml:lang` não casam (`:57-61,107-111`), o que pode criar
  pares no idioma errado. Não bloqueante para o roundtrip do próprio app.
- **N11 — `.ltrproj` sem limite de tamanho/entradas e limpeza de temp é best effort.**
  `LtrProjService.cs:90` extrai qualquer zip sem limites (zip bomb); `TryDelete` (`:114-129`) engole
  falha, então um DB de projeto pode ficar em `%TEMP%`. No caminho normal a sonda não deixou sobras
  (`E2.temp.leftovers=0`).
- **N12 — Lacunas de teste que explicam o verde.** `SnapshotBackupTests` só compara nome/contexto
  do projeto e contagens; não cobre thresholds/tema/segmentação/uso, FTS após snapshot/import,
  `project_resources`/dono, cadeia `C→B→A`, banco multi-projeto, `settings.json` ausente, DB
  corrompido no `.ltrproj`, zip-slip, pasta não gravável nem o crash do backup manual. Os testes de
  `ResourceExportService` não verificam `o-tmf`/`xml:lang` explicitamente (a sonda verifica).
- **N13 — Restore/import volta à lista de projetos, não abre o projeto restaurado.**
  `BackupWindow.axaml.cs:122-126` → `ShowProjects` (`MainWindowViewModel.cs:109-119`). A lista mostra
  o novo projeto (teste de contagem 2), mas o critério 9 fala em "recarregar o projeto"; se a
  intenção for abrir o restaurado, falta `OpenProject`.
- **N14 — Não há tabela de notas no schema do S5.** O critério 12 menciona "notas"; o schema
  (`AppDatabase.cs:156-262`) não tem `notes` (S7). Não é defeito desta fatia; quando S7 chegar, o
  snapshot precisará copiá-las.

## 5. O que foi verificado

- **Git.** `HEAD = 8bbbd31`; `git status --porcelain` vazio no início e no fim. Li o diff completo de
  `ec48e9c..HEAD` (base real do S5) e os commits `53ed9fe`, `75cb0c1`, `49b248d`, `7f29b65`,
  `d2a8f4b`, `079f728`, `f85b6af`; os docs só tocam `STATE.md`/`README.md`. A topologia mostra que
  `4450f37` já contém S5-1..S5-3 (ver nota de base acima).
- **Build (comando prescrito).**
  `dotnet build "LiteraryTranslator.slnx" --no-restore -p:UseSharedCompilation=false -nodeReuse:false -maxcpucount:1 -v:m`
  → **exit 1**, `MSB3883: Exceção inesperada` / `Access to the path '\\.\pipe\LOCAL\dotnet_...' is
  denied` em `LiteraryTranslator.Core.csproj`, antes de compilar; **0 avisos, 2 erros** (os dois do
  MSB3883). É a limitação de named pipe do sandbox (`LESSONS.md` §1); esta sessão é
  `workspace-write` com approvals desabilitados, então não pude escalar. **Não reproduzi o 0/0 do
  lead.** Os binários existentes são compatíveis com HEAD: Core `17:54:10`, UI `17:54:15`, Tests
  `17:54:20`; o fonte rastreado mais novo é `17:54:01` e o commit `f85b6af` é `17:54:41`
  (`8bbbd31` é só docs, `17:55:02`). A suíte abaixo roda sobre essas assemblies.
- **Testes (comando prescrito).**
  `dotnet test "tests/LiteraryTranslator.Tests/LiteraryTranslator.Tests.csproj" --no-build
  -p:UseSharedCompilation=false -nodeReuse:false --logger "console;verbosity=minimal"` → **exit 1
  antes de qualquer teste**: `Falha ao iniciar o host de teste ... UnauthorizedAccessException:
  Access to the path '\\.\pipe\LOCAL\dotnet_...' is denied`. Como o testhost não sobe, usei um
  runner in-process (FSI) que carrega
  `tests/LiteraryTranslator.Tests/bin/Debug/net10.0/LiteraryTranslator.Tests.dll`, resolve as
  dependências do diretório, instancia cada classe, invoca cada `[Fact]`, aguarda `Task` e descarta
  `IDisposable`: **`TOTAL=182 PASSED=182 FAILED=0`** (exit 0). Foi necessário apontar
  `runtimes/win-x64/native` no `PATH` para o `e_sqlite3` (sem isso o construtor de `TestDatabase`
  falha com `Exception has been thrown by the target of an invocation`; não é falha de teste).
  Contagem estática: **182 `[Fact]`, 0 `[Theory]`, 0 `Skip`**; bate com o esperado do STATE/README.
- **Sondas (mesmas assemblies de HEAD, fora do repo em `%TEMP%`).**
  - **Snapshot/import (A):** `A.snap.projects=1`, `A.snap.chapters=1`, `A.snap.segments=1`,
    `A.snap.glossary=1`, `A.snap.tm=1`, `A.snap.fts.hits=1`, `A.snap.usage.calls=1`,
    `A.snap.usage.cost=0.0125`, `A.snap.integrity=True`, `A.snap.fk=0`,
    `A.snap.resource.owner.gloss/tm=1`, `A.sidecar.wal/shm=False`; settings
    `name/theme/seg/debounce/tm/gloss/context` corretos. Import: `A.import.success=True`,
    `A.import.newid=2`, `A.import.remapped=True`, `A.import.chapters/segments/glossary/tm=1`,
    `A.import.fts.hits=1`, `A.import.usage.calls=1`, `A.import.existing.untouched=Existing`,
    `A.import.fk=0`.
  - **Cadeia (B):** `B.owner.C=3`, `B.live.glossary.C=1`, `B.live.tm.C=1`,
    `B.chain.snapshot.success=True`, `B.chain.glossary.C=0`, `B.chain.tm.C=0` (B1).
  - **Multi-projeto (C):** `C.import.success=True`, `C.import.chapters=2`, `C.import.tm=2`
    (B2).
  - **Backups (D/D2):** `D.manual.success=True`,
    `D.manual.files=project-1-20261207T230230.db|project-1-20261207T230230.json`,
    `D.manual.wal=False`; `D.daily3.names=...|project-1-20261208.db|project-1-20261209.db`;
    `D.unwritable.manual=IOException`, `D.empty.manual=ArgumentException`; `D2.daily.nextday23h.count=1`
    (N2).
  - **`.ltrproj` (E/E2):** export com e sem TMX/TBX; import válido; `settings.json` ausente →
    `False`; DB texto → `False` (`SQLite Error 26`); zip corrompido → `False`; zip-slip → `False`
    (`Extracting Zip entry would have resulted in a file outside ...`), `E2.zipslip.escaped=False`,
    `E2.zipslip.target.projects=0`; `E2.bad.settings.success=True` (N3);
    `E2.temp.leftovers=0`.
  - **XML (F):** cabeçalhos e `xml:lang` acima; `&`/`<`/acentos sobrevivem ao roundtrip TMX/TBX;
    malformado TMX `linha 1, coluna 16` e TBX `linha 1, coluna 21`, contagens inalteradas.
  - **UI (VM):** `UI.defaultDir.nonempty=True`, `UI.setDir.persisted=...`,
    `UI.manual.valid=True`/`dbcount=1`, `UI.manual.empty=THROW ArgumentException`,
    `UI.manual.fileAsDir=THROW IOException`, `UI.restore.textfile=False`,
    `UI.export.valid=True`/`exists=True`, `UI.import.valid=True`/`projects.count=2`,
    `UI.import.notzip=False`, `UI.export.fileAsDir=False`.
- **Regressões.** Nenhuma alteração de schema em S5; `TmRepository.GetByProject`
  (`TmRepository.cs:49-71`) só acrescenta; `EditorViewModel` ganha `Project` (`:283`); a UI existente
  não foi reescrita. A suíte de 182 (inclui S1–S4) passa; `MainWindowViewModel(AppDatabase)` é
  construído nos testes sem iniciar Avalonia. O risco de regressão é o efeito de
  `AppPaths.BackupDirectory` em testes/UI (N5), não os slices anteriores.
- **Não feito.** Não dirigi a GUI Avalonia; não rodei `-t:Rebuild` (sandbox); não reproduzi o build
  0/0 do lead; não testei falha de disco/lock real (N4/N7 são por código); não há teste de `.ltrproj`
  com `settings.json` inválido nem de pasta não gravável na suíte.

## 6. Doc drift encontrado

- **`README.md:20`** diz "Backup e migração: snapshot por projeto + settings.json, backup
  manual/diário, restauração validada ... e .ltrproj"; a fatia entrega o caminho feliz, mas B1/B2/B3
  impedem a aprovação. **`README.md:30-33`** removeu o item de "o que ainda não existe" — correto só
  depois dos bloqueantes.
- **`.specs/STATE.md:220-235`** marca S5-4..S5-8 como `[x]`; B1 (cadeia), B2 (multi-projeto) e B3
  (crash do manual) não estão registrados. O `STATE.md:143` ainda diz "Review do S5 com subagente";
  este review é esse passo, mas o veredito precisa ser incorporado.
- **`README.md:57,94`** dizem 182 testes; confere com o runner (`182/182`).
- **`STATE.md:234-235`** diz "backup diário no início"; é exatamente N1 — o critério 8 fala em
  cópia diária, não só no início. Se a decisão for "só no início", convém registrar como desvio
  consciente.
- **`.specs/STATE.md:222-233`** registra os totais 168/169/171/174/176/178/182; os parciais são
  históricos de commit, não contradizem o 182 final.

## 7. Correções necessárias

1. **B1:** resolver o dono do glossário/TM pela cadeia (usar `ProjectResourceRepository.GetOwner`
   ou CTE) no `ProjectSnapshotService.Owner`; teste `C→B→A` comparando o projeto vivo com o
   snapshot e com o `.ltrproj`.
2. **B2:** exigir exatamente um projeto no `TryValidate` **ou** filtrar capítulos, segmentos,
   glossário, TM e uso pelo `id` do projeto lido; teste com banco de dois projetos (rejeitar ou
   importar só um).
3. **B3:** validar a pasta e capturar `ArgumentException`/`IOException` em
   `BackupService`/`BackupViewModel.ManualBackup`/`OnManualBackup`, exibindo `HasError`/mensagem;
   testes de pasta vazia, arquivo no lugar da pasta e pasta não gravável.
4. **Recomendados (não bloqueantes):** N1 (timer/agendamento ou registrar o desvio), N2 (separar
   manual do diário), N4 (snapshot atômico/validado), N5 (tirar `CreateDirectory` do getter),
   N6 (mover o pré-trabalho do startup para o `Task.Run`), N7/N8 (checkpoint/ATTACH read-only),
   N12 (fechar as lacunas de teste acima).

## Re-review (2026-12-07)

**VEREDITO DO RE-REVIEW: APROVADO.**

**Escopo.** `master` em `d32f9de` (fix `16def3a`; `d32f9de` é docs + este review), árvore limpa no
início. O review original acima foi preservado; esta seção só registra o re-review. Binários de
HEAD: Core `18:26:11`, UI `18:26:15`, Tests `18:26:20`; fonte rastreado mais novo `18:10:41/48`;
`16def3a` é `18:26:47` e `d32f9de` é `18:43:33` (docs). As sondas usam essas assemblies.

### Per-finding status

| Finding | Status | Evidência |
| --- | --- | --- |
| **B1 — owner encadeado perdia glossário/TM no snapshot** | **fechado** | `CreateSnapshot` resolve `glossaryOwner`/`tmOwner` com `ProjectResourceRepository.GetOwner` e passa os dois a `CopyProject` (`ProjectSnapshotService.cs:53-58,421-473`); o helper antigo de um nível não existe mais. Teste novo `Snapshot_FollowsAChainedResourceOwner` (`SnapshotBackupTests.cs:173-211`). Sonda `A←B←C`: `B1.owner.C=2`, `B1.live.glossary.C=1`, `B1.live.tm.C=1`, `B1.snapshot.success=True`, `B1.snap.glossary.C=1`, `B1.snap.tm.C=1`, `B1.snap.projects=1`. O `.ltrproj` de `C` também foi verificado ponta-a-ponta: `chain.ltr.export=true`, `chain.ltr.import=true`, `glossary=1`, `tm=1`, com `project.db` + `settings.json` + `project.tmx` + `glossary.tbx`. |
| **B2 — import de banco multi-projeto mesclava tudo** | **fechado** | `Import` conta `src.projects` e rejeita `!= 1` com a mensagem pedida (`ProjectSnapshotService.cs:167-178`); `SnapshotProject` carrega `Id` (`:249-289`) e `CopyChapters`/`CopyEntries`/`CopyUsage` filtram por ele (`:315-412`). Teste novo `Import_RejectsADatabaseWithMoreThanOneProject` (`SnapshotBackupTests.cs:213-225`). Sonda com `M1`/`M2`: `B2.import.success=False`, `B2.import.projectid=0`, `B2.import.error=O banco precisa conter exatamente um projeto para ser restaurado.`, `B2.import.target.projects=0`, `B2.import.target.integrity=ok`. O caminho de um projeto só continua funcionando (abaixo). |
| **B3 — pasta de backup inválida lançava exceção não tratada** | **fechado** | `CreateManualBackup` e `EnsureDailyBackup` envolvem `Directory.CreateDirectory`/enumeração/snapshot em `try/catch` e devolvem `ExportResult.Fail` (`BackupService.cs:13-28,30-59`); `BackupViewModel.ManualBackup` só faz `Report(result.Success, ...)`. Teste novo `ManualBackup_WithAnInvalidDirectory_ReturnsAnError` (`SnapshotBackupTests.cs:227-235`). Sondas de serviço: `B3.manual.empty.success=False` (erro de path vazio), `B3.manual.file.success=False` (arquivo no lugar da pasta), `B3.daily.empty.success=False`. Sonda de VM: `UI.manual.empty.result=False`, `UI.manual.empty.haserror=True` — sem exceção no clique. |

### New blockers

Nenhum bloqueante novo encontrado. O fix pass não alterou a UI de S5-8, o schema, os serviços de
XML/TMX/TBX, a exportação/importação `.ltrproj` nem os slices S1–S4; os três caminhos fechados acima
foram reproduzidos nas assemblies de HEAD.

### New non-blocking findings

- **N15 — Backup manual e exportação `.ltrproj` não fazem flush do editor aberto.** `BackupViewModel.ManualBackup`
  (`BackupViewModel.cs:70-75`) e `ExportLtrProjTo` (`:84-89`) leem o banco sem chamar
  `_shell.FlushActiveEditor()`; se houver autosave pendente no debounce (padrão 1,5 s), o snapshot
  pode não incluir as últimas edições. O `.ltrproj`/backup manual deve chamar o flush antes de
  criar o snapshot; teste fixaria. Não bloqueia o S5 porque o fluxo normal de abrir a janela e
  clicar leva mais que o debounce, mas é uma janela real de perda.
- **N16 — `TryValidate` continua aceitando banco multi-projeto.** A rejeição de B2 foi colocada em
  `Import` (`ProjectSnapshotService.cs:167-178`), não em `TryValidate` (`:99-141`). Quem usar
  `TryValidate` isoladamente (o nome sugere validação de restore) recebe `true` para um banco com
  dois projetos. Mover a contagem para `TryValidate` (ou documentar que ela só vale no `Import`)
  evita a assimetria; não há outro chamador em `src` hoje.
- **N17 — `BackupService` captura `Exception` genérica.** Os `catch (Exception)` de
  `BackupService.cs:24,55` convertem qualquer falha em mensagem de UI, inclusive erros de
  programação; específicos (`ArgumentException`, `IOException`, `SqliteException`) seriam mais
  informativos. Não é bloqueante e o comportamento de erro é o desejado para pasta inválida.
- **N18 — Testes novos cobrem o serviço, não a UI/janela.** `ManualBackup_WithAnInvalidDirectory...`
  testa só `BackupService`; `Snapshot_FollowsAChainedResourceOwner` testa só o snapshot. A sonda de
  VM acima e a sonda de `.ltrproj` encadeado fecham a lacuna manualmente, mas não há teste
  automatizado para o caminho `BackupViewModel`/janela nem para o `.ltrproj` de `C→B→A`.
- **N19 — Resolução do owner fora da transação do snapshot.** `CreateSnapshot` resolve os owners
  (`:53-55`) antes do `BeginTransaction` (`:57`); em uma escrita concorrente entre a resolução e a
  cópia, o owner e as linhas copiadas podem divergir. No fluxo de UI é single-thread e o risco é
  baixo; manter a resolução dentro da transação (ou congelar a leitura) eliminaria a janela.
- **N1–N14 do review original seguem, com as ressalvas:** **N2** (manual suprime o diário), **N4**
  (snapshot parcial aceito como diário), **N5** (`AppPaths.BackupDirectory` cria pasta no getter),
  **N6** (pré-trabalho do startup na UI thread), **N7** (`ClearAllPools`/checkpoint), **N8** (ATTACH
  read-write), **N9** (TBX perde `Note`), **N10** (sem validação de raiz/idioma), **N11** (zip sem
  limites/temp best effort), **N13** (restore volta à lista, não abre o projeto) e **N14** (sem tabela
  de notas no S5). **N1** (diário só no início) e **N3** (`settings.json` só por presença) continuam
  iguais. **N12** (lacunas de teste) foi reduzida pelos três testes novos, mas ainda faltam: uso/FTS/
  thresholds no snapshot, `.ltrproj` sem `settings.json`/corrompido/zip-slip, pasta não gravável e o
  caminho de VM/janela do backup manual.

### Regressões e caminhos felizes (sondas de HEAD)

- **Snapshot/restore de um projeto (A/H):** `H.snapshot.success=True`; `H.import.success=True`;
  `H.import.newid=1`; `H.import.name=Alpha`; `H.import.chapters=1`, `tm=1`, `glossary=1`, `fts=1`,
  `usage=1`, `fk=0`. Sonda de settings em HEAD: `settings.snapshot=true`;
  `name=P theme=Dark seg=sentences debounce=900 tm=0.55 gloss=0.82 context=ctx` — os campos não
  regrediram com o fix.
- **Backup diário:** `H.daily.first.success=True`, `count=1`; segunda chamada no mesmo dia
  `success=True`, `count=1` (continua no máximo uma cópia diária).
- **`.ltrproj`:** `H.ltrproj.export.success=True`; entradas `glossary.tbx|project.db|project.tmx|settings.json`;
  `H.ltrproj.import.success=True` com `chapters=1`, `tm=1`, `glossary=1`.
- **Cadeia `A←B←C` no `.ltrproj`:** export/import `true`, `glossary=1`, `tm=1` (B1 fechado também no
  bundle, não só no snapshot).
- **Suíte antiga:** os 182 testes originais continuam dentro dos 185; nenhuma falha.
- **Não reexecutado:** os probes de XML malformado e de zip-slip do review original não foram
  repetidos; `16def3a` não toca `ResourceExportService`/`ResourceImportService`/`LtrProjService`, e
  os testes correspondentes (TMX/TBX e `.ltrproj`) continuam passando dentro dos 185.

### Build/test realmente observados

- **Build prescrito.**
  `dotnet build "LiteraryTranslator.slnx" --no-restore -p:UseSharedCompilation=false -nodeReuse:false -maxcpucount:1 -v:m`
  → **exit 1**, `MSB3883 ... Access to the path '\\.\pipe\LOCAL\dotnet_...' is denied` em
  `LiteraryTranslator.Core.csproj`; **0 avisos, 2 erros** (os dois MSB3883), sem compilar. O 0/0
  local do lead não é reproduzível neste sandbox `workspace-write` com approvals desabilitados; os
  binários de `18:26` correspondem a `16def3a` (fonte `18:10`, commit `18:26:47`; `d32f9de` é só
  docs/review).
- **Teste prescrito.**
  `dotnet test "tests/LiteraryTranslator.Tests/LiteraryTranslator.Tests.csproj" --no-build
  -p:UseSharedCompilation=false -nodeReuse:false --logger "console;verbosity=minimal"` → **exit 1
  antes de qualquer teste**: `Falha ao iniciar o host de teste ... UnauthorizedAccessException:
  Access to the path '\\.\pipe\LOCAL\dotnet_...' is denied` (testhost/named pipe do sandbox).
- **Runner in-process (FSI) sobre `tests/LiteraryTranslator.Tests/bin/Debug/net10.0/LiteraryTranslator.Tests.dll`,**
  com `runtimes/win-x64/native` no `PATH` para o `e_sqlite3`: **`TOTAL=185 PASSED=185 FAILED=0`**
  (exit 0). Contagem estática: **185 `[Fact]`, 0 `[Theory]`, 0 `Skip`**; bate com o 185/185 local.

### Veredito do re-review

**APROVADO.** B1, B2 e B3 estão fechados e foram reproduzidos nas assemblies de HEAD; os caminhos
felizes (snapshot/restore simples, backup diário, `.ltrproj`, cadeia `A←B←C`) não regrediram; a
suíte executa **185/185**. Os achados N1–N19 são não bloqueantes e não impedem a aceitação do S5.
