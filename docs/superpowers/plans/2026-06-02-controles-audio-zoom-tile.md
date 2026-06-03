# Controles de áudio (mudo) e zoom digital por tile — Plano de Implementação

> **Para executores agentes:** SUB-SKILL OBRIGATÓRIA: use superpowers:subagent-driven-development (recomendado) ou superpowers:executing-plans para implementar este plano tarefa a tarefa. Os passos usam checkbox (`- [ ]`) para acompanhamento.

**Goal:** Adicionar, em cada tile do grid, controles de mudo (on/off) e zoom digital centralizado, via barra de ícones que aparece no hover.

**Architecture:** O `MediaPlayer` continua encapsulado na `CameraStreamSession`; o ViewModel comanda mudo/zoom pela interface `ICameraStreamSession`. A matemática do zoom (fator → `CropGeometry`) vira um helper puro testável em `Infrastructure`. Estado de mudo/zoom é transiente da sessão (sem banco), re-aplicado no evento `Playing` do LibVLC.

**Tech Stack:** WPF + MVVM (.NET 10), CommunityToolkit.Mvvm 8.4.2, LibVLCSharp 3.9.7.1, xUnit 2.9.3 + FluentAssertions 8.10.0 (sem lib de mock — fakes manuais).

---

## Estrutura de arquivos

| Arquivo | Ação | Responsabilidade |
| ------- | ---- | ---------------- |
| `src/MVRCam/Infrastructure/VlcZoom.cs` | Criar | Lógica pura de zoom: clamp, passos e cálculo de `CropGeometry`. |
| `tests/MVRCam.Tests/Infrastructure/VlcZoomTests.cs` | Criar | Testes unitários do `VlcZoom`. |
| `src/MVRCam/Services/Video/ICameraStreamSession.cs` | Modificar | Novos métodos `SetMuted` / `SetZoom`. |
| `src/MVRCam/Services/Video/CameraStreamSession.cs` | Modificar | Implementa mudo/zoom; re-aplica no `Playing`. |
| `src/MVRCam/ViewModels/CameraStreamViewModel.cs` | Modificar | Propriedades `IsMuted`/`ZoomFactor`/`IsOnline` e comandos. |
| `tests/MVRCam.Tests/ViewModels/CameraStreamViewModelTests.cs` | Criar | Testes dos comandos do VM com fakes. |
| `tests/MVRCam.Tests/MVRCam.Tests.csproj` | Modificar | Referência a `Microsoft.Extensions.Logging.Abstractions` (NullLogger). |
| `src/MVRCam/Themes/Controls.xaml` | Modificar | Estilo `TileIconButton`. |
| `src/MVRCam/Controls/CameraTileView.xaml` | Modificar | Barra de controles no hover (ícones + existentes). |
| `src/MVRCam/Controls/CameraTileView.xaml.cs` | Modificar | Zoom pelo scroll do mouse. |
| `README.md` | Modificar | Documentar os novos controles. |

---

## Task 1: Helper puro de zoom (`VlcZoom`)

**Files:**
- Create: `src/MVRCam/Infrastructure/VlcZoom.cs`
- Test: `tests/MVRCam.Tests/Infrastructure/VlcZoomTests.cs`

- [ ] **Step 1: Escrever os testes que falham**

Criar `tests/MVRCam.Tests/Infrastructure/VlcZoomTests.cs`:

```csharp
using FluentAssertions;
using MVRCam.Infrastructure;
using Xunit;

namespace MVRCam.Tests.Infrastructure;

public class VlcZoomTests
{
    [Theory]
    [InlineData(0.5, 1.0)]
    [InlineData(1.0, 1.0)]
    [InlineData(2.0, 2.0)]
    [InlineData(4.0, 4.0)]
    [InlineData(5.0, 4.0)]
    public void Clamp_Keeps_Factor_Within_Bounds(double input, double expected)
    {
        VlcZoom.Clamp(input).Should().Be(expected);
    }

    [Fact]
    public void StepIn_Increases_By_Step_Until_Max()
    {
        VlcZoom.StepIn(1.0).Should().Be(1.25);
        VlcZoom.StepIn(3.9).Should().Be(4.0); // nao passa do maximo
    }

    [Fact]
    public void StepOut_Decreases_By_Step_Until_Min()
    {
        VlcZoom.StepOut(2.0).Should().Be(1.75);
        VlcZoom.StepOut(1.0).Should().Be(1.0); // nao passa do minimo
    }

    [Fact]
    public void CropGeometry_Returns_Empty_When_No_Zoom()
    {
        VlcZoom.CropGeometry(1920, 1080, 1.0).Should().BeEmpty();
    }

    [Fact]
    public void CropGeometry_Returns_Empty_When_Dimensions_Invalid()
    {
        VlcZoom.CropGeometry(0, 0, 2.0).Should().BeEmpty();
    }

    [Fact]
    public void CropGeometry_Crops_Centered_Region_For_Factor()
    {
        VlcZoom.CropGeometry(1920, 1080, 2.0).Should().Be("960x540+480+270");
    }
}
```

