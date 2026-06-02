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
