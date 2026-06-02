# MVRCam Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Construir o MVRCam v1 — visualizador desktop Windows de câmeras IP via RTSP, com cadastro em SQLite, senhas protegidas por DPAPI, múltiplos streams em grid e reconexão automática.

**Architecture:** App WPF (.NET 10) com MVVM (CommunityToolkit.Mvvm) e DI/logging via `Microsoft.Extensions.Hosting`. Projeto único com pastas por camada. Dados em EF Core + SQLite (via `IDbContextFactory`). Vídeo isolado por câmera através de `IVideoPlayerService`/`ICameraStreamSession` sobre LibVLCSharp. Lógica de vídeo totalmente fora das Views.

**Tech Stack:** .NET 10 (`net10.0-windows`), WPF, CommunityToolkit.Mvvm, Microsoft.Extensions.Hosting/DependencyInjection/Logging, EF Core 9 + SQLite, LibVLCSharp + LibVLCSharp.WPF + VideoLAN.LibVLC.Windows, System.Security.Cryptography.ProtectedData, xUnit + FluentAssertions (testes).

**Spec de referência:** `docs/superpowers/specs/2026-06-02-mvrcam-design.md`

---

## Convenções de teste (LEIA ANTES DE COMEÇAR)

- **Testável por unidade (TDD obrigatório):** `DpapiCredentialProtector`, `RtspUrlBuilder`, `ReconnectionPolicy`, `SettingsService`, `CameraRepository`, `AppSettingsRepository`.
- **Verificação por build + teste manual (sem unit test):** todas as Views/XAML, integração LibVLC (`VideoPlayerService`, `CameraStreamSession`, `CameraConnectionTester`), overlay de maximizar. Motivo: WPF e binários nativos do VLC não são unit-testáveis de forma confiável/headless. Para esses, o "teste" de cada task é `dotnet build` limpo + checklist manual descrito na task.
- **Projeto de teste:** `tests/MVRCam.Tests` (xUnit). Repositórios são testados contra **SQLite real** (arquivo temporário), não in-memory, para validar o provider de verdade.
- **Comando de build da solução:** `dotnet build MVRCam.sln`
- **Comando de teste:** `dotnet test`
- **Mensagens de commit:** descritivas, em português, prefixo `feat:`/`test:`/`chore:`/`docs:`. (Este projeto NÃO está sob `C:\Sistemas\Promedico\`, então não se aplica a convenção de commit = nome da branch.)

---

## Estrutura de arquivos (mapa)

```
MVRCam.sln
src/MVRCam/MVRCam.csproj
src/MVRCam/App.xaml(.cs)
src/MVRCam/AssemblyInfo / GlobalUsings (opcional)

  Infrastructure/AppPaths.cs              -> caminhos %AppData%\MVRCam
  Infrastructure/VlcOptions.cs            -> opções de baixa latência
  Infrastructure/RtspUrlBuilder.cs        -> monta URL RTSP final
  Infrastructure/ReconnectionPolicy.cs    -> delays de backoff

  Models/Camera.cs
  Models/AppSetting.cs
  Models/CameraConnectionState.cs         -> enum
  Models/GridLayout.cs                    -> enum
  Models/ConnectionTestResult.cs
  Models/AppConfig.cs                     -> POCO das configs

  Data/AppDbContext.cs
  Data/Migrations/...                     -> gerado por dotnet ef
  Data/Repositories/ICameraRepository.cs / CameraRepository.cs
  Data/Repositories/IAppSettingsRepository.cs / AppSettingsRepository.cs

  Services/ISettingsService.cs / SettingsService.cs
  Services/Security/ICredentialProtector.cs / DpapiCredentialProtector.cs
  Services/Logging/FileLoggerProvider.cs / FileLogger.cs / FileLoggerExtensions.cs
  Services/Video/IVideoPlayerService.cs / VideoPlayerService.cs
  Services/Video/ICameraStreamSession.cs / CameraStreamSession.cs
  Services/Video/ICameraConnectionTester.cs / CameraConnectionTester.cs

  Onvif/IOnvifDiscoveryService.cs / OnvifDiscoveryService.cs / DiscoveredDevice.cs

  ViewModels/ObservableObject base via CommunityToolkit
  ViewModels/MainViewModel.cs
  ViewModels/CameraListViewModel.cs
  ViewModels/CameraGridViewModel.cs
  ViewModels/CameraStreamViewModel.cs
  ViewModels/CameraEditViewModel.cs
  ViewModels/SettingsViewModel.cs

  Views/MainWindow.xaml(.cs)
  Views/CameraListView.xaml(.cs)
  Views/CameraGridView.xaml(.cs)
  Views/CameraEditDialog.xaml(.cs)
  Views/SettingsView.xaml(.cs)
  Controls/CameraTileView.xaml(.cs)

  Themes/DarkTheme.xaml
  Themes/Controls.xaml

tests/MVRCam.Tests/MVRCam.Tests.csproj
  (espelha as pastas dos alvos testáveis)
```

---

## Task 1: Solução, projeto WPF, projeto de testes, pacotes, DI/logging mínimos

**Files:**
- Create: `MVRCam.sln`
- Create: `src/MVRCam/MVRCam.csproj`
- Create: `src/MVRCam/App.xaml`, `src/MVRCam/App.xaml.cs`
- Create: `src/MVRCam/Views/MainWindow.xaml`, `MainWindow.xaml.cs`
- Create: `tests/MVRCam.Tests/MVRCam.Tests.csproj`
- Create: `.gitignore`

- [ ] **Step 1: Criar solução e projetos**

Run (PowerShell, na raiz do repo):
```powershell
dotnet new sln -n MVRCam
dotnet new wpf -n MVRCam -o src/MVRCam -f net10.0-windows
dotnet new xunit -n MVRCam.Tests -o tests/MVRCam.Tests -f net10.0
dotnet sln add src/MVRCam/MVRCam.csproj
dotnet sln add tests/MVRCam.Tests/MVRCam.Tests.csproj
dotnet add tests/MVRCam.Tests/MVRCam.Tests.csproj reference src/MVRCam/MVRCam.csproj
```

- [ ] **Step 2: Adicionar pacotes NuGet**

Run:
```powershell
dotnet add src/MVRCam package CommunityToolkit.Mvvm
dotnet add src/MVRCam package Microsoft.Extensions.Hosting
dotnet add src/MVRCam package Microsoft.EntityFrameworkCore.Sqlite
dotnet add src/MVRCam package Microsoft.EntityFrameworkCore.Design
dotnet add src/MVRCam package System.Security.Cryptography.ProtectedData
dotnet add src/MVRCam package LibVLCSharp
dotnet add src/MVRCam package LibVLCSharp.WPF
dotnet add src/MVRCam package VideoLAN.LibVLC.Windows
dotnet add tests/MVRCam.Tests package FluentAssertions
dotnet add tests/MVRCam.Tests package Microsoft.EntityFrameworkCore.Sqlite
```

- [ ] **Step 3: Ajustar `MVRCam.csproj`**

Garantir o conteúdo do `<PropertyGroup>` (a plataforma deve ser x64 por causa dos binários nativos do VLC):

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net10.0-windows</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <UseWPF>true</UseWPF>
    <Platforms>x64</Platforms>
    <PlatformTarget>x64</PlatformTarget>
    <RootNamespace>MVRCam</RootNamespace>
    <AssemblyName>MVRCam</AssemblyName>
  </PropertyGroup>
</Project>
```

- [ ] **Step 4: Substituir `App.xaml` para inicializar o Host**

`src/MVRCam/App.xaml`:
```xml
<Application x:Class="MVRCam.App"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
    <Application.Resources>
        <ResourceDictionary>
            <ResourceDictionary.MergedDictionaries>
                <!-- DarkTheme será adicionado na Task 16 -->
            </ResourceDictionary.MergedDictionaries>
        </ResourceDictionary>
    </Application.Resources>
</Application>
```

`src/MVRCam/App.xaml.cs` (versão mínima desta task — DI cresce nas próximas):
```csharp
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MVRCam.Views;

namespace MVRCam;

public partial class App : Application
{
    private IHost? _host;

    public IServiceProvider Services => _host!.Services;
    public static new App Current => (App)Application.Current;

    protected override async void OnStartup(StartupEventArgs e)
    {
        _host = Host.CreateDefaultBuilder()
            .ConfigureServices(ConfigureServices)
            .ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Information))
            .Build();

        await _host.StartAsync();

        RegisterGlobalExceptionHandlers();

        var main = _host.Services.GetRequiredService<MainWindow>();
        main.Show();

        base.OnStartup(e);
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<MainWindow>();
    }

    private void RegisterGlobalExceptionHandlers()
    {
        DispatcherUnhandledException += (_, args) =>
        {
            _host?.Services.GetService<ILoggerFactory>()?
                .CreateLogger("Global").LogError(args.Exception, "Erro nao tratado na UI");
            args.Handled = true; // app nao fecha por erro de camera
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            _host?.Services.GetService<ILoggerFactory>()?
                .CreateLogger("Global").LogError(args.ExceptionObject as Exception, "Erro nao tratado");
        System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            _host?.Services.GetService<ILoggerFactory>()?
                .CreateLogger("Global").LogError(args.Exception, "Erro nao observado em Task");
            args.SetObserved();
        };
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            await _host.StopAsync();
            _host.Dispose();
        }
        base.OnExit(e);
    }
}
```

Remover de `App.xaml` o atributo `StartupUri` se o template o tiver gerado (a janela é aberta manualmente).

- [ ] **Step 5: `MainWindow` placeholder com construtor por DI**

`src/MVRCam/Views/MainWindow.xaml`:
```xml
<Window x:Class="MVRCam.Views.MainWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="MVRCam" Height="720" Width="1200"
        WindowStartupLocation="CenterScreen">
    <Grid>
        <TextBlock Text="MVRCam - inicializado" HorizontalAlignment="Center" VerticalAlignment="Center"/>
    </Grid>
</Window>
```

`src/MVRCam/Views/MainWindow.xaml.cs`:
```csharp
using System.Windows;

namespace MVRCam.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }
}
```

Mover/garantir que o namespace da MainWindow seja `MVRCam.Views` (ajustar `x:Class` e a pasta). Se o template criou `MainWindow` na raiz, mover para `Views/`.

- [ ] **Step 6: `.gitignore`**

`/.gitignore`:
```
bin/
obj/
*.user
.vs/
```

- [ ] **Step 7: Build**

Run: `dotnet build MVRCam.sln`
Expected: build com sucesso (0 erros). Avisos de pacotes nativos são aceitáveis.

- [ ] **Step 8: Smoke run manual**

Run: `dotnet run --project src/MVRCam`
Expected: abre janela "MVRCam - inicializado". Fechar a janela encerra o processo sem travar.

- [ ] **Step 9: Commit**

```bash
git add -A
git commit -m "feat: estrutura inicial (solucao WPF .NET 10, DI, host, projeto de testes)"
```

---

## Task 2: Infraestrutura de caminhos + logging em arquivo

**Files:**
- Create: `src/MVRCam/Infrastructure/AppPaths.cs`
- Create: `src/MVRCam/Services/Logging/FileLogger.cs`
- Create: `src/MVRCam/Services/Logging/FileLoggerProvider.cs`
- Create: `src/MVRCam/Services/Logging/FileLoggerExtensions.cs`
- Modify: `src/MVRCam/App.xaml.cs`

- [ ] **Step 1: `AppPaths`**

`src/MVRCam/Infrastructure/AppPaths.cs`:
```csharp
namespace MVRCam.Infrastructure;

/// <summary>Caminhos de dados do aplicativo em %AppData%\MVRCam.</summary>
public static class AppPaths
{
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MVRCam");

    public static string LogsDirectory { get; } = Path.Combine(Root, "logs");

    public static string DatabaseFile { get; } = Path.Combine(Root, "mvrcam.db");

    /// <summary>Garante que as pastas existam.</summary>
    public static void EnsureCreated()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(LogsDirectory);
    }
}
```

- [ ] **Step 2: Logger de arquivo simples (rotação diária)**

`src/MVRCam/Services/Logging/FileLogger.cs`:
```csharp
using Microsoft.Extensions.Logging;
using MVRCam.Infrastructure;

namespace MVRCam.Services.Logging;

/// <summary>Logger que grava em arquivo diario %AppData%\MVRCam\logs\mvrcam-yyyyMMdd.log.</summary>
internal sealed class FileLogger(string categoryName, LogLevel minLevel) : ILogger
{
    private static readonly object _gate = new();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel >= minLevel && logLevel != LogLevel.None;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
        Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel)) return;

        var time = DateTimeOffset.Now;
        var line = $"{time:yyyy-MM-dd HH:mm:ss.fff} [{logLevel}] {categoryName}: {formatter(state, exception)}";
        if (exception is not null) line += Environment.NewLine + exception;

        var file = Path.Combine(AppPaths.LogsDirectory, $"mvrcam-{time:yyyyMMdd}.log");
        lock (_gate)
        {
            try { File.AppendAllText(file, line + Environment.NewLine); }
            catch { /* logging nao pode derrubar o app */ }
        }
    }
}
```

`src/MVRCam/Services/Logging/FileLoggerProvider.cs`:
```csharp
using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace MVRCam.Services.Logging;

public sealed class FileLoggerProvider(LogLevel minLevel) : ILoggerProvider
{
    private readonly ConcurrentDictionary<string, FileLogger> _loggers = new();

    public ILogger CreateLogger(string categoryName) =>
        _loggers.GetOrAdd(categoryName, name => new FileLogger(name, minLevel));

    public void Dispose() => _loggers.Clear();
}
```

`src/MVRCam/Services/Logging/FileLoggerExtensions.cs`:
```csharp
using Microsoft.Extensions.Logging;

namespace MVRCam.Services.Logging;

public static class FileLoggerExtensions
{
    public static ILoggingBuilder AddFileLogger(this ILoggingBuilder builder, LogLevel minLevel = LogLevel.Information)
    {
        builder.AddProvider(new FileLoggerProvider(minLevel));
        return builder;
    }
}
```

- [ ] **Step 3: Ligar no `App.xaml.cs`**

Em `App.OnStartup`, antes de construir o host, garantir as pastas:
```csharp
MVRCam.Infrastructure.AppPaths.EnsureCreated();
```

Na configuração de logging do host, trocar o bloco por:
```csharp
.ConfigureLogging(logging =>
{
    logging.SetMinimumLevel(LogLevel.Information);
    logging.AddFileLogger(LogLevel.Information);
})
```
(adicionar `using MVRCam.Services.Logging;`)

Após `main.Show();`, registrar log de inicialização:
```csharp
_host.Services.GetRequiredService<ILoggerFactory>()
    .CreateLogger("App").LogInformation("MVRCam iniciado");
```

- [ ] **Step 4: Build + verificação manual**

Run: `dotnet build MVRCam.sln` → sucesso.
Run: `dotnet run --project src/MVRCam`, fechar.
Verificar manualmente: existe arquivo em `%AppData%\MVRCam\logs\mvrcam-<hoje>.log` contendo "MVRCam iniciado".

- [ ] **Step 5: Commit**

```bash
git add -A
git commit -m "feat: caminhos AppData e logging em arquivo diario"
```

---

## Task 3: Models e enums

**Files:**
- Create: `src/MVRCam/Models/Camera.cs`
- Create: `src/MVRCam/Models/AppSetting.cs`
- Create: `src/MVRCam/Models/CameraConnectionState.cs`
- Create: `src/MVRCam/Models/GridLayout.cs`
- Create: `src/MVRCam/Models/ConnectionTestResult.cs`
- Create: `src/MVRCam/Models/AppConfig.cs`

- [ ] **Step 1: `Camera`**

```csharp
namespace MVRCam.Models;

public class Camera
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Host { get; set; }
    public int Port { get; set; } = 554;
    public string? Username { get; set; }
    /// <summary>Senha protegida por DPAPI (Base64). Nunca em texto puro.</summary>
    public string? ProtectedPassword { get; set; }
    public string? RtspUrl { get; set; }
    public string? Manufacturer { get; set; }
    public string? Model { get; set; }
    public string? Notes { get; set; }
    public bool IsEnabled { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
```

- [ ] **Step 2: `AppSetting`**

```csharp
namespace MVRCam.Models;

public class AppSetting
{
    public int Id { get; set; }
    public string Key { get; set; } = string.Empty;
    public string? Value { get; set; }
}
```

- [ ] **Step 3: enums e resultados**

`CameraConnectionState.cs`:
```csharp
namespace MVRCam.Models;

public enum CameraConnectionState
{
    Disconnected,
    Connecting,
    Online,
    Error,
    Reconnecting
}
```

`GridLayout.cs`:
```csharp
namespace MVRCam.Models;

public enum GridLayout
{
    Single = 1,
    Grid2x2 = 2,
    Grid3x3 = 3,
    Grid4x4 = 4
}

public static class GridLayoutExtensions
{
    /// <summary>Numero de linhas/colunas do UniformGrid e capacidade total.</summary>
    public static int Dimension(this GridLayout layout) => (int)layout;
    public static int Capacity(this GridLayout layout) => (int)layout * (int)layout;
}
```

`ConnectionTestResult.cs`:
```csharp
namespace MVRCam.Models;

public sealed record ConnectionTestResult(bool Success, string Message)
{
    public static ConnectionTestResult Ok() => new(true, "Conexao bem-sucedida.");
    public static ConnectionTestResult Fail(string message) => new(false, message);
}
```

`AppConfig.cs` (POCO tipado das configurações):
```csharp
namespace MVRCam.Models;

public sealed class AppConfig
{
    public int ConnectionTimeoutSeconds { get; set; } = 10;
    public int MaxFastReconnectAttempts { get; set; } = 3;
    public GridLayout DefaultLayout { get; set; } = GridLayout.Grid2x2;
    public bool AutoStartStreams { get; set; } = false;
    public bool LowLatency { get; set; } = true;
    public GridLayout LastUsedLayout { get; set; } = GridLayout.Grid2x2;
}
```

- [ ] **Step 4: Build**

Run: `dotnet build MVRCam.sln` → sucesso.

- [ ] **Step 5: Commit**

```bash
git add -A
git commit -m "feat: models e enums (Camera, AppSetting, estados, layout, config)"
```

---

## Task 4: EF Core — DbContext, migration inicial, criação automática

**Files:**
- Create: `src/MVRCam/Data/AppDbContext.cs`
- Create: `src/MVRCam/Data/DesignTimeDbContextFactory.cs`
- Modify: `src/MVRCam/App.xaml.cs`
- Generated: `src/MVRCam/Data/Migrations/*`

- [ ] **Step 1: `AppDbContext`**

```csharp
using Microsoft.EntityFrameworkCore;
using MVRCam.Models;

namespace MVRCam.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Camera> Cameras => Set<Camera>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Camera>(e =>
        {
            e.HasKey(c => c.Id);
            e.Property(c => c.Name).IsRequired().HasMaxLength(200);
            e.Property(c => c.Port).HasDefaultValue(554);
            e.Property(c => c.IsEnabled).HasDefaultValue(true);
        });

        modelBuilder.Entity<AppSetting>(e =>
        {
            e.HasKey(s => s.Id);
            e.Property(s => s.Key).IsRequired().HasMaxLength(100);
            e.HasIndex(s => s.Key).IsUnique();
        });
    }
}
```

- [ ] **Step 2: Factory de design-time (para `dotnet ef`)**

`src/MVRCam/Data/DesignTimeDbContextFactory.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using MVRCam.Infrastructure;

namespace MVRCam.Data;

/// <summary>Usado apenas pelo CLI dotnet-ef para gerar migrations.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={AppPaths.DatabaseFile}")
            .Options;
        return new AppDbContext(options);
    }
}
```

- [ ] **Step 3: Instalar a ferramenta `dotnet-ef` (se necessário) e gerar a migration**

Run:
```powershell
dotnet tool install --global dotnet-ef
dotnet ef migrations add InitialCreate --project src/MVRCam --output-dir Data/Migrations
```
Expected: pasta `src/MVRCam/Data/Migrations` criada com `InitialCreate`.

- [ ] **Step 4: Registrar a factory e aplicar migration no startup**

Em `App.ConfigureServices` adicionar:
```csharp
services.AddDbContextFactory<AppDbContext>(options =>
    options.UseSqlite($"Data Source={MVRCam.Infrastructure.AppPaths.DatabaseFile}"));
```
(adicionar `using Microsoft.EntityFrameworkCore;`, `using MVRCam.Data;`)

Em `OnStartup`, após `await _host.StartAsync();` e antes de abrir a janela:
```csharp
using (var scope = _host.Services.CreateScope())
{
    var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
    await using var db = await factory.CreateDbContextAsync();
    await db.Database.MigrateAsync(); // cria o banco/tabelas na 1a execucao
}
```
Envolver em try/catch que loga erro de banco e segue (sem derrubar o app).

- [ ] **Step 5: Build + verificação manual**

Run: `dotnet build MVRCam.sln` → sucesso.
Run: `dotnet run --project src/MVRCam`, fechar.
Verificar manualmente: arquivo `%AppData%\MVRCam\mvrcam.db` criado. (Opcional: abrir com DB Browser e conferir tabelas `Cameras`, `AppSettings`, `__EFMigrationsHistory`.)

- [ ] **Step 6: Commit**

```bash
git add -A
git commit -m "feat: EF Core + SQLite (DbContext, migration inicial, criacao automatica)"
```

---

## Task 5: Proteção de credenciais (DPAPI) — TDD

**Files:**
- Create: `src/MVRCam/Services/Security/ICredentialProtector.cs`
- Create: `src/MVRCam/Services/Security/DpapiCredentialProtector.cs`
- Create: `tests/MVRCam.Tests/Security/DpapiCredentialProtectorTests.cs`
- Modify: `src/MVRCam/App.xaml.cs` (registro DI)

> Nota: testes DPAPI rodam no contexto do usuário Windows atual. O projeto de testes tem como alvo `net10.0` (sem `-windows`); `System.Security.Cryptography.ProtectedData` é multiplataforma no pacote, mas só funciona no Windows. Como o ambiente é Windows, ok.

- [ ] **Step 1: Interface**

`src/MVRCam/Services/Security/ICredentialProtector.cs`:
```csharp
namespace MVRCam.Services.Security;

public interface ICredentialProtector
{
    /// <summary>Protege um texto e devolve string Base64 segura para persistir.</summary>
    string Protect(string plainText);

    /// <summary>Reverte o Protect. Lanca em entrada invalida.</summary>
    string Unprotect(string protectedText);
}
```

- [ ] **Step 2: Escrever o teste que falha**

`tests/MVRCam.Tests/Security/DpapiCredentialProtectorTests.cs`:
```csharp
using FluentAssertions;
using MVRCam.Services.Security;
using Xunit;

namespace MVRCam.Tests.Security;

public class DpapiCredentialProtectorTests
{
    private readonly ICredentialProtector _protector = new DpapiCredentialProtector();

    [Fact]
    public void Protect_Then_Unprotect_Returns_Original()
    {
        var original = "minhaSenha@123";

        var protectedText = _protector.Protect(original);
        var result = _protector.Unprotect(protectedText);

        protectedText.Should().NotBe(original);
        result.Should().Be(original);
    }

    [Fact]
    public void Protect_EmptyString_RoundTrips_To_Empty()
    {
        _protector.Unprotect(_protector.Protect(string.Empty)).Should().Be(string.Empty);
    }

    [Fact]
    public void Protect_ProducesDifferentCipher_ForSameInput()
    {
        // DPAPI usa entropia/IV interno; dois protects podem diferir
        var a = _protector.Protect("abc");
        var b = _protector.Protect("abc");
        _protector.Unprotect(a).Should().Be("abc");
        _protector.Unprotect(b).Should().Be("abc");
    }
}
```

- [ ] **Step 3: Rodar o teste (deve falhar a compilação — classe ainda não existe)**

Run: `dotnet test --filter DpapiCredentialProtectorTests`
Expected: FALHA (tipo `DpapiCredentialProtector` não existe).

- [ ] **Step 4: Implementar**

`src/MVRCam/Services/Security/DpapiCredentialProtector.cs`:
```csharp
using System.Security.Cryptography;
using System.Text;

namespace MVRCam.Services.Security;

/// <summary>Protege credenciais com Windows DPAPI no escopo do usuario atual.</summary>
public sealed class DpapiCredentialProtector : ICredentialProtector
{
    public string Protect(string plainText)
    {
        ArgumentNullException.ThrowIfNull(plainText);
        var bytes = Encoding.UTF8.GetBytes(plainText);
        var encrypted = ProtectedData.Protect(bytes, optionalEntropy: null, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(encrypted);
    }

    public string Unprotect(string protectedText)
    {
        ArgumentNullException.ThrowIfNull(protectedText);
        if (protectedText.Length == 0) return string.Empty;
        var encrypted = Convert.FromBase64String(protectedText);
        var bytes = ProtectedData.Unprotect(encrypted, optionalEntropy: null, DataProtectionScope.CurrentUser);
        return Encoding.UTF8.GetString(bytes);
    }
}
```

- [ ] **Step 5: Rodar o teste (deve passar)**

Run: `dotnet test --filter DpapiCredentialProtectorTests`
Expected: PASS (3 testes verdes).

- [ ] **Step 6: Registrar no DI**

Em `App.ConfigureServices`:
```csharp
services.AddSingleton<ICredentialProtector, DpapiCredentialProtector>();
```
(adicionar `using MVRCam.Services.Security;`)

- [ ] **Step 7: Build + commit**

Run: `dotnet build MVRCam.sln` → sucesso.
```bash
git add -A
git commit -m "feat: protecao de senha com DPAPI (ICredentialProtector) + testes"
```

---

## Task 6: Repositórios (TDD contra SQLite real)

**Files:**
- Create: `src/MVRCam/Data/Repositories/ICameraRepository.cs`
- Create: `src/MVRCam/Data/Repositories/CameraRepository.cs`
- Create: `src/MVRCam/Data/Repositories/IAppSettingsRepository.cs`
- Create: `src/MVRCam/Data/Repositories/AppSettingsRepository.cs`
- Create: `tests/MVRCam.Tests/TestSupport/SqliteTestContextFactory.cs`
- Create: `tests/MVRCam.Tests/Data/CameraRepositoryTests.cs`
- Create: `tests/MVRCam.Tests/Data/AppSettingsRepositoryTests.cs`
- Modify: `src/MVRCam/App.xaml.cs` (registro DI)

- [ ] **Step 1: Interfaces**

`ICameraRepository.cs`:
```csharp
using MVRCam.Models;

namespace MVRCam.Data.Repositories;

public interface ICameraRepository
{
    Task<IReadOnlyList<Camera>> GetAllAsync(CancellationToken ct = default);
    Task<Camera?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<Camera> AddAsync(Camera camera, CancellationToken ct = default);
    Task UpdateAsync(Camera camera, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
}
```

`IAppSettingsRepository.cs`:
```csharp
namespace MVRCam.Data.Repositories;

public interface IAppSettingsRepository
{
    Task<string?> GetAsync(string key, CancellationToken ct = default);
    Task SetAsync(string key, string? value, CancellationToken ct = default);
    Task<IReadOnlyDictionary<string, string?>> GetAllAsync(CancellationToken ct = default);
}
```

- [ ] **Step 2: Helper de teste com SQLite real (arquivo temporário)**

`tests/MVRCam.Tests/TestSupport/SqliteTestContextFactory.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using MVRCam.Data;

namespace MVRCam.Tests.TestSupport;

/// <summary>
/// Fornece um IDbContextFactory&lt;AppDbContext&gt; apontando para um arquivo SQLite temporario.
/// Implementa IDisposable para apagar o arquivo no fim do teste.
/// </summary>
public sealed class SqliteTestContextFactory : IDbContextFactory<AppDbContext>, IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"mvrcam-test-{Guid.NewGuid():N}.db");
    private readonly DbContextOptions<AppDbContext> _options;

    public SqliteTestContextFactory()
    {
        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={_path}")
            .Options;
        using var db = CreateDbContext();
        db.Database.EnsureCreated();
    }

    public AppDbContext CreateDbContext() => new(_options);

    public void Dispose()
    {
        if (File.Exists(_path)) File.Delete(_path);
    }
}
```

- [ ] **Step 3: Testes do `CameraRepository` (falham primeiro)**

`tests/MVRCam.Tests/Data/CameraRepositoryTests.cs`:
```csharp
using FluentAssertions;
using MVRCam.Data.Repositories;
using MVRCam.Models;
using MVRCam.Tests.TestSupport;
using Xunit;

namespace MVRCam.Tests.Data;

public class CameraRepositoryTests
{
    private static Camera NewCamera(string name = "Cam") => new()
    {
        Name = name, Host = "192.168.1.10", Port = 554,
        RtspUrl = "rtsp://192.168.1.10:554/stream1", IsEnabled = true
    };

    [Fact]
    public async Task Add_Sets_Id_And_Timestamps()
    {
        using var factory = new SqliteTestContextFactory();
        var repo = new CameraRepository(factory);

        var saved = await repo.AddAsync(NewCamera());

        saved.Id.Should().BeGreaterThan(0);
        saved.CreatedAt.Should().NotBe(default);
        saved.UpdatedAt.Should().NotBe(default);
    }

    [Fact]
    public async Task GetAll_Returns_Added_Cameras()
    {
        using var factory = new SqliteTestContextFactory();
        var repo = new CameraRepository(factory);
        await repo.AddAsync(NewCamera("A"));
        await repo.AddAsync(NewCamera("B"));

        var all = await repo.GetAllAsync();

        all.Select(c => c.Name).Should().BeEquivalentTo(["A", "B"]);
    }

    [Fact]
    public async Task Update_Persists_Changes_And_Bumps_UpdatedAt()
    {
        using var factory = new SqliteTestContextFactory();
        var repo = new CameraRepository(factory);
        var saved = await repo.AddAsync(NewCamera("Old"));
        var firstUpdatedAt = saved.UpdatedAt;

        saved.Name = "New";
        await repo.UpdateAsync(saved);
        var reloaded = await repo.GetByIdAsync(saved.Id);

        reloaded!.Name.Should().Be("New");
        reloaded.UpdatedAt.Should().BeOnOrAfter(firstUpdatedAt);
    }

    [Fact]
    public async Task Delete_Removes_Camera()
    {
        using var factory = new SqliteTestContextFactory();
        var repo = new CameraRepository(factory);
        var saved = await repo.AddAsync(NewCamera());

        await repo.DeleteAsync(saved.Id);

        (await repo.GetByIdAsync(saved.Id)).Should().BeNull();
    }
}
```

- [ ] **Step 4: Rodar (deve falhar — `CameraRepository` não existe)**

Run: `dotnet test --filter CameraRepositoryTests`
Expected: FALHA de compilação.

- [ ] **Step 5: Implementar `CameraRepository`**

`src/MVRCam/Data/Repositories/CameraRepository.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using MVRCam.Models;

namespace MVRCam.Data.Repositories;

public sealed class CameraRepository(IDbContextFactory<AppDbContext> factory) : ICameraRepository
{
    public async Task<IReadOnlyList<Camera>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Cameras.AsNoTracking().OrderBy(c => c.Name).ToListAsync(ct);
    }

    public async Task<Camera?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Cameras.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct);
    }

    public async Task<Camera> AddAsync(Camera camera, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var now = DateTime.UtcNow;
        camera.CreatedAt = now;
        camera.UpdatedAt = now;
        db.Cameras.Add(camera);
        await db.SaveChangesAsync(ct);
        return camera;
    }

    public async Task UpdateAsync(Camera camera, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        camera.UpdatedAt = DateTime.UtcNow;
        db.Cameras.Update(camera);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var entity = await db.Cameras.FindAsync([id], ct);
        if (entity is null) return;
        db.Cameras.Remove(entity);
        await db.SaveChangesAsync(ct);
    }
}
```

- [ ] **Step 6: Rodar (deve passar)**

Run: `dotnet test --filter CameraRepositoryTests`
Expected: PASS (4 testes).

- [ ] **Step 7: Testes do `AppSettingsRepository` (falham primeiro)**

`tests/MVRCam.Tests/Data/AppSettingsRepositoryTests.cs`:
```csharp
using FluentAssertions;
using MVRCam.Data.Repositories;
using MVRCam.Tests.TestSupport;
using Xunit;

namespace MVRCam.Tests.Data;

public class AppSettingsRepositoryTests
{
    [Fact]
    public async Task Set_Then_Get_Returns_Value()
    {
        using var factory = new SqliteTestContextFactory();
        var repo = new AppSettingsRepository(factory);

        await repo.SetAsync("layout", "Grid3x3");

        (await repo.GetAsync("layout")).Should().Be("Grid3x3");
    }

    [Fact]
    public async Task Set_Existing_Key_Updates_Value()
    {
        using var factory = new SqliteTestContextFactory();
        var repo = new AppSettingsRepository(factory);
        await repo.SetAsync("layout", "Single");

        await repo.SetAsync("layout", "Grid4x4");

        (await repo.GetAsync("layout")).Should().Be("Grid4x4");
    }

    [Fact]
    public async Task Get_Unknown_Key_Returns_Null()
    {
        using var factory = new SqliteTestContextFactory();
        var repo = new AppSettingsRepository(factory);

        (await repo.GetAsync("missing")).Should().BeNull();
    }
}
```

- [ ] **Step 8: Implementar `AppSettingsRepository`**

`src/MVRCam/Data/Repositories/AppSettingsRepository.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using MVRCam.Models;

namespace MVRCam.Data.Repositories;

public sealed class AppSettingsRepository(IDbContextFactory<AppDbContext> factory) : IAppSettingsRepository
{
    public async Task<string?> GetAsync(string key, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return (await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == key, ct))?.Value;
    }

    public async Task SetAsync(string key, string? value, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var existing = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (existing is null)
            db.AppSettings.Add(new AppSetting { Key = key, Value = value });
        else
            existing.Value = value;
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyDictionary<string, string?>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.AppSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value, ct);
    }
}
```

- [ ] **Step 9: Rodar todos os testes (devem passar)**

Run: `dotnet test`
Expected: PASS (todos verdes).

- [ ] **Step 10: Registrar no DI**

Em `App.ConfigureServices`:
```csharp
services.AddSingleton<ICameraRepository, CameraRepository>();
services.AddSingleton<IAppSettingsRepository, AppSettingsRepository>();
```
(adicionar `using MVRCam.Data.Repositories;`)

- [ ] **Step 11: Build + commit**

Run: `dotnet build MVRCam.sln` → sucesso.
```bash
git add -A
git commit -m "feat: repositorios de cameras e configuracoes (EF Core) + testes"
```

---

## Task 7: SettingsService (TDD) + chaves de configuração

**Files:**
- Create: `src/MVRCam/Services/ISettingsService.cs`
- Create: `src/MVRCam/Services/SettingsService.cs`
- Create: `tests/MVRCam.Tests/Services/SettingsServiceTests.cs`
- Modify: `src/MVRCam/App.xaml.cs` (registro DI)

- [ ] **Step 1: Interface**

`src/MVRCam/Services/ISettingsService.cs`:
```csharp
using MVRCam.Models;

namespace MVRCam.Services;

public interface ISettingsService
{
    /// <summary>Le todas as configuracoes do banco, aplicando defaults.</summary>
    Task<AppConfig> LoadAsync(CancellationToken ct = default);
    /// <summary>Persiste todas as configuracoes.</summary>
    Task SaveAsync(AppConfig config, CancellationToken ct = default);
    /// <summary>Persiste apenas o ultimo layout usado.</summary>
    Task SaveLastLayoutAsync(GridLayout layout, CancellationToken ct = default);
}
```

- [ ] **Step 2: Teste (usa um fake in-memory de `IAppSettingsRepository`)**

`tests/MVRCam.Tests/Services/SettingsServiceTests.cs`:
```csharp
using FluentAssertions;
using MVRCam.Data.Repositories;
using MVRCam.Models;
using MVRCam.Services;
using Xunit;

namespace MVRCam.Tests.Services;

public class SettingsServiceTests
{
    private sealed class FakeSettingsRepo : IAppSettingsRepository
    {
        private readonly Dictionary<string, string?> _store = new();
        public Task<string?> GetAsync(string key, CancellationToken ct = default)
            => Task.FromResult(_store.GetValueOrDefault(key));
        public Task SetAsync(string key, string? value, CancellationToken ct = default)
        { _store[key] = value; return Task.CompletedTask; }
        public Task<IReadOnlyDictionary<string, string?>> GetAllAsync(CancellationToken ct = default)
            => Task.FromResult((IReadOnlyDictionary<string, string?>)_store);
    }

    [Fact]
    public async Task Load_Without_Saved_Values_Returns_Defaults()
    {
        var svc = new SettingsService(new FakeSettingsRepo());

        var cfg = await svc.LoadAsync();

        cfg.ConnectionTimeoutSeconds.Should().Be(10);
        cfg.MaxFastReconnectAttempts.Should().Be(3);
        cfg.DefaultLayout.Should().Be(GridLayout.Grid2x2);
        cfg.AutoStartStreams.Should().BeFalse();
        cfg.LowLatency.Should().BeTrue();
    }

    [Fact]
    public async Task Save_Then_Load_RoundTrips()
    {
        var svc = new SettingsService(new FakeSettingsRepo());
        var cfg = new AppConfig
        {
            ConnectionTimeoutSeconds = 7,
            MaxFastReconnectAttempts = 5,
            DefaultLayout = GridLayout.Grid4x4,
            AutoStartStreams = true,
            LowLatency = false,
            LastUsedLayout = GridLayout.Single
        };

        await svc.SaveAsync(cfg);
        var loaded = await svc.LoadAsync();

        loaded.Should().BeEquivalentTo(cfg);
    }
}
```

- [ ] **Step 3: Rodar (deve falhar)**

Run: `dotnet test --filter SettingsServiceTests` → FALHA (classe inexistente).

- [ ] **Step 4: Implementar `SettingsService`**

`src/MVRCam/Services/SettingsService.cs`:
```csharp
using System.Globalization;
using MVRCam.Data.Repositories;
using MVRCam.Models;

namespace MVRCam.Services;

public sealed class SettingsService(IAppSettingsRepository repo) : ISettingsService
{
    private static class Keys
    {
        public const string Timeout = "connection.timeoutSeconds";
        public const string MaxFastReconnect = "reconnect.maxFastAttempts";
        public const string DefaultLayout = "layout.default";
        public const string AutoStart = "streams.autoStart";
        public const string LowLatency = "vlc.lowLatency";
        public const string LastLayout = "layout.last";
    }

    public async Task<AppConfig> LoadAsync(CancellationToken ct = default)
    {
        var all = await repo.GetAllAsync(ct);
        var cfg = new AppConfig();

        if (all.TryGetValue(Keys.Timeout, out var t) && int.TryParse(t, out var ti)) cfg.ConnectionTimeoutSeconds = ti;
        if (all.TryGetValue(Keys.MaxFastReconnect, out var m) && int.TryParse(m, out var mi)) cfg.MaxFastReconnectAttempts = mi;
        if (all.TryGetValue(Keys.DefaultLayout, out var d) && Enum.TryParse<GridLayout>(d, out var dl)) cfg.DefaultLayout = dl;
        if (all.TryGetValue(Keys.AutoStart, out var a) && bool.TryParse(a, out var ab)) cfg.AutoStartStreams = ab;
        if (all.TryGetValue(Keys.LowLatency, out var l) && bool.TryParse(l, out var lb)) cfg.LowLatency = lb;
        if (all.TryGetValue(Keys.LastLayout, out var ll) && Enum.TryParse<GridLayout>(ll, out var lll)) cfg.LastUsedLayout = lll;

        return cfg;
    }

    public async Task SaveAsync(AppConfig config, CancellationToken ct = default)
    {
        await repo.SetAsync(Keys.Timeout, config.ConnectionTimeoutSeconds.ToString(CultureInfo.InvariantCulture), ct);
        await repo.SetAsync(Keys.MaxFastReconnect, config.MaxFastReconnectAttempts.ToString(CultureInfo.InvariantCulture), ct);
        await repo.SetAsync(Keys.DefaultLayout, config.DefaultLayout.ToString(), ct);
        await repo.SetAsync(Keys.AutoStart, config.AutoStartStreams.ToString(), ct);
        await repo.SetAsync(Keys.LowLatency, config.LowLatency.ToString(), ct);
        await repo.SetAsync(Keys.LastLayout, config.LastUsedLayout.ToString(), ct);
    }

    public Task SaveLastLayoutAsync(GridLayout layout, CancellationToken ct = default)
        => repo.SetAsync(Keys.LastLayout, layout.ToString(), ct);
}
```

- [ ] **Step 5: Rodar (deve passar) + registrar DI**

Run: `dotnet test --filter SettingsServiceTests` → PASS.
Em `App.ConfigureServices`:
```csharp
services.AddSingleton<ISettingsService, SettingsService>();
```
(adicionar `using MVRCam.Services;`)

- [ ] **Step 6: Build + commit**

Run: `dotnet build MVRCam.sln` → sucesso.
```bash
git add -A
git commit -m "feat: SettingsService com defaults e persistencia + testes"
```

---

## Task 8: RtspUrlBuilder + VlcOptions + ReconnectionPolicy (TDD nas duas primeiras lógicas puras)

**Files:**
- Create: `src/MVRCam/Infrastructure/RtspUrlBuilder.cs`
- Create: `src/MVRCam/Infrastructure/VlcOptions.cs`
- Create: `src/MVRCam/Infrastructure/ReconnectionPolicy.cs`
- Create: `tests/MVRCam.Tests/Infrastructure/RtspUrlBuilderTests.cs`
- Create: `tests/MVRCam.Tests/Infrastructure/ReconnectionPolicyTests.cs`

- [ ] **Step 1: Teste do `RtspUrlBuilder` (falha primeiro)**

`tests/MVRCam.Tests/Infrastructure/RtspUrlBuilderTests.cs`:
```csharp
using FluentAssertions;
using MVRCam.Infrastructure;
using MVRCam.Models;
using Xunit;

namespace MVRCam.Tests.Infrastructure;

public class RtspUrlBuilderTests
{
    [Fact]
    public void Uses_Manual_RtspUrl_When_Present_Without_Credentials()
    {
        var cam = new Camera { RtspUrl = "rtsp://192.168.1.10:554/stream1" };

        RtspUrlBuilder.Build(cam, password: null)
            .Should().Be("rtsp://192.168.1.10:554/stream1");
    }

    [Fact]
    public void Injects_Credentials_Into_Manual_Url_When_Missing()
    {
        var cam = new Camera { RtspUrl = "rtsp://192.168.1.10:554/stream1", Username = "admin" };

        RtspUrlBuilder.Build(cam, password: "p@ss")
            .Should().Be("rtsp://admin:p%40ss@192.168.1.10:554/stream1");
    }

    [Fact]
    public void Keeps_Existing_Credentials_In_Manual_Url()
    {
        var cam = new Camera { RtspUrl = "rtsp://user:pwd@192.168.1.10:554/stream1", Username = "admin" };

        RtspUrlBuilder.Build(cam, password: "ignored")
            .Should().Be("rtsp://user:pwd@192.168.1.10:554/stream1");
    }

    [Fact]
    public void Throws_When_No_Url_And_No_Host()
    {
        var cam = new Camera();
        var act = () => RtspUrlBuilder.Build(cam, null);
        act.Should().Throw<InvalidOperationException>();
    }
}
```

- [ ] **Step 2: Rodar (deve falhar)**

Run: `dotnet test --filter RtspUrlBuilderTests` → FALHA.

- [ ] **Step 3: Implementar `RtspUrlBuilder`**

`src/MVRCam/Infrastructure/RtspUrlBuilder.cs`:
```csharp
using System.Text;
using MVRCam.Models;

namespace MVRCam.Infrastructure;

/// <summary>
/// Monta a URL RTSP final usada pelo player. Prioriza RtspUrl manual.
/// Se a URL manual nao tiver credenciais e houver usuario/senha, injeta-os (URL-encoded).
/// </summary>
public static class RtspUrlBuilder
{
    public static string Build(Camera camera, string? password)
    {
        if (!string.IsNullOrWhiteSpace(camera.RtspUrl))
            return InjectCredentialsIfNeeded(camera.RtspUrl.Trim(), camera.Username, password);

        if (string.IsNullOrWhiteSpace(camera.Host))
            throw new InvalidOperationException("Camera sem RtspUrl e sem Host: impossivel montar a URL.");

        var sb = new StringBuilder("rtsp://");
        AppendCredentials(sb, camera.Username, password);
        sb.Append(camera.Host);
        if (camera.Port > 0) sb.Append(':').Append(camera.Port);
        sb.Append('/');
        return sb.ToString();
    }

    private static string InjectCredentialsIfNeeded(string url, string? user, string? password)
    {
        if (string.IsNullOrWhiteSpace(user)) return url;

        var schemeSep = url.IndexOf("://", StringComparison.Ordinal);
        if (schemeSep < 0) return url;

        var afterScheme = url[(schemeSep + 3)..];
        if (afterScheme.Contains('@')) return url; // ja tem credenciais

        var scheme = url[..(schemeSep + 3)];
        var sb = new StringBuilder(scheme);
        AppendCredentials(sb, user, password);
        sb.Append(afterScheme);
        return sb.ToString();
    }

    private static void AppendCredentials(StringBuilder sb, string? user, string? password)
    {
        if (string.IsNullOrWhiteSpace(user)) return;
        sb.Append(Uri.EscapeDataString(user));
        if (!string.IsNullOrEmpty(password))
            sb.Append(':').Append(Uri.EscapeDataString(password));
        sb.Append('@');
    }
}
```

- [ ] **Step 4: Rodar (deve passar)**

Run: `dotnet test --filter RtspUrlBuilderTests` → PASS (4 testes).

- [ ] **Step 5: Teste da `ReconnectionPolicy` (falha primeiro)**

`tests/MVRCam.Tests/Infrastructure/ReconnectionPolicyTests.cs`:
```csharp
using FluentAssertions;
using MVRCam.Infrastructure;
using Xunit;

namespace MVRCam.Tests.Infrastructure;

public class ReconnectionPolicyTests
{
    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 5)]
    [InlineData(3, 10)]
    [InlineData(4, 15)]
    [InlineData(10, 15)]
    public void DelayFor_Returns_Expected_Seconds(int attempt, int expectedSeconds)
    {
        ReconnectionPolicy.DelayForAttempt(attempt)
            .Should().Be(TimeSpan.FromSeconds(expectedSeconds));
    }

    [Fact]
    public void DelayFor_Attempt_Below_One_Is_Treated_As_First()
    {
        ReconnectionPolicy.DelayForAttempt(0).Should().Be(TimeSpan.FromSeconds(2));
    }
}
```

- [ ] **Step 6: Rodar (deve falhar)**

Run: `dotnet test --filter ReconnectionPolicyTests` → FALHA.

- [ ] **Step 7: Implementar `ReconnectionPolicy`**

`src/MVRCam/Infrastructure/ReconnectionPolicy.cs`:
```csharp
namespace MVRCam.Infrastructure;

/// <summary>
/// Politica de backoff para reconexao: 2s, 5s, 10s e depois 15s fixos.
/// </summary>
public static class ReconnectionPolicy
{
    private static readonly int[] _fastDelaysSeconds = [2, 5, 10];
    private const int SteadySeconds = 15;

    public static TimeSpan DelayForAttempt(int attempt)
    {
        if (attempt < 1) attempt = 1;
        return attempt <= _fastDelaysSeconds.Length
            ? TimeSpan.FromSeconds(_fastDelaysSeconds[attempt - 1])
            : TimeSpan.FromSeconds(SteadySeconds);
    }
}
```

- [ ] **Step 8: Rodar (deve passar)**

Run: `dotnet test --filter ReconnectionPolicyTests` → PASS.

- [ ] **Step 9: Implementar `VlcOptions` (sem teste unitário — só configuração)**

`src/MVRCam/Infrastructure/VlcOptions.cs`:
```csharp
using MVRCam.Models;

namespace MVRCam.Infrastructure;

/// <summary>
/// Centraliza as opcoes passadas ao LibVLC/Media. Unico ponto para ajustar latencia.
/// </summary>
public static class VlcOptions
{
    /// <summary>Opcoes globais de criacao do objeto LibVLC.</summary>
    public static string[] LibVlcArgs(AppConfig cfg)
    {
        var caching = cfg.LowLatency ? 150 : 1000;
        return
        [
            "--no-osd",
            "--no-snapshot-preview",
            $"--network-caching={caching}",
            $"--live-caching={caching}",
            "--rtsp-tcp",        // RTSP sobre TCP: mais estavel com perda de pacote
            "--avcodec-hw=none"  // evita problemas de hw decoding instavel; ajustavel no futuro
        ];
    }

    /// <summary>Opcoes por Media (timeout de abertura em microssegundos do LibVLC nao se aplica aqui;
    /// o timeout de teste e controlado por CancellationToken na camada de servico).</summary>
    public static string[] MediaOptions(AppConfig cfg)
    {
        var caching = cfg.LowLatency ? 150 : 1000;
        return
        [
            $":network-caching={caching}",
            ":rtsp-tcp"
        ];
    }
}
```

- [ ] **Step 10: Build + commit**

Run: `dotnet build MVRCam.sln` → sucesso. Run: `dotnet test` → todos verdes.
```bash
git add -A
git commit -m "feat: RtspUrlBuilder, VlcOptions e ReconnectionPolicy + testes"
```

---

## Task 9: Núcleo de vídeo — IVideoPlayerService, ICameraStreamSession (integração LibVLC)

> **Verificação:** build + teste manual (LibVLC é nativo, sem unit test). Inicialização do `Core.Initialize()` do LibVLCSharp é obrigatória uma vez.

**Files:**
- Create: `src/MVRCam/Services/Video/IVideoPlayerService.cs`
- Create: `src/MVRCam/Services/Video/VideoPlayerService.cs`
- Create: `src/MVRCam/Services/Video/ICameraStreamSession.cs`
- Create: `src/MVRCam/Services/Video/CameraStreamSession.cs`
- Modify: `src/MVRCam/App.xaml.cs` (registro DI + `Core.Initialize`)

- [ ] **Step 1: Interfaces**

`src/MVRCam/Services/Video/ICameraStreamSession.cs`:
```csharp
using LibVLCSharp.Shared;
using MVRCam.Models;

namespace MVRCam.Services.Video;

/// <summary>Sessao de stream isolada de UMA camera. Dona de um MediaPlayer + Media.</summary>
public interface ICameraStreamSession : IDisposable
{
    /// <summary>MediaPlayer para o VideoView fazer attach (apenas a View toca nisto).</summary>
    MediaPlayer MediaPlayer { get; }

    event EventHandler<CameraConnectionState>? StateChanged;
    event EventHandler<string>? ErrorOccurred;

    CameraConnectionState State { get; }

    void Start(string rtspUrl);
    void Stop();
}
```

`src/MVRCam/Services/Video/IVideoPlayerService.cs`:
```csharp
namespace MVRCam.Services.Video;

/// <summary>Dono da instancia unica de LibVLC. Cria sessoes por camera.</summary>
public interface IVideoPlayerService : IDisposable
{
    ICameraStreamSession CreateSession();
}
```

- [ ] **Step 2: `CameraStreamSession`**

`src/MVRCam/Services/Video/CameraStreamSession.cs`:
```csharp
using LibVLCSharp.Shared;
using Microsoft.Extensions.Logging;
using MVRCam.Infrastructure;
using MVRCam.Models;

namespace MVRCam.Services.Video;

public sealed class CameraStreamSession : ICameraStreamSession
{
    private readonly LibVLC _libVlc;
    private readonly AppConfig _config;
    private readonly ILogger _logger;
    private Media? _media;
    private bool _disposed;
    private bool _stoppedByUser;

    public MediaPlayer MediaPlayer { get; }
    public CameraConnectionState State { get; private set; } = CameraConnectionState.Disconnected;

    public event EventHandler<CameraConnectionState>? StateChanged;
    public event EventHandler<string>? ErrorOccurred;

    public CameraStreamSession(LibVLC libVlc, AppConfig config, ILogger logger)
    {
        _libVlc = libVlc;
        _config = config;
        _logger = logger;
        MediaPlayer = new MediaPlayer(_libVlc) { EnableHardwareDecoding = false };

        MediaPlayer.Playing += (_, _) => SetState(CameraConnectionState.Online);
        MediaPlayer.Buffering += (_, _) => { if (State != CameraConnectionState.Online) SetState(CameraConnectionState.Connecting); };
        MediaPlayer.EncounteredError += (_, _) => RaiseError("Erro ao reproduzir o stream.");
        MediaPlayer.EndReached += (_, _) =>
        {
            if (!_stoppedByUser) RaiseError("O stream foi encerrado.");
        };
    }

    public void Start(string rtspUrl)
    {
        if (_disposed) return;
        _stoppedByUser = false;
        SetState(CameraConnectionState.Connecting);
        try
        {
            DisposeMedia();
            _media = new Media(_libVlc, rtspUrl, FromType.FromLocation);
            foreach (var opt in VlcOptions.MediaOptions(_config))
                _media.AddOption(opt);

            MediaPlayer.Media = _media;
            MediaPlayer.Play();
            _logger.LogInformation("Stream iniciado");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falha ao iniciar stream");
            RaiseError("Nao foi possivel iniciar o stream.");
        }
    }

    public void Stop()
    {
        _stoppedByUser = true;
        try { MediaPlayer.Stop(); } catch { /* ignore */ }
        SetState(CameraConnectionState.Disconnected);
    }

    private void SetState(CameraConnectionState state)
    {
        State = state;
        StateChanged?.Invoke(this, state);
    }

    private void RaiseError(string friendly)
    {
        SetState(CameraConnectionState.Error);
        ErrorOccurred?.Invoke(this, friendly);
    }

    private void DisposeMedia()
    {
        _media?.Dispose();
        _media = null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { MediaPlayer.Stop(); } catch { /* ignore */ }
        DisposeMedia();
        MediaPlayer.Dispose();
    }
}
```

- [ ] **Step 3: `VideoPlayerService`**

`src/MVRCam/Services/Video/VideoPlayerService.cs`:
```csharp
using LibVLCSharp.Shared;
using Microsoft.Extensions.Logging;
using MVRCam.Models;
using MVRCam.Infrastructure;

namespace MVRCam.Services.Video;

public sealed class VideoPlayerService : IVideoPlayerService
{
    private readonly LibVLC _libVlc;
    private readonly AppConfig _config;
    private readonly ILoggerFactory _loggerFactory;
    private bool _disposed;

    public VideoPlayerService(AppConfig config, ILoggerFactory loggerFactory)
    {
        _config = config;
        _loggerFactory = loggerFactory;
        _libVlc = new LibVLC(VlcOptions.LibVlcArgs(config));
    }

    public ICameraStreamSession CreateSession()
        => new CameraStreamSession(_libVlc, _config, _loggerFactory.CreateLogger<CameraStreamSession>());

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _libVlc.Dispose();
    }
}
```

> **Decisão de DI:** `VideoPlayerService` precisa do `AppConfig` carregado. Vamos carregar o `AppConfig` no startup e registrá-lo como singleton, para `VideoPlayerService` e `CameraConnectionTester` o consumirem. Se o usuário mudar configs em runtime, recriaremos sessões com o novo config (tratado na Task de settings).

- [ ] **Step 4: `Core.Initialize()` + DI no `App.xaml.cs`**

No início de `OnStartup` (antes de construir o host), inicializar o LibVLC nativo:
```csharp
LibVLCSharp.Shared.Core.Initialize();
```

Carregar o `AppConfig` e registrar singletons. Em `OnStartup`, após aplicar a migration, carregar config:
```csharp
var settings = _host.Services.GetRequiredService<ISettingsService>();
var appConfig = await settings.LoadAsync();
// guarda numa propriedade estatica simples para o ConfigureServices? -> melhor: registrar via instancia
```

Como `ConfigureServices` roda antes de termos o banco, registrar `AppConfig` e `IVideoPlayerService` como **factory** que resolve sob demanda. Ajustar `ConfigureServices`:
```csharp
services.AddSingleton(sp =>
{
    // Carrega config de forma sincrona no primeiro uso
    var settings = sp.GetRequiredService<ISettingsService>();
    return settings.LoadAsync().GetAwaiter().GetResult();
});
services.AddSingleton<IVideoPlayerService, VideoPlayerService>();
```
(adicionar `using MVRCam.Services.Video;`)

> Observação: `AppConfig` resolvido como singleton via factory na primeira injeção. Telas de Settings vão alterar o banco e, para refletir em vídeo, exigem reiniciar streams (documentado no README como limitação da v1).

- [ ] **Step 5: Liberar o serviço de vídeo no `OnExit`**

Em `OnExit`, antes de parar o host:
```csharp
(_host?.Services.GetService<IVideoPlayerService>() as IDisposable)?.Dispose();
```

- [ ] **Step 6: Build + verificação manual**

Run: `dotnet build MVRCam.sln` → sucesso.
Run: `dotnet run --project src/MVRCam`, abrir e fechar.
Verificar manualmente no Gerenciador de Tarefas: ao fechar a janela, o processo `MVRCam` encerra (sem ficar pendurado). Log sem exceções de inicialização do VLC.

- [ ] **Step 7: Commit**

```bash
git add -A
git commit -m "feat: nucleo de video LibVLC (IVideoPlayerService, ICameraStreamSession)"
```

---

## Task 10: Teste de conexão RTSP (ICameraConnectionTester)

> Verificação: build + teste manual com uma câmera/URL real.

**Files:**
- Create: `src/MVRCam/Services/Video/ICameraConnectionTester.cs`
- Create: `src/MVRCam/Services/Video/CameraConnectionTester.cs`
- Modify: `src/MVRCam/App.xaml.cs` (registro DI)

- [ ] **Step 1: Interface**

`src/MVRCam/Services/Video/ICameraConnectionTester.cs`:
```csharp
using MVRCam.Models;

namespace MVRCam.Services.Video;

public interface ICameraConnectionTester
{
    Task<ConnectionTestResult> TestAsync(string rtspUrl, TimeSpan timeout, CancellationToken ct = default);
}
```

- [ ] **Step 2: Implementar**

`src/MVRCam/Services/Video/CameraConnectionTester.cs`:
```csharp
using LibVLCSharp.Shared;
using Microsoft.Extensions.Logging;
using MVRCam.Infrastructure;
using MVRCam.Models;

namespace MVRCam.Services.Video;

/// <summary>Abre o stream por alguns segundos para validar conectividade.</summary>
public sealed class CameraConnectionTester(LibVLC libVlc, AppConfig config, ILogger<CameraConnectionTester> logger)
    : ICameraConnectionTester
{
    public async Task<ConnectionTestResult> TestAsync(string rtspUrl, TimeSpan timeout, CancellationToken ct = default)
    {
        var tcs = new TaskCompletionSource<ConnectionTestResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var media = new Media(libVlc, rtspUrl, FromType.FromLocation);
        foreach (var opt in VlcOptions.MediaOptions(config)) media.AddOption(opt);
        using var player = new MediaPlayer(libVlc) { EnableHardwareDecoding = false };

        void OnPlaying(object? s, EventArgs e) => tcs.TrySetResult(ConnectionTestResult.Ok());
        void OnError(object? s, EventArgs e) => tcs.TrySetResult(
            ConnectionTestResult.Fail("Falha ao conectar. Verifique URL, usuario/senha e rede."));

        player.Playing += OnPlaying;
        player.EncounteredError += OnError;

        try
        {
            logger.LogInformation("Iniciando teste de conexao");
            player.Media = media;
            player.Play();

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(timeout);
            var timeoutTask = Task.Delay(Timeout.Infinite, timeoutCts.Token);

            var completed = await Task.WhenAny(tcs.Task, timeoutTask);
            if (completed == tcs.Task) return await tcs.Task;

            return ConnectionTestResult.Fail("Tempo de conexao esgotado (timeout).");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Erro no teste de conexao");
            return ConnectionTestResult.Fail("Erro inesperado ao testar a conexao.");
        }
        finally
        {
            player.Playing -= OnPlaying;
            player.EncounteredError -= OnError;
            try { player.Stop(); } catch { /* ignore */ }
        }
    }
}
```

> **Dependência de `LibVLC`:** o tester precisa da mesma instância nativa. Expor `LibVLC` a partir do `VideoPlayerService`. Adicionar à interface `IVideoPlayerService` a propriedade `LibVLC Native { get; }` e registrar o `LibVLC` como singleton no DI para injeção direta. Ajuste:

Em `IVideoPlayerService` adicionar:
```csharp
LibVLCSharp.Shared.LibVLC Native { get; }
```
Em `VideoPlayerService` implementar `public LibVLC Native => _libVlc;`.

E no DI, registrar o `LibVLC` resolvendo do serviço:
```csharp
services.AddSingleton(sp => ((VideoPlayerService)sp.GetRequiredService<IVideoPlayerService>()).Native);
services.AddSingleton<ICameraConnectionTester, CameraConnectionTester>();
```

- [ ] **Step 3: Build + verificação manual**

Run: `dotnet build MVRCam.sln` → sucesso.
(Teste funcional real ocorre na Task 12, pelo botão "Testar conexão" do diálogo.)

- [ ] **Step 4: Commit**

```bash
git add -A
git commit -m "feat: teste de conexao RTSP (ICameraConnectionTester)"
```

---

## Task 11: Tema escuro (ResourceDictionary)

> Verificação: build + inspeção visual.

**Files:**
- Create: `src/MVRCam/Themes/DarkTheme.xaml`
- Create: `src/MVRCam/Themes/Controls.xaml`
- Modify: `src/MVRCam/App.xaml`

- [ ] **Step 1: `DarkTheme.xaml` (cores + brushes + conversores de estado)**

`src/MVRCam/Themes/DarkTheme.xaml`:
```xml
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
    <!-- Paleta escura -->
    <Color x:Key="BgColor">#FF1E1E1E</Color>
    <Color x:Key="SurfaceColor">#FF252526</Color>
    <Color x:Key="CardColor">#FF2D2D30</Color>
    <Color x:Key="BorderColor">#FF3F3F46</Color>
    <Color x:Key="TextColor">#FFE6E6E6</Color>
    <Color x:Key="MutedTextColor">#FF9D9D9D</Color>
    <Color x:Key="AccentColor">#FF007ACC</Color>

    <SolidColorBrush x:Key="BgBrush" Color="{StaticResource BgColor}"/>
    <SolidColorBrush x:Key="SurfaceBrush" Color="{StaticResource SurfaceColor}"/>
    <SolidColorBrush x:Key="CardBrush" Color="{StaticResource CardColor}"/>
    <SolidColorBrush x:Key="BorderBrush" Color="{StaticResource BorderColor}"/>
    <SolidColorBrush x:Key="TextBrush" Color="{StaticResource TextColor}"/>
    <SolidColorBrush x:Key="MutedTextBrush" Color="{StaticResource MutedTextColor}"/>
    <SolidColorBrush x:Key="AccentBrush" Color="{StaticResource AccentColor}"/>

    <!-- Cores por estado de conexao -->
    <SolidColorBrush x:Key="StatusDisconnectedBrush" Color="#FF9D9D9D"/>
    <SolidColorBrush x:Key="StatusConnectingBrush" Color="#FFD7A100"/>
    <SolidColorBrush x:Key="StatusOnlineBrush" Color="#FF2EA043"/>
    <SolidColorBrush x:Key="StatusErrorBrush" Color="#FFE5534B"/>
    <SolidColorBrush x:Key="StatusReconnectingBrush" Color="#FFD7A100"/>
</ResourceDictionary>
```

- [ ] **Step 2: `Controls.xaml` (estilos base)**

`src/MVRCam/Themes/Controls.xaml`:
```xml
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">

    <Style TargetType="Window">
        <Setter Property="Background" Value="{DynamicResource BgBrush}"/>
        <Setter Property="Foreground" Value="{DynamicResource TextBrush}"/>
    </Style>

    <Style TargetType="TextBlock">
        <Setter Property="Foreground" Value="{DynamicResource TextBrush}"/>
    </Style>

    <Style x:Key="MutedText" TargetType="TextBlock">
        <Setter Property="Foreground" Value="{DynamicResource MutedTextBrush}"/>
        <Setter Property="FontSize" Value="12"/>
    </Style>

    <Style TargetType="Button">
        <Setter Property="Background" Value="{DynamicResource SurfaceBrush}"/>
        <Setter Property="Foreground" Value="{DynamicResource TextBrush}"/>
        <Setter Property="BorderBrush" Value="{DynamicResource BorderBrush}"/>
        <Setter Property="BorderThickness" Value="1"/>
        <Setter Property="Padding" Value="10,6"/>
        <Setter Property="Cursor" Value="Hand"/>
        <Setter Property="Template">
            <Setter.Value>
                <ControlTemplate TargetType="Button">
                    <Border x:Name="b" Background="{TemplateBinding Background}"
                            BorderBrush="{TemplateBinding BorderBrush}"
                            BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="4">
                        <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"
                                          Margin="{TemplateBinding Padding}"/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property="IsMouseOver" Value="True">
                            <Setter TargetName="b" Property="Background" Value="{DynamicResource CardBrush}"/>
                        </Trigger>
                        <Trigger Property="IsEnabled" Value="False">
                            <Setter Property="Opacity" Value="0.5"/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key="AccentButton" TargetType="Button" BasedOn="{StaticResource {x:Type Button}}">
        <Setter Property="Background" Value="{DynamicResource AccentBrush}"/>
        <Setter Property="BorderBrush" Value="{DynamicResource AccentBrush}"/>
    </Style>

    <Style TargetType="TextBox">
        <Setter Property="Background" Value="{DynamicResource SurfaceBrush}"/>
        <Setter Property="Foreground" Value="{DynamicResource TextBrush}"/>
        <Setter Property="BorderBrush" Value="{DynamicResource BorderBrush}"/>
        <Setter Property="Padding" Value="6,4"/>
        <Setter Property="CaretBrush" Value="{DynamicResource TextBrush}"/>
    </Style>

    <Style TargetType="PasswordBox">
        <Setter Property="Background" Value="{DynamicResource SurfaceBrush}"/>
        <Setter Property="Foreground" Value="{DynamicResource TextBrush}"/>
        <Setter Property="BorderBrush" Value="{DynamicResource BorderBrush}"/>
        <Setter Property="Padding" Value="6,4"/>
    </Style>

    <Style x:Key="Card" TargetType="Border">
        <Setter Property="Background" Value="{DynamicResource CardBrush}"/>
        <Setter Property="BorderBrush" Value="{DynamicResource BorderBrush}"/>
        <Setter Property="BorderThickness" Value="1"/>
        <Setter Property="CornerRadius" Value="6"/>
    </Style>
</ResourceDictionary>
```

- [ ] **Step 3: Mesclar no `App.xaml`**

Substituir o bloco `MergedDictionaries` de `App.xaml`:
```xml
<ResourceDictionary.MergedDictionaries>
    <ResourceDictionary Source="Themes/DarkTheme.xaml"/>
    <ResourceDictionary Source="Themes/Controls.xaml"/>
</ResourceDictionary.MergedDictionaries>
```

- [ ] **Step 4: Build + verificação visual**

Run: `dotnet build MVRCam.sln` → sucesso. Run: `dotnet run --project src/MVRCam`.
Verificar: janela com fundo escuro e texto claro.

- [ ] **Step 5: Commit**

```bash
git add -A
git commit -m "feat: tema escuro (DarkTheme + estilos de controles)"
```

---

## Task 12: Diálogo de cadastro/edição de câmera + teste de conexão

> Verificação: build + teste manual (CRUD e botão Testar conexão).

**Files:**
- Create: `src/MVRCam/ViewModels/CameraEditViewModel.cs`
- Create: `src/MVRCam/Views/CameraEditDialog.xaml`, `.xaml.cs`
- Modify: `src/MVRCam/App.xaml.cs` (registro DI do diálogo/VM)

- [ ] **Step 1: `CameraEditViewModel`**

`src/MVRCam/ViewModels/CameraEditViewModel.cs`:
```csharp
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using MVRCam.Infrastructure;
using MVRCam.Models;
using MVRCam.Services;
using MVRCam.Services.Security;
using MVRCam.Services.Video;

namespace MVRCam.ViewModels;

public sealed partial class CameraEditViewModel : ObservableObject
{
    private readonly ICredentialProtector _protector;
    private readonly ICameraConnectionTester _tester;
    private readonly ISettingsService _settings;
    private readonly ILogger<CameraEditViewModel> _logger;

    private readonly Camera _camera;
    private string _plainPassword = string.Empty; // senha digitada (memoria)

    public CameraEditViewModel(Camera camera, ICredentialProtector protector,
        ICameraConnectionTester tester, ISettingsService settings, ILogger<CameraEditViewModel> logger)
    {
        _camera = camera;
        _protector = protector;
        _tester = tester;
        _settings = settings;
        _logger = logger;

        Name = camera.Name;
        Host = camera.Host ?? string.Empty;
        Port = camera.Port;
        Username = camera.Username ?? string.Empty;
        RtspUrl = camera.RtspUrl ?? string.Empty;
        Manufacturer = camera.Manufacturer ?? string.Empty;
        Model = camera.Model ?? string.Empty;
        Notes = camera.Notes ?? string.Empty;
        IsEnabled = camera.IsEnabled;
        // senha protegida nao e exibida; campo comeca vazio
    }

    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private string _host = string.Empty;
    [ObservableProperty] private int _port = 554;
    [ObservableProperty] private string _username = string.Empty;
    [ObservableProperty] private string _rtspUrl = string.Empty;
    [ObservableProperty] private string _manufacturer = string.Empty;
    [ObservableProperty] private string _model = string.Empty;
    [ObservableProperty] private string _notes = string.Empty;
    [ObservableProperty] private bool _isEnabled = true;
    [ObservableProperty] private string _testStatus = string.Empty;
    [ObservableProperty] private bool _isTesting;

    public bool? DialogResult { get; private set; }
    public event EventHandler? RequestClose;

    /// <summary>Recebe a senha do PasswordBox (code-behind), pois PasswordBox nao e bindavel.</summary>
    public void SetPassword(string plain) => _plainPassword = plain ?? string.Empty;

    [RelayCommand]
    private async Task TestConnectionAsync()
    {
        try
        {
            IsTesting = true;
            TestStatus = "Testando...";
            var cfg = await _settings.LoadAsync();
            var pwd = string.IsNullOrEmpty(_plainPassword) && !string.IsNullOrEmpty(_camera.ProtectedPassword)
                ? _protector.Unprotect(_camera.ProtectedPassword)
                : _plainPassword;

            var probe = BuildCameraSnapshot();
            var url = RtspUrlBuilder.Build(probe, pwd);
            var result = await _tester.TestAsync(url, TimeSpan.FromSeconds(cfg.ConnectionTimeoutSeconds));
            TestStatus = result.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao testar conexao da camera");
            TestStatus = "Erro ao testar a conexao.";
        }
        finally { IsTesting = false; }
    }

    [RelayCommand]
    private void Save()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            TestStatus = "Informe um nome para a camera.";
            return;
        }

        _camera.Name = Name.Trim();
        _camera.Host = NullIfBlank(Host);
        _camera.Port = Port;
        _camera.Username = NullIfBlank(Username);
        _camera.RtspUrl = NullIfBlank(RtspUrl);
        _camera.Manufacturer = NullIfBlank(Manufacturer);
        _camera.Model = NullIfBlank(Model);
        _camera.Notes = NullIfBlank(Notes);
        _camera.IsEnabled = IsEnabled;

        // So reprotege a senha se o usuario digitou algo novo
        if (!string.IsNullOrEmpty(_plainPassword))
            _camera.ProtectedPassword = _protector.Protect(_plainPassword);

        DialogResult = true;
        RequestClose?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Cancel()
    {
        DialogResult = false;
        RequestClose?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Devolve a entidade editada (mesma instancia recebida).</summary>
    public Camera GetResult() => _camera;

    private Camera BuildCameraSnapshot() => new()
    {
        Host = NullIfBlank(Host), Port = Port, Username = NullIfBlank(Username),
        RtspUrl = NullIfBlank(RtspUrl)
    };

    private static string? NullIfBlank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
```

- [ ] **Step 2: `CameraEditDialog.xaml`**

`src/MVRCam/Views/CameraEditDialog.xaml`:
```xml
<Window x:Class="MVRCam.Views.CameraEditDialog"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Camera" Height="560" Width="460"
        WindowStartupLocation="CenterOwner" ResizeMode="NoResize">
    <Grid Margin="16">
        <Grid.RowDefinitions>
            <RowDefinition Height="*"/>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="Auto"/>
        </Grid.RowDefinitions>

        <StackPanel Grid.Row="0">
            <TextBlock Text="Nome *"/>
            <TextBox Text="{Binding Name, UpdateSourceTrigger=PropertyChanged}" Margin="0,2,0,8"/>

            <Grid>
                <Grid.ColumnDefinitions>
                    <ColumnDefinition Width="*"/>
                    <ColumnDefinition Width="100"/>
                </Grid.ColumnDefinitions>
                <StackPanel Grid.Column="0" Margin="0,0,8,0">
                    <TextBlock Text="Host / IP"/>
                    <TextBox Text="{Binding Host, UpdateSourceTrigger=PropertyChanged}" Margin="0,2,0,8"/>
                </StackPanel>
                <StackPanel Grid.Column="1">
                    <TextBlock Text="Porta"/>
                    <TextBox Text="{Binding Port, UpdateSourceTrigger=PropertyChanged}" Margin="0,2,0,8"/>
                </StackPanel>
            </Grid>

            <TextBlock Text="Usuario"/>
            <TextBox Text="{Binding Username, UpdateSourceTrigger=PropertyChanged}" Margin="0,2,0,8"/>

            <TextBlock Text="Senha"/>
            <PasswordBox x:Name="PasswordInput" Margin="0,2,0,8"/>

            <TextBlock Text="URL RTSP (manual)"/>
            <TextBox Text="{Binding RtspUrl, UpdateSourceTrigger=PropertyChanged}" Margin="0,2,0,8"/>

            <Grid>
                <Grid.ColumnDefinitions>
                    <ColumnDefinition Width="*"/>
                    <ColumnDefinition Width="*"/>
                </Grid.ColumnDefinitions>
                <StackPanel Grid.Column="0" Margin="0,0,8,0">
                    <TextBlock Text="Fabricante"/>
                    <TextBox Text="{Binding Manufacturer, UpdateSourceTrigger=PropertyChanged}" Margin="0,2,0,8"/>
                </StackPanel>
                <StackPanel Grid.Column="1">
                    <TextBlock Text="Modelo"/>
                    <TextBox Text="{Binding Model, UpdateSourceTrigger=PropertyChanged}" Margin="0,2,0,8"/>
                </StackPanel>
            </Grid>

            <TextBlock Text="Observacoes"/>
            <TextBox Text="{Binding Notes, UpdateSourceTrigger=PropertyChanged}"
                     AcceptsReturn="True" Height="48" TextWrapping="Wrap" Margin="0,2,0,8"/>

            <CheckBox Content="Ativo" IsChecked="{Binding IsEnabled}" Foreground="{DynamicResource TextBrush}"/>
        </StackPanel>

        <DockPanel Grid.Row="1" Margin="0,8">
            <Button Content="Testar conexao" Command="{Binding TestConnectionCommand}"
                    IsEnabled="{Binding IsTesting, Converter={x:Static MVRCam.Infrastructure.InverseBoolConverter.Instance}}"/>
            <TextBlock Text="{Binding TestStatus}" VerticalAlignment="Center" Margin="12,0,0,0"
                       TextWrapping="Wrap" Style="{StaticResource MutedText}"/>
        </DockPanel>

        <StackPanel Grid.Row="2" Orientation="Horizontal" HorizontalAlignment="Right">
            <Button Content="Cancelar" Command="{Binding CancelCommand}" Width="100" Margin="0,0,8,0"/>
            <Button Content="Salvar" Command="{Binding SaveCommand}" Width="100" Style="{StaticResource AccentButton}"/>
        </StackPanel>
    </Grid>
</Window>
```

- [ ] **Step 3: Conversor `InverseBoolConverter` usado no XAML acima**

`src/MVRCam/Infrastructure/InverseBoolConverter.cs`:
```csharp
using System.Globalization;
using System.Windows.Data;

namespace MVRCam.Infrastructure;

public sealed class InverseBoolConverter : IValueConverter
{
    public static readonly InverseBoolConverter Instance = new();
    public object Convert(object value, Type t, object parameter, CultureInfo c) => value is bool b ? !b : true;
    public object ConvertBack(object value, Type t, object parameter, CultureInfo c) => value is bool b ? !b : false;
}
```

- [ ] **Step 4: `CameraEditDialog.xaml.cs` (liga PasswordBox → VM; fecha no RequestClose)**

`src/MVRCam/Views/CameraEditDialog.xaml.cs`:
```csharp
using System.Windows;
using System.Windows.Controls;
using MVRCam.ViewModels;

namespace MVRCam.Views;

public partial class CameraEditDialog : Window
{
    private readonly CameraEditViewModel _vm;

    public CameraEditDialog(CameraEditViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        vm.RequestClose += (_, _) => { DialogResult = vm.DialogResult; Close(); };
        PasswordInput.PasswordChanged += OnPasswordChanged;
    }

    private void OnPasswordChanged(object sender, RoutedEventArgs e)
        => _vm.SetPassword(((PasswordBox)sender).Password);
}
```

- [ ] **Step 5: Build**

Run: `dotnet build MVRCam.sln` → sucesso.
(O fluxo completo de abrir o diálogo será exercido na Task 13, a partir da MainWindow.)

- [ ] **Step 6: Commit**

```bash
git add -A
git commit -m "feat: dialogo de cadastro/edicao de camera com teste de conexao"
```

---

## Task 13: MainWindow + lista de câmeras + CRUD ligado ao banco

> Verificação: build + teste manual (adicionar/editar/remover câmera persiste no SQLite).

**Files:**
- Create: `src/MVRCam/ViewModels/CameraListViewModel.cs`
- Create: `src/MVRCam/ViewModels/MainViewModel.cs`
- Create: `src/MVRCam/Views/CameraListView.xaml`, `.xaml.cs`
- Modify: `src/MVRCam/Views/MainWindow.xaml`, `.xaml.cs`
- Modify: `src/MVRCam/App.xaml.cs` (DI das VMs/serviço de diálogo)

- [ ] **Step 1: Serviço para abrir o diálogo de edição (mantém Views fora das VMs)**

`src/MVRCam/Services/IDialogService.cs`:
```csharp
using MVRCam.Models;

namespace MVRCam.Services;

public interface IDialogService
{
    /// <summary>Abre o dialogo de edicao. Retorna a camera salva ou null se cancelado.</summary>
    Camera? EditCamera(Camera camera);
    bool Confirm(string message, string title);
}
```

`src/MVRCam/Services/DialogService.cs`:
```csharp
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using MVRCam.Models;
using MVRCam.Services.Security;
using MVRCam.Services.Video;
using MVRCam.ViewModels;
using MVRCam.Views;
using Microsoft.Extensions.Logging;

namespace MVRCam.Services;

public sealed class DialogService(IServiceProvider sp) : IDialogService
{
    public Camera? EditCamera(Camera camera)
    {
        var vm = new CameraEditViewModel(
            camera,
            sp.GetRequiredService<ICredentialProtector>(),
            sp.GetRequiredService<ICameraConnectionTester>(),
            sp.GetRequiredService<ISettingsService>(),
            sp.GetRequiredService<ILogger<CameraEditViewModel>>());

        var dialog = new CameraEditDialog(vm) { Owner = Application.Current.MainWindow };
        var ok = dialog.ShowDialog();
        return ok == true ? vm.GetResult() : null;
    }

    public bool Confirm(string message, string title)
        => MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
}
```

- [ ] **Step 2: `CameraListViewModel`**

`src/MVRCam/ViewModels/CameraListViewModel.cs`:
```csharp
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using MVRCam.Data.Repositories;
using MVRCam.Models;
using MVRCam.Services;

namespace MVRCam.ViewModels;

public sealed partial class CameraListViewModel(
    ICameraRepository repo, IDialogService dialogs, ILogger<CameraListViewModel> logger) : ObservableObject
{
    public ObservableCollection<Camera> Cameras { get; } = [];

    [ObservableProperty] private Camera? _selectedCamera;

    /// <summary>Disparado quando o usuario quer abrir uma camera no grid.</summary>
    public event EventHandler<Camera>? CameraActivated;

    public async Task LoadAsync()
    {
        Cameras.Clear();
        foreach (var c in await repo.GetAllAsync())
            Cameras.Add(c);
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        var result = dialogs.EditCamera(new Camera());
        if (result is null) return;
        var saved = await repo.AddAsync(result);
        Cameras.Add(saved);
        logger.LogInformation("Camera cadastrada: {Name}", saved.Name);
    }

    [RelayCommand]
    private async Task EditAsync()
    {
        if (SelectedCamera is null) return;
        var result = dialogs.EditCamera(SelectedCamera);
        if (result is null) return;
        await repo.UpdateAsync(result);
        await LoadAsync();
        logger.LogInformation("Camera editada: {Name}", result.Name);
    }

    [RelayCommand]
    private async Task RemoveAsync()
    {
        if (SelectedCamera is null) return;
        if (!dialogs.Confirm($"Remover a camera '{SelectedCamera.Name}'? O cadastro sera apagado.", "Remover camera"))
            return;
        var id = SelectedCamera.Id;
        var name = SelectedCamera.Name;
        await repo.DeleteAsync(id);
        Cameras.Remove(SelectedCamera);
        logger.LogInformation("Camera removida: {Name}", name);
    }

    [RelayCommand]
    private void Activate(Camera? camera)
    {
        if (camera is not null) CameraActivated?.Invoke(this, camera);
    }
}
```

- [ ] **Step 3: `CameraListView.xaml`**

`src/MVRCam/Views/CameraListView.xaml`:
```xml
<UserControl x:Class="MVRCam.Views.CameraListView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
    <DockPanel Background="{DynamicResource SurfaceBrush}">
        <TextBlock DockPanel.Dock="Top" Text="Cameras" FontSize="16" FontWeight="SemiBold" Margin="12,12,12,6"/>

        <StackPanel DockPanel.Dock="Bottom" Orientation="Horizontal" Margin="8" >
            <Button Content="Adicionar" Command="{Binding AddCommand}" Margin="0,0,4,0"/>
            <Button Content="Editar" Command="{Binding EditCommand}" Margin="0,0,4,0"/>
            <Button Content="Remover" Command="{Binding RemoveCommand}"/>
        </StackPanel>

        <ListBox ItemsSource="{Binding Cameras}" SelectedItem="{Binding SelectedCamera}"
                 Background="Transparent" BorderThickness="0" Margin="6">
            <ListBox.ItemTemplate>
                <DataTemplate>
                    <Border Style="{StaticResource Card}" Padding="10" Margin="2"
                            MouseLeftButtonUp="OnCameraClick">
                        <StackPanel>
                            <TextBlock Text="{Binding Name}" FontWeight="SemiBold"/>
                            <TextBlock Text="{Binding Host}" Style="{StaticResource MutedText}"/>
                        </StackPanel>
                    </Border>
                </DataTemplate>
            </ListBox.ItemTemplate>
        </ListBox>
    </DockPanel>
</UserControl>
```

`src/MVRCam/Views/CameraListView.xaml.cs`:
```csharp
using System.Windows.Controls;
using System.Windows.Input;
using MVRCam.Models;
using MVRCam.ViewModels;

namespace MVRCam.Views;

public partial class CameraListView : UserControl
{
    public CameraListView() => InitializeComponent();

    private void OnCameraClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is CameraListViewModel vm
            && sender is FrameworkElement { DataContext: Camera cam })
        {
            vm.ActivateCommand.Execute(cam);
        }
    }
}
```

- [ ] **Step 4: `MainViewModel` (mínimo nesta task — cresce na Task 14)**

`src/MVRCam/ViewModels/MainViewModel.cs`:
```csharp
using CommunityToolkit.Mvvm.ComponentModel;

namespace MVRCam.ViewModels;

public sealed partial class MainViewModel(CameraListViewModel cameraList) : ObservableObject
{
    public CameraListViewModel CameraList { get; } = cameraList;

    public async Task InitializeAsync() => await CameraList.LoadAsync();
}
```

- [ ] **Step 5: `MainWindow` com a lista à esquerda**

`src/MVRCam/Views/MainWindow.xaml`:
```xml
<Window x:Class="MVRCam.Views.MainWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:views="clr-namespace:MVRCam.Views"
        Title="MVRCam" Height="760" Width="1200" WindowStartupLocation="CenterScreen">
    <Grid>
        <Grid.ColumnDefinitions>
            <ColumnDefinition Width="280"/>
            <ColumnDefinition Width="*"/>
        </Grid.ColumnDefinitions>

        <views:CameraListView Grid.Column="0" DataContext="{Binding CameraList}"/>

        <Grid Grid.Column="1" Background="{DynamicResource BgBrush}">
            <TextBlock Text="Selecione uma camera na lista" HorizontalAlignment="Center"
                       VerticalAlignment="Center" Style="{StaticResource MutedText}"/>
        </Grid>
    </Grid>
</Window>
```

`src/MVRCam/Views/MainWindow.xaml.cs`:
```csharp
using System.Windows;
using MVRCam.ViewModels;

namespace MVRCam.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;

    public MainWindow(MainViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Loaded += async (_, _) => await _vm.InitializeAsync();
    }
}
```

- [ ] **Step 6: Registrar DI**

Em `App.ConfigureServices`:
```csharp
services.AddSingleton<IDialogService, DialogService>();
services.AddSingleton<CameraListViewModel>();
services.AddSingleton<MainViewModel>();
```
(adicionar `using MVRCam.ViewModels;` e `using MVRCam.Services;`)

- [ ] **Step 7: Build + teste manual**

Run: `dotnet build MVRCam.sln` → sucesso. Run: `dotnet run --project src/MVRCam`.
Checklist manual:
1. Clicar "Adicionar" → diálogo abre. Preencher Nome + URL RTSP → Salvar. Câmera aparece na lista.
2. Fechar e reabrir o app → a câmera persiste (veio do SQLite).
3. Selecionar câmera → "Editar" → alterar nome → Salvar → lista atualiza.
4. "Remover" → confirma → some da lista.

- [ ] **Step 8: Commit**

```bash
git add -A
git commit -m "feat: MainWindow + lista de cameras com CRUD persistido"
```

---

## Task 14: CameraStreamViewModel + CameraTileView (uma câmera ao vivo)

> Verificação: build + teste manual com URL RTSP real.

**Files:**
- Create: `src/MVRCam/ViewModels/CameraStreamViewModel.cs`
- Create: `src/MVRCam/Controls/CameraTileView.xaml`, `.xaml.cs`
- Create: `src/MVRCam/Infrastructure/StateToBrushConverter.cs`
- Create: `src/MVRCam/Infrastructure/StateToTextConverter.cs`

- [ ] **Step 1: `CameraStreamViewModel` (com reconexão automática já embutida)**

`src/MVRCam/ViewModels/CameraStreamViewModel.cs`:
```csharp
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using MVRCam.Infrastructure;
using MVRCam.Models;
using MVRCam.Services.Security;
using MVRCam.Services.Video;

namespace MVRCam.ViewModels;

/// <summary>ViewModel de um tile do grid. Dona de UMA sessao de stream + reconexao.</summary>
public sealed partial class CameraStreamViewModel : ObservableObject, IDisposable
{
    private readonly IVideoPlayerService _playerService;
    private readonly ICredentialProtector _protector;
    private readonly ILogger<CameraStreamViewModel> _logger;
    private readonly AppConfig _config;

    private ICameraStreamSession? _session;
    private CancellationTokenSource? _reconnectCts;
    private int _attempt;
    private bool _stoppedByUser;
    private bool _disposed;

    public Camera Camera { get; }

    [ObservableProperty] private CameraConnectionState _state = CameraConnectionState.Disconnected;
    [ObservableProperty] private string _statusMessage = "Desconectada";
    [ObservableProperty] private bool _isMaximized;

    /// <summary>Pede ao tile para fazer attach do MediaPlayer no VideoView.</summary>
    public event EventHandler<ICameraStreamSession>? SessionReady;
    /// <summary>Pede maximizacao/restauracao (tratado pelo grid).</summary>
    public event EventHandler<CameraStreamViewModel>? MaximizeRequested;

    public CameraStreamViewModel(Camera camera, IVideoPlayerService playerService,
        ICredentialProtector protector, AppConfig config, ILogger<CameraStreamViewModel> logger)
    {
        Camera = camera;
        _playerService = playerService;
        _protector = protector;
        _config = config;
        _logger = logger;
    }

    public string CameraName => Camera.Name;

    [RelayCommand]
    public void Start()
    {
        if (_disposed) return;
        _stoppedByUser = false;
        EnsureSession();
        _attempt = 0;
        try
        {
            var pwd = string.IsNullOrEmpty(Camera.ProtectedPassword) ? null : _protector.Unprotect(Camera.ProtectedPassword);
            var url = RtspUrlBuilder.Build(Camera, pwd);
            _session!.Start(url);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao montar/iniciar URL da camera {Name}", CameraName);
            UpdateState(CameraConnectionState.Error, "URL invalida ou erro ao iniciar.");
        }
    }

    [RelayCommand]
    public void Stop()
    {
        _stoppedByUser = true;
        CancelReconnect();
        _session?.Stop();
        UpdateState(CameraConnectionState.Disconnected, "Parada pelo usuario");
    }

    [RelayCommand]
    private void Reconnect()
    {
        CancelReconnect();
        Start();
    }

    [RelayCommand]
    private void Maximize() => MaximizeRequested?.Invoke(this, this);

    private void EnsureSession()
    {
        if (_session is not null) return;
        _session = _playerService.CreateSession();
        _session.StateChanged += OnSessionStateChanged;
        _session.ErrorOccurred += OnSessionError;
        SessionReady?.Invoke(this, _session);
    }

    private void OnSessionStateChanged(object? sender, CameraConnectionState state)
    {
        if (state == CameraConnectionState.Online) _attempt = 0;
        UpdateState(state, state switch
        {
            CameraConnectionState.Connecting => "Conectando...",
            CameraConnectionState.Online => "Online",
            _ => StatusMessage
        });
    }

    private void OnSessionError(object? sender, string message)
    {
        UpdateState(CameraConnectionState.Error, message);
        if (!_stoppedByUser) ScheduleReconnect();
    }

    private void ScheduleReconnect()
    {
        CancelReconnect();
        _reconnectCts = new CancellationTokenSource();
        var token = _reconnectCts.Token;
        _attempt++;
        var delay = ReconnectionPolicy.DelayForAttempt(_attempt);
        _logger.LogWarning("Reconexao agendada (tentativa {Attempt}) em {Delay}s para {Name}",
            _attempt, delay.TotalSeconds, CameraName);
        UpdateState(CameraConnectionState.Reconnecting, $"Reconectando em {delay.TotalSeconds:0}s (tentativa {_attempt})");

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(delay, token);
                if (token.IsCancellationRequested || _stoppedByUser) return;
                Application.Current.Dispatcher.Invoke(StartReconnectAttempt);
            }
            catch (TaskCanceledException) { /* parada manual */ }
        }, token);
    }

    private void StartReconnectAttempt()
    {
        if (_disposed || _stoppedByUser) return;
        try
        {
            var pwd = string.IsNullOrEmpty(Camera.ProtectedPassword) ? null : _protector.Unprotect(Camera.ProtectedPassword);
            var url = RtspUrlBuilder.Build(Camera, pwd);
            _session!.Start(url);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falha na tentativa de reconexao da camera {Name}", CameraName);
            ScheduleReconnect();
        }
    }

    private void CancelReconnect()
    {
        _reconnectCts?.Cancel();
        _reconnectCts?.Dispose();
        _reconnectCts = null;
    }

    private void UpdateState(CameraConnectionState state, string message)
    {
        void Apply() { State = state; StatusMessage = message; }
        if (Application.Current?.Dispatcher.CheckAccess() ?? true) Apply();
        else Application.Current.Dispatcher.Invoke(Apply);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        CancelReconnect();
        if (_session is not null)
        {
            _session.StateChanged -= OnSessionStateChanged;
            _session.ErrorOccurred -= OnSessionError;
            _session.Dispose();
            _session = null;
        }
    }
}
```

- [ ] **Step 2: Conversores de estado**

`src/MVRCam/Infrastructure/StateToBrushConverter.cs`:
```csharp
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using MVRCam.Models;

namespace MVRCam.Infrastructure;

public sealed class StateToBrushConverter : IValueConverter
{
    public object Convert(object value, Type t, object parameter, CultureInfo c)
    {
        var key = value is CameraConnectionState s ? s switch
        {
            CameraConnectionState.Online => "StatusOnlineBrush",
            CameraConnectionState.Connecting => "StatusConnectingBrush",
            CameraConnectionState.Reconnecting => "StatusReconnectingBrush",
            CameraConnectionState.Error => "StatusErrorBrush",
            _ => "StatusDisconnectedBrush"
        } : "StatusDisconnectedBrush";
        return Application.Current.TryFindResource(key) as Brush ?? Brushes.Gray;
    }
    public object ConvertBack(object value, Type t, object parameter, CultureInfo c) => Binding.DoNothing;
}
```

`src/MVRCam/Infrastructure/StateToTextConverter.cs`:
```csharp
using System.Globalization;
using System.Windows.Data;
using MVRCam.Models;

namespace MVRCam.Infrastructure;

public sealed class StateToTextConverter : IValueConverter
{
    public object Convert(object value, Type t, object parameter, CultureInfo c) =>
        value is CameraConnectionState s ? s switch
        {
            CameraConnectionState.Online => "Online",
            CameraConnectionState.Connecting => "Conectando",
            CameraConnectionState.Reconnecting => "Reconectando",
            CameraConnectionState.Error => "Erro",
            _ => "Desconectada"
        } : "Desconectada";
    public object ConvertBack(object value, Type t, object parameter, CultureInfo c) => Binding.DoNothing;
}
```

Registrar os conversores em `Themes/Controls.xaml` (no topo do ResourceDictionary, com xmlns `infra`):
```xml
<!-- adicionar ao elemento ResourceDictionary: -->
<!-- xmlns:infra="clr-namespace:MVRCam.Infrastructure" -->
<infra:StateToBrushConverter x:Key="StateToBrush"/>
<infra:StateToTextConverter x:Key="StateToText"/>
```

- [ ] **Step 3: `CameraTileView.xaml` (hospeda o VideoView)**

`src/MVRCam/Controls/CameraTileView.xaml`:
```xml
<UserControl x:Class="MVRCam.Controls.CameraTileView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:vlc="clr-namespace:LibVLCSharp.WPF;assembly=LibVLCSharp.WPF">
    <Border Style="{StaticResource Card}" Margin="3">
        <Grid>
            <!-- Video -->
            <vlc:VideoView x:Name="VideoArea" Background="Black"/>

            <!-- Overlay de status quando NAO online -->
            <Border Background="#CC000000" VerticalAlignment="Stretch"
                    Visibility="{Binding State, Converter={StaticResource StateNotOnlineToVisibility}}">
                <StackPanel HorizontalAlignment="Center" VerticalAlignment="Center">
                    <TextBlock Text="{Binding StatusMessage}" Foreground="White"
                               HorizontalAlignment="Center" TextWrapping="Wrap" Margin="8"/>
                    <Button Content="Reconectar" Command="{Binding ReconnectCommand}"
                            HorizontalAlignment="Center" Margin="0,8,0,0"/>
                </StackPanel>
            </Border>

            <!-- Barra superior: nome + indicador -->
            <Border VerticalAlignment="Top" Background="#99000000" Padding="8,4">
                <DockPanel>
                    <Ellipse Width="10" Height="10" VerticalAlignment="Center"
                             Fill="{Binding State, Converter={StaticResource StateToBrush}}"/>
                    <TextBlock Text="{Binding CameraName}" Foreground="White" Margin="8,0,0,0" VerticalAlignment="Center"/>
                    <TextBlock Text="{Binding State, Converter={StaticResource StateToText}}"
                               Foreground="White" Margin="8,0,0,0" VerticalAlignment="Center"
                               DockPanel.Dock="Right" HorizontalAlignment="Right"/>
                </DockPanel>
            </Border>

            <!-- Botoes discretos -->
            <StackPanel Orientation="Horizontal" VerticalAlignment="Bottom" HorizontalAlignment="Right" Margin="6">
                <Button Content="Parar" Command="{Binding StopCommand}" Margin="0,0,4,0" Padding="6,2"/>
                <Button Content="Reconectar" Command="{Binding ReconnectCommand}" Margin="0,0,4,0" Padding="6,2"/>
                <Button Content="Maximizar" Command="{Binding MaximizeCommand}" Padding="6,2"/>
            </StackPanel>
        </Grid>
    </Border>
</UserControl>
```

> Conversor adicional `StateNotOnlineToVisibility`: cria em `Infrastructure/StateNotOnlineToVisibilityConverter.cs` e registra como `StateNotOnlineToVisibility` em `Controls.xaml`.

`src/MVRCam/Infrastructure/StateNotOnlineToVisibilityConverter.cs`:
```csharp
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using MVRCam.Models;

namespace MVRCam.Infrastructure;

public sealed class StateNotOnlineToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type t, object parameter, CultureInfo c) =>
        value is CameraConnectionState.Online ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type t, object parameter, CultureInfo c) => Binding.DoNothing;
}
```
Registro em `Controls.xaml`:
```xml
<infra:StateNotOnlineToVisibilityConverter x:Key="StateNotOnlineToVisibility"/>
```

- [ ] **Step 4: `CameraTileView.xaml.cs` (attach do MediaPlayer, duplo clique p/ maximizar, dispose)**

`src/MVRCam/Controls/CameraTileView.xaml.cs`:
```csharp
using System.Windows.Controls;
using System.Windows.Input;
using MVRCam.Services.Video;
using MVRCam.ViewModels;

namespace MVRCam.Controls;

public partial class CameraTileView : UserControl
{
    private CameraStreamViewModel? _vm;

    public CameraTileView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        MouseDoubleClick += (_, _) => _vm?.MaximizeCommand.Execute(null);
        Unloaded += OnUnloaded;
    }

    private void OnDataContextChanged(object sender, System.Windows.DependencyPropertyChangedEventArgs e)
    {
        if (_vm is not null) _vm.SessionReady -= OnSessionReady;
        _vm = e.NewValue as CameraStreamViewModel;
        if (_vm is not null)
        {
            _vm.SessionReady += OnSessionReady;
            _vm.Start(); // inicia ao entrar no grid
        }
    }

    private void OnSessionReady(object? sender, ICameraStreamSession session)
        => Dispatcher.Invoke(() => VideoArea.MediaPlayer = session.MediaPlayer);

    private void OnUnloaded(object sender, System.Windows.RoutedEventArgs e)
    {
        // desconecta o VideoView; o Dispose da sessao fica a cargo do grid (Task 15)
        VideoArea.MediaPlayer = null;
    }
}
```

- [ ] **Step 5: Build**

Run: `dotnet build MVRCam.sln` → sucesso.
(Exercício visual real na Task 15, quando o tile entra no grid.)

- [ ] **Step 6: Commit**

```bash
git add -A
git commit -m "feat: CameraStreamViewModel (com reconexao) e CameraTileView"
```

---

## Task 15: Grid de visualização (1, 2x2, 3x3, 4x4) + abrir câmera + remover do grid

> Verificação: build + teste manual com 1+ câmeras reais.

**Files:**
- Create: `src/MVRCam/ViewModels/CameraGridViewModel.cs`
- Create: `src/MVRCam/Views/CameraGridView.xaml`, `.xaml.cs`
- Modify: `src/MVRCam/ViewModels/MainViewModel.cs`
- Modify: `src/MVRCam/Views/MainWindow.xaml`
- Modify: `src/MVRCam/App.xaml.cs` (DI factory de `CameraStreamViewModel`)

- [ ] **Step 1: Factory de `CameraStreamViewModel` (precisa receber a `Camera` em runtime)**

`src/MVRCam/ViewModels/ICameraStreamViewModelFactory.cs`:
```csharp
using MVRCam.Models;

namespace MVRCam.ViewModels;

public interface ICameraStreamViewModelFactory
{
    CameraStreamViewModel Create(Camera camera);
}
```

`src/MVRCam/ViewModels/CameraStreamViewModelFactory.cs`:
```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MVRCam.Models;
using MVRCam.Services.Security;
using MVRCam.Services.Video;

namespace MVRCam.ViewModels;

public sealed class CameraStreamViewModelFactory(IServiceProvider sp) : ICameraStreamViewModelFactory
{
    public CameraStreamViewModel Create(Camera camera) => new(
        camera,
        sp.GetRequiredService<IVideoPlayerService>(),
        sp.GetRequiredService<ICredentialProtector>(),
        sp.GetRequiredService<AppConfig>(),
        sp.GetRequiredService<ILogger<CameraStreamViewModel>>());
}
```

- [ ] **Step 2: `CameraGridViewModel`**

`src/MVRCam/ViewModels/CameraGridViewModel.cs`:
```csharp
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MVRCam.Models;
using MVRCam.Services;

namespace MVRCam.ViewModels;

public sealed partial class CameraGridViewModel(
    ICameraStreamViewModelFactory factory, ISettingsService settings) : ObservableObject
{
    public ObservableCollection<CameraStreamViewModel> Tiles { get; } = [];

    [ObservableProperty] private GridLayout _layout = GridLayout.Grid2x2;
    [ObservableProperty] private CameraStreamViewModel? _maximizedTile;

    public bool IsMaximized => MaximizedTile is not null;

    partial void OnLayoutChanged(GridLayout value)
    {
        _ = settings.SaveLastLayoutAsync(value);
    }

    public void SetLayout(GridLayout layout) => Layout = layout;

    /// <summary>Abre uma camera no grid (ou foca se ja estiver aberta).</summary>
    public void OpenCamera(Camera camera)
    {
        if (Tiles.Any(t => t.Camera.Id == camera.Id)) return;

        var capacity = Layout.Capacity();
        if (Tiles.Count >= capacity)
            RemoveTile(Tiles[0]); // libera a mais antiga para abrir a nova

        var vm = factory.Create(camera);
        vm.MaximizeRequested += OnMaximizeRequested;
        Tiles.Add(vm);
    }

    [RelayCommand]
    public void RemoveTile(CameraStreamViewModel? tile)
    {
        if (tile is null) return;
        if (MaximizedTile == tile) RestoreFromMaximized();
        tile.MaximizeRequested -= OnMaximizeRequested;
        Tiles.Remove(tile);
        tile.Dispose(); // libera VLC
    }

    private void OnMaximizeRequested(object? sender, CameraStreamViewModel tile)
    {
        if (MaximizedTile == tile) RestoreFromMaximized();
        else Maximize(tile);
    }

    public void Maximize(CameraStreamViewModel tile)
    {
        MaximizedTile = tile;
        tile.IsMaximized = true;
        OnPropertyChanged(nameof(IsMaximized));
    }

    [RelayCommand]
    public void RestoreFromMaximized()
    {
        if (MaximizedTile is not null) MaximizedTile.IsMaximized = false;
        MaximizedTile = null;
        OnPropertyChanged(nameof(IsMaximized));
    }

    /// <summary>Libera todas as sessoes (chamado no fechamento).</summary>
    public void DisposeAll()
    {
        foreach (var t in Tiles)
        {
            t.MaximizeRequested -= OnMaximizeRequested;
            t.Dispose();
        }
        Tiles.Clear();
    }
}
```

- [ ] **Step 3: `CameraGridView.xaml`**

`src/MVRCam/Views/CameraGridView.xaml`:
```xml
<UserControl x:Class="MVRCam.Views.CameraGridView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:controls="clr-namespace:MVRCam.Controls">
    <Grid>
        <!-- Grade normal -->
        <ItemsControl ItemsSource="{Binding Tiles}"
                      Visibility="{Binding IsMaximized, Converter={StaticResource InverseBoolToVisibility}}">
            <ItemsControl.ItemsPanel>
                <ItemsPanelTemplate>
                    <UniformGrid Rows="{Binding Layout, Converter={StaticResource LayoutToDimension}}"
                                 Columns="{Binding Layout, Converter={StaticResource LayoutToDimension}}"/>
                </ItemsPanelTemplate>
            </ItemsControl.ItemsPanel>
            <ItemsControl.ItemTemplate>
                <DataTemplate>
                    <controls:CameraTileView/>
                </DataTemplate>
            </ItemsControl.ItemTemplate>
        </ItemsControl>

        <!-- Overlay de maximizado -->
        <Grid Visibility="{Binding IsMaximized, Converter={StaticResource BoolToVisibility}}">
            <ContentControl Content="{Binding MaximizedTile}">
                <ContentControl.ContentTemplate>
                    <DataTemplate>
                        <controls:CameraTileView/>
                    </DataTemplate>
                </ContentControl.ContentTemplate>
            </ContentControl>
            <Button Content="Voltar ao grid" Command="{Binding RestoreFromMaximizedCommand}"
                    HorizontalAlignment="Right" VerticalAlignment="Top" Margin="12"/>
        </Grid>
    </Grid>
</UserControl>
```

> **Atenção (vazamento):** com o overlay usando um segundo `CameraTileView`, o mesmo `CameraStreamViewModel` ficaria com dois VideoViews. Para evitar dois attach simultâneos do mesmo `MediaPlayer`, o overlay de maximizado **não** duplica o tile: em vez de `ContentControl` com novo template, mover visualmente. **Implementação escolhida:** manter um único `ItemsControl` e, quando `IsMaximized`, aplicar um estilo no item que expande o tile maximizado para preencher e colapsa os demais. Substituir o XAML acima por esta versão sem duplicação:

`src/MVRCam/Views/CameraGridView.xaml` (versão final, sem duplicar tile):
```xml
<UserControl x:Class="MVRCam.Views.CameraGridView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:controls="clr-namespace:MVRCam.Controls">
    <Grid>
        <ItemsControl ItemsSource="{Binding Tiles}">
            <ItemsControl.Style>
                <Style TargetType="ItemsControl">
                    <Setter Property="ItemsPanel">
                        <Setter.Value>
                            <ItemsPanelTemplate>
                                <UniformGrid Rows="{Binding Layout, Converter={StaticResource LayoutToDimension}}"
                                             Columns="{Binding Layout, Converter={StaticResource LayoutToDimension}}"/>
                            </ItemsPanelTemplate>
                        </Setter.Value>
                    </Setter>
                    <Style.Triggers>
                        <DataTrigger Binding="{Binding IsMaximized}" Value="True">
                            <Setter Property="ItemsPanel">
                                <Setter.Value>
                                    <ItemsPanelTemplate>
                                        <Grid/>
                                    </ItemsPanelTemplate>
                                </Setter.Value>
                            </Setter>
                        </DataTrigger>
                    </Style.Triggers>
                </Style>
            </ItemsControl.Style>
            <ItemsControl.ItemContainerStyle>
                <Style TargetType="ContentPresenter">
                    <Style.Triggers>
                        <!-- Quando ha maximizado, esconde quem nao e o maximizado -->
                        <DataTrigger Binding="{Binding IsMaximized}" Value="False">
                            <Setter Property="Visibility" Value="Visible"/>
                        </DataTrigger>
                        <DataTrigger Binding="{Binding IsMaximized}" Value="True">
                            <Setter Property="Visibility" Value="Collapsed"/>
                        </DataTrigger>
                    </Style.Triggers>
                </Style>
            </ItemsControl.ItemContainerStyle>
            <ItemsControl.ItemTemplate>
                <DataTemplate>
                    <controls:CameraTileView/>
                </DataTemplate>
            </ItemsControl.ItemTemplate>
        </ItemsControl>

        <Button Content="Voltar ao grid" Command="{Binding RestoreFromMaximizedCommand}"
                Visibility="{Binding IsMaximized, Converter={StaticResource BoolToVisibility}}"
                HorizontalAlignment="Right" VerticalAlignment="Top" Margin="12" Panel.ZIndex="10"/>
    </Grid>
</UserControl>
```
> Aqui o binding `IsMaximized` no `ItemContainerStyle` refere-se ao **item** (`CameraStreamViewModel.IsMaximized`), e os `DataTrigger` da panel referem-se ao DataContext da UserControl (`CameraGridViewModel.IsMaximized`). Quando maximizado: a panel vira um `Grid` simples (todos sobrepostos) e só o tile com `IsMaximized=true` fica visível, preenchendo a área. Sem duplicação de `MediaPlayer`.

`src/MVRCam/Views/CameraGridView.xaml.cs`:
```csharp
using System.Windows.Controls;

namespace MVRCam.Views;

public partial class CameraGridView : UserControl
{
    public CameraGridView() => InitializeComponent();
}
```

- [ ] **Step 4: Conversores `LayoutToDimension`, `BoolToVisibility`, `InverseBoolToVisibility`**

`src/MVRCam/Infrastructure/LayoutToDimensionConverter.cs`:
```csharp
using System.Globalization;
using System.Windows.Data;
using MVRCam.Models;

namespace MVRCam.Infrastructure;

public sealed class LayoutToDimensionConverter : IValueConverter
{
    public object Convert(object value, Type t, object parameter, CultureInfo c)
        => value is GridLayout l ? l.Dimension() : 2;
    public object ConvertBack(object value, Type t, object parameter, CultureInfo c) => Binding.DoNothing;
}
```

`src/MVRCam/Infrastructure/BoolToVisibilityConverters.cs`:
```csharp
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace MVRCam.Infrastructure;

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type t, object parameter, CultureInfo c)
        => value is true ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type t, object parameter, CultureInfo c) => Binding.DoNothing;
}

public sealed class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type t, object parameter, CultureInfo c)
        => value is true ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type t, object parameter, CultureInfo c) => Binding.DoNothing;
}
```

Registrar em `Controls.xaml`:
```xml
<infra:LayoutToDimensionConverter x:Key="LayoutToDimension"/>
<infra:BoolToVisibilityConverter x:Key="BoolToVisibility"/>
<infra:InverseBoolToVisibilityConverter x:Key="InverseBoolToVisibility"/>
```

- [ ] **Step 5: Ligar grid ao MainViewModel + barra de layout**

Atualizar `src/MVRCam/ViewModels/MainViewModel.cs`:
```csharp
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MVRCam.Models;
using MVRCam.Services;

namespace MVRCam.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly ISettingsService _settings;

    public CameraListViewModel CameraList { get; }
    public CameraGridViewModel Grid { get; }

    [ObservableProperty] private string _systemStatus = "Pronto";

    public MainViewModel(CameraListViewModel cameraList, CameraGridViewModel grid, ISettingsService settings)
    {
        CameraList = cameraList;
        Grid = grid;
        _settings = settings;
        CameraList.CameraActivated += (_, cam) => Grid.OpenCamera(cam);
    }

    public async Task InitializeAsync()
    {
        var cfg = await _settings.LoadAsync();
        Grid.SetLayout(cfg.LastUsedLayout);
        await CameraList.LoadAsync();

        if (cfg.AutoStartStreams)
            foreach (var cam in CameraList.Cameras.Where(c => c.IsEnabled))
                Grid.OpenCamera(cam);
    }

    [RelayCommand] private void SetLayout1() => Grid.SetLayout(GridLayout.Single);
    [RelayCommand] private void SetLayout4() => Grid.SetLayout(GridLayout.Grid2x2);
    [RelayCommand] private void SetLayout9() => Grid.SetLayout(GridLayout.Grid3x3);
    [RelayCommand] private void SetLayout16() => Grid.SetLayout(GridLayout.Grid4x4);
}
```

Atualizar `src/MVRCam/Views/MainWindow.xaml` (barra superior + grid no centro):
```xml
<Window x:Class="MVRCam.Views.MainWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:views="clr-namespace:MVRCam.Views"
        Title="MVRCam" Height="760" Width="1280" WindowStartupLocation="CenterScreen">
    <Grid>
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="*"/>
        </Grid.RowDefinitions>

        <!-- Barra superior -->
        <DockPanel Grid.Row="0" Background="{DynamicResource SurfaceBrush}" LastChildFill="False">
            <StackPanel Orientation="Horizontal" Margin="8">
                <TextBlock Text="Layout:" VerticalAlignment="Center" Margin="0,0,8,0"/>
                <Button Content="1" Command="{Binding SetLayout1Command}" Width="36" Margin="0,0,4,0"/>
                <Button Content="2x2" Command="{Binding SetLayout4Command}" Width="44" Margin="0,0,4,0"/>
                <Button Content="3x3" Command="{Binding SetLayout9Command}" Width="44" Margin="0,0,4,0"/>
                <Button Content="4x4" Command="{Binding SetLayout16Command}" Width="44"/>
            </StackPanel>
            <TextBlock DockPanel.Dock="Right" Text="{Binding SystemStatus}" VerticalAlignment="Center"
                       Margin="12" Style="{StaticResource MutedText}"/>
        </DockPanel>

        <Grid Grid.Row="1">
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="280"/>
                <ColumnDefinition Width="*"/>
            </Grid.ColumnDefinitions>
            <views:CameraListView Grid.Column="0" DataContext="{Binding CameraList}"/>
            <views:CameraGridView Grid.Column="1" DataContext="{Binding Grid}"/>
        </Grid>
    </Grid>
</Window>
```

- [ ] **Step 6: Liberar grid no fechamento**

Em `MainWindow.xaml.cs`, sobrescrever `OnClosed`:
```csharp
protected override void OnClosed(EventArgs e)
{
    _vm.Grid.DisposeAll();
    base.OnClosed(e);
}
```
(adicionar `using System;`)

- [ ] **Step 7: Registrar DI**

Em `App.ConfigureServices`:
```csharp
services.AddSingleton<ICameraStreamViewModelFactory, CameraStreamViewModelFactory>();
services.AddSingleton<CameraGridViewModel>();
```

- [ ] **Step 8: Build + teste manual (com URL RTSP real)**

Run: `dotnet build MVRCam.sln` → sucesso. Run: `dotnet run --project src/MVRCam`.
Checklist:
1. Cadastrar uma câmera com URL RTSP real e clicar nela → tile aparece no grid e o vídeo abre (estado Online).
2. Trocar layout 1 / 2x2 / 3x3 / 4x4 → grade muda.
3. Duplo clique no tile → maximiza; "Voltar ao grid" ou novo duplo clique → restaura.
4. Botão "Parar" no tile → para; "Reconectar" → volta.
5. Derrubar a câmera (desligar/desconectar) → tile vai para Reconectando e tenta reconectar (ver log).
6. Fechar o app → processo encerra sem travar (Gerenciador de Tarefas).

- [ ] **Step 9: Commit**

```bash
git add -A
git commit -m "feat: grid de visualizacao (layouts, abrir camera, maximizar, reconexao)"
```

---

## Task 16: Tela de Configurações

> Verificação: build + teste manual (salvar e reabrir reflete valores).

**Files:**
- Create: `src/MVRCam/ViewModels/SettingsViewModel.cs`
- Create: `src/MVRCam/Views/SettingsView.xaml`, `.xaml.cs`
- Modify: `src/MVRCam/Services/IDialogService.cs` / `DialogService.cs` (abrir settings)
- Modify: `src/MVRCam/ViewModels/MainViewModel.cs` (comando p/ abrir settings)
- Modify: `src/MVRCam/Views/MainWindow.xaml` (botão Configurações)
- Modify: `src/MVRCam/App.xaml.cs` (DI)

- [ ] **Step 1: `SettingsViewModel`**

`src/MVRCam/ViewModels/SettingsViewModel.cs`:
```csharp
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MVRCam.Models;
using MVRCam.Services;

namespace MVRCam.ViewModels;

public sealed partial class SettingsViewModel(ISettingsService settings) : ObservableObject
{
    [ObservableProperty] private int _connectionTimeoutSeconds = 10;
    [ObservableProperty] private int _maxFastReconnectAttempts = 3;
    [ObservableProperty] private GridLayout _defaultLayout = GridLayout.Grid2x2;
    [ObservableProperty] private bool _autoStartStreams;
    [ObservableProperty] private bool _lowLatency = true;

    public GridLayout[] Layouts { get; } = [GridLayout.Single, GridLayout.Grid2x2, GridLayout.Grid3x3, GridLayout.Grid4x4];

    public event EventHandler? RequestClose;
    public bool? DialogResult { get; private set; }

    public async Task LoadAsync()
    {
        var cfg = await settings.LoadAsync();
        ConnectionTimeoutSeconds = cfg.ConnectionTimeoutSeconds;
        MaxFastReconnectAttempts = cfg.MaxFastReconnectAttempts;
        DefaultLayout = cfg.DefaultLayout;
        AutoStartStreams = cfg.AutoStartStreams;
        LowLatency = cfg.LowLatency;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var current = await settings.LoadAsync(); // preserva LastUsedLayout
        current.ConnectionTimeoutSeconds = ConnectionTimeoutSeconds;
        current.MaxFastReconnectAttempts = MaxFastReconnectAttempts;
        current.DefaultLayout = DefaultLayout;
        current.AutoStartStreams = AutoStartStreams;
        current.LowLatency = LowLatency;
        await settings.SaveAsync(current);
        DialogResult = true;
        RequestClose?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Cancel()
    {
        DialogResult = false;
        RequestClose?.Invoke(this, EventArgs.Empty);
    }
}
```

- [ ] **Step 2: `SettingsView.xaml` (janela)**

`src/MVRCam/Views/SettingsView.xaml`:
```xml
<Window x:Class="MVRCam.Views.SettingsView"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Configuracoes" Height="380" Width="420"
        WindowStartupLocation="CenterOwner" ResizeMode="NoResize">
    <StackPanel Margin="16">
        <TextBlock Text="Timeout de conexao (segundos)"/>
        <TextBox Text="{Binding ConnectionTimeoutSeconds}" Margin="0,2,0,10"/>

        <TextBlock Text="Maximo de tentativas rapidas de reconexao"/>
        <TextBox Text="{Binding MaxFastReconnectAttempts}" Margin="0,2,0,10"/>

        <TextBlock Text="Layout padrao"/>
        <ComboBox ItemsSource="{Binding Layouts}" SelectedItem="{Binding DefaultLayout}" Margin="0,2,0,10"/>

        <CheckBox Content="Iniciar streams automaticamente ao abrir"
                  IsChecked="{Binding AutoStartStreams}" Foreground="{DynamicResource TextBrush}" Margin="0,0,0,8"/>
        <CheckBox Content="Habilitar baixa latencia no VLC"
                  IsChecked="{Binding LowLatency}" Foreground="{DynamicResource TextBrush}" Margin="0,0,0,16"/>

        <StackPanel Orientation="Horizontal" HorizontalAlignment="Right">
            <Button Content="Cancelar" Command="{Binding CancelCommand}" Width="100" Margin="0,0,8,0"/>
            <Button Content="Salvar" Command="{Binding SaveCommand}" Width="100" Style="{StaticResource AccentButton}"/>
        </StackPanel>
    </StackPanel>
</Window>
```

`src/MVRCam/Views/SettingsView.xaml.cs`:
```csharp
using System.Windows;
using MVRCam.ViewModels;

namespace MVRCam.Views;

public partial class SettingsView : Window
{
    public SettingsView(SettingsViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        vm.RequestClose += (_, _) => { DialogResult = vm.DialogResult; Close(); };
        Loaded += async (_, _) => await vm.LoadAsync();
    }
}
```

- [ ] **Step 3: Abrir via `IDialogService`**

Adicionar a `IDialogService`:
```csharp
void OpenSettings();
```
Implementar em `DialogService`:
```csharp
public void OpenSettings()
{
    var vm = new SettingsViewModel(sp.GetRequiredService<ISettingsService>());
    var win = new SettingsView(vm) { Owner = Application.Current.MainWindow };
    win.ShowDialog();
}
```

- [ ] **Step 4: Comando no `MainViewModel` + botão na barra**

Em `MainViewModel`, injetar `IDialogService dialogs` (adicionar ao construtor e guardar) e adicionar:
```csharp
[RelayCommand] private void OpenSettings() => _dialogs.OpenSettings();
```
(declarar `private readonly IDialogService _dialogs;` e atribuir no construtor — atualizar a assinatura do construtor para incluir `IDialogService dialogs`)

Na barra superior de `MainWindow.xaml`, antes do status à direita, adicionar:
```xml
<Button DockPanel.Dock="Right" Content="Configuracoes" Command="{Binding OpenSettingsCommand}" Margin="8"/>
```

- [ ] **Step 5: DI**

Em `App.ConfigureServices`:
```csharp
services.AddTransient<SettingsViewModel>();
```

- [ ] **Step 6: Build + teste manual**

Run: `dotnet build MVRCam.sln` → sucesso. Run: `dotnet run --project src/MVRCam`.
Checklist: abrir Configurações, mudar timeout/baixa latência/layout padrão, Salvar; reabrir → valores persistidos.

- [ ] **Step 7: Commit**

```bash
git add -A
git commit -m "feat: tela de configuracoes"
```

---

## Task 17: ONVIF (estrutura stub para evolução futura)

**Files:**
- Create: `src/MVRCam/Onvif/DiscoveredDevice.cs`
- Create: `src/MVRCam/Onvif/IOnvifDiscoveryService.cs`
- Create: `src/MVRCam/Onvif/OnvifDiscoveryService.cs`
- Modify: `src/MVRCam/App.xaml.cs` (DI)

- [ ] **Step 1: Tipos + stub**

`src/MVRCam/Onvif/DiscoveredDevice.cs`:
```csharp
namespace MVRCam.Onvif;

public sealed record DiscoveredDevice(string Address, string? Name, string? Manufacturer, string? Model);
```

`src/MVRCam/Onvif/IOnvifDiscoveryService.cs`:
```csharp
namespace MVRCam.Onvif;

public interface IOnvifDiscoveryService
{
    /// <summary>Descobre cameras ONVIF na rede (WS-Discovery). Stub na v1.</summary>
    Task<IReadOnlyList<DiscoveredDevice>> DiscoverAsync(CancellationToken ct = default);

    /// <summary>Obtem a URL RTSP de um dispositivo ONVIF (Media profile). Stub na v1.</summary>
    Task<string?> GetStreamUriAsync(string deviceAddress, string? username, string? password, CancellationToken ct = default);
}
```

`src/MVRCam/Onvif/OnvifDiscoveryService.cs`:
```csharp
using Microsoft.Extensions.Logging;

namespace MVRCam.Onvif;

/// <summary>
/// Stub de descoberta ONVIF. NAO implementado na v1.
///
/// Como implementar no futuro:
/// 1. DiscoverAsync: enviar um Probe WS-Discovery (SOAP) via UDP multicast 239.255.255.250:3702,
///    coletar respostas ProbeMatch e extrair os XAddrs (enderecos dos servicos de device).
/// 2. GetStreamUriAsync: usar o servico ONVIF Media (GetProfiles + GetStreamUri) autenticando
///    com WS-UsernameToken (digest). Considerar a lib "onvif-discovery"/"Mictlanix.DotNet.Onvif"
///    ou gerar clientes a partir dos WSDL oficiais. Tratar variacoes de fabricante.
/// </summary>
public sealed class OnvifDiscoveryService(ILogger<OnvifDiscoveryService> logger) : IOnvifDiscoveryService
{
    public Task<IReadOnlyList<DiscoveredDevice>> DiscoverAsync(CancellationToken ct = default)
    {
        logger.LogInformation("ONVIF DiscoverAsync chamado (stub - nao implementado na v1).");
        return Task.FromResult<IReadOnlyList<DiscoveredDevice>>([]);
    }

    public Task<string?> GetStreamUriAsync(string deviceAddress, string? username, string? password, CancellationToken ct = default)
    {
        logger.LogInformation("ONVIF GetStreamUriAsync chamado (stub - nao implementado na v1).");
        return Task.FromResult<string?>(null);
    }
}
```

- [ ] **Step 2: DI + build**

Em `App.ConfigureServices`:
```csharp
services.AddSingleton<IOnvifDiscoveryService, OnvifDiscoveryService>();
```
(adicionar `using MVRCam.Onvif;`)

Run: `dotnet build MVRCam.sln` → sucesso.

- [ ] **Step 3: Commit**

```bash
git add -A
git commit -m "feat: estrutura inicial ONVIF (stub IOnvifDiscoveryService)"
```

---

## Task 18: Revisão final — erros, liberação de recursos, status geral, README

> Verificação: build + `dotnet test` + teste manual completo seguindo critérios de aceite.

**Files:**
- Modify: `src/MVRCam/ViewModels/MainViewModel.cs` (status geral somando estados)
- Modify: `src/MVRCam/App.xaml.cs` (garantir DisposeAll/IVideoPlayerService no exit)
- Create: `README.md` (sobrescrever o atual)

- [ ] **Step 1: Status geral do sistema (contador simples de online/total)**

Em `MainViewModel`, após abrir/remover tiles, atualizar `SystemStatus`. Adicionar método e assinar mudanças:
```csharp
// no construtor, apos CameraList.CameraActivated:
Grid.Tiles.CollectionChanged += (_, _) => UpdateSystemStatus();

private void UpdateSystemStatus()
{
    var total = Grid.Tiles.Count;
    SystemStatus = total == 0 ? "Nenhuma camera no grid" : $"{total} camera(s) no grid";
}
```
(adicionar `using System.Collections.Specialized;` não é necessário se usar lambda genérico; manter simples.)

- [ ] **Step 2: Garantir liberação no fechamento**

Confirmar em `App.OnExit` (ordem importa):
```csharp
protected override async void OnExit(ExitEventArgs e)
{
    try
    {
        (_host?.Services.GetService<IVideoPlayerService>())?.Dispose();
    }
    catch { /* nao impedir o shutdown */ }

    if (_host is not null)
    {
        await _host.StopAsync();
        _host.Dispose();
    }
    base.OnExit(e);
}
```
E em `MainWindow.OnClosed`, `_vm.Grid.DisposeAll();` (já adicionado na Task 15) garante o dispose das sessões antes do `IVideoPlayerService`.

- [ ] **Step 3: Rodar toda a suíte**

Run: `dotnet test`
Expected: todos os testes verdes.
Run: `dotnet build MVRCam.sln` → 0 erros.

- [ ] **Step 4: Escrever `README.md`**

Sobrescrever `/README.md` com:
```markdown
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
- Gravacao, playback, snapshots, PTZ e audio.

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
```

- [ ] **Step 5: Teste manual final (critérios de aceite)**

Percorrer manualmente todos os itens da seção 15 da spec (abrir app, cadastrar, salvar, proteger senha, testar conexão, ver ao vivo, grid, layouts, maximizar, reconexão, status, logs, fechar sem processo pendurado).

- [ ] **Step 6: Commit final**

```bash
git add -A
git commit -m "docs: README + revisao final de erros e liberacao de recursos"
```

---

## Self-Review (cobertura da spec)

| Requisito da spec | Task |
| --- | --- |
| 1. Cadastro de câmeras (CRUD + campos + testar conexão) | 12, 13 |
| 2. Proteção de credenciais (DPAPI) | 5 |
| 3. Persistência SQLite (Cameras, AppSettings, repos) | 3, 4, 6 |
| 4. Reprodução RTSP (IVideoPlayerService, sessão, estados) | 9, 14 |
| 5. Reconexão automática (backoff 2/5/10/15) | 8, 14 |
| 6. Visualização ao vivo (lista, grid, layouts, maximizar) | 13, 15 |
| 7. Interface (MainWindow, views, tema escuro) | 11, 12, 13, 15, 16 |
| 8. Arquitetura/pastas/interfaces | todas |
| 9. ONVIF (stub) | 17 |
| 10. Logs (arquivo AppData) | 2 |
| 11. Configurações | 16 |
| 12. Baixa latência (VlcOptions) | 8 |
| 13. Tratamento de erros (por câmera, handlers globais) | 1, 9, 14, 18 |
| 14. Performance / liberação de recursos | 9, 14, 15, 18 |
| 15. Build/execução/README | todas, 18 |
| 16. Exemplos de URL RTSP no README | 18 |

**Observações de risco já documentadas no plano:**
- LibVLC nativo (~120 MB) e necessidade de `x64` + `Core.Initialize()`.
- DPAPI `CurrentUser` (portabilidade do `.db`).
- Mudança de config de vídeo exige reiniciar streams (limitação consciente da v1).
- Maximizar via troca de panel (sem duplicar `MediaPlayer`) para evitar vazamento/conflito de attach.

---

## Ordem de execução e checkpoints

Executar as tasks **em ordem (1 → 18)**. Cada task termina com build (e testes, quando houver) verdes e um commit. As tasks com integração LibVLC/UI (9, 12, 13, 14, 15, 16) exigem **teste manual** conforme os checklists — idealmente com pelo menos uma câmera RTSP real disponível.
