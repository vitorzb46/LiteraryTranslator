# Review — LiteraryTranslator, slice S4 (core)

**VEREDITO: REPROVADO.**

**Scope.** `master` em `64b7852`, working tree limpo no início. Fatia S4 = `5f96906`
(provedores + credential store), `680b433` (pipeline TM-first), `fc8c0ec` (prompt em duas zonas +
usage/custo), `ba4895d` (MyMemory + cota). `64b7852` só registra docs. Revisei o **core**, não a UI
nem o cliente LLM: S4-1, S4-3/4, S4-6, S4-7..12, S4-17..20, S4-21/22, S4-24..28, S4-32/33,
S4-34..36 e S4-38. S4-2, S4-5, S4-13..16, S4-23/29/30/31/37 e a extração real de `cached_tokens`
são deferidos (S4-5/6) e foram julgados só pelo contrato que o core oferece.

## 1. VEREDITO

**REPROVADO — o core S4 não está integralmente atendido.** A maior parte está sólida e testada:
`llm_providers` + Credential Manager (S4-1/3/4/6), pipeline TM-first com exato/fuzzy/abaixo do
threshold (S4-7..12), prompt em duas zonas estável (S4-17/18/20), matemática de custo/cache
(S4-22/34/35/36), guarda offline (S4-32/33) e erro sem target (S4-38). A suíte passa **142/142**.

Restam três lacunas in-scope:

- **B1 (S4-28, 25/26):** a cota diária do MyMemory é debitada em **bytes UTF-8**, não em
  **caracteres**. Texto acentuado esgota a cota antes do limite real do provedor.
- **B2 (S4-24, S4-10):** o core tem `ITranslator` + `MyMemoryClient`, mas não tem regra de
  **seleção** do MyMemory quando nenhuma LLM está configurada; `TranslationService` com translator
  nulo devolve erro, e o próprio teste fixa esse comportamento.
- **B3 (S4-19):** o prompt inclui o contexto fixo, mas não existe caminho no core para **editar e
  salvar** esse contexto depois da criação do projeto; o parâmetro `additionalContext` é transiente.

Achados não bloqueantes incluem a chave órfã ao **renomear** um provedor, alvo de Credential
Manager case-insensitive, URL relativa do MyMemory, target vazio "bem-sucedido" e lacunas de teste.

## 2. Critérios S4 contra código, testes e runtime

