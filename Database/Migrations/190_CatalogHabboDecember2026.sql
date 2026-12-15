-- Adds what Habbo sells and this hotel lacks, as Habbo lists it, in both catalogues.
-- - New pages and the offers on them, in Habbo's order. Pages Habbo hides (early access) sit under Staff and need the administrator permission.
-- - Offers Habbo lists on a page this hotel already has. A new offer gets Habbo's offer id, key and prices.
-- - A Habbo offer id this hotel already has is only linked to the page, when the key and the products match.
-- - Furniture with no public Habbo offer gets a price 0 offer on its furni line page under Staff > Other (the page is made when missing).
-- - This hotel has no silver, so an offer Habbo prices in silver costs the same number of diamonds.
-- Furniture is found by item name. Migration 189 adds the new furniture rows, so it must run first: an offer whose furniture
-- is missing is skipped, and so is every Staff offer for a missing row. Existing offers and pages are not changed.
-- Idempotent: reruns end in the same state.

START TRANSACTION;

INSERT IGNORE INTO badge_definitions (code, required_right) VALUES
    ('X2603', ''),
    ('X2606', '');

-- 1. Pages

-- NORMAL: NEW Theme Park Series
UPDATE catalog_pages c JOIN catalog_pages par ON par.id = c.parent_id AND par.link = '2020_hotnow' AND par.catalog_mode = 'NORMAL'
SET c.position = c.position + 1 WHERE NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'xmas26themepark' AND c.catalog_mode = 'NORMAL');
INSERT INTO catalog_pages (parent_id, caption, icon, position, link, layout, catalog_mode, visible, enabled, required_club_level)
SELECT par.id, 'NEW Theme Park Series', 168, 0, 'xmas26themepark', 'default_3x3', 'NORMAL', 1, 1, 0
FROM catalog_pages par WHERE par.link = '2020_hotnow' AND par.catalog_mode = 'NORMAL' AND NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'xmas26themepark' AND c.catalog_mode = 'NORMAL');
INSERT IGNORE INTO catalog_page_images (page_id, slot, image)
SELECT c.id, v.slot, v.image FROM catalog_pages c
JOIN (SELECT 0 AS slot, '' AS image UNION ALL SELECT 1 AS slot, 'spromo_themeparkseries_xmas26' AS image UNION ALL SELECT 2 AS slot, '' AS image) v
WHERE c.link = 'xmas26themepark' AND c.catalog_mode = 'NORMAL';
INSERT IGNORE INTO catalog_page_texts (page_id, slot, text)
SELECT c.id, v.slot, v.text FROM catalog_pages c
JOIN (SELECT 0 AS slot, 'If you buy all 4 items from the Shop and get their badges before 30/12, you will get a bonus Gigantic Gift Bow accessory to complete the set. Find them in the Shop throughout the month!' AS text UNION ALL SELECT 1 AS slot, '' AS text UNION ALL SELECT 2 AS slot, '' AS text) v
WHERE c.link = 'xmas26themepark' AND c.catalog_mode = 'NORMAL';
-- NORMAL: NEW Winter Theme Park Furni
UPDATE catalog_pages c JOIN catalog_pages par ON par.id = c.parent_id AND par.link = '2020_hotnow' AND par.catalog_mode = 'NORMAL'
JOIN catalog_pages sp ON sp.link = 'xmas26themepark' AND sp.catalog_mode = 'NORMAL' AND sp.parent_id = par.id
SET c.position = c.position + 1 WHERE c.position > sp.position AND NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'xmas26furni' AND c.catalog_mode = 'NORMAL');
INSERT INTO catalog_pages (parent_id, caption, icon, position, link, layout, catalog_mode, visible, enabled, required_club_level)
SELECT par.id, 'NEW Winter Theme Park Furni', 373, COALESCE((SELECT sp.position + 1 FROM catalog_pages sp WHERE sp.parent_id = par.id AND sp.link = 'xmas26themepark' AND sp.catalog_mode = 'NORMAL'), (SELECT COALESCE(MAX(c2.position), -1) + 1 FROM catalog_pages c2 WHERE c2.parent_id = par.id)), 'xmas26furni', 'default_3x3', 'NORMAL', 1, 1, 0
FROM catalog_pages par WHERE par.link = '2020_hotnow' AND par.catalog_mode = 'NORMAL' AND NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'xmas26furni' AND c.catalog_mode = 'NORMAL');
INSERT IGNORE INTO catalog_page_images (page_id, slot, image)
SELECT c.id, v.slot, v.image FROM catalog_pages c
JOIN (SELECT 0 AS slot, '' AS image UNION ALL SELECT 1 AS slot, 'spromo_NewFurni_xmas26' AS image UNION ALL SELECT 2 AS slot, '' AS image) v
WHERE c.link = 'xmas26furni' AND c.catalog_mode = 'NORMAL';
INSERT IGNORE INTO catalog_page_texts (page_id, slot, text)
SELECT c.id, v.slot, v.text FROM catalog_pages c
JOIN (SELECT 0 AS slot, 'Monorails, gingerbread, candy cane lanes. Build a winter theme park worth queueing for.' AS text UNION ALL SELECT 1 AS slot, '' AS text UNION ALL SELECT 2 AS slot, '' AS text) v
WHERE c.link = 'xmas26furni' AND c.catalog_mode = 'NORMAL';
-- NORMAL: NEW: Seasonal Currency Items!
UPDATE catalog_pages c JOIN catalog_pages par ON par.id = c.parent_id AND par.link = '2020_hotnow' AND par.catalog_mode = 'NORMAL'
JOIN catalog_pages sp ON sp.link = 'xmas26furni' AND sp.catalog_mode = 'NORMAL' AND sp.parent_id = par.id
SET c.position = c.position + 1 WHERE c.position > sp.position AND NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'xmas26sc' AND c.catalog_mode = 'NORMAL');
INSERT INTO catalog_pages (parent_id, caption, icon, position, link, layout, catalog_mode, visible, enabled, required_club_level)
SELECT par.id, 'NEW: Seasonal Currency Items!', 300, COALESCE((SELECT sp.position + 1 FROM catalog_pages sp WHERE sp.parent_id = par.id AND sp.link = 'xmas26furni' AND sp.catalog_mode = 'NORMAL'), (SELECT COALESCE(MAX(c2.position), -1) + 1 FROM catalog_pages c2 WHERE c2.parent_id = par.id)), 'xmas26sc', 'default_3x3', 'NORMAL', 1, 1, 0
FROM catalog_pages par WHERE par.link = '2020_hotnow' AND par.catalog_mode = 'NORMAL' AND NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'xmas26sc' AND c.catalog_mode = 'NORMAL');
INSERT IGNORE INTO catalog_page_images (page_id, slot, image)
SELECT c.id, v.slot, v.image FROM catalog_pages c
JOIN (SELECT 0 AS slot, '' AS image UNION ALL SELECT 1 AS slot, 'spromo_sc_snowflakes2026' AS image UNION ALL SELECT 2 AS slot, '' AS image) v
WHERE c.link = 'xmas26sc' AND c.catalog_mode = 'NORMAL';
INSERT IGNORE INTO catalog_page_texts (page_id, slot, text)
SELECT c.id, v.slot, v.text FROM catalog_pages c
JOIN (SELECT 0 AS slot, 'Snowflakes are falling and festive market pieces are ready for collecting! Note: you will need to convert all items into Relics and have all 4 in your MetaMask or Collector Wallet by XX/01 to get your bonus Festive Popcorn Cart from the Collectors Guild!' AS text UNION ALL SELECT 1 AS slot, '' AS text UNION ALL SELECT 2 AS slot, '' AS text) v
WHERE c.link = 'xmas26sc' AND c.catalog_mode = 'NORMAL';
-- NORMAL: Holiday Comeback
UPDATE catalog_pages c JOIN catalog_pages par ON par.id = c.parent_id AND par.link = '2020_hotnow' AND par.catalog_mode = 'NORMAL'
JOIN catalog_pages sp ON sp.link = 'xmas26sc' AND sp.catalog_mode = 'NORMAL' AND sp.parent_id = par.id
SET c.position = c.position + 1 WHERE c.position > sp.position AND NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'xmas16old' AND c.catalog_mode = 'NORMAL');
INSERT INTO catalog_pages (parent_id, caption, icon, position, link, layout, catalog_mode, visible, enabled, required_club_level)
SELECT par.id, 'Holiday Comeback', 90, COALESCE((SELECT sp.position + 1 FROM catalog_pages sp WHERE sp.parent_id = par.id AND sp.link = 'xmas26sc' AND sp.catalog_mode = 'NORMAL'), (SELECT COALESCE(MAX(c2.position), -1) + 1 FROM catalog_pages c2 WHERE c2.parent_id = par.id)), 'xmas16old', 'default_3x3', 'NORMAL', 1, 1, 0
FROM catalog_pages par WHERE par.link = '2020_hotnow' AND par.catalog_mode = 'NORMAL' AND NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'xmas16old' AND c.catalog_mode = 'NORMAL');
INSERT IGNORE INTO catalog_page_images (page_id, slot, image)
SELECT c.id, v.slot, v.image FROM catalog_pages c
JOIN (SELECT 0 AS slot, 'catalog_header_xmas2013' AS image UNION ALL SELECT 1 AS slot, 'xmas20_old' AS image UNION ALL SELECT 2 AS slot, '' AS image) v
WHERE c.link = 'xmas16old' AND c.catalog_mode = 'NORMAL';
INSERT IGNORE INTO catalog_page_texts (page_id, slot, text)
SELECT c.id, v.slot, v.text FROM catalog_pages c
JOIN (SELECT 0 AS slot, 'A blast from the past: the Furni from Holidays past made their appearance in the Shop.. get them while you can!' AS text UNION ALL SELECT 1 AS slot, '' AS text UNION ALL SELECT 2 AS slot, '' AS text) v
WHERE c.link = 'xmas16old' AND c.catalog_mode = 'NORMAL';
-- NORMAL: RARE Miniature Merry-Go-Round
-- NORMAL xmas26r2: hidden on Habbo, so it sits under Staff.
INSERT INTO catalog_pages (parent_id, caption, icon, required_permission, position, link, layout, catalog_mode, visible, enabled, required_club_level)
SELECT st.id, 'RARE Miniature Merry-Go-Round', 42, 'catalog.pages.administrator', (SELECT COALESCE(MAX(c.position), -1) + 1 FROM catalog_pages c WHERE c.parent_id = st.id), 'xmas26r2', 'default_3x3', 'NORMAL', 1, 1, 0
FROM catalog_pages st WHERE st.link = 'staff' AND st.catalog_mode = 'NORMAL' AND NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'xmas26r2' AND c.catalog_mode = 'NORMAL');
INSERT IGNORE INTO catalog_page_images (page_id, slot, image)
SELECT c.id, v.slot, v.image FROM catalog_pages c
JOIN (SELECT 0 AS slot, '' AS image UNION ALL SELECT 1 AS slot, 'spromo_MiniCarousel_xmas26' AS image UNION ALL SELECT 2 AS slot, '' AS image) v
WHERE c.link = 'xmas26r2' AND c.catalog_mode = 'NORMAL';
INSERT IGNORE INTO catalog_page_texts (page_id, slot, text)
SELECT c.id, v.slot, v.text FROM catalog_pages c
JOIN (SELECT 0 AS slot, 'A tiny carousel with big festive energy. The Miniature Merry-Go-Round is ready to spin up any winter room.' AS text UNION ALL SELECT 1 AS slot, '' AS text UNION ALL SELECT 2 AS slot, '' AS text) v
WHERE c.link = 'xmas26r2' AND c.catalog_mode = 'NORMAL';
-- NORMAL: Cocoa Wonderland Collection Bundle
UPDATE catalog_pages c JOIN catalog_pages par ON par.id = c.parent_id AND par.link = '2020_roombundles' AND par.catalog_mode = 'NORMAL'
SET c.position = c.position + 1 WHERE NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'xmas23cocoabundle' AND c.catalog_mode = 'NORMAL');
INSERT INTO catalog_pages (parent_id, caption, icon, position, link, layout, catalog_mode, visible, enabled, required_club_level)
SELECT par.id, 'Cocoa Wonderland Collection Bundle', 268, 0, 'xmas23cocoabundle', 'single_bundle', 'NORMAL', 1, 1, 0
FROM catalog_pages par WHERE par.link = '2020_roombundles' AND par.catalog_mode = 'NORMAL' AND NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'xmas23cocoabundle' AND c.catalog_mode = 'NORMAL');
INSERT IGNORE INTO catalog_page_images (page_id, slot, image)
SELECT c.id, v.slot, v.image FROM catalog_pages c
JOIN (SELECT 0 AS slot, 'catalog_header_roombundle' AS image UNION ALL SELECT 1 AS slot, 'dec23_xmas1_internal' AS image UNION ALL SELECT 2 AS slot, '' AS image) v
WHERE c.link = 'xmas23cocoabundle' AND c.catalog_mode = 'NORMAL';
INSERT IGNORE INTO catalog_page_texts (page_id, slot, text)
SELECT c.id, v.slot, v.text FROM catalog_pages c
JOIN (SELECT 0 AS slot, 'Habbos! We''re walking in a Cocoa Wonderland! Eat it, taste it, build with it. Plenty of furni awaits!' AS text UNION ALL SELECT 1 AS slot, '' AS text UNION ALL SELECT 2 AS slot, '<i><b><font color="#ba3733" size="16">What''s Included:</b></i>' AS text UNION ALL SELECT 3 AS slot, '' AS text) v
WHERE c.link = 'xmas23cocoabundle' AND c.catalog_mode = 'NORMAL';
-- NORMAL: Cocoa Wonderland Collection Bundle
UPDATE catalog_pages c JOIN catalog_pages par ON par.id = c.parent_id AND par.link = '2020_roombundles' AND par.catalog_mode = 'NORMAL'
JOIN catalog_pages sp ON sp.link = 'xmas23cocoabundle' AND sp.catalog_mode = 'NORMAL' AND sp.parent_id = par.id
SET c.position = c.position + 1 WHERE c.position > sp.position AND NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'xmas23cocoabundle2' AND c.catalog_mode = 'NORMAL');
INSERT INTO catalog_pages (parent_id, caption, icon, position, link, layout, catalog_mode, visible, enabled, required_club_level)
SELECT par.id, 'Cocoa Wonderland Collection Bundle', 268, COALESCE((SELECT sp.position + 1 FROM catalog_pages sp WHERE sp.parent_id = par.id AND sp.link = 'xmas23cocoabundle' AND sp.catalog_mode = 'NORMAL'), (SELECT COALESCE(MAX(c2.position), -1) + 1 FROM catalog_pages c2 WHERE c2.parent_id = par.id)), 'xmas23cocoabundle2', 'single_bundle', 'NORMAL', 1, 1, 0
FROM catalog_pages par WHERE par.link = '2020_roombundles' AND par.catalog_mode = 'NORMAL' AND NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'xmas23cocoabundle2' AND c.catalog_mode = 'NORMAL');
INSERT IGNORE INTO catalog_page_images (page_id, slot, image)
SELECT c.id, v.slot, v.image FROM catalog_pages c
JOIN (SELECT 0 AS slot, 'catalog_header_roombundle' AS image UNION ALL SELECT 1 AS slot, 'dec23_xmas1_internal' AS image UNION ALL SELECT 2 AS slot, '' AS image) v
WHERE c.link = 'xmas23cocoabundle2' AND c.catalog_mode = 'NORMAL';
INSERT IGNORE INTO catalog_page_texts (page_id, slot, text)
SELECT c.id, v.slot, v.text FROM catalog_pages c
JOIN (SELECT 0 AS slot, 'Habbos! We''re walking in a Cocoa Wonderland! Eat it, taste it, build with it. Plenty of new furni awaits!' AS text UNION ALL SELECT 1 AS slot, '' AS text UNION ALL SELECT 2 AS slot, '<i><b><font color="#ba3733" size="16">What''s Included:</b></i>' AS text UNION ALL SELECT 3 AS slot, '' AS text) v
WHERE c.link = 'xmas23cocoabundle2' AND c.catalog_mode = 'NORMAL';
-- NORMAL: Common Room Bundle
-- NORMAL xmas16common: hidden on Habbo, so it sits under Staff.
INSERT INTO catalog_pages (parent_id, caption, icon, required_permission, position, link, layout, catalog_mode, visible, enabled, required_club_level)
SELECT st.id, 'Common Room Bundle', 268, 'catalog.pages.administrator', (SELECT COALESCE(MAX(c.position), -1) + 1 FROM catalog_pages c WHERE c.parent_id = st.id), 'xmas16common', 'single_bundle', 'NORMAL', 1, 1, 0
FROM catalog_pages st WHERE st.link = 'staff' AND st.catalog_mode = 'NORMAL' AND NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'xmas16common' AND c.catalog_mode = 'NORMAL');
INSERT IGNORE INTO catalog_page_images (page_id, slot, image)
SELECT c.id, v.slot, v.image FROM catalog_pages c
JOIN (SELECT 0 AS slot, 'catalog_header_roombundle' AS image UNION ALL SELECT 1 AS slot, 'dec16_xmas3_internal' AS image UNION ALL SELECT 2 AS slot, '' AS image) v
WHERE c.link = 'xmas16common' AND c.catalog_mode = 'NORMAL';
INSERT IGNORE INTO catalog_page_texts (page_id, slot, text)
SELECT c.id, v.slot, v.text FROM catalog_pages c
JOIN (SELECT 0 AS slot, 'This Common Room contains TWO exclusive items: a Heartwarming Fireplace AND a Gold Trimmed Sofa! Available until 19/12' AS text UNION ALL SELECT 1 AS slot, 'Also available in the Credit page. ' AS text UNION ALL SELECT 2 AS slot, '<i><b><font color="#ba3733" size="16">What''s Included:</b></i> ' AS text UNION ALL SELECT 3 AS slot, '<a href="event:habblet/open/credits">Buy direct and save more than 50%</a> ' AS text) v
WHERE c.link = 'xmas16common' AND c.catalog_mode = 'NORMAL';
-- NORMAL: Common Room Bundle
-- NORMAL xmas16common2: hidden on Habbo, so it sits under Staff.
INSERT INTO catalog_pages (parent_id, caption, icon, required_permission, position, link, layout, catalog_mode, visible, enabled, required_club_level)
SELECT st.id, 'Common Room Bundle', 268, 'catalog.pages.administrator', (SELECT COALESCE(MAX(c.position), -1) + 1 FROM catalog_pages c WHERE c.parent_id = st.id), 'xmas16common2', 'single_bundle', 'NORMAL', 1, 1, 0
FROM catalog_pages st WHERE st.link = 'staff' AND st.catalog_mode = 'NORMAL' AND NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'xmas16common2' AND c.catalog_mode = 'NORMAL');
INSERT IGNORE INTO catalog_page_images (page_id, slot, image)
SELECT c.id, v.slot, v.image FROM catalog_pages c
JOIN (SELECT 0 AS slot, 'catalog_header_roombundle' AS image UNION ALL SELECT 1 AS slot, 'dec16_xmas3_internal' AS image UNION ALL SELECT 2 AS slot, '' AS image) v
WHERE c.link = 'xmas16common2' AND c.catalog_mode = 'NORMAL';
INSERT IGNORE INTO catalog_page_texts (page_id, slot, text)
SELECT c.id, v.slot, v.text FROM catalog_pages c
JOIN (SELECT 0 AS slot, 'This Common Room contains TWO exclusive items: a Heartwarming Fireplace AND a Gold Trimmed Sofa! Available until 19/12' AS text UNION ALL SELECT 1 AS slot, '' AS text UNION ALL SELECT 2 AS slot, '<i><b><font color="#ba3733" size="16">What''s Included:</b></i>' AS text UNION ALL SELECT 3 AS slot, '' AS text) v
WHERE c.link = 'xmas16common2' AND c.catalog_mode = 'NORMAL';
-- NORMAL: Obbah Wobbah
UPDATE catalog_pages c JOIN catalog_pages par ON par.id = c.parent_id AND par.link = 'pets_info' AND par.catalog_mode = 'NORMAL'
SET c.position = c.position + 1 WHERE NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'candyland15_obbah' AND c.catalog_mode = 'NORMAL');
INSERT INTO catalog_pages (parent_id, caption, icon, position, link, layout, catalog_mode, visible, enabled, required_club_level)
SELECT par.id, 'Obbah Wobbah', 255, 0, 'candyland15_obbah', 'pets', 'NORMAL', 1, 1, 0
FROM catalog_pages par WHERE par.link = 'pets_info' AND par.catalog_mode = 'NORMAL' AND NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'candyland15_obbah' AND c.catalog_mode = 'NORMAL');
INSERT IGNORE INTO catalog_page_images (page_id, slot, image)
SELECT c.id, v.slot, v.image FROM catalog_pages c
JOIN (SELECT 0 AS slot, 'catalog_header_cland15' AS image UNION ALL SELECT 1 AS slot, 'haloompa' AS image) v
WHERE c.link = 'candyland15_obbah' AND c.catalog_mode = 'NORMAL';
INSERT IGNORE INTO catalog_page_texts (page_id, slot, text)
SELECT c.id, v.slot, v.text FROM catalog_pages c
JOIN (SELECT 0 AS slot, 'These mischievous little pets have travelled all the way from the deep jungles of WobbahLand! Adorable as they are naughty, these little guys love a good sing-a-long. Available for a short time - don''t miss out!' AS text UNION ALL SELECT 1 AS slot, '' AS text UNION ALL SELECT 2 AS slot, 'Name your pet:' AS text UNION ALL SELECT 3 AS slot, 'Select your color/breed:' AS text) v
WHERE c.link = 'candyland15_obbah' AND c.catalog_mode = 'NORMAL';
-- BUILDERS_CLUB: NEW Winter Theme Park Furni
UPDATE catalog_pages c JOIN catalog_pages par ON par.id = c.parent_id AND par.link = '2020_hotnow' AND par.catalog_mode = 'BUILDERS_CLUB'
SET c.position = c.position + 1 WHERE NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'xmas26furni' AND c.catalog_mode = 'BUILDERS_CLUB');
INSERT INTO catalog_pages (parent_id, caption, icon, position, link, layout, catalog_mode, visible, enabled, required_club_level)
SELECT par.id, 'NEW Winter Theme Park Furni', 373, 0, 'xmas26furni', 'default_3x3', 'BUILDERS_CLUB', 1, 1, 0
FROM catalog_pages par WHERE par.link = '2020_hotnow' AND par.catalog_mode = 'BUILDERS_CLUB' AND NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'xmas26furni' AND c.catalog_mode = 'BUILDERS_CLUB');
INSERT IGNORE INTO catalog_page_images (page_id, slot, image)
SELECT c.id, v.slot, v.image FROM catalog_pages c
JOIN (SELECT 0 AS slot, '' AS image UNION ALL SELECT 1 AS slot, 'spromo_NewFurni_xmas26' AS image UNION ALL SELECT 2 AS slot, '' AS image) v
WHERE c.link = 'xmas26furni' AND c.catalog_mode = 'BUILDERS_CLUB';
INSERT IGNORE INTO catalog_page_texts (page_id, slot, text)
SELECT c.id, v.slot, v.text FROM catalog_pages c
JOIN (SELECT 0 AS slot, 'Monorails, gingerbread, candy cane lanes. Build a winter theme park worth queueing for.' AS text UNION ALL SELECT 1 AS slot, '' AS text UNION ALL SELECT 2 AS slot, '' AS text) v
WHERE c.link = 'xmas26furni' AND c.catalog_mode = 'BUILDERS_CLUB';
-- BUILDERS_CLUB: Xmas Comeback
UPDATE catalog_pages c JOIN catalog_pages par ON par.id = c.parent_id AND par.link = '2020_hotnow' AND par.catalog_mode = 'BUILDERS_CLUB'
JOIN catalog_pages sp ON sp.link = 'xmas26furni' AND sp.catalog_mode = 'BUILDERS_CLUB' AND sp.parent_id = par.id
SET c.position = c.position + 1 WHERE c.position > sp.position AND NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'xmas24old' AND c.catalog_mode = 'BUILDERS_CLUB');
INSERT INTO catalog_pages (parent_id, caption, icon, position, link, layout, catalog_mode, visible, enabled, required_club_level)
SELECT par.id, 'Xmas Comeback', 168, COALESCE((SELECT sp.position + 1 FROM catalog_pages sp WHERE sp.parent_id = par.id AND sp.link = 'xmas26furni' AND sp.catalog_mode = 'BUILDERS_CLUB'), (SELECT COALESCE(MAX(c2.position), -1) + 1 FROM catalog_pages c2 WHERE c2.parent_id = par.id)), 'xmas24old', 'default_3x3', 'BUILDERS_CLUB', 1, 1, 0
FROM catalog_pages par WHERE par.link = '2020_hotnow' AND par.catalog_mode = 'BUILDERS_CLUB' AND NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'xmas24old' AND c.catalog_mode = 'BUILDERS_CLUB');
INSERT IGNORE INTO catalog_page_images (page_id, slot, image)
SELECT c.id, v.slot, v.image FROM catalog_pages c
JOIN (SELECT 0 AS slot, 'catalog_header_xmas2013' AS image UNION ALL SELECT 1 AS slot, 'xmas20_old' AS image UNION ALL SELECT 2 AS slot, '' AS image) v
WHERE c.link = 'xmas24old' AND c.catalog_mode = 'BUILDERS_CLUB';
INSERT IGNORE INTO catalog_page_texts (page_id, slot, text)
SELECT c.id, v.slot, v.text FROM catalog_pages c
JOIN (SELECT 0 AS slot, 'A blast from the past: the Furni from the Christmas Past made their appearance in the Shop.. get them while you can!' AS text UNION ALL SELECT 1 AS slot, '' AS text UNION ALL SELECT 2 AS slot, '' AS text) v
WHERE c.link = 'xmas24old' AND c.catalog_mode = 'BUILDERS_CLUB';
-- BUILDERS_CLUB: Holiday Comeback
UPDATE catalog_pages c JOIN catalog_pages par ON par.id = c.parent_id AND par.link = '2020_hotnow' AND par.catalog_mode = 'BUILDERS_CLUB'
JOIN catalog_pages sp ON sp.link = 'xmas24old' AND sp.catalog_mode = 'BUILDERS_CLUB' AND sp.parent_id = par.id
SET c.position = c.position + 1 WHERE c.position > sp.position AND NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'xmas16old' AND c.catalog_mode = 'BUILDERS_CLUB');
INSERT INTO catalog_pages (parent_id, caption, icon, position, link, layout, catalog_mode, visible, enabled, required_club_level)
SELECT par.id, 'Holiday Comeback', 90, COALESCE((SELECT sp.position + 1 FROM catalog_pages sp WHERE sp.parent_id = par.id AND sp.link = 'xmas24old' AND sp.catalog_mode = 'BUILDERS_CLUB'), (SELECT COALESCE(MAX(c2.position), -1) + 1 FROM catalog_pages c2 WHERE c2.parent_id = par.id)), 'xmas16old', 'default_3x3', 'BUILDERS_CLUB', 1, 1, 0
FROM catalog_pages par WHERE par.link = '2020_hotnow' AND par.catalog_mode = 'BUILDERS_CLUB' AND NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.link = 'xmas16old' AND c.catalog_mode = 'BUILDERS_CLUB');
INSERT IGNORE INTO catalog_page_images (page_id, slot, image)
SELECT c.id, v.slot, v.image FROM catalog_pages c
JOIN (SELECT 0 AS slot, 'catalog_header_xmas2013' AS image UNION ALL SELECT 1 AS slot, 'xmas20_old' AS image UNION ALL SELECT 2 AS slot, '' AS image) v
WHERE c.link = 'xmas16old' AND c.catalog_mode = 'BUILDERS_CLUB';
INSERT IGNORE INTO catalog_page_texts (page_id, slot, text)
SELECT c.id, v.slot, v.text FROM catalog_pages c
JOIN (SELECT 0 AS slot, 'A blast from the past: the Furni from Holidays past made their appearance in the Shop.. get them while you can!' AS text UNION ALL SELECT 1 AS slot, '' AS text UNION ALL SELECT 2 AS slot, '' AS text) v
WHERE c.link = 'xmas16old' AND c.catalog_mode = 'BUILDERS_CLUB';

