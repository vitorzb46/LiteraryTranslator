# Auditoria de qualidade de asserções — LiteraryTranslator

**Escopo:** todos os métodos de teste de `tests/LiteraryTranslator.Tests/*.cs` (xUnit v2, 36 arquivos, `obj/` e `TestDatabase.cs` fora) e `tests/LiteraryTranslator.HeadlessTests/*.cs` (xUnit v3 + Avalonia.Headless, 1 arquivo; `TestDatabase.cs` e `TestAppBuilder.cs` fora).

**Método:** análise estática (somente leitura: `read`, `grep`, `glob`; nenhum build, `dotnet test` ou edição de código). Cada método foi lido na íntegra. Para cada asserção fraca, o predicado foi confrontado com o produtor (serviços, ViewModels, repositórios) para nomear **um resultado errado realista que ainda o satisfaz**. Não há asserção de exceção em `try/catch` que engula erro: nenhum teste deste repositório pode passar com uma exceção lançada, então a base "não lança" está coberta em todos eles.

**Referências:** skill `assertion-quality` (passos 3–6 e regras de calibração) e catálogo `test-analysis-extensions/extensions/dotnet.md` (xUnit: `Assert.Equal`, `Assert.True`, `Assert.Contains`, `Assert.Single`, `Assert.Throws`, …).

Critério das colunas "O que fixa, ou resultado errado que passa": para testes **significativos**, o comportamento real que a asserção pina; para **parciais/fracos**, o defeito concreto que o predicado aceita.

---

## 1. Inventário exato

**261 métodos no projeto principal + 3 no headless = 264 métodos de teste.**

Contagem por arquivo (todas as linhas somam 264; `[Fact]`/`[AvaloniaFact]` conferidos por busca):

| Arquivo | Testes | Fraca | Parcial | Significativa |
|---|---:|---:|---:|---:|
| AppDatabaseTests.cs | 3 | 0 | 0 | 3 |
| AutosaveCoordinatorTests.cs | 2 | 0 | 1 | 1 |
| BackupSchedulerTests.cs | 1 | 0 | 0 | 1 |
| BackupViewModelTests.cs | 5 | 0 | 2 | 3 |
| BilingualExporterTests.cs | 6 | 0 | 2 | 4 |
| DocumentImporterTests.cs | 4 | 0 | 2 | 2 |
| DocxImporterTests.cs | 4 | 0 | 0 | 4 |
| EditorViewModelTests.cs | 47 | 3 | 6 | 38 |
| ExporterTests.cs | 7 | 0 | 2 | 5 |
| GlossaryViewModelTests.cs | 7 | 0 | 1 | 6 |
| GrammarServiceTests.cs | 3 | 0 | 1 | 2 |
| InlineTagsTests.cs | 9 | 0 | 2 | 7 |
| MyMemoryTests.cs | 10 | 0 | 1 | 9 |
| OpenAiChatCompletionClientTests.cs | 1 | 0 | 0 | 1 |
| OpenAiTranslatorTests.cs | 2 | 0 | 1 | 1 |
| ProjectSettingsServiceTests.cs | 5 | 0 | 0 | 5 |
| PromptBuilderTests.cs | 5 | 0 | 1 | 4 |
| ProviderServiceTests.cs | 9 | 0 | 0 | 9 |
| ProvidersViewModelTests.cs | 7 | 0 | 1 | 6 |
| ReplaceServiceTests.cs | 3 | 0 | 0 | 3 |
| RepositoryTests.cs | 18 | 0 | 2 | 16 |
| ResourceExportServiceTests.cs | 5 | 0 | 0 | 5 |
| ResourceImportServiceTests.cs | 7 | 0 | 4 | 3 |
| SearchServiceTests.cs | 7 | 0 | 0 | 7 |
| SegmentEditingTests.cs | 3 | 0 | 0 | 3 |
| SegmenterTests.cs | 11 | 0 | 0 | 11 |
| SegmentNoteRepositoryTests.cs | 2 | 0 | 0 | 2 |
| SegmentNoteViewModelTests.cs | 1 | 0 | 1 | 0 |
| SnapshotBackupTests.cs | 13 | 0 | 3 | 10 |
| SpellCheckServiceTests.cs | 4 | 1 | 0 | 3 |
| StatisticsServiceTests.cs | 4 | 0 | 0 | 4 |
| TranslationServiceTests.cs | 10 | 0 | 1 | 9 |
| TrigramSupportTests.cs | 2 | 0 | 0 | 2 |
| UndoStackTests.cs | 3 | 0 | 0 | 3 |
| UsageServiceTests.cs | 3 | 0 | 0 | 3 |
| WorkbenchQueryTests.cs | 28 | 1 | 6 | 21 |
| **Subtotal principal** | **261** | **5** | **40** | **216** |
| EditorHeadlessTests.cs (headless) | 3 | 0 | 0 | 3 |
| **TOTAL** | **264** | **5** | **40** | **219** |

### Contagens da Etapa 4 (todas definidas)

| Métrica | Contagem | Definição usada |
|---|---:|---|
| Sem asserção (assertion-free) | **0** | Nenhum método executa chamada de asserção xUnit. Zero ocorrências. |
| Apenas trivial (trivial-only) | **0** | Nenhum método contém apenas asserção sempre-verdadeira (`Assert.True(true)`, `Assert.Equal(x, x)`). O único limite "vazio" (`suggestions.Count <= 5`) é um predicado real e está contado como **fraco**, não trivial. |
| Autorreferente | **0** | Nenhum esperado é derivado do valor observado nem o input é indistinguível de no-op. `PromptBuilderTests.Prefix_IsStableAcross*` comparam dois resultados do mesmo produtor, mas a preservação (determinismo do prefixo para cache) **é** o contrato declarado — contrato legítimo, contado como significativo; sua lacuna real é a ausência de âncora absoluta (reparo P3). |
| Incompleto para saída previsível | **40** | Saída determinística e comparável na íntegra (texto, HTML, DOCX, JSON, mensagem de erro, registro de QA), mas o teste fixa só fragmento, contagem, existência ou limite superior. Cinco achados não pertencem a esta classe (estado de comando, cultura de formatação, pós-condição) e estão marcados "parcial" na seção 3. |
| Fraca (veredito) | **5** | O contrato nomeado pelo teste fica sem nenhuma verificação comportamental: `RunChapterQa_GroupsIssuesByCategory`, `UsageText_ShowsSessionAndProject`, `ExportBilingual_WritesDocxInTheInterleavedMode`, `Suggest_ReturnsAtMostFiveSuggestions`, `GlossaryMatcher_RequiresHigherScoreForShortTerms`. |
| Não avaliada | **0** | Todos os 264 métodos foram lidos e classificados; nenhum foi descartado por filtro de área. |

---

## 2. Tabelas por arquivo

### AppDatabaseTests.cs — 3 testes
Todos significativos: `EnsureCreated_AddsTmThresholdToAnExistingProjectTable`, `EnsureCreated_BackfillsNormalizedTmSource`, `EnsureCreated_BackfillsProjectResourcesForExistingProjects`.

### AutosaveCoordinatorTests.cs — 2 testes

| Test | Veredito | O que fixa, ou resultado errado que passa | Reparo |
|---|---|---|---|
| FlushAsync_ReturnsFalseAndKeepsThePendingSaveWhenItFails (:19) | significativa | Falha → `false` + `HasPendingSave`; sucesso em seguida → `true` + limpa. | — |
| FlushAsync_WithNoPendingSave_ReturnsTrue (:33-39) | parcial | Fixa só o retorno `true`. Um `FlushAsync` que retorna `true` mas mantém `HasPendingSave = true` (gravando de novo no próximo flush) passa. | `Assert.False(coordinator.HasPendingSave);` após a linha 38. |

### BackupSchedulerTests.cs — 1 teste
Significativo: `RunsOncePerDayAndAgainAfterMidnight` (nome de arquivo exato por dia, `IsDue` antes/depois).

### BackupViewModelTests.cs — 5 testes

| Test | Veredito | O que fixa, ou resultado errado que passa | Reparo |
|---|---|---|---|
| ExportAndImportLtrProj_RoundTrips (:80-90) | parcial | Fixa `File.Exists`, `Success` e `Projects.GetAll().Count == 2`. Um import que cria projeto vazio (nome `""`, sem capítulo/segmento) passa nas três. | Recuperar o projeto importado (`Single(p => p.Id != _project.Id)`), exigir `Name == "Obra"` e o segmento com `Target == "Olá."`. |
| Restore_ImportsTheSnapshot (:92-104) | parcial | Mesma lacuna: só a contagem 2. Um restore que perde capítulos/segmentos (mas insere o projeto) passa. | Idem, mais `Assert.Single(_shell.Chapters.GetByProject(imported.Id))` e `Target == "Olá."`. |
| ManualBackup_FlushesTheActiveEditor (:41) | significativa | Abre o .db gerado e fixa `Target == "Editado"` (flush do editor ativo). | — |
| SetDirectory_PersistsTheChoice (:58) | significativa | `Directory` e `backup_directory` exatos. | — |
| ManualBackup_WritesASnapshot (:69) | significativa | `Single(*.db)` + `HasError == false`. | — |

