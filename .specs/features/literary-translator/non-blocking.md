# Backlog de não bloqueantes — MVP S1–S8

Consolidação dos achados **não bloqueantes** dos reviews de todas as fatias (`review-s1.md` …
`review-s8.md`), com prioridade, descrição e recomendação. O MVP S1–S8 está aprovado; nada aqui
impede o uso, mas os itens **P1** devem ser resolvidos antes de uma distribuição ampla.

## Legenda

| Prioridade | Significado |
| --- | --- |
| **P1** | Risco de perda/corrupção de dados, de credencial, ou comportamento silenciosamente errado. Corrigir primeiro. |
| **P2** | Funcionalidade/UX incompleta ou ambígua; corrigir ao tocar a área. |
| **P3** | Performance/escala; medir antes de otimizar. |
| **P4** | Testes, documentação e manutenção; contínuo. |

Esforço: **P** pequeno (< 1 h), **M** médio (~1 dia), **G** grande (> 1 dia).

## Resumo

| Prioridade | Itens | Foco |
| --- | --- | --- |
| P1 | 16 | flush/credenciais, import atômico, snapshots, estado obsoleto, atalhos |
| P2 | ~35 | UX de editor/painéis, import/export, backup, dicionários |
| P3 | 7 | cliente LLM, índice de uso, TM, estatísticas, overlay |
| P4 | ~12 | testes de UI, docs, código morto, artefatos |

## P1 — Correção / perda de dados

| ID | Origem | Descrição | Recomendação | Esforço |
| --- | --- | --- | --- | --- |
| P1-01 | S1-N5 | `MoveAsync` avança mesmo quando `FlushAsync` esgota as tentativas; o slot único do autosave substitui a edição pendente (perda em erro de I/O). | Só avançar com flush bem-sucedido; fila por segmento em vez de slot único; teste com I/O falho. | M |
| P1-02 | S1-N7 | Um "Salvo" enfileirado no dispatcher pode sobrescrever um "Salvando…" mais novo por um instante. | Versionar/timestamp do estado antes de postar; teste de ordem. | P |
| P1-03 | S1-N10, S3-N15 | Importação de vários arquivos não é atômica: um inválido no meio deixa os anteriores importados, sem aviso claro. | Importar em transação/temp e aplicar só no sucesso; contar sucessos/falhas. | M |
| P1-04 | S3-N16 | `_pendingDelete` sobrevive a `New()`/`Edit()`; um `ConfirmDelete` programático apaga o termo obsoleto. | Limpar o pendente em `New`/`Edit`; teste de VM. | P |
| P1-05 | S2-N5, S2-N-B2 | Texto literal `&lt;`/`&gt;` não faz roundtrip (vira `<`/`>`); a codificação não é injetiva. | Escapar `&` ou distinguir origem (tag vs texto) no armazenamento; teste de roundtrip. | M |
| P1-06 | S4-N1, S4-N4, S4-N14 | Renomear provedor perde/move a chave errado; nomes que diferem só em caixa compartilham a credencial (target do Credential Manager é case-insensitive). | Mover/apagar o target no rename; normalizar o nome ou `UNIQUE … COLLATE NOCASE`; teste com store case-insensitive. | M |
| P1-07 | S4-N2, S4-UI-N13 | `TranslationService` aceita `Ok("")` (LLM ou TM) e grava target vazio como traduzido. | Tratar `Success && target vazio` como `Error`; teste. | P |
| P1-08 | S4-N5, S4-N10 | Criação pode deixar dois provedores ativos; `Delete` usa o nome do objeto stale. | Usar `SetActive` na criação; índice parcial `UNIQUE(is_active) WHERE is_active=1`; recarregar antes de excluir. | P |
| P1-09 | S5-N3, S5-N4 | `settings.json` inválido é aceito; snapshot parcial pode ser aceito como backup diário válido. | Validar o JSON; escrever `.tmp`, validar `integrity_check` e renomear; apagar destino em falha. | M |
| P1-10 | S5-N7 | `CheckpointSnapshot` apaga `-wal`/`-shm` sem checar o retorno do checkpoint e usa `ClearAllPools()` global. | Verificar o retorno; fechar apenas as conexões do snapshot; testar checkpoint ocupado. | M |
| P1-11 | S5-N15 | Backup manual e export `.ltrproj` leem o banco sem flush do editor aberto; o debounce pode deixar a última edição fora. | Chamar `_shell.FlushActiveEditor()` antes do snapshot; teste. | P |
| P1-12 | S7-2-N2, S7-3-N1/N4 | Resultados de busca/replace ficam obsoletos após editar; sem wrap ao fim; cancelar não avança. | Reexecutar/revalidar após mudanças; wrap opcional; avançar no cancelar. | M |
| P1-13 | S7-5-N1 | O rascunho de nota não é limpo ao trocar de segmento; a nota pode ser salva no segmento seguinte. | Limpar `NewNoteText` em `LoadCurrent`; teste. | P |
| P1-14 | S8-N4 | Resposta da gramática de um segmento pode aparecer no próximo; não há cancelamento/descarte. | Guardar `segmentId`/token e descartar resposta obsoleta; cancelar ao navegar. | M |
| P1-15 | S8-N9, S8-R1, S8-N5 | `ErrorAtCaret` inclusivo (caret após a palavra); `Alt+↓` é preemptado em ComboBoxes; `Ctrl+K` sem flush/0 segmentos. | `< Start+Length`/hit-test; ignorar `Alt` quando `Source is ComboBox`; `FlushNow` + mensagem de 0 segmentos. | P |
| P1-16 | S7-7/8-N3 | Export bilíngue grava `Segment.Target` cru, enquanto AD-021 diz `EffectiveText`; trechos não traduzidos saem vazios. | Alinhar ao AD (`EffectiveText`) ou registrar a exceção no STATE/README; teste. | P |