| # | Critério (resumo) | Status | Evidência |
| --- | --- | --- | --- |
| 1 | `provider`, `endpoint`, `model`, `apiKey` configuráveis | atendido | `LlmProvider` (`src/LiteraryTranslator.Core/Models/LlmProvider.cs:3-12`); validação em `ProviderService.Save` (`Services/ProviderService.cs:34-45`); `ProviderServiceTests.Save_RejectsEmptyFieldsAndDuplicateNames` (`tests/LiteraryTranslator.Tests/ProviderServiceTests.cs:59-68`). |
| 2 | Endpoint customizado via `AgentFrameworkToolkit.OpenAI` | deferido (S4-5) | Não há pacote nem adapter no Core; o contrato é `ITranslator` (`Services/ITranslator.cs:10-13`). |
| 3 | Vários provedores e um ativo | atendido | `LlmProviderRepository` (tabela + `SetActive` transacional, `Data/LlmProviderRepository.cs:107-128`); `ProviderServiceTests.SetActive_KeepsOnlyOneProviderActive` (`:45-57`). |
| 4 | Chave no Credential Manager em `LiteraryTranslator/<provider>`, nunca no SQLite | atendido | `ProviderService.TargetPrefix` + `Save` (`Services/ProviderService.cs:12,62-65`); teste `Save_WritesTheKeyToTheCredentialStoreAndNotToSqlite` (`ProviderServiceTests.cs:32-43`); probe: `credKeys=LiteraryTranslator/OpenAI`, `dbHasSecret=False`. Ressalva N1 (rename) e N4 (case). |
| 5 | Campo mascarado, sem revelar a chave | deferido (S4-5) | `MaskedKey` (`ProviderService.cs:75`) devolve `••••••`; não há tela no core. |
| 6 | Gravar a chave e não manter cópia em memória | atendido | `Save` não guarda `apiKey` em campo algum (`ProviderService.cs:34-68`); teste/probe acima. Ressalva N1. |
| 7 | Consultar a TM antes de LLM/MyMemory | atendido | `TranslationService.TranslateAsync` busca a TM antes do translator (`Services/TranslationService.cs:44-57`); testes exact/suggestion/below (`TranslationServiceTests.cs:41-75`). |
| 8 | Score 1,0 reutiliza sem chamar a LLM | atendido | `TranslationService.cs:48-51`; `Exact_ReusesWithoutCallingTheTranslator` (`TranslationServiceTests.cs:41-51`). |
| 9 | `threshold <= score < 1,0` sugere e oferece ações | atendido (core) / UI deferida | `TranslationService.cs:53-56`; `Suggestion_AboveThresholdDoesNotCallTheTranslator` (`:53-63`). As ações "Reutilizar/Editar/Nova tradução" são S4-13..16 (UI). |
| 10 | Score abaixo do threshold chama LLM ativa ou MyMemory | parcial | O pipeline chama o `ITranslator` injetado (`TranslationService.cs:77-80`), mas não escolhe provedor ativo nem MyMemory; ver **B2**. |
| 11 | Exemplos 1,0 → reutiliza; 0,85 → sugere; 0,40 → LLM | atendido | Testes `Exact_...` (`:41-51`), `Suggestion_...` (`:53-63`), `BelowThreshold_CallsTheTranslator` (`:65-75`). |
| 12 | Threshold 0,30–1,00, default 0,70 | atendido | `ProjectSettingsService.TrySetThreshold` (`Services/ProjectSettingsService.cs:26-43`); testes S3 `ProjectSettingsServiceTests`. |
| 13 | Percentual de similaridade | deferido (S4-6) | `TranslationOutcome.Score` (`TranslationService.cs:14-18`) pronto; sem UI. |
| 14 | "Reutilizar" preenche e marca traduzido | deferido (S4-6) | `TranslationOutcomeKind.Exact`/`Target` (`:5-18`); sem UI. |
| 15 | "Editar" preenche e mantém cursor | deferido (S4-6) | Sem UI. |
| 16 | "Nova tradução" ignora a TM e chama a LLM | deferido (S4-6) | Sem UI; o pipeline não tem parâmetro "ignorar TM". |
| 17 | Prompt em duas zonas: prefixo estável + sufixo variável | atendido | `PromptBuilder.Build` (`Services/PromptBuilder.cs:21-47`); `Prefix_ContainsTheGlossaryAndFixedContext` (`PromptBuilderTests.cs:60-68`). |
| 18 | Prefixo byte-a-byte idêntico entre chamadas | atendido | Prefixo determinístico + glossário ordenado (`PromptBuilder.cs:37-44`); `Prefix_IsStableAcrossSegments`/`Prefix_IsStableAcrossGlossaryOrder` (`PromptBuilderTests.cs:22-45`); probe: `prefixEqual=True`, `suffixDiff=True`. |
| 19 | Editar "contexto adicional" e incluí-lo na próxima tradução | parcial | `PromptBuilder` inclui `project.FixedContext` e `additionalContext` (`PromptBuilder.cs:27-35`), mas `ProjectRepository` não tem update de `fixed_context` (`Data/ProjectRepository.cs:15-37,66-105`); ver **B3**. |
| 20 | Contexto adicional livre, opcional, vazio por padrão | atendido | `additionalContext = null` (`PromptBuilder.cs:19`); `Project.FixedContext` default `""` (`Models/Project.cs:10`); campo opcional na criação (`NewProjectWindow`). |
| 21 | Ler `usage.prompt_tokens_details.cached_tokens` da resposta | deferido (S4-5) | Extração real deferida; o contrato `UsageService.Record(..., cachedTokens)` existe (`Services/UsageService.cs:26-32`). |
| 22 | Taxa = `cached_tokens / prompt_tokens`, por chamada | atendido | `UsageRecord.CacheHitRate` (`Models/UsageRecord.cs:16`) e `UsageSummary.CacheHitRate` (`:19-22`); `UsageServiceTests.Record_ComputesCostAndCacheRate` (`UsageServiceTests.cs:33-40`). A taxa é derivada, não coluna — N8. |
| 23 | Estatística agregada de cache | deferido (S4-6) | `UsageSummary.CacheHitRate` pronto (`UsageRecord.cs:19-22`); sem UI. |
| 24 | Sem LLM e offline desligado → MyMemory | parcial | `MyMemoryClient` existe (`Services/MyMemoryClient.cs:11`), mas nenhum componente o **seleciona**; `TranslationService` com translator nulo devolve `Error` (`TranslationService.cs:68-75`); teste `NoProvider_ReturnsError` (`TranslationServiceTests.cs:86-94`). Ver **B2**. |
| 25 | Limite anônimo de 5.000 caracteres/dia | parcial | `MyMemoryQuota.LimitFor` = 5.000 (`Services/MyMemoryQuota.cs:26-27`), mas o cliente debita bytes (`MyMemoryClient.cs:38`); ver **B1**. |
| 26 | Limite de 50.000 caracteres/dia com e-mail | parcial | `MyMemoryQuota.EmailLimit` (`:12,26-27`); mesma falha de unidade de **B1**. |
| 27 | `q` de no máximo 500 bytes | atendido | `MaxQueryBytes=500` + `TruncateToBytes` (`MyMemoryClient.cs:13,37,84-108`); `Client_CapsTheQueryAt500Bytes` (`MyMemoryTests.cs:95-107`); probe: `qBytes=500`. |
| 28 | Contador diário em caracteres, reset à meia-noite local | parcial | Reset local (`MyMemoryQuota.cs:46-50,65`; teste `Quota_ResetsAtLocalMidnight`, `MyMemoryTests.cs:54-66`), mas a contagem é em bytes (**B1**). |
| 29 | Hint de que está usando MyMemory | deferido (S4-6) | Sem UI; o core não expõe "estou no MyMemory". |
| 30 | Hint aos 80% (4.000/40.000) | deferido (S4-6) | `MyMemoryQuota.IsWarning` (`:40`) pronto; teste `Quota_WarnsAtEightyPercent` (`MyMemoryTests.cs:68-76`); sem UI. |
| 31 | Limite atingido → aviso e nenhuma nova requisição | deferido (S4-6) | `TryConsume` bloqueia (`MyMemoryQuota.cs:53-57`); `Client_DoesNotCallHttpWhenTheQuotaIsExhausted` (`MyMemoryTests.cs:109-123`); aviso é UI. |
| 32 | Offline desabilita LLM e MyMemory, sem HTTP | atendido | `TranslationService.cs:59-66`; `Offline_DoesNotCallTheTranslator` (`TranslationServiceTests.cs:77-84`); probe: `offline=Offline` sem incrementar `handler.Calls`. |
| 33 | Offline sem match → mensagem, sem rede | atendido | `TranslationService.cs:59-66` ("Tradução não disponível offline."); teste `Offline_...` (`:77-84`). |
| 34 | Custo = `prompt × preço_1M_input + completion × preço_1M_output` | atendido | `UsageService.EstimateCost` (`UsageService.cs:22-24`); `UsageServiceTests.Record_ComputesCostAndCacheRate` (`:33-40`). |
| 35 | Preço por 1M de input/output por modelo | atendido | `LlmProvider.InputPricePerMillion`/`OutputPricePerMillion` (`Models/LlmProvider.cs:6-11`) + colunas (`Data/AppDatabase.cs:246-247`); consumido por `EstimateCost`. Um modelo por linha de provedor (N11). |
| 36 | Acumular custo por sessão e por projeto em `UsageRecord` | atendido | `UsageService.Record` grava `ProjectId` + `SessionId` (`UsageService.cs:26-49`); `UsageRepository.GetProjectSummary`/`GetSessionSummary` (`Data/UsageRepository.cs:34-58`); `UsageServiceTests.Summaries_AccumulateByProjectAndSession` (`:42-57`). |
| 37 | Exibir custo acumulado por sessão/projeto (UI) | deferido (S4-6) | `UsageSummary` pronto; sem UI. |
| 38 | Falha da LLM → erro, sem gravar target vazio | atendido | `TranslationService.cs:77-80` devolve `Error` com `Target=null`; `TranslatorFailure_ReturnsErrorWithoutTarget` (`TranslationServiceTests.cs:96-106`). Ressalva N2 (sucesso com target vazio). |

