-- Habbo's cinematic wired furni, Play Trax Sound, Trax packs 80 and 81 and the Camera Disabler, with Habbo's
-- furnidata, offer ids, prices and places in both catalogues.
-- A hotel that already has the classname, or a furnidata row on the same sprite id, keeps its own row.
-- Each catalogue gets a Cinematic Wired page right after Wired UI, or last in the Wired section when it has no Wired UI page.
-- New Additions, Wired Effects, Extras and Configuration Items get the offers Habbo lists there. The Trax packs are not sold to Builders Club.
-- An offer goes after the same offer as on Habbo, or last when the page does not have that offer. Offers already on a page stay in
-- their order. A page the hotel does not have is skipped, and so is an offer id that another offer took.
-- The older Wired UI and pet offers get their new places only when the hotel has them.
-- Idempotent: reruns end in the same state.

START TRANSACTION;

-- 1. Furniture

CREATE TEMPORARY TABLE cinematic_204 (
    item_name VARCHAR(70) NOT NULL PRIMARY KEY,
    sprite_id INT NOT NULL,
    name VARCHAR(56) NOT NULL,
    description VARCHAR(120) NOT NULL,
    interaction VARCHAR(25) NOT NULL,
    custom_params VARCHAR(16) NOT NULL,
    special_type INT NOT NULL,
    can_stand_on TINYINT NOT NULL,
    height DOUBLE NOT NULL,
    category VARCHAR(16) NOT NULL,
    furni_line VARCHAR(16) NOT NULL
) ENGINE=MEMORY;
INSERT INTO cinematic_204 (item_name, sprite_id, name, description, interaction, custom_params, special_type, can_stand_on, height, category,
    furni_line) VALUES
    ('sound_set_80', 19655, 'Video Game Sounds, Vol. 1', '', 'default', '80', 7, 0, 0.2, 'music', 'traxpax'),
    ('sound_set_81', 19656, 'Video Game Sounds, Vol. 2', '', 'default', '81', 7, 0, 0.2, 'music', 'traxpax'),
    ('wf_act_cine_camera_fx', 19657, 'WIRED Effect: Camera FX', 'wf_act_cine_camera_fx desc', 'wired_effect', '75', 1, 1, 0.65, 'wired', 'wired'),
    ('wf_act_cine_camera_shake', 19658, 'WIRED Effect: Camera Shake', 'wf_act_cine_camera_shake desc', 'wired_effect', '71', 1, 1, 0.65, 'wired', 'wired'),
    ('wf_act_cine_close_speech', 19659, 'WIRED Effect: Close Cinematic Speech', 'wf_act_cine_close_speech desc', 'wired_effect', '86', 1, 1, 0.65, 'wired', 'wired'),
    ('wf_act_cine_control_camera', 19660, 'WIRED Effect: Control User Camera', 'wf_act_cine_control_camera desc', 'wired_effect', '76', 1, 1, 0.65, 'wired', 'wired'),
    ('wf_act_cine_darkness', 19661, 'WIRED Effect: Darkness & Spotlight', 'wf_act_cine_darkness desc', 'wired_effect', '79', 1, 1, 0.65, 'wired', 'wired'),
    ('wf_act_cine_follow_object', 19662, 'WIRED Effect: Camera Follows Object', 'wf_act_cine_follow_object desc', 'wired_effect', '73', 1, 1, 0.65, 'wired', 'wired'),
    ('wf_act_cine_move_camera', 19663, 'WIRED Effect: Move Camera to Location', 'wf_act_cine_move_camera desc', 'wired_effect', '72', 1, 1, 0.65, 'wired', 'wired'),
    ('wf_act_cine_speech', 19664, 'WIRED Effect: Cinematic Speech', 'wf_act_cine_speech desc', 'wired_effect', '80', 1, 1, 0.65, 'wired', 'wired'),
    ('wf_act_cine_stop_camera', 19665, 'WIRED Effect: Stop Camera Control', 'wf_act_cine_stop_camera desc', 'wired_effect', '70', 1, 1, 0.65, 'wired', 'wired'),
    ('wf_act_cine_zoom_camera', 19666, 'WIRED Effect: Zoom Camera', 'wf_act_cine_zoom_camera desc', 'wired_effect', '74', 1, 1, 0.65, 'wired', 'wired'),
    ('wf_act_play_trax_sound', 19674, 'WIRED Effect: Play Trax Sound', 'wf_act_play_trax_sound desc', 'wired_effect', '85', 1, 1, 0.65, 'wired', 'wired'),
    ('wf_act_user_walk_to_furni', 19677, 'WIRED Effect: User walks to Furni', 'wf_act_user_walk_to_furni desc', 'wired_effect', '78', 1, 0, 0.65, 'wired', 'wired'),
    ('wf_cnd_cine_camera_controlled', 19678, 'WIRED Condition: Camera is Controlled', 'wf_cnd_cine_camera_controlled desc', 'wired_condition', '48', 1, 1, 0.65, 'wired', 'wired'),
    ('wf_cnd_cine_no_camera_control', 19679, 'WIRED Negative Condition: Camera Is Not Controlled', 'wf_cnd_cine_no_camera_control desc', 'wired_condition', '51', 1, 1, 0.65, 'wired', 'wired'),
    ('wf_trg_cine_skip_camera', 19684, 'WIRED Trigger: User Skips Camera Control', 'wf_trg_cine_skip_camera desc', 'wired_trigger', '34', 1, 1, 0.65, 'wired', 'wired');

