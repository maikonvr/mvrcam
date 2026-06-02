# MVRCam — Visualizador de Câmeras IP (RTSP) — Documento de Design

- **Data:** 2026-06-02
- **Projeto:** MVRCam (empresa: MVRCode)
- **Tipo:** Aplicativo desktop nativo para Windows
- **Status:** Design aprovado — pronto para plano de implementação

---

## 1. Objetivo

Criar um visualizador local de câmeras IP para Windows, capaz de:

- Cadastrar, editar e remover câmeras IP.
- Persistir configurações localmente em SQLite.
- Exibir múltiplos streams RTSP simultâneos em layouts de grade (1, 2×2, 3×3, 4×4).
- Proteger senhas localmente com Windows DPAPI.
- Reconectar automaticamente streams que caírem.

Foco em **estabilidade, compatibilidade RTSP, manutenibilidade e evolução futura**. Esta é a primeira versão da camada de "visualização ao vivo" de um VMS — **sem** gravação, playback, detecção de movimento, usuários/permissões, acesso remoto, servidor web, cloud, alarmes ou IA/analytics.

---

## 2. Decisões técnicas (fechadas)

| Decisão | Escolha | Motivo |
| --- | --- | --- |
| Versão .NET | **.NET 10** (`net10.0-windows`) | SDK 10.0.204 disponível; LTS mais longo |
| Estrutura | **Projeto único** WPF com pastas por camada | Simplicidade e build rápido para v1 |
| Acesso a dados | **EF Core + SQLite** com Migrations | Produtividade e evolução de schema |
| MVVM | **CommunityToolkit.Mvvm** (source generators) | Reduz boilerplate; padrão moderno |
| Vídeo | **LibVLCSharp + LibVLCSharp.WPF + VideoLAN.LibVLC.Windows** | RTSP robusto sem codecs externos |
| Tema | **ResourceDictionary próprio** (tema escuro) | Leve, sem dependência extra, controle total |
| Maximizar | **Overlay** mantendo as demais sessões vivas | Volta ao grid instantânea |
| Cadastro | **Janela modal** (`CameraEditDialog`) | Isola o fluxo; padrão WPF/MVVM testável |
| Configurações | **Exatamente os 5 itens da spec** | YAGNI / foco |
| Proteção de senha | **DPAPI `CurrentUser`** | Proteção local por usuário Windows |

---

## 3. Arquitetura geral

Aplicativo WPF com MVVM e injeção de dependência. A inicialização monta um `IHost`
(`Microsoft.Extensions.Hosting`) que configura DI, logging e banco de dados, e então
resolve e exibe a `MainWindow`.

### 3.1 Inicialização (`App.xaml.cs`)

1. Construir `IHost` com:
   - `Microsoft.Extensions.DependencyInjection` — registro de serviços, repositórios, ViewModels e Views.
   - `Microsoft.Extensions.Logging` — console (debug) + provider de arquivo em `%AppData%\MVRCam\logs`.
   - `AppDbContext` via `AddDbContextFactory` (SQLite em `%AppData%\MVRCam\mvrcam.db`).
2. Aplicar migrations / criar o banco automaticamente na 1ª execução.
3. Inicializar o `IVideoPlayerService` (instância única de `LibVLC`).
4. Resolver e abrir a `MainWindow`.
5. Registrar tratamento global de exceções:
   - `Application.DispatcherUnhandledException`
   - `AppDomain.CurrentDomain.UnhandledException`
   - `TaskScheduler.UnobservedTaskException`

   Objetivo: **o app nunca fecha por erro de câmera** — loga e segue.
6. No `OnExit`: liberar `IVideoPlayerService` (todas as sessões + `LibVLC`) e o `IHost`.

### 3.2 Estrutura de pastas (projeto único `MVRCam`)