-- 2. Offers Habbo lists that this hotel lacks.
CREATE TEMPORARY TABLE offer_plan_190 (
    offer_id INT NOT NULL PRIMARY KEY,
    offer_key VARCHAR(100) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL,
    cost_credits INT UNSIGNED NOT NULL,
    cost_points INT UNSIGNED NOT NULL,
    points_type INT UNSIGNED NOT NULL,
    club_level TINYINT UNSIGNED NOT NULL,
    bulk_purchase TINYINT NOT NULL,
    preview_image VARCHAR(255) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL,
    ok TINYINT NOT NULL DEFAULT 1,
    needs_products TINYINT NOT NULL DEFAULT 0
) ENGINE=MEMORY;
CREATE TEMPORARY TABLE product_plan_190 (
    offer_id INT NOT NULL,
    position INT NOT NULL,
    product_type VARCHAR(16) CHARACTER SET ascii NOT NULL,
    furniture_type CHAR(1) CHARACTER SET ascii NULL,
    item_name VARCHAR(70) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL,
    badge_code VARCHAR(35) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL,
    number_value INT NULL,
    amount INT UNSIGNED NOT NULL,
    furniture_id INT UNSIGNED NULL,
    PRIMARY KEY (offer_id, position)
) ENGINE=MEMORY;
INSERT INTO offer_plan_190 (offer_id, offer_key, cost_credits, cost_points, points_type, club_level, bulk_purchase, preview_image) VALUES
    (14360, 'xmas14_tele', 7, 0, 0, 0, 0, ''),
    (16252, 'a0 pet31', 25, 0, 0, 0, 1, 'catalogue/obbah_w_pet.png'),
    (19001, 'xmas_c16_painting', 4, 0, 0, 0, 1, ''),
    (20760, 'xmas_c18_metro', 7, 10, 5, 0, 0, ''),
    (20772, 'xmas_c18_stocking_cleo', 4, 0, 0, 0, 1, ''),
    (20819, 'xmas_c18_stocking_boo', 4, 0, 0, 0, 1, ''),
    (22741, 'xmas_c20_runetele', 7, 0, 0, 0, 0, ''),
    (24023, 'xmas_c21_teleport', 7, 0, 0, 0, 0, ''),
    (27082, 'xmas_c22_reindeercrafting', 10, 0, 0, 0, 1, ''),
    (27113, 'xmas_c22_penguincrafting', 10, 0, 0, 0, 1, ''),
    (29098, 'rotating_roomdeal401', 199, 0, 0, 0, 0, 'catalogue/dec23_xmas1_internal.gif'),
    (29101, 'rotating_roomdeal401_d', 90, 90, 5, 0, 0, ''),
    (33108, 'xmas_c25_tree1b', 3, 0, 0, 0, 1, ''),
    (33115, 'xmas_c25_tree1c', 3, 0, 0, 0, 1, ''),
    (33116, 'xmas_c25_treetopper1', 3, 0, 0, 0, 1, ''),
    (33129, 'xmas_c25_treetopper3', 3, 0, 0, 0, 1, ''),
    (33135, 'xmas_c25_pixeltree', 3, 0, 0, 0, 1, ''),
    (33138, 'xmas_c25_tree1a', 3, 0, 0, 0, 1, ''),
    (33139, 'xmas_c25_treetopper2', 3, 0, 0, 0, 1, ''),
    (33141, 'xmas_c25_snowytree', 3, 0, 0, 0, 1, ''),
    (33142, 'xmas_c25_largeicehole', 3, 0, 0, 0, 1, ''),
    (35306, 'nft_h26_iceskaterack', 0, 210, 5, 0, 0, ''),
    (35318, 'xmas_c26_candycanebumpercar', 4, 10, 5, 0, 1, ''),
    (35319, 'xmas_c26_candycanelamppost', 4, 0, 0, 0, 1, ''),
    (35320, 'xmas_c26_candycanelane', 3, 0, 0, 0, 1, ''),
    (35321, 'xmas_c26_candycanelanecurve', 2, 0, 0, 0, 1, ''),
    (35326, 'xmas_c26_giantgingerbreadhouse', 12, 10, 5, 0, 1, ''),
    (35328, 'xmas_c26_gingerbreadcutout', 4, 0, 0, 0, 1, ''),
    (35329, 'xmas_c26_gingerbreadcutoutthin', 3, 0, 0, 0, 1, ''),
    (35332, 'xmas_c26_monorail', 7, 0, 0, 0, 1, ''),
    (35333, 'xmas_c26_monorailcorner', 5, 0, 0, 0, 1, ''),
    (35334, 'xmas_c26_parkcottage', 8, 10, 5, 0, 1, ''),
    (35335, 'xmas_c26_parkentrance', 7, 10, 5, 0, 1, ''),
    (35337, 'xmas_c26_parktrashcan', 4, 10, 5, 0, 1, ''),
    (35343, 'xmas_c26_teacup', 8, 10, 5, 0, 1, ''),
    (35344, 'xmas_c26_ticketbooth', 6, 10, 5, 0, 1, ''),
    (35345, 'xmas_c26_xmasmonorailsleigh', 9, 10, 5, 0, 1, ''),
    (35353, 'xmas_c26_themeparkbackground', 6, 0, 0, 0, 1, ''),
    (35376, 'nft_h26_nutbowl', 0, 65, 5, 0, 0, ''),
    (35382, 'sc26_popcornbucket', 0, 50, 102, 0, 1, ''),
    (35383, 'sc26_xmasmerch', 0, 150, 102, 0, 1, ''),
    (35384, 'sc26_xmasshopstand', 0, 300, 102, 0, 1, ''),
    (35385, 'sc26_xmaswalldisplay', 0, 250, 102, 0, 1, ''),
    (35443, 'ducket_c26_birdfeeder', 0, 150, 0, 0, 1, ''),
    (35444, 'ducket_c26_plantpot', 0, 50, 0, 0, 1, ''),
    (35450, 'ducket_c27_tinygreenhouse', 0, 350, 0, 0, 1, ''),
    (35451, 'ducket_c27_wateringcan', 0, 50, 0, 0, 1, ''),
    (35505, 'nft_h26_candycane', 0, 55, 5, 0, 0, ''),
    (35510, 'dia_c27_wateringcan', 0, 2, 5, 0, 0, ''),
    (35511, 'dia_c27_tinygreenhouse', 0, 4, 5, 0, 0, ''),
    (35512, 'dia_c26_birdfeeder', 0, 3, 5, 0, 0, ''),
    (35513, 'dia_c26_plantpot', 0, 2, 5, 0, 0, ''),
    (35541, 'xmas_cl_c26_shortshag_bd', 15, 15, 5, 0, 0, '');