## 3. Achados bloqueantes

### B1 — A cota do MyMemory é debitada em bytes UTF-8, não em caracteres (S4-28; afeta S4-25/26)

**Sintoma.** `MyMemoryClient.TranslateAsync` calcula
`Encoding.UTF8.GetByteCount(query)` e passa esse número para `MyMemoryQuota.TryConsume`, cujo
parâmetro se chama `characters` e cujos limites são 5.000/50.000 **caracteres**. Para texto não
ASCII, cada caractere acentuado custa 2 bytes; a cota é consumida mais rápido que o limite real do
MyMemory e o usuário pode receber "Limite diário atingido" quando ainda teria caracteres
disponíveis.

**Repro (executado contra a assembly de HEAD).** Enviei `"ção"` repetido 200 vezes (600 caracteres,
1.000 bytes) por `MyMemoryClient.TranslateAsync`. O `q` truncado a 500 bytes tem **300 caracteres**;
depois da chamada:

```
mmResult=True  qChars=300  qBytes=500  quotaUsed=500  limit=5000
```

Ou seja, 300 caracteres consumiram 500 unidades. O teste `Client_CapsTheQueryAt500Bytes`
(`MyMemoryTests.cs:95-107`) verifica só o limite de 500 bytes do `q`, não a unidade debitada; os
testes de cota (`MyMemoryTests.cs:45-76`) chamam `TryConsume` com inteiros, então a suíte fica verde.

**Evidência.** `src/LiteraryTranslator.Core/Services/MyMemoryClient.cs:38`; limites e parâmetro em
`src/LiteraryTranslator.Core/Services/MyMemoryQuota.cs:11-12,26-27,42-59`.

**Critério.** S4-28 (e S4-25/26). O reset à meia-noite está correto; só a unidade está errada.

**Correção sugerida.** Debite `query.EnumerateRunes().Count()` (caracteres) em vez de
`GetByteCount`; mantenha os 500 **bytes** só no truncamento de S4-27. Adicione um teste que envie
texto acentuado e verifique `UsedToday()` em caracteres.

### B2 — Não há seleção do MyMemory quando nenhuma LLM está configurada (S4-24; afeta S4-10)

**Sintoma.** O core tem as peças (`ITranslator`, `MyMemoryClient`, `ProviderService.GetActive`), mas
não tem a regra que escolhe o MyMemory quando não há LLM ativa. `TranslationService` recebe **um**
`ITranslator?`; quando ele é `null` e o modo offline está desligado, devolve
`Error` ("Nenhum provedor de tradução configurado."), não traduz via MyMemory. O teste
`NoProvider_ReturnsError` fixa exatamente esse comportamento, e não há chamador de `MyMemoryClient`
em `src` (só testes).

**Repro (executado).** Com um projeto e uma TM sem match:

```
new TranslationService(tm, null, () => false).TranslateAsync(project.Id, "Goodbye.", 0.70)
→ noTranslator=Error  target=<null>  msg=Nenhum provedor de tradução configurado.
```

Passando o MyMemory manualmente como `ITranslator`, o pipeline funciona
(`myMemoryPassedByCaller=Translated target=Olá`), o que confirma que o problema é a seleção, não o
cliente.

