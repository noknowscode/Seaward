using System.Diagnostics.CodeAnalysis;
using Uno.Resizetizer;

namespace UnoSurvey;

public partial class App : Application
{
    /// <summary>
    /// Initializes the singleton application object. This is the first line of authored code
    /// executed, and as such is the logical equivalent of main() or WinMain().
    /// </summary>
    public App()
    {
        this.InitializeComponent();
#if DEBUG
        // The app follows the OS theme. Screen captures pin one with UNOSURVEY_THEME=Light|Dark.
        if (Enum.TryParse<ApplicationTheme>(Environment.GetEnvironmentVariable("UNOSURVEY_THEME"), ignoreCase: true, out var theme))
        {
            RequestedTheme = theme;
        }
#endif
    }

    protected Window? MainWindow { get; private set; }
    protected IHost? Host { get; private set; }

    [SuppressMessage("Trimming", "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code", Justification = "Uno.Extensions APIs are used in a way that is safe for trimming in this template context.")]
    protected async override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var builder = this.CreateBuilder(args)
            // Add navigation support for toolkit controls such as TabBar and NavigationView
            .UseToolkitNavigation()
            .Configure(host => host
#if DEBUG
                // Switch to Development environment when running in DEBUG
                .UseEnvironment(Environments.Development)
#endif
                .UseLogging(configure: (context, logBuilder) =>
                {
                    // Configure log levels for different categories of logging
                    logBuilder
                        .SetMinimumLevel(
                            context.HostingEnvironment.IsDevelopment() ?
                                LogLevel.Information :
                                LogLevel.Warning)

                        // Default filters for core Uno Platform namespaces
                        .CoreLogLevel(LogLevel.Warning);

                    if (Environment.GetEnvironmentVariable("UNOSURVEY_NAVLOG") is not null)
                    {
                        logBuilder.AddFilter("Uno.Extensions.Navigation", LogLevel.Trace);
                    }

                    // Uno Platform namespace filter groups
                    // Uncomment individual methods to see more detailed logging
                    //// Generic Xaml events
                    //logBuilder.XamlLogLevel(LogLevel.Debug);
                    //// Layout specific messages
                    //logBuilder.XamlLayoutLogLevel(LogLevel.Debug);
                    //// Storage messages
                    //logBuilder.StorageLogLevel(LogLevel.Debug);
                    //// Binding related messages
                    //logBuilder.XamlBindingLogLevel(LogLevel.Debug);
                    //// Binder memory references tracking
                    //logBuilder.BinderMemoryReferenceLogLevel(LogLevel.Debug);
                    //// DevServer and HotReload related
                    //logBuilder.HotReloadCoreLogLevel(LogLevel.Information);
                    //// Debug JS interop
                    //logBuilder.WebAssemblyLogLevel(LogLevel.Debug);

                }, enableUnoLogging: true)
                .UseConfiguration(configure: configBuilder =>
                    configBuilder
                        .EmbeddedSource<App>()
                        .Section<AppConfig>()
                )
                // Enable localization (see appsettings.json for supported languages)
                .UseLocalization()
                .UseHttp((context, services) => {
#if DEBUG
                // DelegatingHandler will be automatically injected
                services.AddTransient<DelegatingHandler, DebugHttpHandler>();
#endif

})
                .ConfigureServices((context, services) =>
                {
                    services.AddSingleton<IClock, SystemClock>();
                    services.AddSingleton<ITideService, TideService>();
                    services.AddSingleton<IPlanStore, PlanStore>();
                    services.AddSingleton<IHeadingService, HeadingService>();
                    services.AddSingleton<ISurveyService, SurveyService>();
                    services.AddHttpClient(TideService.ClientName, client =>
                    {
                        client.BaseAddress = new Uri("https://api-iwls.dfo-mpo.gc.ca/");
                        client.Timeout = TimeSpan.FromSeconds(15);
                    });
                })
                .UseNavigation(ReactiveViewModelMappings.ViewModelMappings, RegisterRoutes)
            );
        MainWindow = builder.Window;

#if DEBUG
        // Hot Design / Studio tooling, skipped for headless verification runs.
        if (Environment.GetEnvironmentVariable("UNOSURVEY_HEADLESS") is null)
        {
            MainWindow.UseStudio();
        }
#endif
        MainWindow.SetWindowIcon();
        MainWindow.Title = "Uno Survey";
#if DEBUG && HAS_UNO_SKIA
        // Verification runs pin the window size (UNOSURVEY_SIZE=1440x960).
        if (Environment.GetEnvironmentVariable("UNOSURVEY_SIZE") is { } size
            && size.Split('x') is [var w, var h]
            && int.TryParse(w, out var width) && int.TryParse(h, out var height))
        {
            MainWindow.AppWindow.Resize(new Windows.Graphics.SizeInt32(width, height));
        }
#endif

        var initialRoute = "Main";
#if DEBUG
        // Verification runs can open a destination directly (UNOSURVEY_ROUTE=Windows).
        if (Environment.GetEnvironmentVariable("UNOSURVEY_ROUTE") is { Length: > 0 } route)
        {
            initialRoute = $"Main/{route}";
        }
#endif
        Host = await MainWindow.InitializeNavigationAsync(
            () => Task.FromResult(builder.Build()),
            initialRoute: initialRoute
        );
    }

    private static void RegisterRoutes(IViewRegistry views, IRouteRegistry routes)
    {
        views.Register(
            new ViewMap<MainPage, MainModel>(),
            new ViewMap<TodayPage, TodayModel>(),
            new ViewMap<WindowsPage, WindowsModel>(),
            new ViewMap<AlongPage, AlongModel>(),
            new ViewMap<StationPlanPage, StationPlanModel>(),
            new ViewMap<CastsDataPage, CastsDataModel>(),
            new ViewMap<CrewPage, CrewModel>()
        );

        // Main hosts a Visibility region; each destination is a nested route (no back stack).
        routes.Register(
            new RouteMap("Main", View: views.FindByViewModel<MainModel>(), IsDefault: true,
                Nested:
                [
                    new RouteMap("Today", View: views.FindByViewModel<TodayModel>(), IsDefault: true),
                    new RouteMap("Windows", View: views.FindByViewModel<WindowsModel>()),
                    new RouteMap("Along", View: views.FindByViewModel<AlongModel>()),
                    new RouteMap("Plan", View: views.FindByViewModel<StationPlanModel>()),
                    new RouteMap("Casts", View: views.FindByViewModel<CastsDataModel>()),
                    new RouteMap("Crew", View: views.FindByViewModel<CrewModel>()),
                ])
        );
    }
}
