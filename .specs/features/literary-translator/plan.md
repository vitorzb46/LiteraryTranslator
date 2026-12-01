# LiteraryTranslator

**Approved**: 2026-12-01 - user: "Aprovado. Implemente o S1"
**Settled mid-build:** none
**Review:** sent at 5b124b7
**Fix pass:** done - S1: debounce configurável (500/1000/1500/2000 ms) + `ProjectSettingsService`; "Salvando…" durante pendência; barra de progresso + piso arredondado; flush ao trocar/importar capítulo; importação de dicionário/TM (TMX/TBX) na criação; regras extraídas para o Core com testes.

## Problem

Um tradutor literário hoje trabalha entre ferramentas desconectadas: o texto num processador de
palavras, a terminologia numa planilha ou glossário separado, e a consulta a uma LLM por
copiar-colar. A consistência de termos, números, datas e formatação é mantida à mão; a memória de
tradução — o cache natural dos segmentos já traduzidos — ou não existe ou vive noutra ferramenta
CAT que não entende o workflow da LLM. Progresso, QA e custo são calculados manualmente, e uma
falha do aplicativo perde o trabalho não salvo. O pedido não fornece evidência quantitativa; estes
são os custos que ele descreve.

Quando isto for entregue, o tradutor abre um único aplicativo desktop, importa um manuscrito e
traduz parágrafo a parágrafo num editor lado a lado origem/destino com autosave contínuo; o
aplicativo sugere termos do dicionário e matches da memória de tradução, recorre à LLM (ou ao
MyMemory) quando não há bom match, aponta problemas de QA e exporta DOCX/HTML bilíngue — sem
perder mais de 2 segundos de digitação.

## Shape

Isto é um aplicativo desktop Avalonia 12 (multi-project, "Core + Desktop head") que reusa
AvaloniaEdit para edição, Microsoft.Data.Sqlite para persistência e AgentFrameworkToolkit para
LLM. As regras que mudam um resultado — segmentação, pontuação fuzzy, status, QA, contagens —
rodam em serviços testáveis no projeto Core (biblioteca de classes), não na camada de View.

**Caminho principal (S1 — importar, segmentar, editar, autosave):**

1. usuário escolhe "Importar capítulo" (`.txt`) → `DocumentImporter` (new) - lê o arquivo, entrega texto bruto
2. `DocumentImporter` → `Segmenter` (new) - divide em parágrafos (padrão), entrega lista de segmentos
3. `Segmenter` → `SegmentRepository` (new) - persiste `Chapter` e `Segment` no SQLite (door 1)
4. `EditorViewModel` (new) mostra source/target; digitação no target → `AutosaveCoordinator` (new) - debounce + flush
5. `AutosaveCoordinator` → `SegmentRepository` - grava o `Segment` editado (WAL, door 1)
6. out: segmento salvo + hint visual "Salvo"

```mermaid
sequenceDiagram
    participant U as Usuário
    participant I as DocumentImporter
    participant S as Segmenter
    participant R as SegmentRepository
    participant V as EditorViewModel
    participant A as AutosaveCoordinator
    U->>I: 1. Importa capítulo (.txt)
    I->>S: 2. texto bruto
    S->>R: 3. persiste Chapter/Segment
    R-->>V: segmentos prontos
    U->>V: 4. Edita segmento alvo
    V->>A: 4. texto alterado (debounce)
    A->>R: 5. grava Segment (WAL)
    R-->>A: ok
    A-->>V: 6. hint "Salvo"
```

**Caminho de tradução (S4 — TM como cache → LLM/MyMemory):**

1. usuário clica "Traduzir" num segmento → `TranslationViewModel` (new) → `TranslationService` (new)
2. `TranslationService` → `TmRepository` (new) - FTS5 `trigram` gera candidatos (door 1)
3. candidatos → `TmScorer` (new) - n-gram Jaccard/Cosine, ou Levenshtein normalizado; threshold configurável (default 0.70, AD-009)
4. match exato → reutiliza; fuzzy alto → sugere; sem match → `LlmClient` (new, AgentFrameworkToolkit.OpenAI)
5. sem LLM configurada / modo offline → `MyMemoryClient` (new) - fallback
6. `PromptBuilder` (new) monta prompt em duas zonas; `UsageRepository` (new) grava tokens/custo
7. out: texto alvo no segmento + autosave + custo acumulado

```mermaid
sequenceDiagram
    participant U as Usuário
    participant V as TranslationViewModel
    participant T as TranslationService
    participant M as TmRepository
    participant C as TmScorer
    participant L as LlmClient
    participant Y as MyMemoryClient
    participant P as PromptBuilder
    participant G as UsageRepository
    participant R as SegmentRepository
    U->>V: 1. "Traduzir"
    V->>T: 1. traduz segmento
    T->>M: 2. FTS5 trigram (candidatos)
    M->>C: 3. score (n-gram/Levenshtein)
    alt sem match
        T->>P: 6. prompt 2 zonas
        P->>L: 4. chama LLM
    else sem LLM/offline
        T->>Y: 5. fallback MyMemory
    end
    L->>G: 6. grava uso
    T->>R: 7. grava target
    R-->>T: ok
    T-->>U: 7. texto + custo
```

**Dados:**

```mermaid
erDiagram
    PROJECT ||--o{ CHAPTER : "contém"
    CHAPTER ||--o{ SEGMENT : "contém"
    SEGMENT ||--o{ NOTE : "anotado por"
    PROJECT ||--|| PROJECT_SETTINGS : "configura"
    PROJECT ||--o{ USAGE_RECORD : "registra custo"
    PROJECT }o--o{ GLOSSARY_ENTRY : "termos do projeto"
    PROJECT }o--o{ TM_UNIT : "TM do projeto"
```

New: `Project`, `Chapter`, `Segment`, `Note`, `ProjectSettings`, `UsageRecord`,
`GlossaryEntry`, `TmUnit` e as relações acima. One-way constraints: `Segment.status` ∈
`empty|draft|translated|needs_review|approved` (door 2); `Segment.target` usa a convenção de tags
inline (door 3); `TmUnit`/`GlossaryEntry` casam com TMX 1.4b / TBX v2 (door 4).

**Changes underneath**