**Evidência.** `src/LiteraryTranslator.Core/Services/TranslationService.cs:25-36` (um único
translator), `:68-75` (erro com nulo); `src/LiteraryTranslator.Core/Services/ITranslator.cs:10-13`;
`src/LiteraryTranslator.Core/Services/MyMemoryClient.cs:11`; `TranslationServiceTests.cs:86-94`.

**Critério.** S4-24 (e S4-10). Se a intenção de projeto é que a **UI** faça a seleção, isso precisa
estar explícito e testado no contrato (ex.: um resolvedor/composite que devolva MyMemory quando
`ProviderService.GetActive()` for nulo); hoje o core não implementa o "system SHALL traduzir via
MyMemory".

**Correção sugerida.** Aceitar no `TranslationService` um `ITranslator? llm` +
`ITranslator myMemoryFallback` (ou um `Func<ITranslator?>`) e escolher: LLM ativa se houver, senão
MyMemory; adicionar teste "sem LLM + offline=false → Translated pelo MyMemory" e um teste
"offline=true → Offline, sem chamar nenhum dos dois".

### B3 — O "contexto adicional" não pode ser editado e salvo; o prompt só usa o valor da criação (S4-19)

**Sintoma.** `PromptBuilder` inclui `project.FixedContext` e um parâmetro `additionalContext`, mas
`ProjectRepository` não tem nenhum update de `fixed_context` — só `Create`, `UpdatePreferences`
(debounce/tema), `UpdateSegmentation` e os dois thresholds. Não há UI de edição de contexto no
editor (`⚙` cobre debounce/segmentação/thresholds) e `NewProjectWindow` só grava na criação. Logo, o
evento de S4-19 ("quando o usuário editar o campo ... e salvar") não é executável; o
`additionalContext` do builder é transiente e não persiste.

**Evidência.** `src/LiteraryTranslator.Core/Services/PromptBuilder.cs:19,27-35`;
`src/LiteraryTranslator.Core/Data/ProjectRepository.cs:15-37` (Create) e `:66-105` (updates, nenhum
de `fixed_context`); `src/LiteraryTranslator.Core/Models/Project.cs:10`;
`src/LiteraryTranslator/ViewModels/NewProjectResult.cs:10` (contexto só na criação). O teste
`AdditionalContext_ChangesThePrefix` (`PromptBuilderTests.cs:47-58`) prova o builder, não a
persistência.

**Critério.** S4-19 (e, por consequência, a promessa de S4-20 de um contexto editável). O prefixo
estável inclui o contexto da criação, então S4-17/18/20 estão ok no que o builder faz; falta o
caminho de edição/salvamento.

**Correção sugerida.** Adicionar `ProjectRepository.UpdateFixedContext(id, text)` (ou mapear
"contexto adicional" para `FixedContext` e expor o update), uma tela/campo no `⚙`/projeto e um teste
que altere o contexto, releia o projeto e verifique que o próximo `PromptBuilder.Build` usa o novo
texto.

## 4. Achados não bloqueantes

- **N1 — Renomear um provedor perde a chave e deixa a antiga órfã (S4-4/6).** `ProviderService.Save`
  faz `Update` do nome e só grava credencial quando `apiKey` não é vazio; não move
  `LiteraryTranslator/<nome antigo>` para o novo target. Probe: salvei `OpenAI` com `sk-secret`,
  renomeei para `OpenAI2` e chamei `Save(..., null)` → `maskAfterRename=""`,
  `oldTargetKept=True`, `newTargetExists=False`. Evidência: `ProviderService.cs:53-65,72-75`.
  Correção: capturar o nome antigo antes do update e mover/apagar o target (ou exigir nova chave).
- **N2 — `TranslationService` aceita um "sucesso" com target vazio (S4-38).** Se um `ITranslator`
  devolver `TranslationResult.Ok("")` (ou `null`), o serviço devolve `Translated` com target vazio;
  só `Success=false` vira `Error`. A garantia "não gravar target vazio" depende inteiramente do
  adapter. Evidência: `TranslationService.cs:77-80`; `ITranslator.cs:4-8`. Correção: tratar
  `Success && string.IsNullOrWhiteSpace(Target)` como `Error`.
- **N3 — `MyMemoryClient` depende de `HttpClient.BaseAddress`.** A URL é relativa
  (`"get?q=..."`, `MyMemoryClient.cs:43`). Um `new HttpClient()` sem BaseAddress lança
  `InvalidOperationException`, que o `catch` converte em "Falha ao chamar o MyMemory"; o fallback
  inteiro falha silenciosamente. Os testes sempre setam BaseAddress (`MyMemoryTests.cs:82`).
  Correção: usar URL absoluta ou exigir/fabricar o BaseAddress no construtor.
- **N4 — Target do Credential Manager é case-insensitive; o nome do provedor não é.** O target do
  Windows Credential Manager é case-insensitive (documentação do Meziantou), mas
  `llm_providers.name TEXT NOT NULL UNIQUE` (`AppDatabase.cs:242`) e `GetByName`
  (`ProviderService.cs:47`) são case-sensitive. Dois provedores `OpenAI`/`openai` podem ser criados
  e compartilhar/sobrescrever a mesma credencial; `Delete` de um apaga a chave do outro. Correção:
  normalizar o nome (ou `UNIQUE COLLATE NOCASE`) antes de compor o target.
