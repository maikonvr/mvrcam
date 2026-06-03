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
    public void EnsureSession_Applies_Initial_Zoom_To_Session()
    {
        var (_, session) = CreateStarted();
        session.LastZoom.Should().Be(VlcZoom.MinZoom);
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
        vm.ZoomFactor.Should().Be(VlcZoom.MinZoom + VlcZoom.ZoomStep);
        session.LastZoom.Should().Be(VlcZoom.MinZoom + VlcZoom.ZoomStep);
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