```
MVRCam/
  App.xaml / App.xaml.cs
  Models/
    Camera.cs
    AppSetting.cs
    CameraConnectionState.cs        (enum)
    ConnectionTestResult.cs
    GridLayout.cs                   (enum: Single, Grid2x2, Grid3x3, Grid4x4)
  ViewModels/
    MainViewModel.cs
    CameraListViewModel.cs
    CameraGridViewModel.cs
    CameraStreamViewModel.cs
    CameraEditViewModel.cs
    SettingsViewModel.cs
    ViewModelBase.cs                (se necessário)
  Views/
    MainWindow.xaml
    CameraListView.xaml
    CameraGridView.xaml
    CameraEditDialog.xaml
    SettingsView.xaml
  Controls/
    CameraTileView.xaml             (UserControl do tile)
  Services/
    SettingsService.cs / ISettingsService.cs
    Video/
      IVideoPlayerService.cs / VideoPlayerService.cs
      ICameraStreamSession.cs / CameraStreamSession.cs
      ICameraConnectionTester.cs / CameraConnectionTester.cs
    Security/
      ICredentialProtector.cs / DpapiCredentialProtector.cs
    Logging/
      FileLoggerProvider.cs (+ extensões)
  Data/
    AppDbContext.cs
    Migrations/
    Repositories/
      ICameraRepository.cs / CameraRepository.cs
      IAppSettingsRepository.cs / AppSettingsRepository.cs
  Infrastructure/
    AppPaths.cs                     (caminhos %AppData%\MVRCam)
    VlcOptions.cs                   (opções de baixa latência)
    RtspUrlBuilder.cs               (monta URL com credenciais)
  Onvif/
    IOnvifDiscoveryService.cs / OnvifDiscoveryService.cs (stub)
  Themes/
    DarkTheme.xaml
    Controls.xaml
```

---

## 4. Camada de dados (EF Core + SQLite)

### 4.1 Entidades

**`Camera`**

| Campo | Tipo | Observações |
| --- | --- | --- |
| Id | int | PK, autoincremento |
| Name | string | obrigatório |
| Host | string? | IP ou hostname |
| Port | int | padrão 554 |
| Username | string? | |
| ProtectedPassword | string? | protegida por DPAPI (Base64) |
| RtspUrl | string? | URL RTSP manual |
| Manufacturer | string? | opcional |
| Model | string? | opcional |
| Notes | string? | opcional |
| IsEnabled | bool | ativo/inativo |
| CreatedAt | DateTime | UTC |
| UpdatedAt | DateTime | UTC |

**`AppSetting`**

| Campo | Tipo | Observações |
| --- | --- | --- |
| Id | int | PK |
| Key | string | índice único |
| Value | string? | |

### 4.2 `AppDbContext`

- `DbSet<Camera> Cameras`
- `DbSet<AppSetting> AppSettings`
- Configuração via Fluent API: índice único em `AppSetting.Key`, `Name` obrigatório, valores default.
- Registrado como **`IDbContextFactory<AppDbContext>`** — cada operação de repositório cria um contexto curto (seguro com UI async, evita problemas de concorrência/contexto compartilhado).

### 4.3 Repositórios

**`ICameraRepository`**
- `Task<IReadOnlyList<Camera>> GetAllAsync(CancellationToken)`
- `Task<Camera?> GetByIdAsync(int id, CancellationToken)`
- `Task<Camera> AddAsync(Camera, CancellationToken)`
- `Task UpdateAsync(Camera, CancellationToken)`
- `Task DeleteAsync(int id, CancellationToken)`

**`IAppSettingsRepository`**
- `Task<string?> GetAsync(string key, CancellationToken)`
- `Task SetAsync(string key, string? value, CancellationToken)`
- `Task<IReadOnlyDictionary<string,string?>> GetAllAsync(CancellationToken)`

Todas as operações logam sucesso/erro (cadastro, edição, remoção, erros de banco).

---

## 5. Segurança — proteção de credenciais

### 5.1 `ICredentialProtector`

```csharp
public interface ICredentialProtector
{
    string Protect(string plainText);
    string Unprotect(string protectedText);
}
```

### 5.2 `DpapiCredentialProtector`

