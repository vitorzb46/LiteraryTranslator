# LiteraryTranslator

Ferramenta desktop para tradução literária, construída com **Avalonia 12** sobre **.NET 10**.

## Estado: S1 entregue

- Persistência em SQLite com `journal_mode=WAL`, `synchronous=NORMAL` e `busy_timeout=5000`; schema com FTS5 `trigram` (`tm_units_fts`, external content + triggers).
- Projetos e capítulos: criação com idiomas, segmentação (parágrafos/sentenças) e contexto fixo da obra; reutilizar dicionário/TM de outro projeto; **importar dicionário/TM de arquivo (TMX/TBX)** na criação.
- Importação de capítulo `.txt`: dividido em parágrafos (padrão) ou sentenças, abrindo o Editor.
- Editor origem/destino lado a lado, com contexto abaixo (Original/Traduzido).
- Navegação entre segmentos com flush do autosave antes de trocar; troca de capítulo e importação também dão flush.
- Autosave: debounce configurável na tela do editor (500, 1000, 1500 ou 2000 ms; padrão 1500) + flush ao navegar/fechar. O hint mostra "Salvando…" enquanto há alteração pendente e "Salvo" após gravar.
- Status de segmento (Vazio, Rascunho, Traduzido, Revisar, Aprovado), barra e percentual de progresso (arredondado para baixo).
- Undo/redo em memória por segmento (Ctrl+Z / Ctrl+Y / Ctrl+Shift+Z), convivendo com o autosave.
- Tema claro/escuro seguindo o sistema até o usuário escolher, persistido; botão "Projetos" para voltar à lista.

## Requisitos

- .NET SDK 10 (alvo `net10.0`).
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

40 testes: segmentação (parágrafos/sentenças, abreviações, decimais, `?!`), importação de `.txt`, autosave (debounce/flush/erro/hint "Salvando…"), undo/redo, repositórios/reabertura, transições de status, progresso (incluindo arredondamento para baixo), reuso e importação de TMX/TBX, e o tokenizador FTS5 `trigram`.

## Estrutura

```
src/
  LiteraryTranslator.Core/     # domínio, SQLite, serviços (testável, sem UI)
  LiteraryTranslator/          # UI Avalonia (App, Views, ViewModels)
  LiteraryTranslator.Desktop/  # head WinExe
tests/
  LiteraryTranslator.Tests/    # xUnit
.specs/                        # plano aprovado (tlc-spec-lean), decisões (AD-NNN) e review
```

## Notas

- S1 usa edição de texto puro; as tags inline `<b>/<i>/<u>` e a barra de formatação chegam no S2.
- Build validado num sandbox que bloqueia pipes nomeados; em uma máquina normal os comandos acima rodam sem ajustes.