| Front | What changes |
| --- | --- |
| domain | nenhum — projeto novo, sem código prévio |
| stored data | nada a migrar — banco criado do zero (door 1) |
| readers | nenhum leitor pré-existente — todas as telas são novas |

## Surface

None — aplicativo desktop; nada é consumido fora dele. As chamadas HTTP (MyMemory, LLM) e os
formatos de arquivo (TMX/TBX/DOCX/HTML/.ltrproj) são consumidos pelo aplicativo, não expostos por
ele; as escolhas irreversíveis desses contratos estão em `Landing`.

## Landing

| One-way door | Literal shape | Alternative rejected |
| --- | --- | --- |
| 1. SQLite schema + pragmas | `PRAGMA journal_mode=WAL; synchronous=NORMAL; busy_timeout=5000`; `CREATE VIRTUAL TABLE tm_units_fts USING fts5(source, target, content='tm_units', content_rowid='id', tokenize='trigram')` + triggers de sincronização | EF Core migrations (mais pesado) / sem FTS5 (candidatos fuzzy lentos) |
| 2. Segment status enum | `empty \| draft \| translated \| needs_review \| approved` | string livre de status (quebra progresso/QA) |
| 3. Convenção de formatação inline | tags `<b>…</b>`, `<i>…</i>`, `<u>…</u>`; `<`/`>` literais escapados como `&lt;`/`&gt;` | markdown `**…**` (menos limpo para "tags não pareadas") |
| 4. Contrato de arquivo TMX/TBX | TMX 1.4b (`<tmx>/<header>/<body>/<tu>/<tuv>/<seg>`), TBX v2 martif (`<martif>/<termEntry>/<langSet>/<tig>/<term>`), System.Xml | TBX v3 (namespace/elementos diferentes); libs .NET abandonadas |
| 5. Formato do pacote de projeto | `.ltrproj` = zip (`project.db` + `settings.json` + opcional `*.tmx`/`*.tbx`) | pasta solta (sem atomicidade de migração) |
| 6. Armazenamento de chave de API | Windows Credential Manager (target `LiteraryTranslator/<provider>`); nenhuma chave no SQLite | texto plano no DB / SQLCipher (bundle .NET deprecated/unofficial) |
| 7. Novas dependências | Avalonia.AvaloniaEdit 12, CommunityToolkit.Mvvm 8, DocumentFormat.OpenXml 3.5, Meziantou.Framework.Win32.CredentialManager, WeCantSpell.Hunspell, AgentFrameworkToolkit.OpenAI | AvaloniaRichEditor (não mantido), NPOI (taxa), SQLCipher (deprecated), HtmlAgilityPack/AngleSharp (desnecessário — só export HTML) |
| 8. Prompt em duas zonas | prefixo estável (`system` + glossário + contexto fixo + instruções de estilo) + sufixo variável (segmento atual + instrução pontual) | prompt monolítico (perde cache estável) |

- Nada mais nesta mudança é difícil de reverter

## Criteria

### S1: Projeto, capítulo, editor e autosave (P1)

O tradutor cria e gerencia projetos > capítulos, importa um `.txt` segmentado por parágrafos
(padrão), edita origem/destino lado a lado com contexto alternável, e o `AutosaveCoordinator`
(debounce 1500 ms + flushes) limita a perda a no máximo 2 s em encerramento abrupto — com
status/progresso, undo/redo em memória e tema claro/escuro.

**Acceptance Criteria**