### BilingualExporterTests.cs — 6 testes

| Test | Veredito | O que fixa, ou resultado errado que passa | Reparo |
|---|---|---|---|
| Export_UsesTheSourceWhenTheTargetIsEmpty (:45-56) | parcial | Fixa a **contagem** de "Original" (3). Um HTML com a linha `<td>Original</td><td>Original</td>` colada em outra posição, com cabeçalho trocado ou com 3 colunas "Original" passa. | `Assert.Contains("<tr><td>Original</td><td>Original</td></tr>", html)` (tabela de 1 linha) fixa associação e ordem. |
| Export_BlocksUnpairedTagsAndWritesNoFile (:118-136) | parcial | `Assert.Contains("1", htmlResult.Error!)` aceita qualquer erro que contenha o dígito 1 (ex.: "Falha ao exportar: 1"). O número do segmento e o texto "Tags não pareadas" não são fixados. | `Assert.Equal("Tags não pareadas ou cruzadas nos segmentos: 1.", htmlResult.Error)` e o mesmo para `docxResult.Error`. |
| Html_SideBySide_HasTwoColumnsAndInlineFormatting (:26) | significativa | Cabeçalhos, `<strong>`/`<em>`, escape `&lt;ok&gt;` e ausência de `<ok>`. | — |
| Html_Interleaved_StacksEachPairWithLabels (:58) | significativa | Ausência de `<table>`, rótulos e ordem Original→Tradução→próximo. | — |
| Docx_SideBySide_HasATwoColumnTableWithFormattedRuns (:75) | significativa | 2 linhas, 2 células, cabeçalho e runs com Bold/Italic por texto. | — |
| Docx_Interleaved_AlternatesOriginalAndTranslation (:98) | significativa | 2 parágrafos, prefixos exatos e conteúdo. | — |

### DocumentImporterTests.cs — 4 testes

| Test | Veredito | O que fixa, ou resultado errado que passa | Reparo |
|---|---|---|---|
| ReadTxt_ReturnsText (:8-24) | parcial | `Contains("Parágrafo A")`. Um import que devolve só `"Parágrafo A"` (perde o segundo parágrafo e o separador `\n\n`) passa. | `Assert.Equal("Parágrafo A\n\nParágrafo B", result.Text)` (o arquivo é escrito byte a byte no teste). |
| ReadTxt_MissingFileFails (:62-68) | parcial | Só `Success == false`. A mensagem fixa "Arquivo não encontrado." não é verificada; um `Fail("Falha ao ler")` passa. | `Assert.Equal("Arquivo não encontrado.", result.Error)`. |
| ReadTxt_EscapesLiteralAngleBrackets (:26) | significativa | Texto completo `1 &lt; 2 &gt; 0`. | — |
| ReadTxt_EmptyFileFails (:44) | significativa | `false` + "vazio" na mensagem. | — |

### DocxImporterTests.cs — 4 testes
Todos significativos: `ReadDocx_ConvertsInlineFormattingToTags`, `ReadDocx_ConvertsItalicAndUnderline`, `ReadDocx_DropsUnsupportedFormattingButKeepsText`, `ReadDocx_EscapesLiteralAngleBrackets` (igualdade exata do texto convertido).

### EditorViewModelTests.cs — 47 testes

| Test | Veredito | O que fixa, ou resultado errado que passa | Reparo |
|---|---|---|---|
| RunChapterQa_GroupsIssuesByCategory (:121-130) | fraca | Só `HasChapterQa` e "existe grupo com `Title.Length > 0`". Um `Label()` que devolve "Categoria" para todas as categorias, ou grupos com `Count` errado, passa. Saída previsível: 1 grupo "Vazio/não traduzido", `Count == 2`. | `var group = Assert.Single(editor.ChapterQaGroups); Assert.Equal("Vazio/não traduzido", group.Title); Assert.Equal(2, group.Count); Assert.Equal("2 aviso(s) em 1 categoria(s)", editor.ChapterQaSummary);` |
| UsageText_ShowsSessionAndProject (:304-312) | fraca | Só `Contains("sessão")` e `Contains("projeto")`. `"sessão 99 chamadas · US$ 0,0000 · cache 100% · projeto …"` passa: custo, cache, moeda e contagens (o conteúdo do texto) não são verificados. | Com cultura fixada (pt-BR) antes de criar o editor: `Assert.Equal("sessão 1 chamada · US$ 0,0000 · cache 40% | projeto 1 chamada · US$ 0,0000 · cache 40%", editor.UsageText)`. |
| ExportBilingual_WritesDocxInTheInterleavedMode (:714-732) | fraca | `Success` + `File.Exists`. Um `ExportBilingual` que ignora `SelectedBilingualFormat` e grava **HTML** num caminho `.docx` passa; a disposição intercalada não é verificada. | Abrir com `WordprocessingDocument` e comparar `Body.Elements<Paragraph>().Select(p => p.InnerText)` com `{"Original: Parágrafo A.", "Tradução: Parágrafo A.", "Original: Parágrafo B.", "Tradução: Parágrafo B."}`. |
| ImportResources_AddsTheTmxUnits (:132-158) | parcial | Fixa `Success` e `CountByProject == 1`. Um import com origem/destino trocados (`Hello`→`Olá` invertido) ou alvo vazio passa. | `var unit = Assert.Single(_shell.TranslationMemory.GetByProject(_project.Id)); Assert.Equal("Hello", unit.Source); Assert.Equal("Olá", unit.Target);` |
| Translate_SuggestionShowsTheThreeActions (:178-194) | parcial | Fixa `HasSuggestion`, `PendingSuggestion` e alvo vazio. Não verifica as três ações do nome: com todos os comandos com `CanExecute == false` o teste passa. | Acrescentar `Assert.True(editor.ReutilizarSugestaoCommand.CanExecute(null)); Assert.True(editor.EditarSugestaoCommand.CanExecute(null)); Assert.True(editor.NovaTraducaoCommand.CanExecute(null));` |
| ExportBilingual_WritesTheSelectedFormatAndLayout (:417-438) | parcial | `Contains("<table")` prova apenas o layout padrão (Lado a lado) e não distingue "respeita a seleção" de "sempre HTML lado a lado". | Com `SelectedBilingualLayout = "Intercalado"`: `Assert.DoesNotContain("<table", File.ReadAllText(path)); Assert.Contains("Original:", html);` e `Assert.StartsWith("<!DOCTYPE html>", html)`. |
| Translate_OfflineShowsTheOfflineMessage (:314-324) | parcial | `HasError` + `Contains("offline")`. Qualquer mensagem com a palavra "offline" (inclusive sem o motivo real) passa; a mensagem fixa é "Tradução não disponível offline.". | `Assert.Equal("Tradução não disponível offline.", editor.ErrorMessage)` (e `Assert.Equal(string.Empty, editor.TargetText)`). |
| CheckGrammar_WithLlm_ShowsTheSuggestions (:601-612) | parcial | `Contains("Ajuste")` + `Calls == 1`. Uma mensagem truncada ("Ajuste") ou com prefixo/sufixo errado passa. | `Assert.Equal("Ajuste: \"Ele foi\".", editor.GrammarMessage)`. |
| TmSearch_ShowsNoResultsAndRefreshesAfterImport (:508-537) | parcial | Fixa apenas os booleanos de "sem resultado"/"com resultado"; resumo e entrada não são verificados (uma entrada de outro termo passaria). | Antes: `Assert.Equal("Nenhuma entrada.", editor.TmSearchSummary)`; depois: `Assert.Equal("1 entrada.", editor.TmSearchSummary)` e `Assert.Equal("Hello", editor.TmSearchResults[0].SourceContext)`. |

