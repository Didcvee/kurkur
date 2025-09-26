using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Mapsui.Providers;

namespace kurkur.ViewModels;
public partial class MainViewModel : ObservableObject
{
    // Коллекция маркеров (Observable)
    // public ObservableCollection<SimpleFeature> Markers { get; } = new();

    // DataSource для MemoryLayer
    public MemoryProvider MarkersLayer { get; }

    public MainViewModel()
    {
        // MarkersLayer = new MemoryProvider(Markers);

        // Добавляем тестовые маркеры
        AddMarker(8.2, 53.5, "Marker 1");
        AddMarker(8.25, 53.55, "Marker 2");
    }

    private void AddMarker(double lon, double lat, string label)
    {
        // var point = new Mapsui.Geometries.Point(lon, lat);
        // var feature = new SimpleFeature { Geometry = point };
        // Markers.Add(feature);
    }
}