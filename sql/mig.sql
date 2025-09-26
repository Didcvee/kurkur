create extension postgis;

-- базовые пользователи
CREATE TABLE users (
                       id BIGSERIAL PRIMARY KEY,
                       name TEXT NOT NULL,
                       phone TEXT UNIQUE,
                       role TEXT NOT NULL CHECK (role IN ('client', 'courier')),
                       created_at TIMESTAMP NOT NULL DEFAULT now()
);

-- курьеры наследуются от users (1:1)
CREATE TABLE couriers (
                          user_id BIGINT PRIMARY KEY REFERENCES users(id) ON DELETE CASCADE,
                          is_available BOOLEAN NOT NULL DEFAULT true,
                          location GEOMETRY(Point, 4326),
                          updated_at TIMESTAMP NOT NULL DEFAULT now()
);

-- статусы заказа
CREATE TABLE order_status (
                              id SMALLSERIAL PRIMARY KEY,
                              code TEXT UNIQUE NOT NULL,
                              description TEXT
);

INSERT INTO order_status (code, description) VALUES
                                                 ('new', 'Создан'),
                                                 ('assigned', 'Назначен курьер'),
                                                 ('delivered', 'Доставлен'),
                                                 ('cancelled', 'Отменен');

-- заказы
CREATE TABLE orders (
                        id BIGSERIAL PRIMARY KEY,
                        client_id BIGINT NOT NULL REFERENCES users(id) ON DELETE CASCADE,
                        courier_id BIGINT REFERENCES couriers(user_id) ON DELETE SET NULL,
                        status_id SMALLINT NOT NULL REFERENCES order_status(id),
                        pickup_location GEOMETRY(Point, 4326) NOT NULL,
                        delivery_location GEOMETRY(Point, 4326) NOT NULL,
                        created_at TIMESTAMP NOT NULL DEFAULT now(),
                        assigned_at TIMESTAMP,
                        delivered_at TIMESTAMP
);

-- индексы
CREATE INDEX idx_couriers_location ON couriers USING GIST (location);
CREATE INDEX idx_orders_pickup_location ON orders USING GIST (pickup_location);
CREATE INDEX idx_orders_delivery_location ON orders USING GIST (delivery_location);

INSERT INTO users (name, phone, role) VALUES
                                          ('Иван Петров', '+79990001122', 'client'),
                                          ('Мария Иванова', '+79990002233', 'client'),
                                          ('Алексей Смирнов', '+79990003344', 'client'),
                                          ('Ольга Соколова', '+79990004455', 'client'),
                                          ('Дмитрий Кузнецов', '+79990005566', 'client');

-- 10 курьеров
WITH ins AS (
INSERT INTO users (name, phone, role) VALUES
    ('Курьер 1', '+7999010001', 'courier'),
    ('Курьер 2', '+7999010002', 'courier'),
    ('Курьер 3', '+7999010003', 'courier'),
    ('Курьер 4', '+7999010004', 'courier'),
    ('Курьер 5', '+7999010005', 'courier'),
    ('Курьер 6', '+7999010006', 'courier'),
    ('Курьер 7', '+7999010007', 'courier'),
    ('Курьер 8', '+7999010008', 'courier'),
    ('Курьер 9', '+7999010009', 'courier'),
    ('Курьер 10', '+7999010010', 'courier')
    RETURNING id, name
    )
INSERT INTO couriers (user_id, is_available, location)
SELECT id, true, ST_SetSRID(ST_MakePoint(30.2 + random()*0.2, 59.9 + random()*0.2), 4326)
FROM ins;

-- 20 заказов (10 доставлены, 10 отменены)
INSERT INTO orders (client_id, courier_id, status_id, pickup_location, delivery_location, created_at, assigned_at, delivered_at)
SELECT
    (SELECT id FROM users WHERE role = 'client' ORDER BY random() LIMIT 1),  -- случайный клиент
    (SELECT user_id FROM couriers ORDER BY random() LIMIT 1),                -- случайный курьер
    3, -- delivered
    ST_SetSRID(ST_MakePoint(30.25 + random()*0.1, 59.93 + random()*0.1), 4326),
    ST_SetSRID(ST_MakePoint(30.35 + random()*0.1, 59.95 + random()*0.1), 4326),
    now() - (random() * interval '10 days'),
    now() - (random() * interval '5 days'),
    now() - (random() * interval '1 days')
FROM generate_series(1, 10);

INSERT INTO orders (client_id, courier_id, status_id, pickup_location, delivery_location, created_at, assigned_at, delivered_at)
SELECT
    (SELECT id FROM users WHERE role = 'client' ORDER BY random() LIMIT 1), 
    (SELECT user_id FROM couriers ORDER BY random() LIMIT 1), 
    4, -- cancelled
    ST_SetSRID(ST_MakePoint(30.20 + random()*0.15, 59.92 + random()*0.15), 4326),
    ST_SetSRID(ST_MakePoint(30.40 + random()*0.15, 59.96 + random()*0.15), 4326),
    now() - (random() * interval '10 days'),
    now() - (random() * interval '5 days'),
    NULL
FROM generate_series(1, 10);