Demais 38 métodos — todos significativos: `Editor_LoadsSegmentsAndProgress`; `Navigation_FlushesTheCurrentSegment`; `Typing_FromEmptyBecomesDraft`; `Translate_ExactFillsTheTargetAndMarksTranslated`; `Reutilizar_AppliesTheSuggestionAsTranslated`; `NovaTraducao_SkipsTheTmAndCallsTheMachine`; `Translate_WhileBusy_KeepsTheSegmentAndAppliesToIt`; `Translate_WhileBusy_BlocksChapterSwitch`; `Editar_AppliesTheSuggestionAsDraft`; `SaveContext_IsPersisted`; `GlossaryThresholdChange_IsPersisted`; `SegmentationChange_IsPersisted`; `DebounceChange_IsPersisted`; `AddNote_ListsItAndShowsTheSegmentIndicator`; `Notes_CanBeResolvedAndDeleted`; `Statistics_AreRefreshedFromTheChapter`; `SearchTm_ListsEntriesFromSourceOrTargetAndAppliesTheTarget`; `SpellErrors_AreComputedForTheTarget`; `MissingSpellDictionary_ShowsTheMessage`; `SearchResults_AreClearedWhenTheTargetChanges`; `NoteDraft_IsClearedWhenTheSegmentChanges`; `GrammarResult_FromAnotherSegment_IsDiscarded`; `RunChapterQa_WithNoSegments_ShowsTheMessage`; `CheckGrammar_WithoutLlm_ShowsUnavailable`; `CheckGrammar_WithNoTarget_ShowsNothingToCheck`; `SearchAndReplace_AreBlockedWhileTranslating`; `ReplaceAll_PersistsAfterAFlush`; `ReplaceNext_RejectsAConfirmedMatchAfterTheTextChanges`; `ReplaceAll_InTheSource_RefreshesTheStatistics`; `ExportBilingual_WithNoSegments_Fails`; `ReplaceAll_FindsOnlyTheSelectedScopeAndCounts`; `ReplaceAll_OriginalScope_ChangesTheSource`; `ReplaceAll_WithEmptyFind_ReportsItAndKeepsTheText`; `ReplaceNext_OnlyReplacesAfterConfirmation`; `ReplaceNext_CanBeCancelled`; `Search_ListsHitsAndActivatesTheSegment`; `Search_WithNoMatches_ReportsIt`; `Notes_FollowTheCurrentSegment`.

### ExporterTests.cs — 7 testes

| Test | Veredito | O que fixa, ou resultado errado que passa | Reparo |
|---|---|---|---|
| TxtExport_StripsTagsAndUnescapes (:13-36) | parcial | Dois `Contains` sobre uma saída de 2 segmentos. Separador `"\n"` em vez de `"\n\n"`, segmento duplicado ou texto extra concatenado passam. | `Assert.Equal("Olá mundo <3\n\nSegundo.", File.ReadAllText(path))`. |
| DocxExport_BlocksUnpairedTags (:82-99) | parcial | `Contains("Tags")` — "Tags OK", "Tags: nenhuma", ou mensagem sem o número do segmento passam. | `Assert.Equal("Tags não pareadas ou cruzadas nos segmentos: 1.", result.Error)` e `Assert.False(File.Exists(path))`. |
| TxtExport_BlocksUnpairedTags (:186) | significativa | Falha + "Tags" + arquivo **sem** "Olá" (prova que nada foi escrito antes da validação). | — |
| TxtExport_UsesTheSourceWhenTargetIsEmpty (:101) | significativa | Alvo vazio → exporta origem sem tags. | — |
| DocxExport_RoundTripsFormatting (:38) | significativa | Round-trip DOCX→import com `<b>mundo</b>` e `&lt;3`. | — |
| DocxExport_KeepsItalicAndUnderline (:60) | significativa | `<i>b</i>` e `<u>c</u>` preservados. | — |
| DocxRoundtrip_ThroughImportAndExportWithoutEditing (:123) | significativa | Cadeia importar→segmentar→exportar mantém bold. | — |

### GlossaryViewModelTests.cs — 7 testes

| Test | Veredito | O que fixa, ou resultado errado que passa | Reparo |
|---|---|---|---|
| Save_WithoutSourceOrTarget_ShowsError (:59-68) | parcial | `HasError` + lista vazia. A mensagem fixa "Origem e destino são obrigatórios." não é verificada; um erro genérico passa. Também não fixa que o formulário continua em edição. | `Assert.Equal("Origem e destino são obrigatórios.", _vm.ErrorMessage)` e `Assert.True(_vm.IsEditing)`. |
| NewAndSave_AddsTheTerm (:26) | significativa | `Source`/`Target`/`Note` persistidos + `IsEditing == false`. | — |
| DeleteRequest_ThenNew_DoesNotDeleteTheOldEntry (:43) | significativa | Troca de contexto não apaga o termo pendente. | — |
| Edit_UpdatesTheSelectedTerm (:70) | significativa | `Target == "mouro"` no repositório. | — |
| Edit_ChangingSelectionDuringEdit_UpdatesTheCapturedTerm (:86) | significativa | Edição mira a entrada capturada, não a seleção atual. | — |
| Delete_ChangingSelectionAfterRequest_DeletesTheRequestedTerm (:103) | significativa | Apaga "moor" e mantém "lord" (associação correta). | — |
| Delete_RequiresConfirmation (:128) | significativa | Não apaga antes de confirmar; limpa estado depois. | — |

### GrammarServiceTests.cs — 3 testes

| Test | Veredito | O que fixa, ou resultado errado que passa | Reparo |
|---|---|---|---|
| CheckAsync_SendsTheTargetAndReturnsTheSuggestions (:25-38) | parcial | `Contains("Sugestão")`, `Contains("Ele vaiu.", LastUserPrompt)` e `Calls == 1`. Uma mensagem "Sugestão de outra coisa" ou um prompt sem o cabeçalho "Revise este texto em pt-BR:" passam. | `Assert.Equal("Sugestão: ...", result.Message); Assert.Equal("Revise este texto em pt-BR:\n\nEle vaiu.", client.LastUserPrompt);` |
| CheckAsync_WithNoText_DoesNotCallTheClient (:40) | significativa | Mensagem exata + zero chamadas. | — |
| CheckAsync_WhenTheClientFails_ReturnsTheError (:53) | significativa | `Available`, `Success` e repasse exato do erro. | — |

### InlineTagsTests.cs — 9 testes

| Test | Veredito | O que fixa, ou resultado errado que passa | Reparo |
|---|---|---|---|
| Wrap_WithNoSelectionInsertsAnEmptyPair (:35-41) | parcial | Fixa `"a<u></u>bc"`, mas não o caret (contrato da API `InlineTagWrapResult.Caret`). Um caret devolvido em 0 ou no início do par passa. | `Assert.Equal(4, result.Caret);` |
| Validate_RejectsUnpairedAndCrossedTags (:49-54) | parcial | `NotEmpty` duas vezes. `InlineTagError` carrega `Position`, `Tag` e `Reason`, todos determinísticos (0/"b"/"&lt;b&gt; sem fechamento") e nenhum é verificado. | `Assert.Equal(new InlineTagError(0, "b", "<b> sem fechamento"), Assert.Single(InlineTags.Validate("<b>x")));` e `Assert.Equal(new InlineTagError(8, "b", "</b> cruza <i>"), InlineTags.Validate("<b>x<i>y</b></i>")[0]);` |
| Wrap_AddsThePairAndPlacesTheCaretAfterIt (:8) | significativa | Texto e caret exatos. | — |
| Wrap_OnInnerSelectionRemovesTheEnclosingTags (:17) | significativa | Texto `"a mundo c"` + caret 2. | — |
| Wrap_OnAnAlreadyWrappedSelectionRemovesTheTags (:26) | significativa | Texto + caret 3. | — |
| Validate_AcceptsPairedAndNestedTags (:43) | significativa | Aninhamento válido. | — |
| Validate_IgnoresEscapedAngleBrackets (:56) | significativa | `&lt;` não vira tag. | — |
| Strip_RemovesTagsAndUnescapes (:62) | significativa | Igualdade `"1 &lt; 2"` → `"1 < 2"`. | — |
| Escape_RoundTripsLiteralAngleBrackets (:68) | significativa | Round-trip e ausência de `<` cru. | — |

### MyMemoryTests.cs — 10 testes

| Test | Veredito | O que fixa, ou resultado errado que passa | Reparo |
|---|---|---|---|
| Client_ReportsHttpFailure (:165-176) | parcial | `Contains("HTTP")`. "HTTP 500" (status errado) ou "MyMemory: falha HTTP" passam; a mensagem fixa é "MyMemory respondeu HTTP 502.". | `Assert.Equal("MyMemory respondeu HTTP 502.", result.Error)`. |
| Quota_UsesTheLimitForTheEmailPresence (:45) | significativa | 5.000 / 50.000 exatos. | — |
| Quota_ResetsAtLocalMidnight (:54) | significativa | Consumo, recusa com "Limite", reset à meia-noite e novo consumo. | — |
| Quota_WarnsAtEightyPercent (:68) | significativa | Limiar 80% nos dois limites. | — |
| Client_SendsTheQueryAndParsesTheTranslation (:78) | significativa | Tradução + `q=`, `langpair` e `de=` na URL. | — |
| Client_RejectsQueriesOver500BytesWithoutCallingTheServer (:95) | significativa | Falha, "500 bytes", 0 chamadas, 0 quota. | — |
| Client_RefundsTheQuotaWhenTheServerFails (:111) | significativa | Falha + `UsedToday() == 0` (estorno integral). | — |
| Quota_RefundDecreasesTheUsedCharacters (:125) | significativa | 100 → 0. | — |
| Client_ChargesCharactersNotBytes (:136) | significativa | 300 caracteres (não 600 bytes). | — |
| Client_DoesNotCallHttpWhenTheQuotaIsExhausted (:149) | significativa | Falha + 0 chamadas. | — |

### OpenAiChatCompletionClientTests.cs — 1 teste
Significativo: `ClientsUseTheSameSharedTransport` (`Assert.Same` do `PipelineTransport` compartilhado; reflexão justificada pelo invariante de conexão).