1. The system SHALL abrir o banco SQLite com os pragmas `journal_mode=WAL`, `synchronous=NORMAL` e `busy_timeout=5000`.
2. WHEN o usuário inicia o aplicativo THEN the system SHALL exibir a tela "Projetos" listando todos os projetos persistidos pelo nome.
3. WHEN o usuário fecha e reabre o aplicativo THEN the system SHALL exibir os projetos, capítulos e segmentos com seus textos e status preservados.
4. WHEN o usuário clica em "Novo projeto" THEN the system SHALL abrir a janela de criação com os campos: nome, idioma de origem, idioma de destino, modo de segmentação (Parágrafos/Sentenças, padrão Parágrafos) e o campo opcional "Contexto fixo da obra".
5. IF o usuário confirmar a criação sem preencher o nome THEN the system SHALL exibir a mensagem "O nome do projeto é obrigatório" e NÃO criar o projeto.
6. IF o campo "Contexto fixo da obra" estiver vazio THEN the system SHALL permitir a criação do projeto mesmo assim (campo opcional).
7. WHEN o usuário preenche os campos obrigatórios e confirma THEN the system SHALL criar o projeto e adicioná-lo à lista "Projetos".
8. WHEN o usuário cria um projeto THEN the system SHALL apresentar a opção de importar um dicionário e/ou uma memória de tradução.
9. IF o usuário NÃO adicionar dicionário e/ou memória de tradução ao criar o projeto THEN the system SHALL gerar automaticamente um dicionário vazio e/ou uma memória de tradução vazia vinculados ao projeto.
10. WHEN o usuário cria um NOVO projeto e escolhe reutilizar dicionário/memória THEN the system SHALL exibir a lista de dicionários e memórias de tradução dos OUTROS projetos para seleção.
11. WHEN o usuário seleciona um dicionário ou uma memória de tradução de outro projeto THEN the system SHALL vincular o recurso selecionado ao novo projeto.
12. WHEN o usuário, dentro de um projeto, escolhe "Importar capítulo" e seleciona um arquivo `.txt` THEN the system SHALL ler o arquivo e abrir o Editor com o capítulo segmentado.
13. WHEN o sistema importa um capítulo THEN the system SHALL criar o capítulo vinculado ao projeto e persistir os segmentos no SQLite.
14. IF o arquivo `.txt` estiver vazio (0 bytes ou apenas espaços em branco) THEN the system SHALL exibir mensagem de erro e NÃO criar o capítulo.
15. IF o arquivo `.txt` contiver 1 único parágrafo THEN the system SHALL criar 1 segmento.
16. IF o `.txt` contiver parágrafos separados por uma linha em branco THEN the system SHALL criar 1 segmento por parágrafo (ex.: `"Parágrafo A\n\nParágrafo B"` → 2 segmentos).
17. IF o `.txt` contiver quebras de linha simples dentro de um parágrafo THEN the system SHALL manter o parágrafo como 1 segmento único (ex.: `"Linha 1\nLinha 2"` → 1 segmento).
18. WHEN o usuário abre um capítulo THEN the system SHALL exibir o Editor em três colunas (segmentos, área de trabalho, apoio), com ORIGINAL acima de TRADUÇÃO na área de trabalho (AD-018).
19. WHILE o Editor está aberto the system SHALL manter o segmento de origem em modo somente leitura.
20. WHILE o Editor exibe um capítulo the system SHALL mostrar, na barra de segmentos, o original e a tradução de cada segmento como contexto vizinho (AD-018).
21. WHEN o usuário seleciona uma linha da barra de segmentos THEN the system SHALL carregar aquele segmento na área de trabalho pelo mesmo caminho de Anterior/Próxima, com flush antes de trocar (AD-018).
22. WHEN o usuário digita no campo de destino THEN the system SHALL atualizar o texto do segmento atual em tela e agendar o autosave.
23. WHEN o usuário digita no segmento de destino THEN the system SHALL agendar a gravação via `AutosaveCoordinator` com debounce de 1500 ms.
24. WHEN o debounce expira sem nova digitação THEN the system SHALL gravar o segmento atual e exibir o hint visual "Salvo".
25. WHEN o usuário navega para o segmento anterior ou próximo THEN the system SHALL executar flush (gravar sem esperar o debounce) das alterações pendentes do segmento atual, se houver, e então exibir o segmento seguinte.
26. WHEN o usuário navega entre segmentos, fecha o aplicativo ou aciona a tradução via LLM THEN o `AutosaveCoordinator` SHALL executar flush imediato sem esperar o debounce.
27. WHEN o usuário aciona a tradução via LLM THEN the system SHALL gravar o segmento atual antes de iniciar a chamada à LLM.
28. WHEN o usuário fecha o aplicativo normalmente THEN the system SHALL executar flush final de todos os segmentos com alterações pendentes antes de encerrar.
29. WHILE houver alteração não salva the system SHALL exibir o hint visual "Salvando…".
30. IF o autosave falhar THEN the system SHALL exibir o hint "Erro ao salvar" e manter o texto no editor.
31. The system SHALL permitir ao usuário configurar o debounce do autosave nas preferências entre 500 ms e 2000 ms.
32. IF o usuário informar um debounce fora de 500–2000 ms THEN the system SHALL rejeitar o valor e manter o valor anterior.
33. WHEN o aplicativo é encerrado abruptamente (crash/kill) THEN, ao reabrir, the system SHALL recuperar todos os segmentos persistidos, perdendo no máximo os 2 segundos de digitação não salvos.
34. IF o usuário já navegou para fora de um segmento (flush executado) THEN o segmento navegado SHALL estar persistido de forma íntegra ao reabrir (nenhum segmento navegado fica inconsistente).
35. The system SHALL representar o status de cada segmento com um dos valores `empty`, `draft`, `translated`, `needs_review`, `approved`.
36. WHEN o sistema importa um capítulo THEN the system SHALL criar cada segmento com status `empty` (destino vazio).
37. WHEN o usuário digita texto em um segmento de destino vazio THEN the system SHALL mudar o status para `draft`.
38. IF o usuário limpar o texto de destino de um segmento THEN the system SHALL voltar o status para `empty`.
39. WHEN o usuário altera o status de um segmento pelo controle de status THEN the system SHALL persistir o novo status (`draft`/`translated`/`needs_review`/`approved`).
40. WHILE o Editor exibe um capítulo the system SHALL exibir uma barra e um percentual de progresso = (segmentos com status ∈ {`translated`, `approved`} ÷ total de segmentos) × 100, arredondado para baixo.
41. IF o capítulo tiver 0 segmentos THEN the system SHALL exibir progresso 0%.
42. WHEN o usuário pressiona Ctrl+Z após editar o segmento THEN the system SHALL desfazer a última edição no segmento atual (pilha em memória).
43. WHEN o usuário pressiona Ctrl+Y (ou Ctrl+Shift+Z) THEN the system SHALL refazer a última edição desfeita.
44. WHILE o autosave grava o segmento the system SHALL preservar a pilha de undo/redo em memória e gravar apenas o segmento atual (sem limpar o histórico).
45. WHEN o usuário navega para outro segmento THEN the system SHALL reiniciar a pilha de undo/redo para o novo segmento.
46. WHEN o usuário alterna para o modo escuro THEN the system SHALL aplicar o tema escuro a toda a interface.
47. WHEN o usuário alterna para o modo claro THEN the system SHALL aplicar o tema claro a toda a interface.
48. IF o usuário nunca escolheu um tema THEN the system SHALL usar o tema do sistema operacional.
49. WHEN o usuário escolhe o tema claro ou escuro THEN the system SHALL persistir a escolha e reaplicá-la na próxima abertura.

### S2: Segmentação por sentenças e formatação inline (tags)

O usuário escolhe segmentação por parágrafos (padrão) ou por sentenças; importa/exporta `.txt` e
`.docx` preservando formatação pelas tags `<b>/<i>/<u>` (com `<`/`>` literais escapados
`&lt;`/`&gt;`), edita a formatação pela barra de ferramentas, e a exportação valida o pareamento
das tags.

**Acceptance Criteria**