INSERT INTO furniture (item_name, public_name, type, width, length, stack_height, can_stack, can_sit, is_walkable, sprite_id,
    allow_recycle, allow_trade, allow_marketplace_sell, allow_gift, allow_inventory_stack, interaction_type, interaction_modes_count,
    vending_ids, height_adjustable, is_rare, has_furnidata, part_colors, revision, category, default_dir, xdim, ydim, name, description,
    ad_url, excluded_dynamic, custom_params, special_type, can_stand_on, can_sit_on, can_lay_on, can_put_stuff_on, height, furni_line,
    environment, rare, tradeable, recyclable)
SELECT c.item_name, c.name, 's', 1, 1, c.height, 1, 0, c.can_stand_on, c.sprite_id,
    1, 1, 1, 1, 1, c.interaction, 1,
    '0', '0', 0, 1, NULL, 76351, c.category, 0, 1, 1, c.name, c.description,
    NULL, 0, c.custom_params, c.special_type, c.can_stand_on, 0, 0, 1, c.height, c.furni_line,
    NULL, 0, 1, 1
FROM cinematic_204 c
WHERE NOT EXISTS (
    SELECT 1 FROM furniture f
    WHERE f.item_name = c.item_name OR f.furnidata_classname = c.item_name
       OR (f.type = 's' AND f.furnidata_sprite_id = c.sprite_id))
ORDER BY c.sprite_id;

INSERT INTO furniture (item_name, public_name, type, width, length, stack_height, can_stack, can_sit, is_walkable, sprite_id,
    allow_recycle, allow_trade, allow_marketplace_sell, allow_gift, allow_inventory_stack, interaction_type, interaction_modes_count,
    vending_ids, height_adjustable, is_rare, has_furnidata, part_colors, revision, category, default_dir, xdim, ydim, name, description,
    ad_url, excluded_dynamic, custom_params, special_type, can_stand_on, can_sit_on, can_lay_on, can_put_stuff_on, height, furni_line,
    environment, rare, tradeable, recyclable)
SELECT 'conf_camera_disable', 'Camera Disabler', 's', 1, 1, 1, 0, 0, 0, 19653,
    1, 1, 1, 1, 1, 'camera_disable', 2,
    '0', '0', 0, 1, NULL, 76351, 'other', 0, 1, 1, 'Camera Disabler', 'conf_camera_disable desc',
    NULL, 0, NULL, 1, 0, 0, 0, 0, 1, 'configuration',
    NULL, 0, 1, 1
FROM DUAL
WHERE NOT EXISTS (
    SELECT 1 FROM furniture f
    WHERE f.item_name = 'conf_camera_disable' OR f.furnidata_classname = 'conf_camera_disable'
       OR (f.type = 's' AND f.furnidata_sprite_id = 19653));

