-- Habbo's Custom Context Menu furni: the Context Menu Item add-on and the User Clicks Context Menu trigger.
-- The rows get Habbo's sprite ids and furnidata. A row on another classname that already has the sprite id keeps it.
-- The boxes are sold like on habbo.com: first on the New Additions page of both catalogues, with Habbo's offer ids and prices.
-- The trigger is also sold last on the Wired Triggers page. The add-on is not on the Wired Add-Ons page.
-- The old offers that sold only these boxes are removed. An offer id that another offer took is skipped.
-- Settings saved in the old layout (any editor code other than Habbo's) are removed, so the box opens with Habbo's defaults: the
-- old 20 ints and 6 variables have no place in Habbo's 50 ints and 12 variables, and an old trigger menu type of 0 now means the
-- furni menu.
-- Idempotent: reruns end in the same state.

START TRANSACTION;

CREATE TEMPORARY TABLE context_menu_195 (
    item_name VARCHAR(70) NOT NULL PRIMARY KEY,
    sprite_id INT NOT NULL,
    name VARCHAR(56) NOT NULL,
    interaction VARCHAR(25) NOT NULL,
    custom_params VARCHAR(16) NOT NULL,
    height DOUBLE NOT NULL,
    offer_id INT NOT NULL,
    cost_credits INT UNSIGNED NOT NULL,
    position INT NOT NULL,
    extra_page VARCHAR(50) NULL,
    furniture_id INT UNSIGNED NULL,
    offer_ok TINYINT NOT NULL DEFAULT 0
) ENGINE=MEMORY;
INSERT INTO context_menu_195 (item_name, sprite_id, name, interaction, custom_params, height, offer_id, cost_credits, position, extra_page) VALUES
    ('wf_xtra_context_menu_item', 19694, 'WIRED Global Add-on: Context Menu Item', 'wired_addon', '2004', 0.74, 35672, 8, 0, NULL),
    ('wf_trg_click_context_menu', 19685, 'WIRED Trigger: User clicks context menu', 'wired_trigger', '35', 0.65, 35663, 7, 1, 'wired_triggers');

-- 1. Furniture

INSERT INTO furniture (item_name, public_name, type, width, length, stack_height, can_stack, can_sit, is_walkable, sprite_id,
    allow_recycle, allow_trade, allow_marketplace_sell, allow_gift, allow_inventory_stack, interaction_type, interaction_modes_count,
    vending_ids, height_adjustable, is_rare, has_furnidata, part_colors, revision, category, default_dir, xdim, ydim, name, description,
    ad_url, excluded_dynamic, custom_params, special_type, can_stand_on, can_sit_on, can_lay_on, can_put_stuff_on, height, furni_line,
    environment, rare, tradeable, recyclable)
SELECT c.item_name, c.name, 's', 1, 1, c.height, 1, 0, 1, c.sprite_id,
    1, 1, 1, 1, 1, c.interaction, 1,
    '0', '0', 0, 1, NULL, 76351, 'wired', 0, 1, 1, c.name, CONCAT(c.item_name, ' desc'),
    NULL, 0, c.custom_params, 1, 1, 0, 0, 1, c.height, 'wired',
    NULL, 0, 1, 1
FROM context_menu_195 c
WHERE NOT EXISTS (
    SELECT 1 FROM furniture f
    WHERE f.item_name = c.item_name OR f.furnidata_classname = c.item_name
       OR (f.type = 's' AND f.furnidata_sprite_id = c.sprite_id));

UPDATE furniture f
JOIN context_menu_195 c ON c.item_name = f.item_name
LEFT JOIN furniture other ON other.type = 's' AND other.furnidata_sprite_id = c.sprite_id AND other.item_name <> c.item_name
SET f.sprite_id = c.sprite_id, f.public_name = c.name, f.name = c.name, f.description = CONCAT(c.item_name, ' desc'),
    f.revision = 76351, f.custom_params = c.custom_params, f.stack_height = c.height, f.height = c.height,
    f.is_walkable = 1, f.can_stand_on = 1
WHERE f.type = 's' AND other.id IS NULL;

UPDATE context_menu_195 c SET c.furniture_id = (SELECT MIN(f.id) FROM furniture f WHERE f.type = 's' AND f.item_name = c.item_name);

UPDATE catalog_marketplace_offers o
JOIN furniture f ON f.id = o.item_id
JOIN context_menu_195 c ON c.item_name = f.item_name
SET o.sprite_id = f.sprite_id
WHERE f.type = 's';

DELETE w FROM wired_item_configurations w
JOIN context_menu_195 c ON c.item_name = w.box_name
WHERE NOT (JSON_UNQUOTE(JSON_EXTRACT(w.configuration, '$.NativeCode')) <=> c.custom_params);

-- 2. Offers

DELETE o FROM catalog_offers o
JOIN context_menu_195 c ON c.item_name = o.localization_key AND o.id <> c.offer_id
WHERE NOT EXISTS (
    SELECT 1 FROM catalog_offer_products op
    WHERE op.offer_id = o.id AND (op.product_type <> 'furni' OR NOT op.furniture_id <=> c.furniture_id));

INSERT INTO catalog_offers (id, localization_key, cost_credits, cost_points, points_type, club_level, bulk_purchase, enabled, preview_image)
SELECT c.offer_id, c.item_name, c.cost_credits, 0, 0, 0, 1, 1, ''
FROM context_menu_195 c
WHERE c.furniture_id IS NOT NULL
  AND EXISTS (SELECT 1 FROM catalog_pages p WHERE p.link IN ('wired_new', c.extra_page))
  AND NOT EXISTS (SELECT 1 FROM catalog_offers o WHERE o.id = c.offer_id);

-- An offer counts as ours when it has our key and sells nothing but our furni.
UPDATE context_menu_195 c
JOIN catalog_offers o ON o.id = c.offer_id AND o.localization_key = c.item_name
SET c.offer_ok = 1
WHERE c.furniture_id IS NOT NULL
  AND NOT EXISTS (
      SELECT 1 FROM catalog_offer_products op
      WHERE op.offer_id = c.offer_id AND (op.product_type <> 'furni' OR NOT op.furniture_id <=> c.furniture_id));

INSERT INTO catalog_offer_products (offer_id, position, product_type, furniture_id, amount, extra_param)
SELECT c.offer_id, 0, 'furni', c.furniture_id, 1, ''
FROM context_menu_195 c
WHERE c.offer_ok = 1 AND NOT EXISTS (SELECT 1 FROM catalog_offer_products op WHERE op.offer_id = c.offer_id);

-- 3. New Additions: the two offers go first.

SET @context_menu_offers_195 = (SELECT COUNT(*) FROM context_menu_195 WHERE offer_ok = 1);

CREATE TEMPORARY TABLE context_menu_pages_195 (page_id INT NOT NULL PRIMARY KEY) ENGINE=MEMORY;
INSERT INTO context_menu_pages_195 (page_id)
SELECT p.id FROM catalog_pages p
WHERE p.link = 'wired_new' AND @context_menu_offers_195 > 0
  AND NOT EXISTS (
      SELECT 1 FROM catalog_page_offers po JOIN context_menu_195 c ON c.offer_id = po.offer_id WHERE po.page_id = p.id);

UPDATE catalog_page_offers po
JOIN context_menu_pages_195 n ON n.page_id = po.page_id
SET po.position = po.position + 2;

INSERT INTO catalog_page_offers (page_id, offer_id, position)
SELECT n.page_id, c.offer_id, c.position
FROM context_menu_pages_195 n
JOIN context_menu_195 c ON c.offer_ok = 1;

DROP TEMPORARY TABLE context_menu_pages_195;

-- 4. Wired Triggers: the trigger goes last.

INSERT INTO catalog_page_offers (page_id, offer_id, position)
SELECT p.id, c.offer_id, (SELECT COALESCE(MAX(po.position) + 1, 0) FROM catalog_page_offers po WHERE po.page_id = p.id)
FROM catalog_pages p
JOIN context_menu_195 c ON c.extra_page = p.link AND c.offer_ok = 1
WHERE NOT EXISTS (SELECT 1 FROM catalog_page_offers po WHERE po.page_id = p.id AND po.offer_id = c.offer_id);
DROP TEMPORARY TABLE context_menu_195;

COMMIT;