1. WHEN o usuário cria/edita um projeto THEN the system SHALL oferecer o modo de segmentação com as opções "Parágrafos" (padrão) e "Sentenças".
2. WHEN o usuário define segmentação "Parágrafos" THEN the system SHALL dividir o texto importado em 1 segmento por parágrafo.
3. WHEN o usuário define segmentação "Sentenças" THEN the system SHALL dividir o texto importado em 1 segmento por sentença.
4. IF o texto contiver `"A primeira frase. A segunda frase."` THEN, em modo sentenças, the system SHALL criar 2 segmentos.
5. IF o texto contiver uma abreviação comum (ex.: `"Sr. Silva chegou. Depois saiu."`) THEN, em modo sentenças, the system SHALL manter "Sr." na mesma sentença (não quebrar no ponto da abreviação).
6. IF o texto contiver um número decimal (ex.: `"custou 3.14 reais."`) THEN, em modo sentenças, the system SHALL manter "3.14" na mesma sentença (1 segmento, sem quebrar no ponto).
7. IF a sentença terminar com "?" ou "!" (ex.: `"O quê?!"`) THEN the system SHALL tratar "?"/"!" como fim de sentença.
8. IF o texto terminar sem pontuação final (ex.: `"Fim do texto"`) THEN the system SHALL criar 1 segmento com esse texto.
9. WHEN o sistema importa um arquivo `.docx` THEN the system SHALL extrair o texto por parágrafo e converter negrito/itálico/sublinhado para as tags `<b></b>`, `<i></i>` e `<u></u>`.
10. IF o `.docx` contiver um trecho em negrito (ex.: "casa") THEN the system SHALL importar como `<b>casa</b>`.
11. IF o `.docx` contiver formatação não suportada (ex.: tachado, sobrescrito, subscrito) THEN the system SHALL preservar o texto e descartar essa formatação.
12. WHEN o sistema importa um arquivo `.txt` THEN the system SHALL tratar o conteúdo como texto puro (sem aplicar formatação).
13. IF o texto armazenado contiver `<` ou `>` literal THEN the system SHALL armazená-lo escapado como `&lt;` e `&gt;` (ex.: `"1 < 2"` → `"1 &lt; 2"`).
14. WHEN o usuário seleciona um trecho no campo de destino e clica em "Negrito" THEN the system SHALL envolver o trecho com `<b>…</b>`.
15. WHEN o usuário seleciona um trecho e clica em "Itálico" THEN the system SHALL envolver o trecho com `<i>…</i>`.
16. WHEN o usuário seleciona um trecho e clica em "Sublinhado" THEN the system SHALL envolver o trecho com `<u>…</u>`.
17. WHEN o usuário seleciona um trecho já em negrito e clica em "Negrito" THEN the system SHALL remover as tags `<b>…</b>` do trecho (comportamento toggle).
18. WHEN o usuário escolhe "Exportar" THEN the system SHALL oferecer os formatos `.txt` e `.docx`.
19. WHEN o usuário exporta um capítulo THEN the system SHALL validar que todas as tags `<b>`, `<i>`, `<u>` estão pareadas e aninhadas corretamente (cada abertura tem o fechamento correspondente, na ordem correta).
20. IF a validação encontrar uma tag não pareada (ex.: `<b>texto</i>`) THEN the system SHALL bloquear a exportação e listar o segmento com o erro.
21. IF todas as tags estiverem válidas THEN the system SHALL permitir a exportação.
22. WHEN o usuário exporta para `.txt` THEN the system SHALL produzir texto puro: remover as tags `<b>/<i>/<u>` e converter `&lt;`/`&gt;` de volta para `<`/`>`.
23. WHEN o usuário exporta para `.docx` THEN the system SHALL aplicar a formatação (negrito, itálico, sublinhado) e converter `&lt;`/`&gt;` para `<`/`>` literais.
24. IF o usuário importar um `.docx` com negrito/itálico/sublinhado e exportar para `.docx` sem editar THEN the system SHALL preservar a formatação (roundtrip sem perda).
25. The system SHALL ler/gerar o `.docx` usando a biblioteca `DocumentFormat.OpenXml` versão 3.5.

### S3: Dicionário de termos e Memória de Tradução (sugestões)

O tradutor gerencia termos no dicionário e recebe sugestões (Jaro-Winkler) e matches da TM
(dois estágios: FTS5 trigram → N-Gram/Levenshtein), com threshold configurável.

**Acceptance Criteria**

1. The system SHALL permitir criar um termo no dicionário do projeto com os campos `source` (obrigatório), `target` (obrigatório) e `note` (opcional), persistindo-o como `GlossaryEntry` associado ao `Project` atual no SQLite.
2. The system SHALL permitir listar, editar e excluir qualquer `GlossaryEntry` do projeto atual, exigindo confirmação do usuário antes de excluir.
3. WHEN o usuário edita ou abre um segmento THEN the system SHALL comparar cada termo `source` do dicionário com o texto do segmento de origem e sugerir o `target` correspondente quando o Jaro-Winkler for `>= threshold` (default `0.85`, faixa válida `0.80–0.90`).
4. IF o termo do dicionário ou o trecho comparado tiver comprimento `<= 3` caracteres THEN the system SHALL exigir Jaro-Winkler `>= 0.90` para sugerir.
   - Ex.: `cão` vs `cai` (≈ 0.77) → não sugere; `cão` vs `cão` (1.0) → sugere; threshold configurado 0.90 → termo de 4+ chars com score 0.85 não sugere.
5. WHEN o usuário solicita tradução de um segmento THEN the system SHALL executar o Estágio 1 consultando a FTS5 com tokenizador `trigram` sobre `TmUnit.source` para gerar candidatos, e o Estágio 2 calculando em C# a pontuação final por N-Gram (similaridade Jaccard ou Cosine), usando Levenshtein normalizado como fallback.
6. IF o score de um candidato for `= 1.0` (match exato) THEN the system SHALL reutilizar o `target` do `TmUnit` diretamente, sem depender do threshold de sugestão.
7. IF `score >= threshold` THEN the system SHALL sugerir o segmento da TM; IF `score < threshold` THEN the system SHALL não sugerir.
   - Ex.: score 0.70 → sugere (threshold 0.70); score 0.699 → não sugere; threshold configurado 0.85 → só score ≥ 0.85 sugere; score 0.0 → sem sugestão.
8. The system SHALL armazenar o threshold da TM como configuração por projeto, com default `0.70` e faixa válida `0.30–1.00` (30%–100%); um valor fora da faixa SHALL ser rejeitado com mensagem, sem alterar o valor vigente.
9. The system SHALL exibir as sugestões de TM ordenadas por score decrescente, mostrando `source`, `target` e o score como percentual (ex.: `87%`).
10. WHEN o usuário importa um dicionário e/ou uma memória de tradução em um projeto existente THEN the system SHALL inserir os registros no contexto do projeto atual, preservando a associação `Project ↔ GlossaryEntry`/`TmUnit`.
11. IF nenhum dicionário ou memória de tradução for importado na criação do projeto THEN the system SHALL criar automaticamente um dicionário e uma TM vazios associados ao projeto.

