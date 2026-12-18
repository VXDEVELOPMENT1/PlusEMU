-- Habbo's Wired UI furni: two triggers, two conditions, two effects and five UI furni. Furnidata as on habbo.com.
-- Habbo sells no cutscene furni, so it gets no offer.
-- A hotel that already has the classname, or a furnidata row on the same sprite id, keeps its own row.
-- Each catalogue with a Wired Chests page gets a Wired UI page right after it, with Habbo's offers in Habbo's order.
-- A new offer gets Habbo's offer id, key and price. An offer id that another offer took is skipped.
-- A hotel without a Wired Chests page gets the furniture only. Idempotent: reruns end in the same state.

START TRANSACTION;

CREATE TEMPORARY TABLE wired_ui_193 (
    item_name VARCHAR(70) NOT NULL PRIMARY KEY,
    sprite_id INT NOT NULL,
    name VARCHAR(56) NOT NULL,
    interaction VARCHAR(25) NOT NULL,
    custom_params VARCHAR(16) NULL,
    can_stand_on TINYINT NOT NULL,
    height DOUBLE NOT NULL,
    offer_id INT NULL,
    cost_credits INT UNSIGNED NOT NULL,
    position INT NOT NULL,
    furniture_id INT UNSIGNED NULL,
    offer_ok TINYINT NOT NULL DEFAULT 0
) ENGINE=MEMORY;
INSERT INTO wired_ui_193 (item_name, sprite_id, name, interaction, custom_params, can_stand_on, height, offer_id, cost_credits, position) VALUES
    ('wf_trg_ui_input', 19688, 'WIRED Trigger: UI Input received', 'wired_trigger', '33', 1, 0.65, 35666, 4, 0),
    ('wf_trg_ui_closed', 19687, 'WIRED Trigger: UI Closed', 'wired_trigger', '32', 1, 0.65, 35665, 4, 1),
    ('wf_cnd_ui_is_open', 19681, 'WIRED Condition: UI is open', 'wired_condition', '47', 1, 0.65, 35659, 4, 2),
    ('wf_cnd_ui_not_open', 19682, 'WIRED Negative Condition: UI Is Not Open', 'wired_condition', '50', 1, 0.65, 35660, 4, 3),
    ('wf_act_open_ui', 19672, 'WIRED Effect: Open UI', 'wired_effect', '67', 1, 0.65, 35650, 6, 4),
    ('wf_act_close_ui', 19667, 'WIRED Effect: Close UI', 'wired_effect', '68', 1, 0.65, 35645, 6, 5),
    ('wf_ui_notification', 19692, 'WIRED UI: Notification', 'wired_ui', NULL, 0, 0.25, 35670, 4, 6),
    ('wf_ui_warning', 19693, 'WIRED UI: Warning', 'wired_ui', NULL, 0, 0.25, 35671, 4, 7),
    ('wf_ui_confirmation', 19689, 'WIRED UI: Confirmation', 'wired_ui', NULL, 0, 0.25, 35667, 4, 8),
    ('wf_ui_keyboard', 19691, 'WIRED UI: Keyboard', 'wired_ui', NULL, 0, 0.25, 35669, 8, 9),
    ('wf_ui_cutscene_options', 19690, 'WIRED UI: Cutscene Options', 'wired_ui', NULL, 0, 0.25, NULL, 0, 10);

-- 1. Furniture

INSERT INTO furniture (item_name, public_name, type, width, length, stack_height, can_stack, can_sit, is_walkable, sprite_id,
    allow_recycle, allow_trade, allow_marketplace_sell, allow_gift, allow_inventory_stack, interaction_type, interaction_modes_count,
    vending_ids, height_adjustable, is_rare, has_furnidata, part_colors, revision, category, default_dir, xdim, ydim, name, description,
    ad_url, excluded_dynamic, custom_params, special_type, can_stand_on, can_sit_on, can_lay_on, can_put_stuff_on, height, furni_line,
    environment, rare, tradeable, recyclable)
SELECT w.item_name, w.name, 's', 1, 1, w.height, 1, 0, w.can_stand_on, w.sprite_id,
    1, 1, 1, 1, 1, w.interaction, 1,
    '0', '0', 0, 1, NULL, 76351, 'wired', 0, 1, 1, w.name, CONCAT(w.item_name, ' desc'),
    NULL, 0, w.custom_params, 1, w.can_stand_on, 0, 0, 1, w.height, 'wired',
    NULL, 0, 1, 1