- [ ] **Step 2: Rodar e confirmar que falha (não compila / tipo inexistente)**

Run: `dotnet test tests/MVRCam.Tests/MVRCam.Tests.csproj --filter "FullyQualifiedName~VlcZoomTests"`
Expected: FAIL — `VlcZoom` não existe (erro de compilação).

- [ ] **Step 3: Implementar o helper**

Criar `src/MVRCam/Infrastructure/VlcZoom.cs`:

```csharp
namespace MVRCam.Infrastructure;

/// <summary>
/// Logica pura de zoom digital centralizado para o LibVLC.
/// Converte um fator de zoom em uma string CropGeometry ("WxH+X+Y") que recorta
/// a regiao central do video; o autofit do player amplia esse recorte ate preencher o tile.
/// Sem dependencia do LibVLC nativo: 100% testavel.
/// </summary>
public static class VlcZoom
{
    public const double MinZoom = 1.0;
    public const double MaxZoom = 4.0;
    public const double ZoomStep = 0.25;

    /// <summary>Limita o fator ao intervalo [MinZoom, MaxZoom].</summary>
    public static double Clamp(double factor)
    {
        if (double.IsNaN(factor) || factor < MinZoom) return MinZoom;
        if (factor > MaxZoom) return MaxZoom;
        return factor;
    }

    /// <summary>Proximo passo de zoom (aproxima), limitado a MaxZoom.</summary>
    public static double StepIn(double factor) => Clamp(factor + ZoomStep);

    /// <summary>Passo de zoom anterior (afasta), limitado a MinZoom.</summary>
    public static double StepOut(double factor) => Clamp(factor - ZoomStep);

    /// <summary>
    /// CropGeometry para recortar a regiao central correspondente ao fator.
    /// Retorna string vazia quando nao ha zoom (fator menor ou igual a MinZoom) ou dimensoes invalidas.
    /// </summary>
    public static string CropGeometry(uint width, uint height, double factor)
    {
        var f = Clamp(factor);
        if (f <= MinZoom || width == 0 || height == 0) return string.Empty;

        var cropW = (uint)Math.Round(width / f);
        var cropH = (uint)Math.Round(height / f);
        if (cropW == 0 || cropH == 0) return string.Empty;

        var x = (width - cropW) / 2;
        var y = (height - cropH) / 2;
        return $"{cropW}x{cropH}+{x}+{y}";
    }
}
```

- [ ] **Step 4: Rodar e confirmar que passa**

Run: `dotnet test tests/MVRCam.Tests/MVRCam.Tests.csproj --filter "FullyQualifiedName~VlcZoomTests"`
Expected: PASS (6 testes).

- [ ] **Step 5: Commit**

```bash
git add src/MVRCam/Infrastructure/VlcZoom.cs tests/MVRCam.Tests/Infrastructure/VlcZoomTests.cs
git commit -m "feat: helper puro de zoom digital (VlcZoom)"
```

---

## Task 2: Métodos de controle na sessão (`SetMuted` / `SetZoom`)

Sem teste unitário: o `MediaPlayer` exige binários nativos do VLC. Validação é por build + teste manual (Task 8).

**Files:**
- Modify: `src/MVRCam/Services/Video/ICameraStreamSession.cs`
- Modify: `src/MVRCam/Services/Video/CameraStreamSession.cs`

- [ ] **Step 1: Adicionar os métodos na interface**

Em `src/MVRCam/Services/Video/ICameraStreamSession.cs`, adicionar logo após `void Stop();`:

```csharp
    void Stop();

    /// <summary>Liga/desliga o audio do stream.</summary>
    void SetMuted(bool muted);

    /// <summary>Aplica zoom digital centralizado (1.0 = sem zoom).</summary>
    void SetZoom(double factor);
```

- [ ] **Step 2: Adicionar estado desejado na implementação**

Em `src/MVRCam/Services/Video/CameraStreamSession.cs`, adicionar os campos junto aos demais (logo após `private bool _stoppedByUser;`):

```csharp
    private bool _stoppedByUser;
    private bool _desiredMuted;
    private double _desiredZoom = VlcZoom.MinZoom;
```

`using MVRCam.Infrastructure;` já existe no arquivo.

- [ ] **Step 3: Re-aplicar o estado no evento `Playing`**

No construtor, logo após a linha que assina `MediaPlayer.Playing`, adicionar uma segunda assinatura. A linha atual é:

```csharp
        MediaPlayer.Playing += (_, _) => SetState(CameraConnectionState.Online);
```

Adicionar imediatamente abaixo dela:

```csharp
        MediaPlayer.Playing += (_, _) => ApplyDesiredState();
```

- [ ] **Step 4: Implementar `SetMuted`, `SetZoom` e `ApplyDesiredState`**

Em `CameraStreamSession.cs`, adicionar estes métodos logo após o método `Stop()`:

```csharp
    public void SetMuted(bool muted)
    {
        _desiredMuted = muted;
        ApplyDesiredState();
    }

    public void SetZoom(double factor)
    {
        _desiredZoom = VlcZoom.Clamp(factor);
        ApplyDesiredState();
    }

    /// <summary>Re-aplica mudo/zoom no MediaPlayer. Chamado no Playing e a cada mudanca.</summary>
    private void ApplyDesiredState()
    {
        if (_disposed) return;
        try
        {
            MediaPlayer.Mute = _desiredMuted;

            uint w = 0, h = 0;
            var crop = (_desiredZoom > VlcZoom.MinZoom && MediaPlayer.Size(0, ref w, ref h))
                ? VlcZoom.CropGeometry(w, h, _desiredZoom)
                : string.Empty;
            MediaPlayer.CropGeometry = crop;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Falha ao aplicar mudo/zoom no stream");
        }
    }
```

- [ ] **Step 5: Compilar**

Run: `dotnet build src/MVRCam/MVRCam.csproj -c Debug`
Expected: build com sucesso (0 erros).

- [ ] **Step 6: Commit**

```bash
git add src/MVRCam/Services/Video/ICameraStreamSession.cs src/MVRCam/Services/Video/CameraStreamSession.cs
git commit -m "feat: mudo e zoom digital na CameraStreamSession"
```

---

## Task 3: Comandos no ViewModel + testes

**Files:**
- Modify: `tests/MVRCam.Tests/MVRCam.Tests.csproj`
- Modify: `src/MVRCam/ViewModels/CameraStreamViewModel.cs`
- Test: `tests/MVRCam.Tests/ViewModels/CameraStreamViewModelTests.cs`

- [ ] **Step 1: Garantir o pacote do NullLogger no projeto de testes**

Em `tests/MVRCam.Tests/MVRCam.Tests.csproj`, adicionar dentro do primeiro `<ItemGroup>` de `PackageReference`:

```xml
    <PackageReference Include="Microsoft.Extensions.Logging.Abstractions" Version="10.0.8" />
```

- [ ] **Step 2: Escrever os testes que falham**

Criar `tests/MVRCam.Tests/ViewModels/CameraStreamViewModelTests.cs`:

```csharp
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using MVRCam.Infrastructure;
using MVRCam.Models;
using MVRCam.Services.Security;
using MVRCam.Services.Video;
using MVRCam.ViewModels;
using Xunit;

namespace MVRCam.Tests.ViewModels;

public class CameraStreamViewModelTests
{
    private static (CameraStreamViewModel vm, FakeSession session) CreateStarted()
    {
        var camera = new Camera { Name = "Cam", RtspUrl = "rtsp://host:554/stream" };
        var session = new FakeSession();
        var service = new FakePlayerService(session);
        var vm = new CameraStreamViewModel(
            camera, service, new FakeProtector(), new AppConfig(),
            NullLogger<CameraStreamViewModel>.Instance);
        vm.Start(); // cria a sessao via FakePlayerService
        return (vm, session);
    }

    [Fact]
    public void Starts_Muted_And_Without_Zoom()
    {
        var (vm, _) = CreateStarted();
        vm.IsMuted.Should().BeTrue();
        vm.ZoomFactor.Should().Be(VlcZoom.MinZoom);
    }

    [Fact]
    public void EnsureSession_Applies_Initial_Mute_To_Session()
    {
        var (_, session) = CreateStarted();
        session.LastMuted.Should().BeTrue();
    }

    [Fact]
    public void ToggleMute_Flips_State_And_Notifies_Session()
    {
        var (vm, session) = CreateStarted();
        vm.ToggleMuteCommand.Execute(null);
        vm.IsMuted.Should().BeFalse();
        session.LastMuted.Should().BeFalse();
    }

    [Fact]
    public void ZoomIn_Increases_Factor_And_Notifies_Session()
    {
        var (vm, session) = CreateStarted();
        vm.ZoomInCommand.Execute(null);
        vm.ZoomFactor.Should().Be(1.25);
        session.LastZoom.Should().Be(1.25);
    }

    [Fact]
    public void ZoomOut_Does_Not_Go_Below_Minimum()
    {
        var (vm, session) = CreateStarted();
        vm.ZoomOutCommand.Execute(null);
        vm.ZoomFactor.Should().Be(VlcZoom.MinZoom);
        session.LastZoom.Should().Be(VlcZoom.MinZoom);
    }

    [Fact]
    public void ResetZoom_Returns_To_Minimum()
    {
        var (vm, session) = CreateStarted();
        vm.ZoomInCommand.Execute(null);
        vm.ZoomInCommand.Execute(null);
        vm.ResetZoomCommand.Execute(null);
        vm.ZoomFactor.Should().Be(VlcZoom.MinZoom);
        session.LastZoom.Should().Be(VlcZoom.MinZoom);
    }

    private sealed class FakeSession : ICameraStreamSession
    {
        public bool? LastMuted { get; private set; }
        public double? LastZoom { get; private set; }
        public LibVLCSharp.Shared.MediaPlayer MediaPlayer => null!;
        public CameraConnectionState State => CameraConnectionState.Disconnected;
        public event EventHandler<CameraConnectionState>? StateChanged;
        public event EventHandler<string>? ErrorOccurred;
        public void Start(string rtspUrl) { }
        public void Stop() { }
        public void SetMuted(bool muted) => LastMuted = muted;
        public void SetZoom(double factor) => LastZoom = factor;
        public void Dispose() { }

        // Mantem os eventos "usados" para evitar CS0067; nunca chamado nos testes.
        private void Unused() { StateChanged?.Invoke(this, State); ErrorOccurred?.Invoke(this, string.Empty); }
    }

    private sealed class FakePlayerService(ICameraStreamSession session) : IVideoPlayerService
    {
        public LibVLCSharp.Shared.LibVLC Native => null!;
        public ICameraStreamSession CreateSession() => session;
        public void Dispose() { }
    }

    private sealed class FakeProtector : ICredentialProtector
    {
        public string Protect(string plainText) => plainText;
        public string Unprotect(string protectedText) => protectedText;
    }
}
```

- [ ] **Step 3: Rodar e confirmar que falha**

Run: `dotnet test tests/MVRCam.Tests/MVRCam.Tests.csproj --filter "FullyQualifiedName~CameraStreamViewModelTests"`
Expected: FAIL — `IsMuted`, `ZoomFactor`, `ToggleMuteCommand`, `ZoomInCommand`, `ZoomOutCommand`, `ResetZoomCommand` não existem (erro de compilação).

- [ ] **Step 4: Adicionar propriedades observáveis no VM**

Em `src/MVRCam/ViewModels/CameraStreamViewModel.cs`, logo após a linha `[ObservableProperty] private bool _isMaximized;`, adicionar:

```csharp
    [ObservableProperty] private bool _isMaximized;

    [ObservableProperty] private bool _isMuted = true;
    [ObservableProperty] private double _zoomFactor = VlcZoom.MinZoom;

    /// <summary>True somente quando o stream esta Online (habilita os controles de audio/zoom).</summary>
    public bool IsOnline => State == CameraConnectionState.Online;

    partial void OnStateChanged(CameraConnectionState value) => OnPropertyChanged(nameof(IsOnline));
```