INSERT INTO product_plan_190 (offer_id, position, product_type, furniture_type, item_name, badge_code, number_value, amount) VALUES
    (14360, 0, 'furni', 's', 'xmas14_tele', NULL, NULL, 1),
    (16252, 0, 'pet', NULL, NULL, NULL, 31, 1),
    (19001, 0, 'furni', 'i', 'xmas_c16_painting', NULL, NULL, 1),
    (20760, 0, 'furni', 's', 'xmas_c18_metro', NULL, NULL, 1),
    (20772, 0, 'furni', 's', 'xmas_c18_stocking_cleo', NULL, NULL, 1),
    (20819, 0, 'furni', 's', 'xmas_c18_stocking_boo', NULL, NULL, 1),
    (22741, 0, 'furni', 's', 'xmas_c20_runetele', NULL, NULL, 1),
    (24023, 0, 'furni', 's', 'xmas_c21_teleport', NULL, NULL, 1),
    (27082, 0, 'furni', 's', 'xmas_c22_reindeercrafting', NULL, NULL, 1),
    (27113, 0, 'furni', 's', 'xmas_c22_penguincrafting', NULL, NULL, 1),
    (29098, 0, 'badge', NULL, NULL, 'X2603', NULL, 1),
    (29098, 1, 'furni', 's', 'xmas_c23_counter', NULL, NULL, 2),
    (29098, 2, 'furni', 's', 'xmas_c22_candycanedivider', NULL, NULL, 3),
    (29098, 3, 'furni', 's', 'xmas_c23_chocolatesnowman', NULL, NULL, 1),
    (29098, 4, 'furni', 's', 'xmas_c22_hangingwalllights', NULL, NULL, 3),
    (29098, 5, 'furni', 's', 'xmas_c23_checkerfloor', NULL, NULL, 36),
    (29098, 6, 'furni', 's', 'xmas_c23_wall', NULL, NULL, 9),
    (29098, 7, 'furni', 's', 'paris_c15_table', NULL, NULL, 3),
    (29098, 8, 'furni', 's', 'xmas_c23_traywheeler', NULL, NULL, 1),
    (29098, 9, 'furni', 's', 'xmas_snow', NULL, NULL, 2),
    (29098, 10, 'furni', 's', 'paris_c15_chair', NULL, NULL, 6),
    (29098, 11, 'furni', 's', 'xmas_c23_shelf', NULL, NULL, 1),
    (29098, 12, 'furni', 's', 'country_patio', NULL, NULL, 1),
    (29098, 13, 'furni', 's', 'xmas_c23_macaronchair', NULL, NULL, 4),
    (29098, 14, 'furni', 's', 'fantasy_c22_sweetrolls', NULL, NULL, 1),
    (29098, 15, 'furni', 's', 'xmas_c20_snowdrops', NULL, NULL, 2),
    (29098, 16, 'furni', 's', 'xmas_c22_cosyhangingbed', NULL, NULL, 2),
    (29098, 17, 'furni', 's', 'attic15_oillamp', NULL, NULL, 1),
    (29098, 18, 'furni', 's', 'xmas_c23_chocolatedispenser', NULL, NULL, 1),
    (29098, 19, 'furni', 's', 'xmas_c22_fondue', NULL, NULL, 1),
    (29098, 20, 'furni', 's', 'wf_trg_walks_off_furni', NULL, NULL, 2),
    (29098, 21, 'furni', 's', 'xmas_c23_mousechef', NULL, NULL, 2),
    (29098, 22, 'furni', 's', 'picnic_food3', NULL, NULL, 1),
    (29098, 23, 'furni', 's', 'xmas_c18_food', NULL, NULL, 1),
    (29098, 24, 'furni', 's', 'xmas_c23_door', NULL, NULL, 1),
    (29098, 25, 'furni', 's', 'xmas_c23_displaywall', NULL, NULL, 1),
    (29098, 26, 'furni', 's', 'roombg_stars', NULL, NULL, 1),
    (29098, 27, 'furni', 's', 'xmas_c22_signs', NULL, NULL, 1),
    (29098, 28, 'furni', 's', 'paris_c15_menu', NULL, NULL, 1),
    (29098, 29, 'furni', 's', 'xmas_c20_frostedfungi', NULL, NULL, 1),
    (29098, 30, 'furni', 's', 'xmas_c23_folliageceilingdecor', NULL, NULL, 1),
    (29098, 31, 'furni', 's', 'xmas_c18_groundlight', NULL, NULL, 1),
    (29098, 32, 'furni', 's', 'xmas_c20_stage', NULL, NULL, 20),
    (29098, 33, 'furni', 's', 'xmas_c23_cakedisplaytree', NULL, NULL, 1),
    (29098, 34, 'furni', 's', 'xmas_c20_smallstump', NULL, NULL, 1),
    (29098, 35, 'furni', 's', 'xmas_c16_presentstack', NULL, NULL, 2),
    (29098, 36, 'furni', 's', 'xmas2011_snowlog', NULL, NULL, 2),
    (29098, 37, 'furni', 's', 'snowb_snowpuff', NULL, NULL, 2),
    (29098, 38, 'furni', 's', 'xmas_c23_goldenutensils', NULL, NULL, 1),
    (29098, 39, 'furni', 's', 'val_c19_petals', NULL, NULL, 2),
    (29098, 40, 'furni', 's', 'xmas_c21_minivase', NULL, NULL, 1),
    (29098, 41, 'furni', 's', 'xmas_c23_mirrors', NULL, NULL, 2),
    (29098, 42, 'furni', 's', 'xmas08_lantern', NULL, NULL, 1),
    (29098, 43, 'furni', 's', 'wf_act_toggle_state', NULL, NULL, 2),
    (29098, 44, 'furni', 's', 'xmas_c15_alpinetree', NULL, NULL, 1),
    (29098, 45, 'furni', 's', 'easter_c19_logtable', NULL, NULL, 1),
    (29098, 46, 'furni', 's', 'campfire', NULL, NULL, 1),
    (29098, 47, 'furni', 's', 'xmasduck', NULL, NULL, 1),
    (29098, 48, 'furni', 's', 'xmas_c20_snowbush', NULL, NULL, 2),
    (29098, 49, 'furni', 's', 'xmas_c21_afternoontea', NULL, NULL, 2),
    (29101, 0, 'badge', NULL, NULL, 'X2603', NULL, 1),
    (29101, 1, 'furni', 's', 'xmas_c23_counter', NULL, NULL, 2),
    (29101, 2, 'furni', 's', 'xmas_c22_candycanedivider', NULL, NULL, 3),
    (29101, 3, 'furni', 's', 'xmas_c23_chocolatesnowman', NULL, NULL, 1),
    (29101, 4, 'furni', 's', 'xmas_c22_hangingwalllights', NULL, NULL, 3),
    (29101, 5, 'furni', 's', 'xmas_c23_checkerfloor', NULL, NULL, 36),
    (29101, 6, 'furni', 's', 'xmas_c23_wall', NULL, NULL, 9),
    (29101, 7, 'furni', 's', 'paris_c15_table', NULL, NULL, 3),
    (29101, 8, 'furni', 's', 'xmas_c23_traywheeler', NULL, NULL, 1),
    (29101, 9, 'furni', 's', 'xmas_snow', NULL, NULL, 2),
    (29101, 10, 'furni', 's', 'paris_c15_chair', NULL, NULL, 6),
    (29101, 11, 'furni', 's', 'xmas_c23_shelf', NULL, NULL, 1),
    (29101, 12, 'furni', 's', 'country_patio', NULL, NULL, 1),
    (29101, 13, 'furni', 's', 'xmas_c23_macaronchair', NULL, NULL, 4),
    (29101, 14, 'furni', 's', 'fantasy_c22_sweetrolls', NULL, NULL, 1),
    (29101, 15, 'furni', 's', 'xmas_c20_snowdrops', NULL, NULL, 2),
    (29101, 16, 'furni', 's', 'xmas_c22_cosyhangingbed', NULL, NULL, 2),
    (29101, 17, 'furni', 's', 'attic15_oillamp', NULL, NULL, 1),
    (29101, 18, 'furni', 's', 'xmas_c23_chocolatedispenser', NULL, NULL, 1),
    (29101, 19, 'furni', 's', 'xmas_c22_fondue', NULL, NULL, 1),
    (29101, 20, 'furni', 's', 'wf_trg_walks_off_furni', NULL, NULL, 2),
    (29101, 21, 'furni', 's', 'xmas_c23_mousechef', NULL, NULL, 2),
    (29101, 22, 'furni', 's', 'picnic_food3', NULL, NULL, 1),
    (29101, 23, 'furni', 's', 'xmas_c18_food', NULL, NULL, 1),
    (29101, 24, 'furni', 's', 'xmas_c23_door', NULL, NULL, 1),
    (29101, 25, 'furni', 's', 'xmas_c23_displaywall', NULL, NULL, 1),
    (29101, 26, 'furni', 's', 'roombg_stars', NULL, NULL, 1),
    (29101, 27, 'furni', 's', 'xmas_c22_signs', NULL, NULL, 1),
    (29101, 28, 'furni', 's', 'paris_c15_menu', NULL, NULL, 1),
    (29101, 29, 'furni', 's', 'xmas_c20_frostedfungi', NULL, NULL, 1),
    (29101, 30, 'furni', 's', 'xmas_c23_folliageceilingdecor', NULL, NULL, 1),
    (29101, 31, 'furni', 's', 'xmas_c18_groundlight', NULL, NULL, 1),
    (29101, 32, 'furni', 's', 'xmas_c20_stage', NULL, NULL, 20),
    (29101, 33, 'furni', 's', 'xmas_c23_cakedisplaytree', NULL, NULL, 1),
    (29101, 34, 'furni', 's', 'xmas_c20_smallstump', NULL, NULL, 1),
    (29101, 35, 'furni', 's', 'xmas_c16_presentstack', NULL, NULL, 2),
    (29101, 36, 'furni', 's', 'xmas2011_snowlog', NULL, NULL, 2),
    (29101, 37, 'furni', 's', 'snowb_snowpuff', NULL, NULL, 2),
    (29101, 38, 'furni', 's', 'xmas_c23_goldenutensils', NULL, NULL, 1),
    (29101, 39, 'furni', 's', 'val_c19_petals', NULL, NULL, 2),
    (29101, 40, 'furni', 's', 'xmas_c21_minivase', NULL, NULL, 1),
    (29101, 41, 'furni', 's', 'xmas_c23_mirrors', NULL, NULL, 2),
    (29101, 42, 'furni', 's', 'xmas08_lantern', NULL, NULL, 1),
    (29101, 43, 'furni', 's', 'wf_act_toggle_state', NULL, NULL, 2),
    (29101, 44, 'furni', 's', 'xmas_c15_alpinetree', NULL, NULL, 1),
    (29101, 45, 'furni', 's', 'easter_c19_logtable', NULL, NULL, 1),
    (29101, 46, 'furni', 's', 'campfire', NULL, NULL, 1),
    (29101, 47, 'furni', 's', 'xmasduck', NULL, NULL, 1),
    (29101, 48, 'furni', 's', 'xmas_c20_snowbush', NULL, NULL, 2),
    (29101, 49, 'furni', 's', 'xmas_c21_afternoontea', NULL, NULL, 2),
    (33108, 0, 'furni', 's', 'xmas_c25_tree1b', NULL, NULL, 1),
    (33115, 0, 'furni', 's', 'xmas_c25_tree1c', NULL, NULL, 1),
    (33116, 0, 'furni', 's', 'xmas_c25_treetopper1', NULL, NULL, 1),
    (33129, 0, 'furni', 's', 'xmas_c25_treetopper3', NULL, NULL, 1),
    (33135, 0, 'furni', 's', 'xmas_c25_pixeltree', NULL, NULL, 1),
    (33138, 0, 'furni', 's', 'xmas_c25_tree1a', NULL, NULL, 1),
    (33139, 0, 'furni', 's', 'xmas_c25_treetopper2', NULL, NULL, 1),
    (33141, 0, 'furni', 's', 'xmas_c25_snowytree', NULL, NULL, 1),
    (33142, 0, 'furni', 's', 'xmas_c25_largeicehole', NULL, NULL, 1),
    (35306, 0, 'furni', 's', 'nft_h26_iceskaterack', NULL, NULL, 1),
    (35318, 0, 'furni', 's', 'xmas_c26_candycanebumpercar', NULL, NULL, 1),
    (35319, 0, 'furni', 's', 'xmas_c26_candycanelamppost', NULL, NULL, 1),
    (35320, 0, 'furni', 's', 'xmas_c26_candycanelane', NULL, NULL, 1),
    (35321, 0, 'furni', 's', 'xmas_c26_candycanelanecurve', NULL, NULL, 1),
    (35326, 0, 'furni', 's', 'xmas_c26_giantgingerbreadhouse', NULL, NULL, 1),
    (35328, 0, 'furni', 's', 'xmas_c26_gingerbreadcutout', NULL, NULL, 1),
    (35329, 0, 'furni', 's', 'xmas_c26_gingerbreadcutoutthin', NULL, NULL, 1),
    (35332, 0, 'furni', 's', 'xmas_c26_monorail', NULL, NULL, 1),
    (35333, 0, 'furni', 's', 'xmas_c26_monorailcorner', NULL, NULL, 1),
    (35334, 0, 'furni', 's', 'xmas_c26_parkcottage', NULL, NULL, 1),
    (35335, 0, 'furni', 's', 'xmas_c26_parkentrance', NULL, NULL, 1),
    (35337, 0, 'furni', 's', 'xmas_c26_parktrashcan', NULL, NULL, 1),
    (35343, 0, 'furni', 's', 'xmas_c26_teacup', NULL, NULL, 1),
    (35344, 0, 'furni', 's', 'xmas_c26_ticketbooth', NULL, NULL, 1),
    (35345, 0, 'furni', 's', 'xmas_c26_xmasmonorailsleigh', NULL, NULL, 1),
    (35353, 0, 'furni', 'i', 'xmas_c26_themeparkbackground', NULL, NULL, 1),
    (35376, 0, 'furni', 's', 'nft_h26_nutbowl', NULL, NULL, 1),
    (35382, 0, 'furni', 's', 'sc26_popcornbucket', NULL, NULL, 1),
    (35383, 0, 'furni', 's', 'sc26_xmasmerch', NULL, NULL, 1),
    (35384, 0, 'furni', 's', 'sc26_xmasshopstand', NULL, NULL, 1),
    (35385, 0, 'furni', 's', 'sc26_xmaswalldisplay', NULL, NULL, 1),
    (35443, 0, 'furni', 's', 'ducket_c26_birdfeeder', NULL, NULL, 1),
    (35444, 0, 'furni', 's', 'ducket_c26_plantpot', NULL, NULL, 1),
    (35450, 0, 'furni', 's', 'ducket_c27_tinygreenhouse', NULL, NULL, 1),
    (35451, 0, 'furni', 's', 'ducket_c27_wateringcan', NULL, NULL, 1),
    (35505, 0, 'furni', 's', 'nft_h26_candycane', NULL, NULL, 1),
    (35510, 0, 'furni', 's', 'ducket_c27_wateringcan', NULL, NULL, 1),
    (35511, 0, 'furni', 's', 'ducket_c27_tinygreenhouse', NULL, NULL, 1),
    (35512, 0, 'furni', 's', 'ducket_c26_birdfeeder', NULL, NULL, 1),
    (35513, 0, 'furni', 's', 'ducket_c26_plantpot', NULL, NULL, 1),
    (35541, 0, 'badge', NULL, NULL, 'X2606', NULL, 1),
    (35541, 1, 'furni', 's', 'xmas_cloth_c26_shortshag', NULL, NULL, 1);

UPDATE product_plan_190 p JOIN furniture f ON f.item_name = p.item_name AND f.type = p.furniture_type SET p.furniture_id = f.id WHERE p.product_type = 'furni';
-- One missing furniture row or badge definition drops the whole offer.
UPDATE offer_plan_190 o SET o.ok = 0 WHERE EXISTS (
    SELECT 1 FROM product_plan_190 p WHERE p.offer_id = o.offer_id AND (
        (p.product_type = 'furni' AND p.furniture_id IS NULL)
        OR (p.product_type = 'badge' AND NOT EXISTS (SELECT 1 FROM badge_definitions b WHERE b.code = p.badge_code))));

INSERT INTO catalog_offers (id, localization_key, cost_credits, cost_points, points_type, club_level, bulk_purchase, enabled, preview_image)
SELECT o.offer_id, o.offer_key, o.cost_credits, o.cost_points, o.points_type, o.club_level, o.bulk_purchase, 1, o.preview_image
FROM offer_plan_190 o
WHERE o.ok = 1 AND NOT EXISTS (SELECT 1 FROM catalog_offers x WHERE x.id = o.offer_id);

-- Only an offer of this plan with no products yet gets them: a rerun, or an id that another offer took, adds nothing.
UPDATE offer_plan_190 o JOIN catalog_offers x ON x.id = o.offer_id AND x.localization_key = o.offer_key
SET o.needs_products = 1
WHERE o.ok = 1 AND NOT EXISTS (SELECT 1 FROM catalog_offer_products op WHERE op.offer_id = o.offer_id);

INSERT INTO catalog_offer_products (offer_id, position, product_type, furniture_id, effect_id, badge_code, pet_type, amount, extra_param)
SELECT p.offer_id, p.position, p.product_type, p.furniture_id,
       IF(p.product_type = 'effect', p.number_value, NULL), p.badge_code, IF(p.product_type = 'pet', p.number_value, NULL), p.amount, ''
FROM product_plan_190 p JOIN offer_plan_190 o ON o.offer_id = p.offer_id AND o.needs_products = 1;

