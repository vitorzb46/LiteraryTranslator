# LiteraryTranslator

Ferramenta desktop para tradução literária, construída com **Avalonia 12** sobre **.NET 10**.

## Estado: S1 entregue

O slice S1 (P1) está implementado e testado:

- Persistência em SQLite com `journal_mode=WAL`, `synchronous=NORMAL` e `busy_timeout=5000`.
- Gerenciador de projetos e capítulos; criação de projeto com idiomas, segmentação (parágrafos/sentenças) e contexto fixo da obra; reaproveitamento de dicionário/TM de outro projeto.
- Importação de capítulo `.txt`: dividido em parágrafos (padrão) ou sentenças, abrindo o Editor.
- Editor origem/destino lado a lado, com visualização de contexto abaixo (original ou traduzido).
- Navegação entre segmentos com flush do autosave antes de trocar.
- Autosave com debounce **configurável (500–2000 ms, padrão 1500)** + flush ao navegar e ao fechar; a perda em encerramento abrupto fica limitada a ≤ 2 s.
- Status de segmento (`Vazio`, `Rascunho`, `Traduzido`, `Revisar`, `Aprovado`) e barra de progresso.
- Undo/redo em memória por segmento, convivendo com o autosave.
- Tema claro/escuro (segue o sistema até o usuário escolher), persistido.

> A faixa do debounce foi ajustada de 500–5000 ms para **500–2000 ms** para honrar a garantia de "no máximo 2 segundos perdidos" (critérios 31/32 × 33 do plano).

## Requisitos

- .NET SDK 10 (alvo `net10.0`).
- Acesso ao NuGet na primeira restauração (Avalonia 12.2, AvaloniaEdit 12, CommunityToolkit.Mvvm, Microsoft.Data.Sqlite, xUnit).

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

Cobrem: segmentação (parágrafos/sentenças, abreviações, decimais, `?!`), importação de `.txt`, autosave (debounce/flush/erro), undo/redo, repositórios/reabertura, transições de status, progresso, reuso de dicionário/TM entre projetos e o tokenizador FTS5 `trigram`.

## Estrutura

```
src/
  LiteraryTranslator.Core/     # domínio, SQLite, serviços (testável, sem UI)
  LiteraryTranslator/          # UI Avalonia (App, Views, ViewModels)
  LiteraryTranslator.Desktop/  # head WinExe
tests/
  LiteraryTranslator.Tests/    # xUnit
.specs/                        # plano aprovado (tlc-spec-lean) e decisões (AD-NNN)
```

## Notas

- S1 usa edição de texto puro. As tags inline de formatação (`<b>/<i>/<u>`) e a barra de formatação chegam no S2, sobre o AvaloniaEdit já referenciado.
- O build deste repositório foi validado num sandbox que bloqueia pipes nomeados; em uma máquina normal os comandos acima rodam sem ajustes.
