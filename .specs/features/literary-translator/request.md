# Request

Captures: none.

Contexto:
Quero criar uma aplicação Avalonia com o objetivo de criar uma ferramenta para tradução literária. O formato do projeto é multi-project seguindo a recomendação do Avalonia.

Necessidade:
App que facilite o workflow de um tradutor.
Persistência de dados
Editor de texto no estilo "língua de origem" > "língua de destino" com uma visualização de contexto abaixo com parágrafos do texto original ou traduzido (com opção do usuário)
Separação do texto em parágrafos ou sentenças (escolha do usuário)
Dicionário de termos
Suporte à provedor LLM para tradução (escolha do usuário)
Provedores de LLM suportados: Inicialmente provedores compatíveis a OpenAI (escolha do usuário)
Suporte à contexto adicional ao prompt da aplicação (se o usuário quiser adicionar mais contexto da obra para auxiliar a LLM)
Memória de tradução com Fuzzy matching
Sugestão de palavras do dicionário
Sugestão de palavras de fuzzy matching
Autosave na tradução para evitar trabalhos perdidos com leve hint visual
Navegação no editor entre parágrafos/sentenças com autosave se houver tradução
Gerenciador de "projetos" > "capítulos".
Importação e exportação de texto; preservação de formatação do texto do usuário com barra de ferramentas de formatação no editor e validação de tags na exportação.
Interoperabilidade com TMX e TBX
Controle de qualidade (QA); Consistência de terminologia; Consistência de números e datas; Tags não pareadas; Segmentos vazios ou não traduzidos; Pontuação e espaçamento; 
Status de segmento e progresso
Notas e comentários por segmento
Busca global e concordance; Busca no texto original e no traduzido (find & replace global); busca na TM por termo, mostrando contexto; 
Undo/redo no editor; precisa conviver com o autosave (a pilha de undo fica em memória; o autosave só sobrescreve a linha atual).
Verificação ortográfica e gramatical; Integrado à LLM sob demanda do usuário; hint visual com erro de digitação.
Backup e restauração; Backup automático do banco com cópia diária em pasta configurável; Export/import de projeto completo (banco + configurações) para migrar entre máquinas.
Atalhos de teclado (power users)
Estatísticas; Contagem de palavras, caracteres, segmentos (original e traduzido); % traduzido; Custo estimado de LLM por sessão/projeto; 
Export bilíngue em paralelo; DOCX e/ou HTML com original e tradução lado a lado, ou intercalados por segmento. 
Modo claro e escuro.
Suporte a RTL e CJK (para uma versão futura)
Colaboração / compartilhamento; Exportar projeto para um revisor, importar feedback.
Segurança e privacidade; Todos dados sensíveis que entram no banco devem ser guardados de forma segura, ex: API de provedor LLM; Modo offline que desabilita LLM e fallback de MyMemory(MT).


Sobre sugestão de palavras:
Para sugestão de palavras do Dicionário: Use Jaro-Winkler

Para o motor principal da Memória de Tradução (TM): Implemente uma arquitetura de dois estágios.
- Estágio 1 (SQLite): Use FTS5 com tokenizador trigram para gerar candidatos rapidamente.

- Estágio 2 (Aplicação C#): Para os candidatos, calcule a pontuação final usando N-Gram (com similaridade de Jaccard ou Cosine).

- Alternativa de Estágio 2: Se a implementação de N-Gram for muito complexa para o MVP, use Levenshtein como um fallback aceitável e fácil de implementar para a pontuação final.

Sobre o Threshold: Não use um valor fixo. Torne-o configurável pelo usuário. O aplicativo deve permitir que o tradutor ajuste a sensibilidade da TM conforme sua preferência e o tipo de obra.

Sobre autosave:
- Adote híbrido: debounce de 1–2 s (configurável nas preferências do usuário) + flush ao navegar entre segmentos + flush no fechamento + flush antes de chamar a LLM.
- Centralize em um AutosaveCoordinator. Configure o SQLite corretamente desde o início (WAL, synchronous=NORMAL, busy_timeout).
Dado que o usuário está editando um segmento, quando o aplicativo é encerrado abruptamente, então no máximo 2 segundos de digitação podem ser perdidos, e nenhum segmento navegado anteriormente pode estar inconsistente.

Sobre gerenciador de projetos(nome da funcionalidade a definir):
1. Dado que o usuário cria um projeto e adiciona um capítulo (via import local do arquivo), a aplicação processa o documento e separa em parágrafos como padrão, abrindo a tela do Editor.
2. Dado que o usuário já criou o projeto, ele tem a opção de importar um dicionário e/ou memória de tradução. Se não adicionado, será gerado novos automaticamente que ficarão no contexto do projeto.
3. Dado que o usuário já tem um projeto e cria um novo, ele tem a opção de adicionar um dicionário ou memória de tradução existentes em outro projeto.
4. Dado que o usuário cria um projeto, apresente uma janela com as opções configuráveis, além de uma parte com contexto fixo da obra a ser traduzida. Configurações opcionais. 

Sobre cache do provedor LLM:
A memória de tradução(TM) não é só uma funcionalidade de consulta, é a primeira camada de cache antes da LLM.

Arquiteture o prompt da LLM em duas zonas: prefixo estável (system prompt + glossário + contexto fixo da obra + instruções de estilo) e sufixo variável (segmento atual + instrução pontual). Use CacheControlTimeToLive no AgentFrameworkToolkit para Anthropic; para OpenAI/Gemini, confie no cache automático. Meça a taxa de acerto e ajuste o que é "estável" vs. "variável".

Memória de tradução(TM) como cache de domínio (alinhada ao produto). Antes de chamar a LLM, consulte a TM com fuzzy matching. Match exato → reutiliza; fuzzy alto → sugere a tradução existente; o usuário decide reutilizar, editar ou pedir nova tradução à LLM; sem match → LLM.

Sobre provedor do LLM:
Implemente MyMemory como fallback padrão quando nenhuma LLM estiver configurada.
Use o limite anônimo de 5.000 chars/dia. Se o usuário fornecer um e-mail nas configurações, suba para 50.000 chars/dia.
Hint visual leve para LLM não configurada e, quando o limite do MyMemory estiver se esgotando.

Regras:
Qualquer necessidade de uma nova stack, deve ser perguntado se pode adicionar ao projeto

# Stack
Dotnet 10.0
SQLite
AgentFrameworkToolkit