- **N5 — `Save` pode deixar mais de um provedor ativo na criação.** `Create` grava o
  `provider.IsActive` recebido (`LlmProviderRepository.cs:20-31`); se outro já está ativo, ficam dois.
  `SetActive` é correto (`:107-128`), mas `Save`/`Update` não normalizam (`Update` não altera
  `is_active`, `:34-51`). Evidência: `ProviderService.cs:53-60`. Correção: usar `SetActive` também
  na criação/atualização ou garantir índice parcial `UNIQUE(is_active) WHERE is_active=1`.
- **N6 — Cota é debitada antes da requisição e não é devolvida em falha/cancelamento.** Um HTTP 500
  ou cancelamento consome cota que não chegou ao MyMemory. `MyMemoryClient.cs:37-41`;
  `MyMemoryQuota.cs:59`. O critério fala em "caracteres enviados", então é discutível; documente.
- **N7 — Truncamento de 500 bytes é silencioso.** Segmentos maiores que 500 bytes são traduzidos
  pelo prefixo e o target parcial é devolvido como sucesso (`MyMemoryClient.cs:37,85-108`). S4-27
  só exige o limite, mas o usuário não é avisado; um aviso ou split seria melhor.
- **N8 — A taxa de cache não é uma coluna de `usage_records`.** S4-22 diz "registrando o valor por
  chamada no registro de uso"; o core grava `prompt_tokens`/`cached_tokens` e calcula
  `CacheHitRate` na leitura (`UsageRecord.cs:16`; `UsageRepository.cs:15-29`). A agregação funciona
  (S4-23), mas o valor não fica persistido literalmente. Não bloqueante se "derivável" for aceito.
- **N9 — O pipeline não tem gancho de flush do autosave (S1-26/27).** `TranslationService` não
  conhece `AutosaveCoordinator`; a UI terá que chamar `FlushNow()` antes de `TranslateAsync`. O
  `STATE.md:65` já registra que S1-26/27 dependem de S4; ainda não está no contrato do core.
- **N10 — `ProviderService.Delete` usa o nome do objeto passado, não o do banco.** Se o objeto
  estiver stale (renomeado em outro lugar), apaga a linha por `Id` e a credencial pelo nome errado
  (`ProviderService.cs:77-80`). Recarregar o provedor antes de excluir evitaria.
- **N11 — Preço "por modelo" é uma linha por provedor.** `LlmProvider` tem um único `Model` e os
  preços na mesma linha (`LlmProvider.cs:6-11`; `AppDatabase.cs:240-248`). Para dois modelos do mesmo
  provedor é preciso criar duas linhas com nomes distintos; funciona, mas o modelo de dados não
  separa "provedor" de "modelo".
- **N12 — `usage_records` não tem índice por `project_id`/`session_id`.** As agregações varrem a
  tabela (`AppDatabase.cs:250-261`; `UsageRepository.cs:38-58`). Para uso prolongado, um índice
  barato resolve.
- **N13 — Lacunas de teste que explicam o verde.** Não há teste para: unidade da cota (B1), seleção
  do MyMemory (B2), persistência do contexto (B3), rename/credencial (N1), target vazio
  "bem-sucedido" (N2), isolamento de `GetProjectSummary` entre dois projetos, `IsWarning` com
  e-mail em 40.000 e `Delete` com objeto stale.

## 5. O que foi verificado

- **Git.** `HEAD = 64b7852`; `git status --porcelain` vazio no início. Li os diffs de `5f96906`,
  `680b433`, `fc8c0ec`, `ba4895d` e o stat de `64b7852`; conferi que o docs commit só toca
  `STATE.md`/`README.md`. Nenhum fonte/teste foi modificado; o único arquivo escrito é este review.
- **Build (comando prescrito).**
  `dotnet build "LiteraryTranslator.slnx" --no-restore -p:UseSharedCompilation=false -nodeReuse:false -maxcpucount:1 -v:m`
  → **exit 1**, `MSB3883: Access to the path '\\.\pipe\LOCAL\dotnet_…' is denied` em
  `LiteraryTranslator.Core.csproj`, antes de compilar. É a limitação de named pipe do sandbox
  (`LESSONS.md` §1); esta sessão é `workspace-write` com approvals desabilitados, então não pude
  escalar. Para não ficar sem verificação de compilação, compilei **todos os `.cs` do Core** de HEAD
  direto com `csc.dll` + ref pack .NET 10 + o source generator de `GeneratedRegex`
  (`System.Text.RegularExpressions.Generator.dll`): **exit 0** (só dois warnings CS1701 de
  identidade de assembly de pacote). Os binários existentes são de HEAD: Core 10:38:12, UI 10:38:16,
  Tests 10:38:20; o fonte mais novo é `MyMemoryTests.cs` 10:35:28, e o commit de docs é 10:38:50
  (só docs).
