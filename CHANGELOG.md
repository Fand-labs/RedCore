# Registro de alterações

## [2.1.0] — 24/12/2026

Finalização da aba RAM dedicada e correções na coleta de memória.

### Aba RAM (finalizada)
- Quarta aba **RAM** integrada à navegação, com memória física: capacidade total,
  utilizada, disponível, percentual e barra de utilização.
- Memória virtual (commit: RAM + arquivo de paginação) com total, utilizada,
  disponível e percentual via `GlobalMemoryStatusEx` (`TotalPageFile`/`AvailPageFile`);
  quando o total não é calculável, os campos mostram indisponibilidade.
- Um card individual por pente detectado na aba RAM (sem limite); a Início mantém
  os cards compactos aprovados na 2.0.
- Cada card mostra identidade única (`Pente 1`, `Pente 2`...), slot, banco,
  fabricante, capacidade, tipo (`DDR3`/`DDR4`/`DDR5` etc.) e frequência.
- Tipo lido de `SMBIOSMemoryType` com fallback para `MemoryType` — corrige firmwares
  que retornam `MemoryType = 0` (neste hardware o tipo real é DDR4 em SMBIOS 26).
- Identificação individual mesmo quando o firmware repete o nome do slot: neste
  hardware os dois pentes são `DIMM 0`, diferenciados por `Pente 1/2` e banco
  (`P0 CHANNEL A` / `P0 CHANNEL B`).
- Campos ausentes no firmware aparecem como “indisponível”; nenhum dado é inventado.
- WMI consultado uma única vez em segundo plano (sem consultas a cada atualização);
  a leitura física/virtual por atualização usa apenas a API do Windows.
- `--dump` lista memória virtual e todos os campos dos pentes; `--uitest` valida a
  abertura e a navegação nas quatro abas e aceita `--screenshot <pasta>` para gerar
  imagens de conferência.

## [2.0.0] — 23/12/2026

Redesenho da tela inicial como painel único.

### Tela inicial (nova proposta visual)
- Início refeita lado a lado: **CPU** (esquerda) e **GPU** (direita) em mini-dashboards
  com imagem do componente, cards de uso/temperatura/frequência/ventoinha, ventoinhas
  animadas e voltagem/potência — sem espaço morto e sem duplicar as abas de detalhe.
- GPU na Início ganha Core/Memory Clock separados (MHz) e as três hélices da RX 7600.

### Memória RAM (novo)
- Faixa de RAM na Início: total/usado/livre e barra de uso (GlobalMemoryStatusEx).
- Um card por pente detectado (WMI): slot, capacidade, frequência configurada e
  fabricante — ex.: dois pentes de 8 GB @ 3400 MHz identificados separadamente.
- `--dump` passa a listar o uso de RAM e cada pente.

## [1.0.0] — 23/12/2026

Primeira versão consolidada, já como **RedCore**.

### Rebranding e identidade
- Nome do aplicativo, executável (`RedCore.exe`), namespace, metadados e pastas
  renomeados de VeloScope para RedCore; nenhuma referência antiga restante no fonte.
- Novo ícone próprio (`src/Assets/redcore.svg`): chip com pinos, núcleo e pulso de
  monitoramento em gradiente vermelho → laranja → amarelo; conversão para `.ico`
  reproduzível via `tools/IconTool` (Svg.Skia). Ícone aplicado ao exe, à janela e à barra de tarefas.
- Paleta oficial preto/branco/cinza neutro com vermelho, laranja e amarelo;
  tons azulados eliminados. Marca `REDCORE` (vermelho/branco) na barra de título.
- Barras de uso com gradiente quente; escala térmica refeita na faixa
  âmbar → amarelo → laranja → vermelho (sem verde).

### Monitoramento (consolidado das versões 0.x)
- Frequência real da CPU dupla: PDH (fallback) e MSR APERF/MPERF por núcleo via
  PawnIO, com comparação lado a lado — resolve a divergência com CPU-Z/HWiNFO.
- Temperaturas, voltagens, potências, clocks e ventoinhas via LibreHardwareMonitor
  (CPU, GPU e placa-mãe), com limites térmicos por hardware configuráveis.
- Dashboard de abas Início/CPU/GPU padronizado em cards; núcleos em duas colunas
  com GHz e uso individuais; janela 800×700 sem rolagem desnecessária.
- Imagens de CPU/GPU estilo CPU-Z: download do CDN, conversão WebP → PNG transparente
  com cache em `%LOCALAPPDATA%\RedCore\images` e fallback embutido.

### Ventoinhas
- Animação contínua por frame (`CompositionTarget.Rendering`), com inércia de
  aceleração/desaceleração e curva visual anti-aliasing (satura em ~3 voltas/s):
  sem oscilação nem reversão aparente em RPM alto.
- Pás vetoriais aerodinâmicas (geometria Bézier compartilhada), moldura de PC
  com parafusos, anel interno e eixo central definido.
- **GPU:** três hélices animadas lado a lado (RX 7600), sincronizadas pela única
  leitura de RPM disponível — sem velocidades individuais inventadas.
- **CPU:** uma única ventoinha, sincronizada **exclusivamente com a Fan #2**
  (cooler do processador). A Fan #3 (auxiliar) segue coletada internamente,
  mas não é exibida nem usada na aba CPU.
- RPM 0 é leitura válida: a ventoinha permanece visível e parada; sensor ausente
  é diferenciado (oculto + mensagem de indisponibilidade).

### Qualidade e desempenho
- Cache de pincéis térmicos por cor (sem alocar a cada render).
- Buffer de uso por núcleo reutilizado (sem alloc/free por amostra).
- Cache da checagem de imagens locais (sem decodificar PNG a cada render) e
  verificação de imagens de dispositivo apenas a cada ~5 s.
- Auditoria visual/funcional das três abas: Início padronizada em cards, textos
  de ventoinhas/limites por aba separados (sem misturar GPU na CPU e vice-versa).

### Distribuição
- Estrutura versionada por major (`dist\v0`, `dist\v1`…), com `version.txt`.
- Backup automático de um único `.bak` antes de cada publicação; em caso de
  falha de compilação o backup anterior é preservado.
- Documentação do projeto (README) e preparação para publicação futura no GitHub.

## Base 0.x (resumo)

- 0.1–0.2: janela customizada, PDH e leitura MSR APERF/MPERF via PawnIO reutilizando
  a pesquisa em C/C# do antigo monitor Ryzen.
- 0.3–0.5: temperaturas via LHM, suavização de leitura (inteiros/1 casa), RPM/PWM.
- 0.6–0.7: dashboard em 3 abas, instância única, medições por núcleo.
- 0.8–0.10: GPU completa (Core/Mem Clock em MHz, voltagem, potência/VRAM), scrollbar
  dark, aba CPU com voltagem/potência.
- 0.11–0.15: ícone do app, controles de janela, remoção do Power Limit da UI,
  barras dinâmicas por limite térmico, política de pastas por major + backup `.bak`.
- 0.16–0.18: dashboard redesenhado (cards principais/secundários, núcleos em duas
  colunas), imagens dinâmicas de dispositivos com conversão na coleta.
- 0.19–0.23: ventoinhas vetoriais animadas (CPU/GPU), anti-aliasing, três hélices
  na GPU, Fan #2 exclusiva, exibição correta em RPM zero e auditoria geral.