`using MVRCam.Infrastructure;` já existe no arquivo.

- [ ] **Step 5: Adicionar os comandos no VM**

Em `CameraStreamViewModel.cs`, logo após o método `private void Maximize() => MaximizeRequested?.Invoke(this, this);`, adicionar:

```csharp
    [RelayCommand]
    private void ToggleMute()
    {
        IsMuted = !IsMuted;
        _session?.SetMuted(IsMuted);
    }

    [RelayCommand]
    private void ZoomIn()
    {
        ZoomFactor = VlcZoom.StepIn(ZoomFactor);
        _session?.SetZoom(ZoomFactor);
    }

    [RelayCommand]
    private void ZoomOut()
    {
        ZoomFactor = VlcZoom.StepOut(ZoomFactor);
        _session?.SetZoom(ZoomFactor);
    }

    [RelayCommand]
    private void ResetZoom()
    {
        ZoomFactor = VlcZoom.MinZoom;
        _session?.SetZoom(ZoomFactor);
    }
```

- [ ] **Step 6: Aplicar o estado inicial ao criar a sessão**

Em `CameraStreamViewModel.cs`, no método `EnsureSession`, após a linha `SessionReady?.Invoke(this, _session);`, adicionar:

```csharp
        SessionReady?.Invoke(this, _session);
        _session.SetMuted(IsMuted);
        _session.SetZoom(ZoomFactor);
```

- [ ] **Step 7: Rodar e confirmar que passa**

Run: `dotnet test tests/MVRCam.Tests/MVRCam.Tests.csproj --filter "FullyQualifiedName~CameraStreamViewModelTests"`
Expected: PASS (6 testes).

- [ ] **Step 8: Commit**

```bash
git add tests/MVRCam.Tests/MVRCam.Tests.csproj tests/MVRCam.Tests/ViewModels/CameraStreamViewModelTests.cs src/MVRCam/ViewModels/CameraStreamViewModel.cs
git commit -m "feat: comandos de mudo e zoom no CameraStreamViewModel"
```

---

## Task 4: Estilo do botão de ícone (`TileIconButton`)

**Files:**
- Modify: `src/MVRCam/Themes/Controls.xaml`

- [ ] **Step 1: Adicionar o estilo**

Em `src/MVRCam/Themes/Controls.xaml`, adicionar logo após o estilo `AccentButton` (antes do estilo de `TextBox`):

```xml
    <Style x:Key="TileIconButton" TargetType="Button" BasedOn="{StaticResource {x:Type Button}}">
        <Setter Property="FontFamily" Value="Segoe Fluent Icons, Segoe MDL2 Assets"/>
        <Setter Property="FontSize" Value="16"/>
        <Setter Property="Width" Value="30"/>
        <Setter Property="Height" Value="30"/>
        <Setter Property="Padding" Value="0"/>
        <Setter Property="Margin" Value="3,0,0,0"/>
    </Style>
```

- [ ] **Step 2: Compilar**

Run: `dotnet build src/MVRCam/MVRCam.csproj -c Debug`
Expected: build com sucesso.

- [ ] **Step 3: Commit**

```bash
git add src/MVRCam/Themes/Controls.xaml
git commit -m "feat: estilo TileIconButton para a barra de controles do tile"
```

---

## Task 5: Barra de controles no hover (XAML do tile)

**Files:**
- Modify: `src/MVRCam/Controls/CameraTileView.xaml`

- [ ] **Step 1: Substituir o bloco de botões existente pela barra de hover**

Em `src/MVRCam/Controls/CameraTileView.xaml`, localizar o bloco atual (comentário "Botoes discretos"):

```xml
            <!-- Botoes discretos -->
            <StackPanel Orientation="Horizontal" VerticalAlignment="Bottom" HorizontalAlignment="Right" Margin="6">
                <Button Content="Parar" Command="{Binding StopCommand}" Margin="0,0,4,0" Padding="6,2"/>
                <Button Content="Reconectar" Command="{Binding ReconnectCommand}" Margin="0,0,4,0" Padding="6,2"/>
                <Button Content="Maximizar" Command="{Binding MaximizeCommand}" Padding="6,2"/>
            </StackPanel>
```

Substituir TODO esse bloco por:

```xml
            <!-- Controles que aparecem no hover (audio/zoom + acoes existentes) -->
            <Grid>
                <Grid.Style>
                    <Style TargetType="Grid">
                        <Setter Property="Opacity" Value="0"/>
                        <Style.Triggers>
                            <DataTrigger Binding="{Binding IsMouseOver, RelativeSource={RelativeSource AncestorType=UserControl}}" Value="True">
                                <DataTrigger.EnterActions>
                                    <BeginStoryboard>
                                        <Storyboard>
                                            <DoubleAnimation Storyboard.TargetProperty="Opacity" To="1" Duration="0:0:0.15"/>
                                        </Storyboard>
                                    </BeginStoryboard>
                                </DataTrigger.EnterActions>
                                <DataTrigger.ExitActions>
                                    <BeginStoryboard>
                                        <Storyboard>
                                            <DoubleAnimation Storyboard.TargetProperty="Opacity" To="0" Duration="0:0:0.2"/>
                                        </Storyboard>
                                    </BeginStoryboard>
                                </DataTrigger.ExitActions>
                            </DataTrigger>
                        </Style.Triggers>
                    </Style>
                </Grid.Style>

                <!-- Audio + zoom (canto superior direito, abaixo da barra de nome) -->
                <StackPanel Orientation="Horizontal" HorizontalAlignment="Right" VerticalAlignment="Top"
                            Margin="0,36,6,0" IsEnabled="{Binding IsOnline}">
                    <Button Command="{Binding ToggleMuteCommand}">
                        <Button.Style>
                            <Style TargetType="Button" BasedOn="{StaticResource TileIconButton}">
                                <Setter Property="Content" Value="&#xE767;"/>
                                <Setter Property="ToolTip" Value="Silenciar"/>
                                <Style.Triggers>
                                    <DataTrigger Binding="{Binding IsMuted}" Value="True">
                                        <Setter Property="Content" Value="&#xE74F;"/>
                                        <Setter Property="ToolTip" Value="Ativar som"/>
                                    </DataTrigger>
                                </Style.Triggers>
                            </Style>
                        </Button.Style>
                    </Button>
                    <Button Style="{StaticResource TileIconButton}" Content="&#xE8A3;" ToolTip="Aproximar (zoom +)" Command="{Binding ZoomInCommand}"/>
                    <Button Style="{StaticResource TileIconButton}" Content="&#xE71F;" ToolTip="Afastar (zoom -)" Command="{Binding ZoomOutCommand}"/>
                    <Button Style="{StaticResource TileIconButton}" Content="&#xE72C;" ToolTip="Restaurar zoom" Command="{Binding ResetZoomCommand}"/>
                </StackPanel>

                <!-- Acoes existentes (canto inferior direito) -->
                <StackPanel Orientation="Horizontal" VerticalAlignment="Bottom" HorizontalAlignment="Right" Margin="6">
                    <Button Content="Parar" Command="{Binding StopCommand}" Margin="0,0,4,0" Padding="6,2"/>
                    <Button Content="Reconectar" Command="{Binding ReconnectCommand}" Margin="0,0,4,0" Padding="6,2"/>
                    <Button Content="Maximizar" Command="{Binding MaximizeCommand}" Padding="6,2"/>
                </StackPanel>
            </Grid>
```

- [ ] **Step 2: Compilar**

Run: `dotnet build src/MVRCam/MVRCam.csproj -c Debug`
Expected: build com sucesso.

- [ ] **Step 3: Commit**

```bash
git add src/MVRCam/Controls/CameraTileView.xaml
git commit -m "feat: barra de controles de audio/zoom no hover do tile"
```

---

## Task 6: Zoom pelo scroll do mouse

**Files:**
- Modify: `src/MVRCam/Controls/CameraTileView.xaml.cs`

- [ ] **Step 1: Assinar o evento no construtor**

Em `src/MVRCam/Controls/CameraTileView.xaml.cs`, no construtor, após a linha `Loaded += OnLoaded;`, adicionar:

```csharp
        Loaded += OnLoaded;
        PreviewMouseWheel += OnPreviewMouseWheel;
```

- [ ] **Step 2: Implementar o handler**

Adicionar o método (por exemplo, logo após `OnUnloaded`):