-- 3. Offers on pages.
CREATE TEMPORARY TABLE link_plan_190 (
    catalog_mode VARCHAR(16) CHARACTER SET ascii NOT NULL,
    page_link VARCHAR(128) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL,
    offer_id INT NOT NULL,
    offer_key VARCHAR(100) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL,
    habbo_index INT NOT NULL,
    habbo_rank INT NOT NULL,
    placement VARCHAR(8) CHARACTER SET ascii NOT NULL,
    page_id INT NULL,
    ok TINYINT NOT NULL DEFAULT 0,
    linked TINYINT NOT NULL DEFAULT 0,
    PRIMARY KEY (catalog_mode, page_link, offer_id)
) ENGINE=MEMORY;
INSERT INTO link_plan_190 (catalog_mode, page_link, offer_id, offer_key, habbo_index, habbo_rank, placement) VALUES
    ('NORMAL', 'xmas26themepark', 35541, 'xmas_cl_c26_shortshag_bd', 0, 0, 'new'),
    ('NORMAL', 'xmas26furni', 35326, 'xmas_c26_giantgingerbreadhouse', 0, 0, 'new'),
    ('NORMAL', 'xmas26furni', 35318, 'xmas_c26_candycanebumpercar', 1, 1, 'new'),
    ('NORMAL', 'xmas26furni', 35343, 'xmas_c26_teacup', 2, 2, 'new'),
    ('NORMAL', 'xmas26furni', 35335, 'xmas_c26_parkentrance', 3, 3, 'new'),
    ('NORMAL', 'xmas26furni', 35329, 'xmas_c26_gingerbreadcutoutthin', 4, 4, 'new'),
    ('NORMAL', 'xmas26furni', 35328, 'xmas_c26_gingerbreadcutout', 5, 5, 'new'),
    ('NORMAL', 'xmas26furni', 35334, 'xmas_c26_parkcottage', 6, 6, 'new'),
    ('NORMAL', 'xmas26furni', 35344, 'xmas_c26_ticketbooth', 7, 7, 'new'),
    ('NORMAL', 'xmas26furni', 35319, 'xmas_c26_candycanelamppost', 8, 8, 'new'),
    ('NORMAL', 'xmas26furni', 35337, 'xmas_c26_parktrashcan', 9, 9, 'new'),
    ('NORMAL', 'xmas26furni', 35332, 'xmas_c26_monorail', 10, 10, 'new'),
    ('NORMAL', 'xmas26furni', 35333, 'xmas_c26_monorailcorner', 11, 11, 'new'),
    ('NORMAL', 'xmas26furni', 35345, 'xmas_c26_xmasmonorailsleigh', 12, 12, 'new'),
    ('NORMAL', 'xmas26furni', 35320, 'xmas_c26_candycanelane', 13, 13, 'new'),
    ('NORMAL', 'xmas26furni', 35321, 'xmas_c26_candycanelanecurve', 14, 14, 'new'),
    ('NORMAL', 'xmas26furni', 35353, 'xmas_c26_themeparkbackground', 15, 15, 'new'),
    ('NORMAL', 'xmas26sc', 35384, 'sc26_xmasshopstand', 0, 0, 'new'),
    ('NORMAL', 'xmas26sc', 35385, 'sc26_xmaswalldisplay', 1, 1, 'new'),
    ('NORMAL', 'xmas26sc', 35382, 'sc26_popcornbucket', 2, 2, 'new'),
    ('NORMAL', 'xmas26sc', 35383, 'sc26_xmasmerch', 3, 3, 'new'),
    ('NORMAL', 'xmas16old', 24005, 'xmas_c21_readingitems', 0, 0, 'new'),
    ('NORMAL', 'xmas16old', 24054, 'xmas_c21_traveldocuments', 1, 1, 'new'),
    ('NORMAL', 'xmas16old', 24002, 'xmas_c21_afternoontea', 2, 2, 'new'),
    ('NORMAL', 'xmas16old', 24009, 'xmas_c21_tiffanylamp', 3, 3, 'new'),
    ('NORMAL', 'xmas16old', 24026, 'xmas_c21_trainbase', 4, 4, 'new'),
    ('NORMAL', 'xmas16old', 24021, 'xmas_c21_trainsignal', 5, 5, 'new'),
    ('NORMAL', 'xmas16old', 24012, 'xmas_c21_trainroofedge', 6, 6, 'new'),
    ('NORMAL', 'xmas16old', 24049, 'xmas_c21_trainroofedgecnr', 7, 7, 'new'),
    ('NORMAL', 'xmas16old', 24027, 'xmas_c21_trainroof', 8, 8, 'new'),
    ('NORMAL', 'xmas16old', 24018, 'xmas_c21_trainwall', 9, 9, 'new'),
    ('NORMAL', 'xmas16old', 24043, 'xmas_c21_trainwallcnr', 10, 10, 'new'),
    ('NORMAL', 'xmas16old', 24019, 'xmas_c21_traintable', 11, 11, 'new'),
    ('NORMAL', 'xmas16old', 24047, 'xmas_c21_velvetseat', 12, 12, 'new'),
    ('NORMAL', 'xmas16old', 24041, 'xmas_c21_glassroofpillar', 13, 13, 'new'),
    ('NORMAL', 'xmas16old', 24029, 'xmas_c21_xmasdecor', 14, 14, 'new'),
    ('NORMAL', 'xmas16old', 24001, 'xmas_c21_trainplatform', 15, 15, 'new'),
    ('NORMAL', 'xmas16old', 24013, 'xmas_c21_wallposters', 16, 16, 'new'),
    ('NORMAL', 'xmas16old', 24042, 'xmas_c21_minivase', 17, 17, 'new'),
    ('NORMAL', 'xmas16old', 24061, 'xmas_c21_winterrailbg', 18, 18, 'new'),
    ('NORMAL', 'xmas16old', 24023, 'xmas_c21_teleport', 19, 19, 'new'),
    ('NORMAL', 'xmas16old', 22735, 'xmas_c20_bridge', 20, 20, 'new'),
    ('NORMAL', 'xmas16old', 22736, 'xmas_c20_frostytree', 21, 21, 'new'),
    ('NORMAL', 'xmas16old', 22729, 'xmas_c20_treestump', 22, 22, 'new'),
    ('NORMAL', 'xmas16old', 22738, 'xmas_c20_frozenwaterfall', 23, 23, 'new'),
    ('NORMAL', 'xmas16old', 22760, 'xmas_c20_stage', 24, 24, 'new'),
    ('NORMAL', 'xmas16old', 22751, 'xmas_c20_bigstump', 25, 25, 'new'),
    ('NORMAL', 'xmas16old', 22754, 'xmas_c20_smallstump', 26, 26, 'new'),
    ('NORMAL', 'xmas16old', 22723, 'xmas_c20_frostedweeds', 27, 27, 'new'),
    ('NORMAL', 'xmas16old', 22745, 'xmas_c20_frostedfungi', 28, 28, 'new'),
    ('NORMAL', 'xmas16old', 22744, 'xmas_c20_frostedholly', 29, 29, 'new'),
    ('NORMAL', 'xmas16old', 22747, 'xmas_c20_pebblepeeps', 30, 30, 'new'),
    ('NORMAL', 'xmas16old', 22769, 'xmas_c20_forestbg', 31, 31, 'new'),
    ('NORMAL', 'xmas16old', 22752, 'xmas_c20_snowbush', 32, 32, 'new'),
    ('NORMAL', 'xmas16old', 22721, 'xmas_c20_frozenstream', 33, 33, 'new'),
    ('NORMAL', 'xmas16old', 22765, 'xmas_c20_stonecauldron', 34, 34, 'new'),
    ('NORMAL', 'xmas16old', 22732, 'xmas_c20_shrine', 35, 35, 'new'),
    ('NORMAL', 'xmas16old', 22741, 'xmas_c20_runetele', 36, 36, 'new'),
    ('NORMAL', 'xmas16old', 22766, 'xmas_c20_stonearch', 37, 37, 'new'),
    ('NORMAL', 'xmas16old', 22742, 'xmas_c20_snowdrops', 38, 38, 'new'),
    ('NORMAL', 'xmas16old', 21678, 'xmas_c19_crystalchair', 39, 39, 'new'),
    ('NORMAL', 'xmas16old', 21692, 'xmas_c19_chandelier', 40, 40, 'new'),
    ('NORMAL', 'xmas16old', 21674, 'xmas_c19_stackedicedrinks', 41, 41, 'new'),
    ('NORMAL', 'xmas16old', 21648, 'xmas_c19_crystalfloor', 42, 42, 'new'),
    ('NORMAL', 'xmas16old', 21681, 'xmas_c19_windowwall', 43, 43, 'new'),
    ('NORMAL', 'xmas16old', 21663, 'xmas_c19_archwall', 44, 44, 'new'),
    ('NORMAL', 'xmas16old', 21667, 'xmas_c19_crystaltable', 45, 45, 'new'),
    ('NORMAL', 'xmas16old', 21634, 'xmas_c19_balcony', 46, 46, 'new'),
    ('NORMAL', 'xmas16old', 21664, 'xmas_c19_furbanner', 47, 47, 'new'),
    ('NORMAL', 'xmas16old', 21689, 'xmas_c19_iceshards', 48, 48, 'new'),
    ('NORMAL', 'xmas16old', 21660, 'xmas_c19_icetree', 49, 49, 'new'),
    ('NORMAL', 'xmas16old', 21695, 'xmas_c19_icefood', 50, 50, 'new'),
    ('NORMAL', 'xmas16old', 21672, 'xmas_c19_lamp', 51, 51, 'new'),
    ('NORMAL', 'xmas16old', 21654, 'xmas_c19_curtain', 52, 52, 'new'),
    ('NORMAL', 'xmas16old', 21641, 'xmas_c19_snowsprites', 53, 53, 'new'),
    ('NORMAL', 'xmas16old', 21637, 'xmas_c19_icicles', 54, 54, 'new'),
    ('NORMAL', 'xmas16old', 20822, 'xmas_c18_bearlight', 55, 55, 'new'),
    ('NORMAL', 'xmas16old', 20799, 'xmas_c18_harp', 56, 56, 'new'),
    ('NORMAL', 'xmas16old', 20801, 'xmas_c18_penguin', 57, 57, 'new'),
    ('NORMAL', 'xmas16old', 20766, 'xmas_c18_presentelf', 58, 58, 'new'),
    ('NORMAL', 'xmas16old', 20760, 'xmas_c18_metro', 59, 59, 'new'),
    ('NORMAL', 'xmas16old', 20826, 'xmas_c18_fatherfrost', 60, 60, 'new'),
    ('NORMAL', 'xmas16old', 20789, 'xmas_c18_booth', 61, 61, 'new'),
    ('NORMAL', 'xmas16old', 20811, 'xmas_c18_bounceycastle', 62, 62, 'new'),
    ('NORMAL', 'xmas16old', 20828, 'xmas_c18_piano', 63, 63, 'new'),
    ('NORMAL', 'xmas16old', 20763, 'xmas_c18_snowballpit', 64, 64, 'new'),
    ('NORMAL', 'xmas16old', 20819, 'xmas_c18_stocking_boo', 65, 65, 'new'),
    ('NORMAL', 'xmas16old', 20772, 'xmas_c18_stocking_cleo', 66, 66, 'new'),
    ('NORMAL', 'xmas16old', 20761, 'xmas_c18_stocking_tiger', 67, 67, 'new'),
    ('NORMAL', 'xmas16old', 20757, 'xmas_c18_stocking_cinnamon', 68, 68, 'new'),
    ('NORMAL', 'xmas16old', 20764, 'xmas_c18_stocking_crusoe', 69, 69, 'new'),
    ('NORMAL', 'xmas16old', 20807, 'xmas_c18_stocking_norbert', 70, 70, 'new'),
    ('NORMAL', 'xmas16old', 20752, 'xmas_c18_stocking_snoopy', 71, 71, 'new'),
    ('NORMAL', 'xmas16old', 20821, 'xmas_c18_stagebackdrop', 72, 72, 'new'),
    ('NORMAL', 'xmas16old', 20759, 'xmas_c18_stage', 73, 73, 'new'),
    ('NORMAL', 'xmas16old', 20791, 'xmas_c18_building', 74, 74, 'new'),
    ('NORMAL', 'xmas16old', 20809, 'xmas_c18_buildingpillar', 75, 75, 'new'),
    ('NORMAL', 'xmas16old', 20773, 'xmas_c18_presents', 76, 76, 'new'),
    ('NORMAL', 'xmas16old', 20771, 'xmas_c18_stagecurtains', 77, 77, 'new'),
    ('NORMAL', 'xmas16old', 20790, 'xmas_c18_curtaintopper', 78, 78, 'new'),
    ('NORMAL', 'xmas16old', 20814, 'xmas_c18_stagewindow', 79, 79, 'new'),
    ('NORMAL', 'xmas16old', 20785, 'xmas_c18_stagestairs', 80, 80, 'new'),
    ('NORMAL', 'xmas16old', 20777, 'xmas_c18_streetlight', 81, 81, 'new'),
    ('NORMAL', 'xmas16old', 20795, 'xmas_c18_borscht', 82, 82, 'new'),
    ('NORMAL', 'xmas16old', 20817, 'xmas_c18_fairylightree', 83, 83, 'new'),
    ('NORMAL', 'xmas16old', 20793, 'xmas_c18_iciclelight', 84, 84, 'new'),
    ('NORMAL', 'xmas16old', 20783, 'xmas_c18_stagechair', 85, 85, 'new'),
    ('NORMAL', 'xmas16old', 20782, 'xmas_c18_groundlight', 86, 86, 'new'),
    ('NORMAL', 'xmas16old', 20788, 'xmas_c18_xmastree', 87, 87, 'new'),
    ('NORMAL', 'xmas16old', 20806, 'xmas_c18_candycane', 88, 88, 'new'),
    ('NORMAL', 'xmas16old', 20765, 'xmas_c18_stallroof', 89, 89, 'new'),
    ('NORMAL', 'xmas16old', 20776, 'xmas_c18_stalltable', 90, 90, 'new'),
    ('NORMAL', 'xmas16old', 20758, 'xmas_c18_stool', 91, 91, 'new'),
    ('NORMAL', 'xmas16old', 20831, 'xmas_c18_starrybg', 92, 92, 'new'),
    ('NORMAL', 'xmas16old', 20825, 'xmas_c18_food', 93, 93, 'new'),
    ('NORMAL', 'xmas16old', 20753, 'xmas_c18_souvenir', 94, 94, 'new'),
    ('NORMAL', 'xmas16old', 20812, 'xmas_c18_babushka', 95, 95, 'new'),
    ('NORMAL', 'xmas16old', 20762, 'xmas_c18_snowman', 96, 96, 'new'),
    ('NORMAL', 'xmas16old', 20798, 'xmas_c18_balllight', 97, 97, 'new'),
    ('NORMAL', 'xmas16old', 20805, 'xmas_c18_rainlightfloor', 98, 98, 'new'),
    ('NORMAL', 'xmas16old', 20756, 'xmas_c18_snowfootball', 99, 99, 'new'),
    ('NORMAL', 'xmas16old', 19910, 'xmas_c17_robins', 100, 100, 'new'),
    ('NORMAL', 'xmas16old', 19879, 'xmas_c17_frizzycat', 101, 101, 'new'),
    ('NORMAL', 'xmas16old', 19913, 'xmas_c17_bigwindows1', 102, 102, 'new'),
    ('NORMAL', 'xmas16old', 19881, 'xmas_c17_bigwindows2', 103, 103, 'new'),
    ('NORMAL', 'xmas16old', 19896, 'xmas_c17_drain', 104, 104, 'new'),
    ('NORMAL', 'xmas16old', 19891, 'xmas_c17_bench', 105, 105, 'new'),
    ('NORMAL', 'xmas16old', 19854, 'xmas_c17_girl', 106, 106, 'new'),
    ('NORMAL', 'xmas16old', 19911, 'xmas_c17_woman', 107, 107, 'new'),
    ('NORMAL', 'xmas16old', 19863, 'xmas_c17_hatshop', 108, 108, 'new'),
    ('NORMAL', 'xmas16old', 19855, 'xmas_c17_man', 109, 109, 'new'),
    ('NORMAL', 'xmas16old', 19893, 'xmas_c17_wall', 110, 110, 'new'),
    ('NORMAL', 'xmas16old', 19887, 'xmas_c17_window', 111, 111, 'new'),
    ('NORMAL', 'xmas16old', 19861, 'xmas_c17_roof', 112, 112, 'new'),
    ('NORMAL', 'xmas16old', 19869, 'xmas_c17_lamp', 113, 113, 'new'),
    ('NORMAL', 'xmas16old', 19901, 'xmas_c17_boy', 114, 114, 'new'),
    ('NORMAL', 'xmas16old', 19870, 'xmas_c17_pavement', 115, 115, 'new'),
    ('NORMAL', 'xmas16old', 19885, 'xmas_c17_cobbleroad', 116, 116, 'new'),
    ('NORMAL', 'xmas16old', 19871, 'xmas_c17_smallpavement', 117, 117, 'new'),
    ('NORMAL', 'xmas16old', 19862, 'xmas_c17_door', 118, 118, 'new'),
    ('NORMAL', 'xmas16old', 19882, 'xmas_c17_teashop', 119, 119, 'new'),
    ('NORMAL', 'xmas16old', 19894, 'xmas_c17_pillar', 120, 120, 'new'),
    ('NORMAL', 'xmas16old', 19918, 'xmas_c17_pub1', 121, 121, 'new'),
    ('NORMAL', 'xmas16old', 19903, 'xmas_c17_pub2', 122, 122, 'new'),
    ('NORMAL', 'xmas16old', 19868, 'xmas_c17_hangingbasket', 123, 123, 'new'),
    ('NORMAL', 'xmas16old', 19919, 'xmas_c17_gate', 124, 124, 'new'),
    ('NORMAL', 'xmas16old', 19897, 'xmas_c17_fence', 125, 125, 'new'),
    ('NORMAL', 'xmas16old', 19888, 'xmas_c17_fencecorner', 126, 126, 'new'),
    ('NORMAL', 'xmas16old', 20008, 'xmas_c16_banner', 127, 127, 'new'),
    ('NORMAL', 'xmas16old', 20007, 'xmas_c16_wreathdeco', 128, 128, 'new'),
    ('NORMAL', 'xmas16old', 20009, 'xmas_c16_chair', 129, 129, 'new'),
    ('NORMAL', 'xmas16old', 19001, 'xmas_c16_painting', 130, 130, 'new'),
    ('NORMAL', 'xmas16old', 18973, 'xmas_c16_door', 131, 131, 'new'),
    ('NORMAL', 'xmas16old', 18992, 'xmas_c16_pillarlight', 132, 132, 'new'),
    ('NORMAL', 'xmas16old', 18982, 'xmas_c16_rug', 133, 133, 'new'),
    ('NORMAL', 'xmas16old', 18980, 'xmas_c16_food1', 134, 134, 'new'),
    ('NORMAL', 'xmas16old', 18958, 'xmas_c16_food2', 135, 135, 'new'),
    ('NORMAL', 'xmas16old', 18965, 'xmas_c16_food3', 136, 136, 'new'),
    ('NORMAL', 'xmas16old', 18963, 'xmas_c16_dresser', 137, 137, 'new'),
    ('NORMAL', 'xmas16old', 18987, 'xmas_c16_wall', 138, 138, 'new'),
    ('NORMAL', 'xmas16old', 18941, 'xmas_c16_dvdr', 139, 139, 'new'),
    ('NORMAL', 'xmas16old', 18990, 'xmas_c16_candles', 140, 140, 'new'),
    ('NORMAL', 'xmas16old', 18959, 'xmas_c16_roundtable', 141, 141, 'new'),
    ('NORMAL', 'xmas16old', 18945, 'xmas_c16_deskitems', 142, 142, 'new'),
    ('NORMAL', 'xmas16old', 18950, 'xmas_c16_presentstack', 143, 143, 'new'),
    ('NORMAL', 'xmas16old', 18944, 'xmas_c16_woodtile', 144, 144, 'new'),
    ('NORMAL', 'xmas16old', 18939, 'xmas_c16_woodfloor', 145, 145, 'new'),
    ('NORMAL', 'xmas16old', 18977, 'xmas_c16_deskcandles', 146, 146, 'new'),
    ('NORMAL', 'xmas16old', 17066, 'xmas_c15_poinsettia', 147, 147, 'new'),
    ('NORMAL', 'xmas16old', 17093, 'xmas_c15_store3', 148, 148, 'new'),
    ('NORMAL', 'xmas16old', 17075, 'xmas_c15_bndstnd', 149, 149, 'new'),
    ('NORMAL', 'xmas16old', 17101, 'xmas_c15_mntn', 150, 150, 'new'),
    ('NORMAL', 'xmas16old', 17110, 'xmas_c15_decotree', 151, 151, 'new'),
    ('NORMAL', 'xmas16old', 17090, 'xmas_c15_reindeer', 152, 152, 'new'),
    ('NORMAL', 'xmas16old', 17074, 'xmas_c15_snow', 153, 153, 'new'),
    ('NORMAL', 'xmas16old', 17111, 'xmas_c15_stone', 154, 154, 'new'),
    ('NORMAL', 'xmas16old', 17056, 'xmas_c15_roof1', 155, 155, 'new'),
    ('NORMAL', 'xmas16old', 17077, 'xmas_c15_roof2', 156, 156, 'new'),
    ('NORMAL', 'xmas16old', 17116, 'xmas_c15_buildmid1', 157, 157, 'new'),
    ('NORMAL', 'xmas16old', 17103, 'xmas_c15_buildmid2', 158, 158, 'new'),
    ('NORMAL', 'xmas16old', 17067, 'xmas_c15_buildbase1', 159, 159, 'new'),
    ('NORMAL', 'xmas16old', 17061, 'xmas_c15_buildbase2', 160, 160, 'new'),
    ('NORMAL', 'xmas16old', 17073, 'xmas_c15_stall', 161, 161, 'new'),
    ('NORMAL', 'xmas16old', 17054, 'xmas_c15_store1', 162, 162, 'new'),
    ('NORMAL', 'xmas16old', 17072, 'xmas_c15_store2', 163, 163, 'new'),
    ('NORMAL', 'xmas16old', 17063, 'xmas_c15_store4', 164, 164, 'new'),
    ('NORMAL', 'xmas16old', 17095, 'xmas_c15_arch', 165, 165, 'new'),
    ('NORMAL', 'xmas16old', 17108, 'xmas_c15_alpinetree', 166, 166, 'new'),
    ('NORMAL', 'xmas16old', 17105, 'xmas_c15_snwbush', 167, 167, 'new'),
    ('NORMAL', 'xmas16old', 17115, 'xmas_c15_mlight', 168, 168, 'new'),
    ('NORMAL', 'xmas16old', 17058, 'xmas_c15_fnc', 169, 169, 'new'),
    ('NORMAL', 'xmas16old', 17068, 'xmas_c15_crnr', 170, 170, 'new'),
    ('NORMAL', 'xmas16old', 14368, 'xmas14_lights1', 171, 171, 'new'),
    ('NORMAL', 'xmas16old', 14369, 'xmas14_lights2', 172, 172, 'new'),
    ('NORMAL', 'xmas16old', 14374, 'xmas14_lobsterdin', 173, 173, 'new'),
    ('NORMAL', 'xmas16old', 14423, 'xmas14_santastuck', 174, 174, 'new'),
    ('NORMAL', 'xmas16old', 14355, 'xmas14_beachhut', 175, 175, 'new'),
    ('NORMAL', 'xmas16old', 14375, 'xmas14_festivehut', 176, 176, 'new'),
    ('NORMAL', 'xmas16old', 14360, 'xmas14_tele', 177, 177, 'new'),
    ('NORMAL', 'xmas16old', 14363, 'xmas14_sunbeams', 178, 178, 'new'),
    ('NORMAL', 'xmas16old', 14364, 'xmas14_sand', 179, 179, 'new'),
    ('NORMAL', 'xmas16old', 14372, 'xmas14_palm', 180, 180, 'new'),
    ('NORMAL', 'xmas16old', 14362, 'xmas14_table', 181, 181, 'new'),
    ('NORMAL', 'xmas16old', 14366, 'xmas14_chair', 182, 182, 'new'),
    ('NORMAL', 'xmas16old', 14353, 'xmas14_stages1', 183, 183, 'new'),
    ('NORMAL', 'xmas16old', 14358, 'xmas14_stages2', 184, 184, 'new'),
    ('NORMAL', 'xmas16old', 14370, 'xmas14_starfish', 185, 185, 'new'),
    ('NORMAL', 'xmas16old', 14403, 'xmas14_santateller', 186, 186, 'new'),
    ('NORMAL', 'xmas16old', 14406, 'xmas14_hammock', 187, 187, 'new'),
    ('NORMAL', 'xmas16old', 14371, 'xmas14_inflatabletree', 188, 188, 'new'),
    ('NORMAL', 'xmas16old', 14356, 'xmas14_divider', 189, 189, 'new'),
    ('NORMAL', 'xmas16old', 14361, 'xmas14_corner1', 190, 190, 'new'),
    ('NORMAL', 'xmas16old', 14352, 'xmas14_corner2', 191, 191, 'new'),
    ('NORMAL', 'xmas16old', 14365, 'xmas14_gate1', 192, 192, 'new'),
    ('NORMAL', 'xmas16old', 14367, 'xmas14_gate2', 193, 193, 'new'),
    ('NORMAL', 'xmas16old', 14357, 'xmas14_tikibar', 194, 194, 'new'),
    ('NORMAL', 'xmas16old', 14354, 'xmas14_tikibar2', 195, 195, 'new'),
    ('NORMAL', 'xmas16old', 14359, 'xmas14_snowman', 196, 196, 'new'),
    ('NORMAL', 'xmas16old', 14351, 'xmas14_recliner', 197, 197, 'new'),
    ('NORMAL', 'xmas16old', 13213, 'xmas13_paintsplat1', 198, 198, 'new'),
    ('NORMAL', 'xmas16old', 13219, 'xmas13_paintsplat2', 199, 199, 'new'),
    ('NORMAL', 'xmas16old', 13217, 'xmas13_paintsplat3', 200, 200, 'new'),
    ('NORMAL', 'xmas16old', 13218, 'xmas13_paintsplat4', 201, 201, 'new'),
    ('NORMAL', 'xmas16old', 13035, 'xmas13_chair', 202, 202, 'new'),
    ('NORMAL', 'xmas16old', 13204, 'xmas13_shelves', 203, 203, 'new'),
    ('NORMAL', 'xmas16old', 13216, 'xmas13_candycane1', 204, 204, 'new'),
    ('NORMAL', 'xmas16old', 13241, 'xmas13_eggnogbowl', 205, 205, 'new'),
    ('NORMAL', 'xmas16old', 13024, 'xmas13_table', 206, 206, 'new'),
    ('NORMAL', 'xmas16old', 13029, 'xmas13_block1', 207, 207, 'new'),
    ('NORMAL', 'xmas16old', 13021, 'xmas13_block2', 208, 208, 'new'),
    ('NORMAL', 'xmas16old', 13036, 'xmas13_floor', 209, 209, 'new'),
    ('NORMAL', 'xmas16old', 13203, 'xmas13_rug', 210, 210, 'new'),
    ('NORMAL', 'xmas16old', 13205, 'xmas13_pillar', 211, 211, 'new'),
    ('NORMAL', 'xmas16old', 13248, 'xmas13_toolbox', 212, 212, 'new'),
    ('NORMAL', 'xmas16old', 13242, 'xmas13_eggnogglass', 213, 213, 'new'),
    ('NORMAL', 'xmas16old', 13225, 'xmas13_toyblock1', 214, 214, 'new'),
    ('NORMAL', 'xmas16old', 13222, 'xmas13_toyblock2', 215, 215, 'new'),
    ('NORMAL', 'xmas16old', 13223, 'xmas13_toyblock4', 216, 216, 'new'),
    ('NORMAL', 'xmas16old', 13240, 'xmas13_mincepies', 217, 217, 'new'),
    ('NORMAL', 'xmas16old', 13221, 'xmas13_bucket1', 218, 218, 'new'),
    ('NORMAL', 'xmas16old', 13026, 'xmas13_snack', 219, 219, 'new'),
    ('NORMAL', 'xmas16old', 13245, 'xmas13_jack', 220, 220, 'new'),
    ('NORMAL', 'xmas16old', 13220, 'xmas13_candycane2', 221, 221, 'new'),
    ('NORMAL', 'xmas16old', 13215, 'xmas13_light', 222, 222, 'new'),
    ('NORMAL', 'xmas16old', 13214, 'xmas13_gingerbread', 223, 223, 'new'),
    ('NORMAL', 'xmas16old', 13207, 'xmas13_tools1', 224, 224, 'new'),
    ('NORMAL', 'xmas16old', 13224, 'xmas13_toyblock3', 225, 225, 'new'),
    ('NORMAL', 'xmas16old', 11829, 'xmas12_pillar1', 226, 226, 'new'),
    ('NORMAL', 'xmas16old', 11827, 'xmas12_pillar2', 227, 227, 'new'),
    ('NORMAL', 'xmas16old', 11830, 'xmas12_pillar3', 228, 228, 'new'),
    ('NORMAL', 'xmas16old', 11826, 'xmas12_fireplace', 229, 229, 'new'),
    ('NORMAL', 'xmas16old', 11816, 'xmas12_bardesk', 230, 230, 'new'),
    ('NORMAL', 'xmas16old', 11849, 'xmas12_cfloor', 231, 231, 'new'),
    ('NORMAL', 'xmas16old', 11851, 'xmas12_cfloorbig', 232, 232, 'new'),
    ('NORMAL', 'xmas16old', 11822, 'xmas12_chair', 233, 233, 'new'),
    ('NORMAL', 'xmas16old', 11815, 'xmas12_floortile', 234, 234, 'new'),
    ('NORMAL', 'xmas16old', 11848, 'xmas12_floortile2', 235, 235, 'new'),
    ('NORMAL', 'xmas16old', 11817, 'xmas12_pork', 236, 236, 'new'),
    ('NORMAL', 'xmas16old', 11847, 'xmas12_snack', 237, 237, 'new'),
    ('NORMAL', 'xmas16old', 11819, 'xmas12_table', 238, 238, 'new'),
    ('NORMAL', 'xmas16old', 11832, 'xmas12_torch', 239, 239, 'new'),
    ('NORMAL', 'xmas16old', 11823, 'xmas12_wall_in', 240, 240, 'new'),
    ('NORMAL', 'xmas16old', 11825, 'xmas12_wall_out', 241, 241, 'new'),
    ('NORMAL', 'xmas16old', 11824, 'xmas12_window', 242, 242, 'new'),
    ('NORMAL', 'xmas16old', 11828, 'xmas12_barrel', 243, 243, 'new'),
    ('NORMAL', 'xmas16old', 10627, 'xmas11_stove', 244, 244, 'new'),
    ('NORMAL', 'xmas16old', 10636, 'xmas2011_aurora2', 245, 245, 'new'),
    ('NORMAL', 'xmas16old', 10615, 'xmas2011_aurora1', 246, 246, 'new'),
    ('NORMAL', 'xmas16old', 10728, 'xmas11_cuckoo', 247, 247, 'new'),
    ('NORMAL', 'xmas16old', 10639, 'xmas11_chair', 248, 248, 'new'),
    ('NORMAL', 'xmas16old', 10676, 'xmas11_chair_2', 249, 249, 'new'),
    ('NORMAL', 'xmas16old', 10683, 'xmas11_chair_3', 250, 250, 'new'),
    ('NORMAL', 'xmas16old', 10681, 'xmas11_chair_4', 251, 251, 'new'),
    ('NORMAL', 'xmas16old', 10632, 'xmas11_comfy_bench', 252, 252, 'new'),
    ('NORMAL', 'xmas16old', 10678, 'xmas11_comfy_bench_2', 253, 253, 'new'),
    ('NORMAL', 'xmas16old', 10682, 'xmas11_comfy_bench_3', 254, 254, 'new'),
    ('NORMAL', 'xmas16old', 10680, 'xmas11_comfy_bench_4', 255, 255, 'new'),
    ('NORMAL', 'xmas16old', 10614, 'xmas11_comfy_chair', 256, 256, 'new'),
    ('NORMAL', 'xmas16old', 10675, 'xmas11_comfy_chair_2', 257, 257, 'new'),
    ('NORMAL', 'xmas16old', 10670, 'xmas11_comfy_chair_3', 258, 258, 'new'),
    ('NORMAL', 'xmas16old', 10679, 'xmas11_comfy_chair_4', 259, 259, 'new'),
    ('NORMAL', 'xmas16old', 10645, 'xmas11_elewood', 260, 260, 'new'),
    ('NORMAL', 'xmas16old', 10625, 'xmas11_firewood', 261, 261, 'new'),
    ('NORMAL', 'xmas16old', 10622, 'xmas11_footstool', 262, 262, 'new'),
    ('NORMAL', 'xmas16old', 10684, 'xmas11_footstool_2', 263, 263, 'new'),
    ('NORMAL', 'xmas16old', 10685, 'xmas11_footstool_3', 264, 264, 'new'),
    ('NORMAL', 'xmas16old', 10674, 'xmas11_footstool_4', 265, 265, 'new'),
    ('NORMAL', 'xmas16old', 10638, 'xmas11_nghtstnd', 266, 266, 'new'),
    ('NORMAL', 'xmas16old', 10613, 'xmas11_sofatable', 267, 267, 'new'),
    ('NORMAL', 'xmas16old', 10616, 'xmas11_stonedivider', 268, 268, 'new'),
    ('NORMAL', 'xmas16old', 10629, 'xmas11_stonefloor', 269, 269, 'new'),
    ('NORMAL', 'xmas16old', 10626, 'xmas11_stool', 270, 270, 'new'),
    ('NORMAL', 'xmas16old', 10671, 'xmas11_stool_2', 271, 271, 'new'),
    ('NORMAL', 'xmas16old', 10673, 'xmas11_stool_3', 272, 272, 'new'),
    ('NORMAL', 'xmas16old', 10672, 'xmas11_stool_4', 273, 273, 'new'),
    ('NORMAL', 'xmas16old', 10650, 'xmas11_wall', 274, 274, 'new'),
    ('NORMAL', 'xmas16old', 10619, 'xmas11_woodfloor', 275, 275, 'new'),
    ('NORMAL', 'xmas16old', 10641, 'xmas2011_balrail', 276, 276, 'new'),
    ('NORMAL', 'xmas16old', 10633, 'xmas2011_icefall', 277, 277, 'new'),
    ('NORMAL', 'xmas16old', 10640, 'xmas2011_rock1', 278, 278, 'new'),
    ('NORMAL', 'xmas16old', 10643, 'xmas2011_rock2', 279, 279, 'new'),
    ('NORMAL', 'xmas16old', 10628, 'xmas2011_snowlog', 280, 280, 'new'),
    ('NORMAL', 'xmas16old', 10624, 'xmas2011_tree1', 281, 281, 'new'),
    ('NORMAL', 'xmas16old', 10618, 'xmas2011_tree2', 282, 282, 'new'),
    ('NORMAL', 'xmas16old', 10644, 'xmas2011_tree3', 283, 283, 'new'),
    ('NORMAL', 'xmas16old', 10642, 'xmas2011_tree4', 284, 284, 'new'),
    ('NORMAL', 'xmas16old', 9202, 'es_wpost', 285, 285, 'new'),
    ('NORMAL', 'xmas16old', 10667, 'xmas_giftbag', 286, 286, 'new'),
    ('NORMAL', 'xmas16old', 9215, 'es_roaster', 287, 287, 'new'),
    ('NORMAL', 'xmas16old', 9229, 'es_build1', 288, 288, 'new'),
    ('NORMAL', 'xmas16old', 9231, 'es_build2', 289, 289, 'new'),
    ('NORMAL', 'xmas16old', 9233, 'es_build3', 290, 290, 'new'),
    ('NORMAL', 'xmas16old', 9230, 'es_build4', 291, 291, 'new'),
    ('NORMAL', 'xmas16old', 9213, 'es_skating_ice', 292, 292, 'new'),
    ('NORMAL', 'xmas16old', 9206, 'es_fnc_1', 293, 293, 'new'),
    ('NORMAL', 'xmas16old', 9191, 'es_fnc_2', 294, 294, 'new'),
    ('NORMAL', 'xmas16old', 9198, 'es_fnc_crnr', 295, 295, 'new'),
    ('NORMAL', 'xmas16old', 9288, 'es_big1', 296, 296, 'new'),
    ('NORMAL', 'xmas16old', 9316, 'es_big2', 297, 297, 'new'),
    ('NORMAL', 'xmas16old', 9315, 'es_big3', 298, 298, 'new'),
    ('NORMAL', 'xmas16old', 9193, 'es_sidewalk', 299, 299, 'new'),
    ('NORMAL', 'xmas16old', 9194, 'es_statue', 300, 300, 'new'),
    ('NORMAL', 'xmas16old', 9189, 'es_bench', 301, 301, 'new'),
    ('NORMAL', 'xmas16old', 9235, 'es_window', 302, 302, 'new'),
    ('NORMAL', 'xmas16old', 9217, 'es_santa', 303, 303, 'new'),
    ('NORMAL', 'xmas16old', 9190, 'es_icestar', 304, 304, 'new'),
    ('NORMAL', 'xmas16old', 9208, 'es_icestar_g', 305, 305, 'new'),
    ('NORMAL', 'xmas16old', 9222, 'es_icestar_r', 306, 306, 'new'),
    ('NORMAL', 'xmas16old', 9226, 'es_icestar_y', 307, 307, 'new'),
    ('NORMAL', 'xmas16old', 9212, 'es_lmppst', 308, 308, 'new'),
    ('NORMAL', 'xmas16old', 4557, 'xm09_stocking', 309, 309, 'new'),
    ('NORMAL', 'xmas16old', 4548, 'xm09_candyCane', 310, 310, 'new'),
    ('NORMAL', 'xmas16old', 4628, 'xm09_frplc', 311, 311, 'new'),
    ('NORMAL', 'xmas16old', 4571, 'xm09_bauble_9', 312, 312, 'new'),
    ('NORMAL', 'xmas16old', 4560, 'xm09_bauble_19', 313, 313, 'new'),
    ('NORMAL', 'xmas16old', 4569, 'xm09_bauble_23', 314, 314, 'new'),
    ('NORMAL', 'xmas16old', 4563, 'xm09_bauble_25', 315, 315, 'new'),
    ('NORMAL', 'xmas16old', 4623, 'xm09_firwall', 316, 316, 'new'),
    ('NORMAL', 'xmas16old', 4624, 'xm09_forestwall', 317, 317, 'new'),
    ('NORMAL', 'xmas16old', 4627, 'xm09_lodgewall', 318, 318, 'new'),
    ('NORMAL', 'xmas16old', 4611, 'xm09_man_a', 319, 319, 'new'),
    ('NORMAL', 'xmas16old', 4609, 'xm09_man_b', 320, 320, 'new'),
    ('NORMAL', 'xmas16old', 4610, 'xm09_man_c', 321, 321, 'new'),
    ('NORMAL', 'xmas16old', 4616, 'xm09_table', 322, 322, 'new'),
    ('NORMAL', 'xmas16old', 4547, 'xm09_lrgBauble', 323, 323, 'new'),
    ('NORMAL', 'xmas16old', 4621, 'xm09_bench', 324, 324, 'new'),
    ('NORMAL', 'xmas16old', 3106, 'campfire', 325, 325, 'new'),
    ('NORMAL', 'xmas16old', 3112, 'xmas08_hole', 326, 326, 'new'),
    ('NORMAL', 'xmas16old', 3138, 'xmas08_cubetree', 327, 327, 'new'),
    ('NORMAL', 'xmas16old', 3133, 'xmas08_chair', 328, 328, 'new'),
    ('NORMAL', 'xmas16old', 3124, 'xmas08_dvdr1', 329, 329, 'new'),
    ('NORMAL', 'xmas16old', 3102, 'xmas08_dvdr2', 330, 330, 'new'),
    ('NORMAL', 'xmas16old', 3117, 'xmas08_geysir', 331, 331, 'new'),
    ('NORMAL', 'xmas16old', 3118, 'xmas08_hottub', 332, 332, 'new'),
    ('NORMAL', 'xmas16old', 3134, 'xmas08_icerug', 333, 333, 'new'),
    ('NORMAL', 'xmas16old', 3099, 'xmas08_icetree', 334, 334, 'new'),
    ('NORMAL', 'xmas16old', 3143, 'xmas08_icewall', 335, 335, 'new'),
    ('NORMAL', 'xmas16old', 3100, 'xmas08_lantern', 336, 336, 'new'),
    ('NORMAL', 'xmas16old', 3137, 'xmas08_snowpl', 337, 337, 'new'),
    ('NORMAL', 'xmas16old', 3141, 'xmas08_table', 338, 338, 'new'),
    ('NORMAL', 'xmas16old', 3144, 'xmas08_wallpaper', 339, 339, 'new'),
    ('NORMAL', 'xmas16old', 1887, 'xmas_icelamp', 340, 340, 'new'),
    ('NORMAL', 'xmas16old', 3114, 'xmas_snow', 341, 341, 'new'),
    ('NORMAL', 'xmas16old', 1897, 'xmas_cstl_twr', 342, 342, 'new'),
    ('NORMAL', 'xmas16old', 1892, 'xmas_cstl_wall', 343, 343, 'new'),
    ('NORMAL', 'xmas16old', 1882, 'xmas_cstl_gate', 344, 344, 'new'),
    ('NORMAL', 'xmas16old', 1900, 'Christmas Reindeer Poop', 345, 345, 'new'),
    ('NORMAL', 'xmas16old', 1881, 'Christmas maze shrubbery', 346, 346, 'new'),
    ('NORMAL', 'xmas16old', 1886, 'Christmas mazegate', 347, 347, 'new'),
    ('NORMAL', 'xmas16old', 1884, 'Christmas Tree 6 Bling', 348, 348, 'new'),
    ('NORMAL', 'xmas16old', 5842, 'a2 xmas duck', 349, 349, 'new'),
    ('NORMAL', 'xmas16old', 376, 'a1 house', 350, 350, 'new'),
    ('NORMAL', 'xmas16old', 377, 'a1 house2', 351, 351, 'new'),
    ('NORMAL', 'xmas16old', 178, 'A1 KYNTTILA1', 352, 352, 'new'),
    ('NORMAL', 'xmas16old', 179, 'A1 KYNTTILA2', 353, 353, 'new'),
    ('NORMAL', 'xmas16old', 235, 'A2 HYASINTTIS', 354, 354, 'new'),
    ('NORMAL', 'xmas16old', 234, 'A2 HYASINTTIP', 355, 355, 'new'),
    ('NORMAL', 'xmas16old', 233, 'A2 JOULUTAHTI', 356, 356, 'new'),
    ('NORMAL', 'xmas16old', 176, 'A2 KYNTTILAT1', 357, 357, 'new'),
    ('NORMAL', 'xmas16old', 177, 'A2 KYNTTILAT2', 358, 358, 'new'),
    ('NORMAL', 'xmas16old', 375, 'a2 tree2', 359, 359, 'new'),
    ('NORMAL', 'xmas16old', 373, 'a2 tree3', 360, 360, 'new'),
    ('NORMAL', 'xmas16old', 193, 'A2 tree4', 361, 361, 'new'),
    ('NORMAL', 'xmas16old', 194, 'A2 tree5', 362, 362, 'new'),
    ('NORMAL', 'xmas16old', 1899, 'Christmas Tree 7 Snow', 363, 363, 'new'),
    ('NORMAL', 'xmas16old', 979, 'pudding', 364, 364, 'new'),
    ('NORMAL', 'xmas16old', 11833, 'a2 turkey', 365, 365, 'new'),
    ('NORMAL', 'xmas16old', 1894, 'Christmas Sleigh', 366, 366, 'new'),
    ('NORMAL', 'xmas16old', 268, 'poster 20', 367, 367, 'new'),
    ('NORMAL', 'xmas16old', 269, 'poster 21', 368, 368, 'new'),
    ('NORMAL', 'xmas16old', 271, 'poster 23', 369, 369, 'new'),
    ('NORMAL', 'xmas16old', 273, 'poster 25', 370, 370, 'new'),
    ('NORMAL', 'xmas16old', 275, 'poster 26', 371, 371, 'new'),
    ('NORMAL', 'xmas16old', 276, 'poster 27', 372, 372, 'new'),
    ('NORMAL', 'xmas16old', 277, 'poster 28', 373, 373, 'new'),
    ('NORMAL', 'xmas16old', 278, 'poster 29', 374, 374, 'new'),
    ('NORMAL', 'xmas16old', 279, 'poster 30', 375, 375, 'new'),
    ('NORMAL', 'xmas16old', 317, 'poster 46', 376, 376, 'new'),
    ('NORMAL', 'xmas16old', 318, 'poster 47', 377, 377, 'new'),
    ('NORMAL', 'xmas16old', 319, 'poster 48', 378, 378, 'new'),
    ('NORMAL', 'xmas16old', 320, 'poster 49', 379, 379, 'new'),
    ('NORMAL', 'xmas16old', 27113, 'xmas_c22_penguincrafting', 380, 380, 'new'),
    ('NORMAL', 'xmas16old', 27082, 'xmas_c22_reindeercrafting', 381, 381, 'new'),
    ('NORMAL', 'xmas16old', 27119, 'xmas_c22_snowymountainbg', 382, 382, 'new'),
    ('NORMAL', 'xmas16old', 27103, 'xmas_c22_treebuild', 383, 383, 'new'),
    ('NORMAL', 'xmas16old', 27105, 'xmas_c22_stonelight', 384, 384, 'new'),
    ('NORMAL', 'xmas16old', 27117, 'xmas_c22_slalompole1', 385, 385, 'new'),
    ('NORMAL', 'xmas16old', 27104, 'xmas_c22_slalompole2', 386, 386, 'new'),
    ('NORMAL', 'xmas16old', 27072, 'xmas_c22_slalompole3', 387, 387, 'new'),
    ('NORMAL', 'xmas16old', 27097, 'xmas_c22_slalompole4', 388, 388, 'new'),
    ('NORMAL', 'xmas16old', 27096, 'xmas_c22_door', 389, 389, 'new'),
    ('NORMAL', 'xmas16old', 27080, 'xmas_c22_roofblock', 390, 390, 'new'),
    ('NORMAL', 'xmas16old', 27106, 'xmas_c22_windowwall', 391, 391, 'new'),
    ('NORMAL', 'xmas16old', 27107, 'xmas_c22_pillar', 392, 392, 'new'),
    ('NORMAL', 'xmas16old', 27057, 'xmas_c22_xmaslighthanging', 393, 393, 'new'),
    ('NORMAL', 'xmas16old', 27085, 'xmas_c22_fondue', 394, 394, 'new'),
    ('NORMAL', 'xmas16old', 27083, 'xmas_c22_snowwindow', 395, 395, 'new'),
    ('NORMAL', 'xmas16old', 27052, 'xmas_c22_woodenfloor', 396, 396, 'new'),
    ('NORMAL', 'xmas16old', 27053, 'xmas_c22_treetable', 397, 397, 'new'),
    ('NORMAL', 'xmas16old', 27087, 'xmas_c22_cosyhangingbed', 398, 398, 'new'),
    ('NORMAL', 'xmas16old', 27098, 'xmas_c22_sleigh', 399, 399, 'new'),
    ('NORMAL', 'xmas16old', 27109, 'xmas_c22_elewoodv2', 400, 400, 'new'),
    ('NORMAL', 'xmas16old', 27061, 'xmas_c22_candycanedivider', 401, 401, 'new'),
    ('NORMAL', 'xmas16old', 27100, 'xmas_c22_hangingwalllights', 402, 402, 'new'),
    ('NORMAL', 'xmas16old', 27055, 'xmas_c22_gingerbreaddivider', 403, 403, 'new'),
    ('NORMAL', 'xmas16old', 27091, 'xmas_c22_elfhelper', 404, 404, 'new'),
    ('NORMAL', 'xmas16old', 27065, 'xmas_c22_signs', 405, 405, 'new'),
    ('NORMAL', 'xmas16old', 27108, 'xmas_c22_bigroof', 406, 406, 'new'),
    ('NORMAL', 'xmas16old', 27114, 'xmas_c22_windowroof', 407, 407, 'new'),
    ('NORMAL', 'xmas16old', 27062, 'xmas_c22_roof', 408, 408, 'new'),
    ('NORMAL', 'xmas16old', 29029, 'xmas_c23_folliagewalldecor', 409, 409, 'new'),
    ('NORMAL', 'xmas16old', 29016, 'xmas_c23_folliageceilingdecor', 410, 410, 'new'),
    ('NORMAL', 'xmas16old', 29023, 'xmas_c23_displaywall', 411, 411, 'new'),
    ('NORMAL', 'xmas16old', 29041, 'xmas_c23_wall', 412, 412, 'new'),
    ('NORMAL', 'xmas16old', 29033, 'xmas_c23_mirrors', 413, 413, 'new'),
    ('NORMAL', 'xmas16old', 28987, 'xmas_c23_checkerfloor', 414, 414, 'new'),
    ('NORMAL', 'xmas16old', 29019, 'xmas_c23_door', 415, 415, 'new'),
    ('NORMAL', 'xmas16old', 29001, 'xmas_c23_counter', 416, 416, 'new'),
    ('NORMAL', 'xmas16old', 28998, 'xmas_c23_cakedisplaytree', 417, 417, 'new'),
    ('NORMAL', 'xmas16old', 28989, 'xmas_c23_chocolatedispenser', 418, 418, 'new'),
    ('NORMAL', 'xmas16old', 28995, 'xmas_c23_goldenutensils', 419, 419, 'new'),
    ('NORMAL', 'xmas16old', 29038, 'xmas_c23_chocolatesnowman', 420, 420, 'new'),
    ('NORMAL', 'xmas16old', 29000, 'xmas_c23_teacupchair', 421, 421, 'new'),
    ('NORMAL', 'xmas16old', 29015, 'xmas_c23_traywheeler', 422, 422, 'new'),
    ('NORMAL', 'xmas16old', 28994, 'xmas_c23_shelf', 423, 423, 'new'),
    ('NORMAL', 'xmas16old', 28996, 'xmas_c23_macaronchair', 424, 424, 'new'),
    ('NORMAL', 'xmas16old', 29035, 'xmas_c23_cocoadecor', 425, 425, 'new'),
    ('NORMAL', 'xmas16old', 29002, 'xmas_c23_chocolatedisplay1', 426, 426, 'new'),
    ('NORMAL', 'xmas16old', 29005, 'xmas_c23_chocolatedisplay2', 427, 427, 'new'),
    ('NORMAL', 'xmas16old', 29020, 'xmas_c23_mousechef', 428, 428, 'new'),
    ('NORMAL', 'xmas16old', 28969, 'xmas_c23_chocolatewall', 429, 429, 'new'),
    ('NORMAL', 'xmas16old', 31214, 'xmas_c24_retrotree', 430, 430, 'new'),
    ('NORMAL', 'xmas16old', 31246, 'xmas_c24_wallpaper', 431, 431, 'new'),
    ('NORMAL', 'xmas16old', 31190, 'xmas_c24_minitree', 432, 432, 'new'),
    ('NORMAL', 'xmas16old', 31229, 'xmas_c24_wreath', 433, 433, 'new'),
    ('NORMAL', 'xmas16old', 31209, 'xmas_c24_brokenbaubles', 434, 434, 'new'),
    ('NORMAL', 'xmas16old', 31269, 'xmas_c24_snowtrap', 435, 435, 'new'),
    ('NORMAL', 'xmas16old', 31240, 'xmas_c24_presentrap', 436, 436, 'new'),
    ('NORMAL', 'xmas16old', 31204, 'xmas_c24_baubletrap', 437, 437, 'new'),
    ('NORMAL', 'xmas16old', 31245, 'xmas_c24_snowywindows', 438, 438, 'new'),
    ('NORMAL', 'xmas16old', 31244, 'xmas_c24_sunnywindows', 439, 439, 'new'),
    ('NORMAL', 'xmas16old', 31221, 'xmas_c24_singlesofa', 440, 440, 'new'),
    ('NORMAL', 'xmas16old', 31191, 'xmas_c24_doublesofa', 441, 441, 'new'),
    ('NORMAL', 'xmas16old', 31194, 'xmas_c24_coffeetable', 442, 442, 'new'),
    ('NORMAL', 'xmas16old', 31202, 'xmas_c24_tvcabinet', 443, 443, 'new'),
    ('NORMAL', 'xmas16old', 31216, 'xmas_c24_dinningchair', 444, 444, 'new'),
    ('NORMAL', 'xmas16old', 31217, 'xmas_c24_diningtable', 445, 445, 'new'),
    ('NORMAL', 'xmas16old', 31198, 'xmas_c24_plate', 446, 446, 'new'),
    ('NORMAL', 'xmas16old', 31241, 'xmas_c24_foilstar', 447, 447, 'new'),
    ('NORMAL', 'xmas16old', 31236, 'xmas_c24_foildecor2', 448, 448, 'new'),
    ('NORMAL', 'xmas16old', 31211, 'xmas_c24_papersnowflakes', 449, 449, 'new'),
    ('NORMAL', 'xmas16old', 31210, 'xmas_c24_naughtynicelist', 450, 450, 'new'),
    ('NORMAL', 'xmas16old', 31184, 'xmas_c24_mugs', 451, 451, 'new'),
    ('NORMAL', 'xmas16old', 31225, 'xmas_c24_teapot', 452, 452, 'new'),
    ('NORMAL', 'xmas16old', 31243, 'xmas_c24_snacks1', 453, 453, 'new'),
    ('NORMAL', 'xmas16old', 31203, 'xmas_c24_snacks2', 454, 454, 'new'),
    ('NORMAL', 'xmas16old', 31223, 'xmas_c24_snacks3', 455, 455, 'new'),
    ('NORMAL', 'xmas16old', 31222, 'xmas_c24_batterycandle', 456, 456, 'new'),
    ('NORMAL', 'xmas16old', 33142, 'xmas_c25_largeicehole', 457, 457, 'new'),
    ('NORMAL', 'xmas16old', 33141, 'xmas_c25_snowytree', 458, 458, 'new'),
    ('NORMAL', 'xmas16old', 33135, 'xmas_c25_pixeltree', 459, 459, 'new'),
    ('NORMAL', 'xmas16old', 33116, 'xmas_c25_treetopper1', 460, 460, 'new'),
    ('NORMAL', 'xmas16old', 33139, 'xmas_c25_treetopper2', 461, 461, 'new'),
    ('NORMAL', 'xmas16old', 33129, 'xmas_c25_treetopper3', 462, 462, 'new'),
    ('NORMAL', 'xmas16old', 33138, 'xmas_c25_tree1a', 463, 463, 'new'),
    ('NORMAL', 'xmas16old', 33108, 'xmas_c25_tree1b', 464, 464, 'new'),
    ('NORMAL', 'xmas16old', 33115, 'xmas_c25_tree1c', 465, 465, 'new'),
    ('NORMAL', 'xmas16old', 19916, 'xmas_c17_horse', 466, 466, 'new'),
    ('NORMAL', 'ducket_furni', 35444, 'ducket_c26_plantpot', 0, 0, 'insert'),
    ('NORMAL', 'ducket_furni', 35443, 'ducket_c26_birdfeeder', 1, 1, 'insert'),
    ('NORMAL', 'ducket_furni', 35451, 'ducket_c27_wateringcan', 2, 2, 'insert'),
    ('NORMAL', 'ducket_furni', 35450, 'ducket_c27_tinygreenhouse', 3, 3, 'insert'),
    ('NORMAL', 'silver_shop', 35376, 'nft_h26_nutbowl', 0, 0, 'insert'),
    ('NORMAL', 'silver_shop', 35505, 'nft_h26_candycane', 1, 1, 'insert'),
    ('NORMAL', 'silver_shop', 35306, 'nft_h26_iceskaterack', 2, 2, 'insert'),
    ('NORMAL', 'ducket_diamonds', 35513, 'dia_c26_plantpot', 0, 0, 'insert'),
    ('NORMAL', 'ducket_diamonds', 35510, 'dia_c27_wateringcan', 1, 1, 'insert'),
    ('NORMAL', 'ducket_diamonds', 35512, 'dia_c26_birdfeeder', 2, 2, 'insert'),
    ('NORMAL', 'ducket_diamonds', 35511, 'dia_c27_tinygreenhouse', 3, 3, 'insert'),
    ('NORMAL', 'xmas23cocoabundle', 29098, 'rotating_roomdeal401', 0, 0, 'new'),
    ('NORMAL', 'xmas23cocoabundle2', 29101, 'rotating_roomdeal401_d', 0, 0, 'new'),
    ('NORMAL', 'dynamic_product_category_chair', 1894, 'Christmas Sleigh', 96, 0, 'insert'),
    ('NORMAL', 'dynamic_product_category_divider', 1881, 'Christmas maze shrubbery', 33, 0, 'insert'),
    ('NORMAL', 'dynamic_product_category_divider', 27055, 'xmas_c22_gingerbreaddivider', 89, 1, 'insert'),
    ('NORMAL', 'dynamic_product_category_lighting', 178, 'A1 KYNTTILA1', 1, 0, 'insert'),
    ('NORMAL', 'dynamic_product_category_lighting', 27100, 'xmas_c22_hangingwalllights', 56, 1, 'insert'),
    ('NORMAL', 'dynamic_product_category_lighting', 27105, 'xmas_c22_stonelight', 57, 2, 'insert'),
    ('NORMAL', 'dynamic_product_category_table', 29001, 'xmas_c23_counter', 73, 0, 'insert'),
    ('NORMAL', 'dynamic_product_category_table', 29015, 'xmas_c23_traywheeler', 74, 1, 'insert'),
    ('NORMAL', 'dynamic_product_category_table', 31217, 'xmas_c24_diningtable', 75, 2, 'insert'),
    ('NORMAL', 'gaming_new', 35057, 'survival_c26_medpack', 12, 0, 'insert'),
    ('NORMAL', 'gaming_new', 35051, 'survival_c26_floortarget', 13, 1, 'insert'),
    ('NORMAL', 'gaming_new', 35086, 'survival_c26_walltarget', 14, 2, 'insert'),
    ('NORMAL', 'gaming_new', 35056, 'survival_c26_knife', 15, 3, 'insert'),
    ('NORMAL', 'gaming_projectiles', 35056, 'survival_c26_knife', 3, 0, 'insert'),
    ('NORMAL', 'candyland15_obbah', 16252, 'a0 pet31', 0, 0, 'new'),
    ('BUILDERS_CLUB', 'xmas26furni', 35326, 'xmas_c26_giantgingerbreadhouse', 0, 0, 'new'),
    ('BUILDERS_CLUB', 'xmas26furni', 35318, 'xmas_c26_candycanebumpercar', 1, 1, 'new'),
    ('BUILDERS_CLUB', 'xmas26furni', 35343, 'xmas_c26_teacup', 2, 2, 'new'),
    ('BUILDERS_CLUB', 'xmas26furni', 35335, 'xmas_c26_parkentrance', 3, 3, 'new'),
    ('BUILDERS_CLUB', 'xmas26furni', 35329, 'xmas_c26_gingerbreadcutoutthin', 4, 4, 'new'),
    ('BUILDERS_CLUB', 'xmas26furni', 35328, 'xmas_c26_gingerbreadcutout', 5, 5, 'new'),
    ('BUILDERS_CLUB', 'xmas26furni', 35334, 'xmas_c26_parkcottage', 6, 6, 'new'),
    ('BUILDERS_CLUB', 'xmas26furni', 35344, 'xmas_c26_ticketbooth', 7, 7, 'new'),
    ('BUILDERS_CLUB', 'xmas26furni', 35319, 'xmas_c26_candycanelamppost', 8, 8, 'new'),
    ('BUILDERS_CLUB', 'xmas26furni', 35337, 'xmas_c26_parktrashcan', 9, 9, 'new'),
    ('BUILDERS_CLUB', 'xmas26furni', 35332, 'xmas_c26_monorail', 10, 10, 'new'),
    ('BUILDERS_CLUB', 'xmas26furni', 35333, 'xmas_c26_monorailcorner', 11, 11, 'new'),
    ('BUILDERS_CLUB', 'xmas26furni', 35345, 'xmas_c26_xmasmonorailsleigh', 12, 12, 'new'),
    ('BUILDERS_CLUB', 'xmas26furni', 35320, 'xmas_c26_candycanelane', 13, 13, 'new'),
    ('BUILDERS_CLUB', 'xmas26furni', 35321, 'xmas_c26_candycanelanecurve', 14, 14, 'new'),
    ('BUILDERS_CLUB', 'xmas26furni', 35353, 'xmas_c26_themeparkbackground', 15, 15, 'new'),
    ('BUILDERS_CLUB', 'xmas24old', 31272, 'xmas_c24_blizzardfloor', 0, 0, 'new'),
    ('BUILDERS_CLUB', 'xmas24old', 31220, 'xmas_c24_foildecor', 1, 1, 'new'),
    ('BUILDERS_CLUB', 'xmas24old', 31205, 'xmas_c24_rug', 2, 2, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 24005, 'xmas_c21_readingitems', 0, 0, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 24054, 'xmas_c21_traveldocuments', 1, 1, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 24002, 'xmas_c21_afternoontea', 2, 2, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 24009, 'xmas_c21_tiffanylamp', 3, 3, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 24026, 'xmas_c21_trainbase', 4, 4, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 24021, 'xmas_c21_trainsignal', 5, 5, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 24012, 'xmas_c21_trainroofedge', 6, 6, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 24049, 'xmas_c21_trainroofedgecnr', 7, 7, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 24027, 'xmas_c21_trainroof', 8, 8, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 24018, 'xmas_c21_trainwall', 9, 9, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 24043, 'xmas_c21_trainwallcnr', 10, 10, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 24019, 'xmas_c21_traintable', 11, 11, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 24047, 'xmas_c21_velvetseat', 12, 12, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 24041, 'xmas_c21_glassroofpillar', 13, 13, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 24029, 'xmas_c21_xmasdecor', 14, 14, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 24001, 'xmas_c21_trainplatform', 15, 15, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 24013, 'xmas_c21_wallposters', 16, 16, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 24042, 'xmas_c21_minivase', 17, 17, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 24061, 'xmas_c21_winterrailbg', 18, 18, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 22735, 'xmas_c20_bridge', 19, 19, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 22736, 'xmas_c20_frostytree', 20, 20, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 22729, 'xmas_c20_treestump', 21, 21, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 22738, 'xmas_c20_frozenwaterfall', 22, 22, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 22760, 'xmas_c20_stage', 23, 23, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 22751, 'xmas_c20_bigstump', 24, 24, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 22754, 'xmas_c20_smallstump', 25, 25, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 22723, 'xmas_c20_frostedweeds', 26, 26, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 22745, 'xmas_c20_frostedfungi', 27, 27, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 22744, 'xmas_c20_frostedholly', 28, 28, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 22747, 'xmas_c20_pebblepeeps', 29, 29, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 22769, 'xmas_c20_forestbg', 30, 30, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 22752, 'xmas_c20_snowbush', 31, 31, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 22721, 'xmas_c20_frozenstream', 32, 32, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 22765, 'xmas_c20_stonecauldron', 33, 33, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 22732, 'xmas_c20_shrine', 34, 34, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 22766, 'xmas_c20_stonearch', 35, 35, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 22742, 'xmas_c20_snowdrops', 36, 36, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 21678, 'xmas_c19_crystalchair', 37, 37, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 21692, 'xmas_c19_chandelier', 38, 38, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 21674, 'xmas_c19_stackedicedrinks', 39, 39, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 21648, 'xmas_c19_crystalfloor', 40, 40, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 21681, 'xmas_c19_windowwall', 41, 41, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 21663, 'xmas_c19_archwall', 42, 42, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 21667, 'xmas_c19_crystaltable', 43, 43, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 21634, 'xmas_c19_balcony', 44, 44, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 21664, 'xmas_c19_furbanner', 45, 45, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 21689, 'xmas_c19_iceshards', 46, 46, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 21660, 'xmas_c19_icetree', 47, 47, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 21695, 'xmas_c19_icefood', 48, 48, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 21672, 'xmas_c19_lamp', 49, 49, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 21654, 'xmas_c19_curtain', 50, 50, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 21641, 'xmas_c19_snowsprites', 51, 51, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 21637, 'xmas_c19_icicles', 52, 52, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20822, 'xmas_c18_bearlight', 53, 53, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20799, 'xmas_c18_harp', 54, 54, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20801, 'xmas_c18_penguin', 55, 55, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20766, 'xmas_c18_presentelf', 56, 56, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20826, 'xmas_c18_fatherfrost', 57, 57, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20789, 'xmas_c18_booth', 58, 58, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20811, 'xmas_c18_bounceycastle', 59, 59, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20828, 'xmas_c18_piano', 60, 60, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20763, 'xmas_c18_snowballpit', 61, 61, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20761, 'xmas_c18_stocking_tiger', 62, 62, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20757, 'xmas_c18_stocking_cinnamon', 63, 63, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20764, 'xmas_c18_stocking_crusoe', 64, 64, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20807, 'xmas_c18_stocking_norbert', 65, 65, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20752, 'xmas_c18_stocking_snoopy', 66, 66, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20821, 'xmas_c18_stagebackdrop', 67, 67, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20759, 'xmas_c18_stage', 68, 68, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20791, 'xmas_c18_building', 69, 69, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20809, 'xmas_c18_buildingpillar', 70, 70, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20773, 'xmas_c18_presents', 71, 71, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20771, 'xmas_c18_stagecurtains', 72, 72, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20790, 'xmas_c18_curtaintopper', 73, 73, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20814, 'xmas_c18_stagewindow', 74, 74, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20785, 'xmas_c18_stagestairs', 75, 75, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20777, 'xmas_c18_streetlight', 76, 76, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20795, 'xmas_c18_borscht', 77, 77, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20817, 'xmas_c18_fairylightree', 78, 78, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20793, 'xmas_c18_iciclelight', 79, 79, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20783, 'xmas_c18_stagechair', 80, 80, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20782, 'xmas_c18_groundlight', 81, 81, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20788, 'xmas_c18_xmastree', 82, 82, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20806, 'xmas_c18_candycane', 83, 83, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20765, 'xmas_c18_stallroof', 84, 84, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20776, 'xmas_c18_stalltable', 85, 85, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20758, 'xmas_c18_stool', 86, 86, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20831, 'xmas_c18_starrybg', 87, 87, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20825, 'xmas_c18_food', 88, 88, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20753, 'xmas_c18_souvenir', 89, 89, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20812, 'xmas_c18_babushka', 90, 90, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20762, 'xmas_c18_snowman', 91, 91, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20798, 'xmas_c18_balllight', 92, 92, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20805, 'xmas_c18_rainlightfloor', 93, 93, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20756, 'xmas_c18_snowfootball', 94, 94, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19910, 'xmas_c17_robins', 95, 95, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19879, 'xmas_c17_frizzycat', 96, 96, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19913, 'xmas_c17_bigwindows1', 97, 97, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19881, 'xmas_c17_bigwindows2', 98, 98, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19896, 'xmas_c17_drain', 99, 99, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19891, 'xmas_c17_bench', 100, 100, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19854, 'xmas_c17_girl', 101, 101, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19911, 'xmas_c17_woman', 102, 102, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19863, 'xmas_c17_hatshop', 103, 103, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19855, 'xmas_c17_man', 104, 104, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19893, 'xmas_c17_wall', 105, 105, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19887, 'xmas_c17_window', 106, 106, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19861, 'xmas_c17_roof', 107, 107, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19869, 'xmas_c17_lamp', 108, 108, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19901, 'xmas_c17_boy', 109, 109, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19870, 'xmas_c17_pavement', 110, 110, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19885, 'xmas_c17_cobbleroad', 111, 111, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19871, 'xmas_c17_smallpavement', 112, 112, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19862, 'xmas_c17_door', 113, 113, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19882, 'xmas_c17_teashop', 114, 114, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19894, 'xmas_c17_pillar', 115, 115, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19918, 'xmas_c17_pub1', 116, 116, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19903, 'xmas_c17_pub2', 117, 117, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19868, 'xmas_c17_hangingbasket', 118, 118, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19919, 'xmas_c17_gate', 119, 119, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19897, 'xmas_c17_fence', 120, 120, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19888, 'xmas_c17_fencecorner', 121, 121, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20008, 'xmas_c16_banner', 122, 122, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20007, 'xmas_c16_wreathdeco', 123, 123, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 20009, 'xmas_c16_chair', 124, 124, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 18973, 'xmas_c16_door', 125, 125, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 18992, 'xmas_c16_pillarlight', 126, 126, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 18982, 'xmas_c16_rug', 127, 127, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 18980, 'xmas_c16_food1', 128, 128, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 18958, 'xmas_c16_food2', 129, 129, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 18965, 'xmas_c16_food3', 130, 130, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 18963, 'xmas_c16_dresser', 131, 131, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 18987, 'xmas_c16_wall', 132, 132, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 18941, 'xmas_c16_dvdr', 133, 133, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 18990, 'xmas_c16_candles', 134, 134, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 18959, 'xmas_c16_roundtable', 135, 135, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 18945, 'xmas_c16_deskitems', 136, 136, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 18950, 'xmas_c16_presentstack', 137, 137, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 18944, 'xmas_c16_woodtile', 138, 138, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 18939, 'xmas_c16_woodfloor', 139, 139, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 18977, 'xmas_c16_deskcandles', 140, 140, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17066, 'xmas_c15_poinsettia', 141, 141, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17093, 'xmas_c15_store3', 142, 142, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17075, 'xmas_c15_bndstnd', 143, 143, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17101, 'xmas_c15_mntn', 144, 144, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17110, 'xmas_c15_decotree', 145, 145, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17090, 'xmas_c15_reindeer', 146, 146, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17074, 'xmas_c15_snow', 147, 147, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17111, 'xmas_c15_stone', 148, 148, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17056, 'xmas_c15_roof1', 149, 149, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17077, 'xmas_c15_roof2', 150, 150, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17116, 'xmas_c15_buildmid1', 151, 151, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17103, 'xmas_c15_buildmid2', 152, 152, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17067, 'xmas_c15_buildbase1', 153, 153, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17061, 'xmas_c15_buildbase2', 154, 154, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17073, 'xmas_c15_stall', 155, 155, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17054, 'xmas_c15_store1', 156, 156, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17072, 'xmas_c15_store2', 157, 157, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17063, 'xmas_c15_store4', 158, 158, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17095, 'xmas_c15_arch', 159, 159, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17108, 'xmas_c15_alpinetree', 160, 160, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17105, 'xmas_c15_snwbush', 161, 161, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17115, 'xmas_c15_mlight', 162, 162, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17058, 'xmas_c15_fnc', 163, 163, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 17068, 'xmas_c15_crnr', 164, 164, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14368, 'xmas14_lights1', 165, 165, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14369, 'xmas14_lights2', 166, 166, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14374, 'xmas14_lobsterdin', 167, 167, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14423, 'xmas14_santastuck', 168, 168, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14355, 'xmas14_beachhut', 169, 169, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14375, 'xmas14_festivehut', 170, 170, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14363, 'xmas14_sunbeams', 171, 171, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14364, 'xmas14_sand', 172, 172, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14372, 'xmas14_palm', 173, 173, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14362, 'xmas14_table', 174, 174, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14366, 'xmas14_chair', 175, 175, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14353, 'xmas14_stages1', 176, 176, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14358, 'xmas14_stages2', 177, 177, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14370, 'xmas14_starfish', 178, 178, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14403, 'xmas14_santateller', 179, 179, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14406, 'xmas14_hammock', 180, 180, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14371, 'xmas14_inflatabletree', 181, 181, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14356, 'xmas14_divider', 182, 182, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14361, 'xmas14_corner1', 183, 183, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14352, 'xmas14_corner2', 184, 184, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14365, 'xmas14_gate1', 185, 185, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14367, 'xmas14_gate2', 186, 186, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14357, 'xmas14_tikibar', 187, 187, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14354, 'xmas14_tikibar2', 188, 188, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14359, 'xmas14_snowman', 189, 189, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 14351, 'xmas14_recliner', 190, 190, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13213, 'xmas13_paintsplat1', 191, 191, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13219, 'xmas13_paintsplat2', 192, 192, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13217, 'xmas13_paintsplat3', 193, 193, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13218, 'xmas13_paintsplat4', 194, 194, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13035, 'xmas13_chair', 195, 195, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13204, 'xmas13_shelves', 196, 196, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13216, 'xmas13_candycane1', 197, 197, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13241, 'xmas13_eggnogbowl', 198, 198, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13024, 'xmas13_table', 199, 199, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13029, 'xmas13_block1', 200, 200, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13021, 'xmas13_block2', 201, 201, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13036, 'xmas13_floor', 202, 202, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13203, 'xmas13_rug', 203, 203, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13205, 'xmas13_pillar', 204, 204, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13248, 'xmas13_toolbox', 205, 205, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13242, 'xmas13_eggnogglass', 206, 206, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13225, 'xmas13_toyblock1', 207, 207, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13222, 'xmas13_toyblock2', 208, 208, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13223, 'xmas13_toyblock4', 209, 209, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13240, 'xmas13_mincepies', 210, 210, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13221, 'xmas13_bucket1', 211, 211, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13026, 'xmas13_snack', 212, 212, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13245, 'xmas13_jack', 213, 213, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13220, 'xmas13_candycane2', 214, 214, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13215, 'xmas13_light', 215, 215, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13214, 'xmas13_gingerbread', 216, 216, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13207, 'xmas13_tools1', 217, 217, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 13224, 'xmas13_toyblock3', 218, 218, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 11829, 'xmas12_pillar1', 219, 219, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 11827, 'xmas12_pillar2', 220, 220, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 11830, 'xmas12_pillar3', 221, 221, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 11826, 'xmas12_fireplace', 222, 222, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 11816, 'xmas12_bardesk', 223, 223, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 11849, 'xmas12_cfloor', 224, 224, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 11851, 'xmas12_cfloorbig', 225, 225, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 11822, 'xmas12_chair', 226, 226, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 11815, 'xmas12_floortile', 227, 227, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 11848, 'xmas12_floortile2', 228, 228, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 11817, 'xmas12_pork', 229, 229, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 11847, 'xmas12_snack', 230, 230, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 11819, 'xmas12_table', 231, 231, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 11832, 'xmas12_torch', 232, 232, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 11823, 'xmas12_wall_in', 233, 233, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 11825, 'xmas12_wall_out', 234, 234, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 11824, 'xmas12_window', 235, 235, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 11828, 'xmas12_barrel', 236, 236, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10627, 'xmas11_stove', 237, 237, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10636, 'xmas2011_aurora2', 238, 238, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10615, 'xmas2011_aurora1', 239, 239, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10728, 'xmas11_cuckoo', 240, 240, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10639, 'xmas11_chair', 241, 241, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10676, 'xmas11_chair_2', 242, 242, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10683, 'xmas11_chair_3', 243, 243, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10681, 'xmas11_chair_4', 244, 244, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10632, 'xmas11_comfy_bench', 245, 245, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10678, 'xmas11_comfy_bench_2', 246, 246, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10682, 'xmas11_comfy_bench_3', 247, 247, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10680, 'xmas11_comfy_bench_4', 248, 248, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10614, 'xmas11_comfy_chair', 249, 249, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10675, 'xmas11_comfy_chair_2', 250, 250, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10670, 'xmas11_comfy_chair_3', 251, 251, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10679, 'xmas11_comfy_chair_4', 252, 252, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10645, 'xmas11_elewood', 253, 253, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10625, 'xmas11_firewood', 254, 254, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10622, 'xmas11_footstool', 255, 255, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10684, 'xmas11_footstool_2', 256, 256, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10685, 'xmas11_footstool_3', 257, 257, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10674, 'xmas11_footstool_4', 258, 258, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10638, 'xmas11_nghtstnd', 259, 259, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10613, 'xmas11_sofatable', 260, 260, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10616, 'xmas11_stonedivider', 261, 261, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10629, 'xmas11_stonefloor', 262, 262, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10626, 'xmas11_stool', 263, 263, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10671, 'xmas11_stool_2', 264, 264, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10673, 'xmas11_stool_3', 265, 265, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10672, 'xmas11_stool_4', 266, 266, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10650, 'xmas11_wall', 267, 267, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10619, 'xmas11_woodfloor', 268, 268, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10641, 'xmas2011_balrail', 269, 269, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10633, 'xmas2011_icefall', 270, 270, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10640, 'xmas2011_rock1', 271, 271, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10643, 'xmas2011_rock2', 272, 272, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10628, 'xmas2011_snowlog', 273, 273, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10624, 'xmas2011_tree1', 274, 274, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10618, 'xmas2011_tree2', 275, 275, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10644, 'xmas2011_tree3', 276, 276, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10642, 'xmas2011_tree4', 277, 277, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9202, 'es_wpost', 278, 278, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 10667, 'xmas_giftbag', 279, 279, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9215, 'es_roaster', 280, 280, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9229, 'es_build1', 281, 281, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9231, 'es_build2', 282, 282, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9233, 'es_build3', 283, 283, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9230, 'es_build4', 284, 284, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9213, 'es_skating_ice', 285, 285, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9206, 'es_fnc_1', 286, 286, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9191, 'es_fnc_2', 287, 287, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9198, 'es_fnc_crnr', 288, 288, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9288, 'es_big1', 289, 289, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9316, 'es_big2', 290, 290, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9315, 'es_big3', 291, 291, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9193, 'es_sidewalk', 292, 292, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9194, 'es_statue', 293, 293, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9189, 'es_bench', 294, 294, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9235, 'es_window', 295, 295, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9217, 'es_santa', 296, 296, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9190, 'es_icestar', 297, 297, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9208, 'es_icestar_g', 298, 298, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9222, 'es_icestar_r', 299, 299, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9226, 'es_icestar_y', 300, 300, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 9212, 'es_lmppst', 301, 301, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 4557, 'xm09_stocking', 302, 302, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 4548, 'xm09_candyCane', 303, 303, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 4628, 'xm09_frplc', 304, 304, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 4571, 'xm09_bauble_9', 305, 305, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 4560, 'xm09_bauble_19', 306, 306, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 4569, 'xm09_bauble_23', 307, 307, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 4563, 'xm09_bauble_25', 308, 308, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 4623, 'xm09_firwall', 309, 309, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 4624, 'xm09_forestwall', 310, 310, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 4627, 'xm09_lodgewall', 311, 311, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 4611, 'xm09_man_a', 312, 312, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 4609, 'xm09_man_b', 313, 313, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 4610, 'xm09_man_c', 314, 314, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 4616, 'xm09_table', 315, 315, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 4547, 'xm09_lrgBauble', 316, 316, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 4621, 'xm09_bench', 317, 317, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 3106, 'campfire', 318, 318, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 3112, 'xmas08_hole', 319, 319, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 3138, 'xmas08_cubetree', 320, 320, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 3133, 'xmas08_chair', 321, 321, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 3124, 'xmas08_dvdr1', 322, 322, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 3102, 'xmas08_dvdr2', 323, 323, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 3117, 'xmas08_geysir', 324, 324, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 3118, 'xmas08_hottub', 325, 325, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 3134, 'xmas08_icerug', 326, 326, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 3099, 'xmas08_icetree', 327, 327, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 3143, 'xmas08_icewall', 328, 328, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 3100, 'xmas08_lantern', 329, 329, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 3137, 'xmas08_snowpl', 330, 330, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 3141, 'xmas08_table', 331, 331, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 3144, 'xmas08_wallpaper', 332, 332, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 1887, 'xmas_icelamp', 333, 333, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 3114, 'xmas_snow', 334, 334, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 1897, 'xmas_cstl_twr', 335, 335, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 1892, 'xmas_cstl_wall', 336, 336, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 1882, 'xmas_cstl_gate', 337, 337, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 1900, 'Christmas Reindeer Poop', 338, 338, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 1881, 'Christmas maze shrubbery', 339, 339, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 1886, 'Christmas mazegate', 340, 340, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 1884, 'Christmas Tree 6 Bling', 341, 341, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 5842, 'a2 xmas duck', 342, 342, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 376, 'a1 house', 343, 343, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 377, 'a1 house2', 344, 344, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 178, 'A1 KYNTTILA1', 345, 345, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 179, 'A1 KYNTTILA2', 346, 346, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 235, 'A2 HYASINTTIS', 347, 347, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 234, 'A2 HYASINTTIP', 348, 348, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 233, 'A2 JOULUTAHTI', 349, 349, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 176, 'A2 KYNTTILAT1', 350, 350, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 177, 'A2 KYNTTILAT2', 351, 351, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 375, 'a2 tree2', 352, 352, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 373, 'a2 tree3', 353, 353, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 193, 'A2 tree4', 354, 354, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 194, 'A2 tree5', 355, 355, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 1899, 'Christmas Tree 7 Snow', 356, 356, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 979, 'pudding', 357, 357, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 11833, 'a2 turkey', 358, 358, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 1894, 'Christmas Sleigh', 359, 359, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 268, 'poster 20', 360, 360, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 269, 'poster 21', 361, 361, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 271, 'poster 23', 362, 362, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 273, 'poster 25', 363, 363, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 275, 'poster 26', 364, 364, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 276, 'poster 27', 365, 365, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 277, 'poster 28', 366, 366, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 278, 'poster 29', 367, 367, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 279, 'poster 30', 368, 368, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 317, 'poster 46', 369, 369, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 318, 'poster 47', 370, 370, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 319, 'poster 48', 371, 371, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 320, 'poster 49', 372, 372, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27119, 'xmas_c22_snowymountainbg', 373, 373, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27103, 'xmas_c22_treebuild', 374, 374, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27105, 'xmas_c22_stonelight', 375, 375, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27117, 'xmas_c22_slalompole1', 376, 376, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27104, 'xmas_c22_slalompole2', 377, 377, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27072, 'xmas_c22_slalompole3', 378, 378, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27097, 'xmas_c22_slalompole4', 379, 379, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27096, 'xmas_c22_door', 380, 380, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27080, 'xmas_c22_roofblock', 381, 381, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27106, 'xmas_c22_windowwall', 382, 382, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27107, 'xmas_c22_pillar', 383, 383, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27057, 'xmas_c22_xmaslighthanging', 384, 384, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27085, 'xmas_c22_fondue', 385, 385, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27083, 'xmas_c22_snowwindow', 386, 386, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27052, 'xmas_c22_woodenfloor', 387, 387, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27053, 'xmas_c22_treetable', 388, 388, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27087, 'xmas_c22_cosyhangingbed', 389, 389, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27098, 'xmas_c22_sleigh', 390, 390, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27109, 'xmas_c22_elewoodv2', 391, 391, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27061, 'xmas_c22_candycanedivider', 392, 392, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27100, 'xmas_c22_hangingwalllights', 393, 393, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27055, 'xmas_c22_gingerbreaddivider', 394, 394, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27091, 'xmas_c22_elfhelper', 395, 395, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27065, 'xmas_c22_signs', 396, 396, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27108, 'xmas_c22_bigroof', 397, 397, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27114, 'xmas_c22_windowroof', 398, 398, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 27062, 'xmas_c22_roof', 399, 399, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 29029, 'xmas_c23_folliagewalldecor', 400, 400, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 29016, 'xmas_c23_folliageceilingdecor', 401, 401, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 29023, 'xmas_c23_displaywall', 402, 402, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 29041, 'xmas_c23_wall', 403, 403, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 29033, 'xmas_c23_mirrors', 404, 404, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 28987, 'xmas_c23_checkerfloor', 405, 405, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 29019, 'xmas_c23_door', 406, 406, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 29001, 'xmas_c23_counter', 407, 407, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 28998, 'xmas_c23_cakedisplaytree', 408, 408, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 28989, 'xmas_c23_chocolatedispenser', 409, 409, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 28995, 'xmas_c23_goldenutensils', 410, 410, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 29038, 'xmas_c23_chocolatesnowman', 411, 411, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 29000, 'xmas_c23_teacupchair', 412, 412, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 29015, 'xmas_c23_traywheeler', 413, 413, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 28994, 'xmas_c23_shelf', 414, 414, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 28996, 'xmas_c23_macaronchair', 415, 415, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 29035, 'xmas_c23_cocoadecor', 416, 416, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 29002, 'xmas_c23_chocolatedisplay1', 417, 417, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 29005, 'xmas_c23_chocolatedisplay2', 418, 418, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 29020, 'xmas_c23_mousechef', 419, 419, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 28969, 'xmas_c23_chocolatewall', 420, 420, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31214, 'xmas_c24_retrotree', 421, 421, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31246, 'xmas_c24_wallpaper', 422, 422, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31190, 'xmas_c24_minitree', 423, 423, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31229, 'xmas_c24_wreath', 424, 424, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31209, 'xmas_c24_brokenbaubles', 425, 425, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31269, 'xmas_c24_snowtrap', 426, 426, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31240, 'xmas_c24_presentrap', 427, 427, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31204, 'xmas_c24_baubletrap', 428, 428, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31245, 'xmas_c24_snowywindows', 429, 429, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31244, 'xmas_c24_sunnywindows', 430, 430, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31221, 'xmas_c24_singlesofa', 431, 431, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31191, 'xmas_c24_doublesofa', 432, 432, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31194, 'xmas_c24_coffeetable', 433, 433, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31202, 'xmas_c24_tvcabinet', 434, 434, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31216, 'xmas_c24_dinningchair', 435, 435, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31217, 'xmas_c24_diningtable', 436, 436, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31198, 'xmas_c24_plate', 437, 437, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31241, 'xmas_c24_foilstar', 438, 438, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31236, 'xmas_c24_foildecor2', 439, 439, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31211, 'xmas_c24_papersnowflakes', 440, 440, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31210, 'xmas_c24_naughtynicelist', 441, 441, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31184, 'xmas_c24_mugs', 442, 442, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31225, 'xmas_c24_teapot', 443, 443, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31243, 'xmas_c24_snacks1', 444, 444, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31203, 'xmas_c24_snacks2', 445, 445, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31223, 'xmas_c24_snacks3', 446, 446, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 31222, 'xmas_c24_batterycandle', 447, 447, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 33142, 'xmas_c25_largeicehole', 448, 448, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 33141, 'xmas_c25_snowytree', 449, 449, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 33135, 'xmas_c25_pixeltree', 450, 450, 'new'),
    ('BUILDERS_CLUB', 'xmas16old', 19916, 'xmas_c17_horse', 451, 451, 'new'),
    ('BUILDERS_CLUB', 'dynamic_product_category_chair', 1894, 'Christmas Sleigh', 95, 0, 'insert'),
    ('BUILDERS_CLUB', 'dynamic_product_category_divider', 1881, 'Christmas maze shrubbery', 33, 0, 'insert'),
    ('BUILDERS_CLUB', 'dynamic_product_category_divider', 27055, 'xmas_c22_gingerbreaddivider', 88, 1, 'insert'),
    ('BUILDERS_CLUB', 'dynamic_product_category_lighting', 178, 'A1 KYNTTILA1', 1, 0, 'insert'),
    ('BUILDERS_CLUB', 'dynamic_product_category_lighting', 27100, 'xmas_c22_hangingwalllights', 54, 1, 'insert'),
    ('BUILDERS_CLUB', 'dynamic_product_category_lighting', 27105, 'xmas_c22_stonelight', 55, 2, 'insert'),
    ('BUILDERS_CLUB', 'dynamic_product_category_table', 29001, 'xmas_c23_counter', 71, 0, 'insert'),
    ('BUILDERS_CLUB', 'dynamic_product_category_table', 29015, 'xmas_c23_traywheeler', 72, 1, 'insert'),
    ('BUILDERS_CLUB', 'dynamic_product_category_table', 31217, 'xmas_c24_diningtable', 73, 2, 'insert'),
    ('BUILDERS_CLUB', 'gaming_new', 35057, 'survival_c26_medpack', 12, 0, 'insert'),
    ('BUILDERS_CLUB', 'gaming_new', 35051, 'survival_c26_floortarget', 13, 1, 'insert'),
    ('BUILDERS_CLUB', 'gaming_new', 35086, 'survival_c26_walltarget', 14, 2, 'insert'),
    ('BUILDERS_CLUB', 'gaming_new', 35056, 'survival_c26_knife', 15, 3, 'insert'),
    ('BUILDERS_CLUB', 'gaming_projectiles', 35056, 'survival_c26_knife', 3, 0, 'insert');

