using System;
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

    protected override void OnClosed(EventArgs e)
    {
        _vm.Grid.DisposeAll();
        base.OnClosed(e);
    }
}