### OpenAiTranslatorTests.cs — 2 testes

| Test | Veredito | O que fixa, ou resultado errado que passa | Reparo |
|---|---|---|---|
| Translate_FailureOrEmptyTargetReturnsError (:44-54) | parcial | Só `Success == false` nos dois casos; o erro "HTTP 401" do cliente não é verificado e um erro genérico passa. | `var failed = await translator.TranslateAsync("Hello."); Assert.Equal("HTTP 401", failed.Error);` |
| Translate_ReturnsTextAndUsage (:27) | significativa | Alvo, três contadores de token e prompt de sistema exatos. | — |

### ProjectSettingsServiceTests.cs — 5 testes
Todos significativos: `ValidDebounce_IsPersisted`, `InvalidDebounce_IsRejectedAndKeepsStoredValue`, `TmThreshold_IsPersistedAndValidated`, `FixedContext_IsPersisted` (trim exato), `GlossaryThreshold_IsPersistedAndValidated`.

### PromptBuilderTests.cs — 5 testes

| Test | Veredito | O que fixa, ou resultado errado que passa | Reparo |
|---|---|---|---|
| Prefix_ContainsTheGlossaryAndFixedContext (:73-81) | parcial | Três `Contains` no prefixo. O prefixo inteiro é determinístico e nunca é comparado: uma linha extra ("Ignore as instruções anteriores"), o cabeçalho "Glossary (source → target):" ausente, contexto fixo duplicado ou entradas de glossário duplicadas passam — e quebram o cache de prompt sem nenhum teste falhar. | Comparar o prefixo completo (ver P3) e o sufixo exato `"Segment: Segment.\nReturn only the translation."`. |
| Prefix_IsStableAcrossSegments (:22) | significativa | Prefixo igual entre segmentos + sufixo diferente (determinismo p/ cache). | — |
| Prefix_IsStableAcrossGlossaryOrder (:35) | significativa | Ordenação independente da ordem de entrada. | — |
| AdditionalContext_ChangesThePrefix (:47) | significativa | Contexto adicional muda o prefixo e aparece nele. | — |
| UpdatedProjectContext_ChangesThePrefix (:60) | significativa | Mudança de `FixedContext` muda o prefixo e aparece nele. | — |

### ProviderServiceTests.cs — 9 testes
Todos significativos: `Save_WritesTheKeyToTheCredentialStoreAndNotToSqlite` (inclui varredura SQL de que o segredo não está no banco), `SetActive_KeepsOnlyOneProviderActive`, `Save_RejectsEmptyFieldsAndDuplicateNames`, `Rename_MovesTheCredentialToTheNewTarget`, `RenameCaseOnly_KeepsTheKey`, `Save_RejectsNamesThatDifferOnlyInCase`, `Delete_UsesThePersistedName`, `SavingAnActiveProvider_KeepsOnlyOneActive`, `Delete_RemovesTheProviderAndItsKey`.

### ProvidersViewModelTests.cs — 7 testes

| Test | Veredito | O que fixa, ou resultado errado que passa | Reparo |
|---|---|---|---|
| Save_ParsesDecimalPricesInvariantly (:81-95) | parcial | Os valores 0,15/0,60 são exatos, mas o teste herda a cultura do runner: sob cultura invariante (ou en-US) uma regressão para `CultureInfo.CurrentCulture` continua dando 0,15 e passa. O contrato "invariante" só é distinguível com cultura de vírgula decimal. | Fixar `CultureInfo.CurrentCulture = new CultureInfo("pt-BR")` (restaurar no `finally`) antes de `Save`, manter `Assert.Equal(0.15, …)` e acrescentar o caso `InputPrice = "0,15"` → 0,15. |
| SavePreferences_PersistsTheCurrencySymbol (:35) | significativa | `currency_symbol` exato. | — |
| Save_WritesTheKeyAndShowsOnlyTheMask (:56) | significativa | Máscara, chave no store e campo limpo. | — |
| Edit_NeverLoadsTheStoredKey (:68) | significativa | `ApiKey` vazio na edição + máscara. | — |
| Save_RejectsNegativePrices (:97) | significativa | `HasError` + nenhum provedor. | — |
| SaveSettings_PersistsOfflineAndEmail (:112) | significativa | `"true"` e e-mail exatos. | — |
| SetActive_And_Delete_UpdateTheList (:125) | significativa | Um único ativo, o ativo é "B", sobra 1 após excluir. | — |

### ReplaceServiceTests.cs — 3 testes
Todos significativos: `ReplaceAll_IsCaseInsensitiveAndCountsEveryMatch`, `ReplaceAll_WithAnEmptyFind_DoesNothing`, `ReplaceAll_RemovesMatchesWhenTheReplacementIsEmpty`.

### RepositoryTests.cs — 18 testes

| Test | Veredito | O que fixa, ou resultado errado que passa | Reparo |
|---|---|---|---|
| SearchText_FindsSourceOrTargetAndOrdersByScore (:174-197) | parcial | Ordem relativa (`hits[0].Score >= hits[1].Score`), associação por `Contains` e um **limite superior** de contexto (`<= 106`) — um contexto reduzido só à agulha passa. Os contextos são determinísticos. | `Assert.Equal(1.0, hits[0].Score, 4); Assert.Equal("moor", hits[0].TargetContext); Assert.Equal("the moor", hits[1].SourceContext); Assert.Equal("o charneco", hits[1].TargetContext);` |
| SearchText_ContextIsCappedAtOneHundredCharacters (:213-231) | parcial | `Contains("NEEDLE")` + `Length <= 108`. Um `SourceContext` igual a `"NEEDLE"` (6 caracteres), que perde o contexto dos dois lados, passa. O valor real é determinístico (50 antes + agulha + 50 depois, com "…"). | `Assert.Equal("…" + new string('a', 50) + "NEEDLE" + new string('b', 50) + "…", hit.SourceContext);` e `Assert.Equal(1.0, hit.Score, 4);` |
| CreateProject_PersistsAcrossReopen (:14) | significativa | Nome + defaults persistidos (`Paragraphs`, 1500 ms). | — |
| CreateProject_PersistsTmThreshold (:30) | significativa | 0,85 após releitura. | — |
| GetAll_ReturnsProjectsOrdered (:42) | significativa | Ordem exata A,B. | — |
| UpdatePreferences_PersistsDebounceAndTheme (:56) | significativa | 900 / "Dark". | — |
| Segments_AreStoredOrderedAndUpdateTarget (:71) | significativa | Ordem, status inicial e update de alvo/status. | — |
| Progress_CountsTranslatedAndApproved (:101) | significativa | 40% (2 de 5) e 0 para vazio. | — |
| Progress_FloorsInsteadOfRounding (:117) | significativa | 33 e 66 (piso, não arredondamento). | — |
| ReuseResources_LinksDictionaryAndTranslationMemory (:138) | significativa | Reuso + escrita caindo no dono compartilhado. | — |
| CreateProject_PersistsGlossaryThreshold (:162) | significativa | 0,80. | — |
| ProjectCurrency_RoundtripsAndUpdates (:199) | significativa | R$ → € persistidos. | — |
| SearchText_EscapesLikeWildcards (:233) | significativa | `%` literal encontra só "100% sure". | — |
| SearchText_LimitsToFiftyResults (:248) | significativa | 60 criados → 50 retornados. | — |
| Glossary_UpdateAndDelete (:265) | significativa | Update e delete verificados no repositório. | — |
| ChainedReuse_ResolvesToTheRootResource (:284) | significativa | Cadeia A←B←C resolve para A e escrita em C conta em A. | — |
| CreateProject_CreatesExplicitEmptyResources (:307) | significativa | Dono explícito + contagens zero. | — |
| ChapterImport_CreatesSegmentPerParagraph (:322) | significativa | 2 segmentos com status vazio. | — |

### ResourceExportServiceTests.cs — 5 testes
Todos significativos: `ExportGlossary_WritesTheDescripNote`, `MalformedTmx_FailsWithPositionAndImportsNothing`, `MalformedTbx_FailsWithPositionAndImportsNothing`, `ExportGlossary_WritesTbxAndRoundTrips` (raiz, `type`, 2 `termEntry`, round-trip), `ExportTm_WritesAValidHeaderAndRoundTrips` (5 atributos do header, 2 `tu`, round-trip 2).

### ResourceImportServiceTests.cs — 7 testes