UPDATE link_plan_190 l JOIN catalog_pages p ON p.link = l.page_link AND p.catalog_mode = l.catalog_mode SET l.page_id = p.id;
-- The offer must exist with the planned key and sell something.
UPDATE link_plan_190 l SET l.ok = 1 WHERE l.page_id IS NOT NULL
  AND EXISTS (SELECT 1 FROM catalog_offers o WHERE o.id = l.offer_id AND o.localization_key = l.offer_key)
  AND EXISTS (SELECT 1 FROM catalog_offer_products op WHERE op.offer_id = l.offer_id);
UPDATE link_plan_190 l SET l.linked = 1 WHERE EXISTS (SELECT 1 FROM catalog_page_offers po WHERE po.page_id = l.page_id AND po.offer_id = l.offer_id);

-- A new page gets its offers in Habbo's order.
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, l.habbo_rank FROM link_plan_190 l WHERE l.ok = 1 AND l.linked = 0 AND l.placement = 'new';

-- A page with many missing offers gets them after the offers it has.
CREATE TEMPORARY TABLE append_base_190 (page_id INT NOT NULL PRIMARY KEY, base INT NOT NULL) ENGINE=MEMORY;
INSERT INTO append_base_190 (page_id, base)
SELECT l.page_id, COALESCE((SELECT MAX(po.position) + 1 FROM catalog_page_offers po WHERE po.page_id = l.page_id), 0)
FROM link_plan_190 l WHERE l.ok = 1 AND l.linked = 0 AND l.placement = 'append' GROUP BY l.page_id;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, b.base + l.habbo_rank
FROM link_plan_190 l JOIN append_base_190 b ON b.page_id = l.page_id
WHERE l.ok = 1 AND l.linked = 0 AND l.placement = 'append';
DROP TEMPORARY TABLE append_base_190;

