# Armadilhas já pagas

Registro do que quebrou nesta máquina/projeto e como foi resolvido. Leia antes de mexer em UI,
antes de rodar build e antes de escrever script de shell. Cada item custou pelo menos uma rodada
de tentativa e erro.

Última atualização: 2026-12-07.

## 1. Build e teste neste ambiente

**Sintoma:** `dotnet build` falha com `error MSB3883: ... Access to the path '\\.\pipe\LOCAL\dotnet_…' is denied`.

**Causa:** o compilador Roslyn e o host do vstest abrem named pipes, e o sandbox `workspace-write`
do DSH os bloqueia. Não é problema de código nem de cache.

**O que resolve:** pedir aprovação para o comando com `danger-full-access` (uma vez por comando).

```powershell
dotnet build .\LiteraryTranslator.slnx -v m --nologo -m:1 -nodeReuse:false -p:UseSharedCompilation=false
dotnet test .\tests\LiteraryTranslator.Tests\LiteraryTranslator.Tests.csproj -v q --nologo -m:1 -nodeReuse:false -p:UseSharedCompilation=false
```

**Falso verde:** um build incremental sem nada a compilar retorna 0 ("Compilação com êxito") sem
compilar de fato. Não use isso como evidência; rode `-t:Rebuild` (ou edite um `.cs`) e compile com
`danger-full-access`.

**Testhost abortando:** `dotnet test` pode falhar em `Process.set_EnableRaisingEvents` com
`Win32Exception (5): Acesso negado` (o testhost não abre o handle do processo pai). Não é falha de
teste; o build continua válido.

**O que NÃO resolve:** só `-p:UseSharedCompilation=false`; só `DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER=1`;
`dotnet msbuild` em vez de `dotnet build`. Todos continuam batendo no pipe.

**Custo:** a aprovação é por chamada. Agrupe as edições e compile uma vez no fim, em vez de compilar
a cada arquivo.

**App aberto trava o build:** `MSB3027 … arquivo bloqueado por LiteraryTranslator.Desktop`. Mate o
processo antes:

```powershell
Get-Process -Name 'LiteraryTranslator.Desktop' -ErrorAction SilentlyContinue | Stop-Process -Force
```

## 2. Acentuação corrompida por round-trip de shell

**Sintoma:** `TRADUÇÃO` virou `TRADUÃ‡ÃƒO` no XAML (e a tela mostrou `MEMÃ"RIA`, `DICIONÃRIO`).
O arquivo estava correto antes; depois de um `Get-Content`/`Set-Content` ficou duplamente codificado.

**Causa:** neste shell, `Get-Content` decodifica o arquivo UTF-8 como ANSI. Prova:

```powershell
[System.IO.File]::ReadAllText($p, [System.Text.Encoding]::UTF8)  # SEGMENTAÇÃO
Get-Content $p -Raw                                              # SEGMENTAÃ‡ÃƒO
```

**Regra:** nunca reescrever arquivo com `Get-Content | Set-Content`. Use as ferramentas de escrita de
arquivo (`write`/`edit`). Se precisar de shell para manipular texto com acento:

```powershell
$text = [System.IO.File]::ReadAllText($path, [System.Text.Encoding]::UTF8)
[System.IO.File]::WriteAllText($path, $text, (New-Object System.Text.UTF8Encoding($false)))
```

**Detector de corrupção** (em `.axaml`/`.cs`): procurar os pares `Ã‡|Ã£|Ã³|Ã©|Ã¡|Ãµ|Ã§`. Não use só
`Ã` como sinal: `ÇÃO` contém `Ã` legitimamente e gera falso positivo.

## 3. Chrome próprio no Avalonia 12 — não tentar de novo sem novidade