DROP TEMPORARY TABLE cinematic_204;

-- 2. Cinematic Wired pages

CREATE TEMPORARY TABLE cinematic_pages_204 (
    catalog_mode VARCHAR(16) NOT NULL PRIMARY KEY,
    parent_id INT NULL,
    position INT NOT NULL
) ENGINE=MEMORY;
INSERT INTO cinematic_pages_204 (catalog_mode, parent_id, position)
SELECT u.catalog_mode, u.parent_id, u.position + 1 FROM catalog_pages u WHERE u.link = 'wired_ui';
INSERT IGNORE INTO cinematic_pages_204 (catalog_mode, parent_id, position)
SELECT w.catalog_mode, w.id, (SELECT COALESCE(MAX(c.position), -1) + 1 FROM catalog_pages c WHERE c.parent_id = w.id)
FROM catalog_pages w WHERE w.link = 'wired2';
DELETE n FROM cinematic_pages_204 n JOIN catalog_pages c ON c.link = 'wired_cine' AND c.catalog_mode = n.catalog_mode;

UPDATE catalog_pages c JOIN cinematic_pages_204 n ON n.catalog_mode = c.catalog_mode AND n.parent_id <=> c.parent_id
SET c.position = c.position + 1
WHERE c.position >= n.position;

INSERT INTO catalog_pages (parent_id, caption, icon, position, link, layout, catalog_mode, visible, enabled, required_club_level)
SELECT n.parent_id, 'Cinematic Wired', 375, n.position, 'wired_cine', 'default_3x3', n.catalog_mode, 1, 1, 0
FROM cinematic_pages_204 n ORDER BY n.catalog_mode DESC;

INSERT IGNORE INTO catalog_page_images (page_id, slot, image)
SELECT c.id, v.slot, v.image FROM cinematic_pages_204 n
JOIN catalog_pages c ON c.link = 'wired_cine' AND c.catalog_mode = n.catalog_mode
JOIN (SELECT 0 AS slot, 'catalog_wired_header1' AS image UNION ALL SELECT 1, 'catalog_teaser_new' UNION ALL SELECT 2, '') v;

INSERT IGNORE INTO catalog_page_texts (page_id, slot, text)
SELECT c.id, v.slot, '' FROM cinematic_pages_204 n
JOIN catalog_pages c ON c.link = 'wired_cine' AND c.catalog_mode = n.catalog_mode
JOIN (SELECT 0 AS slot UNION ALL SELECT 1 UNION ALL SELECT 2) v;

DROP TEMPORARY TABLE cinematic_pages_204;

-- 3. Places. after_offer: NULL is first on the page, 0 is last.

CREATE TEMPORARY TABLE cinematic_links_204 (
    seq INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    page_link VARCHAR(128) NOT NULL,
    offer_id INT NOT NULL,
    after_offer INT NULL
) ENGINE=MEMORY;
INSERT INTO cinematic_links_204 (page_link, offer_id, after_offer) VALUES
    ('wired_cine', 35638, NULL), ('wired_cine', 35643, NULL), ('wired_cine', 35641, NULL), ('wired_cine', 35640, NULL),
    ('wired_cine', 35644, NULL), ('wired_cine', 35639, NULL), ('wired_cine', 35635, NULL), ('wired_cine', 35636, NULL),
    ('wired_cine', 35642, NULL), ('wired_cine', 35637, NULL), ('wired_cine', 35656, NULL), ('wired_cine', 35657, NULL),
    ('wired_cine', 35662, NULL), ('wired_cine', 35668, NULL), ('wired_cine', 35655, NULL), ('wired_new', 35652, NULL),
    ('wired_new', 35633, NULL), ('wired_new', 35634, NULL), ('wired_new', 35638, NULL), ('wired_new', 35643, NULL),
    ('wired_new', 35641, NULL), ('wired_new', 35640, NULL), ('wired_new', 35644, NULL), ('wired_new', 35639, NULL),
    ('wired_new', 35635, NULL), ('wired_new', 35636, NULL), ('wired_new', 35642, NULL), ('wired_new', 35637, NULL),
    ('wired_new', 35656, NULL), ('wired_new', 35657, NULL), ('wired_new', 35662, NULL), ('wired_new', 35668, NULL),
    ('wired_new', 35655, NULL), ('wired_new', 35631, NULL), ('wired_new', 35669, NULL), ('wired_new', 35666, 35632),
    ('wired_new', 35665, 35632), ('wired_new', 35659, 35632), ('wired_new', 35660, 35632), ('wired_new', 35650, 35632),
    ('wired_new', 35645, 35632), ('wired_new', 35670, 35632), ('wired_new', 35671, 35632), ('wired_new', 35667, 35632),
    ('wired_effects', 35652, 9116), ('wired_effects', 35655, 28197), ('wired_effects', 35651, 28197), ('configitems', 35632, 35246),
    ('configitems', 35631, 0), ('wired_extras', 35633, 35253), ('wired_extras', 35634, 35253);

