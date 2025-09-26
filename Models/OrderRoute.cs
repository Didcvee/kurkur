using NetTopologySuite.Geometries;

namespace kurkur.Models;

public record OrderRoute(Point Pickup, Point Delivery, string Status);