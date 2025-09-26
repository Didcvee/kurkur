using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using kurkur.Repository;
using kurkur.Services;
using kurkur.ViewModels;
using kurkur.Views;
using Microsoft.Extensions.DependencyInjection;

namespace kurkur;

public partial class App : Application
{
    public static ServiceProvider Services { get; private set; } = null!;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var services = new ServiceCollection();
        ConfigureServices(services);
        
        Services = services.BuildServiceProvider();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = Services.GetRequiredService<MainWindow>();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<MainViewModel>();
        
        services.AddSingleton<MainWindow>();
        
        services.AddDatabase("Host=localhost;Port=5432;Database=kurkur;Username=postgres;Password=2121");
        
        services.AddScoped<GeoRepository>();
    }
}