using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using kurkur.Models;
using NetTopologySuite.Geometries;
using Npgsql;

namespace kurkur.Repository;

public class GeoRepository
{
    private readonly NpgsqlDataSource _dataSource;

    public GeoRepository(NpgsqlDataSource dataSource)
    {
        _dataSource = dataSource;
    }

    public async Task<List<OrderRoute>> GetOrdersAsync()
    {
        const string sql = @"
        SELECT 
            ST_X(ST_Transform(pickup_location, 3857)) AS pickup_x,
            ST_Y(ST_Transform(pickup_location, 3857)) AS pickup_y,
            ST_X(ST_Transform(delivery_location, 3857)) AS delivery_x,
            ST_Y(ST_Transform(delivery_location, 3857)) AS delivery_y,
            s.code AS status
        FROM orders o
        JOIN order_status s ON o.status_id = s.id;";

        var orders = new List<OrderRoute>();

        await using var conn = await _dataSource.OpenConnectionAsync().ConfigureAwait(false);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;

        await using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            var px = reader.GetDouble(reader.GetOrdinal("pickup_x"));
            var py = reader.GetDouble(reader.GetOrdinal("pickup_y"));
            var dx = reader.GetDouble(reader.GetOrdinal("delivery_x"));
            var dy = reader.GetDouble(reader.GetOrdinal("delivery_y"));
            var status = reader.GetString(reader.GetOrdinal("status"));

            var pickup = new Point(px, py);
            var delivery = new Point(dx, dy);

            orders.Add(new OrderRoute(pickup, delivery, status));
        }

        return orders;
    }

    public async Task<List<CourierLocation>> GetCouriersAsync()
    {
        const string sql = @"
        SELECT 
            c.user_id,
            u.name,
            ST_X(ST_Transform(c.location, 3857)) AS x,
            ST_Y(ST_Transform(c.location, 3857)) AS y,
            EXISTS (
                SELECT 1 
                FROM orders o
                JOIN order_status s ON o.status_id = s.id
                WHERE o.courier_id = c.user_id
                  AND s.code = 'assigned'
            ) AS is_busy
        FROM couriers c
        JOIN users u ON c.user_id = u.id;
    ";

        var couriers = new List<CourierLocation>();

        await using var conn = await _dataSource.OpenConnectionAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var userId = reader.GetInt64(reader.GetOrdinal("user_id"));
            var name = reader.GetString(reader.GetOrdinal("name"));
            var x = reader.GetDouble(reader.GetOrdinal("x"));
            var y = reader.GetDouble(reader.GetOrdinal("y"));
            var isBusy = reader.GetBoolean(reader.GetOrdinal("is_busy"));

            couriers.Add(new CourierLocation(userId, name, new Point(x, y), isBusy));
        }

        return couriers;
    }

    public async Task<long> CreateOrderAsync(long clientId, double lonPickup, double latPickup, double lonDelivery,
        double latDelivery, string? comment)
    {
        await using var conn = await _dataSource.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();

        try
        {
            // 1. Находим id статуса "new"
            const string statusSql = "SELECT id FROM order_status WHERE code = 'new'";
            await using var statusCmd = conn.CreateCommand();
            statusCmd.CommandText = statusSql;
            var statusId =
                (short)(await statusCmd.ExecuteScalarAsync() ?? throw new Exception("Статус 'new' не найден"));

            // 2. Сохраняем заказ (курьер пока NULL)
            const string insertSql = @"
            INSERT INTO orders (client_id, status_id, pickup_location, delivery_location)
            VALUES (@client_id, @status_id,
                ST_SetSRID(ST_MakePoint(@lon_pickup, @lat_pickup), 4326),
                ST_SetSRID(ST_MakePoint(@lon_delivery, @lat_delivery), 4326))
            RETURNING id;
        ";

            await using var insertCmd = conn.CreateCommand();
            insertCmd.CommandText = insertSql;
            insertCmd.Parameters.AddWithValue("client_id", clientId);
            insertCmd.Parameters.AddWithValue("status_id", statusId);
            insertCmd.Parameters.AddWithValue("lon_pickup", lonPickup);
            insertCmd.Parameters.AddWithValue("lat_pickup", latPickup);
            insertCmd.Parameters.AddWithValue("lon_delivery", lonDelivery);
            insertCmd.Parameters.AddWithValue("lat_delivery", latDelivery);

            var orderId = (long)(await insertCmd.ExecuteScalarAsync() ?? throw new Exception("Ошибка вставки заказа"));

            // 3. Ищем ближайшего свободного курьера
            const string courierSql = @"
            SELECT c.user_id
            FROM couriers c
            WHERE c.is_available = true
              AND NOT EXISTS (
                  SELECT 1 FROM orders o
                  JOIN order_status s ON o.status_id = s.id
                  WHERE o.courier_id = c.user_id AND s.code = 'assigned'
              )
            ORDER BY c.location <-> ST_SetSRID(ST_MakePoint(@lon_pickup, @lat_pickup), 4326)
            LIMIT 1;
        ";

            await using var courierCmd = conn.CreateCommand();
            courierCmd.CommandText = courierSql;
            courierCmd.Parameters.AddWithValue("lon_pickup", lonPickup);
            courierCmd.Parameters.AddWithValue("lat_pickup", latPickup);

            var courierId = await courierCmd.ExecuteScalarAsync();

            if (courierId != null)
            {
                // 4. Обновляем заказ → назначаем курьера
                const string assignSql = @"
                UPDATE orders
                SET courier_id = @courier_id,
                    status_id = (SELECT id FROM order_status WHERE code = 'assigned'),
                    assigned_at = now()
                WHERE id = @order_id;
            ";

                await using var assignCmd = conn.CreateCommand();
                assignCmd.CommandText = assignSql;
                assignCmd.Parameters.AddWithValue("courier_id", (long)courierId);
                assignCmd.Parameters.AddWithValue("order_id", orderId);

                await assignCmd.ExecuteNonQueryAsync();
            }

            await tx.CommitAsync();
            return orderId;
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }
}