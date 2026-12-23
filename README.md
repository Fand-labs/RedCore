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

- **Aba Início**: resumo de CPU e GPU (frequência, uso, temperatura e ventoinha).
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

Duas formas, no mesmo padrão do perfil:

- **Portátil**: extraia `RedCore-2.0-portable.zip` — um único exe auto-contido
  (sem instalar .NET), rode de qualquer pasta.
- **Instalador**: extraia `RedCore-2.0-installer.zip` e rode `Instalar.cmd`
  (instala em `%LOCALAPPDATA%\Programs\RedCore`, cria atalho no Menu Iniciar
  e entrada de desinstalação — sem precisar de admin).

Clique e rode: ele pede elevação sozinho. Para voltar à versão anterior, renomeie
`RedCore.exe.bak` de volta para `RedCore.exe`.

## Compilar do fonte

```
dotnet build src\RedCore.csproj -c Release
src\bin\Release\net10.0-windows\RedCore.exe --dump     # teste de coleta (headless)
src\bin\Release\net10.0-windows\RedCore.exe --uitest   # teste de UI (headless)
```

### Publicar (dist por versão major)

```
powershell -ExecutionPolicy Bypass -File build-release.ps1 -Version 1.0
```

- Uma pasta por major: `dist\v0`, `dist\v1`…; minors sobrescrevem a mesma pasta.
- Antes de publicar, o exe atual vira `RedCore.exe.bak` (apenas um backup);
  se a compilação falhar, o `.bak` fica intacto.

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