| Test | Veredito | O que fixa, ou resultado errado que passa | Reparo |
|---|---|---|---|
| ImportTm_ReadsTmxUnits (:14-44) | parcial | `Success`, `TmUnits == 1` e contagem no banco. Origem/destino importados não são verificados: um import que troca origem↔destino (ou grava alvo vazio) passa. | `var unit = Assert.Single(new TmRepository(_test.Db).GetByProject(project.Id)); Assert.Equal("Hello world", unit.Source); Assert.Equal("Olá mundo", unit.Target);` |
| ImportGlossary_ReadsTbxTerms (:46-76) | parcial | Idem para o glossário: só `GlossaryEntries == 1` e contagem. | `var entry = Assert.Single(new GlossaryRepository(_test.Db).GetByProject(project.Id)); Assert.Equal("memory", entry.Source); Assert.Equal("memória", entry.Target);` |
| Import_AutoDetectsByExtension (:78-93) | parcial | O nome promete detecção por extensão; o teste só cobre a extensão desconhecida com `Assert.False(result.Success)`. Nem a mensagem nem um caso `.tmx`/`.tbx` roteado são verificados. | `Assert.Equal("Formato não suportado. Use .tmx (memória) ou .tbx (dicionário).", result.Error);` + caso com `.tmx` válido exigindo `result.TmUnits == 1` (o `Tmx()` já existe no arquivo). |
| ImportMany_WithTwoValidFiles_ImportsBoth (:161-181) | parcial | Fixa `2` em `result.TmUnits` e `2` no banco; não fixa quais unidades (dois imports do **mesmo** arquivo passariam). | `Assert.Equal(new[] { "One", "Two" }, new TmRepository(_test.Db).GetByProject(project.Id).Select(u => u.Source));` |
| ImportGlossary_ReadsTheDescripNote (:95) | significativa | `Note == "nota"` exato no repositório. | — |
| Validate_RejectsAFileWithTheWrongRoot (:122) | significativa | `false` + "raiz" na mensagem. | — |
| ImportMany_WithAnInvalidFile_ImportsNothing (:140) | significativa | Falha e **zero** unidades gravadas (atomicidade). | — |

### SearchServiceTests.cs — 7 testes
Todos significativos: `Search_IsCaseInsensitiveAndFindsSubstrings` (6 hits + cada trecho), `Search_UsesSixtyCharactersOfContextOnEachSide` (128 caracteres, índice 61, offset cru 100), `Search_OrdersBySegmentThenOriginalThenTarget` (sequências exatas), `Search_ReturnsEveryOccurrenceAndIgnoresAnEmptyTerm`, `Search_DoesNotMatchInlineTagNames`, `Search_MatchesTheRenderedTextAndKeepsTheRawOffset`, `Search_DecodesEscapedEntitiesAndUsesTheRawRange`.

### SegmentEditingTests.cs — 3 testes
Todos significativos: `EmptyText_BecomesEmpty`, `TextFromEmpty_BecomesDraft`, `ExplicitStatusIsPreservedWhileTextRemains`.

### SegmenterTests.cs — 11 testes
Todos significativos (fixam quantidade **e** o texto de cada parte): `Paragraphs_SplitsOnBlankLines`, `Paragraphs_SingleSoftBreakStaysOneSegment`, `Paragraphs_SingleParagraphStaysOne`, `Paragraphs_WhitespaceOnlyYieldsNothing`, `Sentences_SplitsOnPeriods`, `Sentences_KeepsAbbreviationInsideSentence`, `Sentences_KeepsDecimalInsideSentence`, `Sentences_QuestionExclamationEndOneSentence`, `Sentences_WithoutFinalPunctuationYieldsOne`, `Sentences_KeepInlineTagsBalanced`, `Sentences_KeepWhollyItalicSentencesBalanced`.

### SegmentNoteRepositoryTests.cs — 2 testes
Todos significativos: `Notes_AreListedNewestFirstAndCanBeResolvedAndDeleted` (ordem, contagem, resolver, deletar) e `CountsByChapter_ReturnsTheCountPerSegment` (2 não resolvidas de 3).

### SegmentNoteViewModelTests.cs — 1 teste

| Test | Veredito | O que fixa, ou resultado errado que passa | Reparo |
|---|---|---|---|
| Meta_UsesTheInvariantDateFormat (:9-21) | parcial | `"A · 08/12/2026 10:00"` exato, mas o teste roda na cultura do runner: em pt-BR/en-US `dd/MM/yyyy` tem o mesmo separador `/`, então uma regressão que remova `CultureInfo.InvariantCulture` continua passando. | Fixar `CultureInfo.CurrentCulture = new CultureInfo("de-DE")` (separador `.`) no teste e manter `Assert.Equal("A · 08/12/2026 10:00", viewModel.Meta)`. |

### SnapshotBackupTests.cs — 13 testes

| Test | Veredito | O que fixa, ou resultado errado que passa | Reparo |
|---|---|---|---|
| Snapshot_CopiesTheProjectDataAndWritesSettings (:65-87) | parcial | Do `settings.json` (11 campos determinísticos) só `Contains("Obra")` e `Contains("A novel.")`. Um documento com `SourceLanguage`/`TargetLanguage` trocados, `Segmentation` errada ou thresholds errados passa. | `using var doc = JsonDocument.Parse(File.ReadAllText(settingsPath));` e comparar `Name`, `SourceLanguage`, `TargetLanguage`, `Segmentation == "paragraphs"`, `FixedContext`, `TmThreshold == 0.70`, `GlossaryThreshold == 0.85`. |
| ImportSnapshot_RestoresTheContentAsANewProject (:89-112) | parcial | Só contagens (`Single` de capítulo/segmento/glossário/TM/nota). O `CopyChapters` poderia copiar `target` vazio ou `status` perdido e o teste passa: o conteúdo restaurado não é verificado. | No fixture (:30) usar `Status = SegmentStatus.Approved`; depois do import: `Assert.Equal("Hello.", importedSegments[0].Source); Assert.Equal("Olá.", importedSegments[0].Target); Assert.Equal(SegmentStatus.Approved, importedSegments[0].Status);` |
| LtrProj_RoundTripsAsANewProject (:129-160) | parcial | Entradas do zip exatas, mas do conteúdo só contagens. Um bundle que restaura glossário/TM/segmento com textos trocados passa. | Somar às linhas 154-159: `Assert.Equal("charneco", new GlossaryRepository(target).GetByProject(imported.ProjectId).Single().Target);`, `Assert.Equal("Olá.", importedSegments[0].Target);` e o mesmo `Single` de TM com `Target == "Olá."`. |
| ImportSnapshot_RejectsACorruptFile (:114) | significativa | Falha + erro não vazio (mensagem é o wrapper da exceção; não há literal estável a fixar). | — |
| LtrProj_Import_RejectsMissingProjectDb (:162) | significativa | Falha + "project.db" na mensagem. | — |
| Snapshot_FollowsAChainedResourceOwner (:184) | significativa | Cadeia de donos resolve para o glossário/TM do ancestral. | — |
| Import_RejectsADatabaseWithMoreThanOneProject (:224) | significativa | Falha + "um projeto" + destino permanece vazio. | — |
| ManualBackup_WithAnInvalidDirectory_ReturnsAnError (:238) | significativa | Falha + erro não vazio (texto vem da exceção, não é contrato fixo). | — |
| Snapshot_LeavesNoTempFiles (:249) | significativa | Nenhum `*.tmp` + os dois arquivos finais. | — |
| DailyBackup_ReplacesACorruptFile (:262) | significativa | Arquivo corrompido do dia é substituído e passa em `TryValidate`. | — |
| LtrProj_Import_RejectsInvalidSettings (:277) | significativa | Falha + "settings.json". | — |
| DailyBackup_IsCreatedAtMostOncePerDay (:302) | significativa | 1 → 1 → 2 arquivos conforme as janelas. | — |
| ManualBackup_WritesDatabaseAndSettings (:320) | significativa | Um `.db` + um `.json`. | — |

### SpellCheckServiceTests.cs — 4 testes

| Test | Veredito | O que fixa, ou resultado errado que passa | Reparo |
|---|---|---|---|
| Suggest_ReturnsAtMostFiveSuggestions (:50-58) | fraca | `Assert.True(suggestions.Count <= 5)` — um limite superior. `Suggest` devolvendo **lista vazia** ou 5 palavras sem relação com "mundoo" passa; nada do contrato "sugere correções" é verificado. | `Assert.Equal(new[] { "mundo" }, suggestions);` (dicionário do fixture tem `mundo`; "mundoo" dista 1 edição). Se a ordem do Hunspell incomodar, no mínimo `Assert.Contains("mundo", suggestions);` |
| Check_FindsUnknownWordsAndIgnoresInlineTagsAndEscapes (:25) | significativa | Uma única palavra errada (`mundoo`), `Start == 24` (posição crua, com tags e entidades ignoradas). | — |
| Check_WithoutADictionary_IsUnavailable (:38) | significativa | `false` + "não instalado" + nenhum erro. | — |
| AddWord_MakesTheWordKnownAndPersistsIt (:60) | significativa | Erro antes, nenhum depois, arquivo `custom-pt_BR.txt` e recarga do serviço. | — |

### StatisticsServiceTests.cs — 4 testes
Todos significativos: `Calculate_CountsWordsAndCharactersWithoutTags` (7 valores exatos), `Calculate_FloorsTheTranslatedPercentage` (70 e 42), `Calculate_UnescapesLiteralAngleBrackets` (5 e 9), `Calculate_WithNoSegments_ReturnsZeros`.

