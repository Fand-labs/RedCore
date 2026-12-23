# Contribuindo com o RedCore

Obrigado pelo interesse! O RedCore é um monitor de hardware AMD (Ryzen + Radeon)
para Windows, com foco em leitura real (frequências por núcleo, temperaturas e
ventoinhas animadas) e visual dark profissional.

## Ambiente

- Windows 10/11 x64
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Driver [PawnIO](https://pawnio.eu) apenas para testar a leitura MSR localmente
  (o app funciona em modo básico sem ele)

## Rodando localmente

```powershell
dotnet build src\RedCore.csproj -c Release
src\bin\Release\net10.0-windows\RedCore.exe            # GUI (auto-eleva)
src\bin\Release\net10.0-windows\RedCore.exe --dump     # coleta de sensores (headless)
src\bin\Release\net10.0-windows\RedCore.exe --uitest   # teste de UI (headless)
```

## Publicando localmente

```powershell
powershell -ExecutionPolicy Bypass -File build-release.ps1 -Version 1.0
```

Gera `dist\v<major>\RedCore.exe` + `RedCore-portable.zip`, com backup automático
`.bak` do executável anterior (apenas um).

## Estrutura

```
src\
  StatsProvider.cs      CPU/GPU (PDH, registro) e uso por nucleo
  CpuFrequencyCounter.cs frequencia via contadores PDH
  MsrClockReader.cs     APERF/MPERF via PawnIO (por nucleo, requer admin)
  LhmSensors.cs         temperaturas/ventoinhas via LibreHardwareMonitor
  HardwareLimits.cs     limites termicos por familia de hardware
  DeviceImages.cs       imagens dos componentes (CDN -> cache -> embutida)
  MainWindow.*          interface (abas Inicio/CPU/GPU, animacao de ventoinhas)
tools\IconTool\         conversor SVG -> ICO do icone do app
```

## Como ajudar

- **Bug?** Abra uma issue com passos para reproduzir, versão, modelo de CPU/GPU
  e se o app estava elevado (admin) com o PawnIO instalado.
- **Ideia?** Abra uma issue descrevendo o caso de uso.
- **Código?** Fork, branch (`feat/...` ou `fix/...`), testes `--dump`/`--uitest`
  e PR explicando a mudança.

## Escopo

Foco em monitoramento AMD no Windows: leituras corretas, animação fiel das
ventoinhas e visual profissional. Overclock/controladores de curva de ventoinha
estão fora do escopo por enquanto.