```csharp
    private void OnPreviewMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
    {
        if (_vm is null || !_vm.IsOnline) return;
        if (e.Delta > 0) _vm.ZoomInCommand.Execute(null);
        else _vm.ZoomOutCommand.Execute(null);
        e.Handled = true;
    }
```

- [ ] **Step 3: Compilar**

Run: `dotnet build src/MVRCam/MVRCam.csproj -c Debug`
Expected: build com sucesso.

- [ ] **Step 4: Commit**

```bash
git add src/MVRCam/Controls/CameraTileView.xaml.cs
git commit -m "feat: zoom digital pelo scroll do mouse no tile"
```

---

## Task 7: Verificação manual ponta a ponta

Sem alterações de código (salvo correções que surgirem). Requer câmera RTSP real.

- [ ] **Step 1: Rodar a suíte de testes completa**

Run: `dotnet test MVRCam.sln`
Expected: todos os testes PASS.

- [ ] **Step 2: Executar o app**

Run: `dotnet run --project src/MVRCam -c Debug`

- [ ] **Step 3: Conferir os comportamentos**

- [ ] Câmera abre **muda** por padrão (sem áudio).
- [ ] Passar o mouse sobre o tile revela a barra de controles (fade-in); ao sair, some (fade-out).
- [ ] Botão de mudo alterna áudio (ícone e tooltip mudam entre "Silenciar"/"Ativar som").
- [ ] Zoom + / − ampliam/reduzem **centralizado**, preenchendo o tile; "Restaurar zoom" volta ao normal.
- [ ] **Scroll do mouse** sobre o vídeo ajusta o zoom.
- [ ] Controles de áudio/zoom ficam **desabilitados** quando a câmera não está Online.
- [ ] Após derrubar e reconectar a câmera (ou usar "Reconectar"), o estado de mudo/zoom é **re-aplicado**.

- [ ] **Step 4 (se algo falhar): pontos de ajuste conhecidos**

- Se o **hover não dispara** ao passar o mouse sobre a área de vídeo (superfície nativa do `VideoView` capturando o mouse): mover o `<Grid>` de controles para DENTRO do `<vlc:VideoView>...</vlc:VideoView>` como conteúdo dele (o `LibVLCSharp.WPF` renderiza o conteúdo do VideoView em janela de primeiro plano alinhada ao vídeo). Manter os mesmos bindings.
- Se o **zoom por crop** não preencher como esperado num stream específico: validar `MediaPlayer.Size` retornando dimensões válidas; em último caso, alternar o mecanismo para `MediaPlayer.Scale` dentro de `ApplyDesiredState` (a interface pública e os comandos não mudam).
- Se algum **glifo** aparecer como retângulo: confirmar a fonte "Segoe Fluent Icons" (Win11) / "Segoe MDL2 Assets" (Win10) e ajustar os códigos no XAML.

- [ ] **Step 5: Atualizar o README**

Em `README.md`, na seção de uso, adicionar um item curto:

```markdown
## Controles por câmera (no tile)

Passe o mouse sobre um tile para revelar os controles:

- Mudo (ligar/desligar áudio) — câmeras abrem mudas por padrão.
- Zoom digital centralizado: aproximar (+), afastar (−) e restaurar; também pelo scroll do mouse.

Áudio e zoom são estado da sessão atual (não são salvos). Mover câmera (PTZ),
zoom óptico e microfone (talk-back) seguem fora desta versão.
```

E, em "Proximos passos sugeridos", trocar `Gravacao, playback, snapshots, PTZ e audio.` por `Gravacao, playback, snapshots, PTZ, zoom optico e audio bidirecional (talk-back).`

- [ ] **Step 6: Commit final**

```bash
git add README.md
git commit -m "docs: documenta controles de mudo e zoom digital no tile"
```

---

## Notas finais

- **DRY:** limites e passo de zoom centralizados em `VlcZoom` (usados pelo VM e pela sessão).
- **YAGNI:** sem persistência, sem slider de volume, sem PTZ/ONVIF, sem talk-back.
- **TDD:** Tasks 1 e 3 seguem teste-primeiro; Tasks 2/4/5/6 são validadas por build + teste manual (dependem de WPF/LibVLC nativo).
- **Estado transiente:** mudo/zoom vivem na sessão e são re-aplicados no `Playing` (sobrevivem a reconexões dentro da mesma sessão; zeram ao reabrir a câmera).