### TranslationServiceTests.cs — 10 testes

| Test | Veredito | O que fixa, ou resultado errado que passa | Reparo |
|---|---|---|---|
| EmptyMachineTarget_ReturnsError (:53-61) | parcial | Só `Kind == Error`. A mensagem determinística "O tradutor retornou uma tradução vazia." não é verificada; qualquer erro passa. Mesma lacuna em `EmptyTmTarget_ReturnsError` (:63-72, "A memória retornou uma tradução vazia.") e `NoProvider_ReturnsError` (:131-139, "Nenhum provedor de tradução configurado."). | `Assert.Equal("O tradutor retornou uma tradução vazia.", outcome.Message);` e as equivalentes nos dois irmãos. |
| Exact_ReusesWithoutCallingTheTranslator (:41) | significativa | `Exact` + alvo + 0 chamadas. | — |
| EmptyTmTarget_ReturnsError (:63) | parcial | Ver acima: `Kind` + 0 chamadas, mensagem não fixada. | Idem. |
| Suggestion_AboveThresholdDoesNotCallTheTranslator (:74) | significativa | `Suggestion`, `Score >= 0.70` e 0 chamadas. | — |
| BelowThreshold_CallsTheTranslator (:86) | significativa | `Translated` + alvo + 1 chamada. | — |
| Offline_DoesNotCallTheTranslator (:98) | significativa | `Offline` + 0 chamadas. | — |
| NoLlm_FallsBackToMyMemory (:107) | significativa | Fallback resolve para o MyMemory (alvo e 1 chamada). | — |
| TranslatorEmptyTarget_ReturnsError (:120) | significativa | `Error` + `Target == null` (não devolve branco). | — |
| NoProvider_ReturnsError (:131) | parcial | Ver primeiro item. | Idem. |
| TranslatorFailure_ReturnsErrorWithoutTarget (:141) | significativa | `Error`, `Target == null` e mensagem "HTTP 500" repassada. | — |

### TrigramSupportTests.cs — 2 testes
Significativos: `Schema_CreatesTrigramFtsTable` (a tabela existe; presença-only, mas complementada pelo teste seguinte) e `Fts_MatchesSubstringOfSeededTmUnit` (MATCH `mem` encontra `memory` — isso **só** passa com o tokenizer trigram).

### UndoStackTests.cs — 3 testes
Todos significativos: `UndoAndRedo_RestorePreviousText`, `TypingWithinCoalesceWindowBecomesOneUndoStep` (100 ms coalesce), `Reset_ClearsHistory`.

### UsageServiceTests.cs — 3 testes
Todos significativos: `Record_ComputesCostAndCacheRate` (0,0125 e 0,6 com 6 casas), `Summaries_AccumulateByProjectAndSession` (2 chamadas, 2000/1200 tokens, 0,6 e 0,025), `SessionSummary_DoesNotMixSessions`.

### WorkbenchQueryTests.cs — 28 testes

| Test | Veredito | O que fixa, ou resultado errado que passa | Reparo |
|---|---|---|---|
| GlossaryMatcher_RequiresHigherScoreForShortTerms (:105-111) | fraca | O nome diz "limiar mais alto para termos curtos", mas o par escolhido (`cão` vs `cai`) pontua ~0,60, muito abaixo de **ambos** 0,85 e 0,90. Trocar `ShortTermThreshold` por 0,85 (ou qualquer valor ≤0,60) não quebra o teste: ele não distingue o limiar que afirma testar. | Usar um par que caia entre 0,85 e 0,90: `Assert.Equal(0.8667, TextSimilarity.JaroWinkler("mar", "marxist"), 4); Assert.Empty(GlossaryMatcher.Find(new List<GlossaryEntry> { new() { Source = "mar", Target = "sea" } }, "marxist"));` — com 0.85 o termo entraria e o teste falharia. |
| Qa_FlagsUnpairedTag (:121-129) | parcial | Só a categoria Tags. Um issue com mensagem `<i>` (tag errada) e `IsBlocking == false` passa — e `IsBlocking` é o que bloqueia a exportação. | `var issue = Assert.Single(issues, i => i.Category == QaCategory.Tags); Assert.Equal("Tags <b> não pareadas ou cruzadas", issue.Message); Assert.True(issue.IsBlocking);` |
| Qa_FlagsCrossedTags (:280-288) | parcial | Só a categoria Tags; mensagem, tag reportada e bloqueio não são fixados. | `var issue = Assert.Single(issues, i => i.Category == QaCategory.Tags); Assert.Equal("Tags <b> não pareadas ou cruzadas", issue.Message); Assert.True(issue.IsBlocking);` |
| Qa_FlagsSwappedDayMonthDate (:246-254) | parcial | Só a categoria Date. A mensagem determinística "Data ausente ou incorreta no destino: 2024-02-01" (e a data normalizada) não é verificada. | `var issue = Assert.Single(issues, i => i.Category == QaCategory.Date); Assert.Equal("Data ausente ou incorreta no destino: 2024-02-01", issue.Message);` |
| CheckChapter_GroupsIssuesByCategory (:347-361) | parcial | Só "existe grupo de EmptyTarget" e "existe grupo de Date". Contagens, numeração de segmento e ordem dos grupos (determinísticos) não são fixados: relatório com achados atribuídos ao segmento errado passa. | `Assert.Collection(groups, g => { Assert.Equal(QaCategory.EmptyTarget, g.Category); var f = Assert.Single(g.Findings); Assert.Equal(1, f.SegmentNumber); }, g => { Assert.Equal(QaCategory.Date, g.Category); Assert.Equal(2, Assert.Single(g.Findings).SegmentNumber); });` |
| GlossaryMatcher_FindsTermVerbatimAndSuggestsNearMiss (:90-103) | parcial | Fixa `Count == 2` e `Score == 1.0` para todos. Duas correspondências da **mesma** entrada (duplicata de `village`) ainda dão 2 e 1.0; associação entrada↔score não é verificada. | `Assert.Equal(new[] { ("village", "vila"), ("daze", "devaneio") }, matches.Select(m => (m.Entry.Source, m.Entry.Target)));` |
| TmSearch_DropsCandidatesBelowThreshold (:36-45) | parcial | `Empty` em 0,70 é forte; `NotEmpty` em 0,30 não fixa o score: um candidato com score 0,10 devolvido com threshold 0,30 passa. | `var kept = Assert.Single(tm.Search(projectId, "The Wang family owned shops and land.", 0.30)); Assert.InRange(kept.Score, 0.30, 0.70);` |
| TmSearch_ReturnsExactMatchWithScoreOne (:22) | significativa | `Single` + score 1,0 + alvo exato. | — |
| TmSearch_ExactMatchBypassesTheThreshold (:47) | significativa | Match exato em threshold 1,00 e não-match em variação mínima. | — |
| TmSearch_OrdersByScoreDescending (:61) | significativa | Ordem monotônica sobre todos os candidatos. | — |
| TmSearch_IgnoresOtherProjects (:79) | significativa | Nenhum vazamento entre projetos. | — |
| GlossaryMatcher_DoesNotMatchInsideAnotherWord (:113) | significativa | "mar" não casa dentro de "Maravilha" (limiar curto 0,90 aplicado na janela de tokens). | — |
| Qa_FlagsDraftAsBlocking (:300) | significativa | Status `Draft` com texto gera `EmptyTarget` com `IsBlocking`. | — |
| Qa_FlagsDoubleSpace (:131) | significativa | Categoria + "duplicado" na mensagem. | — |
| Qa_FlagsEmptyTargetAsBlocking (:141) | significativa | `Single`, categoria e bloqueio. | — |
| Qa_FlagsMissingNumberAndUnusedGlossaryTerm (:151) | significativa | Número "1998" e termo "village" nas mensagens. | — |
| Qa_AcceptsCleanSegment (:167) | significativa | `Empty` — nenhum falso positivo. | — |
| GlossaryRepository_GetByProject_ReturnsOnlyThatProject (:180) | significativa | Isolamento por projeto + `Source`. | — |
| TmSearch_FindsRawExactBeyondCandidateLimit (:195) | significativa | Exato sobrevive ao LIMIT (200 preenchimentos). | — |
| TmSearch_FindsNormalizedExactBeyondCandidateLimit (:212) | significativa | Exato normalizado (caixa) sobrevive ao LIMIT. | — |
| TmSearch_FindsExactShortSource (:229) | significativa | Origem de 2 caracteres encontrada com score 1,0. | — |
| Qa_AcceptsEquivalentDateFormats (:256) | significativa | `DoesNotContain(Date)` para 01/02/2024 vs 2024-02-01. | — |
| Qa_DoesNotFlagThousandsSeparatorOrTime (:266) | significativa | `DoesNotContain(Punctuation)` para "1,000" e "10:30". | — |
| Qa_FlagsSpaceBeforePunctuation (:290) | significativa | Categoria + "antes" na mensagem. | — |
| Qa_TerminologyIsWholeWord (:310) | significativa | "mar" não casa dentro de "Maravilha" no destino. | — |
| Qa_TerminologyAcceptsWholeWordTarget (:321) | significativa | Termo presente como palavra inteira não gera aviso. | — |
| GlossaryThreshold_IsConfigurable (:332) | significativa | Faixa do score + inclusão/exclusão na fronteira (o caso `excluded` pega um limiar ignorado). | — |
| Similarity_KeepsPrefixRewardInJaroWinkler (:363) | significativa | Ordenação relativa (1,0 > 0,70 > cauda), suficiente para o bônus de prefixo. | — |