**Contexto:** no Avalonia 11 o caminho era `SystemDecorations="Full"` +
`ExtendClientAreaChromeHints="NoChrome"`. **No 12 o `NoChrome` foi removido** ([issue #21212](https://github.com/AvaloniaUI/Avalonia/issues/21212));
o substituto é `WindowDrawnDecorations` com `ExtendClientAreaToDecorationsHint="True"`.

**Tentativa 1 — `WindowDecorations="Full"` + extend:** a barra desenha certo, mas sobram faixas de
~8px nas laterais e ~4px embaixo mostrando o desktop: o frame do DWM não pertence à superfície que o
Avalonia pinta. `DefaultShadowThickness`/`Margin={TemplateBinding ShadowThickness}` não mudou o
tamanho da janela (1256×828 com conteúdo 1240×820).

**Tentativa 2 — `WindowDecorations="None"` + extend:** a janela fica exatamente 1240×820 e sem
faixas, mas o overlay da barra é posicionado acima da janela (só as últimas ~5px aparecem) e o
conteúdo continua em y=0.

**Decisão:** AD-013 — chrome nativo até o CSD fechar. Se voltar ao assunto, comece verificando se a
12.3 mudou `WindowDrawnDecorations`/`WindowDecorations`.

**Armadilhas de XAML encontradas no caminho:**

- `ControlTheme` **não pode** ficar dentro de `<Styles>` (`AVLN3000: Unable to find suitable setter or
  adder for property Content of type Styles`). Vai em `ResourceDictionary` mesclado em `App.Resources`.
- `WindowDrawnDecorationsTemplate` não resolve com prefixo `using:Avalonia.Controls.Chrome`; use o
  namespace padrão (`xmlns="https://github.com/avaloniaui"`).
- `VerticalAlignment` importa: um `Border Height="52"` sem `VerticalAlignment="Top"` dentro do
  overlay centraliza (aparece no meio da janela).

## 4. Estilos: `StaticResource` em arquivo incluído falha em runtime

`StyleInclude`/`ResourceInclude` são carregados isoladamente antes de serem anexados ao pai; um
`StaticResource` para um token definido em **outro** arquivo não resolve ([doc](https://docs.avaloniaui.net/docs/styling/sharing-styles#troubleshooting-staticresource-not-found-in-included-styles)).

**Regra:** dentro de `Styles/*.axaml` use **`DynamicResource`** para tudo (inclusive `FontFamily`,
`Thickness`, `CornerRadius`). Em views (carregadas depois do `App.Resources`), `StaticResource` é ok.

## 5. `TextBox` do Fluent pinta o próprio fundo

**Sintoma:** no tema claro aparecia um retângulo branco dentro do card (borda dupla), mesmo com
`Background="Transparent"` no `TextBox`.

**Causa:** o template do Fluent pinta o fundo em `Border#PART_Border` (nome confirmado lendo as
strings UTF-16 do `Avalonia.Themes.Fluent.dll`).

**Correção:**

```xml
<Style Selector="TextBox /template/ Border#PART_Border">
  <Setter Property="Background" Value="Transparent" />
  <Setter Property="BorderThickness" Value="0" />
  <Setter Property="CornerRadius" Value="0" />
</Style>
```

**Foco:** com borda zerada o anel de foco vem de `Border.field:focus-within` (`:focus-within` existe em
todo `InputElement` desde o 11 — [docs](https://docs.avaloniaui.net/docs/styling/pseudoclasses)).
`Border.field.muted` marca campo somente-leitura (fundo `PanelMutedBrush`).

## 6. Conteúdo de botão e o `TextBlock` global

A rampa define `TextBlock { Foreground: InkBrush }`. Se o conteúdo do botão for um `TextBlock` (para
colocar ícone + texto), ele perde a cor do botão (texto escuro sobre o acento). Sempre que houver
`StackPanel` dentro de `Button`, cobrir com:

```xml
<Style Selector="Button.primary TextBlock"> <Setter Property="Foreground" Value="{DynamicResource InkOnAccentBrush}" /> </Style>
<Style Selector="Button.primary Path.icon"> <Setter Property="Stroke"   Value="{DynamicResource InkOnAccentBrush}" /> </Style>
```

## 7. `ListBoxItem` e arredondamento

`ListBoxItem` não expõe `CornerRadius` de forma confiável. Para a barra de segmentos, o raio e o
destaque de seleção vão no presenter do template:

```xml
<Style Selector="ListBox.segments ListBoxItem:selected /template/ ContentPresenter#PART_ContentPresenter">
  <Setter Property="Background" Value="{DynamicResource AccentTintBrush}" />
</Style>
```

O seletor descendente com `/template/` funciona; `Setter Property="Classes"` **não** funciona (não é
propriedade estilizável).

## 8. Verificação visual sem DevTools MCP

O DevTools MCP é pago e não será usado (decisão do usuário). O laço que funcionou:

1. `Get-Process`/`MainWindowHandle` para achar a janela; `GetWindowRect` para as coordenadas.
2. **`PrintWindow` devolve preto** em janela composta por GPU. Use `Graphics.CopyFromScreen` sobre o
   retângulo da janela, com `BringWindowToTop` + `SetForegroundWindow` antes (e ~1s de espera).
3. Cliques por coordenadas relativas ao canto da janela (`SetCursorPos` + `mouse_event`).
4. Confirmar estado por **pixel** em vez de confiar no clique: canvas claro `#F4F0E8` × escuro `#12100E`.
5. Ler a imagem com a ferramenta de imagem e corrigir o que aparecer.

**Mock temporário** (para proposta visual aprovada pelo usuário): criar `Views/Mock*.axaml`, abrir via
flag em `App.axaml.cs`, capturar, e **remover arquivo + flag no mesmo turno**. Conferir com
`git status` que não sobrou nada. Semear dados de apoio idem: marcar as linhas (`note='demo'` /
prefixo no texto), capturar e apagar, confirmando `0 rows removed` na segunda passada.

**O processo morre quando o comando termina.** O app iniciado dentro de um comando com
`danger-full-access` não sobrevive ao fim da chamada (job object). Lançar, clicar, capturar e matar
precisa acontecer **na mesma** chamada — não dá para "abrir numa" e "capturar noutra".

**Confirme o clique antes de concluir.** Coordenadas mudam quando a barra muda; se o menu não abriu,
recorte a região e meça em vez de repetir o clique. Prints de 160×28 ou preto significam janela
minimizada (`rect = −32000,−32000`) ou `PrintWindow` falhando — use `ShowWindow(9)` e `CopyFromScreen`.

**Recorte e amplie a região suspeita** (`Graphics.DrawImage` num bitmap maior com
`NearestNeighbor`) antes de julgar detalhe de 1px; o screenshot inteiro engana (foi assim que um
`ProgressBar` de 160px passou por 120px em duas rodadas).

## 9. Outros detalhes que economizam tempo

- `Grid.ColumnSpacing`/`RowSpacing` existem no 12.2 (usados na workbench) — não precisa de margens.
- `ProgressBar` do Fluent aplica **largura mínima** (~200px) mesmo com `Width` menor; para uma barra
  estreita declare `Width="120"` **e** `MinWidth="0"`. Foi o que destravou o rodapé (a barra empurrava
  o grupo do STATUS e o texto se sobrepunha).
- Subclasse de um controle temado (ex.: `TextBox`) precisa de
  `protected override Type StyleKeyOverride => typeof(TextBox);`. Sem isso o Fluent não encontra o
  template: o controle renderiza vazio, não mostra o texto e não recebe foco (foi o que quebrou a
  caixa de TRADUÇÃO do `EscapingTextBox`).
- `x:CompileBindings="False"` segue em todas as views. Ligar binding compilado é refatoração à parte:
  exige `x:DataType` em cada view e em cada `DataTemplate`.
- `Application.TryGetResource(key, variant, out var value)` é o jeito certo de buscar brush no
  conversor de status.
- Build incremental é rápido (~1,5s); o custo real é a aprovação, não o compilador.

## 10. MCP de documentação do Avalonia

Instalado como bundle de configuração do DSH em `.dsh/bundles/avalonia-build-mcp` (diretório ignorado
pelo git), perfil `web`, servidor hospedado `https://docs-mcp.avaloniaui.net/mcp` (read-only, sem chave).

- Tools: `mcp__avalonia__search_avalonia_docs`, `lookup_avalonia_api`, `get_avalonia_expert_rules`,
  `setup_avalonia_devtools_mcp`, `migrate_diagnostics`, `get_avalonia_licensing_info`, além das de migração WPF.
- **Custo de contexto:** `search_avalonia_docs` devolve a página inteira (uma chamada trouxe ~15k
  caracteres). Prefira `lookup_avalonia_api` para membro específico e `max_results` baixo.
- O servidor não builda, não roda e não renderiza: para preview/inspeção ele aponta para o DevTools
  MCP, que é licenciado (não usamos).