-- A page with a few missing offers gets each at Habbo's index; the offers from that index on move down by one.
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'dynamic_product_category_chair' AND l.offer_id = 1894 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 95;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 95 FROM link_plan_190 l WHERE l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'dynamic_product_category_chair' AND l.offer_id = 1894 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'dynamic_product_category_divider' AND l.offer_id = 1881 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 33;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 33 FROM link_plan_190 l WHERE l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'dynamic_product_category_divider' AND l.offer_id = 1881 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'dynamic_product_category_divider' AND l.offer_id = 27055 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 88;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 88 FROM link_plan_190 l WHERE l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'dynamic_product_category_divider' AND l.offer_id = 27055 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'dynamic_product_category_lighting' AND l.offer_id = 178 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 1;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 1 FROM link_plan_190 l WHERE l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'dynamic_product_category_lighting' AND l.offer_id = 178 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'dynamic_product_category_lighting' AND l.offer_id = 27100 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 54;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 54 FROM link_plan_190 l WHERE l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'dynamic_product_category_lighting' AND l.offer_id = 27100 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'dynamic_product_category_lighting' AND l.offer_id = 27105 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 55;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 55 FROM link_plan_190 l WHERE l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'dynamic_product_category_lighting' AND l.offer_id = 27105 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'dynamic_product_category_table' AND l.offer_id = 29001 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 71;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 71 FROM link_plan_190 l WHERE l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'dynamic_product_category_table' AND l.offer_id = 29001 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'dynamic_product_category_table' AND l.offer_id = 29015 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 72;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 72 FROM link_plan_190 l WHERE l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'dynamic_product_category_table' AND l.offer_id = 29015 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'dynamic_product_category_table' AND l.offer_id = 31217 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 73;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 73 FROM link_plan_190 l WHERE l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'dynamic_product_category_table' AND l.offer_id = 31217 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'gaming_new' AND l.offer_id = 35057 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 12;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 12 FROM link_plan_190 l WHERE l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'gaming_new' AND l.offer_id = 35057 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'gaming_new' AND l.offer_id = 35051 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 13;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 13 FROM link_plan_190 l WHERE l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'gaming_new' AND l.offer_id = 35051 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'gaming_new' AND l.offer_id = 35086 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 14;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 14 FROM link_plan_190 l WHERE l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'gaming_new' AND l.offer_id = 35086 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'gaming_new' AND l.offer_id = 35056 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 15;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 15 FROM link_plan_190 l WHERE l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'gaming_new' AND l.offer_id = 35056 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'gaming_projectiles' AND l.offer_id = 35056 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 3;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 3 FROM link_plan_190 l WHERE l.catalog_mode = 'BUILDERS_CLUB' AND l.page_link = 'gaming_projectiles' AND l.offer_id = 35056 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'ducket_diamonds' AND l.offer_id = 35513 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 0;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 0 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'ducket_diamonds' AND l.offer_id = 35513 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'ducket_diamonds' AND l.offer_id = 35510 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 1;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 1 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'ducket_diamonds' AND l.offer_id = 35510 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'ducket_diamonds' AND l.offer_id = 35512 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 2;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 2 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'ducket_diamonds' AND l.offer_id = 35512 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'ducket_diamonds' AND l.offer_id = 35511 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 3;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 3 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'ducket_diamonds' AND l.offer_id = 35511 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'ducket_furni' AND l.offer_id = 35444 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 0;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 0 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'ducket_furni' AND l.offer_id = 35444 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'ducket_furni' AND l.offer_id = 35443 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 1;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 1 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'ducket_furni' AND l.offer_id = 35443 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'ducket_furni' AND l.offer_id = 35451 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 2;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 2 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'ducket_furni' AND l.offer_id = 35451 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'ducket_furni' AND l.offer_id = 35450 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 3;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 3 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'ducket_furni' AND l.offer_id = 35450 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'silver_shop' AND l.offer_id = 35376 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 0;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 0 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'silver_shop' AND l.offer_id = 35376 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'silver_shop' AND l.offer_id = 35505 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 1;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 1 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'silver_shop' AND l.offer_id = 35505 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'silver_shop' AND l.offer_id = 35306 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 2;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 2 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'silver_shop' AND l.offer_id = 35306 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'dynamic_product_category_chair' AND l.offer_id = 1894 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 96;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 96 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'dynamic_product_category_chair' AND l.offer_id = 1894 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'dynamic_product_category_divider' AND l.offer_id = 1881 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 33;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 33 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'dynamic_product_category_divider' AND l.offer_id = 1881 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'dynamic_product_category_divider' AND l.offer_id = 27055 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 89;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 89 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'dynamic_product_category_divider' AND l.offer_id = 27055 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'dynamic_product_category_lighting' AND l.offer_id = 178 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 1;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 1 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'dynamic_product_category_lighting' AND l.offer_id = 178 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'dynamic_product_category_lighting' AND l.offer_id = 27100 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 56;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 56 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'dynamic_product_category_lighting' AND l.offer_id = 27100 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'dynamic_product_category_lighting' AND l.offer_id = 27105 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 57;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 57 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'dynamic_product_category_lighting' AND l.offer_id = 27105 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'dynamic_product_category_table' AND l.offer_id = 29001 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 73;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 73 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'dynamic_product_category_table' AND l.offer_id = 29001 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'dynamic_product_category_table' AND l.offer_id = 29015 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 74;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 74 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'dynamic_product_category_table' AND l.offer_id = 29015 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'dynamic_product_category_table' AND l.offer_id = 31217 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 75;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 75 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'dynamic_product_category_table' AND l.offer_id = 31217 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'gaming_new' AND l.offer_id = 35057 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 12;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 12 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'gaming_new' AND l.offer_id = 35057 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'gaming_new' AND l.offer_id = 35051 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 13;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 13 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'gaming_new' AND l.offer_id = 35051 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'gaming_new' AND l.offer_id = 35086 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 14;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 14 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'gaming_new' AND l.offer_id = 35086 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'gaming_new' AND l.offer_id = 35056 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 15;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 15 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'gaming_new' AND l.offer_id = 35056 AND l.ok = 1 AND l.linked = 0;
UPDATE catalog_page_offers po JOIN link_plan_190 l ON l.page_id = po.page_id AND l.catalog_mode = 'NORMAL' AND l.page_link = 'gaming_projectiles' AND l.offer_id = 35056 AND l.ok = 1 AND l.linked = 0
SET po.position = po.position + 1 WHERE po.position >= 3;
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT l.page_id, l.offer_id, 3 FROM link_plan_190 l WHERE l.catalog_mode = 'NORMAL' AND l.page_link = 'gaming_projectiles' AND l.offer_id = 35056 AND l.ok = 1 AND l.linked = 0;