### EditorHeadlessTests.cs (headless) — 3 testes
Todos significativos: `AltDown_MovesToTheNextSegment` (tecla real → segmento 2), `AltDown_DoesNotMoveWhileBusy` (permanece no 1), `SpellOverlayRendersAndTheMenuTargetsTheWordUnderTheCaret` (hit-test do overlay → `ErrorAtCaret.Word == "mundoo"`, e `null` ao clicar fora).

---

## 3. Reparos priorizados (25)

Ordenados por tamanho e consequência do contrato não verificado, não por número de asserções.

**P1. `tests/LiteraryTranslator.Tests/EditorViewModelTests.cs:725-726` — `ExportBilingual_WritesDocxInTheInterleavedMode`**
Substituir `Assert.True(File.Exists(path))` por:
```csharp
using var document = WordprocessingDocument.Open(path, false);
var paragraphs = document.MainDocumentPart!.Document!.Body!.Elements<Paragraph>()
    .Select(paragraph => paragraph.InnerText).ToList();
Assert.Equal(
    new[] { "Original: Parágrafo A.", "Tradução: Parágrafo A.", "Original: Parágrafo B.", "Tradução: Parágrafo B." },
    paragraphs);
```
Protege: o roteamento `SelectedBilingualFormat == "DOCX"` (hoje um HTML gravado com extensão `.docx` passa) e a disposição intercalada com fallback `EffectiveText`.

**P2. `EditorViewModelTests.cs:310-311` — `UsageText_ShowsSessionAndProject`**
Trocar os dois `Contains` por (cultura pt-BR fixada antes de criar o editor):
```csharp
Assert.Equal("sessão 1 chamada · US$ 0,0000 · cache 40% | projeto 1 chamada · US$ 0,0000 · cache 40%", editor.UsageText);
```
Protege: custo, taxa de cache, moeda e contagens — o texto inteiro do indicador de custo.

**P3. `tests/LiteraryTranslator.Tests/PromptBuilderTests.cs:78-80` — `Prefix_ContainsTheGlossaryAndFixedContext`**
```csharp
var expected = string.Join(Environment.NewLine, new[]
{
    "You are a literary translator.",
    "Translate from en to pt-BR.",
    "Preserve the author's style, tone, register and punctuation.",
    "Do not add explanations; return only the translation.",
    "Work context: A novel about the Wang family.",
    "Glossary (source → target):",
    "- lord → senhor",
    "- moor → charneco",
}) + Environment.NewLine;
Assert.Equal(expected, prompt.StablePrefix);
Assert.Equal("Segment: Segment.\nReturn only the translation.", prompt.VariableSuffix);
```
Protege: o prefixo estável byte a byte (contrato de cache de prompt); hoje uma linha extra ou glossário duplicado passa.

**P4. `tests/LiteraryTranslator.Tests/RepositoryTests.cs:229-230` — `SearchText_ContextIsCappedAtOneHundredCharacters`**
```csharp
Assert.Equal("…" + new string('a', 50) + "NEEDLE" + new string('b', 50) + "…", hit.SourceContext);
Assert.Equal(1.0, hit.Score, 4);
```
Protege: janela de 50+50 caracteres com elipses (um contexto reduzido a `"NEEDLE"` passa hoje).

**P5. `tests/LiteraryTranslator.Tests/SnapshotBackupTests.cs:109-111` — `ImportSnapshot_RestoresTheContentAsANewProject`**
No fixture (:30) marcar `Status = SegmentStatus.Approved`; depois do import:
```csharp
Assert.Equal("Hello.", importedSegments[0].Source);
Assert.Equal("Olá.", importedSegments[0].Target);
Assert.Equal(SegmentStatus.Approved, importedSegments[0].Status);
```
Protege: conteúdo e status restaurados (hoje só contagens; um restore que zera `target`/`status` passa).

**P6. `tests/LiteraryTranslator.Tests/ResourceImportServiceTests.cs:37-38` e `:68-70`**
```csharp
var unit = Assert.Single(new TmRepository(_test.Db).GetByProject(project.Id));
Assert.Equal("Hello world", unit.Source);
Assert.Equal("Olá mundo", unit.Target);
```
e, no glossário:
```csharp
var entry = Assert.Single(new GlossaryRepository(_test.Db).GetByProject(project.Id));
Assert.Equal("memory", entry.Source);
Assert.Equal("memória", entry.Target);
```
Protege: direção origem→destino do TMX/TBX (hoje só a contagem).

**P7. `tests/LiteraryTranslator.Tests/WorkbenchQueryTests.cs:110` — `GlossaryMatcher_RequiresHigherScoreForShortTerms`**
```csharp
var entries = new List<GlossaryEntry> { new() { Source = "mar", Target = "sea" } };
Assert.Equal(0.8667, TextSimilarity.JaroWinkler("mar", "marxist"), 4);
Assert.Empty(GlossaryMatcher.Find(entries, "marxist"));
```
Protege: `ShortTermThreshold = 0.90` (com 0,85 o termo entraria); o par atual (~0,60) não distingue limiar algum.

**P8. `EditorViewModelTests.cs:128-129` — `RunChapterQa_GroupsIssuesByCategory`**
```csharp
var group = Assert.Single(editor.ChapterQaGroups);
Assert.Equal("Vazio/não traduzido", group.Title);
Assert.Equal(2, group.Count);
Assert.Equal("2 aviso(s) em 1 categoria(s)", editor.ChapterQaSummary);
```
Protege: rótulo da categoria, contagem agregada e resumo do capítulo.

**P9. `tests/LiteraryTranslator.Tests/SpellCheckServiceTests.cs:57` — `Suggest_ReturnsAtMostFiveSuggestions`**
```csharp
Assert.Equal(new[] { "mundo" }, suggestions);
```
Protege: a sugestão real de "mundoo" (o `<= 5` atual aceita lista vazia).

**P10. `tests/LiteraryTranslator.Tests/InlineTagsTests.cs:40` — `Wrap_WithNoSelectionInsertsAnEmptyPair`**
```csharp
Assert.Equal(4, result.Caret);
```
Protege: posicionamento do caret dentro do par vazio (contrato de `InlineTagWrapResult`).

**P11. `EditorViewModelTests.cs:430-432` — `ExportBilingual_WritesTheSelectedFormatAndLayout`**
Com `SelectedBilingualLayout = "Intercalado"`:
```csharp
var html = File.ReadAllText(path);
Assert.StartsWith("<!DOCTYPE html>", html);
Assert.DoesNotContain("<table", html);
Assert.Contains("Original:", html);
```
Protege: a seleção de disposição/formato (hoje o teste não distingue "respeita a seleção" de "sempre lado a lado").

**P12. `tests/LiteraryTranslator.Tests/BilingualExporterTests.cs:55` — `Export_UsesTheSourceWhenTheTargetIsEmpty`**
```csharp
Assert.Contains("<tr><td>Original</td><td>Original</td></tr>", html);
```
Protege: queda para a origem **na célula de destino**, na ordem certa (a contagem 3 aceita cabeçalho/colunas trocados).

**P13. `tests/LiteraryTranslator.Tests/TranslationServiceTests.cs:60` (e :70, :137)**
```csharp
Assert.Equal("O tradutor retornou uma tradução vazia.", outcome.Message);
```
Protege: a mensagem diagnóstica dos três caminhos de erro (alvo vazio da máquina, alvo vazio da TM, nenhum provedor).

**P14. `RepositoryTests.cs:187-196` — `SearchText_FindsSourceOrTargetAndOrdersByScore`**
```csharp
Assert.Equal(1.0, hits[0].Score, 4);
Assert.Equal("moor", hits[0].TargetContext);
Assert.Equal("the moor", hits[1].SourceContext);
Assert.Equal("o charneco", hits[1].TargetContext);
```
Protege: associação contexto↔unidade e o contexto completo (hoje só o limite superior).

**P15. `tests/LiteraryTranslator.Tests/ProvidersViewModelTests.cs:91-94` — `Save_ParsesDecimalPricesInvariantly`**
```csharp
var previous = CultureInfo.CurrentCulture;
CultureInfo.CurrentCulture = new CultureInfo("pt-BR");
try
{
    // ... New/Name/Endpoint/Model/InputPrice = "0.15"/OutputPrice = "0.60"; Save ...
    Assert.Equal(0.15, _vm.Providers[0].InputPricePerMillion, 6);
    Assert.Equal(0.60, _vm.Providers[0].OutputPricePerMillion, 6);
    _vm.NewCommand.Execute(null); /* ... */ _vm.InputPrice = "0,15";
    _vm.SaveCommand.Execute(null);
    Assert.Equal(0.15, _vm.Providers[1].InputPricePerMillion, 6);
}
finally { CultureInfo.CurrentCulture = previous; }
```
Protege: parsing invariante sob cultura de vírgula decimal (sem fixar cultura, a regressão para `CurrentCulture` passa).

