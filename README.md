# RedCore

[![Release](https://img.shields.io/github/v/release/Fand-labs/RedCore?color=e5484d)](https://github.com/Fand-labs/RedCore/releases)
[![License](https://img.shields.io/github/license/Fand-labs/RedCore?color=e5484d)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-242426)](#)
[![.NET](https://img.shields.io/badge/.NET-10-242426)](https://dotnet.microsoft.com)

<p align="center">
  <img src="docs/assets/social-preview.png" alt="RedCore" width="800">
</p>

Monitor de hardware para Windows com foco em **AMD (Ryzen + Radeon)**: visual dark
profissional em preto, branco e cinza, com destaques em vermelho, laranja e amarelo.

## O que faz

- **Aba Início**: resumo de CPU e GPU (frequência, uso, temperatura e ventoinha)
  e faixa compacta de RAM (uso, total, livres e mini cards dos pentes).
- **Aba RAM**: memória física (total, usada, disponível, % e barra), memória virtual
  (commit: total, usada, disponível e %) e um card por pente detectado, com identidade
  única, slot, banco, fabricante, capacidade, tipo e frequência. Campos que o firmware
  não informar aparecem como “indisponível”.
- **Aba CPU**: frequência real por núcleo, uso por núcleo, temperatura, voltagem,
  potência do pacote e a ventoinha do cooler (animada, sincronizada com o RPM real).
- **Aba GPU**: Core/Memory Clock em MHz, uso, temperaturas (Core, Hot Spot, Memory),
  voltagem, potência/energia, VRAM e as **três ventoinhas** da RX 7600 animadas
  (sincronizadas pela leitura única de RPM da placa).
- **Frequência real da CPU** em duas fontes comparadas na tela:
  - **MSR APERF/MPERF** via driver PawnIO (precisa de admin; mesma técnica de HWiNFO/CPU-Z);
  - **PDH** do Windows (fallback sem admin, mesma fonte do Gerenciador de Tarefas).
- **Temperaturas e ventoinhas** via LibreHardwareMonitor (CPU, GPU e placa-mãe).
- Barras térmicas dinâmicas por limite real de cada componente
  (Ryzen Tjmax 95 °C; GPU edge/hotspot/VRAM de referência RDNA — configurável).
- Imagens dos componentes no estilo CPU-Z: download do CDN, conversão para PNG
  transparente com cache local e imagem embutida offline.
- Ventoinhas **visíveis mesmo paradas** (RPM 0 não é tratado como sensor ausente) e
  animação contínua com inércia (acelera/desacelera suavemente, curva anti-aliasing).
- Janela 800×700 que já abre pronta (redimensionável depois), instância única e
  auto-elevação para liberar os sensores profundos.

## Requisitos

- Windows 10/11 x64.
- **Driver PawnIO** para a leitura MSR e sensores da CPU — o app se auto-eleva e,
  sem o driver/admin, funciona em modo básico (PDH + sensores de GPU).
  Driver: https://pawnio.eu

## Usar o executável

Site do projeto: https://fand-labs.github.io/RedCore/

Duas formas, no mesmo padrão do perfil:

- **Portátil**: extraia `RedCore-2.1-portable.zip` — um único exe auto-contido
  (sem instalar .NET), rode de qualquer pasta.
- **Instalador**: extraia `RedCore-2.1-installer.zip` e rode `Instalar.cmd`
  (instala em `%LOCALAPPDATA%\Programs\RedCore`, cria atalho no Menu Iniciar
  e entrada de desinstalação — sem precisar de admin).

Clique e rode: ele pede elevação sozinho. A versão 2.1 está em `dist\v2.1\`
(`RedCore.exe`, zips portátil/instalador e `version.txt`). A versão 2.0 continua
disponível na Release `v2.0.0` do GitHub; a pasta local `dist\v2` foi removida
após a publicação da 2.1.0.

## Compilar do fonte

```
dotnet build src\RedCore.csproj -c Release
src\bin\Release\net10.0-windows\RedCore.exe --dump     # teste de coleta (headless)
src\bin\Release\net10.0-windows\RedCore.exe --uitest   # abre a janela, navega nas 4 abas e valida
src\bin\Release\net10.0-windows\RedCore.exe --uitest --screenshot C:\temp\redcore-shots  # salva PNGs das abas
```

### Publicar

A versão 2.1.0 foi publicada em `dist\v2.1\`; a 2.0 permanece na Release
`v2.0.0` do GitHub e a pasta local `dist\v2` foi removida após a publicação:

```
dotnet publish src\RedCore.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist\v2.1 --nologo
```

- `dist\v2.1\` contém `RedCore.exe`, `RedCore-2.1-portable.zip`,
  `RedCore-2.1-installer.zip` e `version.txt`.
- A versão anterior (2.0) continua disponível na Release `v2.0.0` do GitHub.
- O script `build-release.ps1` mantém a política antiga por major (`dist\v<major>`,
  com backup `.bak`); para a 2.1 a publicação foi feita diretamente na pasta própria.

### Ícone

O ícone canônico é `src\Assets\redcore.svg`. Para reconverter para `.ico`:

```
dotnet run --project tools\IconTool -- src\Assets\redcore.svg src\Assets\redcore.ico
```

## Estrutura

```
RedCore\
├── src\                app (WPF/.NET 10) — motor de sensores, UI, imagens de dispositivos
│   └── Assets\         redcore.svg/.ico e imagens dos componentes
├── tools\IconTool\     conversor SVG -> ICO (Svg.Skia)
├── expls\              material de referencia local (fora do repo)
├── dist\v<major>\      executavel publicado + zip + version.txt (+ .bak)
└── build-release.ps1
```

## Limitações conhecidas

- Limites térmicos/de potência são **referências por família de hardware**
  (configuráveis em `%APPDATA%\RedCore\settings.json`), não valores lidos do driver via ADLX.
- O driver só identifica o chip da GPU (ex.: “AMD Radeon RX 7600”); fabricante/modelo
  da placa não são expostos — a imagem é por chip/modelo, com override manual em
  `%LOCALAPPDATA%\RedCore\images\<slug>.png`.
- A ventoinha exibida na aba CPU é especificamente a **Fan #2** deste hardware
  (cooler do processador); demais ventoinhas continuam sendo coletadas internamente.

## Licença

[MIT](LICENSE) © Fand-labs

## Contribuindo

Ideias, bugs e PRs são bem-vindos: veja [CONTRIBUTING.md](CONTRIBUTING.md)
e [SECURITY.md](SECURITY.md) para reportes de segurança.