- Usa `System.Security.Cryptography.ProtectedData` (pacote NuGet) com
  `DataProtectionScope.CurrentUser`.
- `Protect`: UTF-8 → `ProtectedData.Protect` → Base64.
- `Unprotect`: Base64 → `ProtectedData.Unprotect` → UTF-8.
- Entradas vazias/nulas tratadas como string vazia.

### 5.3 Fluxo da senha

- `CameraEditViewModel` chama `Protect(senha)` **antes** de salvar → grava em `ProtectedPassword`.
- Na montagem da URL RTSP (`RtspUrlBuilder`), a senha é desprotegida **em memória apenas no momento do uso**.
- A senha **nunca** é persistida nem logada em claro.

**Risco documentado:** DPAPI `CurrentUser` só descriptografa no **mesmo usuário Windows** que cadastrou. Copiar o `.db` para outro usuário/máquina deixa as senhas ilegíveis (URLs RTSP digitadas manualmente seguem funcionando). Comportamento esperado para proteção local.

---

## 6. Vídeo / RTSP (núcleo)

### 6.1 Princípios

- Cada câmera é **isolada**: sua própria sessão, `MediaPlayer`, estado e reconexão.
- Lógica de vídeo **totalmente fora** da View (apenas o `attach` do `VideoView` fica no code-behind do tile, pois `VideoView` não é bindável).
- Uma câmera em erro **não afeta** as outras.

### 6.2 `VlcOptions` (`Infrastructure`)

Classe única que centraliza as opções passadas ao `LibVLC`/`Media`, derivadas das
configurações do app:

- `network-caching` e `live-caching` (ex.: 150–300 ms para baixa latência)
- `rtsp-tcp` (força TCP — mais estável com perda de pacote)
- flags de log/decoding

Único ponto a ajustar no futuro para tuning de latência.

### 6.3 Abstrações

**`IVideoPlayerService`** — dono da instância **única** de `LibVLC`.
- `ICameraStreamSession CreateSession();`
- `void Dispose();` (libera `LibVLC` no shutdown)

**`ICameraStreamSession`** — uma por câmera.
- `void Start(string rtspUrl);`
- `void Stop();`
- `void AttachTo(VideoView view);` / `void Detach();`
- Eventos/estado: `Connecting`, `Playing`(Online), `EncounteredError`, `EndReached`, `Buffering`.
- Encapsula **um** `MediaPlayer` + `Media`; `Dispose` libera tudo (player, media, handlers).

**`ICameraConnectionTester`**
- `Task<ConnectionTestResult> TestAsync(string rtspUrl, TimeSpan timeout, CancellationToken ct);`
- Abre sessão temporária, aguarda `Playing` (sucesso) ou `EncounteredError`/timeout (falha).
- Retorna resultado amigável (sucesso ou mensagem traduzida por tipo de erro).

### 6.4 Estados de conexão (`CameraConnectionState`)

`Disconnected → Connecting → Online`, com `Error` e `Reconnecting`. Mostrado visualmente no tile com cor + texto.

### 6.5 `CameraStreamViewModel`

Um por tile no grid. Responsabilidades:

- Possui **um** `ICameraStreamSession`.
- Expõe `CameraName`, `State`, `StatusMessage`, `IsMaximized`.
- Comandos: `StartCommand`, `StopCommand`, `ReconnectCommand`, `MaximizeCommand`.
- Orquestra a **reconexão automática** (ver §7).
- Mapeia eventos da sessão para `State`/`StatusMessage` no `Dispatcher`.
- Mensagens técnicas vão só para o log; UI recebe mensagem amigável.

### 6.6 Threading

- Start/Stop/reconexão em `async/await` fora da UI thread.
- Atualizações de estado marshalladas para o `Dispatcher`.
- UI nunca trava.

---

## 7. Reconexão automática

