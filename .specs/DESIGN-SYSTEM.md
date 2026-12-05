# Design system — LiteraryTranslator

Contrato visual da aplicação. Qualquer tela nova ou refatoração de XAML segue o que está aqui; se
algo deste documento não servir, a mudança vem primeiro para cá (e para uma decisão em `STATE.md`),
depois para as views.

Última atualização: 2026-12-05 (tokens em AD-010, estação de trabalho em AD-015 e chrome de comandos em AD-020).

## Onde cada coisa vive

| Arquivo | Papel |
| --- | --- |
| `src/LiteraryTranslator/Resources/Tokens.axaml` | Tokens semânticos por `ThemeDictionaries` (Light/Dark), tipografia, espaçamento 4pt, raio, sombra, override do acento do Fluent |
| `src/LiteraryTranslator/Styles/Typography.axaml` | Base de tipo do `Window` + rampa de classes (`h1..h3`, `section`, `body`, `caption`, `metric`, `danger`, `success`) |
| `src/LiteraryTranslator/Styles/Controls.axaml` | Superfícies (`card`, `sunken`, `field`), botões (`primary`, `ghost`, `link`, `tool`), inputs, ícones, listas, progresso |
| `src/LiteraryTranslator/Assets/Icons.axaml` | `StreamGeometry` dos ícones (Lucide, ISC) |
| `src/LiteraryTranslator/Converters/StatusToBrushConverter.cs` | `SegmentStatus` → brush (o ViewModel não conhece cor) |
| `src/LiteraryTranslator/App.axaml` | Merge dos dicionários e includes dos estilos (ordem importa: Fluent, Tipografia, Controles) |

## Modelo em três camadas

1. **Primitivas** — a rampa documentada no comentário de `Tokens.axaml` (`Paper*`, `Ink*`, `Ember*`, `Moss`, `Amber`, `Crimson`). Não é usada em views.
2. **Semânticas** — as chaves da tabela abaixo. É o único vocabulário que uma view pode usar.
3. **Componente** — classes de estilo (`card`, `field`, `primary`…). Preferir classe a `Setter` local.

## Tokens semânticos

| Chave | Light | Dark | Uso |
| --- | --- | --- | --- |
| `CanvasBrush` | `#F4F0E8` | `#12100E` | fundo da página/janela |
| `PanelBrush` | `#FFFDF8` | `#1B1815` | cards, barras, inputs |
| `PanelMutedBrush` | `#EDE7DB` | `#241F1A` | campo somente-leitura, faixas |
| `PanelSunkenBrush` | `#E8E1D3` | `#15120F` | caixas dentro de card (sugestões) |
| `PanelHoverBrush` | `#F6F1E7` | `#2A241E` | hover de linhas e botões fantasma |
| `InkBrush` | `#1F1B16` | `#F3EEE5` | texto primário |
| `InkSoftBrush` | `#4A4339` | `#D5CCBE` | texto secundário, ícones em botão ghost |
| `InkMutedBrush` | `#6A6154` | `#9E9384` | legendas e rótulos de seção |
| `InkOnAccentBrush` | `#FFFBF5` | `#1A120C` | texto sobre o acento |
| `HairlineBrush` | `#D8CFBE` | `#332C25` | bordas de 1px |
| `HairlineStrongBrush` | `#B7AB96` | `#4A4034` | separadores e status "vazio" |
| `AccentBrush` | `#A34E2A` | `#DE8F63` | ação primária, foco, seleção |
| `AccentHoverBrush` / `AccentPressedBrush` | `#8F4423` / `#7A3A1E` | `#EBA07A` / `#C87A50` | estados do botão primário |
| `AccentTintBrush` | `#F3E3D8` | `#33241B` | fundo da linha selecionada |
| `DangerBrush` | `#A3352C` | `#E08C84` | erro, QA bloqueante |
| `SuccessBrush` | `#3F7A4F` | `#86C08F` | status traduzido/aprovado, mensagens de sucesso |
| `WarningBrush` | `#9A6B1B` | `#E0B25F` | status revisar, avisos de QA |

Contraste: `InkMutedBrush` sobre `CanvasBrush`/`PanelBrush` foi escurecido para ≥4.8:1 (o valor
anterior, `#7B7263`, dava ~4.0:1 e reprovava em texto pequeno). `AccentBrush` sobre branco: 5.6:1.

