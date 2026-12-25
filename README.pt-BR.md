# RedCore

[![Release](https://img.shields.io/github/v/release/Fand-labs/RedCore?color=e5484d)](https://github.com/Fand-labs/RedCore/releases)
[![Licença](https://img.shields.io/badge/licen%C3%A7a-MIT-e5484d)](LICENSE)
[![Plataforma](https://img.shields.io/badge/plataforma-Windows%2010%2F11%20x64-242426)](#requisitos)
[![.NET](https://img.shields.io/badge/.NET-10-242426)](https://dotnet.microsoft.com)

[English](README.md) · **Português (Brasil)**

<p align="center">
  <img src="assets/social-preview.png" alt="RedCore — monitor de hardware AMD para Windows" width="800">
</p>

O **RedCore é um monitor de hardware AMD gratuito e open source para Windows**, com foco em
**AMD Ryzen + Radeon**: visual dark profissional em preto, branco e cinza, com destaques em
vermelho, laranja e amarelo.

Página do projeto: **https://fand-labs.github.io/pt-BR/#redcore**

## Telas

| Início | CPU |
|---|---|
| ![Aba Início: CPU e GPU lado a lado, faixa de RAM](assets/screenshots/inicio.png) | ![Aba CPU: frequência e uso por núcleo](assets/screenshots/cpu.png) |
| **GPU** | **RAM** |
| ![Aba GPU: clocks, temperaturas, potência e ventoinhas](assets/screenshots/gpu.png) | ![Aba RAM: memória física e virtual, cards dos pentes](assets/screenshots/ram.png) |

Telas geradas pelo modo interno `--uitest --screenshot`.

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

## Baixar e usar

Página do projeto: https://fand-labs.github.io/pt-BR/#redcore

Duas formas, na página de [Releases](https://github.com/Fand-labs/RedCore/releases):

- **Portátil**: extraia `RedCore-2.1-portable.zip` — um único exe auto-contido
  (sem instalar .NET), rode de qualquer pasta.
- **Instalador**: extraia `RedCore-2.1-installer.zip` e rode `Instalar.cmd`
  (instala em `%LOCALAPPDATA%\Programs\RedCore`, cria atalho no Menu Iniciar
  e entrada de desinstalação — sem precisar de admin).

Links diretos da versão atual (2.1.0):

| Arquivo | Download | SHA-256 |
|---|---|---|
| RedCore-2.1-portable.zip | [baixar](https://github.com/Fand-labs/RedCore/releases/download/v2.1.0/RedCore-2.1-portable.zip) | `2df716b3d18c7a33e2f3a37df6ba22c7e97dc1fe28c361fc4dcd1dbb4d5d3bb1` |
| RedCore-2.1-installer.zip | [baixar](https://github.com/Fand-labs/RedCore/releases/download/v2.1.0/RedCore-2.1-installer.zip) | `fdfddcdfe797375d56d95293469096121be991fb4555a2c9b4dfbeb0836bf581` |

Confira antes de executar:

```powershell
Get-FileHash .\RedCore-2.1-portable.zip -Algorithm SHA256
```

Os executáveis **ainda não têm assinatura de código** (verificado com
`Get-AuthenticodeSignature`, status `NotSigned`), então o SmartScreen pode mostrar um aviso.
As versões anteriores (2.0, 1.0) continuam disponíveis nas tags de release.

## Compilar do fonte

```powershell
dotnet build src\RedCore.csproj -c Release
src\bin\Release\net10.0-windows\RedCore.exe --dump     # teste de coleta (headless)
src\bin\Release\net10.0-windows\RedCore.exe --uitest   # abre a janela, navega nas 4 abas e valida
src\bin\Release\net10.0-windows\RedCore.exe --uitest --screenshot C:\temp\redcore-shots  # salva PNGs das abas
```

### Publicar

```powershell
dotnet publish src\RedCore.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist\v2.1 --nologo
```

O script `build-release.ps1` publica e gera os zips portátil e instalador. Os binários
grandes ficam nos assets da Release, não no repositório.

### Ícone

O ícone canônico é `src\Assets\redcore.svg`. Para reconverter para `.ico`:

```powershell
dotnet run --project tools\IconTool -- src\Assets\redcore.svg src\Assets\redcore.ico
```

## Estrutura

```
RedCore\
├── src\                app (WPF/.NET 10) — motor de sensores, UI, imagens de dispositivos
│   └── Assets\         redcore.svg/.ico e imagens dos componentes
├── tools\IconTool\     conversor SVG -> ICO (Svg.Skia)
├── assets\             ícone, capa social e telas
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
- O RedCore é somente leitura: não faz overclock, não altera voltagens e não controla
  curvas de ventoinha.

## Perguntas frequentes

**O RedCore é gratuito?** Sim. Licença MIT, gratuito para baixar e usar, com código-fonte no GitHub.

**Funciona sem direitos de administrador?** Sim, em modo básico: frequência via PDH do Windows
e sensores da GPU. Leituras MSR precisam de elevação e do driver PawnIO.

**Quais hardwares são suportados?** CPUs AMD Ryzen e GPUs AMD Radeon no Windows 10/11 x64.
Outros sensores do LibreHardwareMonitor podem aparecer, mas o dashboard é voltado à AMD.

## Contribuindo

Ideias, bugs e PRs são bem-vindos: veja [CONTRIBUTING.md](CONTRIBUTING.md) e
[SECURITY.md](SECURITY.md) para reportes de segurança.

## Licença

[MIT](LICENSE) © Fand-labs

---

Parte da **[Fand-labs](https://github.com/Fand-labs)** — laboratório independente de software
open source que cria aplicativos desktop, utilitários para Windows, ferramentas de
monitoramento de hardware e recursos para desenvolvedores. Hub dos projetos:
[fand-labs.github.io/pt-BR](https://fand-labs.github.io/pt-BR/). Outros projetos:
[VeloCopy](https://github.com/Fand-labs/VeloCopy), [PowerControl](https://github.com/Fand-labs/PowerControl)
e [Net Speed Monitor](https://github.com/Fand-labs/NetSpeedMonitor).