- Disparada quando a sessão emite `EncounteredError` ou `EndReached` (sem stop manual).
- **Backoff progressivo:** 2s → 5s → 10s → 15s (mantém 15s a partir daí).
- Número de tentativas rápidas configurável (Settings).
- Implementada com `CancellationTokenSource` + delay assíncrono (sem `Thread.Sleep`).
- Cada tentativa é logada.
- Stop manual cancela a reconexão e mantém a câmera parada até nova ação do usuário.
- Sem loop infinito agressivo: respeita o intervalo mínimo de 15s.

---

## 8. Visualização ao vivo (UI)

### 8.1 `MainWindow` (3 regiões)

- **Barra superior:** seletor de layout (1 · 2×2 · 3×3 · 4×4), status geral do sistema, botões Adicionar/Editar/Remover câmera, acesso a Configurações.
- **Lateral esquerda (`CameraListView`):** câmeras cadastradas em cards (nome + indicador). Clique → adiciona ao grid. Botões de cadastro. Remover do cadastro pede confirmação.
- **Centro (`CameraGridView`):** `UniformGrid` configurável (1/2×2/3×3/4×4). Cada célula = `CameraTileView` ligada a um `CameraStreamViewModel`.

### 8.2 `CameraTileView` (`Controls`)

- Card escuro com nome da câmera.
- Indicador de estado (Desconectada/Conectando/Online/Erro/Reconectando) por cor + texto.
- Mensagem amigável quando offline.
- Botões discretos: **Parar**, **Reconectar**, **Maximizar**.
- Hospeda o `VideoView` do VLC (attach via code-behind mínimo).

### 8.3 Comportamentos

- Clicar numa câmera da lista → abre no grid.
- Remover do grid **não** apaga o cadastro.
- Duplo clique no tile (ou botão) → **maximiza** via overlay sobre o grid; demais sessões seguem vivas.
- Duplo clique de novo ou "Voltar ao grid" → restaura o layout anterior.
- Câmera offline → tile mostra status e permite "Reconectar".

### 8.4 Layouts

`GridLayout` (enum): `Single` (1), `Grid2x2`, `Grid3x3`, `Grid4x4`. O grid usa `UniformGrid`
com linhas/colunas derivadas do enum. O layout atual e o último usado são persistidos em `AppSettings`.

---

## 9. Configurações (`SettingsView`)

Janela/modal simples, persistida em `AppSettings` via `ISettingsService`:

1. **Timeout de conexão** (segundos)
2. **Máximo de tentativas rápidas de reconexão**
3. **Layout padrão** (1 / 2×2 / 3×3 / 4×4)
4. **Iniciar streams automaticamente ao abrir o app** (bool)
5. **Habilitar/desabilitar baixa latência no VLC** (bool)

`ISettingsService` carrega valores tipados no startup (com defaults sensatos) e os grava ao salvar. `VlcOptions` lê o flag de baixa latência.

---

## 10. ONVIF (estrutura para evolução futura)

- Pasta `Onvif/`.
- `IOnvifDiscoveryService`:
  - `Task<IReadOnlyList<DiscoveredDevice>> DiscoverAsync(CancellationToken);`
  - `Task<string?> GetStreamUriAsync(string deviceAddress, ..., CancellationToken);`
- `OnvifDiscoveryService` como **stub funcional**: retorna lista vazia / `null` com comentários
  explicando onde implementar (WS-Discovery, perfis ONVIF) no futuro.
- Não plugado na UI nesta versão (ou botão "Descobrir" desabilitado).

**Prioridade máxima: RTSP manual funcionando bem.**

---

## 11. Logging

- `Microsoft.Extensions.Logging` com provider de arquivo próprio (`FileLoggerProvider`)
  escrevendo em `%AppData%\MVRCam\logs` (rotação por dia).
- Eventos logados:
  - Inicialização do app
  - Erros ao abrir stream
  - Quedas de conexão
  - Tentativas de reconexão
  - Erros de banco de dados
  - Testes de conexão
  - Operações de cadastro/edição/remoção de câmeras
- **Nunca** logar senha em claro. Mensagens técnicas no log; mensagens amigáveis na UI.

---