## P2 — UX / comportamento

| ID | Origem | Descrição | Recomendação | Esforço |
| --- | --- | --- | --- | --- |
| P2-01 | S1-N4, S3-N6, S4-UI-N8 | `⚙`, painel direito, dicionário, contexto e import de recursos só existem com capítulo aberto. | Mover preferências/recursos para o nível do projeto ou um empty-state utilizável. | M |
| P2-02 | S1-N6 | Projeto recém-criado pode não ficar selecionado em "Projetos". | Selecionar o item na coleção recarregada. | P |
| P2-03 | S2-N1, S2-N3 | Abreviações (`etc.`, `Dr.`) não são limite de sentença; títulos/quebras somem no modo sentença. | Lista de abreviações; respeitar `\n\n` no splitter. | M |
| P2-04 | S2-N4 | Formatação DOCX herdada de estilos é ignorada. | Resolver estilos de run/parágrafo; teste. | M |
| P2-05 | S2-N6, S2-N8 | Empty state só cita `.txt`; erro de export lista só ordinais. | Citar `.txt`/`.docx`; incluir tag/posição do erro. | P |
| P2-06 | S2-N7, S3-N13 | Segmentação/import de recursos inacessíveis sem capítulo. | Permitir na tela do projeto vazio. | M |
| P2-07 | S2-N10 | Atalhos só valem com foco no editor. | Atalhos no nível da janela/túnel. | M |
| P2-08 | S2-N-B5 | B/I/U ainda envolve whitespace/seleção parcial em vez de alternar. | Normalizar a seleção antes do toggle. | P |
| P2-09 | S3-N1 | Estágio 1 da FTS não é restrito à coluna `source` (consome o `LIMIT`). | Prefixar cada trigrama com `source :`. | P |
| P2-10 | S3-N4, S3-N5 | Percentual arredonda para 100% em 0,995; presets de threshold não cobrem valores livres (e a mensagem de fora da faixa é inalcançável). | `<1` como 99%/"—"; aceitar valores livres ou limitar explicitamente. | P |
| P2-11 | S3-N7 | Regra de termo curto ignora threshold > 0,90 de chamador direto. | `Math.Max(threshold, 0.90)`. | P |
| P2-12 | S3-N8 | Sem `UNIQUE(project_id, source)` no glossário; B1 podia duplicar. | Migração com unique/dedupe. | M |
| P2-13 | S3-N9, S3-N11, S3-N12 | `GlossaryWindow` sem empty state; `OnManageGlossary` é `async void` sem try; `New` descarta texto sem confirmação. | Empty state, try/catch, confirmação. | P |
| P2-14 | S3-N14 | Import de recursos no editor é silencioso. | Mostrar contagens importadas. | P |
| P2-15 | S4-N3 | `MyMemoryClient` depende de `HttpClient.BaseAddress`; sem ele o fallback falha silenciosamente. | URL absoluta ou exigir BaseAddress no ctor. | P |
| P2-16 | S4-N6, S4-N7 | Cota debitada antes do HTTP e não devolvida em falha; truncamento de 500 bytes é silencioso. | Devolver cota em falha; avisar ou dividir o segmento. | M |
| P2-17 | S4-N9 | O core não tem gancho de flush; a UI precisa chamar `FlushNow` antes de traduzir. | Documentar no contrato do serviço (a UI já chama). | P |
| P2-18 | S4-N11 | Preço "por modelo" é uma linha por provedor. | Separar provider/model (design) ou documentar. | G |
| P2-19 | S4-UI-N6, N7/N22/N25 | Uso grava o provedor do fim da chamada; `UsageText` fixa "US$", 4 casas e "1 chamadas". | Capturar provider/model no início; moeda configurável e plural correto. | P |
| P2-20 | S4-UI-N9, N10 | "Editar" não posiciona o caret; seleção/máscara podem zerar após `Reload`/rename. | Posicionar caret; re-selecionar e normalizar nome. | P |
| P2-21 | S4-UI-N15 | Janela de provedores 660×720 sem `ScrollViewer`; corta em DPI alto/erro longo. | `ScrollViewer`/tamanho mínimo. | P |
| P2-22 | S4-UI-N17, N18, N20 | `Ctrl+O` abre o seletor durante a tradução (import vira no-op); botões do app bar sem feedback; sem "Traduzindo…". | Checar `IsBusy` no handler; desabilitar/avisar; label de busy/cancelar. | M |
| P2-23 | S4-UI-N19 | Fechar a janela durante a tradução não cancela a chamada; a continuação pode gravar depois do dispose. | `CancellationTokenSource` cancelado no dispose/closing. | M |
| P2-24 | S4-UI-N21, N24 | Target/STATUS/B-I-U e ações de sugestão ativos durante a chamada; "Nova tradução" limpa a sugestão antes de falhar. | Bloquear edição durante `IsBusy`; manter a sugestão até o sucesso. | M |
| P2-25 | S5-N1, N2 | Backup diário só no início; app aberto por dias não cria novas cópias; manual suprime o diário por 24 h. | Timer diário; separar nomes/contar só `yyyyMMdd` se o diário for independente. | M |
| P2-26 | S5-N5, N6 | `AppPaths.BackupDirectory` cria pasta no getter; `RunStartupBackup` faz trabalho de UI antes do `Task.Run`. | Separar caminho puro de "garantir pasta"; mover tudo para dentro do try/Task. | P |
| P2-27 | S5-N8, N10 | `ATTACH` do snapshot em leitura/escrita; import não valida o elemento raiz e cai em idioma errado. | `mode=ro`; validar `<tmx>`/`<martif>` e `xml:lang`. | P |
| P2-28 | S5-N9, N11, N13 | TBX perde `GlossaryEntry.Note`; `.ltrproj` sem limites de zip/temp best effort; restore volta à lista em vez de abrir o projeto. | `<descrip>` no TBX; limites e limpeza; `OpenProject(newId)`. | M |
| P2-29 | S7-1 | Busca pula sobreposições, faz `Trim` no termo, contexto em unidades UTF-16 e sem normalização Unicode. | Documentar; `EnumerateRunes`/normalização se necessário. | M |
| P2-30 | S7-2 | Busca varre tags/escapes; rótulo é o nº do segmento, não da ocorrência. | Buscar em `Strip` com mapa de posições; rótulo por ocorrência. | M |
| P2-31 | S7-4 | Teste de contexto de 100 chars fraco; `HasTmSearchResults` sem binding; busca síncrona carrega a TM inteira; score do texto inteiro; lista obsoleta após importar TMX/TBX. | Teste de truncamento; binding/empty state; async/paginado; score por match; re-buscar após import. | M |
| P2-32 | S7-5 | Indicador conta notas resolvidas; timestamps sem cultura; notas síncronas; sem nomes de acessibilidade. | Contar pendentes; `InvariantCulture`; async; `AutomationProperties`. | P |
| P2-33 | S7-6 | Estatísticas recalculadas a cada tecla; percentual duplicado com `ProgressCalculator`; contagem UTF-16. | Debounce/cache; usar um único cálculo; runes se necessário. | M |
| P2-34 | S7-7/8, N1/N2/N4 | Sem teste de `<u>`/combinação; bloqueio de tags com asserção frouxa; exceção após criar o `.docx` deixa arquivo parcial. | Testes de u/combinação e múltiplos inválidos; validar antes de criar; apagar em falha. | P |
| P2-35 | S8-N1, N2, N6, N7, N12, R2, R9 | Dicionários não distribuídos; `.dic`/`.aff` pareados de forma independente e cache `null` permanente; `AddWord`/`ReplaceWord` silenciosos; hints offline cacheados; menu sem `CanExecute`/a11y; clip da overlay; Alt genérico. | Instalar/empacotar dicionários; normalizar cache; feedback de erro; atualizar hints; commands/tokens; clip ao viewport; filtrar Alt e `CanExecute`. | M |