## Tipografia

- Família de UI: **Inter**, registrada por `.WithInterFont()` no `Program.cs`; `FontSans` aponta para ela.
- Escala: `11 / 12 / 13 / 15 / 18 / 22 / 28` (`FontSizeXs … FontSizeXxl`). Corpo de desktop = 13; texto dos editores = 15 com `LineHeight` 24.
- Classes: `h1` (28 SemiBold), `h2` (22), `h3` (18), `section` (11 SemiBold, `LetterSpacing` 0.9, `InkMutedBrush` — é o rótulo em caixa alta), `body` (15/22), `caption` (12, muted), `metric`, `danger`, `success`.
- `Window` fixa `FontFamily`, `FontSize` e `Foreground`; nada de repetir isso por tela.

## Espaçamento, raio e elevação

- Ritmo de 4pt: `Space1..Space6`, `Space8`, `Space10` (4…40; não há `Space7`/`Space9`). Telas de biblioteca usam `PaddingPage` (`24,20`); o workbench usa margem 20/16. Cards `PaddingCard` (16); campos `PaddingField` (10,8); botões `PaddingButton` (14,7).
- Raio: `RadiusSm` 6 (campos), `RadiusMd` 8 (botões), `RadiusLg` 12 (cards).
- Sombra só em diálogo (`ShadowSm`/`ShadowMd`); a hierarquia no desktop vem de hairline + superfície.

## Classes disponíveis

| Elemento | Classe | Efeito |
| --- | --- | --- |
| `Border` | `card` | `PanelBrush` + hairline + `RadiusLg` + 16 de padding |
| `Border` | `sunken` | caixa interna `PanelSunkenBrush` + `RadiusMd` |
| `Border` | `topbar` / `bottombar` | barra com hairline só no lado certo |
| `Border` | `field` / `field muted` | contorno do input; `:focus-within` troca a borda para acento; `muted` = somente leitura |
| `Button` | `primary` | fundo acento, texto `InkOnAccentBrush` (inclusive ícone) |
| `Button` | `ghost` | contorno hairline, hover `PanelHoverBrush` |
| `Button` | `link` | texto de acento, sem chrome |
| `Button` | `tool` | 32×32, sem borda, hover `PanelMutedBrush` |
| `TextBlock` | `h1`…`h3`, `section`, `body`, `caption`, `metric`, `danger`, `success` | ver tipografia |
| `Path` | `icon` / `icon small` / `icon caption-icon` | traço 1.7, `Stretch=Uniform`, herda a cor do botão |
| `ListBox` | `segments` | linhas compactas, hover e seleção com `AccentTintBrush` |

## Regras não negociáveis

1. **Nenhum hex em view.** Cor, tamanho de fonte, raio e espaçamento de layout vêm de token ou classe; constantes de um componente (ex.: `.status-dot` 6px) ficam no estilo do componente.
2. **`DynamicResource` dentro de `Styles/*.axaml`; `StaticResource` é aceitável em views** (ver `LESSONS.md` → "StaticResource em estilo incluído").
3. **Foco visível sempre.** Campo = `Border.field:focus-within`; nunca remover contorno sem substituto.
4. **Alvo de toque ≥32px** para botões de ação (`Button` base garante `MinHeight 32`); links de texto (`Button.link`) podem ser menores.
5. **Ícone só via `<Path Classes="icon" Data="{StaticResource IconX}"/>`**; nada de emoji ou glifo tipográfico.
6. **Cor de status vem do `StatusToBrushConverter`**, nunca de cor escolhida no code-behind.
7. **Toda mudança visual é verificada nos dois temas** (captura clara e escura) antes de dizer "pronto".

## Checklist para uma tela nova

1. Layout em `Grid` com colunas/linhas explícitas e `ColumnSpacing`/`RowSpacing` (existem no 12.2).
2. Superfícies com `card`/`sunken`; texto com a rampa; rótulos com `section`.
3. Ações: uma `primary` por contexto; o resto `ghost`/`link`/`tool`.
4. Estados vazios escritos (frase curta + ação), não apenas área em branco.
5. `AutomationProperties.Name` em botão só de ícone.
6. `dotnet build` limpo, depois captura clara + escura.

## Estação de trabalho do editor (AD-018)

Layout `272 | * | 344`, margem 20/16:

