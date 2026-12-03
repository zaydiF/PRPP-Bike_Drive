PRAGMA foreign_keys = ON;

CREATE TABLE product_type (
    product_type_id INTEGER PRIMARY KEY CHECK (product_type_id BETWEEN 1 AND 2147483647),
    name TEXT NOT NULL UNIQUE CHECK (length(trim(name)) > 0),
    coefficient REAL NOT NULL CHECK (
        typeof(coefficient) IN ('integer', 'real')
        AND coefficient > 0 AND coefficient <= 7.92281625142643e28
    )
);

CREATE TABLE material_type (
    material_type_id INTEGER PRIMARY KEY CHECK (material_type_id BETWEEN 1 AND 2147483647),
    name TEXT NOT NULL UNIQUE CHECK (length(trim(name)) > 0),
    loss_fraction REAL NOT NULL CHECK (
        typeof(loss_fraction) IN ('integer', 'real')
        AND loss_fraction BETWEEN 0 AND 1
    )
);

CREATE TABLE workshop (
    workshop_id INTEGER PRIMARY KEY CHECK (workshop_id > 0),
    name TEXT NOT NULL UNIQUE CHECK (length(trim(name)) > 0),
    category TEXT NOT NULL CHECK (length(trim(category)) > 0),
    worker_count INTEGER NOT NULL CHECK (typeof(worker_count) = 'integer' AND worker_count > 0)
);

CREATE TABLE product (
    product_id INTEGER PRIMARY KEY CHECK (product_id > 0),
    article TEXT NOT NULL CHECK (length(trim(article)) > 0),
    product_type_id INTEGER NOT NULL REFERENCES product_type (product_type_id),
    name TEXT NOT NULL CHECK (length(trim(name)) > 0),
    partner_price_cents INTEGER NOT NULL CHECK (
        typeof(partner_price_cents) = 'integer' AND partner_price_cents >= 0
    ),
    material_type_id INTEGER NOT NULL REFERENCES material_type (material_type_id)
);

CREATE TABLE product_workshop (
    product_id INTEGER NOT NULL REFERENCES product (product_id),
    workshop_id INTEGER NOT NULL REFERENCES workshop (workshop_id),
    duration_minutes INTEGER NOT NULL CHECK (
        typeof(duration_minutes) = 'integer' AND duration_minutes >= 0
    ),
    PRIMARY KEY (product_id, workshop_id)
);

CREATE INDEX product_type_reference ON product (product_type_id);
CREATE INDEX product_material_reference ON product (material_type_id);
CREATE INDEX product_workshop_workshop_reference ON product_workshop (workshop_id);

CREATE VIEW product_catalog AS
SELECT p.product_id, p.article, p.product_type_id, t.name AS type_name,
       p.name, p.partner_price_cents, p.material_type_id, m.name AS material_name,
       COALESCE((SELECT SUM(pw.duration_minutes) FROM product_workshop AS pw
                 WHERE pw.product_id = p.product_id), 0) AS total_minutes
FROM product AS p
JOIN product_type AS t ON t.product_type_id = p.product_type_id
JOIN material_type AS m ON m.material_type_id = p.material_type_id;

PRAGMA application_id = 1129270605;
PRAGMA user_version = 1;
