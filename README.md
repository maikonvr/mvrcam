# MVRCam

Visualizador local de cameras IP (RTSP) para Windows. Exibe multiplos streams ao vivo
em layouts de grade. Foco em estabilidade e RTSP manual. Sem gravacao/playback nesta versao.

## Requisitos

- Windows 10/11 x64
- .NET SDK 10
- Cameras IP com stream RTSP acessivel na rede

## Restaurar / Compilar / Executar

```powershell
dotnet restore MVRCam.sln
dotnet build MVRCam.sln -c Release
dotnet run --project src/MVRCam -c Release
```

Os binarios nativos do VLC (pacote VideoLAN.LibVLC.Windows, ~120 MB) sao copiados para a saida.

## Dados do aplicativo

- Banco SQLite: `%AppData%\MVRCam\mvrcam.db`
- Logs: `%AppData%\MVRCam\logs\mvrcam-AAAAMMDD.log`

## Como cadastrar uma camera RTSP

1. Clique em "Adicionar" na lista lateral.
2. Informe Nome e a URL RTSP (ou Host/Porta/Usuario/Senha).
3. Clique em "Testar conexao" para validar.
4. Salve. A senha e protegida com Windows DPAPI antes de ir ao banco.
5. Clique na camera na lista para abri-la no grid.

## Controles por câmera (no tile)

Cada tile exibe os controles sempre visíveis sobre o vídeo:

- Mudo (ligar/desligar áudio) — câmeras abrem mudas por padrão.
- Zoom digital centralizado: aproximar (+), afastar (−) e restaurar; também pelo scroll do mouse.

Áudio e zoom são estado da sessão atual (não são salvos). Mover câmera (PTZ),
zoom óptico e microfone (talk-back) seguem fora desta versão.

## Exemplos de URL RTSP

```
rtsp://usuario:senha@192.168.1.100:554/stream1
rtsp://usuario:senha@192.168.1.100:554/live/ch0
rtsp://usuario:senha@192.168.1.100:554/cam/realmonitor?channel=1&subtype=0
```

## Baixa latencia

As opcoes do VLC ficam centralizadas em `src/MVRCam/Infrastructure/VlcOptions.cs`
(`network-caching`, `live-caching`, `rtsp-tcp`). O ajuste rapido fica em
Configuracoes > "Habilitar baixa latencia no VLC". Apos alterar, reinicie os streams.

## Limitacoes da versao inicial

- Sem gravacao, playback, deteccao de movimento, alarmes, usuarios/permissoes, acesso remoto,
  servidor web, cloud ou IA.
- ONVIF presente apenas como estrutura (stub) para evolucao futura.
- Senhas protegidas por DPAPI sao legiveis apenas no mesmo usuario Windows que as cadastrou.
- Mudancas de configuracao de video exigem reiniciar os streams para terem efeito.

## Proximos passos sugeridos

- Implementar ONVIF (WS-Discovery + Media GetStreamUri).
- Substream/multistream por camera.
- Gravacao, playback, snapshots, PTZ, zoom optico e audio bidirecional (talk-back).

## Estrutura do projeto

- `Models` / `ViewModels` / `Views` / `Controls` — UI (WPF + MVVM)
- `Services/Video` — LibVLC isolado por camera
- `Services/Security` — DPAPI
- `Services/Logging` — log em arquivo
- `Data` / `Data/Repositories` — EF Core + SQLite
- `Infrastructure` — opcoes VLC, URL builder, politica de reconexao, conversores
- `Onvif` — estrutura para evolucao futura
- `Themes` — tema escuro

## Pacotes NuGet

CommunityToolkit.Mvvm, Microsoft.Extensions.Hosting, Microsoft.EntityFrameworkCore.Sqlite,
Microsoft.EntityFrameworkCore.Design, LibVLCSharp, LibVLCSharp.WPF, VideoLAN.LibVLC.Windows,
System.Security.Cryptography.ProtectedData.
