using System;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Controls;
using kurkur.Repository;

namespace kurkur.Views;

public partial class CreateOrderDialog : Window
{
    private readonly double _lonPickup;
    private readonly double _latPickup;
    private readonly double _lonDelivery;
    private readonly double _latDelivery;

    public string? AddressFrom => AddressBoxFrom.Text;
    public string? AddressTo => AddressBoxTo.Text;
    public string? Comment => CommentBox.Text;
    
    private readonly GeoRepository _geoRepository;

    public CreateOrderDialog(double lonPickup, double latPickup, double lonDelivery, double latDelivery, GeoRepository geoRepository)
    {
        InitializeComponent();
        _geoRepository = geoRepository;
        _lonPickup = lonPickup;
        _latPickup = latPickup;
        _lonDelivery = lonDelivery;
        _latDelivery = latDelivery;

        this.Opened += async (_, __) => await LoadAddresses();
    }

    private async Task LoadAddresses()
    {
        AddressBoxFrom.Text = await GetAddress(_latPickup, _lonPickup) ?? "Не удалось определить адрес";
        AddressBoxTo.Text   = await GetAddress(_latDelivery, _lonDelivery) ?? "Не удалось определить адрес";
    }

    private async Task<string?> GetAddress(double lat, double lon)
    {
        using var http = new HttpClient();
        var url = $"https://nominatim.openstreetmap.org/reverse?format=json&lat={lat.ToString(CultureInfo.InvariantCulture)}&lon={lon.ToString(CultureInfo.InvariantCulture)}&zoom=18&addressdetails=1";
        http.DefaultRequestHeaders.Add("User-Agent", "kurkur-app");

        try
        {
            var json = await http.GetStringAsync(url);
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.GetProperty("display_name").GetString();
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
            return null;
        }
    }

    private async void Create_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try
        {
            var repo = _geoRepository;
            long clientId = 1; // TODO: заменить на текущего пользователя

            var orderId = await repo.CreateOrderAsync(
                clientId,
                _lonPickup, _latPickup,
                _lonDelivery, _latDelivery,
                Comment
            );

            Console.WriteLine($"Заказ {orderId} успешно создан!");
            Close(true);
        }
        catch (Exception ex)
        {
            // await MessageBox.Show(this, $"Ошибка: {ex.Message}", "Ошибка");
        }
    }

    private void Cancel_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        Close(false);
    }
}