FROM wired_ui_193 w
WHERE NOT EXISTS (
    SELECT 1 FROM furniture f
    WHERE f.item_name = w.item_name OR f.furnidata_classname = w.item_name
       OR (f.type = 's' AND f.furnidata_sprite_id = w.sprite_id))
ORDER BY w.offer_id IS NULL, w.sprite_id;

UPDATE wired_ui_193 w SET w.furniture_id = (SELECT MIN(f.id) FROM furniture f WHERE f.type = 's' AND f.item_name = w.item_name);

-- 2. Pages

UPDATE catalog_pages c
JOIN catalog_pages ch ON ch.link = 'wired_chests_parent' AND ch.catalog_mode = c.catalog_mode AND ch.parent_id = c.parent_id
SET c.position = c.position + 1
WHERE c.position > ch.position
  AND NOT EXISTS (SELECT 1 FROM catalog_pages u WHERE u.link = 'wired_ui' AND u.catalog_mode = c.catalog_mode);

INSERT INTO catalog_pages (parent_id, caption, icon, position, link, layout, catalog_mode, visible, enabled, required_club_level)
SELECT ch.parent_id, 'Wired UI', 376, ch.position + 1, 'wired_ui', 'default_3x3', ch.catalog_mode, 1, 1, 0
FROM catalog_pages ch
WHERE ch.link = 'wired_chests_parent'
  AND NOT EXISTS (SELECT 1 FROM catalog_pages u WHERE u.link = 'wired_ui' AND u.catalog_mode = ch.catalog_mode);

INSERT IGNORE INTO catalog_page_images (page_id, slot, image)
SELECT u.id, v.slot, v.image FROM catalog_pages u
JOIN (SELECT 0 AS slot, 'catalog_wired_header1' AS image UNION ALL SELECT 1, 'catalog_teaser_new' UNION ALL SELECT 2, '') v
WHERE u.link = 'wired_ui';

INSERT IGNORE INTO catalog_page_texts (page_id, slot, text)
SELECT u.id, v.slot, '' FROM catalog_pages u
JOIN (SELECT 0 AS slot UNION ALL SELECT 1 UNION ALL SELECT 2) v
WHERE u.link = 'wired_ui';

-- 3. Offers

INSERT INTO catalog_offers (id, localization_key, cost_credits, cost_points, points_type, club_level, bulk_purchase, enabled, preview_image)
SELECT w.offer_id, w.item_name, w.cost_credits, 0, 0, 0, 1, 1, ''
FROM wired_ui_193 w
WHERE w.furniture_id IS NOT NULL AND w.offer_id IS NOT NULL
  AND EXISTS (SELECT 1 FROM catalog_pages u WHERE u.link = 'wired_ui')
  AND NOT EXISTS (SELECT 1 FROM catalog_offers o WHERE o.id = w.offer_id);

-- An offer counts as ours when it has our key and sells nothing but our furni.
UPDATE wired_ui_193 w
JOIN catalog_offers o ON o.id = w.offer_id AND o.localization_key = w.item_name
SET w.offer_ok = 1
WHERE w.furniture_id IS NOT NULL
  AND NOT EXISTS (
      SELECT 1 FROM catalog_offer_products op
      WHERE op.offer_id = w.offer_id AND (op.product_type <> 'furni' OR NOT op.furniture_id <=> w.furniture_id));

INSERT INTO catalog_offer_products (offer_id, position, product_type, furniture_id, amount, extra_param)
SELECT w.offer_id, 0, 'furni', w.furniture_id, 1, ''
FROM wired_ui_193 w
WHERE w.offer_ok = 1 AND NOT EXISTS (SELECT 1 FROM catalog_offer_products op WHERE op.offer_id = w.offer_id);

INSERT INTO catalog_page_offers (page_id, offer_id, position)
SELECT u.id, w.offer_id, w.position
FROM wired_ui_193 w
JOIN catalog_pages u ON u.link = 'wired_ui'
WHERE w.offer_ok = 1 AND NOT EXISTS (SELECT 1 FROM catalog_page_offers po WHERE po.page_id = u.id AND po.offer_id = w.offer_id);

DROP TEMPORARY TABLE wired_ui_193;

COMMIT;