- **Testes (comando prescrito).**
  `dotnet test "tests/LiteraryTranslator.Tests/LiteraryTranslator.Tests.csproj" --no-build -p:UseSharedCompilation=false -nodeReuse:false --logger "console;verbosity=minimal"`
  → **exit 1 antes de qualquer teste**:
  `Falha ao iniciar o host de teste … System.UnauthorizedAccessException: Access to the path '\\.\pipe\LOCAL\dotnet_…' is denied`.
  Como o testhost não sobe, compilei em `%TEMP%` (fora do repo) um runner de reflexão que carrega
  `tests/LiteraryTranslator.Tests/bin/Debug/net10.0/LiteraryTranslator.Tests.dll`, instancia cada
  classe, invoca cada `[Fact]`, aguarda `Task` e descarta `IDisposable`:
  **`PASS=142 FAIL=0 SKIP=0 TOTAL=142`** (exit 0). Contagem estática: **142 `[Fact]`, 0 `[Theory]`,
  0 `Skip`**. O resultado bate com o esperado do STATE/README.
- **Probes (mesmas assemblies de HEAD).**
  - Credential/provider: `save=True`, `credKeys=LiteraryTranslator/OpenAI`, `dbHasSecret=False`,
    `mask=••••••`; rename → `maskAfterRename=` (vazio), `oldTargetKept=True`,
    `newTargetExists=False` (N1).
  - MyMemory: `mmResult=True qChars=300 qBytes=500 quotaUsed=500 limit=5000` (B1); offline não
    incrementa `handler.Calls` (S4-32).
  - Pipeline: `noTranslator=Error target=<null>` (B2); com MyMemory passado pelo chamador,
    `Translated target=Olá`; offline → `Offline` sem chamada.
  - Prompt: `prefixEqual=True`, `suffixDiff=True`, `prefixHasContext=True`,
    `prefixHasGlossary=True` (S4-17/18).
  - Usage: `cost=0,0125`, `rate=0,6`, `calls=1`, `sumRate=0,6` (S4-22/34/36).
- **Regressões (schema/startup/S1–S3).** Não observei regressão. O `Schema` só **adiciona** duas
  tabelas (`llm_providers`, `usage_records`) com `CREATE TABLE IF NOT EXISTS`
  (`AppDatabase.cs:240-261`); nenhuma coluna existente foi alterada e `EnsureCreated` continua
  aplicando as migrações aditivas antigas. `MainWindowViewModel` só instancia os serviços novos
  (`MainWindowViewModel.cs:69-72`); `WindowsCredentialStore` não faz chamada de SO no construtor e
  nenhuma credencial é lida no startup. A suíte de 142 testes (que inclui `AppDatabaseTests`,
  `RepositoryTests`, `EditorViewModelTests` e os testes S1–S3) passa; os fontes existentes de S1–S3
  não foram alterados por estes commits além da fiação de propriedades na VM. O risco residual é o
  build/testhost no sandbox, já descrito acima, não o código.
- **Não feito.** Não abri a GUI Avalonia; não rodei `-t:Rebuild` nem um `dotnet build` completo
  (sandbox). A UI de S4-5/S4-6 não existe, então os critérios deferidos foram julgados por
  contrato de código, não por tela.

## 6. Doc drift encontrado

- **`STATE.md:196-197`** diz `MyMemoryClient (500 bytes, 5k/50k, reset à meia-noite)` e marca
  S4-4 `[x]`. O limite de 5.000/50.000 é de **caracteres** no plan (`plan.md:294-297`) e no próprio
  `MyMemoryQuota`, mas o cliente debita **bytes** (B1); o checklist superestima a fatia.
- **`STATE.md:190-193`** marca S4-1..3 `[x]`; S4-2 descreve "senão tradutor" e não menciona a
  ausência da seleção do MyMemory (S4-24/10, B2); S4-3 descreve prompt/usage mas não a ausência de
  persistência do contexto (S4-19, B3).
- **`STATE.md:66-68`** resume o "S4 (núcleo)" como `MyMemoryClient` com cota diária e diz que faltam
  só o cliente LLM e a UI. Faltam também a seleção MyMemory, a unidade da cota e o update de
  contexto — ou esses itens precisam ser explicitamente deferidos para S4-6.
- **`README.md:29`** diz "o núcleo (S4-1..S4-4) está implementado; faltam o cliente LLM e a UI".
  Vale para provider/credential/TM-first/prompt/usage, mas superestima S4-19/24/28. **`README.md:54`**
  ("142 testes") confere com a execução.
- **`README.md:35`** (SDK 10 alvo, validado com 11.0.100) confere com o ambiente.
- Sem drift em `DESIGN-SYSTEM.md`: não há tela S4 nova; a UI de provedores/estatísticas é S4-5/S4-6.
- `STATE.md:65` ("S1-26/27 dependem do S4") continua verdadeiro: o core não tem gancho de flush
  (N9), e isso deve entrar na UI de tradução.

## Re-review (2026-12-06)

**Scope.** `HEAD = cfdf116` (`dda9e97` B1/B2, `3df9eb2` B3, `d6b3adf` rename/ativo, `cfdf116` docs).
Working tree limpo; o review original acima foi preservado (o commit só o trouxe para o git). Rodei
de novo os probes de B1/B2/B3 sobre as assemblies de HEAD e verifiquei os extras de rename, ativo
único e target vazio. O **149/149** local do lead confere; o build completo segue bloqueado neste
sandbox (ver abaixo).

**VEREDITO: APROVADO.**

Os três bloqueantes foram fechados no core; não encontrei novo bloqueante. Resta um resíduo
não bloqueante de rename case-only (N14) e o `query.Length` ainda contar code units UTF-16 em vez de
runes (N15), além dos resíduos originais de UI/integração.

