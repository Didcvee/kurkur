using NetTopologySuite.Geometries;

namespace kurkur.Models;

public record CourierLocation(
    long UserId,
    string Name,
    Point Location,
    bool IsBusy
);