### S4: Tradução por LLM compatível com OpenAI, TM como primeiro cache, fallback MyMemory, modo offline e custo

Tradução assistida por LLM compatível com OpenAI (Endpoint customizado), TM como cache de domínio
antes da LLM, prompt em duas zonas com medição de acerto de cache, fallback MyMemory (5.000/50.000
chars/dia), modo offline, chave de API no Windows Credential Manager e custo estimado por
sessão/projeto.

**Acceptance Criteria**

1. The system SHALL permitir configurar um provedor LLM compatível com OpenAI informando os campos `provider` (nome), `endpoint` (URL base), `model` (nome do modelo) e `apiKey` (chave de API).
2. The system SHALL aceitar um `endpoint` (URL base) personalizado para qualquer provedor compatível com OpenAI (OpenAI, DeepSeek, OpenRouter, Ollama, etc.), enviando as chamadas de tradução para esse `endpoint` via `AgentFrameworkToolkit.OpenAI`.
3. The system SHALL permitir cadastrar mais de um provedor e selecionar, entre os configurados, qual é o provedor ativo para as traduções.
4. The system SHALL armazenar a chave de API no Windows Credential Manager sob o target `LiteraryTranslator/<provider>` e nunca persistir a chave no banco SQLite.
5. WHILE a tela de configuração do provedor estiver aberta, the system SHALL exibir o campo de chave de API mascarado (ex.: `••••••`) e nunca revelar o valor já salvo ao reabrir a tela.
6. WHEN o usuário salvar a configuração do provedor, THEN the system SHALL gravar a chave de API no Windows Credential Manager e limpar qualquer cópia da chave mantida em memória de trabalho após a gravação.
7. WHEN o usuário clicar em "Traduzir" num segmento, THEN the system SHALL consultar a TM por fuzzy matching antes de qualquer chamada à LLM ou ao MyMemory.
8. IF o score de similaridade da TM for igual a 1,0 (match exato), THEN the system SHALL reutilizar a tradução existente, preenchendo o segmento alvo sem chamar a LLM.
9. IF o score de similaridade for maior ou igual ao threshold configurado (default 0,70) e menor que 1,0, THEN the system SHALL sugerir a tradução existente e apresentar as ações "Reutilizar", "Editar" e "Nova tradução".
10. IF o score de similaridade for menor que o threshold configurado, THEN the system SHALL chamar a LLM do provedor ativo (ou o MyMemory quando nenhuma LLM estiver configurada).
11. IF o score for 1,0 THEN the system SHALL reutilizar; IF o score for 0,85 THEN the system SHALL sugerir (0,85 ≥ 0,70); IF o score for 0,40 THEN the system SHALL chamar a LLM (0,40 < 0,70).
12. The system SHALL permitir configurar o threshold da TM entre 0,30 e 1,00, com default 0,70.
13. WHEN a TM retornar um match fuzzy alto, THEN the system SHALL exibir a sugestão de tradução acompanhada do score de similaridade em porcentagem (ex.: "85%").
14. WHEN o usuário clicar em "Reutilizar", THEN the system SHALL preencher o segmento alvo com a tradução sugerida e marcar o segmento como traduzido.
15. WHEN o usuário clicar em "Editar", THEN the system SHALL preencher o segmento alvo com a tradução sugerida e manter o cursor no campo de edição para o usuário alterar o texto.
16. WHEN o usuário clicar em "Nova tradução", THEN the system SHALL ignorar a sugestão da TM e chamar a LLM (ou o MyMemory quando aplicável).
17. The system SHALL montar o prompt da LLM em duas zonas: um prefixo estável composto por system prompt + glossário + contexto fixo da obra + instruções de estilo, e um sufixo variável composto pelo segmento atual + instrução pontual.
18. WHILE o mesmo projeto e o mesmo modelo estiverem em uso, the system SHALL manter o prefixo estável byte-a-byte idêntico entre chamadas consecutivas, alterando apenas o sufixo variável.
19. WHEN o usuário editar o campo "contexto adicional" do projeto e salvar, THEN the system SHALL incluir esse texto no prefixo estável do prompt a partir da próxima tradução.
20. The system SHALL permitir que o contexto adicional seja texto livre e opcional, vazio por padrão.
21. The system SHALL medir a taxa de acerto de cache da LLM lendo `usage.prompt_tokens_details.cached_tokens` da resposta bruta do provedor compatível com OpenAI.
22. The system SHALL calcular a taxa de acerto de cache como `cached_tokens ÷ prompt_tokens`, registrando o valor por chamada no registro de uso.
23. WHEN o usuário visualizar as estatísticas do projeto, THEN the system SHALL exibir a taxa de acerto de cache agregada (porcentagem) das chamadas registradas, para permitir decidir o que permanece no prefixo estável.
24. IF nenhuma LLM estiver configurada E o modo offline estiver desligado, THEN the system SHALL traduzir o segmento via MyMemory.
25. The system SHALL aplicar o limite anônimo de 5.000 caracteres por dia do MyMemory quando o usuário não fornecer e-mail.
26. The system SHALL aplicar o limite de 50.000 caracteres por dia do MyMemory quando o usuário fornecer um e-mail (`de`) nas configurações.
27. The system SHALL limitar cada requisição ao MyMemory a um parâmetro `q` de no máximo 500 bytes.
28. The system SHALL acumular a contagem de caracteres enviados ao MyMemory em uma janela diária que reinicia à meia-noite (00:00) no fuso local do usuário.
29. WHEN nenhuma LLM estiver configurada, THEN the system SHALL exibir um hint visual leve indicando que a tradução está usando o MyMemory.
30. WHEN o uso diário do MyMemory atingir 80% do limite vigente (4.000 dos 5.000, ou 40.000 dos 50.000 caracteres), THEN the system SHALL exibir um hint visual leve indicando que o limite diário está se esgotando.
31. WHEN o limite diário do MyMemory for atingido, THEN the system SHALL exibir um aviso e não enviar novas requisições até o contador reiniciar.
32. WHILE o modo offline estiver ativo, the system SHALL desabilitar tanto a LLM quanto o fallback MyMemory, não realizando nenhuma chamada HTTP a provedores de tradução.
33. WHEN o usuário clicar em "Traduzir" em modo offline em um segmento sem match na TM, THEN the system SHALL exibir uma mensagem informando que a tradução não está disponível offline, sem realizar chamada de rede.
34. The system SHALL estimar o custo de LLM como `input_tokens × preço_por_1M_input + output_tokens × preço_por_1M_output`, usando `usage.prompt_tokens` e `usage.completion_tokens` da resposta.
35. The system SHALL permitir configurar, por modelo, o preço por 1 milhão de tokens de entrada (input) e o preço por 1 milhão de tokens de saída (output).
36. The system SHALL acumular o custo estimado de LLM por sessão e por projeto, em um `UsageRecord` vinculado ao projeto.
37. WHEN o usuário visualizar as estatísticas do projeto, THEN the system SHALL exibir o custo estimado acumulado por sessão e por projeto, na mesma moeda do preço configurado.
38. IF a chamada à LLM falhar (HTTP não-2xx ou chave de API inválida), THEN the system SHALL exibir a mensagem de erro e não gravar um segmento alvo vazio.