## 12. Tratamento de erros

- App **não fecha** por erro de câmera (handlers globais + try/catch por sessão).
- Todos os erros de stream tratados **por câmera**.
- Casos cobertos: câmera offline, usuário/senha incorretos, URL RTSP inválida, timeout,
  stream incompatível, perda de rede.
- UI mostra mensagem amigável; detalhes técnicos só no log.

---

## 13. Performance e liberação de recursos

- `async/await` correto; nada pesado na UI thread.
- Cada stream gerenciado isoladamente.
- Liberar corretamente: `MediaPlayer`, `Media`, `LibVLC`, timers, `CancellationTokenSource`.
- Sem vazamentos ao trocar layout, maximizar ou remover câmera do grid
  (ViewModels de tile fazem `Dispose` da sessão ao serem descartados).

---

## 14. Pacotes NuGet previstos

| Pacote | Uso |
| --- | --- |
| `CommunityToolkit.Mvvm` | MVVM (ObservableObject/RelayCommand) |
| `Microsoft.Extensions.Hosting` | Host + DI + configuração |
| `Microsoft.Extensions.Logging` | Logging |
| `Microsoft.EntityFrameworkCore.Sqlite` | EF Core + SQLite |
| `Microsoft.EntityFrameworkCore.Design` | Migrations |
| `LibVLCSharp` | Núcleo de vídeo |
| `LibVLCSharp.WPF` | Controle `VideoView` |
| `VideoLAN.LibVLC.Windows` | Binários nativos do VLC (~120 MB) |
| `System.Security.Cryptography.ProtectedData` | DPAPI |

**Risco de tamanho:** `VideoLAN.LibVLC.Windows` adiciona ~120 MB de binários nativos ao output.
É o custo de RTSP robusto sem depender de VLC/codecs instalados. Mantido por estabilidade.

---

## 15. Critérios de aceite

- [ ] Abrir o aplicativo no Windows.
- [ ] Cadastrar câmera com URL RTSP.
- [ ] Salvar a câmera no SQLite.
- [ ] Proteger a senha localmente (DPAPI).
- [ ] Testar conexão (sucesso/erro amigável).
- [ ] Visualizar uma câmera ao vivo.
- [ ] Visualizar múltiplas câmeras em grid.
- [ ] Alternar entre layouts 1, 2×2, 3×3, 4×4.
- [ ] Maximizar uma câmera e voltar ao grid.
- [ ] Reconectar automaticamente em caso de falha.
- [ ] Mostrar status por câmera.
- [ ] Registrar logs em arquivo.
- [ ] Fechar o app sem deixar processos pendurados.

---

## 16. Etapas de implementação (alto nível)

Cada etapa deve **compilar** ao final.

1. Solução + projeto WPF + estrutura de pastas + DI + logging.
2. Models + EF Core/SQLite + criação automática (migration inicial).
3. Repositórios de câmeras e configurações.
4. Proteção de senha (DPAPI).
5. Tela de cadastro/edição/remoção de câmeras.
6. Teste de conexão RTSP.
7. Integrar LibVLCSharp e abrir uma câmera numa tela simples.
8. `CameraTileView` + `CameraStreamViewModel`.
9. Grid 1 / 2×2 / 3×3 / 4×4.
10. Maximizar câmera e voltar ao grid.
11. Reconexão automática.
12. Tela de configurações.
13. Logs em arquivo.
14. Estrutura inicial ONVIF.
15. Revisar tratamento de erros, liberação de recursos e atualizar README.

---

## 17. Fora de escopo (v1)

Gravação, playback, detecção de movimento, usuários/permissões, acesso remoto, servidor web,
cloud, alarmes, IA/analytics.

## 18. Próximos passos sugeridos (futuro)

- Implementar ONVIF (WS-Discovery + perfis) para autodescoberta e auto-preenchimento da URL.
- Suporte a substream/multistream por câmera (alta/baixa resolução por contexto).
- Gravação e playback.
- Snapshots, PTZ, áudio.
