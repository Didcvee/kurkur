using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Controls;
using BruTile;
using BruTile.Predefined;
using BruTile.Web;
using kurkur.Repository;
using Mapsui;
using Mapsui.Extensions;
using Mapsui.Layers;
using Mapsui.Nts;
using Mapsui.Nts.Extensions;
using Mapsui.Projections;
using Mapsui.Styles;
using Mapsui.Tiling;
using Mapsui.Tiling.Layers;
using NetTopologySuite.Geometries;

namespace kurkur.Views;

public partial class MainWindow : Window
{
    private static readonly Dictionary<string, (Color LineColor, Color MarkerColor)> StatusStyles =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["new"] = (Color.FromArgb(255, 0, 200, 0), Color.FromArgb(255, 0, 200, 0)), // зелёный
            ["assigned"] = (Color.FromArgb(255, 255, 165, 0), Color.FromArgb(255, 255, 165, 0)), // оранжевый
            ["delivered"] = (Color.FromArgb(255, 0, 122, 204), Color.FromArgb(255, 0, 122, 204)), // синий
            ["cancelled"] = (Color.FromArgb(255, 200, 0, 0), Color.FromArgb(255, 200, 0, 0)) // красный
        };

    private readonly GeoRepository _geoRepository;

    private MemoryLayer? _couriersLayer;
    private readonly TileLayer? _darkLayer;
    private MPoint? _deliveryPoint;
    private readonly TileLayer? _esriLayer;
    private readonly TileLayer? _lightLayer;

    private MPoint? _pickupPoint;

    private MemoryLayer? _routesLayer;

    private MPoint? _selectedPoint;
    private readonly MemoryLayer? _selectionLayer;


    public MainWindow(GeoRepository geoRepository)
    {
        _geoRepository = geoRepository;
        InitializeComponent();

        Map.Map = new Map();
        
        _lightLayer = OpenStreetMap.CreateTileLayer();

        var schema = new GlobalSphericalMercator();
        var request = new BasicRequest(
            "https://basemaps.cartocdn.com/dark_all/{z}/{x}/{y}{r}.png",
            new[] { "" } 
        );

        var darkSource = new HttpTileSource(
            schema,
            request,
            "Carto Dark",
            attribution: new Attribution("© OpenStreetMap contributors © CARTO"),
            userAgent: "MyAvaloniaMapsApp"
        );

        _darkLayer = new TileLayer(darkSource) { Name = "Dark" };

        var esriRequest = new BasicRequest(
            "https://server.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer/tile/{z}/{y}/{x}",
            new[] { "" }
        );

        var esriSource = new HttpTileSource(
            schema,
            esriRequest,
            "Esri Satellite",
            attribution: new Attribution("Tiles © Esri — Source: Esri, Earthstar Geographics"),
            userAgent: "MyAvaloniaMapsApp"
        );

        _esriLayer = new TileLayer(esriSource) { Name = "Esri Satellite" };

        // Стартуем со светлой
        Map.Map.Layers.Add(_lightLayer);

        // Координаты Петербурга
        var lon = 30.3141;
        var lat = 59.9386;
        var center = SphericalMercator.FromLonLat(lon, lat).ToMPoint();

        Map.Map.Home = navigator =>
        {
            double delta = 10000;
            var rect = new MRect(center.X - delta, center.Y - delta, center.X + delta, center.Y + delta);
            Map.Map.Navigator.ZoomToBox(rect);
        };

        BaseMapSelector.SelectionChanged += (_, __) =>
        {
            // убираем все базовые слои
            if (_lightLayer != null) Map.Map.Layers.Remove(_lightLayer);
            if (_darkLayer != null) Map.Map.Layers.Remove(_darkLayer);
            if (_esriLayer != null) Map.Map.Layers.Remove(_esriLayer);

            switch (BaseMapSelector.SelectedIndex)
            {
                case 0: // OSM Light
                    if (_lightLayer != null) Map.Map.Layers.Insert(0, _lightLayer);
                    break;
                case 1: // Carto Dark
                    if (_darkLayer != null) Map.Map.Layers.Insert(0, _darkLayer);
                    break;
                case 2: // Esri Satellite
                    if (_esriLayer != null) Map.Map.Layers.Insert(0, _esriLayer);
                    break;
            }

            Map.Refresh();
        };


        _selectionLayer = new MemoryLayer
        {
            Name = "SelectionLayer",
            IsMapInfoLayer = false,
            Features = new List<IFeature>()
        };

        Map.Map.Layers.Add(_selectionLayer);

        // Клик по карте
        Map.Info += async (_, e) =>
        {
            if (e.MapInfo?.WorldPosition == null)
                return;
            
            Map.Map.Layers.Remove(_selectionLayer);

            var clicked = e.MapInfo.WorldPosition;

            if (_pickupPoint == null)
            {
                // первая точка — pickup
                _pickupPoint = clicked;
            }
            else if (_deliveryPoint == null)
            {
                // вторая точка — delivery
                _deliveryPoint = clicked;
            }
            else
            {
                // если уже две точки выбраны — начинаем заново
                _pickupPoint = clicked;
                _deliveryPoint = null;
            }

            // Обновляем слой выбора
            var features = new List<IFeature>();

            if (_pickupPoint != null)
            {
                var pickupFeature = new GeometryFeature { Geometry = _pickupPoint.ToPoint() };
                pickupFeature.Styles.Add(new SymbolStyle
                {
                    SymbolType = SymbolType.Ellipse,
                    SymbolScale = 1.5,
                    Fill = new Brush(Color.Green),
                    Outline = new Pen(Color.White, 2)
                });
                features.Add(pickupFeature);
            }

            if (_deliveryPoint != null)
            {
                var deliveryFeature = new GeometryFeature { Geometry = _deliveryPoint.ToPoint() };
                deliveryFeature.Styles.Add(new SymbolStyle
                {
                    SymbolType = SymbolType.Triangle,
                    SymbolScale = 1.5,
                    Fill = new Brush(Color.Red),
                    Outline = new Pen(Color.White, 2)
                });
                features.Add(deliveryFeature);

                // линия между pickup и delivery
                var line = new LineString(new[]
                {
                    new Coordinate(_pickupPoint!.X, _pickupPoint.Y),
                    new Coordinate(_deliveryPoint.X, _deliveryPoint.Y)
                });
                var lineFeature = new GeometryFeature { Geometry = line };
                lineFeature.Styles.Add(new VectorStyle
                {
                    Line = new Pen(Color.Blue, 2)
                });
                features.Add(lineFeature);
            }

            _selectionLayer!.Features = features;
            _selectionLayer.DataHasChanged(); 
            Map.Map.Layers.Add(_selectionLayer);
            Map.Refresh();

            // Кнопка доступна только если есть обе точки
            CreateOrderButton.IsEnabled = _pickupPoint != null && _deliveryPoint != null;
        };

        Opened += async (_, __) => await LoadOrdersOnMap();
        Opened += async (_, __) => await LoadCouriersOnMap();

        CreateOrderButton.Click += async (_, __) =>
        {
            if (_pickupPoint == null || _deliveryPoint == null)
                return;

            var (lonPickup, latPickup) = SphericalMercator.ToLonLat(_pickupPoint.X, _pickupPoint.Y);
            var (lonDelivery, latDelivery) = SphericalMercator.ToLonLat(_deliveryPoint.X, _deliveryPoint.Y);

            Console.WriteLine($"Pickup: {lonPickup}, {latPickup}");
            Console.WriteLine($"Delivery: {lonDelivery}, {latDelivery}");

            var dialog = new CreateOrderDialog(lonPickup, latPickup, lonDelivery, latDelivery, _geoRepository);
            var result = await dialog.ShowDialog<bool>(this);

            if (result)
            {

                // Перезагружаем все слои
                await LoadOrdersOnMap();
                await LoadCouriersOnMap();

                // Сбрасываем выбор
                _pickupPoint = null;
                _deliveryPoint = null;
                Map.Map.Layers.Remove(_selectionLayer);
                _selectionLayer.DataHasChanged();
                Map.Refresh();
                CreateOrderButton.IsEnabled = false;
            }
        };
    }


    private async Task LoadOrdersOnMap()
    {
        var features = new List<GeometryFeature>();
        var markers = new List<GeometryFeature>();

        var orders = await _geoRepository.GetOrdersAsync();

        foreach (var order in orders)
        {
            var (pickup, delivery, status) = order;

            // Если статус неизвестен — серый по умолчанию
            var (lineColor, markerColor) = StatusStyles.TryGetValue(status, out var style)
                ? style
                : (Color.Gray, Color.Gray);

            // Линия
            var line = new LineString(new[]
            {
                new Coordinate(pickup.X, pickup.Y),
                new Coordinate(delivery.X, delivery.Y)
            });

            var routeFeature = new GeometryFeature { Geometry = line };
            routeFeature.Styles.Add(new VectorStyle
            {
                Line = new Pen
                {
                    Color = lineColor,
                    Width = 3
                }
            });
            features.Add(routeFeature);

            // Pickup маркер
            var pickupFeature = new GeometryFeature { Geometry = pickup.ToMPoint().ToPoint() };
            pickupFeature.Styles.Add(new SymbolStyle
            {
                SymbolScale = 0.8,
                SymbolType = SymbolType.Ellipse,
                Fill = new Brush(markerColor),
                Outline = new Pen(Color.White)
            });
            markers.Add(pickupFeature);

            // Delivery маркер
            var deliveryFeature = new GeometryFeature { Geometry = delivery.ToMPoint().ToPoint() };
            deliveryFeature.Styles.Add(new SymbolStyle
            {
                SymbolScale = 0.8,
                SymbolType = SymbolType.Triangle,
                Fill = new Brush(markerColor),
                Outline = new Pen(Color.White)
            });
            markers.Add(deliveryFeature);
        }

        // Убираем старые слои, если есть
        if (_routesLayer != null && Map.Map.Layers.Contains(_routesLayer)) Map.Map.Layers.Remove(_routesLayer);

        _routesLayer = new MemoryLayer
        {
            Name = "OrdersRoutes",
            Features = features
        };
        Map.Map.Layers.Add(_routesLayer);

        var markersLayer = new MemoryLayer
        {
            Name = "OrdersMarkers",
            Features = markers,
            IsMapInfoLayer = true
        };
        Map.Map.Layers.Add(markersLayer);

        Map.Refresh();
    }


    private async Task LoadCouriersOnMap()
    {
        var features = new List<GeometryFeature>();
        var couriers = await _geoRepository.GetCouriersAsync();

        foreach (var courier in couriers)
        {
            var feature = new GeometryFeature { Geometry = courier.Location.ToMPoint().ToPoint() };
            feature.Styles.Add(new SymbolStyle
            {
                SymbolType = SymbolType.Ellipse,
                SymbolScale = 1.4,
                Fill = new Brush(courier.IsBusy ? Color.Orange : Color.Green),
                Outline = new Pen(Color.White, 2)
            });
            features.Add(feature);
        }

        if (_couriersLayer != null && Map.Map.Layers.Contains(_couriersLayer))
            Map.Map.Layers.Remove(_couriersLayer);

        _couriersLayer = new MemoryLayer
        {
            Name = "CouriersLayer",
            Features = features,
            IsMapInfoLayer = true
        };

        Map.Map.Layers.Add(_couriersLayer);
        Map.Refresh();
    }
}