### S5: Interoperabilidade TMX/TBX, backup e migração de projeto

Importa/exporta a memória de tradução (TMX 1.4b) e o dicionário (TBX v2), faz backup automático
diário e manual, e migra o projeto completo entre máquinas via `.ltrproj`.

**Acceptance Criteria**

1. The system SHALL importar memória de tradução de um arquivo TMX 1.4b (raiz `<tmx>` com `<header>/<body>/<tu>/<tuv>/<seg>`) usando System.Xml, criando um `TmUnit` com `source`/`target` para cada `<tu>`.
2. The system SHALL exportar a memória de tradução para TMX 1.4b válido, com `<header>` obrigatório contendo `creationtool="LiteraryTranslator"`, `segtype`, `o-tmf`, `srclang` e `datatype`, e um `<tu>` por `TmUnit` com `<tuv xml:lang>` de origem e de destino.
3. The system SHALL importar dicionário de termos de um arquivo TBX v2 (martif/TBX-Basic: `<martif>/<termEntry>/<langSet>/<tig>/<term>`) usando System.Xml, criando um `GlossaryEntry` por `<termEntry>`.
4. The system SHALL exportar o dicionário para TBX v2 (martif/TBX-Basic) válido, com um `<termEntry>` por `GlossaryEntry` e um `<langSet>` por idioma.
5. IF um arquivo TMX ou TBX for malformado (XML inválido) THEN the system SHALL rejeitar o arquivo, exibir erro com a posição (linha/coluna) e não importar nenhum registro (rollback total).
6. The system SHALL ler e escrever TMX/TBX exclusivamente com `System.Xml` (XmlReader/XmlWriter), sem biblioteca XML externa.
7. WHEN o usuário cria um backup manual THEN the system SHALL gravar `project.db` (após checkpoint do WAL) e `settings.json` no destino escolhido, com nome contendo identificador do projeto e timestamp (ex.: `project-1-2026-11-30T230230.db`).
8. The system SHALL executar backup automático do banco com cópia diária na pasta configurável: exatamente uma cópia por dia por projeto; se a aplicação não estiver ativa no horário previsto, SHALL executar no próximo início quando a última cópia tiver mais de 24 h.
9. WHEN o usuário restaura um backup THEN the system SHALL validar o arquivo via `PRAGMA integrity_check` (= `ok`) antes de substituir o banco ativo e recarregar o projeto.
10. The system SHALL exportar o projeto completo como `.ltrproj`, um zip contendo obrigatoriamente `project.db` e `settings.json`, e opcionalmente `*.tmx`/`*.tbx`.
11. WHEN o usuário importa um `.ltrproj` THEN the system SHALL abrir o zip, verificar a presença de `project.db` e `settings.json`, e rejeitar o arquivo com mensagem se qualquer um estiver ausente ou o banco falhar no `PRAGMA integrity_check`.
12. The system SHALL restaurar todas as associações (capítulos, segmentos, notas, dicionário, TM e configurações) ao importar um `.ltrproj` em outra máquina, produzindo um projeto com o mesmo conteúdo do exportado.

### S6: Controle de Qualidade (QA)

Executa as cinco verificações (terminologia, números/datas, tags não pareadas, segmentos
vazios/não traduzidos, pontuação/espaçamento) sobre o capítulo e navega até cada problema.

**Acceptance Criteria**

1. WHEN o usuário clicar em "Executar QA" na barra de ferramentas do capítulo THEN the system SHALL executar as cinco verificações (terminologia, números/datas, tags não pareadas, segmentos vazios/não traduzidos, pontuação/espaçamento) sobre todos os segmentos do capítulo e exibir os resultados agrupados por categoria.
2. The system SHALL marcar inconsistência de terminologia quando um termo do glossário do projeto aparecer no target com redação diferente da entrada aprovada para aquele termo fonte, ignorando apenas diferença de maiúscula inicial.
   - Exemplo: glossário `"the moor" → "o charneco"`; target com `"o pântano"` → inconsistência; target com `"o charneco"` ou `"O charneco"` → ok.
3. The system SHALL marcar inconsistência de número quando o valor numérico do target diferir do do source após normalizar separadores de milhar (`.`/`,`) e decimal (`.`/`,`).
   - Exemplo: `1.000` vs `1,000` vs `1000` → ok (mesmo valor 1000); `10` vs `10` → ok; `1.000` vs `1.00` → inconsistência (1000 ≠ 1,00).
4. The system SHALL marcar inconsistência de data quando a data do target não corresponder à do source após normalizar `dd/MM/yyyy`, `MM/dd/yyyy` e `yyyy-MM-dd` para `yyyy-MM-dd`.
   - Exemplo: `01/02/2024` vs `2024-02-01` → ok (mesma data); `01/02/2024` vs `02/01/2024` → inconsistência (1º de fevereiro ≠ 2 de janeiro).
5. The system SHALL marcar tag não pareada quando no target houver `<b>`, `<i>` ou `<u>` de abertura sem o fechamento correspondente, fechamento sem abertura, ou abertura/fechamento em ordem cruzada.
   - Exemplo: `<b>negrito<i>itálico</b></i>` → não pareada (cruzamento); `<b>texto</b>` → ok.