-- 4. Furniture with no public Habbo offer: a price 0 offer per furni line on a Staff page, as the other furni lines have.
CREATE TEMPORARY TABLE staff_plan_190 (
    line VARCHAR(64) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL,
    item_name VARCHAR(70) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL,
    furniture_type CHAR(1) CHARACTER SET ascii NOT NULL,
    furniture_id INT UNSIGNED NULL,
    page_id INT NULL,
    offer_id INT NULL,
    PRIMARY KEY (line, item_name)
) ENGINE=MEMORY;
INSERT INTO staff_plan_190 (line, item_name, furniture_type) VALUES
    ('credit_furni', 'CF_250_butterfly', 's'),
    ('credit_furni', 'CF_250_gradedcard', 's'),
    ('credit_furni', 'CF_350_bottlecooler', 's'),
    ('credit_furni', 'CF_350_gun', 's'),
    ('credit_furni', 'CF_500_grandfatherclock', 's'),
    ('credit_furni', 'CF_750_liquidgold', 's'),
    ('crystal', 'crystal_c26_cabinet', 's'),
    ('crystal', 'crystal_c26_chaise', 's'),
    ('crystal', 'crystal_c26_cushion', 's'),
    ('crystal', 'crystal_c26_plinth', 's'),
    ('crystal', 'crystal_c26_window', 's'),
    ('crystal', 'crystal_r26_elephant', 's'),
    ('crystal', 'crystal_r26_icecreammaker', 's'),
    ('crystal', 'crystal_r26_vase', 's'),
    ('duckets', 'ducket_c27_gardenstake', 's'),
    ('duckets', 'ducket_c27_gardenswing', 's'),
    ('duckets', 'ducket_c27_glasssucculent', 's'),
    ('duckets', 'ducket_c27_glasstray', 's'),
    ('duckets', 'ducket_c27_snowgreenhouse', 's'),
    ('duckets', 'ducket_cloth_d27_bouquet', 's'),
    ('duckets', 'ducket_cloth_d27_maxiskirt', 's'),
    ('duckets', 'ducket_cloth_d27_stripeshirt', 's'),
    ('habbo_club_gifts', 'hc27_1', 's'),
    ('habbo_club_gifts', 'hc27_10', 's'),
    ('habbo_club_gifts', 'hc27_11', 's'),
    ('habbo_club_gifts', 'hc27_12', 's'),
    ('habbo_club_gifts', 'hc27_2', 's'),
    ('habbo_club_gifts', 'hc27_3', 's'),
    ('habbo_club_gifts', 'hc27_4', 's'),
    ('habbo_club_gifts', 'hc27_5', 's'),
    ('habbo_club_gifts', 'hc27_6', 's'),
    ('habbo_club_gifts', 'hc27_7', 's'),
    ('habbo_club_gifts', 'hc27_8', 's'),
    ('habbo_club_gifts', 'hc27_9', 's'),
    ('hygge', 'hygge_c27_armchair', 's'),
    ('hygge', 'hygge_c27_assemblyzone', 's'),
    ('hygge', 'hygge_c27_barstool', 's'),
    ('hygge', 'hygge_c27_blanket', 's'),
    ('hygge', 'hygge_c27_branchdecor', 's'),
    ('hygge', 'hygge_c27_carpet', 's'),
    ('hygge', 'hygge_c27_coatrack', 's'),
    ('hygge', 'hygge_c27_curtain', 's'),
    ('hygge', 'hygge_c27_diningtable', 's'),
    ('hygge', 'hygge_c27_divider', 's'),
    ('hygge', 'hygge_c27_fabric', 's'),
    ('hygge', 'hygge_c27_floor1', 's'),
    ('hygge', 'hygge_c27_hangingchair', 's'),
    ('hygge', 'hygge_c27_horizontalshelf', 's'),
    ('hygge', 'hygge_c27_instructions', 's'),
    ('hygge', 'hygge_c27_lamp', 's'),
    ('hygge', 'hygge_c27_package', 's'),
    ('hygge', 'hygge_c27_pillow', 's'),
    ('hygge', 'hygge_c27_print', 's'),
    ('hygge', 'hygge_c27_sauna', 's'),
    ('hygge', 'hygge_c27_saunabasin', 's'),
    ('hygge', 'hygge_c27_saunaseat', 's'),
    ('hygge', 'hygge_c27_saunaseat2', 's'),
    ('hygge', 'hygge_c27_saunastool', 's'),
    ('hygge', 'hygge_c27_saunastove', 's'),
    ('hygge', 'hygge_c27_shoppingbag', 's'),
    ('hygge', 'hygge_c27_sofa', 's'),
    ('hygge', 'hygge_c27_stool', 's'),
    ('hygge', 'hygge_c27_storagebox', 's'),
    ('hygge', 'hygge_c27_vase', 's'),
    ('hygge', 'hygge_c27_verticalshelf', 's'),
    ('hygge', 'hygge_c27_wall1', 's'),
    ('hygge', 'hygge_c27_wall2', 's'),
    ('hygge', 'hygge_c27_wallpaper1', 'i'),
    ('hygge', 'hygge_c27_wallpaper2', 'i'),
    ('hygge', 'hygge_c27_wallshelf', 's'),
    ('hygge', 'hygge_c27_window1', 's'),
    ('hygge', 'hygge_c27_window2', 's'),
    ('hygge', 'hygge_c27_woodduck', 's'),
    ('hygge', 'hygge_cloth_c27_boxhead', 's'),
    ('hygge', 'hygge_cloth_c27_boxkitty', 's'),
    ('hygge', 'hygge_cloth_c27_knitearflapcap', 's'),
    ('hygge', 'hygge_cloth_c27_knithoodie', 's'),
    ('hygge', 'hygge_cloth_c27_saunahat', 's'),
    ('hygge', 'hygge_cloth_c27_woodearrings', 's'),
    ('hygge', 'hygge_cloth_c27_woodnecklace', 's'),
    ('hygge', 'hygge_cloth_r27_designerfrock', 's'),
    ('hygge', 'hygge_cloth_r27_patternumbrella', 's'),
    ('hygge', 'hygge_r27_animalplush', 's'),
    ('hygge', 'hygge_r27_lapphund', 's'),
    ('newyear_2027', 'clothing_r26_popbottle', 's'),
    ('newyear_2027', 'clothing_r26_popbottlegold', 's'),
    ('newyear_2027', 'year2027', 'i'),
    ('nft2026', 'clothing_nt_merchxmas26', 's'),
    ('nft2027', 'clothing_nft27_geometricglasses', 's'),
    ('nft2027', 'clothing_nft27_nordicbun', 's'),
    ('nft2027', 'clothing_nft27_nynecklace', 's'),
    ('nft2027', 'nft_h27_animalsculpture', 's'),
    ('nft2027', 'nft_h27_designchair_bronze', 's'),
    ('nft2027', 'nft_h27_designchair_gold', 's'),
    ('nft2027', 'nft_h27_designchair_silver', 's'),
    ('nft2027', 'nft_h27_designchair_trippy', 's'),
    ('nft2027', 'nft_h27_designerducklamp', 's'),
    ('nft2027', 'nft_h27_geometricstool', 's'),
    ('nft2027', 'nft_h27_geometrictable', 's'),
    ('nft2027', 'nft_h27_weightybeanbag', 's'),
    ('nftmerch', 'clothing_nftmxmas26', 's'),
    ('nftmint', 'nft_bubblejuice_r21_fireplace', 's'),
    ('nftmint', 'nft_gold_c15_arc_div2', 's'),
    ('nftmint', 'nft_gold_c15_arc_tree1', 's'),
    ('nftmint', 'nft_habbo25_sc25_goldenfountain', 's'),
    ('nftmint', 'nft_hblooza14_horsecarob', 's'),
    ('nftmint', 'nft_hblooza14_horsecarop', 's'),
    ('nftmint', 'nft_hblooza14_horsecaroy', 's'),
    ('nftmint', 'nft_rare_r24_easel1', 's'),
    ('nftmint', 'nft_roombg_aurora', 's'),
    ('nftmint', 'nft_val_r21_narwhalplush', 's'),
    ('nftmint', 'nft_xmas_c15_bushy1', 's'),
    ('nftmint', 'nft_xmas_c15_bushy2', 's'),
    ('nftmint', 'nft_xmas_c15_bushy3', 's'),
    ('nftmint', 'nft_xmas_c15_bushy4', 's'),
    ('nftmint', 'nft_xmas_c15_bushy5', 's'),
    ('nftmint', 'nft_xmas_c15_bushy6', 's'),
    ('nftmint', 'nft_xmas_r25_icepillow', 's'),
    ('rare', 'rare_prize26_xmas', 's'),
    ('rare', 'rare_prize27*0', 's'),
    ('rare', 'rare_prize27*1', 's'),
    ('rare', 'rare_prize27*10', 's'),
    ('rare', 'rare_prize27*11', 's'),
    ('rare', 'rare_prize27*12', 's'),
    ('rare', 'rare_prize27*13', 's'),
    ('rare', 'rare_prize27*2', 's'),
    ('rare', 'rare_prize27*3', 's'),
    ('rare', 'rare_prize27*4', 's'),
    ('rare', 'rare_prize27*5', 's'),
    ('rare', 'rare_prize27*6', 's'),
    ('rare', 'rare_prize27*7', 's'),
    ('rare', 'rare_prize27*8', 's'),
    ('rare', 'rare_prize27*9', 's'),
    ('rare', 'rare_prize27_xmas', 's');

