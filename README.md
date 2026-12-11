# LiteraryTranslator

Ferramenta desktop para tradução literária, construída com **Avalonia 12** sobre **.NET 10**.

## Estado

S1 implementado (projeto, capítulo, editor, autosave) e uma primeira fatia de S2/S3/S6 já na interface:
formatação inline por tags, estação de trabalho com memória de tradução, dicionário e QA por segmento.
O estado exato e as pendências de aceitação ficam em [`.specs/STATE.md`](.specs/STATE.md).

### O que já funciona

- Persistência em SQLite com `journal_mode=WAL`, `synchronous=NORMAL` e `busy_timeout=5000`; schema com FTS5 `trigram` (`tm_units_fts`, external content + triggers).
- Projetos e capítulos: criação com idiomas, segmentação (parágrafos/sentenças) e contexto fixo da obra; **vincular** dicionário e/ou TM de outro projeto (recurso compartilhado); **importar vários arquivos** TMX/TBX na criação; cada projeto sempre tem dicionário/TM (vazios se nada for escolhido).
- Importação de capítulo `.txt`/`.docx`: dividido em parágrafos (padrão) ou sentenças, abrindo o editor; no `.docx`, negrito/itálico/sublinhado viram `<b>`/`<i>`/`<u>`.
- **Estação de trabalho em três colunas**: barra de segmentos (status, original e tradução) à esquerda, área de trabalho ao centro, apoio à direita. Selecionar uma linha, "Anterior" e "Próxima" usam o mesmo caminho, com flush do autosave antes de trocar de segmento.
- **Barra do capítulo enxuta**: `⋯` guarda importar capítulo (`.txt`/`.docx`), importar dicionário/TM (TMX/TBX) e exportar (`.txt`/`.docx`) com os atalhos `Ctrl+O`, `Ctrl+E` e `Ctrl+Shift+E`; `⚙` abre as preferências do projeto (debounce, segmentação, threshold da TM e do dicionário) em flyout. O rodapé mostra só estado: contador, progresso, "Salvo" e STATUS.
- **Memória de tradução** em dois estágios: o match exato é buscado antes; a FTS5 `trigram` gera candidatos e o score final vem de N-Gram (Jaccard) com Levenshtein normalizado; cada sugestão mostra o percentual e a ação **Usar**, que preenche o destino pelo mesmo caminho de edição (autosave/undo). O threshold é por projeto (30%–100%, padrão 70%, AD-017).
- **Interoperabilidade TMX/TBX**: exportação da memória (TMX 1.4b) e do dicionário (TBX-Basic) com roundtrip; a importação já existente; XML inválido informa linha/coluna e não grava nada.
- **Backup e migração**: snapshot por projeto + `settings.json`, backup manual/diário, restauração validada por `PRAGMA integrity_check` e `.ltrproj` (zip com o banco, settings e TMX/TBX opcionais).
- **Tradução assistida**: TM → LLM (OpenAI-compatível) → MyMemory; ações **Reutilizar** / **Editar** / **Nova tradução**, modo offline, cota diária do MyMemory, custo e cache por projeto/sessão. A chave fica no Windows Credential Manager; o provedor e o contexto adicional são editáveis (janela **Provedores** e `⚙`).
- **Dicionário**: casamento dos termos do glossário contra o original com Jaro-Winkler (threshold por projeto, 80%–90%, padrão 85%; 90% para termos de até 3 caracteres), exibindo original → equivalente; **Gerenciar** abre a janela de termos (criar, editar e excluir com confirmação).
- **QA por segmento e do capítulo**: alvo vazio ou rascunho, número com milhar normalizado, datas normalizadas (`01/02/2024` ≠ `02/01/2024`), tags cruzadas, espaço antes/depois de pontuação (sem falso positivo em `1,000`/`10:30`) e termo de glossário não usado por palavra inteira. Cada aviso é clicável; o botão **Executar QA** roda o capítulo inteiro e agrupa os resultados por categoria.
- **Formatação inline**: B/I/U envolvem (ou alternam) a seleção em `<b>`, `<i>`, `<u>` (persistido como tag, conforme AD-001); importação e exportação `.txt`/`.docx` convertem e validam as tags; segmentos ainda não traduzidos exportam o original.
- Autosave: debounce configurável no editor (500, 1000, 1500 ou 2000 ms; padrão 1500) + flush ao navegar/fechar. O retry (3 tentativas, 2 s) é assíncrono; o flush síncrono ao fechar/sair é de uma tentativa e não bloqueia a UI. O hint mostra "Salvando…" enquanto há alteração pendente e "Salvo" após gravar.
- Status de segmento (Vazio, Rascunho, Traduzido, Revisar, Aprovado), barra e percentual de progresso (arredondado para baixo).
- Undo/redo em memória por segmento (Ctrl+Z / Ctrl+Y / Ctrl+Shift+Z), convivendo com o autosave.
- **Notas por segmento**: adicionar, resolver/reabrir e excluir, com autor/data; indicador na lista de segmentos e painel NOTAS no editor.
- **Busca no capítulo**: flyout no toolbar ou `Ctrl+F`, ocorrências com 60 caracteres de contexto e indicação original/traduzido; clicar seleciona o segmento e destaca o termo no editor.
- **Localizar e substituir**: flyout no toolbar ou `Ctrl+H`, escopo original/traduzido, "Substituir tudo" com contagem e "Substituir" uma a uma com confirmação.
- **Atalhos do editor**: `Ctrl+S` (flush), `Ctrl+Enter` (traduzir), `Ctrl+K` (QA), `Ctrl+F`/`Ctrl+H` (busca/replace) e `Alt+↑`/`Alt+↓` (navegar com flush), disponíveis em todo o editor.
- **Verificação gramatical**: botão “Gramática” envia o target à LLM configurada e mostra as sugestões; offline/sem provedor responde “Verificação gramatical indisponível”.
- **Ortografia**: sublinhado vermelho no target via Hunspell (dicionários em `%LocalAppData%\LiteraryTranslator\Dictionaries`), menu de contexto com até 5 sugestões e “Adicionar ao dicionário”. O par do idioma de destino é baixado na criação do projeto (pt-BR/en-US; falha → **Importar…** na tela de Projetos); sem dicionário, avisa e não sublinha.
- **Busca na TM**: procura em source/target, contexto de até 100 caracteres, score decrescente (50 resultados) e "Usar" para aplicar a tradução.
- **Estatísticas do capítulo**: segmentos, palavras e caracteres do original e da tradução (sem tags) e % traduzido.
- **Export bilíngue**: HTML ou DOCX, lado a lado ou intercalado, com formatação inline, bloqueio de tags não pareadas e desabilitado com 0 segmentos.
- **Design system em tokens** (superfícies, tinta, acento, hairlines, tipografia, espaçamento 4pt, raio) com variantes clara/escura; o Fluent segue o tema e o acento do produto. O nome do projeto aberto aparece na barra, junto do estado do tema.