## P3 — Performance / escala

| ID | Origem | Descrição | Recomendação | Esforço |
| --- | --- | --- | --- | --- |
| P3-01 | S4-N12 | `usage_records` sem índice por `project_id`/`session_id`; agregações varrem a tabela. | Índice composto barato. | P |
| P3-02 | S4-UI-N5 | Cliente OpenAI criado por chamada e não descartado; churn de sockets/handles. | Cachear cliente/transporte por provedor; expor para teste. | M |
| P3-03 | S4-UI-N14 | `MainWindowViewModel.Http` não é descartado. | `Dispose` no fechamento (ou documentar a vida da sessão). | P |
| P3-04 | S5-N7, N8 | `ClearAllPools` global e `ATTACH` rw no snapshot. | Fechar só o snapshot; `mode=ro`. | P |
| P3-05 | S7-4 | Busca na TM carrega todas as entradas do projeto e materializa hits antes do `Take(50)`. | SQL com filtro/limite ou busca assíncrona/paginada. | M |
| P3-06 | S7-6 | Estatísticas O(capítulo) a cada tecla (`Strip` de source e target). | Cache incremental/debounce. | M |
| P3-07 | S8-N8, R3 | Cada tecla roda estatísticas + QA + ortografia; `LayoutUpdated` da overlay redesenha a cada layout. | Debounce da ortografia; invalidar a overlay só quando o offset mudar. | M |