UPDATE staff_plan_190 s JOIN furniture f ON f.item_name = s.item_name AND f.type = s.furniture_type SET s.furniture_id = f.id;
-- Rows of furniture that does not exist are dropped, and so are lines left without any.
DELETE FROM staff_plan_190 WHERE furniture_id IS NULL;

INSERT INTO catalog_pages (parent_id, caption, icon, required_permission, position, link, layout, catalog_mode, visible, enabled, required_club_level)
SELECT other.id, CONCAT(UPPER(LEFT(l.line, 1)), SUBSTRING(l.line, 2)), 1, 'catalog.pages.administrator',
    (SELECT COALESCE(MAX(c.position), -1) + 1 FROM catalog_pages c WHERE c.parent_id = other.id), NULL, 'default_3x3', 'NORMAL', 1, 1, 0
FROM (SELECT DISTINCT line FROM staff_plan_190) l
JOIN catalog_pages staff ON staff.link = 'staff' AND staff.catalog_mode = 'NORMAL'
JOIN catalog_pages other ON other.parent_id = staff.id AND other.caption = 'Other'
WHERE NOT EXISTS (SELECT 1 FROM catalog_pages c WHERE c.parent_id IN (other.id, staff.id) AND c.caption = CONCAT(UPPER(LEFT(l.line, 1)), SUBSTRING(l.line, 2)))
ORDER BY l.line;
INSERT IGNORE INTO catalog_page_images (page_id, slot, image)
SELECT c.id, s.slot, IF(s.slot = 0, 'catalog_decorative_header_dyn', '') FROM catalog_pages c
JOIN catalog_pages other ON other.id = c.parent_id AND other.caption = 'Other'
JOIN catalog_pages staff ON staff.id = other.parent_id AND staff.link = 'staff'
JOIN (SELECT DISTINCT CONCAT(UPPER(LEFT(line, 1)), SUBSTRING(line, 2)) AS caption FROM staff_plan_190) l ON l.caption = c.caption
JOIN (SELECT 0 AS slot UNION ALL SELECT 1 UNION ALL SELECT 2) s;
INSERT IGNORE INTO catalog_page_texts (page_id, slot, text)
SELECT c.id, s.slot, '' FROM catalog_pages c
JOIN catalog_pages other ON other.id = c.parent_id AND other.caption = 'Other'
JOIN catalog_pages staff ON staff.id = other.parent_id AND staff.link = 'staff'
JOIN (SELECT DISTINCT CONCAT(UPPER(LEFT(line, 1)), SUBSTRING(line, 2)) AS caption FROM staff_plan_190) l ON l.caption = c.caption
JOIN (SELECT 0 AS slot UNION ALL SELECT 1) s;

-- A page of the line under Other wins over a Staff category of the same name.
UPDATE staff_plan_190 s
JOIN catalog_pages staff ON staff.link = 'staff' AND staff.catalog_mode = 'NORMAL'
JOIN catalog_pages other ON other.parent_id = staff.id AND other.caption = 'Other'
SET s.page_id = COALESCE(
    (SELECT MIN(c.id) FROM catalog_pages c WHERE c.parent_id = other.id AND c.caption = CONCAT(UPPER(LEFT(s.line, 1)), SUBSTRING(s.line, 2))),
    (SELECT MIN(c.id) FROM catalog_pages c WHERE c.parent_id = staff.id AND c.caption = CONCAT(UPPER(LEFT(s.line, 1)), SUBSTRING(s.line, 2))));
-- An offer that already sells the furniture on that page is reused.
UPDATE staff_plan_190 s SET s.offer_id = (
    SELECT MIN(po.offer_id) FROM catalog_page_offers po
    JOIN catalog_offer_products op ON op.offer_id = po.offer_id AND op.product_type = 'furni' AND op.furniture_id = s.furniture_id
    WHERE po.page_id = s.page_id)
WHERE s.page_id IS NOT NULL;

-- New offers get ids above every existing one, which tells them apart from older offers with the same key.
SET @staff_offers_before_190 = (SELECT COALESCE(MAX(id), 0) FROM catalog_offers);
INSERT INTO catalog_offers (localization_key, cost_credits, cost_points, points_type, club_level, bulk_purchase, enabled, preview_image)
SELECT s.item_name, 0, 0, 0, 0, 1, 1, '' FROM staff_plan_190 s
WHERE s.offer_id IS NULL AND s.page_id IS NOT NULL ORDER BY s.line, s.item_name;
UPDATE staff_plan_190 s JOIN catalog_offers o ON o.id > @staff_offers_before_190 AND o.localization_key = s.item_name SET s.offer_id = o.id
WHERE s.offer_id IS NULL AND s.page_id IS NOT NULL;
INSERT INTO catalog_offer_products (offer_id, position, product_type, furniture_id, amount, extra_param)
SELECT s.offer_id, 0, 'furni', s.furniture_id, 1, '' FROM staff_plan_190 s
WHERE s.offer_id IS NOT NULL AND NOT EXISTS (SELECT 1 FROM catalog_offer_products op WHERE op.offer_id = s.offer_id);
INSERT IGNORE INTO catalog_page_offers (page_id, offer_id, position)
SELECT s.page_id, s.offer_id,
    (SELECT COALESCE(MAX(po.position), -1) + 1 FROM catalog_page_offers po WHERE po.page_id = s.page_id) + (
        SELECT COUNT(*) FROM staff_plan_190 t WHERE t.page_id = s.page_id AND t.item_name < s.item_name AND NOT EXISTS (
            SELECT 1 FROM catalog_page_offers x WHERE x.page_id = t.page_id AND x.offer_id = t.offer_id))
FROM staff_plan_190 s WHERE s.offer_id IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM catalog_page_offers x WHERE x.page_id = s.page_id AND x.offer_id = s.offer_id);

DROP TEMPORARY TABLE staff_plan_190;
DROP TEMPORARY TABLE link_plan_190;
DROP TEMPORARY TABLE product_plan_190;
DROP TEMPORARY TABLE offer_plan_190;

COMMIT;
