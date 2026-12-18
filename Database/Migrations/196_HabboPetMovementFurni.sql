-- Habbo's pet movement furni: the Pet walks to Furni effect and the Pet Movement Disabler, with Habbo's furnidata.
-- A hotel that already has the classname, or a furnidata row on the same sprite id, keeps its own row.
-- Both are sold like on habbo.com: on the New Additions page of both catalogues, right after the two context menu offers,
-- with Habbo's offer ids and prices. An offer id that another offer took is skipped.
-- Idempotent: reruns end in the same state.

START TRANSACTION;

CREATE TEMPORARY TABLE pet_movement_196 (
    item_name VARCHAR(70) NOT NULL PRIMARY KEY,
    sprite_id INT NOT NULL,
    name VARCHAR(56) NOT NULL,
    interaction VARCHAR(25) NOT NULL,
    modes INT NOT NULL,
    custom_params VARCHAR(16) NULL,
    height DOUBLE NOT NULL,
    can_stack TINYINT NOT NULL,
    category VARCHAR(16) NOT NULL,
    furni_line VARCHAR(16) NOT NULL,
    offer_id INT NOT NULL,
    cost_credits INT UNSIGNED NOT NULL,
    position INT NOT NULL,
    furniture_id INT UNSIGNED NULL,
    offer_ok TINYINT NOT NULL DEFAULT 0
) ENGINE=MEMORY;
INSERT INTO pet_movement_196 (item_name, sprite_id, name, interaction, modes, custom_params, height, can_stack, category, furni_line, offer_id,
    cost_credits, position) VALUES
    ('wf_act_pet_move', 19673, 'WIRED Effect: Pet walks to Furni', 'wired_effect', 1, '77', 0.65, 1, 'wired', 'wired', 35651, 8, 2),
    ('conf_pet_movement_disable', 19654, 'Pet Movement Disabler', 'pet_movement_disable', 2, NULL, 2, 0, 'other', 'configuration', 35632, 5, 3);

-- 1. Furniture

INSERT INTO furniture (item_name, public_name, type, width, length, stack_height, can_stack, can_sit, is_walkable, sprite_id,
    allow_recycle, allow_trade, allow_marketplace_sell, allow_gift, allow_inventory_stack, interaction_type, interaction_modes_count,
    vending_ids, height_adjustable, is_rare, has_furnidata, part_colors, revision, category, default_dir, xdim, ydim, name, description,
    ad_url, excluded_dynamic, custom_params, special_type, can_stand_on, can_sit_on, can_lay_on, can_put_stuff_on, height, furni_line,
    environment, rare, tradeable, recyclable)
SELECT p.item_name, p.name, 's', 1, 1, p.height, p.can_stack, 0, 0, p.sprite_id,
    1, 1, 1, 1, 1, p.interaction, p.modes,
    '0', '0', 0, 1, NULL, 76351, p.category, 0, 1, 1, p.name, CONCAT(p.item_name, ' desc'),
    NULL, 0, p.custom_params, 1, 0, 0, 0, p.can_stack, p.height, p.furni_line,
    NULL, 0, 1, 1
FROM pet_movement_196 p
WHERE NOT EXISTS (
    SELECT 1 FROM furniture f
    WHERE f.item_name = p.item_name OR f.furnidata_classname = p.item_name
       OR (f.type = 's' AND f.furnidata_sprite_id = p.sprite_id))
ORDER BY p.position;

UPDATE pet_movement_196 p SET p.furniture_id = (SELECT MIN(f.id) FROM furniture f WHERE f.type = 's' AND f.item_name = p.item_name);

-- 2. Offers

INSERT INTO catalog_offers (id, localization_key, cost_credits, cost_points, points_type, club_level, bulk_purchase, enabled, preview_image)
SELECT p.offer_id, p.item_name, p.cost_credits, 0, 0, 0, 1, 1, ''
FROM pet_movement_196 p
WHERE p.furniture_id IS NOT NULL
  AND EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'wired_new')
  AND NOT EXISTS (SELECT 1 FROM catalog_offers o WHERE o.id = p.offer_id);

-- An offer counts as ours when it has our key and sells nothing but our furni.
UPDATE pet_movement_196 p
JOIN catalog_offers o ON o.id = p.offer_id AND o.localization_key = p.item_name
SET p.offer_ok = 1
WHERE p.furniture_id IS NOT NULL
  AND NOT EXISTS (
      SELECT 1 FROM catalog_offer_products op
      WHERE op.offer_id = p.offer_id AND (op.product_type <> 'furni' OR NOT op.furniture_id <=> p.furniture_id));

INSERT INTO catalog_offer_products (offer_id, position, product_type, furniture_id, amount, extra_param)
SELECT p.offer_id, 0, 'furni', p.furniture_id, 1, ''
FROM pet_movement_196 p
WHERE p.offer_ok = 1 AND NOT EXISTS (SELECT 1 FROM catalog_offer_products op WHERE op.offer_id = p.offer_id);

-- 3. New Additions: the two offers go third and fourth.

SET @pet_movement_offers_196 = (SELECT COUNT(*) FROM pet_movement_196 WHERE offer_ok = 1);

CREATE TEMPORARY TABLE pet_movement_pages_196 (page_id INT NOT NULL PRIMARY KEY) ENGINE=MEMORY;
INSERT INTO pet_movement_pages_196 (page_id)
SELECT c.id FROM catalog_pages c
WHERE c.link = 'wired_new' AND @pet_movement_offers_196 > 0
  AND NOT EXISTS (
      SELECT 1 FROM catalog_page_offers po JOIN pet_movement_196 p ON p.offer_id = po.offer_id WHERE po.page_id = c.id);

UPDATE catalog_page_offers po
JOIN pet_movement_pages_196 n ON n.page_id = po.page_id
SET po.position = po.position + 2
WHERE po.position >= 2;

INSERT INTO catalog_page_offers (page_id, offer_id, position)
SELECT n.page_id, p.offer_id, p.position
FROM pet_movement_pages_196 n
JOIN pet_movement_196 p ON p.offer_ok = 1;

DROP TEMPORARY TABLE pet_movement_pages_196;
DROP TEMPORARY TABLE pet_movement_196;

COMMIT;