### O que ainda não existe



- Chrome de janela próprio: a barra de título é a do sistema (AD-013).

## Requisitos

- .NET SDK 10 (alvo `net10.0`; o build foi validado com SDK 11.0.100).
- Acesso ao NuGet na primeira restauração (Avalonia 12.2, CommunityToolkit.Mvvm, Microsoft.Data.Sqlite, xUnit).

## Compilar e rodar

```powershell
dotnet restore LiteraryTranslator.slnx
dotnet build LiteraryTranslator.slnx
dotnet run --project src/LiteraryTranslator.Desktop
```

O banco fica em `%LocalAppData%\LiteraryTranslator\library.db` (criado automaticamente).

## Testes

```powershell
dotnet test tests/LiteraryTranslator.Tests
```

261 testes na suíte principal + 3 headless: segmentação (parágrafos/sentenças, abreviações, decimais, `?!`), importação de `.txt`/`.docx`, exportação `.txt`/`.docx`, tags inline,
autosave (debounce/flush/erro/hint "Salvando…"), undo/redo, repositórios/reabertura, transições de
status, progresso (incluindo arredondamento para baixo), reuso e importação de TMX/TBX, tokenizador
FTS5 `trigram`, e a camada de consulta da estação de trabalho (similaridade de texto, busca na TM com
threshold, casamento de glossário e regras de QA) e testes de ViewModel (navegação com flush, status, QA do capítulo e debounce).

## Estrutura

```
src/
  LiteraryTranslator.Core/        # domínio, SQLite e serviços, sem UI
    Data/                         # schema, repositórios (projetos, capítulos, segmentos, TM, glossário)
    Services/                     # segmentação, importação, autosave, similaridade, glossário, QA
  LiteraryTranslator/             # UI Avalonia
    Resources/Tokens.axaml        # tokens de design (variantes clara/escura)
    Styles/                       # tipografia e estilos de controle
    Assets/Icons.axaml            # ícones (geometria Lucide, ISC)
    Views/  ViewModels/  Converters/
  LiteraryTranslator.Desktop/     # head WinExe
tests/
  LiteraryTranslator.Tests/       # xUnit
.specs/                           # plano (EARS), decisões, contrato de design e armadilhas
```

## Documentação de projeto

- [`.specs/features/literary-translator/plan.md`](.specs/features/literary-translator/plan.md) — plano congelado, critérios S1–S8.
- [`.specs/STATE.md`](.specs/STATE.md) — decisões arquiteturais (AD-NNN).
- [`.specs/DESIGN-SYSTEM.md`](.specs/DESIGN-SYSTEM.md) — tokens, classes de estilo e regras para telas novas.
- [`.specs/LESSONS.md`](.specs/LESSONS.md) — armadilhas de ambiente e de Avalonia já resolvidas.

## Notas

- Neste ambiente o build e o teste só rodaram com acesso ampliado, porque o compilador e o testhost
  usam named pipes que o sandbox bloqueia; em uma máquina normal os comandos acima rodam sem ajustes.
  Ver `.specs/LESSONS.md`.
- As capturas de tela usadas para revisar o visual ficam fora do versionamento (`.dsh/`).
- A suíte principal (261 testes) roda verde quando o testhost tem acesso ampliado; em sandbox confinado ela aborta em `Process.set_EnableRaisingEvents` (ver `.specs/LESSONS.md` §1).
- Headless (UI): `dotnet test tests/LiteraryTranslator.HeadlessTests/LiteraryTranslator.HeadlessTests.csproj` — projeto separado com xunit v3 (o pacote `Avalonia.Headless.XUnit` conflita com o xunit v2 da suíte principal).