## P4 — Testes / documentação / manutenção

| ID | Origem | Descrição | Recomendação | Esforço |
| --- | --- | --- | --- | --- |
| P4-01 | S1-N11, N12; S2-N2/N-B1/N-B4/N-B7/N-C2; S3-N2/N3/N17; S4-N13/N15/N16/N17; S4-UI-N12/N20/N22; S5-N12/N16/N18; S7 (lacunas); S8-N3/N4 | Cobertura de UI/controles/atalhos e de vários caminhos de borda é feita por sonda manual, não por teste. | Priorizar: autosave em erro, rename/credencial, snapshot com notas, overlay/túnel, import atômico, `ReplaceWord`, 100-char TM, `<u>`/combinado. | M |
| P4-02 | S1-N1/N2/N3/N13; S2-N9; S3-N10; S4-UI-N16; S8-N8/N11 | Drift de docs/comentários: contagens de teste, `DESIGN-SYSTEM.md` (AD-015 vs AD-018), data do `LESSONS.md`, comentário de threshold, XML de `SpellCheckTextBox`, linha em branco no README. | Atualizar docs/comentários; incluir `doc-sync` no fluxo. | P |
| P4-03 | S1-N8/N9; S2-N9; S3-N10; S7-N5; S8-R5 | Código morto/duplicado: `CloneFromProject` (glossário/TM), `UpdateStatus`, ícones, `projects.theme`, casos S/Enter/K/Alt duplicados no bubble, `FlushCommand` sem uso. | Remover ou marcar obsoleto; limpar casos duplicados. | P |
| P4-04 | S4-UI-N11 | `obj/project.assets.json` e `bin` de teste/desktop podem estar à frente/atrás do pacote; `--no-restore` "verde" gera app que falha em runtime na 1ª LLM. | `dotnet restore` (ou build com restore) antes de rodar/distribuir. | P |
| P4-05 | S2-N3; S3-N3 | Testes "verdes" que não falhariam sem o comportamento (ordem já ordenada, exact-bypass redundante, `?` no fim). | Tornar as fixtures capazes de falhar; revisar os testes de fronteira. | P |

