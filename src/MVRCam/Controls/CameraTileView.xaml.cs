using System.Windows.Controls;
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
        Unloaded += OnUnloaded;
        Loaded += OnLoaded;

        // Os overlays vivem dentro do VideoView (janela de primeiro plano), entao os eventos de
        // mouse sobre o video chegam ao OverlayRoot, e nao ao UserControl. Por isso o duplo-clique
        // (maximizar) e o scroll (zoom) sao atados ao OverlayRoot.
        OverlayRoot.MouseLeftButtonDown += OnOverlayMouseLeftButtonDown;
        OverlayRoot.PreviewMouseWheel += OnPreviewMouseWheel;
    }

    private void OnOverlayMouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) _vm?.MaximizeCommand.Execute(null);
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

    private void OnLoaded(object sender, System.Windows.RoutedEventArgs e)
    {
        // Reanexa o MediaPlayer existente apos reparent (ex.: troca de painel ao maximizar/restaurar),
        // pois SessionReady so dispara uma vez na criacao da sessao.
        if (_vm?.CurrentMediaPlayer is { } player)
            VideoArea.MediaPlayer = player;
    }

    private void OnUnloaded(object sender, System.Windows.RoutedEventArgs e)
    {
        // desconecta o VideoView; o Dispose da sessao fica a cargo do grid (Task 15)
        VideoArea.MediaPlayer = null;
    }

    private void OnPreviewMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
    {
        if (_vm is null || !_vm.IsOnline) return;
        if (e.Delta > 0) _vm.ZoomInCommand.Execute(null);
        else _vm.ZoomOutCommand.Execute(null);
        e.Handled = true;
    }
}