- **Segmentos** (esquerda): `ListBox.segments` sobre `EditorViewModel.SegmentRows`; cada linha tem bolinha de status, original, tradução e número. `SelectedRow` é duas vias e cai no mesmo caminho de `Anterior/Próxima` (`FlushNow()` antes de trocar).
- **Área de trabalho** (centro): cabeçalho do capítulo (`CAPÍTULO` + combo + `⋯` + `⚙` + Anterior/Próxima), card `ORIGINAL` (campo `muted`, somente leitura) e card `TRADUÇÃO` (`TextBox.editor` dentro de `field`, toolbar B/I/U que envolve a seleção em `<b>/<i>/<u>`), rodapé **só com estado**: contador, barra de progresso, "Salvo" e STATUS.
- **Apoio** (direita): `MEMÓRIA (TM)` com `ScoreLabel` + ação **Usar**, `DICIONÁRIO` com os termos que casam no segmento e **Gerenciar** (janela de termos), `QA` com avisos clicáveis.
- Dados: `TmRepository.Search` (match exato antes da FTS5 trigram sobre `source` → Jaccard/Levenshtein, threshold por projeto — padrão 0.70, editável no flyout `⚙` do projeto, AD-017), `GlossaryMatcher.Find` (Jaro-Winkler, threshold por projeto 0,80–0,90 / 0,90 para termos de até 3 caracteres), `SegmentQa.Check` (alvo vazio/rascunho, número com milhar normalizado, datas normalizadas, tags cruzadas, espaço antes/depois de pontuação, termo não usado por palavra inteira) e `SegmentQa.CheckChapter` (agrupa o capítulo por categoria no botão **Executar QA**).

## Alocação de comandos (AD-020)

Antes de acrescentar um controle ao workspace, classifique-o:

| Natureza | Exemplo | Onde fica |
| --- | --- | --- |
| **Estado** | progresso, "Salvo", contador, status do segmento | rodapé / barra de estado |
| **Comando ocasional do documento** | importar capítulo, importar dicionário/TM, exportar `.txt`/`.docx` | `⋯` (`Button.tool`) no cabeçalho do capítulo, com atalho quando houver |
| **Preferência do projeto** | debounce, segmentação, threshold da TM, threshold do dicionário | flyout `⚙` (`Button.tool`), com legenda quando só vale para capítulos novos |
| **Ação contextual** | Executar QA | cabeçalho do card que mostra o resultado |

Motivo: o cabeçalho quebrava em 1240px e o rodapé misturava estado com configuração. Comando de
**documento** não vai para a barra do aplicativo (lá vivem Projetos e tema, que são globais).

## Menus e flyouts

- `MenuFlyout` no `Button.Flyout` do `⋯`; os itens com atalho declaram `InputGesture` (`Ctrl+O`,
  `Ctrl+E`, `Ctrl+Shift+E`) — o texto do atalho aparece no menu e o handler fica no code-behind do
  `EditorView`.
- `Flyout` do `⚙`: o apresentador é só moldura; **o card interno é a superfície**.
- Estilos (em `Controls.axaml`):
  - `FlyoutPresenter` — `Background=Transparent`, `BorderThickness=0`, `Padding=0`.
  - `MenuFlyoutPresenter` — `PanelBrush` + `HairlineBrush` + `RadiusMd` + `Padding=4`.
- Ícone sozinho exige `ToolTip.Tip` **e** `AutomationProperties.Name`.

## Atalhos

| Atalho | Ação |
| --- | --- |
| `Ctrl+O` | Importar capítulo (`.txt`/`.docx`) |
| `Ctrl+E` | Exportar capítulo `.txt` |
| `Ctrl+Shift+E` | Exportar capítulo `.docx` |
| `Ctrl+Z` / `Ctrl+Y` / `Ctrl+Shift+Z` | Undo / redo do segmento |

B/I/U são **botões** da toolbar (sem atalho). `Ctrl+O`/`Ctrl+E`/`Ctrl+Shift+E` funcionam com foco no
editor; o texto no `MenuItem.InputGesture` é só exibição.

## Pendências de design (não são bugs)

- Barra de título nativa do sistema (AD-013) — white/cream não conversa com o canvas no tema claro.
- Placeholders do Fluent mantêm o cinza padrão (contraste baixo).
- Painel de "contexto" (vizinhos do segmento) foi absorvido pela barra de segmentos.