CREATE TEMPORARY TABLE cinematic_places_204 (
    page_id INT NOT NULL,
    offer_id INT NOT NULL,
    seq INT NOT NULL,
    after_position INT NOT NULL,
    PRIMARY KEY (page_id, offer_id)
) ENGINE=MEMORY;
INSERT INTO cinematic_places_204 (page_id, offer_id, seq, after_position)
SELECT p.id, l.offer_id, l.seq, CASE WHEN l.after_offer IS NULL THEN -1 ELSE COALESCE(
    (SELECT a.position FROM catalog_page_offers a WHERE a.page_id = p.id AND a.offer_id = l.after_offer),
    (SELECT MAX(m.position) FROM catalog_page_offers m WHERE m.page_id = p.id), -1) END
FROM cinematic_links_204 l
JOIN catalog_pages p ON p.link = l.page_link
WHERE (p.catalog_mode = 'NORMAL' OR l.offer_id NOT IN (35633, 35634))
  AND NOT EXISTS (SELECT 1 FROM catalog_page_offers po WHERE po.page_id = p.id AND po.offer_id = l.offer_id);

DROP TEMPORARY TABLE cinematic_links_204;

-- 4. Offers

CREATE TEMPORARY TABLE cinematic_offers_204 (
    offer_id INT NOT NULL PRIMARY KEY,
    item_name VARCHAR(70) NOT NULL,
    localization_key VARCHAR(100) NOT NULL,
    cost_credits INT UNSIGNED NULL COMMENT 'NULL for an older offer, which is never added here',
    furniture_id INT UNSIGNED NULL
) ENGINE=MEMORY;
INSERT INTO cinematic_offers_204 (offer_id, item_name, localization_key, cost_credits) VALUES
    (35631, 'conf_camera_disable', 'conf_camera_disable', 7),
    (35633, 'sound_set_80', 'A0 sound_set_80', 5),
    (35634, 'sound_set_81', 'A0 sound_set_81', 5),
    (35635, 'wf_act_cine_camera_fx', 'wf_act_cine_camera_fx', 8),
    (35636, 'wf_act_cine_camera_shake', 'wf_act_cine_camera_shake', 7),
    (35637, 'wf_act_cine_close_speech', 'wf_act_cine_close_speech', 5),
    (35638, 'wf_act_cine_control_camera', 'wf_act_cine_control_camera', 8),
    (35639, 'wf_act_cine_darkness', 'wf_act_cine_darkness', 7),
    (35640, 'wf_act_cine_follow_object', 'wf_act_cine_follow_object', 7),
    (35641, 'wf_act_cine_move_camera', 'wf_act_cine_move_camera', 7),
    (35642, 'wf_act_cine_speech', 'wf_act_cine_speech', 6),
    (35643, 'wf_act_cine_stop_camera', 'wf_act_cine_stop_camera', 5),
    (35644, 'wf_act_cine_zoom_camera', 'wf_act_cine_zoom_camera', 7),
    (35652, 'wf_act_play_trax_sound', 'wf_act_play_trax_sound', 7),
    (35655, 'wf_act_user_walk_to_furni', 'wf_act_user_walk_to_furni', 8),
    (35656, 'wf_cnd_cine_camera_controlled', 'wf_cnd_cine_camera_controlled', 5),
    (35657, 'wf_cnd_cine_no_camera_control', 'wf_cnd_cine_no_camera_control', 5),
    (35662, 'wf_trg_cine_skip_camera', 'wf_trg_cine_skip_camera', 5),
    (35668, 'wf_ui_cutscene_options', 'wf_ui_cutscene_options', 6),
    (35632, 'conf_pet_movement_disable', 'conf_pet_movement_disable', NULL),
    (35645, 'wf_act_close_ui', 'wf_act_close_ui', NULL),
    (35650, 'wf_act_open_ui', 'wf_act_open_ui', NULL),
    (35651, 'wf_act_pet_move', 'wf_act_pet_move', NULL),
    (35659, 'wf_cnd_ui_is_open', 'wf_cnd_ui_is_open', NULL),
    (35660, 'wf_cnd_ui_not_open', 'wf_cnd_ui_not_open', NULL),
    (35665, 'wf_trg_ui_closed', 'wf_trg_ui_closed', NULL),
    (35666, 'wf_trg_ui_input', 'wf_trg_ui_input', NULL),
    (35667, 'wf_ui_confirmation', 'wf_ui_confirmation', NULL),
    (35669, 'wf_ui_keyboard', 'wf_ui_keyboard', NULL),
    (35670, 'wf_ui_notification', 'wf_ui_notification', NULL),
    (35671, 'wf_ui_warning', 'wf_ui_warning', NULL);

