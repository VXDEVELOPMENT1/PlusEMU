-- Habbo no longer sells these Silver Shop offers, and this hotel sold them for free because it has no silver.
-- They leave the Silver Shop and go to the Staff page of their furni line at price 0, like other furniture Habbo does not sell.
-- Only an offer that still has its key, costs nothing and sits on the Silver Shop is moved. Idempotent.

START TRANSACTION;

CREATE TEMPORARY TABLE silver_move_191 (
    offer_id INT NOT NULL PRIMARY KEY,
    offer_key VARCHAR(100) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL,
    rank_on_page INT NOT NULL,
    silver_page_id INT NULL,
    staff_page_id INT NULL
) ENGINE=MEMORY;
INSERT INTO silver_move_191 (offer_id, offer_key, rank_on_page) VALUES
    (34793, 'nft_h26_farmtruck', 0),
    (34993, 'clothing_nft26_nftwitchcape', 1),
    (34924, 'nft_h26_broomstickrack', 2);

UPDATE silver_move_191 m
JOIN catalog_offers o ON o.id = m.offer_id AND o.localization_key = m.offer_key AND o.cost_credits = 0 AND o.cost_points = 0
JOIN catalog_page_offers po ON po.offer_id = m.offer_id
JOIN catalog_pages p ON p.id = po.page_id AND p.link = 'silver_shop' AND p.catalog_mode = 'NORMAL'
SET m.silver_page_id = p.id;

UPDATE silver_move_191 m
JOIN catalog_pages staff ON staff.link = 'staff' AND staff.catalog_mode = 'NORMAL'
JOIN catalog_pages other ON other.parent_id = staff.id AND other.caption = 'Other'
JOIN catalog_pages line ON line.parent_id = other.id AND line.caption = 'Nft2026'
SET m.staff_page_id = line.id
WHERE m.silver_page_id IS NOT NULL;

INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT m.staff_page_id, m.offer_id,
       (SELECT COALESCE(MAX(po.position), -1) + 1 FROM catalog_page_offers po WHERE po.page_id = m.staff_page_id) + m.rank_on_page
FROM silver_move_191 m WHERE m.staff_page_id IS NOT NULL;

DELETE po FROM catalog_page_offers po
JOIN silver_move_191 m ON m.offer_id = po.offer_id AND m.silver_page_id = po.page_id;

DROP TEMPORARY TABLE silver_move_191;

COMMIT;