6. The system SHALL tratar `&lt;` e `&gt;` como literais `<` e `>` na validação de tags, sem contá-los como abertura ou fechamento.
7. The system SHALL marcar como "vazio/não traduzido" todo segmento com target vazio (status `empty`) ou com status `draft`.
8. The system SHALL marcar problema de pontuação/espaçamento em: dois ou mais espaços consecutivos, espaço imediatamente antes de `,` `.` `;` `:` `!` `?`, e ausência de espaço após `,` `.` `;` `:`.
   - Exemplo: `"Olá , mundo"` → problema; `"Olá, mundo"` → ok; `"Olá.  mundo"` (dois espaços) → problema.
9. WHEN o usuário clicar em um item da lista de resultados de QA THEN the system SHALL selecionar o segmento correspondente no editor e posicionar o cursor no trecho com problema (ou no início do target, para segmento vazio/não traduzido).
10. IF o capítulo não tiver nenhum segmento THEN the system SHALL desabilitar o botão "Executar QA" e exibir "Nenhum segmento para verificar".

### S7: Busca, notas, estatísticas e export bilíngue

Busca global/concordance, localizar e substituir, busca na TM com contexto, notas por segmento,
estatísticas (palavras/caracteres/segmentos/% traduzido) e export bilíngue HTML/DOCX lado a lado ou
intercalado.

**Acceptance Criteria**

1. WHEN o usuário digitar um termo na caixa "Buscar" e pressionar Enter THEN the system SHALL listar as ocorrências em todos os segmentos do capítulo, cada uma com o trecho de contexto e a indicação "original" ou "traduzido".
2. The system SHALL realizar a busca global de forma case-insensitive e por substring.
   - Exemplo: buscar `"mar"` → casa com `"Maria"`, `"amar"` e `"Mar"`.
3. WHEN o usuário clicar em uma ocorrência da busca THEN the system SHALL selecionar o segmento e destacar o termo encontrado no editor.
4. The system SHALL exibir na concordance cada ocorrência com 60 caracteres de contexto antes e depois do termo, ordenadas pela posição no documento.
5. WHEN o usuário abrir "Localizar e substituir", preencher "localizar" e "substituir", escolher o escopo ("original" ou "traduzido") e clicar em "Substituir tudo" THEN the system SHALL aplicar as substituições somente no idioma escolhido e exibir "N substituições" ao final.
6. WHEN o usuário clicar em "Substituir" (uma a uma) THEN the system SHALL selecionar a próxima ocorrência e substituí-la somente após o usuário confirmar.
7. IF o usuário clicar em "Substituir tudo" com o campo "localizar" vazio THEN the system SHALL exibir "Informe o texto a localizar" e não alterar o documento.
8. WHEN o usuário digitar um termo na busca da Memória de Tradução e pressionar Enter THEN the system SHALL listar as entradas da TM cujo source ou target contenha o termo, mostrando source, target e até 100 caracteres de contexto ao redor do termo, ordenadas por score de similaridade decrescente, até o limite de 50 resultados.
9. WHEN o usuário clicar em "Adicionar nota" em um segmento THEN the system SHALL abrir um campo de texto e salvar a nota vinculada ao segmento, com data/hora e autor.
10. WHEN o usuário abrir um segmento que possui nota THEN the system SHALL exibir um indicador visual no segmento e listar suas notas da mais recente para a mais antiga.
11. WHEN o usuário marcar uma nota como "resolvida" ou excluí-la THEN the system SHALL atualizar seu estado (resolvida/pendente) ou removê-la, refletindo imediatamente na lista e no indicador do segmento.
12. The system SHALL calcular e exibir, por capítulo, a contagem total de segmentos, e a contagem de palavras (tokens separados por espaço) e de caracteres do original e do traduzido, ignorando as tags `<b>`, `</b>`, `<i>`, `</i>`, `<u>`, `</u>` e os escapes `&lt;`/`&gt;`.
    - Exemplo: target `"Olá <b>mundo</b>"` → 2 palavras e 9 caracteres (Olá + mundo).
13. The system SHALL calcular o "% traduzido" como (segmentos `translated` + `approved`) ÷ total de segmentos, exibido como percentual inteiro arredondado para baixo.
    - Exemplo: 10 segmentos com 6 `translated` e 1 `approved` → 70%; 3 de 7 → 42% (42,857 → 42).
14. WHEN o usuário escolher "Exportar bilíngue" → HTML → modo "lado a lado" THEN the system SHALL gerar um arquivo `.html` com os segmentos em duas colunas (original | tradução).
15. WHEN o usuário escolher "Exportar bilíngue" → HTML → modo "intercalado" THEN the system SHALL gerar um arquivo `.html` com cada par original/tradução empilhado verticalmente por segmento.
16. WHEN o usuário escolher "Exportar bilíngue" → DOCX → modo "lado a lado" THEN the system SHALL gerar um arquivo `.docx` (DocumentFormat.OpenXml 3.5) com uma tabela de duas colunas (original | tradução), uma linha por segmento.
17. WHEN o usuário escolher "Exportar bilíngue" → DOCX → modo "intercalado" THEN the system SHALL gerar um arquivo `.docx` com cada segmento original seguido do traduzido em parágrafos alternados, com rótulo de idioma.
18. The system SHALL, em ambos os formatos de export (HTML e DOCX), converter a formatação inline: `<b>`→negrito, `<i>`→itálico, `<u>`→sublinhado, e `&lt;`/`&gt;`→`<`/`>` literais.
19. IF houver tag não pareada em algum segmento THEN the system SHALL bloquear a exportação bilíngue e exibir a lista dos segmentos com tag não pareada, sem gerar o arquivo.
20. IF o capítulo tiver 0 segmentos THEN the system SHALL desabilitar o botão "Exportar bilíngue".

### S8: Ortografia, gramática e atalhos de teclado

Verificação ortográfica em tempo real (Hunspell) com sublinhado, verificação gramatical via LLM sob
demanda, e atalhos de teclado para power users.

**Acceptance Criteria**