### Per-finding status

| Finding | Status | Evidência |
| --- | --- | --- |
| **B1 — cota em bytes, não caracteres (S4-28/25/26)** | **corrigido** | `MyMemoryClient.cs:38` agora debita `query.Length`; teste `Client_ChargesCharactersNotBytes` (`MyMemoryTests.cs:109-120`) prova 300 caracteres acentuados → 300; probe: `qChars=300 qBytes=500 quotaUsed=300 limit=5000`. O `q` continua limitado a 500 **bytes** (`TruncateToBytes`), que é o S4-27. |
| **B2 — sem seleção do MyMemory quando não há LLM (S4-24/10)** | **corrigido** | `TranslationService` ganhou o overload `(tm, llm, myMemory, offline)` e faz `var translator = _llm ?? _myMemory` (`TranslationService.cs:37-47,79-88`); o overload antigo delega com `myMemory: null` (`:32-35`). Teste `NoLlm_FallsBackToMyMemory` (`TranslationServiceTests.cs:86-97`); probe: `noLlmMyMemory=Translated target=via mymemory mmCalls=1`, `both=Translated target=via llm` (fallback 0), `offline=Offline` com 0 chamadas, ambos nulos → `Error`. |
| **B3 — contexto adicional sem edição/persistência (S4-19)** | **corrigido** | `ProjectRepository.UpdateFixedContext` (`ProjectRepository.cs:77-86`) + `ProjectSettingsService.SetFixedContext` (`ProjectSettingsService.cs:27-28`, trim); testes `FixedContext_IsPersisted` (`ProjectSettingsServiceTests.cs:60-71`) e `UpdatedProjectContext_ChangesThePrefix` (`PromptBuilderTests.cs:60-71`); probe: `contextStored=New context. prefixChanged=True prefixHasNew=True`. A UI de edição continua S4-6, como previsto. |
| **Extra — rename move a credencial** | **corrigido** (nomes distintos) | `ProviderService.Save` lê o provedor antes do update e move `LiteraryTranslator/<antigo>` para `<novo>` (`ProviderService.cs:53,63-74`); teste `Rename_MovesTheCredentialToTheNewTarget` (`ProviderServiceTests.cs:70-80`); probe: `maskAfterRename=••••••`, `oldTargetKept=False`, `newTargetExists=True`. Resíduo case-only em **N14**. |
| **Extra — um único provedor ativo ao salvar** | **corrigido** | `Save` chama `SetActive` quando `provider.IsActive` (`ProviderService.cs:81-84`); teste `SavingAnActiveProvider_KeepsOnlyOneActive` (`ProviderServiceTests.cs:82-94`); probe: `activeCount=1 activeName=B`. |
| **Extra — target vazio vira erro (S4-38)** | **corrigido** | `TranslationService.cs:96-99` trata `Success && IsNullOrWhiteSpace(Target)` como `Error`; teste `TranslatorEmptyTarget_ReturnsError` (`TranslationServiceTests.cs:99-108`); probe: `emptyTarget=Error target=<null> msg=O tradutor retornou uma tradução vazia.` O caminho de falha HTTP continua `Error` com target nulo (teste `TranslatorFailure_ReturnsErrorWithoutTarget`). |
| **N1 original — chave órfã ao renomear** | **corrigido** para nomes distintos | Mesmo teste/probe acima; o alvo antigo é apagado. Ver N14 para o caso case-only. |
| **N2 original — sucesso com target vazio** | **corrigido** | O guard de `TranslationService.cs:96-99` cobre `""`/`null`/whitespace. |
| **N4 original — target case-insensitive vs nome case-sensitive** | **em aberto** | Ver **N14**; o fix não normaliza o nome nem o `UNIQUE`. |
| **N5 original — mais de um ativo na criação** | **corrigido** | `Save` normaliza via `SetActive`; teste acima. |
| **N9 original — sem gancho de flush (S1-26/27)** | **em aberto** (UI S4-6) | `TranslationService` continua sem `AutosaveCoordinator`; a UI terá de chamar `FlushNow()` antes. |

### New non-blocking findings

- **N14 — Rename case-only apaga a chave; nomes case-duplicados compartilham a credencial.** O alvo
  do Windows Credential Manager é case-insensitive, mas `ProviderService.Save` compara os nomes com
  `StringComparison.Ordinal` (`ProviderService.cs:64`) e o banco usa `name TEXT NOT NULL UNIQUE`
  case-sensitive (`AppDatabase.cs:242`) + `GetByName` case-sensitive (`ProviderService.cs:47`).
  Reproduzi com um `ICredentialStore` case-insensitive (como o Credential Manager):
  - renomear `OpenAI` → `openai` → `hasKeyAfterCaseRename=False` e `keysAfterCaseRename=` (o
    `Save` novo grava o alvo e o `Delete` do alvo antigo remove a mesma entrada);
  - criar `Alpha` e `alpha` → ambos salvam, `hasA=True`/`hasB=True`; `Delete(Alpha)` → `hasB=False`.
  Correção: comparar com `OrdinalIgnoreCase` no bloco de rename (não apagar quando o alvo é o mesmo
  case-insensitive), normalizar o nome antes de compor o target e/ou `UNIQUE ... COLLATE NOCASE`.
  Não é bloqueante para o core porque exige rename case-only ou dois provedores que só diferem em
  caixa; a UI de provedores (S4-5) pode normalizar antes de chegar aqui.