## Aceitos / por design (não abrir)

| ID | Motivo |
| --- | --- |
| S4-N8 | A taxa de cache é derivável de `cached_tokens`/`prompt_tokens`; persistir o valor seria redundante. |
| S4-N11 | Um preço por linha de provedor é suficiente para o MVP; separar modelo/provider é design futuro. |
| S5-N2 | Se "uma cópia por dia" incluir a manual, o comportamento atual está correto; decidir e documentar. |
| S5-N14 | A tabela de notas entrou no S7 e o snapshot já a copia; item resolvido. |
| S7-1 (sobreposição) | Avançar `needle.Length` é a semântica convencional de "próxima ocorrência"; documentar. |
| S2-N5/N-B2 | A codificação AD-001 é limitada a `<`/`>`; a ambiguidade de `&lt;` é conhecida — documentar ou evoluir o encoding. |
| S8-N1 | Nenhum dicionário é distribuído de propósito (licenças/tamanho); a mensagem de ausência cobre o caso. |
| S8-N7/R6 (parte) | `AddWord` já tem `try/catch`; a persistência silenciosa em falha de IO fica como P2-35. |

> Acompanhamento das rodadas: [top10.md](top10.md). As rodadas 1–3 estão concluídas (a R3-02 aguarda a decisão sobre o transporte compartilhado).

## Top 10 para a próxima rodada

1. **P1-11** — flush antes de backup/export (perda silenciosa).
2. **P1-03** — importação multi-arquivo atômica.
3. **P1-06** — credenciais no rename/case.
4. **P1-01** — autosave em falha de I/O.
5. **P1-12/13/14** — estado obsoleto (busca/replace, nota, gramática).
6. **P1-07** — target vazio tratado como erro.
7. **P1-09/10** — validação de snapshot/checkpoint.
8. **P1-15** — atalhos (`Alt+↓` em ComboBox, `Ctrl+K`, caret).
9. **P4-01** — testes de UI/controles e dos caminhos de borda.
10. **P4-02** — drift de documentação.

## Fontes

`.specs/features/literary-translator/review-s1.md`, `review-s2.md`, `review-s3.md`, `review-s4.md`,
`review-s4-ui.md`, `review-s5.md`, `review-s7.md`, `review-s8.md` (incluindo as seções de re-review).