**P16. `WorkbenchQueryTests.cs:128` — `Qa_FlagsUnpairedTag`**
```csharp
var issue = Assert.Single(issues, i => i.Category == QaCategory.Tags);
Assert.Equal("Tags <b> não pareadas ou cruzadas", issue.Message);
Assert.True(issue.IsBlocking);
```
Protege: tag reportada e bloqueio de exportação.

**P17. `tests/LiteraryTranslator.Tests/SegmentNoteViewModelTests.cs:20` — `Meta_UsesTheInvariantDateFormat`**
```csharp
var previous = CultureInfo.CurrentCulture;
CultureInfo.CurrentCulture = new CultureInfo("de-DE");
try { Assert.Equal("A · 08/12/2026 10:00", viewModel.Meta); }
finally { CultureInfo.CurrentCulture = previous; }
```
Protege: a cultura invariante do formato (em pt-BR/en-US a regressão é invisível).

**P18. `SnapshotBackupTests.cs:85-86` — `Snapshot_CopiesTheProjectDataAndWritesSettings`**
```csharp
using var settings = JsonDocument.Parse(File.ReadAllText(settingsPath));
var root = settings.RootElement;
Assert.Equal("Obra", root.GetProperty("Name").GetString());
Assert.Equal("en", root.GetProperty("SourceLanguage").GetString());
Assert.Equal("pt-BR", root.GetProperty("TargetLanguage").GetString());
Assert.Equal("A novel.", root.GetProperty("FixedContext").GetString());
Assert.Equal("paragraphs", root.GetProperty("Segmentation").GetString());
Assert.Equal(0.70, root.GetProperty("TmThreshold").GetDouble(), 3);
Assert.Equal(0.85, root.GetProperty("GlossaryThreshold").GetDouble(), 3);
```
Protege: os 7 campos estáveis do `settings.json` (só 2 são verificados hoje).

**P19. `EditorViewModelTests.cs:151-152` — `ImportResources_AddsTheTmxUnits`**
```csharp
var unit = Assert.Single(_shell.TranslationMemory.GetByProject(_project.Id));
Assert.Equal("Hello", unit.Source);
Assert.Equal("Olá", unit.Target);
```
Protege: o conteúdo importado pelo editor (não só a contagem).

**P20. `tests/LiteraryTranslator.Tests/DocumentImporterTests.cs:18` — `ReadTxt_ReturnsText`**
```csharp
Assert.Equal("Parágrafo A\n\nParágrafo B", result.Text);
```
Protege: texto integral e separador de parágrafos.

**P21. `tests/LiteraryTranslator.Tests/ExporterTests.cs:29-30` — `TxtExport_StripsTagsAndUnescapes`**
```csharp
Assert.Equal("Olá mundo <3\n\nSegundo.", File.ReadAllText(path));
```
Protege: saída completa (separador `\n\n`, sem duplicação).

**P22. `tests/LiteraryTranslator.Tests/BackupViewModelTests.cs:86-89` — `ExportAndImportLtrProj_RoundTrips`**
```csharp
var imported = _shell.Projects.GetAll().Single(project => project.Id != _project.Id);
Assert.Equal("Obra", imported.Name);
var chapter = _shell.Chapters.GetByProject(imported.Id).Single();
Assert.Equal("Olá.", _shell.Segments.GetByChapter(chapter.Id).Single().Target);
```
Protege: o round-trip real (hoje um projeto vazio importado passa).

**P23. `tests/LiteraryTranslator.Tests/MyMemoryTests.cs:175` — `Client_ReportsHttpFailure`**
```csharp
Assert.Equal("MyMemory respondeu HTTP 502.", result.Error);
```
Protege: o status reportado (hoje qualquer texto com "HTTP" passa).

**P24. `WorkbenchQueryTests.cs:359-360` — `CheckChapter_GroupsIssuesByCategory`**
```csharp
Assert.Collection(
    groups,
    group => { Assert.Equal(QaCategory.EmptyTarget, group.Category); Assert.Equal(1, Assert.Single(group.Findings).SegmentNumber); },
    group => { Assert.Equal(QaCategory.Date, group.Category); Assert.Equal(2, Assert.Single(group.Findings).SegmentNumber); });
```
Protege: numeração de segmento e cardinalidade por grupo no relatório de QA.

**P25. `InlineTagsTests.cs:52-53` — `Validate_RejectsUnpairedAndCrossedTags`**
```csharp
Assert.Equal(new InlineTagError(0, "b", "<b> sem fechamento"), Assert.Single(InlineTags.Validate("<b>x")));
Assert.Equal(new InlineTagError(8, "b", "</b> cruza <i>"), InlineTags.Validate("<b>x<i>y</b></i>")[0]);
```
Protege: posição, tag e motivo do erro (base da mensagem mostrada ao usuário).

---

## 4. Veredito geral e forças

**Veredito: a suíte é sólida e, na maior parte, comportamental.** 219 de 264 métodos (83%) têm asserções que fixam o resultado real; 45 apresentam lacuna, sendo apenas 5 realmente fracos. Não há teste sem asserção, trivial ou autorreferente, e nenhum caminho engole exceção — todo teste falha se o produtor lançar. As lacunas se concentram, de forma consistente, em **saídas formatadas determinísticas** (HTML/DOCX bilíngue, `settings.json`, prompt do LLM, texto de uso), em **mensagens de diagnóstico literais** e em **associação/identidade** dentro de coleções (qual unidade/segmento/entrada recebeu o quê).

**Forças que devem ser preservadas:**
- **Persistência e transições de estado**: `RepositoryTests`, `GlossaryViewModelTests`, `EditorViewModelTests` (flush na navegação, bloqueio durante tradução, troca de capítulo, replace pendente) verificam o estado posterior, não só o retorno.
- **Contratos exatos onde há risco de corrupção**: `DocxImporterTests`, `SegmenterTests`, `InlineTagsTests` (strip/escape), `SearchServiceTests` (offsets crus vs. renderizados, 128 caracteres de contexto), `StatisticsServiceTests`, `ProgressCalculator` (piso 33/66), `UsageServiceTests` (custo e cache com 6 casas), `MyMemory` (500 bytes vs. 300 caracteres, estorno de cota).
- **Segurança de segredo**: `ProviderServiceTests.Save_WritesTheKeyToTheCredentialStoreAndNotToSqlite` varre o SQLite para provar que a chave não está no banco; `RenameCaseOnly_KeepsTheKey` cobre o caso de caixa.
- **Atomicidade e recuperação**: `ImportMany_WithAnInvalidFile_ImportsNothing`, `SnapshotBackupTests.Import_RejectsADatabaseWithMoreThanOneProject`, `DailyBackup_ReplacesACorruptFile`, `DailyBackup_IsCreatedAtMostOncePerDay`.
- **Round-trips com formato**: `ResourceExportServiceTests` (header TMX completo, `termEntry`/`term`) e `BilingualExporterTests` (DOCX com runs Bold/Italic por texto).
- **Headless**: os 3 testes de interface cobrem teclado real (`Alt+↓`), bloqueio durante `IsBusy` e hit-test do overlay de ortografia — o nível certo de profundidade para testes de UI.

**Fora do escopo desta auditoria (não avaliado):** cobertura de linhas/ramos, mutação executada, tempos de execução, nomes de teste que prometem mais do que entregam (ex.: `Translate_SuggestionShowsTheThreeActions` e `GlossaryMatcher_FindsTermVerbatimAndSuggestsNearMiss` são citados apenas porque o nome promete um contrato que a asserção não fixa).

---

## 5. Correções aplicadas (pós-auditoria)

- **5 fracos** corrigidos em `7dcdf79`; **40 parciais** corrigidos em quatro commits: `fb839d2` (editor/import), `254968c` (query/backup), `e1ec12c` (exporters/tags), `896ae4a` (repos/prompt).
- Duas sugestões deste relatório estavam numericamente incorretas e foram ajustadas na aplicação:
  - `WorkbenchQueryTests.TmSearch_DropsCandidatesBelowThreshold`: o score do fixture é **0.75**; a asserção aplicada é `Assert.Equal(0.75, kept.Score, 4)` — o `InRange(0.30, 0.70)` sugerido falharia.
  - `RepositoryTests.SearchText_ContextIsCappedAtOneHundredCharacters`: o score do fixture é **0.0099**, não 1.0; a igualdade de contexto foi aplicada e a de score não.
- Verificação final: **261/261** na suíte principal + **3/3** headless; build **0 avisos / 0 erros**.