- **N15 — A cota agora conta `query.Length` (code units UTF-16), não runes.** Para texto BMP
  (português, inglês) é igual a caracteres; para um code point suplementar (emoji, CJK raro) conta
  2. O teste `Client_ChargesCharactersNotBytes` usa `"ção"` (BMP) e passa; se o critério for
  "caracteres" Unicode, troque por `query.EnumerateRunes().Count()`. Não bloqueante.
- **N16 — B3 não tem teste ponta-a-ponta.** `FixedContext_IsPersisted` prova o
  `SetFixedContext`/reload e `UpdatedProjectContext_ChangesThePrefix` prova o builder com a
  propriedade em memória; falta um teste `SetFixedContext` → `Get` → `PromptBuilder.Build` que
  verifique o prefixo com o texto relido. Probe manual confirma; teste fixaria.
- **N17 — O overload de 3 argumentos de `TranslationService` continua como armadilha.** Ele delega
  com `myMemory: null` (`TranslationService.cs:32-35`): um chamador que use o overload antigo com
  LLM nulo volta ao `Error`, sem fallback. Não há chamador em `src`; a UI S4-6 deve usar o overload
  de 4 argumentos (ou o de 3 deve ser removido/marcado obsoleto).
- Resíduos originais ainda abertos, sem mudança: **N3** (`HttpClient.BaseAddress` relativo), **N6**
  (cota debitada antes de HTTP falhar/cancelar), **N7** (truncamento de 500 bytes silencioso), **N8**
  (taxa de cache derivada, não coluna), **N10** (`Delete` usa o nome do objeto passado, não o do
  banco), **N11** (preço por linha de provedor), **N12** (sem índice em `usage_records`) e **N13**
  (lacunas de teste; os novos testes reduzem parte delas).

### Regressões e verificação no HEAD

- **Provider save/delete.** 149/149; `ProviderServiceTests` (save, ativo, validação, rename, ativo
  único, delete) passam; probes de rename e ativo acima. `Delete` de objeto stale continua N10.
- **TM-first.** Nenhuma mudança no `TmRepository`; testes exact/suggestion/below e probe
  `exact=Exact target=Olá.` passam. `TranslationService` só mudou depois da TM (seleção/validação).
- **Cota.** Teste novo + probe; `Client_CapsTheQueryAt500Bytes` e os testes de reset/warning/exhausted
  continuam passando.
- **Prompt.** Prefixo estável inalterado; probe `prefixEqual=True suffixDiff=True`; o novo
  `SetFixedContext` só entra no prefixo quando o `Project` relido é passado.
- **Schema/startup/UI.** `git diff 64b7852..HEAD -- AppDatabase.cs src/LiteraryTranslator src/LiteraryTranslator.Desktop`
  está vazio: o fix pass não mexeu em schema nem na UI. Startup inalterado.
- **Build.** O comando prescrito continua **exit 1** com `MSB3883 ... \\.\pipe\LOCAL\dotnet_…` no
  Core (sandbox `workspace-write`, approvals desabilitados). Compilei de novo todos os `.cs` do Core
  de HEAD com `csc.dll` + ref pack .NET 10 + `System.Text.RegularExpressions.Generator.dll`:
  **exit 0** (só os dois CS1701 de identidade de assembly de pacote). Binários de HEAD: Core
  `10:58:21`, Tests `10:58:57`; o fonte mais novo é `ProviderServiceTests.cs` `10:58:44`.
- **Testes.** `dotnet test ... --no-build` continua abortando **antes de qualquer teste** com
  `UnauthorizedAccessException` no named pipe. Runner in-process de reflexão sobre
  `tests/LiteraryTranslator.Tests/bin/Debug/net10.0/LiteraryTranslator.Tests.dll`:
  **`PASS=149 FAIL=0 SKIP=0 TOTAL=149`** (exit 0). Contagem estática: **149 `[Fact]`, 0
  `[Theory]`, 0 `Skip`**. Bate com o 149/149 local do lead.
- **Não feito.** Sem GUI; sem `dotnet build` completo (sandbox). A UI de S4-5/S4-6 continua
  inexistente; os critérios deferidos continuam julgados por contrato.

### Doc drift no HEAD

- **`README.md:54` e `README.md:91`** agora dizem **149 testes**, que confere com a execução; o
  review original citava 142 (histórico, não é drift do HEAD).
- **`STATE.md:66-68`** agora descreve "seleção MyMemory", "contexto adicional persistido" e "cota
  diária em caracteres": confere com o código para texto BMP; N14/N15 são as ressalvas.
- **`STATE.md:202-204`** registra o review original REPROVADO e o fix pass (149 testes), mas ainda
  **não** registra este re-review/veredito APROVADO; o lead precisa acrescentar a linha.
- **`STATE.md:197`** mantém "S4-4 ... 7 testes (142)" como registro histórico do commit `ba4895d`;
  o total atual (149) aparece em `:202-204`/README; não é contradição, mas pode ser lido como
  desatualizado se alguém procurar o total na linha da sub-task.
- Sem drift em `DESIGN-SYSTEM.md`: não há tela S4 nova; providers/estatísticas continuam S4-5/S4-6.
