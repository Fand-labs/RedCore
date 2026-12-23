# Segurança

Se você encontrou uma vulnerabilidade no RedCore, **não abra uma issue pública**.
Use **Security → Report a vulnerability** (aviso privado) no repositório do GitHub.

Áreas sensíveis deste projeto, onde o cuidado é maior:

- **Elevação automática (UAC)**: o app se eleva para acessar sensores profundos
  (MSR via PawnIO e SuperIO via LibreHardwareMonitor).
- **Drivers de kernel de terceiros**: PawnIO e WinRing0/LibreHardwareMonitor —
  a segurança deles está fora do nosso controle; mantemos as dependências atualizadas.
- **Download de imagens de dispositivos**: o app baixa imagens de um CDN, converte
  (SkiaSharp) e guarda em `%LOCALAPPDATA%\RedCore\images`; uma imagem maliciosa
  explorando o parser seria o vetor mais provável.
- **Configurações locais**: limites térmicos editáveis em
  `%APPDATA%\RedCore\settings.json` — valores extremos podem exibir alertas falsos,
  mas não alteram o hardware (este app não faz overclock nem controle de ventoinha).

Versões suportadas: apenas a mais recente publicada em Releases.