1. WHEN o usuário digitar no campo de tradução (target) THEN the system SHALL verificar a ortografia em tempo real com Hunspell local (WeCantSpell.Hunspell) e sublinhar em vermelho as palavras não reconhecidas pelo dicionário do idioma alvo.
2. The system SHALL usar o dicionário Hunspell do idioma alvo na verificação ortográfica; IF o dicionário desse idioma não estiver instalado THEN the system SHALL exibir "Dicionário de <idioma> não instalado" e não sublinhar palavras.
3. WHEN o usuário clicar com o botão direito sobre uma palavra sublinhada THEN the system SHALL exibir um menu de contexto com até 5 sugestões de correção e a opção "Adicionar ao dicionário".
4. IF o texto editado for uma tag de formatação (`<b>`, `<i>`, `<u>`, `&lt;`, `&gt;`) THEN the system SHALL ignorá-la na verificação ortográfica.
5. WHEN o usuário clicar em "Verificar gramática" THEN the system SHALL enviar o texto do target à LLM configurada e exibir as sugestões gramaticais retornadas.
6. IF o usuário clicar em "Verificar gramática" sem LLM configurada ou em modo offline THEN the system SHALL exibir "Verificação gramatical indisponível" e não enviar nenhum texto.
7. The system SHALL executar a verificação gramatical somente sob demanda ("Verificar gramática"); a digitação SHALL acionar apenas a verificação ortográfica, nunca a gramatical.
8. WHEN o usuário pressionar `Ctrl+S` THEN the system SHALL disparar o flush imediato do autosave do segmento atual, ignorando o debounce (1500 ms).
9. WHEN o usuário pressionar `Ctrl+Enter` THEN the system SHALL solicitar a tradução do segmento atual (TM → LLM → MyMemory, nessa ordem).
10. WHEN o usuário pressionar `Ctrl+F` THEN the system SHALL focar o campo de busca global.
11. WHEN o usuário pressionar `Ctrl+H` THEN the system SHALL abrir a ferramenta "Localizar e substituir".
12. WHEN o usuário pressionar `Ctrl+K` THEN the system SHALL executar a verificação de QA do capítulo.
13. WHEN o usuário pressionar `Alt+Down` THEN the system SHALL navegar para o próximo segmento do capítulo, com flush do autosave do segmento atual.
14. WHEN o usuário pressionar `Alt+Up` THEN the system SHALL navegar para o segmento anterior do capítulo, com flush do autosave do segmento atual.

(Ctrl+Z/Ctrl+Y de undo/redo já estão definidos em S1.)

## Out of scope

| Excluded | Why |
| --- | --- |
| Suporte a RTL e CJK | o pedido marca "para uma versão futura"; AvaloniaEdit não suporta RTL e tem IME/CJK parcial |
| Colaboração / revisor (exportar e importar feedback) | decisão do usuário: versão futura |
| Provedores Anthropic e Gemini | decisão do usuário: MVP só OpenAI-compatible; a arquitetura de prompt em 2 zonas já fica pronta |
| Heads Web/Android/iOS | decisão do usuário: desktop Windows primeiro |
| Criptografia do banco inteiro (SQLCipher) | decisão do usuário: chaves no Credential Manager; conteúdo do banco sem criptografia |
| Editor WYSIWYG de formatação | decisão do usuário: tags inline no AvaloniaEdit |

## Assumptions

| Assumption | Chosen default | Rationale | Confirmed? |
| --- | --- | --- | --- |
| Idioma da interface | pt-BR (strings em recursos, i18n-ready) | idioma do usuário | y |
| Plataforma alvo | desktop Windows primeiro | estrutura multi-project pronta para Linux/macOS depois | y |
| Guarda de chaves de API | Windows Credential Manager; banco sem criptografia | sem dependência nativa; dados sensíveis fora do DB | y |
| Provedores de LLM no MVP | OpenAI-compatible apenas | "inicialmente ... OpenAI" | y |
| Export bilíngue | HTML primeiro, depois DOCX (ambos) | HTML sem dependência; DOCX via Open XML SDK | y |
| Formatos de importação | TXT + DOCX | manuscritos chegam em .txt/.docx | y |
| Verificação ortográfica/gramatical | Hunspell local (erros de digitação) + LLM sob demanda (gramática) | atende "hint visual de digitação" em tempo real | y |
| Colaboração/revisor | fora do MVP | decisão do usuário | y |
| Dependências adicionais | lista do door 7 | regra do pedido: perguntar nova stack | y |
| Formatação inline no editor | tags `<b>/<i>/<u>` no AvaloniaEdit | casa com "validação de tags" | y |
| Nome do gerenciador | "Projetos" (renomeável) | o pedido deixou o nome a definir | n |
| Segmentação padrão | parágrafos; sentenças opcionais por projeto | "separa em parágrafos como padrão" | y |
| Threshold TM / dicionário | TM default 0.70 (30–100%); Jaro-Winkler default 0.85 (0.80–0.90) | configurável; 70% é default de mercado (Trados) | n |
| Debounce do autosave | 1500 ms (configurável 500–2000 ms) | dentro de "1–2 s" e garante perda ≤2 s (critério 33) | n |
| Escopo da formatação rica | negrito/itálico/sublinhado (sem strikethrough/sub/sup no MVP) | mínimo para preservação | n |
| Segmento fonte | somente leitura no editor | padrão de CAT tool | n |
| Custo de LLM | preço por 1M tokens configurado por modelo; custo = tokens × preço | provedores compatíveis têm preços variados | n |
| Versão do Avalonia | 12.2 (estável atual) | pesquisa; 12 é a linha que recomenda .NET 10 | n |

**Open questions:** none - todas as decisões de produto foram perguntadas e respondidas acima.

## Differences from the source

None - não há captures ou frames; o pedido em texto é a única fonte.

## Sources

- request.md - binding - o pedido integral do usuário
- Pesquisas de referência (não vinculantes, apenas fatos): Avalonia/AvaloniaEdit (docs.avaloniaui.net), AgentFrameworkToolkit (github.com/rwjdk/agent-framework-toolkit), MyMemory (mymemory.translated.net/doc), SQLite FTS5 (sqlite.org/fts5.html), TMX/TBX (gala-global.org, tbxinfo.net), Open XML SDK (learn.microsoft.com), Credential Manager/DPAPI (learn.microsoft.com)
