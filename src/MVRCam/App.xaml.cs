using System.Windows;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MVRCam.Data;
using MVRCam.Data.Repositories;
using MVRCam.Models;
using MVRCam.Onvif;
using MVRCam.Services;
using MVRCam.Services.Logging;
using MVRCam.Services.Security;
using MVRCam.Services.Video;
using MVRCam.ViewModels;
using MVRCam.Views;

namespace MVRCam;

public partial class App : Application
{
    private IHost? _host;

    public IServiceProvider Services => _host!.Services;
    public static new App Current => (App)Application.Current;

    protected override async void OnStartup(StartupEventArgs e)
    {
        LibVLCSharp.Shared.Core.Initialize(); // inicializa o LibVLC nativo antes de qualquer uso

        MVRCam.Infrastructure.AppPaths.EnsureCreated();

        _host = Host.CreateDefaultBuilder()
            .ConfigureServices(ConfigureServices)
            .ConfigureLogging(logging =>
            {
                logging.SetMinimumLevel(LogLevel.Information);
                logging.AddFileLogger(LogLevel.Information);
            })
            .Build();

        await _host.StartAsync();

        try
        {
            using var scope = _host.Services.CreateScope();
            var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
            await using var db = await factory.CreateDbContextAsync();
            await db.Database.MigrateAsync(); // cria o banco/tabelas na 1a execucao
        }
        catch (Exception ex)
        {
            _host.Services.GetRequiredService<ILoggerFactory>()
                .CreateLogger("App").LogError(ex, "Erro ao aplicar migration/criar banco");
        }

        RegisterGlobalExceptionHandlers();

        var main = _host.Services.GetRequiredService<MainWindow>();
        main.Show();

        _host.Services.GetRequiredService<ILoggerFactory>()
            .CreateLogger("App").LogInformation("MVRCam iniciado");

        base.OnStartup(e);
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddDbContextFactory<AppDbContext>(options =>
            options.UseSqlite($"Data Source={MVRCam.Infrastructure.AppPaths.DatabaseFile}"));

        services.AddSingleton<ICredentialProtector, DpapiCredentialProtector>();

        services.AddSingleton<ICameraRepository, CameraRepository>();
        services.AddSingleton<IAppSettingsRepository, AppSettingsRepository>();

        services.AddSingleton<ISettingsService, SettingsService>();

        services.AddSingleton(sp =>
        {
            // Carrega config de forma sincrona no primeiro uso
            var settings = sp.GetRequiredService<ISettingsService>();
            return settings.LoadAsync().GetAwaiter().GetResult();
        });
        // O LibVLC e criado e descartado UMA unica vez pelo container de DI.
        // Antes o VideoPlayerService tambem o descartava, causando double-dispose (0xC0000005) no encerramento.
        services.AddSingleton(sp =>
        {
            var libVlc = new LibVLCSharp.Shared.LibVLC(
                MVRCam.Infrastructure.VlcOptions.LibVlcArgs(sp.GetRequiredService<AppConfig>()));
            // Captura o log nativo do LibVLC (selecao de decoder, falhas de HW decode etc.) no ILogger.
            // Diagnostico: revela qual decoder o VLC usa e por que o video congela.
            var vlcLogger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("LibVLC");
            libVlc.Log += (_, e) => LogVlc(vlcLogger, e);
            return libVlc;
        });
        services.AddSingleton<IVideoPlayerService, VideoPlayerService>();
        services.AddSingleton<ICameraConnectionTester, CameraConnectionTester>();

        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<CameraListViewModel>();
        services.AddSingleton<ICameraStreamViewModelFactory, CameraStreamViewModelFactory>();
        services.AddSingleton<CameraGridViewModel>();
        services.AddSingleton<MainViewModel>();
        services.AddTransient<SettingsViewModel>();

        services.AddSingleton<MainWindow>();

        services.AddSingleton<IOnvifDiscoveryService, OnvifDiscoveryService>();
    }

    // Mascara a senha em URLs (esquema://usuario:senha@host) para nao vazar credencial no log nativo.
    private static readonly System.Text.RegularExpressions.Regex _uriPassword =
        new(@"(://[^:@/\s]+:)[^@\s]+(@)", System.Text.RegularExpressions.RegexOptions.Compiled);

    // Mapeia o nivel do log nativo do LibVLC para o ILogger. Mensagens de Debug ficam abaixo do
    // minimo (Information) e nao poluem o arquivo; Warning/Error revelam a falha do decoder.
    private static void LogVlc(ILogger logger, LibVLCSharp.Shared.LogEventArgs e)
    {
        var level = e.Level switch
        {
            LibVLCSharp.Shared.LogLevel.Error => LogLevel.Error,
            LibVLCSharp.Shared.LogLevel.Warning => LogLevel.Warning,
            LibVLCSharp.Shared.LogLevel.Notice => LogLevel.Information,
            _ => LogLevel.Debug
        };
        var message = e.Message is null ? null : _uriPassword.Replace(e.Message, "$1***$2");
        logger.Log(level, "[{Module}] {Message}", e.Module, message);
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
            (_host.Services.GetService<IVideoPlayerService>() as IDisposable)?.Dispose();
            await _host.StopAsync();
            _host.Dispose();
        }
        base.OnExit(e);
    }
}