UPDATE cinematic_offers_204 c SET c.furniture_id = (SELECT MIN(f.id) FROM furniture f WHERE f.type = 's' AND f.item_name = c.item_name);

INSERT INTO catalog_offers (id, localization_key, cost_credits, cost_points, points_type, club_level, bulk_purchase, enabled, preview_image)
SELECT c.offer_id, c.localization_key, c.cost_credits, 0, 0, 0, 1, 1, ''
FROM cinematic_offers_204 c
WHERE c.furniture_id IS NOT NULL AND c.cost_credits IS NOT NULL
  AND EXISTS (SELECT 1 FROM cinematic_places_204 l WHERE l.offer_id = c.offer_id)
  AND NOT EXISTS (SELECT 1 FROM catalog_offers o WHERE o.id = c.offer_id);

INSERT INTO catalog_offer_products (offer_id, position, product_type, furniture_id, amount, extra_param)
SELECT c.offer_id, 0, 'furni', c.furniture_id, 1, ''
FROM cinematic_offers_204 c
JOIN catalog_offers o ON o.id = c.offer_id AND o.localization_key = c.localization_key
WHERE c.furniture_id IS NOT NULL AND NOT EXISTS (SELECT 1 FROM catalog_offer_products op WHERE op.offer_id = c.offer_id);

-- An offer counts as ours when it has our key and sells nothing but our furni.
DELETE l FROM cinematic_places_204 l
JOIN cinematic_offers_204 c ON c.offer_id = l.offer_id
LEFT JOIN catalog_offers o ON o.id = c.offer_id AND o.localization_key = c.localization_key
WHERE c.furniture_id IS NULL OR o.id IS NULL
   OR EXISTS (
       SELECT 1 FROM catalog_offer_products op
       WHERE op.offer_id = c.offer_id AND (op.product_type <> 'furni' OR NOT op.furniture_id <=> c.furniture_id));

DROP TEMPORARY TABLE cinematic_offers_204;

UPDATE catalog_page_offers po
JOIN (
    SELECT p.page_id, p.offer_id, COUNT(*) AS places FROM catalog_page_offers p
    JOIN cinematic_places_204 l ON l.page_id = p.page_id AND l.after_position < p.position
    GROUP BY p.page_id, p.offer_id) moved ON moved.page_id = po.page_id AND moved.offer_id = po.offer_id
SET po.position = po.position + moved.places;

INSERT INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, l.after_position + ROW_NUMBER() OVER (PARTITION BY l.page_id ORDER BY l.after_position, l.seq)
FROM cinematic_places_204 l;

DROP TEMPORARY TABLE cinematic_places_204;

COMMIT;
